// <copyright file="PluralRulesTests.cs" company="Allied Bits Ltd.">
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
    /// Tests of the CLDR plural rules and of their use by the ICU <c>plural</c> and <c>selectordinal</c> arguments.
    /// </summary>
    [Trait("Category", "Plurals")]
    public class PluralRulesTests
    {
        [Theory]
        [InlineData("en", 0, "other")]
        [InlineData("en", 1, "one")]
        [InlineData("en", 2, "other")]
        [InlineData("en", 5, "other")]
        [InlineData("de", 1, "one")]
        [InlineData("fr", 0, "one")]
        [InlineData("fr", 1, "one")]
        [InlineData("fr", 2, "other")]
        [InlineData("fr", 1000000, "many")]
        [InlineData("pl", 1, "one")]
        [InlineData("pl", 2, "few")]
        [InlineData("pl", 5, "many")]
        [InlineData("pl", 12, "many")]
        [InlineData("pl", 22, "few")]
        [InlineData("pl", 25, "many")]
        [InlineData("uk", 1, "one")]
        [InlineData("uk", 21, "one")]
        [InlineData("uk", 3, "few")]
        [InlineData("uk", 11, "many")]
        [InlineData("ru", 101, "one")]
        [InlineData("cs", 1, "one")]
        [InlineData("cs", 3, "few")]
        [InlineData("cs", 5, "other")]
        [InlineData("ar", 0, "zero")]
        [InlineData("ar", 2, "two")]
        [InlineData("ar", 103, "few")]
        [InlineData("ar", 111, "many")]
        [InlineData("ja", 1, "other")]
        [InlineData("pt", 0, "one")]
        [InlineData("pt-PT", 0, "other")]
        [InlineData("xx", 1, "other")]
        public void CardinalCategories(string culture, int number, string expected)
        {
            Assert.Equal(expected, PluralRules.GetCardinalCategory(number, culture));
        }

        [Theory]
        [InlineData("en", "1.0", "other")]
        [InlineData("pl", "1.5", "other")]
        [InlineData("cs", "1.5", "many")]
        [InlineData("ru", "2.5", "other")]
        public void FractionDigitsCount(string culture, string number, string expected)
        {
            Assert.Equal(expected, PluralRules.GetCardinalCategory(decimal.Parse(number, CultureInfo.InvariantCulture), culture));
        }

        [Theory]
        [InlineData(1, "one")]
        [InlineData(2, "two")]
        [InlineData(3, "few")]
        [InlineData(4, "other")]
        [InlineData(11, "other")]
        [InlineData(12, "other")]
        [InlineData(13, "other")]
        [InlineData(21, "one")]
        [InlineData(22, "two")]
        [InlineData(23, "few")]
        [InlineData(111, "other")]
        public void EnglishOrdinalCategories(int number, string expected)
        {
            Assert.Equal(expected, PluralRules.GetOrdinalCategory(number, "en-US"));
        }

        [Fact]
        public void InvariantCultureUsesEnglishRules()
        {
            Assert.Equal("one", PluralRules.GetCardinalCategory(1, CultureInfo.InvariantCulture));
            Assert.Equal("other", PluralRules.GetCardinalCategory(2, CultureInfo.InvariantCulture));
            Assert.Equal("two", PluralRules.GetOrdinalCategory(2, CultureInfo.InvariantCulture));
        }

        [Fact]
        public void RegionalAndUnderscoreNamesUseLanguageRules()
        {
            Assert.Equal("few", PluralRules.GetCardinalCategory(3, "pl-PL"));
            Assert.Equal("few", PluralRules.GetCardinalCategory(3, "pl_PL"));
            Assert.Equal("other", PluralRules.GetCardinalCategory(0, "pt_PT"));
        }

        [Theory]
        [InlineData("en", 0, "0 objects")]
        [InlineData("en", 1, "1 object")]
        [InlineData("en", 2, "2 objects")]
        [InlineData("en", 5, "5 objects")]
        public void EnglishPluralUsesOneAndOther(string culture, int count, string expected)
        {
            Assert.Equal(expected, Format("{count, plural, one{# object} other{# objects}}", culture, count));
        }

        [Fact]
        public void EnglishHasNoZeroOrTwoCategory()
        {
            // Up to version 2.1, 0 selected "zero" and 2 selected "two" in every language
            const string Text = "{count, plural, zero{none} one{one} two{pair} other{#}}";
            Assert.Equal("0", Format(Text, "en", 0));
            Assert.Equal("2", Format(Text, "en", 2));
        }

        [Fact]
        public void ExactMatchTakesPrecedence()
        {
            const string Text = "{count, plural, =0{no objects} =1{a single object} one{# object} other{# objects}}";
            Assert.Equal("no objects", Format(Text, "en", 0));
            Assert.Equal("a single object", Format(Text, "en", 1));
            Assert.Equal("3 objects", Format(Text, "en", 3));
            Assert.Equal("no objects", Format(Text, "en", 0.0m));
        }

        [Theory]
        [InlineData(1, "1 plik")]
        [InlineData(2, "2 pliki")]
        [InlineData(5, "5 plików")]
        [InlineData(22, "22 pliki")]
        [InlineData(25, "25 plików")]
        public void PolishPlural(int count, string expected)
        {
            Assert.Equal(expected, Format("{count, plural, one{# plik} few{# pliki} many{# plików} other{# pliku}}", "pl", count));
        }

        [Theory]
        [InlineData(0, "0 fichier")]
        [InlineData(1, "1 fichier")]
        [InlineData(2, "2 fichiers")]
        public void FrenchPlural(int count, string expected)
        {
            Assert.Equal(expected, Format("{count, plural, one{# fichier} other{# fichiers}}", "fr", count));
        }

        [Fact]
        public void MissingCategoryFallsBackToOther()
        {
            // Polish 5 is "many", which has no branch here
            Assert.Equal("5 x", Format("{count, plural, one{# y} other{# x}}", "pl", 5));
        }

        [Fact]
        public void OffsetAppliesToCategoryAndNumberSign()
        {
            const string Text = "{count, plural, offset:1 =0{nobody} =1{{first}} one{{first} and # other} other{{first} and # others}}";
            Assert.Equal("nobody", Format(Text, "en", 0));
            Assert.Equal("Mia", Format(Text, "en", 1));
            Assert.Equal("Mia and 1 other", Format(Text, "en", 2));
            Assert.Equal("Mia and 4 others", Format(Text, "en", 5));
        }

        [Fact]
        public void NumberSignIsFormattedInCulture()
        {
            Assert.Equal("1,5 Dateien", Format("{count, plural, one{# Datei} other{# Dateien}}", "de", 1.5m));
        }

        [Fact]
        public void NestedNumberSignBelongsToNestedPlural()
        {
            const string Text = "{a, plural, other{# A, {b, plural, other{# B}}}}";
            TranslationEntry entry = Load(Text);
            string result = entry.ProcessTemplatedValue(new CultureInfo("en"), TextFormat.Arb, new Dictionary<string, object?> { ["a"] = 3, ["b"] = 7 });
            Assert.Equal("3 A, 7 B", result);
        }

        [Theory]
        [InlineData(1, "1st")]
        [InlineData(2, "2nd")]
        [InlineData(3, "3rd")]
        [InlineData(4, "4th")]
        [InlineData(11, "11th")]
        [InlineData(21, "21st")]
        public void EnglishOrdinals(int place, string expected)
        {
            Assert.Equal(expected, Format("{place, selectordinal, one{#st} two{#nd} few{#rd} other{#th}}", "en", place, "place"));
        }

        [Fact]
        public void DeclaredIntegerPlaceholderEvaluatesPlural()
        {
            var parser = new ArbParser();
            Translation? translation = parser.LoadTranslation(
                "{\"Items\": \"{count, plural, one{# item} other{# items}}\", \"@Items\": {\"placeholders\": {\"count\": {\"type\": \"int\"}}}}",
                CultureInfo.InvariantCulture,
                TextFormat.Arb);

            Assert.Equal("4 items", translation!["Items"].ProcessTemplatedValue(new CultureInfo("en"), TextFormat.Arb, new Dictionary<string, object?> { ["count"] = 4 }));
        }

        private static string Format(string text, string culture, object count, string name = "count")
        {
            TranslationEntry entry = Load(text);
            return entry.ProcessTemplatedValue(new CultureInfo(culture), TextFormat.Arb, new Dictionary<string, object?> { [name] = count, ["first"] = "Mia" });
        }

        private static TranslationEntry Load(string text)
        {
            var parser = new ArbParser();
            Translation? translation = parser.LoadTranslation("{\"T\": \"" + text + "\"}", CultureInfo.InvariantCulture, TextFormat.Arb);
            Assert.NotNull(translation);
            return translation["T"];
        }
    }
}
