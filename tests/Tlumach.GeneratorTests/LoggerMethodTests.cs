// <copyright file="LoggerMethodTests.cs" company="Allied Bits Ltd.">
//
// Copyright 2025 Allied Bits Ltd.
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

using System.Globalization;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Logging;

namespace Tlumach.Tests
{
    /// <summary>
    /// Tests of the extension methods of <see cref="ILogger"/> that the generator emits when the createLoggerMethods option is set: the generated source, and the behavior of the generated code
    /// with a logger that captures what it receives.
    /// </summary>
    [Trait("Category", "Generator")]
    [Trait("Category", "LoggerMethods")]
    [Collection("Generator")]
    public class LoggerMethodTests
    {
        private static readonly string TestFilesPath = Path.Combine(Tlumach.TestUtilities.TestDirectories.Project, "TestData", "Generator");

        private static readonly string SnapshotsPath = Path.Combine(Tlumach.TestUtilities.TestDirectories.Project, "TestData", "Snapshots");

        // A harness compiled together with the generated code: it calls the generated methods directly (not through reflection), which the allocation test needs
        private const string Harness = """
            namespace Test.Logging
            {
                public static class Harness
                {
                    public static long AllocatedBytesWhenDisabled(Microsoft.Extensions.Logging.ILogger logger, string remote, string reason)
                    {
                        logger.Kmip_HandshakeFailed(null, remote, reason);
                        logger.RequestTook(1, remote, reason);

                        long before = System.GC.GetAllocatedBytesForCurrentThread();
                        for (int i = 0; i < 100; i++)
                        {
                            logger.Kmip_HandshakeFailed(null, remote, reason);
                            logger.ServiceStarted();
                        }

                        return System.GC.GetAllocatedBytesForCurrentThread() - before;
                    }
                }
            }
            """;

        private static readonly Lazy<Assembly> LoggingAssembly = new(() => StringAccessorTests.Compile(new[] { Generate("Logging.cfg", logger: true), Harness }));

        static LoggerMethodTests()
        {
            // The generator carries its own copies of the parsers; the ones in Tlumach.Base parse the translations while the generated code runs
            Tlumach.Generator.IniParser.Use();
            Tlumach.Generator.ArbParser.Use();

            Tlumach.Base.IniParser.Use();
            Tlumach.Base.ArbParser.Use();
        }

        // ---------------------------------------------------------------------
        // The generated source
        // ---------------------------------------------------------------------

        [Fact]
        public void ShouldMatchSnapshotWithoutOption()
        {
            AssertSnapshot("Logging.NoLoggerMethods.g.cs.txt", Generate("Logging.cfg", logger: false));
        }

        [Fact]
        public void ShouldMatchSnapshotWithOption()
        {
            AssertSnapshot("Logging.LoggerMethods.g.cs.txt", Generate("Logging.cfg", logger: true));
        }

        [Fact]
        public void ShouldNotChangeSourceOfConfigurationsWithoutLoggingMetadataWhenOptionIsOff()
        {
            // The option off leaves the output as it was; the metadata alone does not add anything
            string withoutOption = Generate("Logging.cfg", logger: false);

            Assert.DoesNotContain("Logger", withoutOption, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.Extensions.Logging", withoutOption, StringComparison.Ordinal);
        }

        [Fact]
        public void ShouldGenerateMethodsOnlyForKeysWithLogLevel()
        {
            string source = Generate("Logging.cfg", logger: true);

            Assert.Contains("public static class LogStringsLogger", source, StringComparison.Ordinal);
            Assert.Contains("public static void Kmip_HandshakeFailed(this global::Microsoft.Extensions.Logging.ILogger logger, global::System.Exception? exception, string? Remote, string? Reason)", source, StringComparison.Ordinal);
            Assert.Contains("public static void ServiceStarted(this global::Microsoft.Extensions.Logging.ILogger logger)", source, StringComparison.Ordinal);
            Assert.DoesNotContain("void NotLogged(", source, StringComparison.Ordinal);
        }

        [Fact]
        public void ShouldCompileWithCSharp73()
        {
            Dictionary<string, string> options = Options(logger: true);
            options["NullableAnnotations"] = "false";
            string source = GeneratorTests.TestGenerator.GenerateClass(Path.Combine(TestFilesPath, "Logging.cfg"), TestFilesPath, options)!;

            Assert.DoesNotContain("object?", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Exception?", source, StringComparison.Ordinal);

            var (ok, diags, _) = RoslynCompileHelper.CompileToAssembly(source, langVersion: LanguageVersion.CSharp7_3);
            Assert.True(ok, string.Join(Environment.NewLine, diags.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)));
        }

        [Fact]
        public void ShouldUseConfiguredClassName()
        {
            string source = Generate("LoggingArb.cfg", logger: true);

            Assert.Contains("public static class CliLog", source, StringComparison.Ordinal);
            Assert.DoesNotContain("ArbLogStringsLogger", source, StringComparison.Ordinal);
        }

        [Fact]
        public void ShouldWarnInsteadOfGeneratingWhenClassNameCollides()
        {
            Dictionary<string, string> options = Options(logger: true);
            options["LoggerMethodsClass"] = "LogStrings";
            string source = GeneratorTests.TestGenerator.GenerateClass(Path.Combine(TestFilesPath, "Logging.cfg"), TestFilesPath, options)!;

            Assert.Contains("#warning Tlumach did not generate the 'LogStrings' class with logger methods", source, StringComparison.Ordinal);
            Assert.DoesNotContain("void ServiceStarted(", source, StringComparison.Ordinal);
            StringAccessorTests.Compile(source);
        }

        [Fact]
        public void ShouldReportMissingLoggingReference()
        {
            Dictionary<string, string> options = Options(logger: true);
            options["LoggerAvailable"] = "false";
            string source = LoggingGenerator.Generate(Path.Combine(TestFilesPath, "Logging.cfg"), options, out List<(string Id, bool IsError, string Message, int Line)> messages);

            var message = Assert.Single(messages);
            Assert.Equal("TLUMACHGEN002", message.Id);
            Assert.True(message.IsError);
            Assert.DoesNotContain("LogStringsLogger", source, StringComparison.Ordinal);
        }

        [Fact]
        public void ShouldReportInvalidMetadataAndDuplicateEventIds()
        {
            string source = LoggingGenerator.Generate(Path.Combine(TestFilesPath, "LoggingInvalid.cfg"), Options(logger: true), out List<(string Id, bool IsError, string Message, int Line)> messages);

            Assert.Contains(messages, m => m.Id == "TLUMACHGEN003" && m.IsError && m.Message.Contains("'Verbose'", StringComparison.Ordinal) && m.Message.Contains("'BadLevel'", StringComparison.Ordinal));
            Assert.Contains(messages, m => m.Id == "TLUMACHGEN003" && m.IsError && m.Message.Contains("'abc'", StringComparison.Ordinal) && m.Message.Contains("'BadId'", StringComparison.Ordinal));

            // The event id 7 is used twice; the default event id 0 is not reported
            var duplicate = Assert.Single(messages, m => m.Id == "TLUMACHGEN004");
            Assert.False(duplicate.IsError);
            Assert.Contains("'Second'", duplicate.Message, StringComparison.Ordinal);
            Assert.Contains("'First'", duplicate.Message, StringComparison.Ordinal);
            Assert.True(duplicate.Line > 0, "The warning points at the key in the default file.");
            Assert.Equal(3, messages.Count);

            // The keys with invalid metadata get no method; the others do, and the code compiles
            Assert.DoesNotContain("void BadLevel(", source, StringComparison.Ordinal);
            Assert.DoesNotContain("void BadId(", source, StringComparison.Ordinal);
            Assert.Contains("void First(", source, StringComparison.Ordinal);
            Assert.Contains("void Second(", source, StringComparison.Ordinal);
            StringAccessorTests.Compile(source);
        }

        [Fact]
        public void ShouldBuildValidTemplateFromIcuText()
        {
            string source = Generate("LoggingArb.cfg", logger: true);

            // The ICU argument becomes a named hole, the quoted text becomes literal text with doubled braces
            Assert.Contains("internal const string OriginalFormat = \"{count} removed by {user} {{literal}}\";", source, StringComparison.Ordinal);
        }

        // ---------------------------------------------------------------------
        // The generated code at run time
        // ---------------------------------------------------------------------

        [Fact]
        public void ShouldNotFormatOrAllocateWhenLevelIsDisabled()
        {
            CapturingLogger logger = new(LogLevel.None);
            MethodInfo harness = LoggingAssembly.Value.GetType("Test.Logging.Harness")!.GetMethod("AllocatedBytesWhenDisabled")!;
            PrepareManager("en");

            long allocated = (long)harness.Invoke(null, [logger, "10.0.0.1", "expired"])!;

            Assert.Empty(logger.Entries);
            Assert.True(logger.IsEnabledCalls > 0);
            Assert.Equal(0, allocated);
        }

        [Fact]
        public void ShouldPassLevelEventIdAndException()
        {
            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("en");
            InvalidOperationException exception = new("boom");

            Invoke("Kmip_HandshakeFailed", logger, exception, "10.0.0.1", "certificate expired");
            Invoke("ServiceStarted", logger);

            LogRecord handshake = logger.Entries[0];
            Assert.Equal(LogLevel.Warning, handshake.Level);
            Assert.Equal(3005, handshake.EventId.Id);
            Assert.Equal("KmipHandshakeFailed", handshake.EventId.Name);
            Assert.Same(exception, handshake.Exception);

            // The level is matched ignoring case, and the event name defaults to the key
            LogRecord started = logger.Entries[1];
            Assert.Equal(LogLevel.Information, started.Level);
            Assert.Equal(1000, started.EventId.Id);
            Assert.Equal("ServiceStarted", started.EventId.Name);
            Assert.Null(started.Exception);
        }

        [Fact]
        public void ShouldPutPlaceholdersAndOriginalFormatIntoState()
        {
            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("de");

            Invoke("Kmip_HandshakeFailed", logger, null, "10.0.0.1", "certificate expired");

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal(
                new[]
                {
                    new KeyValuePair<string, object?>("Remote", "10.0.0.1"),
                    new KeyValuePair<string, object?>("Reason", "certificate expired"),
                    new KeyValuePair<string, object?>("{OriginalFormat}", "KMIP TLS handshake from {Remote} failed: {Reason}"),
                },
                record.State);

            // The indexer and the enumerator agree
            Assert.Equal(3, record.State.Count);
            Assert.Equal(record.State[2], record.State.Last());
        }

        [Fact]
        public void ShouldFormatMessageInCurrentCulture()
        {
            CapturingLogger logger = new(LogLevel.Trace);

            PrepareManager("de");
            Invoke("Kmip_HandshakeFailed", logger, null, "10.0.0.1", "abgelaufen");
            Assert.Equal("KMIP-TLS-Handshake von 10.0.0.1 fehlgeschlagen: abgelaufen", logger.Entries[^1].Message);
            Assert.Equal(logger.Entries[^1].Message, logger.Entries[^1].StateText);

            PrepareManager("en");
            Invoke("Kmip_HandshakeFailed", logger, null, "10.0.0.1", "expired");
            Assert.Equal("KMIP TLS handshake from 10.0.0.1 failed: expired", logger.Entries[^1].Message);
        }

        [Fact]
        public void ShouldFormatLikeFilledMethod()
        {
            CapturingLogger logger = new(LogLevel.Trace);
            TranslationManager manager = PrepareManager("de");

            Invoke("Kmip_HandshakeFailed", logger, null, "10.0.0.1", "abgelaufen");

            // The generated unit of the key (createFilledMethods is on in this configuration) gives the same text
            object unit = LoggingAssembly.Value.GetType("Test.Logging.LogStrings")!.GetField("Kmip_HandshakeFailed")!.GetValue(null)!;
            MethodInfo filledMethod = unit.GetType().GetMethods().Single(m => m.Name == "Filled" && m.GetParameters().Length == 3);
            string filled = (string)filledMethod.Invoke(unit, [manager.CurrentCulture, "10.0.0.1", "abgelaufen"])!;
            Assert.Equal(filled, logger.Entries[0].Message);
        }

        [Fact]
        public void ShouldFallBackToDefaultTextForMissingKey()
        {
            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("de");

            // The German translation has no "Escaped" key; the escaped braces of the DotNet mode stay a part of the template
            Invoke("Escaped", logger, "V");

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal("Braces {literal} and V", record.Message);
            Assert.Equal("Braces {{literal}} and {Value}", record.State[^1].Value);
            Assert.Equal(1002, record.EventId.Id);
        }

        [Fact]
        public void ShouldGenerateTypedAndObjectParameters()
        {
            MethodInfo method = LoggerMethod("RequestTook");
            ParameterInfo[] parameters = method.GetParameters();

            Assert.Equal(["logger", "Id", "Elapsed", "Severity"], parameters.Select(p => p.Name));
            Assert.Equal([typeof(ILogger), typeof(int), typeof(object), typeof(object)], parameters.Select(p => p.ParameterType));
        }

        [Fact]
        public void ShouldApplyFormatSpecifiersAndAlignment()
        {
            CapturingLogger logger = new(LogLevel.Trace);

            PrepareManager("en");
            Invoke("RequestTook", logger, 7, 12.345, "Warn");
            LogRecord english = logger.Entries[^1];
            Assert.Equal("Request 7 took 12.35 ms [Warn   ]", english.Message);

            // The property names of the state do not include the format or the alignment
            Assert.Equal(["Id", "Elapsed", "Severity", "{OriginalFormat}"], english.State.Select(p => p.Key));
            Assert.Equal(12.345, english.State[1].Value);
            Assert.Equal("Request {Id} took {Elapsed:0.00} ms [{Severity,-7}]", english.State[3].Value);

            PrepareManager("de");
            Invoke("RequestTook", logger, 7, 12.345, "Warn");
            Assert.Equal("Anfrage 7 dauerte 12,35 ms [Warn   ]", logger.Entries[^1].Message);
        }

        [Fact]
        public void ShouldHandleKeyWithoutPlaceholders()
        {
            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("de");

            Invoke("ServiceStarted", logger);

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal("Der Dienst wurde gestartet", record.Message);
            KeyValuePair<string, object?> only = Assert.Single(record.State);
            Assert.Equal("{OriginalFormat}", only.Key);
            Assert.Equal("The service has started", only.Value);
        }

        [Fact]
        public void ShouldHandlePositionalPlaceholders()
        {
            MethodInfo method = LoggerMethod("Positional");
            Assert.Equal(["logger", "arg0", "arg1"], method.GetParameters().Select(p => p.Name));

            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("de");
            Invoke("Positional", logger, "A", "B");

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal("Positionell B und A", record.Message);
            Assert.Equal(["0", "1", "{OriginalFormat}"], record.State.Select(p => p.Key));
        }

        [Fact]
        public void ShouldRenameParametersThatAreKeywordsOrReserved()
        {
            MethodInfo method = LoggerMethod("Keyword");
            Assert.Equal(["logger", "class", "logger_"], method.GetParameters().Select(p => p.Name));

            CapturingLogger logger = new(LogLevel.Trace);
            PrepareManager("en");
            Invoke("Keyword", logger, "Gold", "audit");

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal("Class Gold of audit", record.Message);
            Assert.Equal(["class", "logger", "{OriginalFormat}"], record.State.Select(p => p.Key));
            Assert.Equal(LogLevel.Critical, record.Level);
        }

        [Theory]
        [InlineData(0, "No objects removed by ann {literal}")]
        [InlineData(1, "1 object removed by ann {literal}")]
        [InlineData(5, "5 objects removed by ann {literal}")]
        public void ShouldFormatIcuPluralsInArbMode(int count, string expected)
        {
            Assembly assembly = StringAccessorTests.Compile(Generate("LoggingArb.cfg", logger: true));
            TranslationManager manager = (TranslationManager)assembly.GetType("Test.LoggingArb.ArbLogStrings")!.GetProperty("TranslationManager")!.GetValue(null)!;
            manager.LoadFromDisk = true;
            manager.TranslationsDirectory = TestFilesPath;
            manager.CurrentCulture = new CultureInfo("en");

            CapturingLogger logger = new(LogLevel.Trace);
            assembly.GetType("Test.LoggingArb.CliLog")!.GetMethod("ObjectsRemoved")!.Invoke(null, [logger, count, "ann"]);

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal(expected, record.Message);
            Assert.Equal(count, record.State[0].Value);
        }

        [Fact]
        public void ShouldPassPlaceholdersNestedInIcuBranches()
        {
            Assembly assembly = StringAccessorTests.Compile(Generate("LoggingArb.cfg", logger: true));
            TranslationManager manager = (TranslationManager)assembly.GetType("Test.LoggingArb.ArbLogStrings")!.GetProperty("TranslationManager")!.GetValue(null)!;
            manager.LoadFromDisk = true;
            manager.TranslationsDirectory = TestFilesPath;
            manager.CurrentCulture = new CultureInfo("en");

            MethodInfo method = assembly.GetType("Test.LoggingArb.CliLog")!.GetMethod("FilesOf")!;
            Assert.Equal(["logger", "count", "owner"], method.GetParameters().Select(p => p.Name));

            CapturingLogger logger = new(LogLevel.Trace);
            method.Invoke(null, [logger, 3, "ann"]);

            LogRecord record = Assert.Single(logger.Entries);
            Assert.Equal("3 files of ann", record.Message);
            Assert.Equal(["count", "owner", "{OriginalFormat}"], record.State.Select(p => p.Key));
            Assert.Equal("{count}", record.State[^1].Value);
        }

        // ---------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------

        private static Dictionary<string, string> Options(bool logger)
        {
            Dictionary<string, string> options = new(StringComparer.OrdinalIgnoreCase)
            {
                ["UsingNamespace"] = "Tlumach",
            };

            if (logger)
                options["CreateLoggerMethods"] = "true";

            return options;
        }

        private static string Generate(string configFile, bool logger)
        {
            string? result = GeneratorTests.TestGenerator.GenerateClass(Path.Combine(TestFilesPath, configFile), TestFilesPath, Options(logger));
            Assert.NotNull(result);
            return result;
        }

        private static void AssertSnapshot(string snapshotName, string source)
        {
            // The first line of the generated code names the default file with the path of this machine
            string Normalize(string text) => string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Skip(1));

            string path = Path.Combine(SnapshotsPath, snapshotName);
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(SnapshotsPath);
                File.WriteAllText(path, Normalize(source));
                Assert.Fail($"The snapshot '{snapshotName}' did not exist and has been written; review it and run the test again.");
            }

            Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), Normalize(source));
        }

        private static TranslationManager PrepareManager(string culture)
        {
            TranslationManager manager = (TranslationManager)LoggingAssembly.Value.GetType("Test.Logging.LogStrings")!.GetProperty("TranslationManager")!.GetValue(null)!;
            manager.LoadFromDisk = true;
            manager.TranslationsDirectory = TestFilesPath;
            manager.CurrentCulture = new CultureInfo(culture);
            return manager;
        }

        private static MethodInfo LoggerMethod(string name)
            => LoggingAssembly.Value.GetType("Test.Logging.LogStringsLogger")!.GetMethod(name, BindingFlags.Public | BindingFlags.Static)!;

        private static void Invoke(string name, ILogger logger, params object?[] arguments)
            => LoggerMethod(name).Invoke(null, [logger, .. arguments]);

        /// <summary>
        /// Calls the protected overload of GenerateClass that collects the messages of the generator.
        /// </summary>
        private sealed class LoggingGenerator : Tlumach.Generator.BaseGenerator
        {
            internal static string Generate(string configFile, Dictionary<string, string> options, out List<(string Id, bool IsError, string Message, int Line)> messages)
            {
                List<GeneratorMessage> collected = [];
                string? source = GenerateClass(configFile, TestFilesPath, options, collected);
                Assert.NotNull(source);

                messages = collected.Select(m => (m.Id, m.IsError, m.Message, m.Line)).ToList();
                return source;
            }
        }

        private sealed record LogRecord(LogLevel Level, EventId EventId, IReadOnlyList<KeyValuePair<string, object?>> State, Exception? Exception, string Message, string? StateText);

        /// <summary>
        /// A logger that keeps what it receives.
        /// </summary>
        private sealed class CapturingLogger : ILogger
        {
            private readonly LogLevel _minimumLevel;

            public CapturingLogger(LogLevel minimumLevel) => _minimumLevel = minimumLevel;

            public List<LogRecord> Entries { get; } = [];

            public int IsEnabledCalls { get; private set; }

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel)
            {
                IsEnabledCalls++;
                return logLevel != LogLevel.None && logLevel >= _minimumLevel;
            }

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var list = Assert.IsAssignableFrom<IReadOnlyList<KeyValuePair<string, object?>>>(state);
                Entries.Add(new LogRecord(logLevel, eventId, list.ToList(), exception, formatter(state, exception), state?.ToString()));
            }
        }
    }
}
