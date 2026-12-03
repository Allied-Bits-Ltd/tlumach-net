// <copyright file="GeneratorRunner.cs" company="Allied Bits Ltd.">
//
// Copyright 2026 Allied Bits Ltd.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using EnvDTE;

using EnvDTE80;

using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.TextManager.Interop;

using Microsoft.CodeAnalysis;

using Tlumach.Generator;

using Task = System.Threading.Tasks.Task;

namespace AlliedBits.Tlumach.Extension.VisualStudio;

/// <summary>
/// Exposes the protected <c>BaseGenerator.GenerateClass</c> for use outside the Roslyn pipeline.
/// This pattern mirrors the <c>TestGenerator</c> class in <c>Tlumach.GeneratorTests</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Meziantou.Analyzer", "MA0048:File name must match type name",
    Justification = "BridgeGenerator is a private implementation detail of GeneratorRunner.")]
internal sealed class BridgeGenerator : BaseGenerator
{
    internal static string? InvokeGenerateClass(
        string configFilePath,
        string projectDir,
        Dictionary<string, string> options)
        => GenerateClass(configFilePath, projectDir, options);
}

/// <summary>
/// Orchestrates finding Tlumach config files in VS projects, running the in-process
/// generator driver (which populates <c>KeyIndex</c> for navigation), and forcing the
/// VS toolchain to re-run its own analyzer copy so the compiler / IntelliSense pick up
/// fresh generator output. No files are written to the project directory; the toolchain
/// holds the only authoritative copy of the generated source.
/// </summary>
internal static class GeneratorRunner
{
    // Option key names expected by BaseGenerator (match constants in Generator.cs).
    private const string OptionUsingNamespace = "UsingNamespace";
    private const string OptionExtraParsers = "ExtraParsers";
    private const string OptionDelayedUnits = "DelayedUnitCreation";
    private const string OptionFilledMethods = "CreateFilledMethods";
    private const string OptionStringAccessors = "CreateStringAccessors";
    private const string OptionStringAccessorsClass = "StringAccessorsClass";
    private const string OptionStringAccessorsCulture = "StringAccessorsCulture";
    private const string OptionUseContextCulture = "UseContextCulture";
    private const string OptionLoggerMethods = "CreateLoggerMethods";
    private const string OptionLoggerMethodsClass = "LoggerMethodsClass";

    private const string SolutionFolderKind = "{66A26720-8FB5-11D2-AA7E-00C04F688DDE}";

    /// <summary>
    /// Project kinds that are not real, buildable projects and therefore can never host a
    /// Tlumach configuration file. These GUIDs are stable across VS versions and locales —
    /// unlike the display names ("Miscellaneous Files", "Solution Items"), which are localized
    /// in non-English VS installations and must never be matched against.
    /// </summary>
    private static readonly string[] NonBuildableProjectKinds =
    [
        // EnvDTE.Constants.vsProjectKindMisc — the "Miscellaneous Files" pseudo-project that
        // holds files opened outside of any solution project.
        EnvDTE.Constants.vsProjectKindMisc,

        // EnvDTE.Constants.vsProjectKindSolutionItems — the "Solution Items" pseudo-project.
        EnvDTE.Constants.vsProjectKindSolutionItems,

        // EnvDTE.Constants.vsProjectKindUnmodeled — a project VS failed to load, or one whose
        // project system is unavailable (also reported for unloaded projects).
        EnvDTE.Constants.vsProjectKindUnmodeled,
    ];

    static GeneratorRunner()
    {
        // Initialize all built-in parsers so FileFormats has them registered
        // before GenerateClass is called. Mirrors Generator.InitializeParsers().
        ArbParser.Use();
        IniParser.Use();
        JsonParser.Use();
        ResxParser.Use();
        CsvParser.Use();
        TomlParser.Use();
        TsvParser.Use();
        XliffParser.Use();
        StringCatParser.Use();
    }

    // -------------------------------------------------------------------------
    // Public entry points
    // -------------------------------------------------------------------------

    /// <summary>
    /// Runs the in-process driver for <paramref name="project"/> (populating <c>KeyIndex</c>)
    /// and, when <paramref name="forceToolchainReload"/> is <see langword="true"/>, unloads
    /// and reloads the project so VS Roslyn invalidates its cached source-generator output
    /// and re-runs the toolchain's own copy of the analyzer.
    /// </summary>
    internal static async Task RunForProjectAsync(
        AsyncPackage package,
        Project project,
        bool forceToolchainReload = true,
        CancellationToken cancellationToken = default)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        IVsOutputWindowPane pane = OutputWindowHelper.GetOrCreatePane(package);
        OutputWindowHelper.Activate(pane);

        string projectName = project.Name;
        OutputWindowHelper.WriteLine(pane, $"--- Tlumach Generator: project '{projectName}' ---");
        OutputWindowHelper.WriteLine(pane, $"{DateTime.Now.ToString()}");

        string? projectDir = GetProjectDirectory(project);
        if (string.IsNullOrEmpty(projectDir))
        {
            OutputWindowHelper.WriteLine(pane, $"  ERROR: could not determine project directory for '{projectName}'.");
            return;
        }

        Dictionary<string, string> options = ReadProjectOptions(project, projectDir!);
        List<string> configFiles = CollectAdditionalTlumachFiles(project);

        if (configFiles.Count == 0)
        {
            OutputWindowHelper.WriteLine(pane, $"  No Tlumach configuration files found.");
            return;
        }

        int generated = 0;
        int errors = 0;

        cancellationToken.ThrowIfCancellationRequested();

        GeneratorDriverRunResult driverResult;
#pragma warning disable CA1031
        try
        {
            driverResult = GeneratorDriverRunner.Run(configFiles, options);
        }
        catch (Exception ex)
        {
            OutputWindowHelper.WriteLine(pane, $"  {DateTime.Now.ToString()} ERROR: generator driver failed: {ex.Message}");
            return;
        }
#pragma warning restore CA1031

        foreach (Diagnostic diag in driverResult.Diagnostics)
        {
            if (diag.Severity == DiagnosticSeverity.Error)
            {
                OutputWindowHelper.WriteLine(pane, $"  ERROR: {diag.GetMessage()}");
                errors++;
            }
        }

        foreach (GeneratorRunResult genResult in driverResult.Results)
        {
            if (genResult.Exception is not null)
            {
                OutputWindowHelper.WriteLine(pane,
                    $"  ERROR: generator threw: {genResult.Exception.Message}");
                errors++;
                continue;
            }

            foreach (GeneratedSourceResult source in genResult.GeneratedSources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                OutputWindowHelper.WriteLine(pane, $"  Generated (in-memory): {source.HintName}");
                generated++;
            }
        }

        if (forceToolchainReload && errors == 0 && generated > 0)
        {
            await ReloadProjectAsync(project, pane, cancellationToken).ConfigureAwait(true);
        }

        OutputWindowHelper.WriteLine(pane,
            $"--- Done: {generated} unit(s) generated, {errors} error(s). ---");
    }

    internal static async Task RunForAllProjectsAsync(
        AsyncPackage package,
        DTE2 dte,
        bool forceToolchainReload = true,
        CancellationToken cancellationToken = default)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        IVsOutputWindowPane pane = OutputWindowHelper.GetOrCreatePane(package);
        OutputWindowHelper.Activate(pane);
        OutputWindowHelper.WriteLine(pane, "=== Tlumach Generator: all projects ===");

        int count = 0;
        foreach (Project project in EnumerateAllProjects(dte.Solution.Projects))
        {
            cancellationToken.ThrowIfCancellationRequested();
            count++;
            await RunForProjectAsync(package, project, forceToolchainReload, cancellationToken).ConfigureAwait(true);
        }

        if (count == 0)
            OutputWindowHelper.WriteLine(pane, "No projects found in solution.");

        OutputWindowHelper.WriteLine(pane, "=== Tlumach Generator: complete ===");
    }

    /// <summary>
    /// Runs the generator for every project in the current Solution Explorer selection.
    /// Selected solution folders contribute all projects nested under them (recursively);
    /// if the solution node itself is part of the selection, every project in the solution
    /// is included. Duplicates arising from overlapping selections are collapsed.
    /// </summary>
    internal static async Task RunForSelectedProjectsAsync(
        AsyncPackage package,
        DTE2 dte,
        bool forceToolchainReload = true,
        CancellationToken cancellationToken = default)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        IVsOutputWindowPane pane = OutputWindowHelper.GetOrCreatePane(package);
        OutputWindowHelper.Activate(pane);
        OutputWindowHelper.WriteLine(pane, "=== Tlumach Generator: selected projects ===");

        List<Project> projects = EnumerateSelectedProjects(dte);

        foreach (Project project in projects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await RunForProjectAsync(package, project, forceToolchainReload, cancellationToken).ConfigureAwait(true);
        }

        if (projects.Count == 0)
            OutputWindowHelper.WriteLine(pane, "No projects found in the current selection.");

        OutputWindowHelper.WriteLine(pane, "=== Tlumach Generator: complete ===");
    }

    /// <summary>
    /// Resolves the current Solution Explorer selection into the distinct list of generatable
    /// projects it covers. Used both to execute the "selected projects" command and to decide
    /// whether that command should be visible at all.
    /// </summary>
    /// <param name="dte">The DTE instance whose <c>SelectedItems</c> to inspect.</param>
    /// <returns>The distinct generatable projects covered by the selection; never null.</returns>
    internal static List<Project> EnumerateSelectedProjects(DTE2 dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        List<Project> result = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        SelectedItems? selection = TryGetSelectedItems(dte);
        if (selection is null)
            return result;

        int count;
#pragma warning disable CA1031 // SelectedItems.Count is a COM call and may throw while the UI is updating
        try
        {
            count = selection.Count;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: could not read SelectedItems.Count: {ex.Message}");
            return result;
        }
#pragma warning restore CA1031

        // The solution node reports neither a Project nor a ProjectItem. It appears in the
        // selection for IDM_VS_CTXT_XPROJ_SLNPROJ (solution node + projects), where the
        // intent is "everything", so it folds in every project in the solution.
        bool solutionNodeSelected = false;

        for (int i = 1; i <= count; i++)
        {
            SelectedItem? item = TryGetSelectedItem(selection, i);
            if (item is null)
                continue;

            Project? node = TryGetItemProject(item);
            if (node is null)
            {
                if (TryGetItemProjectItem(item) is null)
                    solutionNodeSelected = true;
                continue;
            }

            if (IsSolutionFolder(node))
            {
                foreach (Project sub in EnumerateSolutionFolderProjects(node))
                    AddDistinctProject(result, seen, sub);
            }
            else if (IsGeneratableProject(node))
            {
                AddDistinctProject(result, seen, node);
            }
        }

        if (solutionNodeSelected)
        {
            foreach (Project project in EnumerateAllProjects(dte.Solution.Projects))
                AddDistinctProject(result, seen, project);
        }

        return result;
    }

    // -------------------------------------------------------------------------
    // Toolchain refresh — unload + reload the project so VS Roslyn drops the
    // cached source-generator output and re-runs the analyzer (the package's
    // own copy of Tlumach.Generator.dll) against the real Compilation.
    // -------------------------------------------------------------------------

    private static async Task ReloadProjectAsync(
        Project project,
        IVsOutputWindowPane pane,
        CancellationToken cancellationToken)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        var solution = Package.GetGlobalService(typeof(SVsSolution)) as IVsSolution;
        var solution4 = solution as IVsSolution4;
        if (solution is null || solution4 is null)
        {
            OutputWindowHelper.WriteLine(pane, "  WARNING: IVsSolution4 unavailable; toolchain output not refreshed.");
            return;
        }

#pragma warning disable CA1031
        try
        {
            int hr = solution.GetProjectOfUniqueName(project.UniqueName, out IVsHierarchy? hierarchy);
            if (hr != VSConstants.S_OK || hierarchy is null)
            {
                OutputWindowHelper.WriteLine(pane, "  WARNING: project hierarchy not found; toolchain output not refreshed.");
                return;
            }

            hr = solution.GetGuidOfProject(hierarchy, out Guid projectGuid);
            if (hr != VSConstants.S_OK)
            {
                OutputWindowHelper.WriteLine(pane, "  WARNING: project Guid not available; toolchain output not refreshed.");
                return;
            }

            // Capture the DTE reference before unloading — project.DTE may be
            // inaccessible once the project is zombied by UnloadProject.
            DTE dte = (DTE)project.DTE;
            List<DocumentState> openBefore = SnapshotOpenDocuments(dte);

            // Yield the UI thread so any in-flight background Roslyn analysis tasks
            // (e.g. third-party providers such as DevExpress DeclareProvider) can
            // complete their current work-item before UnloadProject replaces every
            // DocumentId in the project. Those providers hold a workspace snapshot;
            // if they try to remove a document they added to that snapshot after the
            // reload has already replaced all DocumentIds, Roslyn throws
            // InvalidOperationException from TextDocumentStates.GetRequiredState.
            await Task.Delay(150, cancellationToken).ConfigureAwait(false);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            // UnloadProject + ReloadProject does not modify the .csproj on disk; it
            // forces VS to drop the in-memory project model (and Roslyn's cached
            // generator-driver state) and rebuild it from the file. The compiler /
            // IntelliSense then re-runs the toolchain analyzer, picking up any
            // changes to AdditionalFiles since the project was last loaded.
            uint unloadStatus = (uint)_VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser;
            hr = solution4.UnloadProject(ref projectGuid, unloadStatus);
            if (hr != VSConstants.S_OK)
            {
                OutputWindowHelper.WriteLine(pane, $"  WARNING: UnloadProject failed (hr=0x{hr:X}); toolchain output not refreshed.");
                return;
            }

            hr = solution4.ReloadProject(ref projectGuid);
            if (hr != VSConstants.S_OK)
            {
                OutputWindowHelper.WriteLine(pane, $"  WARNING: ReloadProject failed (hr=0x{hr:X}); project left unloaded.");
                return;
            }

            // Restore the document state that VS altered during unload/reload:
            //   - close any documents VS auto-opened (e.g. the .csproj in the XML editor)
            //   - reopen any documents VS closed (e.g. open translation files)
            RestoreDocumentState(dte, openBefore, pane);

            OutputWindowHelper.WriteLine(pane, "  Toolchain output refreshed (project reloaded).");
        }
        catch (Exception ex)
        {
            OutputWindowHelper.WriteLine(pane, $"  WARNING: toolchain refresh failed: {ex.Message}");
        }
#pragma warning restore CA1031
    }

    // -------------------------------------------------------------------------
    // Document-state snapshot / restore
    // -------------------------------------------------------------------------

    /// <summary>
    /// Captures per-document editor state (cursor, scroll, active flag) for all
    /// documents currently open in the IDE.
    /// </summary>
    private sealed class DocumentState
    {
        internal string Path { get; }
        internal bool IsActive { get; }
        internal int CursorLine { get; }    // 1-based
        internal int CursorColumn { get; }  // 1-based display column
        internal int TopLine { get; }       // 0-based first visible line

        internal DocumentState(string path, bool isActive, int cursorLine, int cursorColumn, int topLine)
        {
            Path = path;
            IsActive = isActive;
            CursorLine = cursorLine;
            CursorColumn = cursorColumn;
            TopLine = topLine;
        }
    }

    /// <summary>
    /// Snapshots the open documents together with their cursor and scroll positions.
    /// </summary>
    private static List<DocumentState> SnapshotOpenDocuments(DTE dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string? activeDocPath = null;
#pragma warning disable CA1031
        try { activeDocPath = dte.ActiveDocument?.FullName; }
        catch (Exception ex) { Debug.WriteLine($"Tlumach: ActiveDocument unavailable: {ex.Message}"); }

        var states = new List<DocumentState>();
        foreach (Document doc in dte.Documents)
        {
            try
            {
                string fullName = doc.FullName;
                if (string.IsNullOrEmpty(fullName))
                    continue;

                bool isActive = string.Equals(fullName, activeDocPath, StringComparison.OrdinalIgnoreCase);
                int cursorLine = 1, cursorCol = 1, topLine = 0;

                try
                {
                    if (doc.Object("TextDocument") is TextDocument textDoc)
                    {
                        TextPoint pt = textDoc.Selection.ActivePoint;
                        cursorLine = pt.Line;
                        cursorCol = pt.DisplayColumn;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Tlumach: cursor snapshot failed for '{fullName}': {ex.Message}");
                }

                try
                {
                    if (TryGetTextView(fullName) is IVsTextView view)
                        view.GetScrollInfo(1 /* SB_VERT */, out _, out _, out _, out topLine);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Tlumach: scroll snapshot failed for '{fullName}': {ex.Message}");
                }

                states.Add(new DocumentState(fullName, isActive, cursorLine, cursorCol, topLine));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tlumach: SnapshotOpenDocuments skipped doc: {ex.Message}");
            }
        }
#pragma warning restore CA1031
        return states;
    }

    /// <summary>
    /// Closes documents VS opened during reload, reopens documents VS closed during unload,
    /// restores cursor and scroll for each reopened document, and reactivates the previously
    /// active document.
    /// </summary>
    private static void RestoreDocumentState(
        DTE dte,
        List<DocumentState> openBefore,
        IVsOutputWindowPane pane)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // Build a lookup of the expected open set.
        var openBeforePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DocumentState s in openBefore)
            openBeforePaths.Add(s.Path);

        // Snapshot current open documents after reload.
        var openAfter = new Dictionary<string, Document>(StringComparer.OrdinalIgnoreCase);
#pragma warning disable CA1031
        foreach (Document doc in dte.Documents)
        {
            try
            {
                string fullName = doc.FullName;
                if (!string.IsNullOrEmpty(fullName))
                    openAfter[fullName] = doc;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tlumach: RestoreDocumentState (after) skipped doc: {ex.Message}");
            }
        }

        // Close documents VS auto-opened during reload (e.g. the .csproj in the XML editor).
        foreach (KeyValuePair<string, Document> kvp in openAfter)
        {
            if (!openBeforePaths.Contains(kvp.Key))
            {
                try
                {
                    kvp.Value.Close(vsSaveChanges.vsSaveChangesNo);
                }
                catch (Exception ex)
                {
                    OutputWindowHelper.WriteLine(pane, $"  WARNING: could not close auto-opened document '{kvp.Key}': {ex.Message}");
                }
            }
        }

        // Reopen documents VS closed during unload and restore their view state.
        DocumentState? activeState = null;
        foreach (DocumentState state in openBefore)
        {
            if (state.IsActive)
                activeState = state;

            if (!openAfter.ContainsKey(state.Path))
            {
                if (!File.Exists(state.Path))
                    continue;

                try
                {
                    dte.ItemOperations.OpenFile(state.Path);
                    RestoreViewState(dte, state);
                }
                catch (Exception ex)
                {
                    OutputWindowHelper.WriteLine(pane, $"  WARNING: could not reopen document '{state.Path}': {ex.Message}");
                }
            }
        }

        // Reactivate the document that had focus before the reload.
        if (activeState is not null)
        {
            try
            {
                foreach (Document doc in dte.Documents)
                {
                    try
                    {
                        if (string.Equals(doc.FullName, activeState.Path, StringComparison.OrdinalIgnoreCase))
                        {
                            doc.Activate();
                            break;
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tlumach: could not reactivate '{activeState.Path}': {ex.Message}");
            }
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Restores the cursor position and topmost visible line for a document that was just reopened.
    /// </summary>
    private static void RestoreViewState(DTE dte, DocumentState state)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031
        // Restore cursor.
        try
        {
            foreach (Document doc in dte.Documents)
            {
                try
                {
                    if (!string.Equals(doc.FullName, state.Path, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (doc.Object("TextDocument") is TextDocument textDoc)
                        textDoc.Selection.MoveToLineAndOffset(state.CursorLine, state.CursorColumn, false);

                    break;
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: cursor restore failed for '{state.Path}': {ex.Message}");
        }

        // Restore scroll (topmost visible line).
        try
        {
            if (TryGetTextView(state.Path) is IVsTextView view)
                view.SetScrollPosition(1 /* SB_VERT */, state.TopLine);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: scroll restore failed for '{state.Path}': {ex.Message}");
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Returns the <see cref="IVsTextView"/> for the primary pane of an open document,
    /// or <see langword="null"/> if the document is not open or does not have a text view.
    /// </summary>
    private static IVsTextView? TryGetTextView(string filePath)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var uiShell = Package.GetGlobalService(typeof(SVsUIShell)) as IVsUIShell;
        if (uiShell is null)
            return null;

        uiShell.GetDocumentWindowEnum(out IEnumWindowFrames? enumFrames);
        if (enumFrames is null)
            return null;

        var frames = new IVsWindowFrame[1];
#pragma warning disable CA1031
        while (enumFrames.Next(1, frames, out uint fetched) == VSConstants.S_OK && fetched > 0)
        {
            try
            {
                frames[0].GetProperty((int)__VSFPROPID.VSFPROPID_pszMkDocument, out object? moniker);
                if (!string.Equals(moniker as string, filePath, StringComparison.OrdinalIgnoreCase))
                    continue;

                frames[0].GetProperty((int)__VSFPROPID.VSFPROPID_DocView, out object? docView);
                if (docView is IVsTextView directView)
                    return directView;

                if (docView is IVsCodeWindow codeWindow)
                {
                    codeWindow.GetPrimaryView(out IVsTextView? primaryView);
                    return primaryView;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tlumach: TryGetTextView skipped frame: {ex.Message}");
            }
        }
#pragma warning restore CA1031
        return null;
    }

    // -------------------------------------------------------------------------
    // File enumeration
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns absolute paths of all items in <paramref name="project"/> that have
    /// <c>ItemType == "AdditionalFiles"</c> and a known Tlumach config extension.
    /// </summary>
    /// <param name="project">The VS project to scan.</param>
    /// <returns>List of absolute file paths.</returns>
    internal static List<string> CollectAdditionalTlumachFiles(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var result = new List<string>();
        CollectItemsRecursive(project.ProjectItems, result);
        return result;
    }

    private static void CollectItemsRecursive(ProjectItems? items, List<string> result)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (items is null)
            return;

        foreach (ProjectItem item in items)
        {
#pragma warning disable CA1031 // COM properties may throw for unloaded or virtual items
            try
            {
                string? itemType = TryGetPropertyValue(item.Properties, "ItemType");
                if (string.Equals(itemType, "AdditionalFiles", StringComparison.Ordinal)
                    && item.FileCount > 0)
                {
                    string? filePath = item.FileNames[1]; // COM collection is 1-based
                    if (!string.IsNullOrEmpty(filePath) && IsTlumachConfigFile(filePath))
                        result.Add(filePath);
                }

                if (item.ProjectItems?.Count > 0)
                    CollectItemsRecursive(item.ProjectItems, result);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Tlumach: skipped project item: {ex.Message}");
            }
#pragma warning restore CA1031
        }
    }

    private static bool IsTlumachConfigFile(string filePath) => FileFormats.HasConfigParser(Path.GetExtension(filePath));

    // -------------------------------------------------------------------------
    // MSBuild option reading
    // -------------------------------------------------------------------------

    private static Dictionary<string, string> ReadProjectOptions(Project project, string projectDir)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // BaseGenerator uses projectdir for relative-path calculation
            ["projectdir"] = projectDir,
        };

        IVsHierarchy? hierarchy = GetHierarchy(project);
        if (hierarchy is IVsBuildPropertyStorage bps)
        {
            TryAddMsBuildProperty(bps, "TlumachGeneratorUsingNamespace", OptionUsingNamespace, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorExtraParsers", OptionExtraParsers, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorDelayedUnitCreation", OptionDelayedUnits, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorCreateFilledMethods", OptionFilledMethods, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorCreateStringAccessors", OptionStringAccessors, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorStringAccessorsClass", OptionStringAccessorsClass, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorStringAccessorsCulture", OptionStringAccessorsCulture, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorUseContextCulture", OptionUseContextCulture, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorCreateLoggerMethods", OptionLoggerMethods, options);
            TryAddMsBuildProperty(bps, "TlumachGeneratorLoggerMethodsClass", OptionLoggerMethodsClass, options);
        }

        return options;
    }

    private static void TryAddMsBuildProperty(
        IVsBuildPropertyStorage bps,
        string msBuildName,
        string optionKey,
        Dictionary<string, string> options)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        int hr = bps.GetPropertyValue(
            msBuildName,
            null,
            (uint)_PersistStorageType.PST_PROJECT_FILE,
            out string? value);

        if (hr == 0 && !string.IsNullOrEmpty(value))
            options[optionKey] = value;
    }

    // -------------------------------------------------------------------------
    // DTE helpers
    // -------------------------------------------------------------------------

    internal static string? GetProjectDirectory(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031
        try
        {
            string? fullName = project.FullName;
            if (!string.IsNullOrEmpty(fullName))
                return Path.GetDirectoryName(fullName);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: FullName failed: {ex.Message}");
        }

        try
        {
            string? fullPath = TryGetPropertyValue(project.Properties, "FullPath");
            if (!string.IsNullOrEmpty(fullPath))
                return fullPath;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: FullPath failed: {ex.Message}");
        }
#pragma warning restore CA1031

        return null;
    }

    internal static string? TryGetPropertyValue(Properties? props, string name)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (props is null)
            return null;

#pragma warning disable CA1031
        try
        {
            return props.Item(name)?.Value as string;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: property '{name}' unavailable: {ex.Message}");
            return null;
        }
#pragma warning restore CA1031
    }

    internal static IVsHierarchy? GetHierarchy(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var solution = Package.GetGlobalService(typeof(SVsSolution)) as IVsSolution;
        if (solution is null)
            return null;

        solution.GetProjectOfUniqueName(project.UniqueName, out IVsHierarchy? hierarchy);
        return hierarchy;
    }

    /// <summary>
    /// Determines whether a project node is a real, buildable project that can host Tlumach
    /// configuration files. Filters out the VS pseudo-projects ("Miscellaneous Files",
    /// "Solution Items") and projects that failed to load, for which the generator would
    /// always fail with "could not determine project directory".
    /// </summary>
    /// <param name="project">The project node to test.</param>
    /// <returns><see langword="true"/> when the generator should run for this project.</returns>
    private static bool IsGeneratableProject(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031 // COM properties may throw on pseudo- or zombied projects
        try
        {
            string? kind = project.Kind;
            foreach (string nonBuildable in NonBuildableProjectKinds)
            {
                if (string.Equals(kind, nonBuildable, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Secondary guard: any project node without a backing project file on disk cannot
            // supply a project directory, so the generator has nothing to work with. Catches
            // pseudo-projects introduced by future VS versions or by third-party project systems.
            return !string.IsNullOrEmpty(project.FullName);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: skipped project node: {ex.Message}");
            return false;
        }
#pragma warning restore CA1031
    }

    private static bool IsSolutionFolder(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031 // Kind is a COM property and may throw on zombied nodes
        try
        {
            return string.Equals(project.Kind, SolutionFolderKind, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: could not read Project.Kind: {ex.Message}");
            return false;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Appends <paramref name="project"/> to <paramref name="result"/> unless an equivalent
    /// project is already present. Overlapping selections (a solution folder plus a project
    /// inside it, or nested folders) would otherwise run the generator twice for one project.
    /// </summary>
    private static void AddDistinctProject(List<Project> result, HashSet<string> seen, Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string? key = TryGetProjectKey(project);
        if (key is null)
        {
            // No stable identity available — include it rather than silently dropping it.
            result.Add(project);
            return;
        }

        if (seen.Add(key))
            result.Add(project);
    }

    private static string? TryGetProjectKey(Project project)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031 // UniqueName / FullName are COM properties and may throw
        try
        {
            string unique = project.UniqueName;
            if (!string.IsNullOrEmpty(unique))
                return unique;

            string full = project.FullName;
            return string.IsNullOrEmpty(full) ? null : full;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: could not read project identity: {ex.Message}");
            return null;
        }
#pragma warning restore CA1031
    }

    private static SelectedItems? TryGetSelectedItems(DTE2 dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031
        try
        {
            return dte.SelectedItems;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: could not read DTE.SelectedItems: {ex.Message}");
            return null;
        }
#pragma warning restore CA1031
    }

    private static SelectedItem? TryGetSelectedItem(SelectedItems selection, int index)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031
        try
        {
            return selection.Item(index);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Tlumach: could not read selected item {index}: {ex.Message}");
            return null;
        }
#pragma warning restore CA1031
    }

    private static Project? TryGetItemProject(SelectedItem item)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031 // SelectedItem.Project throws (not returns null) for non-project nodes
        try
        {
            return item.Project;
        }
        catch
        {
            return null;
        }
#pragma warning restore CA1031
    }

    private static ProjectItem? TryGetItemProjectItem(SelectedItem item)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

#pragma warning disable CA1031 // SelectedItem.ProjectItem throws (not returns null) for non-item nodes
        try
        {
            return item.ProjectItem;
        }
        catch
        {
            return null;
        }
#pragma warning restore CA1031
    }

    internal static IEnumerable<Project> EnumerateAllProjects(Projects projects)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        foreach (Project project in projects)
        {
            if (string.Equals(project.Kind, SolutionFolderKind, StringComparison.OrdinalIgnoreCase))
            {
                foreach (Project sub in EnumerateSolutionFolderProjects(project))
                    yield return sub;
            }
            else if (IsGeneratableProject(project))
            {
                yield return project;
            }
        }
    }

    private static IEnumerable<Project> EnumerateSolutionFolderProjects(Project folder)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        foreach (ProjectItem item in folder.ProjectItems)
        {
            Project? sub = item.SubProject;
            if (sub is null)
                continue;

            if (string.Equals(sub.Kind, SolutionFolderKind, StringComparison.OrdinalIgnoreCase))
            {
                foreach (Project nested in EnumerateSolutionFolderProjects(sub))
                    yield return nested;
            }
            else if (IsGeneratableProject(sub))
            {
                yield return sub;
            }
        }
    }
}
