// <copyright file="LanguageTagsTests.cs" company="Allied Bits Ltd.">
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

using Tlumach.Base;

namespace Tlumach.Tests
{
    /// <summary>
    /// Tests of the derivation of the language and of the fallback chain from the name of a culture, which replaces the culture data that the invariant globalization mode lacks.
    /// </summary>
    public class LanguageTagsTests
    {
        [Theory]
        [InlineData("de-AT", "de")]
        [InlineData("de", "de")]
        [InlineData("DE_at", "de")]
        [InlineData("zh-Hans-CN", "zh")]
        [InlineData("fil-PH", "fil")]
        [InlineData("", "")]
        public void LanguageIsFirstSubtag(string name, string expected)
        {
            Assert.Equal(expected, LanguageTags.GetLanguage(name));
        }

        [Theory]
        [InlineData("de-AT")]
        [InlineData("en-US")]
        [InlineData("pl")]
        [InlineData("sr-Latn-RS")]
        [InlineData("zh-Hans-CN")]
        [InlineData("fil-PH")]
        [InlineData("nb-NO")]
        public void LanguageMatchesCultureDataWhenAvailable(string name)
        {
            CultureInfo culture = new(name);
            Assert.Equal(culture.TwoLetterISOLanguageName, LanguageTags.GetLanguage(culture));
        }

        [Theory]
        [InlineData("zh-HANS-CN", "zh-Hans-CN|zh-Hans|zh")]
        [InlineData("de-AT", "de-AT|de")]
        [InlineData("sr-latn", "sr-Latn|sr")]
        [InlineData("es-419", "es-419|es")]
        [InlineData("en_us", "en_US|en")]
        [InlineData("fil", "fil")]
        [InlineData("", "")]
        public void FallbackNamesGoFromFullNameToLanguage(string name, string expected)
        {
            Assert.Equal(expected, string.Join("|", LanguageTags.GetFallbackNames(name)));
        }
    }
}
