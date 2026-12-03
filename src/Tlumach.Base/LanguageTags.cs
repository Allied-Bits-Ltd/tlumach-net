// <copyright file="LanguageTags.cs" company="Allied Bits Ltd.">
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
namespace Tlumach.Generator
#else
namespace Tlumach.Base
#endif
{
    /// <summary>
    /// Derives the language and the fallback chain of a culture from its name alone.
    /// <para>Tlumach uses these methods instead of <see cref="CultureInfo.TwoLetterISOLanguageName"/> and <see cref="CultureInfo.Parent"/>, because in the globalization-invariant mode of .NET
    /// (<c>InvariantGlobalization</c>, or <c>DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1</c>) a culture carries only its name: <see cref="CultureInfo.TwoLetterISOLanguageName"/> returns "iv" for every culture
    /// and <see cref="CultureInfo.Parent"/> is the invariant culture. When culture data is available, the results are the same as those of the culture data.</para>
    /// </summary>
    public static class LanguageTags
    {
        private static readonly char[] Separators = ['-', '_'];

        /// <summary>
        /// Returns the language of the culture: the first subtag of its name, lower-cased (e.g., "de" for "de-AT", "zh" for "zh-Hans-CN", "fil" for "fil-PH").
        /// </summary>
        /// <param name="culture">The culture.</param>
        /// <returns>The language, or an empty string for the invariant culture.</returns>
        public static string GetLanguage(CultureInfo culture)
        {
#pragma warning disable CA1510 // Use 'ArgumentNullException.ThrowIfNull' instead of explicitly throwing a new exception instance
            if (culture is null)
                throw new ArgumentNullException(nameof(culture));
#pragma warning restore CA1510

            return GetLanguage(culture.Name);
        }

        /// <summary>
        /// Returns the language of the culture with the given name: the part before the first '-' or '_', lower-cased (e.g., "de" for "de-AT" or "de_AT").
        /// </summary>
        /// <param name="cultureName">The name of the culture.</param>
        /// <returns>The language, or an empty string when the name is empty.</returns>
        public static string GetLanguage(string? cultureName)
        {
            if (string.IsNullOrEmpty(cultureName))
                return string.Empty;

            int separator = cultureName!.IndexOfAny(Separators);
            string language = separator < 0 ? cultureName : cultureName.Substring(0, separator);
#pragma warning disable CA1308 // Normalize strings to uppercase: language subtags are lower-case by convention (BCP 47)
            return language.ToLowerInvariant();
#pragma warning restore CA1308
        }

        /// <summary>
        /// Normalizes the case of the subtags of a culture name as BCP 47 recommends and as .NET writes the names of predefined cultures: the language in lower case, a four-letter script with an initial capital,
        /// and a two-letter or three-digit region in upper case (e.g., "zh-HANS-CN" becomes "zh-Hans-CN"). In the invariant mode, .NET keeps the case in which the name was given (and writes a script in upper case),
        /// which this method undoes. The '_' separator is kept as it is.
        /// </summary>
        /// <param name="cultureName">The name of the culture.</param>
        /// <returns>The normalized name.</returns>
        public static string Normalize(string? cultureName)
        {
            if (string.IsNullOrEmpty(cultureName))
                return string.Empty;

#pragma warning disable CA1308 // Normalize strings to uppercase: language and script subtags are lower-case by convention (BCP 47)
            StringBuilder builder = new(cultureName!.Length);
            int start = 0;
            int index = 0;
            while (start <= cultureName.Length)
            {
                int end = cultureName.IndexOfAny(Separators, start);
                if (end < 0)
                    end = cultureName.Length;

                string subtag = cultureName.Substring(start, end - start);
                if (index == 0)
                    builder.Append(subtag.ToLowerInvariant());
                else
                if (subtag.Length == 4 && IsAsciiLetters(subtag))
                    builder.Append(char.ToUpperInvariant(subtag[0])).Append(subtag.Substring(1).ToLowerInvariant());
                else
                if ((subtag.Length == 2 && IsAsciiLetters(subtag)) || (subtag.Length == 3 && IsAsciiDigits(subtag)))
                    builder.Append(subtag.ToUpperInvariant());
                else
                    builder.Append(subtag);

                if (end < cultureName.Length)
                    builder.Append(cultureName[end]);

                start = end + 1;
                index++;
            }

#pragma warning restore CA1308
            return builder.ToString();
        }

        /// <summary>
        /// Returns the names, under which the translations for the culture are looked for, from the most specific to the least specific one: the full name (normalized), then the name without its last subtag,
        /// and so on down to the language (e.g., "zh-Hans-CN", "zh-Hans", "zh"). The default translation, which follows the language, is not included.
        /// </summary>
        /// <param name="culture">The culture.</param>
        /// <returns>The names. For the invariant culture, the list is empty.</returns>
        public static IList<string> GetFallbackNames(CultureInfo culture)
        {
#pragma warning disable CA1510 // Use 'ArgumentNullException.ThrowIfNull' instead of explicitly throwing a new exception instance
            if (culture is null)
                throw new ArgumentNullException(nameof(culture));
#pragma warning restore CA1510

            return GetFallbackNames(culture.Name);
        }

        /// <summary>
        /// Returns the names, under which the translations for the culture with the given name are looked for, from the most specific to the least specific one: the full name (normalized), then the name without
        /// its last subtag, and so on down to the language (e.g., "zh-Hans-CN", "zh-Hans", "zh"). The default translation, which follows the language, is not included.
        /// </summary>
        /// <param name="cultureName">The name of the culture.</param>
        /// <returns>The names. For an empty name, the list is empty.</returns>
        public static IList<string> GetFallbackNames(string? cultureName)
        {
            List<string> result = [];
            string name = Normalize(cultureName);
            while (name.Length > 0)
            {
                result.Add(name);

                int separator = name.LastIndexOfAny(Separators);
                if (separator <= 0)
                    break;

                name = name.Substring(0, separator);
            }

            return result;
        }

        private static bool IsAsciiLetters(string value)
        {
            foreach (char c in value)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                    return false;
            }

            return true;
        }

        private static bool IsAsciiDigits(string value)
        {
            foreach (char c in value)
            {
                if (c < '0' || c > '9')
                    return false;
            }

            return true;
        }
    }
}
