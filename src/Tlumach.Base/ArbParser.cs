// <copyright file="ArbParser.cs" company="Allied Bits Ltd.">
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

using System.Text;
using System.Text.Json;

#if GENERATOR
namespace Tlumach.Generator
#else
namespace Tlumach.Base
#endif
{
#pragma warning disable CA1510 // Use 'ArgumentNullException.ThrowIfNull' instead of explicitly throwing a new exception instance

    /// <summary>
    /// This class is used for internal needs. Applications work with <seealso cref="Placeholder"/> class instances instead.
    /// </summary>
    public class ArbPlaceholder : Placeholder
    {
        public ArbPlaceholder(string name)
            : base(name)
        {
        }

        internal void SetType(string type)
        {
            Type = type;
        }

        internal void SetFormat(string format)
        {
            Format = format;
        }

        internal void SetExample(string example)
        {
            Example = example;
        }
    }

    /// <summary>
    /// A parser for files in Arb format (JSON with extra features).
    /// </summary>
    public class ArbParser : BaseJsonParser
    {
        private const string ARB_KEY_LOCALE = "@@locale";
        private const string ARB_KEY_GLOBAL_CONTEXT = "@@context";
        private const string ARB_KEY_LAST_MODIFIED = "@@last_modified";
        private const string ARB_KEY_AUTHOR = "@@author";
        private const string ARB_KEY_DESCRIPTION = "description";
        private const string ARB_KEY_TYPE = "type";
        private const string ARB_KEY_CONTEXT = "context";
        private const string ARB_KEY_SOURCE_TEXT = "source_text";
        private const string ARB_KEY_SCREEN = "screen";
        private const string ARB_KEY_VIDEO = "video";
        private const string ARB_KEY_PLACEHOLDERS = "placeholders";
        private const string ARB_CUSTOM_PROPERTY_PREFIX = "x-";
        private const string ARB_KEY_FORMAT = "format";
        private const string ARB_KEY_EXAMPLE = "example";
        private const string ARB_KEY_OPTIONAL_PARAMETERS = "optionalParameters";

        /// <summary>
        /// Gets or sets the text processing mode to use when decoding potentially escaped strings and when recognizing template strings in translation entries.
        /// </summary>
        public static TextFormat TextProcessingMode { get; set; }

        static ArbParser()
        {
            TextProcessingMode = TextFormat.Arb;

            // We register the parser for both configuration files and translation files.
            // This approach enables us to use configuration and translations in different formats.
            FileFormats.RegisterConfigParser(".arbcfg", Factory);
            FileFormats.RegisterParser(".arb", Factory);
        }

        /// <summary>
        /// Initializes the parser class, making it available for use.
        /// </summary>
        public static void Use()
        {
            // The role of this method is just to exist so that calling it executes a static constructor of this class.
        }

        /// <summary>
        /// Used for internal needs.
        /// </summary>
        /// <returns>The effective text processing mode.</returns>
        protected override TextFormat GetTextProcessingMode()
        {
            return TextProcessingMode;
        }

        /// <summary>
        /// Checks whether this parser can handle a translation file with the given extension.
        /// <para>This method is not used for configuration files.</para>
        /// </summary>
        /// <param name="fileExtension">The extension to check.</param>
        /// <returns><see langword="true"/> if the extension is supported and <see langword="false"/> otherwise.</returns>
        public override bool CanHandleExtension(string fileExtension)
        {
            return !string.IsNullOrEmpty(fileExtension) && fileExtension.Equals(".arb", StringComparison.OrdinalIgnoreCase);
        }

        private static BaseParser Factory() => new ArbParser();

        /// <summary>
        /// Extracts placeholder definitions from a JSON object and stores them in the translation entry.
        /// </summary>
        /// <param name="entry">The entry to put the definitions to.</param>
        /// <param name="jsonObj">The object to extract definitions from.</param>
        private static void InternalProcessEntryPlaceholderDefinitions(TranslationEntry entry, JsonElement jsonObj)
        {
            foreach (var prop in jsonObj.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.Object))
            {
                string name = prop.Name.Trim();
                InternalAddSinglePlaceholderDefinition(entry, name, prop.Value);
            }
        }

        private static void InternalAddSinglePlaceholderDefinition(TranslationEntry entry, string placeholderName, JsonElement jsonObj)
        {
            ArbPlaceholder placeholder = new(placeholderName);

            // Collect main and unrecognized parameters
            foreach (var prop in jsonObj.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.String))
            {
                string key = prop.Name.Trim();
                string? value = prop.Value.ToString();

                if (key.Equals(ARB_KEY_TYPE, StringComparison.OrdinalIgnoreCase))
                    placeholder.SetType(value);
                else
                if (key.Equals(ARB_KEY_FORMAT, StringComparison.OrdinalIgnoreCase))
                    placeholder.SetFormat(value);
                else
                if (key.Equals(ARB_KEY_EXAMPLE, StringComparison.OrdinalIgnoreCase))
                    placeholder.SetExample(value);
                else
                    placeholder.Properties[key] = value;
            }

            // Collect optional parameters
            foreach (var prop in jsonObj.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.Object && p.Name.Trim().Equals(ARB_KEY_OPTIONAL_PARAMETERS, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var childProp in prop.Value.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.String))
                {
                    string key = childProp.Name.Trim();
                    string value = childProp.Value.GetString() ?? string.Empty;
                    placeholder.OptionalParameters[key] = value;
                }
            }

            // Add new placeholder to the entry
            entry.AddPlaceholder(placeholder);
        }

        protected override TranslationTree? InternalLoadTranslationStructure(string content, TextFormat? textProcessingMode)
        {
            if (textProcessingMode is not null)
                ArbParser.TextProcessingMode = textProcessingMode.Value;
            return base.InternalLoadTranslationStructure(content, textProcessingMode);
        }

        private void InternalEnumerateStringPropertiesOfJSONObject(JsonElement jsonObj, Translation translation, string groupName, TextFormat? textProcessingMode)
        {
            foreach (var prop in jsonObj.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.String))
            {
                TranslationEntry? entry;
                string key;

                string? escapedValue = null;
                string? value;
                string? target = null;
                string? reference = null;
                bool isTemplated = false;

                key = prop.Name.Trim();

                // pick custom attributes of the translation file
                if (key.StartsWith("@@x-", StringComparison.Ordinal) && key.Length > 4)
                {
                    value = prop.Value.GetString() ?? string.Empty;
                    translation.CustomProperties.Add(key.Substring(4), value);
                    continue;
                }
#pragma warning disable CA1307 // '...' has a method overload that takes a 'StringComparison' parameter. Replace this call ... for clarity of intent.
                int atIdx = key.IndexOf('@');
#pragma warning restore CA1307 // '...' has a method overload that takes a 'StringComparison' parameter. Replace this call ... for clarity of intent.

                if (atIdx == 0)
                {
                    continue;
                }
                else
                if (atIdx > 0 && atIdx < key.Length - 1) // the key contains a target for HTML
                {
                    target = key.Substring(atIdx + 1);
                    key = key.Substring(0, atIdx);
                }

                if (!string.IsNullOrEmpty(groupName))
                    key = groupName + "." + key;

                value = prop.Value.GetString();

                if (value is not null && IsReference(value))
                {
                    reference = value.Substring(1).Trim();
                    value = null;
                }

                if (value is not null)
                {
                    isTemplated = IsTemplatedText(value, textProcessingMode);
                    if (TextProcessingMode == TextFormat.BackslashEscaping || TextProcessingMode == TextFormat.DotNet)
                    {
                        escapedValue = value;
                        value = Utils.UnescapeString(value);
                    }
                }

                // Pick an existing entry ...
                if (translation.TryGetValue(key, out entry))
                {
                    // Report duplicate entries but not always:
                    // we might have pre-allocated the entry if its properties object came before it for some reason.
                    if (!(entry.Text is null && entry.Reference is null))
                        throw new GenericParserException($"Duplicate key '{key}' specified in the translation file");
                    else
                    {
                        entry.Text = value;
                        entry.EscapedText = escapedValue;
                    }
                }
                else
                {
                    // ... or add a new one
                    entry = new(key, value, escapedText: escapedValue, reference: null);
                    translation.Add(key.ToUpperInvariant(), entry);
                }

                entry.ContainsPlaceholders = isTemplated;
                entry.Reference = reference;
                entry.Target = target;
            }
        }

        private void InternalEnumerateObjectPropertiesOfJSONObject(JsonElement jsonObj, Translation translation, string groupName, TextFormat? textProcessingMode)
        {
            foreach (var prop in jsonObj.EnumerateObject().Where(static p => p.Value.ValueKind == JsonValueKind.Object))
            {
                TranslationEntry? entry;
                string key;

                string name = prop.Name.Trim();

                var jsonChild = prop.Value;

                // Process objects that contain properties of the entries
                if (name.Length > 0 && name[0] == '@')
                {
                    if (name.Length == 1)
                        continue;

                    name = name.Substring(1); // Strip leading @

                    // Determine the key of the entry
                    key = (!string.IsNullOrEmpty(groupName)) ? groupName + "." + name : name;

                    // Locate an entry, to which the properties belong. If the entry is not found, add one.
                    if (!translation.TryGetValue(key, out entry))
                        entry = new TranslationEntry(key, text: string.Empty, reference: null);

                    ApplyEntryMetadataFromJsonObject(entry, jsonChild);
                }
                else
                {
                    // We have a group - use recursive handling
                    InternalLoadTranslationEntriesFromJSON(jsonChild, translation, (!string.IsNullOrEmpty(groupName)) ? groupName + "." + name : name, textProcessingMode);
                }
            }
        }

        /// <summary>
        /// Applies the metadata properties found in an ARB <c>@key</c> JSON object onto an existing translation entry.
        /// Recognised string properties are <see cref="ARB_KEY_DESCRIPTION"/>, <see cref="ARB_KEY_TYPE"/>, <see cref="ARB_KEY_CONTEXT"/>,
        /// <see cref="ARB_KEY_SOURCE_TEXT"/>, <see cref="ARB_KEY_SCREEN"/>, <see cref="ARB_KEY_VIDEO"/>;
        /// the <see cref="ARB_KEY_PLACEHOLDERS"/> object is delegated to <see cref="InternalProcessEntryPlaceholderDefinitions"/>.
        /// </summary>
        /// <param name="entry">The translation entry to populate.</param>
        /// <param name="metadataObj">The JSON object that holds the metadata properties (the value of an <c>@key</c> property).</param>
        private static void ApplyEntryMetadataFromJsonObject(TranslationEntry entry, JsonElement metadataObj)
        {
            foreach (var childProp in metadataObj.EnumerateObject())
            {
                string childPropName = childProp.Name.Trim();

                // Custom metadata ("x-" prefix, as ARB recommends for the attributes that are not a part of the specification), such as the logging metadata used by the generator
                if (childPropName.StartsWith(ARB_CUSTOM_PROPERTY_PREFIX, StringComparison.OrdinalIgnoreCase))
                {
                    string? customValue = childProp.Value.ValueKind switch
                    {
                        JsonValueKind.String => childProp.Value.GetString(),
                        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => childProp.Value.GetRawText(),
                        _ => null,
                    };

                    if (customValue is not null)
                        entry.SetCustomProperty(childPropName, customValue);

                    continue;
                }

                if (childProp.Value.ValueKind == JsonValueKind.String)
                {
                    if (childPropName.Equals(ARB_KEY_DESCRIPTION, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Description = childProp.Value.GetString();
                    }
                    else
                    if (childPropName.Equals(ARB_KEY_TYPE, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Type = childProp.Value.GetString();
                    }
                    else
                    if (childPropName.Equals(ARB_KEY_CONTEXT, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Context = childProp.Value.GetString();
                    }
                    else
                    if (childPropName.Equals(ARB_KEY_SOURCE_TEXT, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.SourceText = childProp.Value.GetString();
                    }
                    else
                    if (childPropName.Equals(ARB_KEY_SCREEN, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Screen = childProp.Value.GetString();
                    }
                    else
                    if (childPropName.Equals(ARB_KEY_VIDEO, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.Video = childProp.Value.GetString();
                    }
                }
                else
                if (childPropName.Equals(ARB_KEY_PLACEHOLDERS, StringComparison.OrdinalIgnoreCase) && childProp.Value.ValueKind == JsonValueKind.Object)
                {
                    InternalProcessEntryPlaceholderDefinitions(entry, childProp.Value);
                }
            }
        }

        protected override Translation InternalLoadTranslationEntriesFromJSON(JsonElement jsonObj, Translation? translation, string groupName, TextFormat? textProcessingMode)
        {
            // When processing the top level, pick the metadata (locale, context, author, last modified) values if they are present
            if (translation is null)
            {
                JsonElement jsonValue;

                string? locale = null;
                string? context = null;
                string? value = null;

                if (jsonObj.TryGetProperty(ARB_KEY_LOCALE, out jsonValue))
                    locale = jsonValue.GetString()?.Trim();

                if (jsonObj.TryGetProperty(ARB_KEY_GLOBAL_CONTEXT, out jsonValue))
                    context = jsonValue.GetString()?.Trim();
                translation = new Translation(locale, context, KeepEntryOrder);

                if (jsonObj.TryGetProperty(ARB_KEY_AUTHOR, out jsonValue))
                    value = jsonValue.GetString()?.Trim();
                translation.Author = value;

                if (jsonObj.TryGetProperty(ARB_KEY_LAST_MODIFIED, out jsonValue))
                {
                    translation.LastModified = Utils.ParseDateISO8601(jsonValue.GetString()?.Trim());
                }
            }

            // Enumerate string properties
            InternalEnumerateStringPropertiesOfJSONObject(jsonObj, translation, groupName, textProcessingMode);

            // Enumerate JSON properties that are objects - they either contain extra information about entries or they are child groups
            InternalEnumerateObjectPropertiesOfJSONObject(jsonObj, translation, groupName, textProcessingMode);

            return translation;
        }

        protected internal override bool? ShouldSkipStringProperty(string key)
        {
            if (key?.Length > 0)
                return key[0] == '@';
            else
                return null;
        }

        protected internal override bool? ShouldSkipObjectProperty(string key)
        {
            if (key?.Length > 0)
                return key[0] == '@';
            else
                return null;
        }

        protected override Translation? LoadTranslationWithLocations(string translationText, System.Globalization.CultureInfo? culture, TextFormat? textProcessingMode)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(translationText);
            long[] byteLineStarts = BuildByteLineStartsTable(utf8);

            // DOM pre-pass: capture all translation-level metadata and per-entry @key metadata objects.
            // The JsonDocument must stay alive for the lifetime of the streaming pass below because the
            // JsonElement values stored in metadataDict reference its backing memory.
            string? locale = null;
            string? context = null;
            string? author = null;
            DateTime? lastModified = null;
            Dictionary<string, string>? customProperties = null;
            Dictionary<string, JsonElement>? metadataDict = null;
            JsonDocument? doc = null;

            try
            {
                doc = JsonDocument.Parse(translationText);
                var root = doc.RootElement;

                if (root.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in root.EnumerateObject())
                    {
                        string name = prop.Name.Trim();
                        if (name.Length == 0)
                            continue;

                        if (prop.Value.ValueKind == JsonValueKind.String)
                        {
                            // Translation-level @@ properties and @@x-* custom properties
                            if (name.Equals(ARB_KEY_LOCALE, StringComparison.Ordinal))
                            {
                                locale = prop.Value.GetString()?.Trim();
                            }
                            else if (name.Equals(ARB_KEY_GLOBAL_CONTEXT, StringComparison.Ordinal))
                            {
                                context = prop.Value.GetString()?.Trim();
                            }
                            else if (name.Equals(ARB_KEY_AUTHOR, StringComparison.Ordinal))
                            {
                                author = prop.Value.GetString()?.Trim();
                            }
                            else if (name.Equals(ARB_KEY_LAST_MODIFIED, StringComparison.Ordinal))
                            {
                                lastModified = Utils.ParseDateISO8601(prop.Value.GetString()?.Trim());
                            }
                            else if (name.StartsWith("@@x-", StringComparison.Ordinal) && name.Length > 4)
                            {
                                customProperties ??= new Dictionary<string, string>(StringComparer.Ordinal);
                                customProperties[name.Substring(4)] = prop.Value.GetString() ?? string.Empty;
                            }
                        }
                        else if (prop.Value.ValueKind == JsonValueKind.Object && name[0] == '@' && name.Length > 1)
                        {
                            // @key metadata object — store under stripped name for case-insensitive lookup
                            string stripped = name.Substring(1);
                            metadataDict ??= new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                            metadataDict[stripped] = prop.Value;
                        }
                    }
                }
            }
#pragma warning disable CA1031 // Do not catch general exception types
            catch
#pragma warning restore CA1031 // Do not catch general exception types
            {
                // If the DOM parse fails, continue; the streaming reader will surface the error.
                doc?.Dispose();
                doc = null;
            }

            try
            {
                var translation = new Translation(locale, context, KeepEntryOrder) { Author = author };
                if (lastModified.HasValue)
                    translation.LastModified = lastModified;
                if (customProperties is not null)
                {
                    foreach (var kvp in customProperties)
                        translation.CustomProperties[kvp.Key] = kvp.Value;
                }

                var readerOptions = new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
                var reader = new Utf8JsonReader(utf8, readerOptions);

                // Consume root StartObject
                if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                    return translation;

                string? pendingKeyName = null;
                long pendingKeyByteOffset = 0;

                while (reader.Read())
                {
                    switch (reader.TokenType)
                    {
                        case JsonTokenType.PropertyName:
                            pendingKeyName = reader.GetString()?.Trim();
                            pendingKeyByteOffset = reader.TokenStartIndex + 1; // skip opening "
                            break;

                        case JsonTokenType.String when pendingKeyName != null:
                        {
                            string rawKey = pendingKeyName;
                            pendingKeyName = null;

                            // Skip @-prefixed metadata strings (@@locale, @@context, @@author, @@last_modified,
                            // @@x-* custom properties — already captured by the DOM pre-pass above).
                            if (rawKey.Length > 0 && rawKey[0] == '@')
                                break;

                            // Handle "key@target" syntax (HTML target)
                            string? target = null;
#pragma warning disable CA1307
                            int atIdx = rawKey.IndexOf('@');
#pragma warning restore CA1307
                            string key = rawKey;
                            if (atIdx > 0 && atIdx < rawKey.Length - 1)
                            {
                                target = rawKey.Substring(atIdx + 1);
                                key = rawKey.Substring(0, atIdx);
                            }

                            if (translation.TryGetValue(key, out _))
                                throw new GenericParserException($"Duplicate key '{key}' specified in the translation file");

                            var (line, col) = GetLineAndColumnFromByteOffset(byteLineStarts, pendingKeyByteOffset);
                            var location = new KeyLocation(line, col, (int)pendingKeyByteOffset);

                            string? value = reader.GetString();
                            string? reference = null;
                            string? escapedValue = null;
                            bool isTemplated = false;

                            if (value is not null && IsReference(value))
                            {
                                reference = value.Substring(1).Trim();
                                value = null;
                            }

                            if (value is not null)
                            {
                                isTemplated = IsTemplatedText(value, textProcessingMode);
                                if (TextProcessingMode == TextFormat.BackslashEscaping || TextProcessingMode == TextFormat.DotNet)
                                {
                                    escapedValue = value;
                                    value = Utils.UnescapeString(value);
                                }
                            }

                            var entry = new TranslationEntry(key, value, escapedText: escapedValue, reference: reference, keyLocation: location);
                            entry.ContainsPlaceholders = isTemplated;
                            entry.Target = target;
                            translation.Add(key.ToUpperInvariant(), entry);

                            // Apply per-entry @key metadata captured by the DOM pre-pass (description, type,
                            // context, source_text, screen, video, placeholders).
                            if (metadataDict is not null && metadataDict.TryGetValue(key, out var metadataObj))
                                ApplyEntryMetadataFromJsonObject(entry, metadataObj);
                            break;
                        }

                        case JsonTokenType.StartObject when pendingKeyName != null:
                        {
                            // Skip @-prefixed metadata objects entirely (already captured by the DOM pre-pass).
                            // Non-@ object means a group — also skipped (ARB is typically flat).
                            pendingKeyName = null;
                            reader.Skip();
                            break;
                        }

                        case JsonTokenType.EndObject:
                            return translation;

                        default:
                            pendingKeyName = null;
                            break;
                    }
                }

                return translation;
            }
            finally
            {
                doc?.Dispose();
            }
        }
    }
}
