// <copyright file="TranslationManager.cs" company="Allied Bits Ltd.">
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
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;

using Tlumach.Base;

namespace Tlumach;

#pragma warning disable CA1510 // Use 'ArgumentNullException.ThrowIfNull' instead of explicitly throwing a new exception instance

/// <summary>
/// The core of Tlumach that manages translations, provides functions to enumerate translation files, and controls current language and locale used for translations.
/// <para>Applications can use it to retrieve translation entries by their string key.</para>
/// </summary>
public class TranslationManager : BaseTranslationManager, IDisposable
{
    private static readonly List<TranslationManager> _translationManagers = [];
#if NET
    private static readonly Lock _managerListLock = new();
#else
    private static readonly object _managerListLock = new();
#endif

    /// <summary>
    /// The origin of every entry that <see cref="CacheEntry"/> copied into a translation from another translation, per translation.
    /// <para>The copy stays in the translation, so <see cref="BaseTranslationManager.GetTranslation(CultureInfo, bool)"/> keeps showing it, but a lookup must know that it is not the text of that culture:
    /// otherwise it reports the wrong source, and in a lookup for several languages it hides a match of a later language. A weak table is used so that a translation that is
    /// replaced by a reload takes its record with it. A record is read and written only while the lock of its translation is held.</para>
    /// </summary>
    private readonly ConditionalWeakTable<Translation, Dictionary<string, TranslationEntrySource>> _borrowedEntries = new();

    /// <summary>
    /// Gets an instance of the class that is empty, not linked to any translations.
    /// </summary>
    public static TranslationManager Empty { get; }

    /// <summary>
    /// Gets all translation managers that exist at the moment of the call, including <see cref="Empty"/>.
    /// <para>The list is a copy taken under the lock that guards the creation and disposal of managers, so it can be enumerated safely while other threads create
    /// or dispose managers. It does not reflect managers created or disposed after the call; read the property again to get the current set.</para>
    /// </summary>
    public static IReadOnlyList<TranslationManager> TranslationManagers
    {
        get
        {
            lock (_managerListLock)
            {
                return _translationManagers.ToArray();
            }
        }
    }

    /*/// <summary>
    /// The translation that corresponds to the current culture.
    /// </summary>
    private Translation? _currentTranslation;*/

    private CultureInfo _culture = CultureInfo.InvariantCulture;

    private bool _useContextCulture;

/*#if NET
    private Lock _lock = new();
#else
    private object _lock;
#endif
*/
    private bool disposedValue;

    /// <summary>
    /// Gets or sets the value indicating that the methods which use the current culture (the culture in the execution context or whatever is returned by the <see cref="CultureInfo.CurrentCulture"/> property)
    /// should use the culture from <see cref="CultureInfo.CurrentCulture"/> instead of the culture set in the <see cref="CurrentCulture"/> property.
    /// </summary>
    public bool UseContextCulture
    {
        get
        {
            return _useContextCulture;
        }

        set
        {
            if (_useContextCulture != value)
            {
                _useContextCulture = value;
                if (!_culture.Name.Equals(CultureInfo.CurrentCulture.Name, StringComparison.Ordinal))
                {

                    // Notify listeners about the change
                    OnCultureChanged?.Invoke(this, new CultureChangedEventArgs(CurrentCulture));
                }
            }
        }
    }

    /// <summary>
    /// Gets or sets the culture, which will be used by the <see cref="GetValue(string)"/> method as a current culture.
    /// </summary>
    public CultureInfo CurrentCulture
    {
        get
        {
            if (UseContextCulture || this == TranslationManager.Empty)
                return CultureInfo.CurrentCulture;

            return _culture;
        }

        set
        {
            if (this == TranslationManager.Empty)
                return;

#pragma warning disable MA0015
            if (value is null)
                throw new ArgumentNullException("CurrentCulture");
#pragma warning restore MA0015

            // Update the culture only if current culture is not the same as the one in the argument
            if (!value.Name.Equals(_culture.Name, StringComparison.Ordinal))
            {
                _culture = value;

                if (!_useContextCulture)
                {
                    // Notify listeners about the change
                    OnCultureChanged?.Invoke(this, new CultureChangedEventArgs(_culture));
                }
            }
        }
    }

    /// <summary>
    /// Gets or sets the flag that specifies whether the translation manager should store values from the basic culture or default translation in locale-specific translations (in memory) for optimization as described further.
    /// <para>If a translation text is requested but not found in a locale-specific translation, it is searched in a basic culture translation and then in default culture. If an entry is found there, it may be stored in the locale-specific and basic culture translations; this is done depending on this property.</para>
    /// <para>Caching makes sense in most cases unless you expect that the missing value may become available in the future (e.g., when files are loaded from the disk and you are translating your text to a new language and placing a file to the translation directory for verification in your application).</para>
    /// </summary>
    public bool CacheDefaultTranslations { get; set; } = true;

    /// <summary>
    /// Gets or sets the flag that specifies whether TranslationUnit should return values in web-encoded form (the form usable for inserting the text into HTML page source, e.g., in Razor pages).
    /// </summary>
    public bool WebEncodeValues { get; set; }

    /// <summary>
    /// The event is fired when the content of the file is to be loaded. A handler can provide file content from another location.
    /// </summary>
    public event EventHandler<FileContentNeededEventArgs>? OnFileContentNeeded;

    /// <summary>
    /// The event is fired when the translation file for a given locale was looked for but not found. A handler can use a translation from a different non-default locale or otherwise substitute the translation.
    /// </summary>
    public event EventHandler<TranslationFileNotFoundEventArgs>? OnTranslationFileNotFound;

    /// <summary>
    /// The event is fired when the translation of a certain key is requested. A handler can provide a different text or even a reference which will be resolved.
    /// If the returned values are valid and accepted (e.g., a reference is properly resolved), the value is returned without firing <seealso cref="OnTranslationValueFound"/>.
    /// </summary>
    public event EventHandler<TranslationValueEventArgs>? OnTranslationValueNeeded;

    /// <summary>
    /// The event is fired after a translation of a certain key has been found in a file.
    /// <para>Should a handler need to provide a different value, it may change the text in the <seealso cref="TranslationValueEventArgs.Text"/> property or replace the reference in the <seealso cref="TranslationValueEventArgs.Entry"/> property of the arguments.</para>
    /// </summary>
    public event EventHandler<TranslationValueEventArgs>? OnTranslationValueFound;

    /// <summary>
    /// The event is fired after a translation of a certain key has not been found in a file.
    /// <para>Should a handler decide to provide some value, it may set the text in the <seealso cref="TranslationValueEventArgs.Text"/> property or place a reference in the <seealso cref="TranslationValueEventArgs.Entry"/> property of the arguments.</para>
    /// </summary>
    public event EventHandler<TranslationValueEventArgs>? OnTranslationValueNotFound;

    /// <summary>
    /// The event is fired when a translation entry contains a reference to an external file that could not be resolved.
    /// <para>Should a handler decide to take the text from another place or provide an error message in place of the translation text, it may set the text in the <seealso cref="ReferenceNotResolvedEventArgs.Text"/> property.</para>
    /// </summary>
    public event EventHandler<ReferenceNotResolvedEventArgs>? OnReferenceNotResolved;

    /// <summary>
    /// The event is fired when the <see cref="CurrentCulture"/> property is changed by the application.
    /// It is used primarily by the reactive classes in XAML packages (Tlumach.MAUI, Tlumach.Avalonia, Tlumach.WPF, Tlumach.WinUI).
    /// </summary>
    public event EventHandler<CultureChangedEventArgs>? OnCultureChanged;

    static TranslationManager()
    {
        Empty = new TranslationManager();
    }

    private TranslationManager()
        :base()
    {
        lock (_managerListLock)
        {
            _translationManagers.Add(this);
        }
        /*#if !NET
                    _lock = this;
        #endif */
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslationManager"/> class.
    /// <para>
    /// This constructor creates a translation manager based on the configuration that is to be loaded from the disk file.
    /// Such translation manager can be used to simplify access to translations when translation units are not used - an application simply calls the GetValue method and species the key and, optionally, the culture.
    /// </para>
    /// </summary>
    /// <param name="configFile">The file with the configuration that specifies where to load translations from.</param>
    /// <exception cref="GenericParserException">Thrown if the parser for the specified configuration file is not found.</exception>
    /// <exception cref="ParserLoadException">Thrown if the parser failed to load the configuration file.</exception>
    public TranslationManager(string configFile)
        : this()
    {
        if (configFile is null)
            throw new ArgumentNullException(nameof(configFile));

        string filename = configFile.Trim();

        // The config parser will parse configuration and will find the correct parser for the files referenced by the configuration
        BaseParser? parser = FileFormats.GetConfigParser(Path.GetExtension(filename));
        if (parser is null)
            throw new GenericParserException($"Failed to find a parser for the configuration file '{filename}'");

        TranslationConfiguration? configuration = parser.ParseConfigurationFile(filename);

        if (configuration is null)
            throw new ParserLoadException(filename, $"Failed to load the configuration from '{filename}'");

        _defaultConfig = configuration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslationManager"/> class.
    /// <para>
    /// This constructor creates a translation manager based on the configuration that is to be loaded from the specified assembly.
    /// Such translation manager can be used to simplify access to translations when translation units are not used - an application simply calls the GetValue method and species the key and, optionally, the culture.
    /// </para>
    /// </summary>
    /// <param name="assembly">The reference to the assembly, from which the configuration file should be loaded.</param>
    /// <param name="configFile">The name of the file to load the configuration from. This name must include a subdirectory (if any) in resource format, such as "Translations.Data" if the original files' subdirectory is "Translations\Data" or "Translations/Data".</param>
    /// <exception cref="GenericParserException">Thrown if the parser for the specified configuration file is not found.</exception>
    /// <exception cref="ParserLoadException">Thrown if the parser failed to load the configuration file.</exception>
    public TranslationManager(Assembly assembly, string configFile)
        : this()
    {
        if (assembly is null)
            throw new ArgumentNullException(nameof(assembly));

        if (configFile is null)
            throw new ArgumentNullException(nameof(configFile));

        string filename = configFile.Trim();

        // The config parser will parse configuration and will find the correct parser for the files referenced by the configuration
        BaseParser? parser = FileFormats.GetConfigParser(Path.GetExtension(filename));
        if (parser is null)
            throw new GenericParserException($"Failed to find a parser for the configuration file '{filename}'");

        TranslationConfiguration? configuration = parser.ParseConfigurationFile(assembly, filename);
        if (configuration is null)
            throw new ParserLoadException(filename, $"Failed to load the configuration from '{filename}'");

        _defaultConfig = configuration;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslationManager"/> class.
    /// <para>
    /// This constructor creates a translation manager based on the specified configuration.
    /// Such translation manager can be used to simplify access to translations when translation units are not used - an application simply calls the GetValue method and species the key and, optionally, the culture.
    /// </para>
    /// </summary>
    /// <param name="translationConfiguration">The configuration that specifies where to load translations from.</param>
    public TranslationManager(TranslationConfiguration translationConfiguration)
        : base(translationConfiguration)
    {
        lock (_managerListLock)
        {
            _translationManagers.Add(this);
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposedValue)
        {
            if (disposing)
            {
                lock (_managerListLock)
                {
                    _translationManagers.Remove(this);
                }
            }

            disposedValue = true;
        }
    }

    public void Dispose()
    {
        // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Finds the basic culture of a culture: the specific culture of its language (e.g., "de-DE" for "de-AT" and for "de").
    /// <para>The language is derived from the name of the culture (see <see cref="LanguageTags.GetLanguage(CultureInfo)"/>). In the globalization-invariant mode, where .NET has no data to map a language to its
    /// specific culture, the basic culture is the neutral culture of the language (e.g., "de" for "de-AT"); the translation of that culture is the language-level file.</para>
    /// </summary>
    /// <param name="culture">The culture.</param>
    /// <returns>The basic culture, or <see langword="null"/> when there is none or it is the culture itself.</returns>
    private static CultureInfo? FindBasicCulture(CultureInfo culture)
    {
        string language = LanguageTags.GetLanguage(culture);
        if (language.Length == 0)
            return null;

        CultureInfo? basic = null;
        try
        {
            basic = CultureInfo.CreateSpecificCulture(language);
        }
        catch (CultureNotFoundException)
        {
            // ignore the not found exception - that's ok for us
        }
        catch (ArgumentException)
        {
            // ignore - the language is not a valid culture name
        }

        // In the invariant mode, CreateSpecificCulture returns the invariant culture
        if (basic is null || basic.Name.Length == 0)
        {
            try
            {
                basic = new CultureInfo(language);
            }
            catch (CultureNotFoundException)
            {
                // In the invariant mode with PredefinedCulturesOnly, no culture other than the invariant one can be created
                return null;
            }
        }

        if (basic.Name.Equals(culture.Name, StringComparison.OrdinalIgnoreCase))
            return null;

        return basic;
    }

    /// <summary>
    /// From the list of available language files obtained using <see cref="ListTranslationFiles"/>, retrieve culture information (needed for language names and to switch application language).
    /// </summary>
    /// <param name="fileNames">The list of names obtained from <see cref="ListTranslationFiles"/>.</param>
    /// <returns>The list of<see cref="System.Globalization.CultureInfo"/>.</returns>
    /// <remarks>In the globalization-invariant mode of .NET, cultures other than the invariant one can be created only when <c>PredefinedCulturesOnly</c> is <see langword="false"/>; with the default
    /// setting of that mode, every name fails with <see cref="CultureNotFoundException"/>, and the file is skipped. The cultures created in that mode carry only their names, and a neutral culture
    /// (e.g., "de") is not turned into a specific one.</remarks>
    public static IList<CultureInfo> ListCultures(IList<string> fileNames)
    {
        if (fileNames is null)
            throw new ArgumentNullException(nameof(fileNames));

        IList<CultureInfo> result = [];
        string cultureName;
        CultureInfo cultureInfo;
        int idx;
        string fileExt;
        string nameOnly;
        foreach (var filename in fileNames)
        {
            fileExt = Path.GetExtension(filename);
            nameOnly = Path.GetFileNameWithoutExtension(filename);
#pragma warning disable CA1308 // In method '...', replace the call to 'ToLowerInvariant' with 'ToUpperInvariant'
            BaseParser? parser = FileFormats.GetParser(fileExt.ToLowerInvariant(), true);
#pragma warning restore CA1308 // In method '...', replace the call to 'ToLowerInvariant' with 'ToUpperInvariant'
            char localeSeparator = '_';

            if (parser is not null)
                localeSeparator = parser.GetLocaleSeparatorChar();

            idx = nameOnly.LastIndexOf(localeSeparator);
            if (idx >= 0 && idx < filename.Length - 1)
            {
                cultureName = nameOnly.Substring(idx + 1);
                try
                {
                    // We obtain the culture for the given code.
                    // If it is neutral (no region specified),
                    // we use CreateSpecificCulture method to obtain a culture for the default region.
                    // The mapping to default regions is hardcoded into .NET for all neutral cultures.
                    // In the globalization-invariant mode, CreateSpecificCulture returns the invariant culture; the culture of the name is kept then.
                    cultureInfo = new CultureInfo(cultureName);
                    if (cultureInfo.IsNeutralCulture)
                    {
                        CultureInfo specific = CultureInfo.CreateSpecificCulture(cultureName);
                        if (specific.Name.Length > 0)
                            cultureInfo = specific;
                    }

                    result.Add(cultureInfo);
                }
                catch (CultureNotFoundException)
                {
                    // ignore
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Loads the translation from the given text, choosing the parser based on the extension.
    /// </summary>
    /// <param name="translationText">The text to load the translation from.</param>
    /// <param name="fileExtension">The extension of the file to use for choosing the parser.</param>
    /// <param name="culture">An optional reference to the locale, whose translation is to be loaded. Makes sense for CSV and TSV formats that may contain multiple translations in one file.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <returns>A <seealso cref="Translation"/> instance or <see langword="null"/> if the parser could not be selected or if the parser failed to load the translation.</returns>
    /// <exception cref="GenericParserException"> and its descendants are thrown if parsing fails due to errors in format of the input.</exception>
    public static Translation? LoadTranslation(string translationText, string fileExtension, CultureInfo? culture, TextFormat? textProcessingMode)
    {
        BaseParser? parser = FileFormats.GetParser(fileExtension);
        if (parser is null)
            return null;

        return parser.LoadTranslation(translationText, culture, textProcessingMode);
    }

    /// <summary>
    /// Locates and loads the default translation.<para>This method is intended to be used when working with the writer classes.</para>
    /// </summary>
    /// <param name="fileName">The filename from which the translation should be loaded.</param>
    /// <returns>A <seealso cref="Translation"/> instance or <see langword="null"/> if a translation could not be loaded.</returns>
    public Translation? LoadDefaultTranslation(string fileName)
    {
        var parser = FileFormats.GetParser(Path.GetExtension(fileName));
        if (parser is null)
            return null;

        _defaultConfig ??= new TranslationConfiguration(assembly: null, defaultFile: fileName, @namespace: null, className: null, defaultFileLocale: string.Empty, textProcessingMode: TextFormat.None, delayedUnitCreation: false, onlyDeclareKeys: false, false);

        return GetTranslation(CultureInfo.InvariantCulture, tryLoadMissing: true);
    }

    /// <summary>
    /// "Forgets" the translation for the given culture so that upon the next attempt to access it, the translation gets loaded again.
    /// </summary>
    /// <param name="culture">The culture, whose translation should be dropped.</param>
    public void DropTranslation(CultureInfo culture)
    {
        if (culture is null)
            throw new ArgumentNullException(nameof(culture));

        // The map compares its keys case-insensitively, so the culture name is used as-is.
        Translations.TryRemove(culture.Name, out _);
    }

    /// <summary>
    /// <para>"Forgets" all translation so that upon the next attempt to access any translation, they get loaded again.</para>
    /// <para>The method is useful when it is necessary to rescan translations updated on the disk or in another storage.</para>
    /// </summary>
    public void DropAllTranslations()
    {
        Translations.Clear();

        _defaultTranslation = null;
    }

    /// <summary>
    /// Lists culture names listed in the configuration file, if one was used.
    /// </summary>
    /// <returns>The list of culture names (every name is contained in uppercase).</returns>
    public IList<string> ListCulturesInConfiguration()
    {
        List<string> result = [];
        if (_defaultConfig is null)
            return result;
        lock (_defaultConfig.Translations)
        {
#pragma warning disable S3267 // Loops should be simplified with "LINQ" expressions
            foreach (var item in _defaultConfig.Translations.Keys)
            {
                // We do not include "other" because we return only locale names, explicitly listed in the configuration.
                if (!TranslationConfiguration.KEY_TRANSLATION_OTHER.Equals(item, StringComparison.Ordinal))
                    result.Add(item);
            }
#pragma warning restore S3267 // Loops should be simplified with "LINQ" expressions
        }

        return result;
    }

    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(string key)
    {
        if (_defaultConfig is null)
            return TranslationEntry.Empty;

        return GetValue(_defaultConfig, key, CurrentCulture);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">The culture, for which the entry is needed.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(string key, CultureInfo culture)
    {
        if (_defaultConfig is null)
            return TranslationEntry.Empty;

        return GetValue(_defaultConfig, key, culture);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">The culture, for which the entry is needed.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(TranslationConfiguration config, string key, CultureInfo culture)
    {
        return GetValue(config, key, culture, out _);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">The culture, for which the entry is needed.</param>
    /// <param name="foundForCulture">Upon return, indicates if the requested entry was found for the specified culture or its base culture. <see langword="false" /> will be returned if a value from the default translation was used.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(TranslationConfiguration config, string key, CultureInfo culture, out bool foundForCulture)
    {
        return GetValue(config, key, culture, null, out foundForCulture);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration, trying each of the given language IDs in order.
    /// </summary>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="langIDs">The ordered list of language IDs, for which the entry is needed.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(string key, string[] langIDs)
    {
        if (_defaultConfig is null)
            return TranslationEntry.Empty;

        return GetValue(_defaultConfig, key, langIDs);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration, trying each of the given language IDs in order.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="langIDs">The ordered list of language IDs, for which the entry is needed.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(TranslationConfiguration config, string key, string[] langIDs)
    {
        return GetValue(config, key, langIDs, out _);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration, trying each of the given language IDs in order.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="langIDs">The ordered list of language IDs, for which the entry is needed.</param>
    /// <param name="foundForCulture">Upon return, indicates if the requested entry was found for one of the requested languages or one of their basic cultures. <see langword="false" /> will be returned if a value from the default translation was used.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(TranslationConfiguration config, string key, string[] langIDs, out bool foundForCulture)
    {
        return GetValue(config, key, null, langIDs, out foundForCulture);
    }

    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">An optional culture, for which the entry is needed.</param>
    /// <param name="langIDs">An optional, ordered list of language IDs, for which the entry is needed. Exact matches for every requested language are tried first, in array order; only if none of them matches are the corresponding basic/parent cultures tried, again in array order; only then is the default translation used.</param>
    /// <param name="foundForCulture">Upon return, indicates if the requested entry was found for the specified culture (or one of the requested languages) or a base culture thereof. <see langword="false" /> will be returned if a value from the default translation was used.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValue(TranslationConfiguration config, string key, CultureInfo? culture, string[]? langIDs, out bool foundForCulture)
    {
        TranslationEntry result = GetValueCore(config, key, culture, langIDs, out TranslationEntrySource source);
        foundForCulture = source is TranslationEntrySource.Culture or TranslationEntrySource.BasicCulture;
        return result;
    }

    /// <summary>
    /// Retrieves the value for the given culture and tells where it was found.
    /// <para>Use this method when the caller must distinguish the text of the requested culture from a fallback, for example to prefer another source of
    /// localized text over the default translation of Tlumach.</para>
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">The culture, for which the entry is needed.</param>
    /// <param name="source">Upon return, tells where the entry was found.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValueWithSource(TranslationConfiguration config, string key, CultureInfo culture, out TranslationEntrySource source)
    {
        if (culture is null)
            throw new ArgumentNullException(nameof(culture));

        return GetValueCore(config, key, culture, null, out source);
    }

    /// <summary>
    /// Retrieves the value for the given language IDs and tells where it was found.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="langIDs">The ordered list of language IDs, for which the entry is needed.</param>
    /// <param name="source">Upon return, tells where the entry was found.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValueWithSource(TranslationConfiguration config, string key, string[] langIDs, out TranslationEntrySource source)
        => GetValueCore(config, key, null, langIDs, out source);

    /// <summary>
    /// Retrieves the value for the given culture from the default configuration and tells where it was found.
    /// </summary>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">The culture, for which the entry is needed.</param>
    /// <param name="source">Upon return, tells where the entry was found. <see cref="TranslationEntrySource.NotFound"/> when the manager has no default configuration.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    public TranslationEntry GetValueWithSource(string key, CultureInfo culture, out TranslationEntrySource source)
    {
        if (_defaultConfig is null)
        {
            source = TranslationEntrySource.NotFound;
            return TranslationEntry.Empty;
        }

        return GetValueWithSource(_defaultConfig, key, culture, out source);
    }

    /// <summary>
    /// Copies a resolved entry into a translation so that later lookups find it directly, and records where it came from.
    /// </summary>
    /// <param name="translation">The translation to write into. Ignored when <see langword="null"/>.</param>
    /// <param name="key">The key to store the entry under.</param>
    /// <param name="entry">The entry to store.</param>
    /// <param name="origin">Where the entry was found: <see cref="TranslationEntrySource.BasicCulture"/> or <see cref="TranslationEntrySource.DefaultTranslation"/>.</param>
    private void CacheEntry(Translation? translation, string key, TranslationEntry entry, TranslationEntrySource origin)
    {
        if (translation is null)
            return;

#pragma warning disable CA2002 // Do not lock on objects with weak identity
        lock (translation)
        {
            if (!translation.ContainsKey(key))
            {
                translation.Add(key, entry);

                // Keys of a translation are compared case-insensitively, so the record must be, too.
                _borrowedEntries.GetValue(translation, static _ => new Dictionary<string, TranslationEntrySource>(StringComparer.OrdinalIgnoreCase))[key] = origin;
            }
        }
#pragma warning restore CA2002 // Do not lock on objects with weak identity
    }

    /// <summary>
    /// Tells whether the entry with the given key was copied into the translation from another translation. Must be called while the lock of the translation is held.
    /// </summary>
    private bool IsBorrowed(Translation translation, string key)
        => _borrowedEntries.TryGetValue(translation, out Dictionary<string, TranslationEntrySource>? borrowed) && borrowed.ContainsKey(key);

    /// <summary>
    /// Returns the origin of an entry that was copied into the translation from another translation, together with the entry.
    /// </summary>
    /// <param name="translation">The translation to look into. May be <see langword="null"/>.</param>
    /// <param name="key">The key of the entry.</param>
    /// <param name="entry">Upon return, the copied entry, or <see langword="null"/>.</param>
    /// <returns>The origin, or <see langword="null"/> when the translation holds no copied entry for the key.</returns>
    private TranslationEntrySource? GetBorrowedEntry(Translation? translation, string key, out TranslationEntry? entry)
    {
        entry = null;
        if (translation is null)
            return null;

#pragma warning disable CA2002 // Do not lock on objects with weak identity
        lock (translation)
        {
            if (_borrowedEntries.TryGetValue(translation, out Dictionary<string, TranslationEntrySource>? borrowed)
                && borrowed.TryGetValue(key, out TranslationEntrySource origin)
                && translation.TryGetValue(key, out entry))
            {
                return origin;
            }
        }
#pragma warning restore CA2002 // Do not lock on objects with weak identity

        entry = null;
        return null;
    }

#pragma warning disable MA0051 // Method is too long
    /// <summary>
    /// Retrieves the value based on the default configuration and culture.
    /// </summary>
    /// <param name="config">The configuration that specifies from where to load translations.</param>
    /// <param name="key">The key of the translation entry to retrieve.</param>
    /// <param name="culture">An optional culture, for which the entry is needed.</param>
    /// <param name="langIDs">An optional, ordered list of language IDs, for which the entry is needed. Exact matches for every requested language are tried first, in array order; only if none of them matches are the corresponding basic/parent cultures tried, again in array order; only then is the default translation used.</param>
    /// <param name="source">Upon return, tells where the entry was found.</param>
    /// <returns>The translation entry or an empty entry if nothing was found.</returns>
    private TranslationEntry GetValueCore(TranslationConfiguration config, string key, CultureInfo? culture, string[]? langIDs, out TranslationEntrySource source)
#pragma warning restore MA0051 // Method is too long
    {
        if (config is null)
            throw new ArgumentNullException(nameof(config));

#pragma warning disable MA0015 // config.DefaultFile is not a valid parameter name
        if (config.DefaultFile is null)
            throw new ArgumentNullException("config.DefaultFile");
#pragma warning restore MA0015

        if (culture is null && (langIDs is null || langIDs.Length == 0))
            throw new ArgumentException("Neither a CultureInfo nor language IDs were specified in a call to `GetValue`.");

        if (culture is not null && langIDs is not null)
            throw new ArgumentException("Either a CultureInfo or language IDs but not both should be specified in a call to `GetValue`.");

        if (key is null)
            throw new ArgumentNullException(nameof(key));

        source = TranslationEntrySource.NotFound;

        TextFormat textProcessingMode = config.TextProcessingMode ?? TextFormat.None;

        TranslationEntry? result = null;

        // The requested cultures, in the order in which they must be tried. Language IDs are parsed with
        // their literal name (not promoted via CultureInfo.CreateSpecificCulture), so that an exact match
        // for a neutral culture such as "de" is tried as "de" itself first - exactly as it would be if the
        // caller passed a neutral CultureInfo to one of the CultureInfo overloads. Promotion to a specific/
        // basic culture only happens in the second pass below, via FindBasicCulture.
        List<CultureInfo> cultures;
        if (culture is not null)
        {
            cultures = [culture];
        }
        else
        {
            cultures = new List<CultureInfo>(langIDs!.Length);
            foreach (string langID in langIDs)
            {
                try
                {
                    cultures.Add(new CultureInfo(langID));
                }
                catch (CultureNotFoundException)
                {
                    // ignore the not found exception - that's ok for us
                }
            }
        }

        // Per-language translation objects. These are tracked separately per requested language (rather
        // than in a single shared variable) so that a value resolved for one requested language is never
        // cached into another, unrelated language's translation.
        Translation?[] cultureLocalTranslations = new Translation?[cultures.Count];
        Translation?[] basicCultureLocalTranslations = new Translation?[cultures.Count];

        // First pass: try an exact match for every requested culture, in order.
        for (int idx = 0; idx < cultures.Count; idx++)
        {
            CultureInfo singleCulture = cultures[idx];

            // If the OnTranslationValueNeeded event is defined, fire it first and use its result if one is returned
            if (OnTranslationValueNeeded is not null)
            {
                TranslationValueEventArgs args = new(singleCulture, key);
                OnTranslationValueNeeded.Invoke(this, args);
                if (args.Entry is not null && TranslationEntryAcceptable(args.Entry, singleCulture, key, originalAssembly: null, originalFile: null, config.DirectoryHint))
                {
                    source = TranslationEntrySource.Culture;
                    return args.Entry;
                }

                if (args.Text is not null || args.EscapedText is not null)
                {
                    source = TranslationEntrySource.Culture;
                    return EntryFromEventArgs(args, textProcessingMode);
                }
            }

            if (!singleCulture.Name.Equals(config.DefaultFileLocale, StringComparison.OrdinalIgnoreCase))
            {
                // first, we try to obtain the translation entry from the culture-specific translation
                Translation? cultureLocalTranslation = null;
                result = TryGetEntryFromCulture(key, singleCulture.Name, config, singleCulture, false, ref cultureLocalTranslation);
                cultureLocalTranslations[idx] = cultureLocalTranslation;

                if (result is not null)
                {
                    source = TranslationEntrySource.Culture;
                    return FireTranslationValueFound(singleCulture, key, result, cultureLocalTranslation?.OriginalAssembly, cultureLocalTranslation?.OriginalFile, textProcessingMode);
                }
            }
        }

        // Second pass: at this point, we don't have an exact translation for any requested culture, so we
        // try to find a translation for the basic culture of every requested culture, in order (e.g., for
        // de-AT, it would be "de", and from there, "de-DE", in which we are interested)
        for (int idx = 0; idx < cultures.Count; idx++)
        {
            CultureInfo singleCulture = cultures[idx];

            // If requesting text for a non-default culture, deal with the culture-specific translation
            if (singleCulture.Name.Equals(config.DefaultFileLocale, StringComparison.OrdinalIgnoreCase))
                continue;

            Translation? cultureLocalTranslation = cultureLocalTranslations[idx];
            Translation? translation = null;

            // A copy from the basic culture is that basic culture's text, so it is returned without looking at the basic culture again. A copy from the default
            // translation shows that the basic culture had no text for the key when the copy was made, so the basic culture is skipped; the default translation
            // itself is consulted after every requested culture. DropTranslation of a single culture does not invalidate the copies that other cultures hold
            // (DropAllTranslations does).
            TranslationEntrySource? borrowedFrom = GetBorrowedEntry(cultureLocalTranslation, key, out TranslationEntry? borrowed);
            if (borrowedFrom == TranslationEntrySource.BasicCulture)
            {
                source = TranslationEntrySource.BasicCulture;
                return FireTranslationValueFound(singleCulture, key, borrowed!, cultureLocalTranslation!.OriginalAssembly, cultureLocalTranslation.OriginalFile, textProcessingMode);
            }

            if (borrowedFrom == TranslationEntrySource.DefaultTranslation)
                continue;

            if (cultureLocalTranslation is null || !cultureLocalTranslation.IsBasicCulture)
            {
                // try to find the basic culture, e.g., for de-AT, it would be "de", and from there, "de-DE", in which we are interested
                CultureInfo? basicCulture = FindBasicCulture(singleCulture);
                if (basicCulture is not null && !basicCulture.Name.Equals(config.DefaultFileLocale, StringComparison.OrdinalIgnoreCase))
                {
                    // next, try to obtain the translation entry from the basic-culture translation
                    Translation? basicCultureLocalTranslation = null;
                    result = TryGetEntryFromCulture(key, basicCulture.Name, config, basicCulture, true, ref basicCultureLocalTranslation);
                    basicCultureLocalTranslations[idx] = basicCultureLocalTranslation;

                    if (result is not null)
                    {
                        if (CacheDefaultTranslations)
                        {
                            // if a locale-specific translation exists for this same requested language, cache the value from the basic-culture translation in it so that in the future, no attempt to load or go to the basic-culture translation is needed
                            CacheEntry(cultureLocalTranslation, key, result, TranslationEntrySource.BasicCulture);
                        }

                        translation = basicCultureLocalTranslation;
                    }
                }
            }
            else
            {
                translation = cultureLocalTranslation;
            }

            if (result is not null)
            {
                source = TranslationEntrySource.BasicCulture;
                return FireTranslationValueFound(singleCulture, key, result, translation?.OriginalAssembly, translation?.OriginalFile, textProcessingMode);
            }
        }

        // At this point, we need a default translation.
        Translation? defaultTranslation = GetOrLoadDefaultTranslation(config);

        if (defaultTranslation is not null
            && DefaultConfiguration is not null
            && DefaultConfiguration.DefaultFileLocale is null
            && !string.IsNullOrEmpty(defaultTranslation.Locale))
        {
            DefaultConfiguration.DefaultFileLocale = defaultTranslation.Locale;
        }

        // Used only for reporting purposes (event args): the first requested culture, or the invariant
        // culture if none of the requested language IDs could be parsed into a CultureInfo.
        CultureInfo reportCulture = cultures.Count > 0 ? cultures[0] : CultureInfo.InvariantCulture;

        // Try loading from the default translation
        if (defaultTranslation is not null)
        {
#pragma warning disable CA2002 // Do not lock on objects with weak identity
            lock (defaultTranslation)
            {
                defaultTranslation.TryGetValue(key, out result);
            }
#pragma warning restore CA2002 // Do not lock on objects with weak identity

            if (result is not null && TranslationEntryAcceptable(result, CultureInfo.InvariantCulture, key, defaultTranslation.OriginalAssembly, defaultTranslation.OriginalFile, config.DirectoryHint))
            {
                if (CacheDefaultTranslations)
                {
                    // cache the value from the default translation into every requested language's culture-local and basic-culture translation that was looked at, so that future lookups for any of them are direct hits
                    for (int idx = 0; idx < cultures.Count; idx++)
                    {
                        CacheEntry(cultureLocalTranslations[idx], key, result, TranslationEntrySource.DefaultTranslation);
                        CacheEntry(basicCultureLocalTranslations[idx], key, result, TranslationEntrySource.DefaultTranslation);
                    }
                }

                source = TranslationEntrySource.DefaultTranslation;
                return FireTranslationValueFound(reportCulture, key, result, defaultTranslation.OriginalAssembly, defaultTranslation.OriginalFile, textProcessingMode);
            }
        }

        return FireTranslationValueNotFound(reportCulture, key, textProcessingMode);
    }

    private TranslationEntry? TryGetEntryFromCulture(string key, string cultureName, TranslationConfiguration config, CultureInfo culture, bool isBasicCulture, ref Translation? cultureLocalTranslation)
    {
        // Locate the translation set for the specified locale. The load happens under a gate specific to
        // this culture rather than under a lock covering the whole translation map, so a slow load does not
        // block lookups for other cultures.
        Translation translation = GetOrLoadTranslation(cultureName, config, culture);

        // pass the translation up so that if the value is not found, the one from the basic-locale or default translation will be written to this saved one
        cultureLocalTranslation = translation;

        if (isBasicCulture)
            translation.IsBasicCulture = true;

        TranslationEntry? result;

        // Only the dictionary probe is guarded. Resolving a reference can read files, and holding the
        // translation's lock across that would serialize unrelated lookups within the same culture.
#pragma warning disable CA2002 // Do not lock on objects with weak identity
        lock (translation)
        {
            // An entry that the cache copied here from another translation is not the own text of this culture. The second pass of GetValueCore reuses
            // a copy from the basic culture deliberately; everything else must reach its real source.
            if (translation.TryGetValue(key, out result) && IsBorrowed(translation, key))
                result = null;
        }
#pragma warning restore CA2002 // Do not lock on objects with weak identity

        // If the translation contains what we need, try using it
        if (result is not null
            && TranslationEntryAcceptable(result, culture, key, translation.OriginalAssembly, translation.OriginalFile, config.DirectoryHint))
        {
            return FireTranslationValueFound(culture, key, result, translation.OriginalAssembly, translation.OriginalFile, config.TextProcessingMode ?? TextFormat.None);
        }

        return null;
    }

    /// <summary>
    /// <para>Scans the assembly and optionally a disk directory for translation files.</para>
    /// <para>This method can recognize only the files with names that have the {base_name}_{locale-name}[.{supported_extension}] format, where 'locale-name' may be either language name (e.g., "en") or locale name (e.g., "en-US").</para>
    /// <para>The "_" character (underscore) is defined in the LocaleSeparatorChar property of the parser classes and can be replaced by another character if needed.</para>
    /// </summary>
    /// <param name="assembly">An optional assembly to look for translations.</param>
    /// <param name="defaultFileName">The base name of the file to look for. If it contains a recognized extension, the extension is stripped.</param>
    /// <returns>The list of filenames of files found in the corresponding directory.</returns>
    public IList<string> ListTranslationFiles(Assembly? assembly, string defaultFileName)
    {
        if (defaultFileName is null)
            throw new ArgumentNullException(nameof(defaultFileName));

        foreach (var extension in FileFormats.GetSupportedExtensions().Where((x) => defaultFileName.EndsWith(x, StringComparison.OrdinalIgnoreCase)))
        {
            defaultFileName = defaultFileName.Substring(0, defaultFileName.Length - extension.Length);
        }

        string fileNameMatch;
        char localeSeparator;
        BaseParser? parser;

        List<string> fileNames = [];

        if (LoadFromDisk)
        {
            string? filePath;
            if (string.IsNullOrEmpty(TranslationsDirectory))
                filePath = Path.GetDirectoryName(/*Assembly.GetExecutingAssembly().Location*/System.AppContext.BaseDirectory);
            else
                filePath = TranslationsDirectory;

            if (!string.IsNullOrEmpty(filePath))
            {
                // Enumerate all supported files, strip the extension, check if the file's base name matches "fileName", and add all matching filenames to the list

                string name;
                foreach (var extension in FileFormats.GetSupportedExtensions())
                {
                    parser = FileFormats.GetParser(extension, true);
                    localeSeparator = '_';

                    if (parser is not null)
                        localeSeparator = parser.GetLocaleSeparatorChar();

                    fileNameMatch = defaultFileName + localeSeparator;
#if NET9_0_OR_GREATER
                    var diskFiles = Directory.EnumerateFiles(filePath, "*" + extension, new EnumerationOptions() { RecurseSubdirectories = false, IgnoreInaccessible = true, MatchType = MatchType.Simple });
#else
                    var diskFiles = Directory.EnumerateFiles(filePath, "*" + extension);
#endif
                    foreach (var diskFile in diskFiles)
                    {
                        name = Path.GetFileName(diskFile);

                        // The expected name includes the base name + separator + at least two characters for a language name
                        if (name.StartsWith(fileNameMatch, StringComparison.OrdinalIgnoreCase) && (name.Length >= defaultFileName.Length + 2))
                            fileNames.Add(name);
                    }
                }
            }
        }

        if (assembly is not null)
        {
#pragma warning disable CA1307 // Specify StringComparison for clarity
            string resourceName = defaultFileName.Replace("/", ".").Replace(@"\", ".").ToUpperInvariant();

            string baseName;
            int idx;

            fileNameMatch = "." + defaultFileName;

            var resourceNames = assembly.GetManifestResourceNames();
#pragma warning disable CA1862 // Prefer the string comparison method overload of '...' that takes a 'StringComparison' enum value to perform a case-insensitive comparison
            var resourcePaths = resourceNames.Where(str => str.ToUpperInvariant().Contains(resourceName));
#pragma warning restore CA1862 // Prefer the string comparison method overload of '...' that takes a 'StringComparison' enum value to perform a case-insensitive comparison
#pragma warning restore CA1307 // Specify StringComparison for clarity

            foreach (var resourcePath in resourcePaths)
            {
                foreach (var extension in FileFormats.GetSupportedExtensions())
                {
                    // skip resources with unmatching extensions
                    if (!extension.Equals(Path.GetExtension(resourcePath), StringComparison.OrdinalIgnoreCase))
                        continue;

                    parser = FileFormats.GetParser(extension, true);
                    localeSeparator = '_';

                    if (parser is not null)
                        localeSeparator = parser.GetLocaleSeparatorChar();

                    // we enumerate language-specific files like "Strings_de-AT",
                    // and we have to match the generic name, such as "strings", with the name of the resource.
                    // But then, we add a specific name to the list so that we can turn it to the CultureInfo object

                    // Assuming e.g., Tlumach.Tests.Strings.arb to be the default translation file name,
                    // from Tlumach.Tests.Strings_en.arb, we first get
                    // Tlumach.Tests.Strings_en
                    baseName = resourcePath.Substring(0, resourcePath.Length - extension.Length);

                    // ...then find the '_' separator
                    idx = baseName.LastIndexOf(localeSeparator);

                    if (idx > 0)
                    {
                        // ... then obtain "Tlumach.Tests.Strings"
                        baseName = baseName.Substring(0, idx);

                        // ... check if the name ends with ".Strings"
                        if (baseName.EndsWith(fileNameMatch, StringComparison.OrdinalIgnoreCase))
                        {
                            //...take the position of ".Strings"
                            idx = baseName.LastIndexOf(fileNameMatch, StringComparison.OrdinalIgnoreCase);

                            // ... and from Tlumach.Tests.Strings_en.arb, take the name "Strings_en.arb"
                            if (idx < resourcePath.Length - 1)
                                fileNames.Add(resourcePath.Substring(idx + 1));
                        }
                    }
                }
            }
        }

        return fileNames;
    }

    private static TranslationEntry EntryFromEventArgs(TranslationValueEventArgs args, TextFormat textProcessingMode)
    {
        string? text = args.Text;
        string? escapedText = args.EscapedText;

        if (text is null && escapedText is not null)
            text = Utils.UnescapeString(escapedText);

        TranslationEntry entry = new(args.Key, text, escapedText);
        if (escapedText is not null)
            entry.ContainsPlaceholders = IsTemplatedText(escapedText, textProcessingMode);
        else
        if (text is not null)
            entry.ContainsPlaceholders = IsTemplatedText(text, textProcessingMode);

        return entry;
    }

    private static bool IsTemplatedText(string text, TextFormat textProcessingMode)
    {
        return BaseParser.StringHasParameters(text, textProcessingMode);
    }

    /// <summary>
    /// Checks whether the entry is usable.
    /// </summary>
    /// <param name="entry">The entry to check.</param>
    /// <param name="culture">The culture, for which the entry was found.</param>
    /// <param name="key">The key, for which the entry was found.</param>
    /// <param name="originalAssembly">An optional reference to the assembly, from which the translation was loaded.</param>
    /// <param name="originalFile">An optional reference to the file, from which the translation was loaded.</param>
    /// <param name="hintPath">An optional hint path, taken from the configuration.</param>
    /// <returns><see langword="true"/> if the entry is usable and <see langword="false"/> otherwise.</returns>
    private bool TranslationEntryAcceptable(TranslationEntry entry, CultureInfo culture, string key, Assembly? originalAssembly, string? originalFile, string? hintPath)
    {
        // We can use a translation entry when either it has the text specified or when there exists a reference that can be used

        if (entry.Text is not null)
            return true;

        if (entry.Reference is not null)
        {
            string? usedFile = null;
            string? referencedText;
            try
            {
                referencedText = InternalLoadFileContent(originalAssembly, entry.Reference, hintPath, ref usedFile, originalFile);
            }
            catch(Exception)
            {
                referencedText = null;
            }

            if (referencedText is null)
                referencedText = FireReferenceNotResolved(culture, key, entry.Reference);

            if (!string.IsNullOrEmpty(referencedText))
            {
                entry.Text = referencedText;
                return true;
            }
        }

        return false;
    }

    private string? FireReferenceNotResolved(CultureInfo culture, string key, string reference)
    {
        if (OnReferenceNotResolved is not null)
        {
            ReferenceNotResolvedEventArgs args = new(culture, key, reference);
            OnReferenceNotResolved.Invoke(this, args);
            return args.Text;
        }

        return '@' + reference;
    }

    protected override Translation TranslationFileNotFound(CultureInfo culture)
    {
        Translation? result = null;

        if (OnTranslationFileNotFound is not null)
        {
            TranslationFileNotFoundEventArgs args = new(culture);
            OnTranslationFileNotFound.Invoke(this, args);
            result = args.Translation;
        }

        if (result is not null)
            return result;

        return new Translation(culture.Name); // we use an empty translation here, but we cannot use a static instance because this particular instance will be filled with entries from the default translations one by one once they are accessed.
    }

    private TranslationEntry FireTranslationValueFound(CultureInfo culture, string key, TranslationEntry entry, Assembly? originalAssembly, string? originalFile, TextFormat textProcessingMode)
    {
        if (OnTranslationValueFound is not null)
        {
            TranslationValueEventArgs args = new(culture, key);

            try
            {
                entry.Lock();
                OnTranslationValueFound.Invoke(this, args);
            }
            finally
            {
                entry.Unlock();
            }

            // If the handler has provided the entry, validate and return it.
            if (args.Entry == entry)
                return entry;

            if (args.Entry is not null && TranslationEntryAcceptable(args.Entry, culture, key, originalAssembly, originalFile, null))
                return args.Entry;

            // If just a text was provided - great, we create an entry based on this text.
            if (args.Text is not null || args.EscapedText is not null)
                return EntryFromEventArgs(args, textProcessingMode);
        }

        return entry;
    }

    private TranslationEntry FireTranslationValueNotFound(CultureInfo culture, string key, TextFormat textProcessingMode)
    {
        if (OnTranslationValueNotFound is not null)
        {
            TranslationValueEventArgs args = new(culture, key);
            OnTranslationValueNotFound.Invoke(this, args);

            // If the handler has provided the entry, validate and return it.
            // When a new entry is provided, we accept entries only with the text but not with a reference (a handler should resolve references itself).
            if (args.Entry is not null && (args.Entry.Text is not null) && args.Entry.Reference is null)
                return args.Entry;

            // If just a text was provided - great, we create an entry based on this text.
            if (args.Text is not null || args.EscapedText is not null)
                return EntryFromEventArgs(args, textProcessingMode);
        }

        // Nothing was found, return an empty entry.
        return TranslationEntry.Empty;
    }

    /// <summary>
    /// This method should be called when a change of the system culture is detected, so that IF the default culture of the TranslationManager is set to <seealso cref="CultureInfo.CurrentCulture"/>, the manager can notify listeners about the change.
    /// </summary>
    public void SystemCultureUpdated()
    {
        // Notify listeners about the change only if the current culture is used as the default culture and the context culture is not used.
        if ((_culture == CultureInfo.CurrentCulture || _culture == CultureInfo.CurrentUICulture) && (!_useContextCulture))
        {
            // Notify listeners about the change
            OnCultureChanged?.Invoke(this, new CultureChangedEventArgs(_culture));
        }
    }

    protected override string GetContent(Assembly? assembly, string fileName, CultureInfo culture)
    {
        if (OnFileContentNeeded != null)
        {
            FileContentNeededEventArgs args = new(assembly, fileName, culture);
            OnFileContentNeeded.Invoke(this, args);
            return args.Content;
        }

        return string.Empty;

    }
}
