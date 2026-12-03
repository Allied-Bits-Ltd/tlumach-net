// <copyright file="InvariantGlobalizationTests.cs" company="Allied Bits Ltd.">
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
using Tlumach.Validation;
using Tlumach.Web;

namespace Tlumach.InvariantTests
{
    /// <summary>
    /// Tests that run in the globalization-invariant mode of .NET (InvariantGlobalization=true, PredefinedCulturesOnly=false), where a culture carries only its name:
    /// TwoLetterISOLanguageName is "iv", Parent is the invariant culture, and CreateSpecificCulture returns the invariant culture.
    /// </summary>
    public class InvariantGlobalizationTests
    {
        private static readonly string TestData = Path.Combine(Tlumach.TestUtilities.TestDirectories.Project, "TestData");

        static InvariantGlobalizationTests()
        {
            JsonParser.Use();
        }

        [Fact]
        public void RunsInInvariantMode()
        {
            // If this fails, the project is not built in the invariant mode, and the other tests prove nothing
            CultureInfo culture = new("de-AT");
            Assert.Equal("iv", culture.TwoLetterISOLanguageName);
            Assert.Equal(string.Empty, culture.Parent.Name);
            Assert.Single(CultureInfo.GetCultures(CultureTypes.AllCultures));
        }

        [Fact]
        public void RegionalCultureFallsBackToLanguageThenToDefaultByFileNames()
        {
            using TranslationManager manager = Manager("Probe.jsoncfg");
            CultureInfo culture = new("de-AT");

            Assert.Equal("Servus", manager.GetValue("Hello", culture).Text);
            Assert.Equal("Willkommen", manager.GetValue("Welcome", culture).Text);
            Assert.Equal("Bye", manager.GetValue("Bye", culture).Text);
        }

        [Fact]
        public void RegionalCultureWithoutOwnFileUsesLanguageFile()
        {
            using TranslationManager manager = Manager("Probe.jsoncfg");
            CultureInfo culture = new("de-CH");

            Assert.Equal("Hallo", manager.GetValue("Hello", culture).Text);
            Assert.Equal("Bye", manager.GetValue("Bye", culture).Text);
        }

        [Fact]
        public void ScriptSubtagIsAStepOfTheChain()
        {
            using TranslationManager manager = Manager("Probe.jsoncfg");

            // .NET writes the script in upper case in the invariant mode ("zh-HANS-CN"); the name is normalized to find "Probe_zh-Hans.json"
            Assert.Equal("你好", manager.GetValue("Hello", new CultureInfo("zh-Hans-CN")).Text);
            Assert.Equal("Bye", manager.GetValue("Bye", new CultureInfo("zh-Hans-CN")).Text);
        }

        [Fact]
        public void TranslationsSectionWithLanguageKeys()
        {
            using TranslationManager manager = Manager("Configured.jsoncfg");

            Assert.Equal("Hallo", manager.GetValue("Hello", new CultureInfo("de-AT")).Text);
            Assert.Equal("Cześć", manager.GetValue("Hello", new CultureInfo("pl-PL")).Text);
            Assert.Equal("Bye", manager.GetValue("Bye", new CultureInfo("pl-PL")).Text);
            Assert.Equal("Hello", manager.GetValue("Hello", new CultureInfo("fr-FR")).Text);
        }

        [Fact]
        public void ListCulturesKeepsNeutralCultures()
        {
            using TranslationManager manager = Manager("Probe.jsoncfg");
            IList<string> files = manager.ListTranslationFiles(null, "Probe.json");

            IList<CultureInfo> cultures = TranslationManager.ListCultures(files);

            // CreateSpecificCulture would turn "de" into the invariant culture in this mode; the neutral culture is kept instead
            Assert.Equal(["de", "de-AT", "zh-Hans"], cultures.Select(c => LanguageTags.Normalize(c.Name)).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(cultures, c => c.Name.Length == 0);
        }

        [Theory]
        [InlineData(1, "1 plik")]
        [InlineData(2, "2 pliki")]
        [InlineData(5, "5 plików")]
        [InlineData(22, "22 pliki")]
        [InlineData(25, "25 plików")]
        public void PluralRulesFollowLanguageOfName(int count, string expected)
        {
            TranslationEntry entry = new("Files", "{count, plural, one{# plik} few{# pliki} many{# plików} other{# pliku}}") { ContainsPlaceholders = true };

            Assert.Equal(expected, entry.ProcessTemplatedValue(new CultureInfo("pl-PL"), TextFormat.Arb, new Dictionary<string, object?> { ["count"] = count }));
        }

        [Fact]
        public void NumbersAreFormattedWithInvariantData()
        {
            // The culture has no data, so the decimal separator is that of the invariant culture; this is documented
            TranslationEntry entry = new("Value", "{value:N1}") { ContainsPlaceholders = true };

            Assert.Equal("1,234.5", entry.ProcessTemplatedValue(new CultureInfo("de-AT"), TextFormat.DotNet, new Dictionary<string, object?> { ["value"] = 1234.5 }));
        }

        [Fact]
        public void ValidationFindsTranslationsByFileName()
        {
            ConfigurationValidationReport report = TranslationValidator.ValidateConfiguration(Path.Combine(TestData, "Probe.jsoncfg"), isGeneratorInput: false, TestData);

            Assert.Equal(4, report.Files.Count);
            Assert.DoesNotContain(report.Messages, m => m.Severity == ValidationSeverity.Error || m.Code == ValidationCodes.UnknownLocale);
            Assert.Contains(report.Messages, m => m.Code == ValidationCodes.KeyMissingFromTranslation && m.FilePath!.EndsWith("Probe_de.json", StringComparison.Ordinal));
        }

        [Fact]
        public void WebCultureOptionsMatchByLanguage()
        {
            TlumachCultureOptions options = new() { SupportedCultures = [new CultureInfo("en"), new CultureInfo("de")] };

            Assert.Equal("de", options.FindSupportedCulture(new CultureInfo("de-AT"))?.Name);
            Assert.Equal("de", options.FindSupportedCulture("de-CH")?.Name);
            Assert.Null(options.FindSupportedCulture(new CultureInfo("fr-FR")));
        }

        private static TranslationManager Manager(string configFile)
        {
            TranslationManager manager = new(Path.Combine(TestData, configFile))
            {
                LoadFromDisk = true,
                TranslationsDirectory = TestData,
            };

            return manager;
        }
    }
}
