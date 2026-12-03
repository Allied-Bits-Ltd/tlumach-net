// <copyright file="BaseXMLParser.cs" company="Allied Bits Ltd.">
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
using System.Xml;
using System.Xml.Linq;

#if GENERATOR
namespace Tlumach.Generator
#else
namespace Tlumach.Base
#endif
{
    public abstract class BaseXMLParser : BaseParser
    {
        // "xml" namespace is special: must be explicitly referenced
        protected static readonly XNamespace CXmlNamespace = "http://www.w3.org/XML/1998/namespace";

        public override Translation? LoadTranslation(string translationText, CultureInfo? culture, TextFormat? textProcessingMode)
        {
            if (PopulateKeyLocations)
                return LoadTranslationWithLocations(translationText, culture, textProcessingMode);

            try
            {
                XDocument doc = XDocument.Load(new StringReader(translationText));

                XElement? root = doc.Root;

                if (root is null)
                    throw new GenericParserException("The translation file has no XML root node.");

                return InternalLoadTranslationEntriesFromXML(root, culture, null, string.Empty, textProcessingMode);
            }
            catch (XmlException ex)
            {
                int pos = GetAbsolutePosition(translationText, ex.LineNumber, ex.LinePosition);
                throw new TextParseException(ex.Message, pos, pos, ex.LineNumber, ex.LinePosition);
            }
            catch (Exception ex)
            {
                throw new GenericParserException("Parsing of the translation has failed", ex);
            }
        }

        /// <summary>
        /// Parses the translation using a streaming XML reader that captures exact key positions.
        /// Called when <see cref="BaseParser.PopulateKeyLocations"/> is <see langword="true"/>.
        /// </summary>
        protected virtual Translation? LoadTranslationWithLocations(string translationText, CultureInfo? culture, TextFormat? textProcessingMode)
            => throw new NotSupportedException($"Key location tracking is not implemented for {GetType().Name}.");

        protected internal abstract Translation InternalLoadTranslationEntriesFromXML(XElement parentNode, CultureInfo? culture, Translation? translation, string groupName, TextFormat? textProcessingMode);

        public override TranslationConfiguration? ParseConfiguration(string fileContent, Assembly? assembly)
        {
            try
            {
                XDocument doc = XDocument.Load(new StringReader(fileContent));

                if (doc.Root is null)
                    throw new GenericParserException("The configuration file has no XML root node.");

                string? defaultFile = doc.Root.Element(TranslationConfiguration.KEY_DEFAULT_FILE)?.Value.Trim();
                // the alias was advertised by the documentation and may still be present in existing configuration files
                string? defaultLocale = (doc.Root.Element(TranslationConfiguration.KEY_DEFAULT_LOCALE) ?? doc.Root.Element(TranslationConfiguration.KEY_DEFAULT_LOCALE_ALIAS))?.Value.Trim();
                string? generatedNamespace = doc.Root.Element(TranslationConfiguration.KEY_GENERATED_NAMESPACE)?.Value.Trim();
                string? generatedClassName = doc.Root.Element(TranslationConfiguration.KEY_GENERATED_CLASS)?.Value.Trim();
                string? textProcessingModeStr = doc.Root.Element(TranslationConfiguration.KEY_TEXT_PROCESSING_MODE)?.Value.Trim();
                string? delayedUnitCreationStr = doc.Root.Element(TranslationConfiguration.KEY_DELAYED_UNITS_CREATION)?.Value.Trim();
                string? onlyDeclareKeysStr = doc.Root.Element(TranslationConfiguration.KEY_ONLY_DECLARE_KEYS)?.Value.Trim();
                string? createFilledMethodsStr = doc.Root.Element(TranslationConfiguration.KEY_CREATE_FILLED_METHODS)?.Value.Trim();
                string? createStringAccessorsStr = doc.Root.Element(TranslationConfiguration.KEY_CREATE_STRING_ACCESSORS)?.Value.Trim();
                string? stringAccessorsClass = doc.Root.Element(TranslationConfiguration.KEY_STRING_ACCESSORS_CLASS)?.Value.Trim();
                string? stringAccessorsCulture = doc.Root.Element(TranslationConfiguration.KEY_STRING_ACCESSORS_CULTURE)?.Value.Trim();
                string? createLoggerMethodsStr = doc.Root.Element(TranslationConfiguration.KEY_CREATE_LOGGER_METHODS)?.Value.Trim();
                string? loggerMethodsClass = doc.Root.Element(TranslationConfiguration.KEY_LOGGER_METHODS_CLASS)?.Value.Trim();

                TextFormat textProcessingMode = DecodeTextProcessingMode(textProcessingModeStr) ?? GetTextProcessingMode();

                TranslationConfiguration result = new TranslationConfiguration(assembly, defaultFile ?? string.Empty, generatedNamespace, generatedClassName, defaultLocale, textProcessingMode, "true".Equals(delayedUnitCreationStr, StringComparison.OrdinalIgnoreCase), "true".Equals(onlyDeclareKeysStr, StringComparison.OrdinalIgnoreCase), "true".Equals(createFilledMethodsStr, StringComparison.OrdinalIgnoreCase), "true".Equals(createStringAccessorsStr, StringComparison.OrdinalIgnoreCase), stringAccessorsClass, stringAccessorsCulture, "true".Equals(createLoggerMethodsStr, StringComparison.OrdinalIgnoreCase), loggerMethodsClass);

                if (string.IsNullOrEmpty(defaultFile))
                    return result;

                XElement? translationsNode = doc.Root.Element(TranslationConfiguration.KEY_SECTION_TRANSLATIONS);

                // If the configuration contains the Translations section, parse it
                if (translationsNode is not null)
                {
                    // Enumerate nodes
                    foreach (var item in translationsNode.Elements())
                    {
                        if (!item.Name.ToString().Equals(TranslationConfiguration.KEY_LOCALE, StringComparison.OrdinalIgnoreCase))
                            throw new GenericParserException($"Unexpected '{item.Name}' tag in the '{TranslationConfiguration.KEY_SECTION_TRANSLATIONS}' sections");

                        string? lang = item.Attribute(TranslationConfiguration.KEY_ATTR_NAME)?.Value.Trim();

                        if (string.IsNullOrEmpty(lang))
                            throw new GenericParserException($"The '{TranslationConfiguration.KEY_ATTR_NAME}' attribute is missing from the '{TranslationConfiguration.KEY_LOCALE}' node");

                        if (lang!.Equals(TranslationConfiguration.KEY_TRANSLATION_ASTERISK, StringComparison.Ordinal))
                            lang = TranslationConfiguration.KEY_TRANSLATION_OTHER;
                        else
                            lang = lang.ToUpperInvariant();

                        if (result.Translations.ContainsKey(lang))
                            throw new GenericParserException($"Duplicate translation reference '{item.Attribute(TranslationConfiguration.KEY_ATTR_NAME)?.Value}' specified in the list of translations");

                        string value = item.Value.ToString().Trim();
                        result.Translations.Add(lang, value);
                    }
                }

                return result;
            }
            catch (XmlException ex)
            {
                int pos = GetAbsolutePosition(fileContent, ex.LineNumber, ex.LinePosition);
                throw new TextParseException(ex.Message, pos, pos, ex.LineNumber, ex.LinePosition);
            }
            catch (Exception ex)
            {
                throw new GenericParserException("Parsing of configuration has failed", ex);
            }
        }
    }
}
