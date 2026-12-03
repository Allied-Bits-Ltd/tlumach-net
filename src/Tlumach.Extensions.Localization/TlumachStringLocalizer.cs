// <copyright file="TlumachStringLocalizer.cs" company="Allied Bits Ltd.">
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
using System.Text.Encodings.Web;

using Microsoft.Extensions.Localization;

using Tlumach.Base;

namespace Tlumach.Extensions.Localization
{
    /// <summary>
    /// The class that provides localization functionality.
    /// </summary>
    public class TlumachStringLocalizer : IStringLocalizer
    {
        private readonly TranslationManager _manager;
        private readonly TextFormat? _textProcessingMode;
        private readonly CultureInfo? _explicitCulture;

        /// <summary>
        /// Initializes a new instance of the <see cref="TlumachStringLocalizer"/> class that uses the text processing mode of the default configuration of <paramref name="manager"/>
        /// (<see cref="TextFormat.DotNet"/> if it has none), as <see cref="TlumachStringLocalizer(TranslationManager, TextFormat?)"/> does with <see langword="null"/>.
        /// </summary>
        /// <param name="manager">The translation manager to take the translations from.</param>
        /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
        public TlumachStringLocalizer(TranslationManager manager)
            : this(manager, textProcessingMode: null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TlumachStringLocalizer"/> class.
        /// </summary>
        /// <param name="manager">The translation manager to take the translations from.</param>
        /// <param name="textProcessingMode">The text processing mode to use, or <see langword="null"/> to use the one of the default configuration of <paramref name="manager"/> (<see cref="TextFormat.DotNet"/> if it has none).</param>
        /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
        public TlumachStringLocalizer(TranslationManager manager, TextFormat? textProcessingMode)
        {
            ArgumentNullException.ThrowIfNull(manager);
            _manager = manager;
            _textProcessingMode = textProcessingMode;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TlumachStringLocalizer"/> class from an existing one, changing the culture or the text processing mode.
        /// </summary>
        /// <param name="source">The localizer to copy the translation manager from.</param>
        /// <param name="culture">The culture to use, or <see langword="null"/> to follow the culture of the thread.</param>
        /// <param name="textProcessingMode">The text processing mode to use.</param>
        private TlumachStringLocalizer(TlumachStringLocalizer source, CultureInfo? culture, TextFormat? textProcessingMode)
        {
            _manager = source._manager;
            _explicitCulture = culture;
            _textProcessingMode = textProcessingMode;
        }

        /// <summary>
        /// Gets the culture, for which the strings are retrieved.
        /// <para>Unless the application asked for a particular culture through <see cref="WithCulture(CultureInfo)"/>, this is <see cref="CultureInfo.CurrentCulture"/> read at the moment of the call. A
        /// localizer created while the application starts therefore follows the culture of every request of a web application instead of staying with the culture of the startup.</para>
        /// </summary>
        private CultureInfo Culture => _explicitCulture ?? CultureInfo.CurrentCulture;

        /// <summary>
        /// Gets the location that was searched for the strings, reported to the consumers through <see cref="LocalizedString.SearchedLocation"/>.
        /// </summary>
        private string? SearchedLocation => _manager.DefaultConfiguration?.DefaultFile;

        /// <summary>
        /// Gets the localized string with the given name (key).
        /// <para>The value is the text of the translation entry as it stands, with the placeholders it contains left untouched, so that it can be used as a format string. To have the placeholders replaced
        /// with values, use the <see cref="this[string, object[]]"/> property.</para>
        /// <para>When the key is not present in any translation, the value is the key itself and <see cref="LocalizedString.ResourceNotFound"/> is <see langword="true"/>, which is the behaviour that the
        /// consumers of <see cref="IStringLocalizer"/> expect.</para>
        /// </summary>
        /// <param name="name">The name (key) of the string to return.</param>
        /// <returns>The value of the string with an indicator of whether it was found.</returns>
        public LocalizedString this[string name]
        {
            get
            {
                if (_manager.DefaultConfiguration is null)
                    return NotFound(name);

                TranslationEntry entry = _manager.GetValue(_manager.DefaultConfiguration, name, Culture, out _);

                if (entry.Text is null)
                    return NotFound(name);

                return Found(name, entry.Text);
            }
        }

        /// <summary>
        /// Gets the localized string with the given name (key).
        /// <para>If the string contains placeholders, they are replaced with the placeholder values provided in the <paramref name="arguments"/> parameter.</para>
        /// <para>When the key is not present in any translation, the value is the key formatted with <paramref name="arguments"/> as a composite format string (<c>string.Format</c>) in the culture of the
        /// localizer, and <see cref="LocalizedString.ResourceNotFound"/> is <see langword="true"/>, which is the behaviour that the consumers of <see cref="IStringLocalizer"/> expect: the localization of
        /// data annotations passes the default message of a validation attribute, such as "The {0} field is required.", as the key. A key that is not a valid composite format string for the arguments
        /// is returned as it stands instead of throwing a <see cref="FormatException"/>.</para>
        /// <para>When <see cref="TranslationManager.WebEncodeValues"/> is set, the value is HTML-encoded whether or not the key was found, because the arguments it contains may come from the user.</para>
        /// </summary>
        /// <param name="name">The name (key) of the string to return.</param>
        /// <param name="arguments">The list of values to use to replace placeholders.</param>
        /// <returns>The value of the string with an indicator of whether it was found.</returns>
        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                CultureInfo culture = Culture;

                if (_manager.DefaultConfiguration is null)
                    return NotFound(name, arguments, culture);

                TranslationEntry entry = _manager.GetValue(_manager.DefaultConfiguration, name, culture, out _);

                if (entry.Text is null)
                    return NotFound(name, arguments, culture);

                string text = entry.ContainsPlaceholders
                    ? entry.ProcessTemplatedValue(culture, _textProcessingMode ?? _manager.DefaultConfiguration.TextProcessingMode ?? TextFormat.DotNet, arguments)
                    : entry.Text;

                return Found(name, text);
            }
        }

        /// <summary>
        /// Returns all localized strings contained in the translation for the current culture and, optionally, for its parent cultures and the default translation.
        /// <para>Every key appears once. When a key is present in several translations of the chain, the value of the most specific culture wins, which is the behaviour that the consumers of
        /// <see cref="IStringLocalizer"/> expect.</para>
        /// </summary>
        /// <param name="includeParentCultures">Indicates whether the strings from the parent cultures and from the default translation should be returned as well.</param>
        /// <returns>The list of the localized strings.</returns>
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        {
            Dictionary<string, LocalizedString> result = new(StringComparer.OrdinalIgnoreCase);
            string? searchedLocation = SearchedLocation;

            CultureInfo? culture = Culture;
            while (culture is not null)
            {
                CollectStrings(_manager.GetTranslation(culture, tryLoadMissing: true), result, searchedLocation);

                if (!includeParentCultures || culture.Name.Length == 0)
                    break;

                CultureInfo parent = culture.Parent;

                // In the globalization-invariant mode, the parent of every culture is the invariant culture; the shorter prefix of the name takes its place (e.g., "de" for "de-AT")
                if (parent.Name.Length == 0)
                {
                    IList<string> names = LanguageTags.GetFallbackNames(culture);
                    if (names.Count > 1)
                    {
                        try
                        {
                            parent = new CultureInfo(names[1]);
                        }
                        catch (CultureNotFoundException)
                        {
                            // Keep the invariant culture
                        }
                    }
                }

                // A culture is its own parent once the chain ends, which is where the loop has to stop.
                culture = parent.Name.Equals(culture.Name, StringComparison.Ordinal) ? null : parent;
            }

            if (includeParentCultures)
            {
                // The default translation is the last fallback. It is only a separate step when the configuration names a locale for the default file; otherwise the invariant culture of the chain above
                // has already covered it.
                string? defaultLocale = _manager.DefaultConfiguration?.DefaultFileLocale;
                if (!string.IsNullOrEmpty(defaultLocale))
                    CollectStrings(_manager.GetTranslation(new CultureInfo(defaultLocale), tryLoadMissing: true), result, searchedLocation);
            }

            return result.Values;
        }

        /// <summary>
        /// Returns a localizer that retrieves the strings for the given culture instead of the culture of the thread.
        /// </summary>
        /// <param name="culture">The culture to use.</param>
        /// <returns>A new localizer. The one whose method was called is left untouched.</returns>
        public IStringLocalizer WithCulture(CultureInfo culture)
        {
            return new TlumachStringLocalizer(this, culture, _textProcessingMode);
        }

        /// <summary>
        /// Returns a localizer that uses the given text processing mode when it processes text which contains placeholders.
        /// </summary>
        /// <param name="textProcessingMode">The mode to use.</param>
        /// <returns>A new localizer. The one whose method was called is left untouched.</returns>
        public IStringLocalizer WithTextProcessingMode(TextFormat textProcessingMode)
        {
            return new TlumachStringLocalizer(this, _explicitCulture, textProcessingMode);
        }

        private static void CollectStrings(Translation? translation, Dictionary<string, LocalizedString> result, string? searchedLocation)
        {
            if (translation is null)
                return;

            foreach (var key in translation.Keys)
            {
                // The chain is walked from the most specific culture outwards, so the first value found for a key is the one to keep.
                if (!result.ContainsKey(key))
                    result.Add(key, new LocalizedString(key, translation[key].Text ?? string.Empty, resourceNotFound: false, searchedLocation ?? string.Empty));
            }
        }

        /// <summary>
        /// Formats the key of a missing string with the arguments, as the reference implementation does. A key that is not a composite format string for these arguments is returned as it stands:
        /// the reference implementation throws, but a missing translation must not break the page.
        /// </summary>
        private static string FormatName(string name, object[] arguments, CultureInfo culture)
        {
            try
            {
                // A caller can pass a null array, as in L["Key", null].
                return string.Format(culture, name, arguments ?? Array.Empty<object>());
            }
            catch (FormatException)
            {
                return name;
            }
        }

        private LocalizedString NotFound(string name)
            => new(name, name, resourceNotFound: true, SearchedLocation ?? string.Empty);

        private LocalizedString NotFound(string name, object[] arguments, CultureInfo culture)
            => new(name, Encode(FormatName(name, arguments, culture)), resourceNotFound: true, SearchedLocation ?? string.Empty);

        private LocalizedString Found(string name, string text)
            => new(name, Encode(text), resourceNotFound: false, SearchedLocation ?? string.Empty);

        private string Encode(string text)
            => _manager.WebEncodeValues ? HtmlEncoder.Default.Encode(text) : text;
    }

    /// <summary>
    /// Represents an IStringLocalizer that provides strings for T.
    /// </summary>
    /// <typeparam name="T">The type that defines the context of localization. Please refer to the topic on Dependency Injection in Tlumach documentation for details.</typeparam>
    public sealed class TlumachStringLocalizer<T> : IStringLocalizer<T>
    {
        private readonly IStringLocalizer _inner;

        /// <summary>
        /// Initializes a new instance of the <see cref="TlumachStringLocalizer{T}"/> class that delegates to the localizer that <paramref name="factory"/> creates for <typeparamref name="T"/>.
        /// <para>Dependency injection uses this constructor.</para>
        /// </summary>
        /// <param name="factory">The factory that creates the inner localizer, normally <see cref="TlumachStringLocalizerFactory"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="factory"/> is <see langword="null"/>.</exception>
        public TlumachStringLocalizer(IStringLocalizerFactory factory)
        {
            ArgumentNullException.ThrowIfNull(factory);

            _inner = factory.Create(typeof(T));
        }

        /// <summary>
        /// Gets the localized string with the given name (key).
        /// <para>The value is the text of the translation entry as it stands, with the placeholders it contains left untouched. To have the placeholders replaced with values, use the
        /// <see cref="this[string, object[]]"/> property.</para>
        /// <para>When the key is not present in any translation, the value is the key itself and <see cref="LocalizedString.ResourceNotFound"/> is <see langword="true"/>.</para>
        /// </summary>
        /// <param name="name">The name (key) of the string to return.</param>
        /// <returns>The value of the string with an indicator of whether it was found.</returns>
        public LocalizedString this[string name]
            => _inner[name];

        /// <summary>
        /// Gets the localized string with the given name (key).
        /// <para>If the string contains placeholders, they are replaced with the placeholder values provided in the <paramref name="arguments"/> parameter.</para>
        /// <para>When the key is not present in any translation, the value is the key formatted with <paramref name="arguments"/> as a composite format string (or the key itself if it is not a valid
        /// one), and <see cref="LocalizedString.ResourceNotFound"/> is <see langword="true"/>.</para>
        /// </summary>
        /// <param name="name">The name (key) of the string to return.</param>
        /// <param name="arguments">The list of values to use to replace placeholders.</param>
        /// <returns>The value of the string with an indicator of whether it was found.</returns>
        public LocalizedString this[string name, params object[] arguments]
            => _inner[name, arguments];

        /// <summary>
        /// Returns all localized strings contained in the translation for the current culture and, optionally, for its parent cultures and the default translation. Every key appears once.
        /// </summary>
        /// <param name="includeParentCultures">Indicates whether the strings from the parent cultures and from the default translation should be returned as well.</param>
        /// <returns>The list of the localized strings.</returns>
        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
            => _inner.GetAllStrings(includeParentCultures);

        /// <summary>
        /// Returns a localizer that retrieves the strings for the given culture instead of the culture of the thread.
        /// <para>This method needs the localizer of <see cref="TlumachStringLocalizerFactory"/>. If another <see cref="IStringLocalizerFactory"/> is registered and created the inner localizer,
        /// it throws <see cref="InvalidOperationException"/>, because <see cref="IStringLocalizer"/> offers no way to change the culture.</para>
        /// </summary>
        /// <param name="culture">The culture to use.</param>
        /// <returns>A new localizer. The one whose method was called is left untouched.</returns>
        /// <exception cref="InvalidOperationException">The inner localizer was not created by <see cref="TlumachStringLocalizerFactory"/>.</exception>
        public IStringLocalizer WithCulture(CultureInfo culture)
            => GetTlumachLocalizer(nameof(WithCulture)).WithCulture(culture);

        /// <summary>
        /// Returns a localizer that uses the given text processing mode when it processes text which contains placeholders.
        /// <para>This method needs the localizer of <see cref="TlumachStringLocalizerFactory"/>. If another <see cref="IStringLocalizerFactory"/> is registered and created the inner localizer,
        /// it throws <see cref="InvalidOperationException"/>.</para>
        /// </summary>
        /// <param name="textProcessingMode">The mode to use.</param>
        /// <returns>A new localizer. The one whose method was called is left untouched.</returns>
        /// <exception cref="InvalidOperationException">The inner localizer was not created by <see cref="TlumachStringLocalizerFactory"/>.</exception>
        public IStringLocalizer WithTextProcessingMode(TextFormat textProcessingMode)
            => GetTlumachLocalizer(nameof(WithTextProcessingMode)).WithTextProcessingMode(textProcessingMode);

        private TlumachStringLocalizer GetTlumachLocalizer(string method)
            => _inner as TlumachStringLocalizer
                ?? throw new InvalidOperationException(
                    $"{method} is available only when the localizer for {typeof(T).FullName} is created by {nameof(TlumachStringLocalizerFactory)}, but the registered {nameof(IStringLocalizerFactory)} " +
                    $"created {_inner.GetType().FullName}. Call AddTlumachLocalization and do not register another {nameof(IStringLocalizerFactory)} after it.");
    }
}
