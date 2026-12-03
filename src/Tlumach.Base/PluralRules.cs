// <copyright file="PluralRules.cs" company="Allied Bits Ltd.">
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

#if GENERATOR
namespace Tlumach.Generator
#else
namespace Tlumach.Base
#endif
{
    /// <summary>
    /// The plural rules of the Unicode CLDR (Common Locale Data Repository): the plural category ("zero", "one", "two", "few", "many", or "other") of a number in a language,
    /// for cardinal numbers (the ICU <c>plural</c> argument) and for ordinal numbers (the ICU <c>selectordinal</c> argument).
    /// <para>The language is derived from the name of the culture (see <see cref="LanguageTags"/>), so the rules work in the globalization-invariant mode of .NET too. The full name of the culture
    /// is tried first (e.g., "pt-PT", which differs from "pt"), then the shorter prefixes of the name. A language without rules gets the rules of the CLDR root locale, in which every number is "other".
    /// The invariant culture gets the rules of English, the language of its formatting data.</para>
    /// <para>The rules are those of CLDR 44 for the languages listed in its plural rules; the compact decimal exponent (operands <c>e</c> and <c>c</c>) is always 0.</para>
    /// </summary>
    public static class PluralRules
    {
        /// <summary>The name of the "zero" category.</summary>
        public const string Zero = "zero";

        /// <summary>The name of the "one" category.</summary>
        public const string One = "one";

        /// <summary>The name of the "two" category.</summary>
        public const string Two = "two";

        /// <summary>The name of the "few" category.</summary>
        public const string Few = "few";

        /// <summary>The name of the "many" category.</summary>
        public const string Many = "many";

        /// <summary>The name of the "other" category.</summary>
        public const string Other = "other";

        private const string FrenchLikeMany = "e = 0 and i != 0 and i % 1000000 = 0 and v = 0 or e != 0..5";

        // CLDR 44, plurals.xml (cardinal). Each line: languages, then the rules of the categories other than "other".
        private static readonly string[][] CardinalData =
        [
            ["am as bn doi fa gu hi kn pcm zu", "one: i = 0 or n = 1"],
            ["ff hy kab", "one: i = 0,1"],
            ["ast de en et fi fy gl ia io ji lij nl sc sv sw ur yi", "one: i = 1 and v = 0"],
            ["si", "one: n = 0,1 or i = 0 and f = 1"],
            ["ak bho guw ln mg nso pa ti wa", "one: n = 0..1"],
            ["tzm", "one: n = 0..1 or n = 11..99"],
            ["af an asa az bal bem bez bg brx ce cgg chr ckb dv ee el eo eu fo fur gsw ha haw hu jgo jmc ka kaj kcg kk kkj kl ks ksb ku ky lb lg mas mgo ml mn mr nah nb nd ne nn nnh no nr ny nyn om or os pap ps rm rof rwk saq sd sdh seh sn so sq ss ssy st syr ta te teo tig tk tn tr ts ug uz ve vo vun wae xh xog", "one: n = 1"],
            ["da", "one: n = 1 or t != 0 and i = 0,1"],
            ["is", "one: t = 0 and i % 10 = 1 and i % 100 != 11 or t % 10 = 1 and t % 100 != 11"],
            ["mk", "one: v = 0 and i % 10 = 1 and i % 100 != 11 or f % 10 = 1 and f % 100 != 11"],
            ["ceb fil tl", "one: v = 0 and i = 1,2,3 or v = 0 and i % 10 != 4,6,9 or v != 0 and f % 10 != 4,6,9"],
            ["lv prg", "zero: n % 10 = 0 or n % 100 = 11..19 or v = 2 and f % 100 = 11..19; one: n % 10 = 1 and n % 100 != 11 or v = 2 and f % 10 = 1 and f % 100 != 11 or v != 2 and f % 10 = 1"],
            ["lag", "zero: n = 0; one: i = 0,1 and n != 0"],
            ["ksh", "zero: n = 0; one: n = 1"],
            ["he iw", "one: i = 1 and v = 0 or i = 0 and v != 0; two: i = 2 and v = 0"],
            ["iu naq sat se sma smi smj smn sms", "one: n = 1; two: n = 2"],
            ["shi", "one: i = 0 or n = 1; few: n = 2..10"],
            ["mo ro", "one: i = 1 and v = 0; few: v != 0 or n = 0 or n != 1 and n % 100 = 1..19"],
            ["bs hr sh sr", "one: v = 0 and i % 10 = 1 and i % 100 != 11 or f % 10 = 1 and f % 100 != 11; few: v = 0 and i % 10 = 2..4 and i % 100 != 12..14 or f % 10 = 2..4 and f % 100 != 12..14"],
            ["fr", "one: i = 0,1; many: " + FrenchLikeMany],
            ["pt", "one: i = 0..1; many: " + FrenchLikeMany],
            ["ca it pt-PT vec", "one: i = 1 and v = 0; many: " + FrenchLikeMany],
            ["es", "one: n = 1; many: " + FrenchLikeMany],
            ["gd", "one: n = 1,11; two: n = 2,12; few: n = 3..10,13..19"],
            ["sl", "one: v = 0 and i % 100 = 1; two: v = 0 and i % 100 = 2; few: v = 0 and i % 100 = 3..4 or v != 0"],
            ["dsb hsb", "one: v = 0 and i % 100 = 1 or f % 100 = 1; two: v = 0 and i % 100 = 2 or f % 100 = 2; few: v = 0 and i % 100 = 3..4 or f % 100 = 3..4"],
            ["cs sk", "one: i = 1 and v = 0; few: i = 2..4 and v = 0; many: v != 0"],
            ["pl", "one: i = 1 and v = 0; few: v = 0 and i % 10 = 2..4 and i % 100 != 12..14; many: v = 0 and i != 1 and i % 10 = 0..1 or v = 0 and i % 10 = 5..9 or v = 0 and i % 100 = 12..14"],
            ["be", "one: n % 10 = 1 and n % 100 != 11; few: n % 10 = 2..4 and n % 100 != 12..14; many: n % 10 = 0 or n % 10 = 5..9 or n % 100 = 11..14"],
            ["lt", "one: n % 10 = 1 and n % 100 != 11..19; few: n % 10 = 2..9 and n % 100 != 11..19; many: f != 0"],
            ["ru uk", "one: v = 0 and i % 10 = 1 and i % 100 != 11; few: v = 0 and i % 10 = 2..4 and i % 100 != 12..14; many: v = 0 and i % 10 = 0 or v = 0 and i % 10 = 5..9 or v = 0 and i % 100 = 11..14"],
            ["br", "one: n % 10 = 1 and n % 100 != 11,71,91; two: n % 10 = 2 and n % 100 != 12,72,92; few: n % 10 = 3..4,9 and n % 100 != 10..19,70..79,90..99; many: n != 0 and n % 1000000 = 0"],
            ["mt", "one: n = 1; two: n = 2; few: n = 0 or n % 100 = 3..10; many: n % 100 = 11..19"],
            ["ga", "one: n = 1; two: n = 2; few: n = 3..6; many: n = 7..10"],
            ["gv", "one: v = 0 and i % 10 = 1; two: v = 0 and i % 10 = 2; few: v = 0 and i % 100 = 0,20,40,60,80; many: v != 0"],
            ["ar ars", "zero: n = 0; one: n = 1; two: n = 2; few: n % 100 = 3..10; many: n % 100 = 11..99"],
            ["cy", "zero: n = 0; one: n = 1; two: n = 2; few: n = 3; many: n = 6"],
        ];

        // CLDR 44, ordinals.xml. The languages not listed, among them German, Spanish, Polish, Russian, Czech, Dutch, Portuguese, Japanese, and Chinese, have only the "other" category.
        private static readonly string[][] OrdinalData =
        [
            ["en", "one: n % 10 = 1 and n % 100 != 11; two: n % 10 = 2 and n % 100 != 12; few: n % 10 = 3 and n % 100 != 13"],
            ["sv", "one: n % 10 = 1,2 and n % 100 != 11,12"],
            ["bal fil fr ga hy lo mo ms ro tl vi", "one: n = 1"],
            ["hu", "one: n = 1,5"],
            ["ne", "one: n = 1..4"],
            ["be", "few: n % 10 = 2,3 and n % 100 != 12,13"],
            ["uk", "few: n % 10 = 3 and n % 100 != 13"],
            ["tk", "few: n % 10 = 6,9 or n = 10"],
            ["kk", "many: n % 10 = 6 or n % 10 = 9 or n % 10 = 0 and n != 0"],
            ["it sc vec", "many: n = 11,8,80,800"],
            ["lij", "many: n = 11,8,80..89,800..899"],
            ["ka", "one: i = 1; many: i = 0 or i % 100 = 2..20,40,60,80"],
            ["sq", "one: n = 1; many: n % 10 = 4 and n % 100 != 14"],
            ["mr", "one: n = 1; two: n = 2,3; few: n = 4"],
            ["gd", "one: n = 1,11; two: n = 2,12; few: n = 3,13"],
            ["ca", "one: n = 1,3; two: n = 2; few: n = 4"],
            ["mk", "one: i % 10 = 1 and i % 100 != 11; two: i % 10 = 2 and i % 100 != 12; many: i % 10 = 7,8 and i % 100 != 17,18"],
            ["gu hi", "one: n = 1; two: n = 2,3; few: n = 4; many: n = 6"],
            ["as bn", "one: n = 1,5,7,8,9,10; two: n = 2,3; few: n = 4; many: n = 6"],
            ["or", "one: n = 1,5,7..9; two: n = 2,3; few: n = 4; many: n = 6"],
            ["cy", "zero: n = 0,7,8,9; one: n = 1; two: n = 2; few: n = 3,4; many: n = 5,6"],
        ];

        private static readonly Dictionary<string, Rule[]> Cardinal = Compile(CardinalData);

        private static readonly Dictionary<string, Rule[]> Ordinal = Compile(OrdinalData);

        /// <summary>
        /// Returns the CLDR cardinal plural category of a number in the language of the culture.
        /// </summary>
        /// <param name="number">The number. The digits after the decimal point count: 1.0m (scale 1) is not "one" in English, while 1m is.</param>
        /// <param name="culture">The culture. <see langword="null"/> and the invariant culture mean English.</param>
        /// <returns>The category: "zero", "one", "two", "few", "many", or "other".</returns>
        public static string GetCardinalCategory(decimal number, CultureInfo? culture) => Select(Cardinal, number, culture?.Name);

        /// <summary>
        /// Returns the CLDR cardinal plural category of a number in the language of the culture with the given name.
        /// </summary>
        /// <param name="number">The number. The digits after the decimal point count: 1.0m (scale 1) is not "one" in English, while 1m is.</param>
        /// <param name="cultureName">The name of the culture, e.g., "pl" or "pt-PT". <see langword="null"/> and an empty name mean English.</param>
        /// <returns>The category: "zero", "one", "two", "few", "many", or "other".</returns>
        public static string GetCardinalCategory(decimal number, string? cultureName) => Select(Cardinal, number, cultureName);

        /// <summary>
        /// Returns the CLDR ordinal plural category of a number in the language of the culture.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <param name="culture">The culture. <see langword="null"/> and the invariant culture mean English.</param>
        /// <returns>The category: "zero", "one", "two", "few", "many", or "other".</returns>
        public static string GetOrdinalCategory(decimal number, CultureInfo? culture) => Select(Ordinal, number, culture?.Name);

        /// <summary>
        /// Returns the CLDR ordinal plural category of a number in the language of the culture with the given name.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <param name="cultureName">The name of the culture, e.g., "en" or "sv-SE". <see langword="null"/> and an empty name mean English.</param>
        /// <returns>The category: "zero", "one", "two", "few", "many", or "other".</returns>
        public static string GetOrdinalCategory(decimal number, string? cultureName) => Select(Ordinal, number, cultureName);

        private static string Select(Dictionary<string, Rule[]> table, decimal number, string? cultureName)
        {
            Rule[]? rules = null;

            if (string.IsNullOrEmpty(cultureName))
            {
                table.TryGetValue("en", out rules);
            }
            else
            {
                foreach (string name in LanguageTags.GetFallbackNames(cultureName))
                {
                    if (table.TryGetValue(name, out rules))
                        break;
                }
            }

            if (rules is null)
                return Other;

            Operands operands = new(number);
            foreach (Rule rule in rules)
            {
                if (rule.Condition.Matches(operands))
                    return rule.Category;
            }

            return Other;
        }

        private static Dictionary<string, Rule[]> Compile(string[][] data)
        {
            // The keys of the table use '-' and the case of LanguageTags.Normalize; GetFallbackNames keeps the '_' separator of a name, so both are entered
            Dictionary<string, Rule[]> result = new(StringComparer.OrdinalIgnoreCase);
            foreach (string[] line in data)
            {
                Rule[] rules = ParseRules(line[1]);
                foreach (string language in line[0].Split([' '], StringSplitOptions.RemoveEmptyEntries))
                {
                    result[language] = rules;
                    if (language.IndexOf('-') >= 0)
                        result[language.Replace('-', '_')] = rules;
                }
            }

            return result;
        }

        private static Rule[] ParseRules(string text)
        {
            List<Rule> rules = [];
            foreach (string part in text.Split([';'], StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(':');
                string category = part.Substring(0, colon).Trim();
                rules.Add(new Rule(category, ParseCondition(part.Substring(colon + 1))));
            }

            return rules.ToArray();
        }

        // condition = and_condition ('or' and_condition)*; and_condition = relation ('and' relation)*
        private static Condition ParseCondition(string text)
        {
            List<Relation[]> alternatives = [];
            foreach (string orPart in text.Split([" or "], StringSplitOptions.None))
            {
                List<Relation> relations = [];
                foreach (string andPart in orPart.Split([" and "], StringSplitOptions.None))
                    relations.Add(ParseRelation(andPart.Trim()));

                alternatives.Add(relations.ToArray());
            }

            return new Condition(alternatives.ToArray());
        }

        // relation = operand ('%' value)? ('=' | '!=') range_list
        private static Relation ParseRelation(string text)
        {
            bool negated = text.Contains("!=");
            string[] sides = text.Split([negated ? "!=" : "="], StringSplitOptions.None);
            string left = sides[0].Trim();
            char operand = left[0];
            decimal modulus = 0;
            int percent = left.IndexOf('%');
            if (percent >= 0)
                modulus = decimal.Parse(left.Substring(percent + 1).Trim(), CultureInfo.InvariantCulture);

            List<(decimal From, decimal To)> ranges = [];
            foreach (string item in sides[1].Split(','))
            {
                string range = item.Trim();
                int dots = range.IndexOf("..", StringComparison.Ordinal);
                if (dots < 0)
                {
                    decimal value = decimal.Parse(range, CultureInfo.InvariantCulture);
                    ranges.Add((value, value));
                }
                else
                {
                    ranges.Add((decimal.Parse(range.Substring(0, dots), CultureInfo.InvariantCulture), decimal.Parse(range.Substring(dots + 2), CultureInfo.InvariantCulture)));
                }
            }

            return new Relation(operand, modulus, negated, ranges.ToArray());
        }

        private sealed class Rule
        {
            public Rule(string category, Condition condition)
            {
                Category = category;
                Condition = condition;
            }

            public string Category { get; }

            public Condition Condition { get; }
        }

        private sealed class Condition
        {
            private readonly Relation[][] _alternatives;

            public Condition(Relation[][] alternatives) => _alternatives = alternatives;

            public bool Matches(Operands operands)
            {
                foreach (Relation[] relations in _alternatives)
                {
                    bool all = true;
                    foreach (Relation relation in relations)
                    {
                        if (!relation.Matches(operands))
                        {
                            all = false;
                            break;
                        }
                    }

                    if (all)
                        return true;
                }

                return false;
            }
        }

        private sealed class Relation
        {
            private readonly char _operand;
            private readonly decimal _modulus;
            private readonly bool _negated;
            private readonly (decimal From, decimal To)[] _ranges;

            public Relation(char operand, decimal modulus, bool negated, (decimal From, decimal To)[] ranges)
            {
                _operand = operand;
                _modulus = modulus;
                _negated = negated;
                _ranges = ranges;
            }

            public bool Matches(Operands operands)
            {
                decimal value = operands.Get(_operand);
                if (_modulus != 0)
                    value %= _modulus;

                // A value belongs to a range only when it is an integer: "n = 2..4" does not hold for 2.5
                bool inList = false;
                if (decimal.Truncate(value) == value)
                {
                    foreach ((decimal from, decimal to) in _ranges)
                    {
                        if (value >= from && value <= to)
                        {
                            inList = true;
                            break;
                        }
                    }
                }

                return inList != _negated;
            }
        }

        /// <summary>
        /// The operands of the CLDR plural rules: n (the absolute value), i (the integer digits), v and w (the number of visible fraction digits, with and without trailing zeros),
        /// f and t (the visible fraction digits, with and without trailing zeros), and e and c (the exponent of the compact decimal format, always 0 here).
        /// </summary>
        private readonly struct Operands
        {
            private readonly decimal _n;
            private readonly decimal _i;
            private readonly decimal _v;
            private readonly decimal _w;
            private readonly decimal _f;
            private readonly decimal _t;

            public Operands(decimal number)
            {
                _n = Math.Abs(number);
                _i = decimal.Truncate(_n);

                // The decimal type keeps its scale, so "1.50" has two visible fraction digits
                string text = _n.ToString(CultureInfo.InvariantCulture);
                int point = text.IndexOf('.');
                string fraction = point < 0 ? string.Empty : text.Substring(point + 1);
                string trimmed = fraction.TrimEnd('0');

                _v = fraction.Length;
                _w = trimmed.Length;
                _f = fraction.Length == 0 ? 0 : decimal.Parse(fraction, CultureInfo.InvariantCulture);
                _t = trimmed.Length == 0 ? 0 : decimal.Parse(trimmed, CultureInfo.InvariantCulture);
            }

            public decimal Get(char operand) => operand switch
            {
                'n' => _n,
                'i' => _i,
                'v' => _v,
                'w' => _w,
                'f' => _f,
                't' => _t,
                _ => 0, // e, c
            };
        }
    }
}
