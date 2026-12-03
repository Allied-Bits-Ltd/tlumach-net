// <copyright file="BaseGenerator.Logging.cs" company="Allied Bits Ltd.">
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
using System.Text;

#if GENERATOR
namespace Tlumach.Generator;
#else
namespace Tlumach.Base;
#endif

/// <content>
/// Generates the extension methods of <c>Microsoft.Extensions.Logging.ILogger</c> for the keys that have logging metadata (the <c>createLoggerMethods</c> option).
/// </content>
public partial class BaseGenerator
{
    /// <summary>The name of the metadata property (ARB: in the "@key" object) with the log level of a key. A key gets a logger method only when it has this property.</summary>
    protected const string LogLevelProperty = "x-log-level";

    /// <summary>The name of the metadata property with the event id of a key (an integer; 0 by default).</summary>
    protected const string LogEventIdProperty = "x-log-event-id";

    /// <summary>The name of the metadata property with the event name of a key (the key by default).</summary>
    protected const string LogEventNameProperty = "x-log-event-name";

    /// <summary>The name of the metadata property that adds an exception parameter to the logger method of a key (a boolean; false by default).</summary>
    protected const string LogExceptionProperty = "x-log-exception";

    /// <summary>The name of the entry of the state of a log message that holds the message template, as Microsoft.Extensions.Logging names it.</summary>
    private const string OriginalFormatName = "{OriginalFormat}";

    /// <summary>The suffix of the name of the class with logger methods when no other name is configured.</summary>
    private const string DefaultLoggerClassSuffix = "Logger";

    private const string ILoggerType = "global::Microsoft.Extensions.Logging.ILogger";
    private const string LogLevelType = "global::Microsoft.Extensions.Logging.LogLevel";
    private const string EventIdType = "global::Microsoft.Extensions.Logging.EventId";

    private static readonly string[] LogLevels = ["Trace", "Debug", "Information", "Warning", "Error", "Critical"];

    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
        "void", "volatile", "while",
    };

    /// <summary>
    /// Tells whether the logger methods are requested by the configuration or by the build (the options are combined with a logical OR).
    /// </summary>
    private static bool LoggerMethodsRequested(TranslationConfiguration configuration, Dictionary<string, string> options)
    {
        if (configuration.CreateLoggerMethods)
            return true;

        return options.TryGetValue(OPTION_LOGGER_METHODS, out string? value) && "true".Equals(value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Emits the top-level static class with one extension method of <c>ILogger</c> for every key of the default translation that has the <see cref="LogLevelProperty"/> metadata.
    /// </summary>
    private static void EmitLoggerClass(StringBuilder builder, TranslationConfiguration configuration, Translation translation, Dictionary<string, string> options, TextFormat textProcessingMode, bool nullableAnnotations, string configFile, List<GeneratorMessage>? messages)
    {
        if (options.TryGetValue(OPTION_LOGGER_AVAILABLE, out string? available) && "false".Equals(available, StringComparison.OrdinalIgnoreCase))
        {
            messages?.Add(new GeneratorMessage(
                DIAG_LOGGER_NOT_REFERENCED,
                isError: true,
                $"The logger methods of '{configuration.ClassName}' cannot be generated: the type Microsoft.Extensions.Logging.ILogger is not found in the compilation. Reference the Microsoft.Extensions.Logging.Abstractions package, or turn off the createLoggerMethods option.",
                configFile,
                0,
                0));
            return;
        }

        string className = configuration.ClassName + DefaultLoggerClassSuffix;
        if (options.TryGetValue(OPTION_LOGGER_METHODS_CLASS, out string? optionClassName) && !string.IsNullOrEmpty(optionClassName))
            className = optionClassName;
        if (!string.IsNullOrEmpty(configuration.LoggerMethodsClass))
            className = configuration.LoggerMethodsClass!;

        // The class is a sibling of the generated class, so the two cannot have one name. Report it in a way that does not break the build, as for the string accessors.
        if (string.Equals(className, configuration.ClassName, StringComparison.Ordinal))
        {
            builder.Append("    #warning Tlumach did not generate the '").Append(className)
                .Append("' class with logger methods because the generated class has that name. Set the loggerMethodsClass option, or the TlumachGeneratorLoggerMethodsClass property, to another name.")
                .AppendLine().AppendLine();
            return;
        }

        string nullableMark = nullableAnnotations ? "?" : string.Empty;
        string ownerPath = "global::" + configuration.Namespace + "." + configuration.ClassName;
        string defaultFile = translation.OriginalFile ?? configFile;

        List<LogMethod> methods = CollectLogMethods(translation, textProcessingMode, defaultFile, messages);

        ReportDuplicateEventIds(methods, defaultFile, messages);

        builder.AppendLine("    ///<summary>");
        builder.Append("    ///Extension methods of <see cref=\"").Append(ILoggerType).Append("\"/> that write the log messages of <see cref=\"").Append(configuration.ClassName).AppendLine("\"/>.");
        builder.AppendLine("    ///<para>The text of a message is translated to the current culture of the translation manager of the class when the message is formatted, and the structured state of the message holds the template of the default translation as <c>{OriginalFormat}</c>.</para>");
        builder.AppendLine("    ///</summary>");
        builder.Append("    public static class ").AppendLine(className);
        builder.AppendLine("    {");

        bool first = true;
        foreach (LogMethod method in methods)
        {
            if (!first)
                builder.AppendLine();
            first = false;

            EmitLogMethod(builder, method, ownerPath, textProcessingMode, nullableMark);
        }

        builder.AppendLine("    }").AppendLine();
    }

    /// <summary>
    /// Reads the logging metadata of the keys of the default translation. A key with invalid metadata is reported and gets no method.
    /// </summary>
    private static List<LogMethod> CollectLogMethods(Translation translation, TextFormat textProcessingMode, string defaultFile, List<GeneratorMessage>? messages)
    {
        List<LogMethod> result = [];
        HashSet<string> methodNames = new(StringComparer.Ordinal);

        foreach (TranslationEntry entry in translation.Values.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (entry.CustomProperties is null || !entry.CustomProperties.TryGetValue(LogLevelProperty, out string? levelText))
                continue;

            string file = entry.KeyLocated?.FilePath ?? defaultFile;
            int line = entry.KeyLocated?.LineNumber ?? 0;
            int column = entry.KeyLocated?.ColumnNumber ?? 0;

            void Invalid(string message) => messages?.Add(new GeneratorMessage(DIAG_INVALID_LOG_METADATA, isError: true, message, file, line, column));

            if (textProcessingMode == TextFormat.Apple)
            {
                Invalid($"The key '{entry.Key}' has logging metadata, but logger methods are not supported in the Apple text processing mode.");
                continue;
            }

            string? level = LogLevels.FirstOrDefault(l => l.Equals(levelText.Trim(), StringComparison.OrdinalIgnoreCase));
            if (level is null)
            {
                Invalid($"The value '{levelText}' of '{LogLevelProperty}' of the key '{entry.Key}' is not a log level; use one of {string.Join(", ", LogLevels)}.");
                continue;
            }

            int eventId = 0;
            if (entry.CustomProperties.TryGetValue(LogEventIdProperty, out string? eventIdText)
                && !int.TryParse(eventIdText.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out eventId))
            {
                Invalid($"The value '{eventIdText}' of '{LogEventIdProperty}' of the key '{entry.Key}' is not an integer.");
                continue;
            }

            string eventName = entry.Key;
            if (entry.CustomProperties.TryGetValue(LogEventNameProperty, out string? eventNameText) && eventNameText.Trim().Length > 0)
                eventName = eventNameText.Trim();

            bool hasException = false;
            if (entry.CustomProperties.TryGetValue(LogExceptionProperty, out string? exceptionText) && !bool.TryParse(exceptionText.Trim(), out hasException))
            {
                Invalid($"The value '{exceptionText}' of '{LogExceptionProperty}' of the key '{entry.Key}' is not a boolean.");
                continue;
            }

            string methodName = ToIdentifier(entry.Key.Replace('.', '_'));
            string uniqueName = methodName;
            for (int suffix = 2; !methodNames.Add(uniqueName); suffix++)
                uniqueName = methodName + "_" + suffix.ToString(CultureInfo.InvariantCulture);

            string inputText = (!string.IsNullOrEmpty(entry.EscapedText) ? entry.EscapedText : entry.Text) ?? string.Empty;

            result.Add(new LogMethod(
                entry,
                uniqueName,
                level,
                eventId,
                eventName,
                hasException,
                CollectLogParameters(entry, inputText, textProcessingMode, hasException),
                BuildLogTemplate(entry, textProcessingMode),
                file,
                line,
                column));
        }

        return result;
    }

    /// <summary>
    /// Reports the keys that use an event id that another key of the set uses too. The event id 0, the default, is not reported.
    /// </summary>
    private static void ReportDuplicateEventIds(List<LogMethod> methods, string defaultFile, List<GeneratorMessage>? messages)
    {
        if (messages is null)
            return;

        foreach (IGrouping<int, LogMethod> group in methods.Where(m => m.EventId != 0).GroupBy(m => m.EventId))
        {
            List<LogMethod> users = group.ToList();
            if (users.Count < 2)
                continue;

            foreach (LogMethod method in users.Skip(1))
            {
                messages.Add(new GeneratorMessage(
                    DIAG_DUPLICATE_EVENT_ID,
                    isError: false,
                    $"The event id {group.Key} of the key '{method.Entry.Key}' is also used by the key '{users[0].Entry.Key}'.",
                    method.FilePath ?? defaultFile,
                    method.Line,
                    method.Column));
            }
        }
    }

    /// <summary>
    /// Builds the parameters of a logger method from the placeholders of the text, in the order of their first appearance.
    /// </summary>
    private static List<LogParameter> CollectLogParameters(TranslationEntry entry, string inputText, TextFormat textProcessingMode, bool hasException)
    {
        List<LogParameter> result = [];
        HashSet<string> names = new(StringComparer.Ordinal);
        HashSet<string> identifiers = new(StringComparer.Ordinal) { "logger" };
        if (hasException)
            identifiers.Add("exception");

        // In the Arb modes, the placeholders in the branches of ICU arguments ({count, plural, other{# files of {owner}}}) need values too
        foreach (string name in entry.CollectPlaceholderNames(inputText, textProcessingMode, includeNested: true))
        {
            if (!names.Add(name))
                continue;

            // A positional placeholder ({0}) gets the name of the parameter of the Filled methods (arg0)
            string identifier = name.All(char.IsDigit) ? "arg" + name : ToIdentifier(name);
            string unique = identifier;
            while (!identifiers.Add(unique))
                unique += "_";

            result.Add(new LogParameter(name, unique, MapLogParameterType(entry, name)));
        }

        return result;
    }

    /// <summary>
    /// Maps the type of a placeholder declared in the metadata of the key (ARB: "placeholders") to a C# type. An undeclared placeholder is of the type <see cref="object"/>.
    /// </summary>
    private static string MapLogParameterType(TranslationEntry entry, string placeholderName)
    {
        Placeholder? placeholder = entry.Placeholders?.FirstOrDefault(p => p.Name.Equals(placeholderName, StringComparison.OrdinalIgnoreCase));
        string? type = placeholder?.Type?.Trim();
        if (string.IsNullOrEmpty(type))
            return "object";

        switch (type!.ToUpperInvariant())
        {
            case "STRING":
                return "string";
            case "INT":
            case "INTEGER":
                return "int";
            case "NUM":
            case "DOUBLE":
                return "double";
            case "DATETIME":
                return "global::System.DateTime";
            case "BOOL":
            case "BOOLEAN":
                return "bool";
            default:
                return "object";
        }
    }

    /// <summary>
    /// Builds the message template of the default text in the syntax of Microsoft.Extensions.Logging: <c>{Name}</c>, <c>{Name,alignment}</c>, <c>{Name:format}</c>, and <c>{{</c> and <c>}}</c> for braces.
    /// <para>In the DotNet mode, the text already has this syntax and is taken as it is (after the backslash escapes are resolved). In the Arb modes, an ICU argument (<c>{count, plural, ...}</c>) becomes
    /// <c>{count}</c>, a quoted text and an <c>{@literal}</c> become plain text, and literal braces are doubled. In the other modes, the text has no placeholders, and its braces are doubled.</para>
    /// </summary>
    private static string BuildLogTemplate(TranslationEntry entry, TextFormat textProcessingMode)
    {
        switch (textProcessingMode)
        {
            case TextFormat.DotNet:
                return entry.Text ?? entry.EscapedText ?? string.Empty;
            case TextFormat.Arb:
            case TextFormat.ArbNoEscaping:
                return ConvertIcuToLogTemplate((!string.IsNullOrEmpty(entry.EscapedText) ? entry.EscapedText : entry.Text) ?? string.Empty, textProcessingMode == TextFormat.Arb);
            default:
                return EscapeLogTemplateBraces(entry.Text ?? entry.EscapedText ?? string.Empty);
        }
    }

    private static string EscapeLogTemplateBraces(string text) => text.Replace("{", "{{").Replace("}", "}}");

    private static string ConvertIcuToLogTemplate(string text, bool quotes)
    {
        StringBuilder result = new(text.Length);
        bool inQuotes = false;
        int pointer = 0;

        while (pointer < text.Length)
        {
            char c = text[pointer];

            if (quotes && c == '\'')
            {
                if (pointer + 1 < text.Length && text[pointer + 1] == '\'')
                {
                    result.Append('\'');
                    pointer += 2;
                    continue;
                }

                inQuotes = !inQuotes;
                pointer++;
                continue;
            }

            if (inQuotes || c == '}')
            {
                if (c == '{')
                    result.Append("{{");
                else
                if (c == '}')
                    result.Append("}}");
                else
                    result.Append(c);

                pointer++;
                continue;
            }

            if (c != '{')
            {
                result.Append(c);
                pointer++;
                continue;
            }

            int start = pointer + 1;
            int depth = 1;
            pointer++;
            while (pointer < text.Length && depth > 0)
            {
                if (text[pointer] == '{')
                    depth++;
                else
                if (text[pointer] == '}')
                    depth--;
                pointer++;
            }

            string content = depth == 0 ? text.Substring(start, pointer - start - 1) : text.Substring(start);
            if (content.Length > 0 && content[0] == '@')
            {
                result.Append(EscapeLogTemplateBraces(content.Substring(1)));
                continue;
            }

            int nameEnd = 0;
            while (nameEnd < content.Length && (char.IsLetterOrDigit(content[nameEnd]) || content[nameEnd] == '_'))
                nameEnd++;

            if (nameEnd == 0)
                result.Append(EscapeLogTemplateBraces("{" + content + "}"));
            else
                result.Append('{').Append(content, 0, nameEnd).Append('}');
        }

        return result.ToString();
    }

    private static void EmitLogMethod(StringBuilder builder, LogMethod method, string ownerPath, TextFormat textProcessingMode, string nullableMark)
    {
        const string Indent = "        ";
        const string Indent2 = Indent + "    ";
        const string Indent3 = Indent2 + "    ";
        const string Indent4 = Indent3 + "    ";
        const string Indent5 = Indent4 + "    ";

        string stateName = "__LogState_" + method.MethodName.TrimStart('@');
        string objectType = "object" + nullableMark;
        string pairType = "global::System.Collections.Generic.KeyValuePair<string, " + objectType + ">";
        string exceptionType = "global::System.Exception" + nullableMark;
        int count = method.Parameters.Count + 1;

        // The XML comment
        string? original = BuildOriginalDocBlock(method.Entry.Text, Indent);
        builder.Append(Indent).AppendLine("///<summary>");
        builder.Append(Indent).Append("///Writes the log message of the '").Append(EscapeXml(method.Entry.Key)).AppendLine("' key in the current culture of the translation manager.");
        if (!string.IsNullOrEmpty(original))
        {
            builder.Append(Indent).AppendLine("///<para>Original: ");
            builder.Append(Indent).Append(original).AppendLine("</para>");
        }

        builder.Append(Indent).Append("///<para>Level: ").Append(method.Level).Append(". Event id: ").Append(method.EventId.ToString(CultureInfo.InvariantCulture))
            .Append(" (").Append(EscapeXml(method.EventName)).AppendLine(").</para>");
        builder.Append(Indent).AppendLine("///</summary>");

        // The method
        builder.Append(Indent).Append("public static void ").Append(method.MethodName).Append("(this ").Append(ILoggerType).Append(" logger");
        if (method.HasException)
            builder.Append(", ").Append(exceptionType).Append(" exception");
        foreach (LogParameter parameter in method.Parameters)
            builder.Append(", ").Append(ParameterType(parameter.Type, nullableMark)).Append(' ').Append(parameter.Identifier);
        builder.AppendLine(")");
        builder.Append(Indent).AppendLine("{");
        builder.Append(Indent2).Append("if (!logger.IsEnabled(").Append(LogLevelType).Append('.').Append(method.Level).AppendLine("))");
        builder.Append(Indent3).AppendLine("return;");
        builder.AppendLine();
        builder.Append(Indent2).Append("logger.Log(").Append(LogLevelType).Append('.').Append(method.Level)
            .Append(", new ").Append(EventIdType).Append('(').Append(method.EventId.ToString(CultureInfo.InvariantCulture)).Append(", ").Append(ToLiteral(method.EventName)).Append(')')
            .Append(", new ").Append(stateName).Append('(');
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            if (i > 0)
                builder.Append(", ");
            builder.Append(method.Parameters[i].Identifier);
        }

        builder.Append("), ").Append(method.HasException ? "exception" : "null").Append(", ").Append(stateName).AppendLine(".Format);");
        builder.Append(Indent).AppendLine("}");
        builder.AppendLine();

        // The state: the placeholders by their names in the template and the template of the default text, like the state of the methods generated for LoggerMessageAttribute
        builder.Append(Indent).Append("private readonly struct ").Append(stateName).Append(" : global::System.Collections.Generic.IReadOnlyList<").Append(pairType).AppendLine(">");
        builder.Append(Indent).AppendLine("{");
        builder.Append(Indent2).Append("internal const string OriginalFormat = ").Append(ToLiteral(method.Template)).AppendLine(";");
        builder.AppendLine();
        builder.Append(Indent2).Append("internal static readonly global::System.Func<").Append(stateName).Append(", ").Append(exceptionType).Append(", string> Format = (state, exception) => state.ToString();").AppendLine();
        builder.AppendLine();

        for (int i = 0; i < method.Parameters.Count; i++)
            builder.Append(Indent2).Append("private readonly ").Append(ParameterType(method.Parameters[i].Type, nullableMark)).Append(" _p").Append(i.ToString(CultureInfo.InvariantCulture)).AppendLine(";");

        if (method.Parameters.Count > 0)
        {
            builder.AppendLine();
            builder.Append(Indent2).Append("public ").Append(stateName).Append('(');
            for (int i = 0; i < method.Parameters.Count; i++)
            {
                if (i > 0)
                    builder.Append(", ");
                builder.Append(ParameterType(method.Parameters[i].Type, nullableMark)).Append(" p").Append(i.ToString(CultureInfo.InvariantCulture));
            }

            builder.AppendLine(")");
            builder.Append(Indent2).AppendLine("{");
            for (int i = 0; i < method.Parameters.Count; i++)
            {
                string index = i.ToString(CultureInfo.InvariantCulture);
                builder.Append(Indent3).Append("_p").Append(index).Append(" = p").Append(index).AppendLine(";");
            }

            builder.Append(Indent2).AppendLine("}");
        }

        builder.AppendLine();
        builder.Append(Indent2).Append("public int Count => ").Append(count.ToString(CultureInfo.InvariantCulture)).AppendLine(";");
        builder.AppendLine();
        builder.Append(Indent2).Append("public ").Append(pairType).AppendLine(" this[int index]");
        builder.Append(Indent2).AppendLine("{");
        builder.Append(Indent3).AppendLine("get");
        builder.Append(Indent3).AppendLine("{");
        builder.Append(Indent4).AppendLine("switch (index)");
        builder.Append(Indent4).AppendLine("{");
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            string index = i.ToString(CultureInfo.InvariantCulture);
            builder.Append(Indent5).Append("case ").Append(index).Append(": return new ").Append(pairType).Append('(').Append(ToLiteral(method.Parameters[i].Name)).Append(", _p").Append(index).AppendLine(");");
        }

        builder.Append(Indent5).Append("case ").Append(method.Parameters.Count.ToString(CultureInfo.InvariantCulture)).Append(": return new ").Append(pairType).Append("(\"").Append(OriginalFormatName).AppendLine("\", OriginalFormat);");
        builder.Append(Indent5).AppendLine("default: throw new global::System.ArgumentOutOfRangeException(nameof(index));");
        builder.Append(Indent4).AppendLine("}");
        builder.Append(Indent3).AppendLine("}");
        builder.Append(Indent2).AppendLine("}");
        builder.AppendLine();
        builder.Append(Indent2).Append("public global::System.Collections.Generic.IEnumerator<").Append(pairType).AppendLine("> GetEnumerator()");
        builder.Append(Indent2).AppendLine("{");
        builder.Append(Indent3).Append("for (int i = 0; i < ").Append(count.ToString(CultureInfo.InvariantCulture)).AppendLine("; i++)");
        builder.Append(Indent4).AppendLine("yield return this[i];");
        builder.Append(Indent2).AppendLine("}");
        builder.AppendLine();
        builder.Append(Indent2).AppendLine("global::System.Collections.IEnumerator global::System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();");
        builder.AppendLine();

        // The message: the text of the current culture of the translation manager, formatted as Filled(TranslationManager.CurrentCulture, ...) formats it, with the same fallback
        builder.Append(Indent2).AppendLine("public override string ToString()");
        builder.Append(Indent2).AppendLine("{");
        builder.Append(Indent3).Append("global::System.Globalization.CultureInfo culture = ").Append(ownerPath).AppendLine(".TranslationManager.CurrentCulture;");
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            string index = i.ToString(CultureInfo.InvariantCulture);
            builder.Append(Indent3).Append(objectType).Append(" v").Append(index).Append(" = _p").Append(index).AppendLine(";");
        }

        builder.Append(Indent3).Append("return ").Append(ownerPath).Append(".TranslationManager.GetValue(").Append(ownerPath).Append(".Configuration, ").Append(ToLiteral(method.Entry.Key))
            .Append(", culture).ProcessTemplatedValue(culture, global::Tlumach.Base.TextFormat.").Append(textProcessingMode.ToString()).AppendLine(", (name, index) =>");
        builder.Append(Indent3).AppendLine("{");
        if (method.Parameters.Count > 0)
        {
            builder.Append(Indent4).AppendLine("switch (name)");
            builder.Append(Indent4).AppendLine("{");
            for (int i = 0; i < method.Parameters.Count; i++)
                builder.Append(Indent5).Append("case ").Append(ToLiteral(method.Parameters[i].Name)).Append(": return v").Append(i.ToString(CultureInfo.InvariantCulture)).AppendLine(";");
            builder.Append(Indent4).AppendLine("}");
            builder.AppendLine();
        }

        builder.Append(Indent4).AppendLine("return null;");
        builder.Append(Indent3).AppendLine("}) ?? string.Empty;");
        builder.Append(Indent2).AppendLine("}");
        builder.Append(Indent).AppendLine("}");
    }

    private static string ParameterType(string type, string nullableMark)
        => string.Equals(type, "string", StringComparison.Ordinal) || string.Equals(type, "object", StringComparison.Ordinal) ? type + nullableMark : type;

    /// <summary>
    /// Turns a name into a valid C# identifier: the characters other than letters, digits, and underscores become underscores, a name that starts with a digit gets an underscore in front,
    /// and a keyword gets the '@' prefix.
    /// </summary>
    private static string ToIdentifier(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "_";

        StringBuilder sb = new(raw.Length + 1);
        if (raw[0] != '_' && !char.IsLetter(raw[0]))
            sb.Append('_');

        foreach (char c in raw)
            sb.Append(c == '_' || char.IsLetterOrDigit(c) ? c : '_');

        string name = sb.ToString();
        return CSharpKeywords.Contains(name) ? "@" + name : name;
    }

    /// <summary>
    /// Writes a string as a regular C# string literal.
    /// </summary>
    private static string ToLiteral(string value)
    {
        StringBuilder sb = new(value.Length + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': sb.Append("\\0"); break;
                default:
                    if (char.IsControl(c) || c == (char)0x2028 || c == (char)0x2029 || c == (char)0x85)
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    private static string EscapeXml(string value)
        => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");

    /// <summary>
    /// A problem found by the generator that does not stop the generation of the class. The generator reports it as a diagnostic.
    /// </summary>
    protected sealed class GeneratorMessage
    {
        internal GeneratorMessage(string id, bool isError, string message, string? filePath, int line, int column)
        {
            Id = id;
            IsError = isError;
            Message = message;
            FilePath = filePath;
            Line = line;
            Column = column;
        }

        /// <summary>Gets the id of the diagnostic.</summary>
        public string Id { get; }

        /// <summary>Gets a value indicating whether the problem is an error rather than a warning.</summary>
        public bool IsError { get; }

        /// <summary>Gets the text of the message.</summary>
        public string Message { get; }

        /// <summary>Gets the file, to which the message refers.</summary>
        public string? FilePath { get; }

        /// <summary>Gets the line (1-based; 0 when unknown).</summary>
        public int Line { get; }

        /// <summary>Gets the column (1-based; 0 when unknown).</summary>
        public int Column { get; }
    }

    private sealed class LogParameter
    {
        internal LogParameter(string name, string identifier, string type)
        {
            Name = name;
            Identifier = identifier;
            Type = type;
        }

        /// <summary>Gets the name of the placeholder, as it is written in the text; the name of the entry of the state.</summary>
        internal string Name { get; }

        /// <summary>Gets the name of the parameter.</summary>
        internal string Identifier { get; }

        /// <summary>Gets the type of the parameter, without the nullable mark.</summary>
        internal string Type { get; }
    }

    private sealed class LogMethod
    {
        internal LogMethod(TranslationEntry entry, string methodName, string level, int eventId, string eventName, bool hasException, List<LogParameter> parameters, string template, string? filePath, int line, int column)
        {
            Entry = entry;
            MethodName = methodName;
            Level = level;
            EventId = eventId;
            EventName = eventName;
            HasException = hasException;
            Parameters = parameters;
            Template = template;
            FilePath = filePath;
            Line = line;
            Column = column;
        }

        internal TranslationEntry Entry { get; }

        internal string MethodName { get; }

        internal string Level { get; }

        internal int EventId { get; }

        internal string EventName { get; }

        internal bool HasException { get; }

        internal List<LogParameter> Parameters { get; }

        internal string Template { get; }

        internal string? FilePath { get; }

        internal int Line { get; }

        internal int Column { get; }
    }
}
