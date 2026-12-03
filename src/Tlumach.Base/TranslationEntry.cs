// <copyright file="TranslationEntry.cs" company="Allied Bits Ltd.">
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

using System.Collections.Specialized;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif
using System.Globalization;
using System.Text;

#if GENERATOR
namespace Tlumach.Generator;
#else
namespace Tlumach.Base;
#endif

#pragma warning disable CA1510 // Use 'ArgumentNullException.ThrowIfNull' instead of explicitly throwing a new exception instance
#pragma warning disable S1066 // Mergeable "if" statements should be combined

/// <summary>
/// <para>
/// Represents an entry in the translation file.
/// An entry may have a value (some text in a specific language) or be a reference to an external file with a translation.
/// </para>
/// <para>
/// Instances of this class are always owned by a dictionary which keeps the keys,
/// and that dictionary is transferred in a way that specifies the locale.
/// For this reason, TranslationEntry does not hold a key or locale ID.
/// </para>
/// </summary>
public class TranslationEntry
{
    private bool _locked;
    private string? _text;
    private string? _escapedText;
    private string? _reference;
    private Dictionary<string, string>? _customProperties;

    /// <summary>
    /// Gets a static instance that represents an empty entry.
    /// </summary>
    public static TranslationEntry Empty { get; }

    /// <summary>
    /// Gets the original key of the entry.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets or sets a localized text. This text has been un-escaped (if needed) during loading from the translation file.
    /// </summary>
    public string? Text
    {
        get => _text;
        set
        {
            CheckNotLocked();
            _text = value;
        }
    }

    /// <summary>
    /// Gets or sets a localized text that has not been un-escaped. This text is used when evaluating if the localized text contains templates and when processing those templates.
    /// </summary>
    public string? EscapedText
    {
        get => _escapedText;
        set
        {
            CheckNotLocked();
            _escapedText = value;
        }
    }

    /// <summary>
    /// Indicates that the text is a template and contains placeholders. When it is, use the <see cref="ProcessTemplatedValue(CultureInfo, TextFormat, object?[])"/> method or its overloads to format the template.
    /// </summary>
    public bool ContainsPlaceholders { get; set; }

    /// <summary>
    /// Gets or sets an optional reference to an external file with the translation value.
    /// <para>A reference is set by the parser when the text starts with '@' (at) and the <see cref="BaseParser.RecognizeFileRefs"/> property is <see langword="true"/>.</para>
    /// </summary>
    public string? Reference
    {
        get => _reference;
        set
        {
            CheckNotLocked();
            _reference = value;
        }
    }

    /// <summary>
    /// Gets or sets an optional target of the entry.
    /// <para>Targets are defined in the ARB specification as attributes of HTML elements to which the content should be assigned.</para>
    /// </summary>
    public string? Target { get; set; }

    /// <summary>
    /// Gets or sets an optional type of the entry.
    /// <para>Describes the type of resource. Possible values are "text", "image", "css".</para>
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// Gets or sets an optional description of the context.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///  Gets or sets an optional original text that was translated.
    /// </summary>
    public string? SourceText { get; set; }

    /// <summary>
    /// Gets or sets an optional description of the entry.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets an optional comment of the entry.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Gets or sets an optional reference to a screenshot of the entry.
    /// </summary>
    public string? Screen { get; set; }

    /// <summary>
    /// Gets or sets an optional reference to a video of the entry.
    /// </summary>
    public string? Video { get; set; }

    /// <summary>
    /// Gets or sets an optional translation phase/state (e.g., "extraction", "translation", "review"). Used in XLIFF format.
    /// </summary>
    public string? Phase { get; set; }

    /// <summary>
    /// Gets or sets the date of the last change to this entry. Used in XLIFF format.
    /// </summary>
    public DateTime? ChangeDate { get; set; }

    /// <summary>
    /// Gets or sets an optional reason for the last change. Used in XLIFF format.
    /// </summary>
    public string? ChangeReason { get; set; }

    /// <summary>
    /// Gets an optional collection of placeholder descriptions.
    /// </summary>
    public List<Placeholder>? Placeholders { get; private set; }

    /// <summary>
    /// Gets the custom properties of the entry, by their names, or <see langword="null"/> when the entry has none.
    /// <para>The ARB parser stores here the properties of the metadata of a key (the "@key" object) whose names start with "x-", such as the logging metadata used by the generator
    /// (<c>x-log-level</c>, <c>x-log-event-id</c>, <c>x-log-event-name</c>, and <c>x-log-exception</c>). A string is stored as it is, a number or a boolean as it is written in the file.</para>
    /// </summary>
    public IReadOnlyDictionary<string, string>? CustomProperties => _customProperties;

    public KeyLocation? KeyLocated { get; }

    static TranslationEntry()
    {
        Empty = new TranslationEntry();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslationEntry"/> class.
    /// </summary>
    public TranslationEntry()
    {
        // Default constructor does nothing
        Key = string.Empty;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslationEntry"/> class.
    /// </summary>
    /// <param name="key">The key to which the translation entry corresponds.</param>
    /// <param name="text">An optional localized text of the translation entry that has been un-escaped if necessary.</param>
    /// <param name="escapedText">An optional localized text of the translation entry that has not been un-escaped.</param>
    /// <param name="reference">An optional reference to an external file with the text.</param>
    /// <param name="keyLocation">The location of the entry in the original file.</param>
    public TranslationEntry(string key, string? text, string? escapedText = null, string? reference = null, KeyLocation? keyLocation = null)
    {
        Key = key;
        Text = text;
        EscapedText = escapedText;
        Reference = reference;
        KeyLocated = keyLocation;
    }

    /// <summary>
    /// Sets a custom property of the entry (see <see cref="CustomProperties"/>).
    /// </summary>
    /// <param name="name">The name of the property. Names are compared ignoring case.</param>
    /// <param name="value">The value of the property.</param>
    public void SetCustomProperty(string name, string value)
    {
        (_customProperties ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[name] = value;
    }

    public void AddPlaceholder(Placeholder placeholder)
    {
        Placeholders ??= [];
        Placeholders.Add(placeholder);
    }

    /// <summary>
    /// Finds the declaration for a placeholder name, matching case-insensitively and taking the first
    /// declaration when several share a name.
    /// </summary>
    /// <param name="placeholderName">The placeholder name to look for.</param>
    /// <returns>The declaration, or <see langword="null"/> when the name is not declared.</returns>
    /// <remarks>An indexed loop rather than <c>FirstOrDefault</c> with a predicate: the predicate would
    /// capture <paramref name="placeholderName"/>, allocating a closure and a delegate for every
    /// placeholder of every formatting call.</remarks>
    private Placeholder? FindDeclaredPlaceholder(string placeholderName)
    {
        List<Placeholder>? placeholders = Placeholders;
        if (placeholders is null)
            return null;

        for (int i = 0; i < placeholders.Count; i++)
        {
            if (placeholders[i].Name.Equals(placeholderName, StringComparison.OrdinalIgnoreCase))
                return placeholders[i];
        }

        return null;
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with actual values and returns the final text.
    /// </summary>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="getPlaceholderValueFunc">The function which will be called to obtain values for the placeholders.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    public string ProcessTemplatedValue(CultureInfo culture, TextFormat textProcessingMode, Func<string, int, object?> getPlaceholderValueFunc)
    {
        return InternalProcessTemplatedValue(getPlaceholderValueFunc, culture, textProcessingMode);
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with actual values and returns the final text.
    /// </summary>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="placeholderValuesObjArray">The values for the placeholders of the entry.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    public string ProcessTemplatedValue(CultureInfo culture, TextFormat textProcessingMode, params object?[] placeholderValuesObjArray)
    {
        if (textProcessingMode != TextFormat.DotNet && textProcessingMode != TextFormat.Arb && textProcessingMode != TextFormat.ArbNoEscaping && textProcessingMode != TextFormat.Apple)
        {
            return Text ?? string.Empty;
        }
        else
        /*if (textProcessingMode == TextFormat.DotNet) // with .NET, we simply use the .NET formatter
        {
            return string.IsNullOrEmpty(Text)
                ? string.Empty
                : string.Format(culture, Text, placeholderValuesOrderedDict);
        }
        else*/
        {
            // In the case of Arb format, we need to pick parameters by index
            return InternalProcessTemplatedValue(
                (key, index) =>
                {
                    if (textProcessingMode == TextFormat.DotNet)
                    {
                        // Probably, the key starts with a number that is the index of a parameter (like this works in .NET format strings).
                        // Try this assumption, and if there is an index in the key, use the index as a key in the 'placeholderValuesOrderedDict' parameter.
                        int idx = Utils.GetLeadingNonNegativeNumber(key, out _);
                        if (idx >= 0 && idx < placeholderValuesObjArray.Length)
                        {
                            object? value = placeholderValuesObjArray[idx];
                            return value is null ? "null" : value;
                        }
                    }

                    if (index >= 0 && index < placeholderValuesObjArray.Length)
                    {
                        object? value = placeholderValuesObjArray[index];
                        return value is null ? "null" : value;
                    }
                    else
                    {
                        return null;
                    }
                },
                culture,
                textProcessingMode);
        }
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with actual values and returns the final text.
    /// <para>Case-sensitivity of lookup in the provided dictionary is defined by the dictionary, not by Tlumach code.</para>
    /// </summary>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="placeholderValuesDict">The values for the placeholders of the entry.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    public string ProcessTemplatedValue(CultureInfo culture, TextFormat textProcessingMode, IDictionary<string, object?> placeholderValuesDict)
    {
        return InternalProcessTemplatedValue(
            (key, _) =>
            {
                // This will cover the case of named parameters, and if the parameters are requested by index, the caller can provide numbers as string keys.
                if (placeholderValuesDict.TryGetValue(key, out object? value))
                {
                    return value is null ? "null" : value;
                }

                if (textProcessingMode == TextFormat.DotNet)
                {
                    // Probably, the key starts with a number that is the index of a parameter (like this works in .NET format strings).
                    // Try this assumption, and if there is an index in the key, use the index as a key in the 'placeholderValuesOrderedDict' parameter.
                    Utils.GetLeadingNonNegativeNumber(key, out int charsUsed);
                    if (charsUsed > 0 && placeholderValuesDict.TryGetValue(key.Substring(0, charsUsed), out object? result))
                    {
                        return result is null ? "null" : result;
                    }
                }

                return null;
            },
            culture,
            textProcessingMode);
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with actual values and returns the final text.
    /// </summary>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="placeholderValuesOrderedDict">The values for the placeholders of the entry.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    public string ProcessTemplatedValue(CultureInfo culture, TextFormat textProcessingMode, OrderedDictionary placeholderValuesOrderedDict)
    {
        return InternalProcessTemplatedValue(
            (key, index) =>
            {
                // This will cover the case of named parameters, and if the parameters are requested by index, the caller can provide numbers as string keys.
                if (placeholderValuesOrderedDict.Contains(key))
                {
                    object? value = placeholderValuesOrderedDict[key];
                    return value is null ? "null" : value;
                }

                if (textProcessingMode == TextFormat.DotNet)
                {
                    // Probably, the key starts with a number that is the index of a parameter (like this works in .NET format strings).
                    // Try this assumption, and if there is an index in the key, use the index as a key in the 'placeholderValuesOrderedDict' parameter.
                    int idx = Utils.GetLeadingNonNegativeNumber(key, out var charsUsed);
                    if (idx >= 0 && idx < placeholderValuesOrderedDict.Count)
                    {
                        object? value = placeholderValuesOrderedDict[idx];
                        return value is null ? "null" : value;
                    }
                    else
                    if (charsUsed > 0)
                    {
                        key = key.Substring(0, charsUsed);
                        if (placeholderValuesOrderedDict.Contains(key))
                        {
                            object? value = placeholderValuesOrderedDict[key];
                            return value is null ? "null" : value;
                        }
                    }
                }

                if (index >= 0 && index < placeholderValuesOrderedDict.Count)
                {
                    object? value = placeholderValuesOrderedDict[index];
                    return value is null ? "null" : value;
                }

                return null;
            },
            culture,
            textProcessingMode);
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with actual values and returns the final text.
    /// </summary>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="placeholderValues">The values for the placeholders of the entry.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    /// <remarks>The concrete type of <paramref name="placeholderValues"/> is discovered at run time, which the trimmer cannot
    /// follow. In a trimmed or NativeAOT application its properties may have been removed, and the placeholders will then
    /// resolve as if no value had been supplied. Use <see cref="ProcessTemplatedValueFrom{T}(CultureInfo, TextFormat, T)"/>
    /// to keep anonymous types and other property bags working.</remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("The public properties of the run-time type of 'placeholderValues' may be removed by the trimmer. Use ProcessTemplatedValueFrom<T> instead.")]
#endif
    public string ProcessTemplatedValue(CultureInfo culture, TextFormat textProcessingMode, object placeholderValues)
    {
        return ProcessTemplatedObjectValue(placeholderValues?.GetType()!, placeholderValues!, culture, textProcessingMode);
    }

    /// <summary>
    /// Processes the templated translation entry by substituting the placeholders with the values taken from the public
    /// properties of <paramref name="placeholderValues"/> and returns the final text.
    /// </summary>
    /// <typeparam name="T">The type that supplies the placeholder values through its public properties. The trimmer is told
    /// to preserve those properties, which is what makes this method safe in trimmed and NativeAOT applications.</typeparam>
    /// <param name="culture">The culture/locale for which the text is needed.</param>
    /// <param name="textProcessingMode">The required text processing mode.</param>
    /// <param name="placeholderValues">The values for the placeholders of the entry.</param>
    /// <returns>The requested text or an empty string.</returns>
    /// <exception cref="TemplateProcessingException">thrown if processing of the template fails.</exception>
    /// <remarks>The properties are looked up on <c>typeof(T)</c>. With an anonymous type the compiler infers
    /// <typeparamref name="T"/> as that anonymous type, so the lookup works as expected. If the argument is statically typed
    /// as <see cref="object"/>, however, <typeparamref name="T"/> is inferred as <see cref="object"/> and no properties are
    /// found — declare the variable with its concrete type, or call the method with an explicit type argument.</remarks>
    public string ProcessTemplatedValueFrom<
#if NET5_0_OR_GREATER
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
#endif
        T>(CultureInfo culture, TextFormat textProcessingMode, T placeholderValues)
    {
        return ProcessTemplatedObjectValue(typeof(T), placeholderValues!, culture, textProcessingMode);
    }

    private string ProcessTemplatedObjectValue(
#if NET5_0_OR_GREATER
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
#endif
        Type placeholderValuesType,
        object placeholderValues,
        CultureInfo culture,
        TextFormat textProcessingMode)
    {
        return InternalProcessTemplatedValue(
            (key, index) =>
            {
                object? value = null;

                if (Utils.TryGetPropertyValue(placeholderValuesType, placeholderValues, key, out value))
                    return value is null ? "null" : value;

                if (textProcessingMode == TextFormat.DotNet)
                {
                    // Probably, the key starts with a number that is the index of a parameter (like this works in .NET format strings).
                    // Try this assumption, and if there is an index in the key, use the index as a key in the 'placeholderValuesOrderedDict' parameter.
                    int idx = Utils.GetLeadingNonNegativeNumber(key, out _);
                    if (TryGetValueFromArray(placeholderValues, idx, out value))
                        return value;
                }

                if (TryGetValueFromArray(placeholderValues, index, out value))
                    return value;

                return null;
            },
            culture,
            textProcessingMode);
    }

    private static bool TryGetValueFromArray(object placeholderValues, int index, out object? value)
    {
        value = null;

        if (index >= 0)
        {
            if ((placeholderValues is object[] objArr) && (index < objArr.Length))
            {
                value = objArr[index];
                if (value is null)
                    value = "null";
                return true;
            }

            if ((placeholderValues is Array arr) && (index < arr.Length))
            {
                value = arr.GetValue(index);
                if (value is null)
                    value = "null";
                return true;
            }

            // A lone scalar may be passed as the value for a single placeholder, so use it as-is. Anything else is a property
            // bag whose properties simply did not match the placeholder name; returning the object itself here would splice its
            // ToString() into the translated text, which is never what the caller meant. Report a miss instead, so that the
            // OnPlaceholderValueNeeded machinery can deal with it.
            if (IsScalarPlaceholderValue(placeholderValues))
            {
                value = placeholderValues ?? "null";
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether the object is a single self-contained value rather than a container of named placeholder values.
    /// </summary>
    /// <param name="placeholderValues">An object to check.</param>
    /// <returns><see langword="true"/> if the object may stand in for a placeholder value on its own.</returns>
    private static bool IsScalarPlaceholderValue(object? placeholderValues)
    {
        return placeholderValues is null
            || placeholderValues is string
            || placeholderValues is bool
            || placeholderValues is char
            || placeholderValues is DateTime
            || placeholderValues is DateTimeOffset
            || placeholderValues is TimeSpan
            || placeholderValues is Guid
            || placeholderValues is Enum
            || Utils.IsBoxedNumber(placeholderValues);
    }

    internal string InternalProcessTemplatedValue(Func<string, int, object?> getPlaceholderValueFunc, CultureInfo culture, TextFormat textProcessingMode = TextFormat.None)
    {
        // No text to process. Return the empty string.
        if (string.IsNullOrEmpty(EscapedText) && string.IsNullOrEmpty(Text))
            return string.Empty;

        // No escaping, no placeholders. Just return the text.
        if (textProcessingMode == TextFormat.None)
            return EscapedText ?? Text ?? string.Empty;

        // No placeholders. Just return the text, possibly un-escaping it.
        if (textProcessingMode == TextFormat.BackslashEscaping)
        {
            if (EscapedText is not null)
                return Utils.UnescapeString(EscapedText);
            else
                return Text ?? string.Empty;
        }

        // validate some parameters (better late than never)
        if (getPlaceholderValueFunc is null)
            throw new ArgumentNullException(nameof(getPlaceholderValueFunc));

        culture ??= CultureInfo.InvariantCulture;

        bool shouldUnescape;
        string inputText;

        if (!string.IsNullOrEmpty(EscapedText))
        {
            // no un-escaping is done in ArbNoEscaping mode
            shouldUnescape = textProcessingMode != TextFormat.ArbNoEscaping;
            inputText = EscapedText!;
        }
        else
        {
            shouldUnescape = false;
            inputText = Text!;
        }

        int placeholderIndex = -1;

        return InternalProcessTemplatedText(inputText, shouldUnescape, ref placeholderIndex, getPlaceholderValueFunc, culture, textProcessingMode);
    }

    private string InternalProcessTemplatedText(string inputText, bool shouldUnescape, ref int placeholderIndex, Func<string, int, object?> getPlaceholderValueFunc, CultureInfo culture, TextFormat textProcessingMode)
    {
        StringBuilder builder = RentBuilder(inputText.Length);
        try
        {
            return InternalProcessTemplatedText(builder, inputText, shouldUnescape, ref placeholderIndex, getPlaceholderValueFunc, culture, textProcessingMode);
        }
        finally
        {
            ReturnBuilder(builder);
        }
    }

#pragma warning disable MA0051 // Method is too long
    private string InternalProcessTemplatedText(StringBuilder builder, string inputText, bool shouldUnescape, ref int placeholderIndex, Func<string, int, object?> getPlaceholderValueFunc, CultureInfo culture, TextFormat textProcessingMode)
#pragma warning restore MA0051 // Method is too long
    {
        int charCode;
        char nextChar;
        int pointer = 0;
        bool inQuotes = false;
        int openBraceCount = 0;

        // Created on demand and reused for every placeholder in this template, rather than once per
        // placeholder. Only the Arb modes consume it.
        Func<string, int, (object?, int)>? nestedProcessor = null;

        while (pointer < inputText.Length)
        {
            char c = inputText[pointer];
            if (shouldUnescape && (textProcessingMode == TextFormat.DotNet))
            {
                if (c == Utils.C_BACKSLASH)
                {
                    pointer++;
                    if (pointer < inputText.Length)
                    {
                        nextChar = inputText[pointer];
                        switch (nextChar)
                        {
                            case Utils.C_DOUBLE_QUOTE:
                                builder.Append(Utils.C_DOUBLE_QUOTE);
                                pointer++;
                                continue;
                            case Utils.C_BACKSLASH:
                                builder.Append(Utils.C_BACKSLASH);
                                pointer++;
                                continue;
                            case '/':
                                builder.Append('/');
                                pointer++;
                                continue;
                            case 'b':
                                builder.Append('\b');
                                pointer++;
                                continue;
                            case 'f':
                                builder.Append('\f');
                                pointer++;
                                continue;
                            case 'n':
                                builder.Append('\n');
                                pointer++;
                                continue;
                            case 'r':
                                builder.Append('\r');
                                pointer++;
                                continue;
                            case 't':
                                builder.Append('\t');
                                pointer++;
                                continue;
                            case 'u':
                                if (pointer + 4 < inputText.Length)
                                {
                                    string hex = inputText.Substring(pointer + 1, 4);
                                    if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, culture, out charCode))
                                        builder.Append((char)charCode);
                                    else
                                        builder.Append(Utils.C_BACKSLASH).Append('u').Append(hex);

                                    // Step over the 'u' and all four hex digits. The other escape cases
                                    // advance by one because they consume a single character; this one has
                                    // five to consume, and stopping a character short re-emitted the last
                                    // hex digit as literal text.
                                    pointer += 5;
                                    continue;
                                }
                                else
                                {
                                    // Incomplete sequence
                                    builder.Append(Utils.C_BACKSLASH).Append('u');
                                    pointer++;
                                    continue;
                                }

                            default:
                                builder.Append(Utils.C_BACKSLASH).Append(nextChar);
                                pointer++;
                                continue;
                        }
                    }
                    else
                    {
                        throw new TemplateParserException("Incomplete escape sequence (hanging backslash '\\' detected) in the following text:\n" + inputText);
                    }
                }
            }

            if (textProcessingMode == TextFormat.Arb)
            {
                if (c == Utils.C_SINGLE_QUOTE)
                {
                    pointer++;
                    if (pointer == inputText.Length)
                    {
                        inQuotes = !inQuotes;
                        continue;
                    }

                    if (inputText[pointer] == Utils.C_SINGLE_QUOTE)
                    {
                        builder.Append(Utils.C_SINGLE_QUOTE);
                        pointer++;
                        continue;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                        c = inputText[pointer];
                    }
                }
            }

            // Apple printf-style placeholder processing
            if (textProcessingMode == TextFormat.Apple && c == '%')
            {
                pointer++;
                if (pointer >= inputText.Length)
                {
                    builder.Append('%');
                    break;
                }

                char pc = inputText[pointer];

                // %% → literal %
                if (pc == '%')
                {
                    builder.Append('%');
                    pointer++;
                    continue;
                }

                // Record the start of the specifier for fallback
                int specStart = pointer - 1;

                // %#@TOKEN@ — Apple String Catalog substitution token
                if (pc == '#')
                {
                    pointer++; // skip '#'
                    if (pointer < inputText.Length && inputText[pointer] == '@')
                    {
                        pointer++; // skip '@'
                        int tokenStart = pointer;
                        while (pointer < inputText.Length && inputText[pointer] != '@')
                            pointer++;
                        if (pointer < inputText.Length && pointer > tokenStart)
                        {
                            string tokenName = inputText.Substring(tokenStart, pointer - tokenStart);
                            pointer++; // skip closing '@'
                            placeholderIndex++;
                            object? tokenValue = getPlaceholderValueFunc(tokenName, placeholderIndex);
                            if (tokenValue is null)
                                builder.Append(inputText, specStart, pointer - specStart);
                            else
                                builder.Append(Utils.ToText(tokenValue, culture));
                            continue;
                        }
                    }

                    // Malformed — emit literally
                    builder.Append(inputText, specStart, pointer - specStart);
                    continue;
                }

                // Optional positional index  n$  (1-based, e.g. %1$@)
                int positionalIndex = -1;
                int digitStart = pointer;
                while (pointer < inputText.Length && char.IsDigit(inputText[pointer]))
                    pointer++;
                if (pointer < inputText.Length && inputText[pointer] == '$' && pointer > digitStart)
                {
#pragma warning disable CA1305
                    positionalIndex = int.Parse(inputText.Substring(digitStart, pointer - digitStart)) - 1;
#pragma warning restore CA1305
                    pointer++; // skip '$'
                }
                else
                {
                    pointer = digitStart; // backtrack — no positional index
                }

                // Optional length modifier: l, ll, h, z, q
                if (pointer < inputText.Length && (inputText[pointer] == 'l' || inputText[pointer] == 'h' || inputText[pointer] == 'z' || inputText[pointer] == 'q'))
                {
                    pointer++;
                    if (pointer < inputText.Length && inputText[pointer] == 'l')
                        pointer++; // ll
                }

                if (pointer >= inputText.Length)
                {
                    // Incomplete specifier — emit literally
                    builder.Append(inputText, specStart, pointer - specStart);
                    continue;
                }

                char spec = inputText[pointer];
                pointer++;

                bool isValidSpec = spec == '@' || spec == 'd' || spec == 'i' || spec == 'u' ||
                                   spec == 'f' || spec == 's' || spec == 'x' || spec == 'X' ||
                                   spec == 'o' || spec == 'e' || spec == 'E' || spec == 'g' ||
                                   spec == 'G' || spec == 'c';

                if (!isValidSpec)
                {
                    // Not a recognised specifier — emit literally and step back
                    builder.Append(inputText, specStart, pointer - specStart);
                    continue;
                }

                placeholderIndex++;
                int resolvedIndex = positionalIndex >= 0 ? positionalIndex : placeholderIndex;

                object? value = getPlaceholderValueFunc(GetSpecifierKey(spec), resolvedIndex);

                if (value is null)
                {
                    // No value supplied — emit the original specifier unchanged
                    builder.Append(inputText, specStart, pointer - specStart);
                    continue;
                }

                // The conversions below report failure instead of throwing for the cases a caller can
                // realistically hit — a string or a type that is not convertible at all. The fallback text
                // is the same one the previous try/catch produced.
                string formatted;
                switch (spec)
                {
                    case 'd':
                    case 'i':
                        formatted = Utils.TryConvertToInt64(value, culture, out long dValue)
                            ? dValue.ToString("D", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'u':
                        formatted = Utils.TryConvertToUInt64(value, culture, out ulong uValue)
                            ? Utils.ToText(uValue, culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'f':
                        formatted = Utils.TryConvertToDouble(value, culture, out double fValue)
                            ? fValue.ToString("F", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'e':
                    case 'E':
                        formatted = Utils.TryConvertToDouble(value, culture, out double eValue)
                            ? eValue.ToString(spec == 'e' ? "e" : "E", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'g':
                    case 'G':
                        formatted = Utils.TryConvertToDouble(value, culture, out double gValue)
                            ? gValue.ToString(spec == 'g' ? "g" : "G", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'x':
                        formatted = Utils.TryConvertToInt64(value, culture, out long xValue)
                            ? xValue.ToString("x", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'X':
                        formatted = Utils.TryConvertToInt64(value, culture, out long upperXValue)
                            ? upperXValue.ToString("X", culture)
                            : Utils.ToText(value, culture);
                        break;
                    case 'o':
                        formatted = Utils.TryConvertToInt64(value, culture, out long oValue)
                            ? Convert.ToString(oValue, 8)
                            : Utils.ToText(value, culture);
                        break;
                    default: // @, s, c, and anything else
                        formatted = Utils.ToText(value, culture);
                        break;
                }

                builder.Append(formatted);
                continue;
            }

            // Finally, get to placeholders
            if (c == '{' && !inQuotes)
            {
                pointer++;
                if (pointer < inputText.Length)
                {
                    nextChar = inputText[pointer];
                    if (textProcessingMode == TextFormat.DotNet && nextChar == '{')
                    {
                        builder.Append(c);
                        pointer++;
                        continue;
                    }

                    int startOfParam = pointer;

                    openBraceCount = 1;

                    // grab everything until all braces are closed
                    while (pointer < inputText.Length && openBraceCount > 0)
                    {
                        if (inputText[pointer] == '}')
                        {
                            openBraceCount--;
                        }
                        else
                        if (inputText[pointer] == '{')
                        {
                            openBraceCount++;
                            //if (textProcessingMode == TextFormat.DotNet)
                            //    throw new TemplateParserException("An inlaid open curly brace ('{') detected in the following text:\n" + inputText);
                        }

                        pointer++;
                    }

                    // We have captured all of the placeholder
                    if (openBraceCount == 0)
                    {
                        // take the placeholder itself
                        string placeholderContent = inputText.Substring(startOfParam, pointer - startOfParam - 1);

                        placeholderIndex++; // we started with -1 in order to make index == 0 for the first encountered placeholder

                        try
                        {
                            // obtain the value to place instead of the placeholder
                            string placeholderValue = GetPlaceholderValue(placeholderContent, shouldUnescape, ref placeholderIndex, getPlaceholderValueFunc, textProcessingMode, culture, ref nestedProcessor);

                            // add the value to the string builder
                            builder.Append(placeholderValue);
                        }
                        catch (TemplateParserException ex)
                        {
                            throw new TemplateParserException(ex.Message + " in the following text:\n" + inputText, ex.InnerException is not null ? ex.InnerException : ex);
                        }

                        // at this point, pointer points beyond the last curly brace, so we can continue looking for the next ones
                        continue;
                    }

                    // have we reached the end of the text?
                    if (pointer == inputText.Length)
                        break;
                }
                else
                if (inQuotes) // Quotes are currently used only in Arb
                {
                    throw new TemplateParserException("A hanging open quote (') detected in the following text:\n" + inputText);
                }
                else
                {
                    throw new TemplateParserException("Incomplete placeholder (hanging opening curly brace ('{') detected) in the following text:\n" + inputText);
                }
            }
            else
            if (c == '}' && !inQuotes && (pointer < inputText.Length - 1))
            {
                nextChar = inputText[pointer + 1];
                if (textProcessingMode == TextFormat.DotNet && nextChar == '}')
                {
                    builder.Append('}');
                    pointer += 2;
                    continue;
                }
            }

            builder.Append(c);
            pointer++;
        }

        if (inQuotes)
            throw new TemplateParserException("A hanging open quote (') detected in the following text:\n" + inputText);

        if (openBraceCount > 0)
            throw new GenericParserException("Unclosed opening curly brace ('{') in the following text:\n" + inputText);

        return builder.ToString();
    }

    /// <summary>
    /// Interned single-character keys for the Apple format specifiers, so that resolving a specifier does
    /// not allocate a fresh one-character string per placeholder.
    /// </summary>
    private static readonly string[] _specifierKeys = BuildSpecifierKeys();

    private static string[] BuildSpecifierKeys()
    {
        string[] keys = new string[128];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = ((char)i).ToString(CultureInfo.InvariantCulture);

        return keys;
    }

    private static string GetSpecifierKey(char specifier)
        => specifier < 128 ? _specifierKeys[specifier] : specifier.ToString(CultureInfo.InvariantCulture);

    /// <summary>The largest builder that is worth keeping in the pool, in characters.</summary>
    private const int MaxPooledBuilderCapacity = 8192;

    /// <summary>How many builders one thread keeps around. Template nesting deeper than this simply allocates.</summary>
    private const int BuilderPoolDepth = 4;

    /// <summary>
    /// A tiny per-thread pool of builders.
    /// <para>This is a pool rather than a single cached instance because
    /// <see cref="InternalProcessTemplatedText(string, bool, ref int, Func{string, int, object?}, CultureInfo, TextFormat)"/>
    /// is re-entrant: a nested placeholder re-enters it while the outer call still holds its own builder.
    /// Sharing one instance would interleave the two outputs.</para>
    /// </summary>
    [ThreadStatic]
    private static StringBuilder?[]? _builderPool;

    [ThreadStatic]
    private static int _builderPoolCount;

    /// <summary>
    /// Takes a builder from the per-thread pool, or creates one if the pool is empty.
    /// </summary>
    /// <param name="capacity">The capacity the caller expects to need.</param>
    /// <returns>An empty builder.</returns>
    private static StringBuilder RentBuilder(int capacity)
    {
        StringBuilder?[]? pool = _builderPool;
        if (pool is not null && _builderPoolCount > 0)
        {
            int index = --_builderPoolCount;
            StringBuilder? pooled = pool[index];
            pool[index] = null;

            if (pooled is not null)
            {
                pooled.Clear();
                if (pooled.Capacity < capacity && capacity <= MaxPooledBuilderCapacity)
                    pooled.Capacity = capacity;

                return pooled;
            }
        }

        return new StringBuilder(Math.Min(capacity, MaxPooledBuilderCapacity));
    }

    /// <summary>
    /// Hands a builder back to the per-thread pool. Oversized builders are dropped rather than retained.
    /// </summary>
    /// <param name="builder">The builder to release.</param>
    private static void ReturnBuilder(StringBuilder builder)
    {
        if (builder.Capacity > MaxPooledBuilderCapacity)
            return;

        StringBuilder?[] pool = _builderPool ??= new StringBuilder?[BuilderPoolDepth];

        if (_builderPoolCount >= pool.Length)
            return;

        builder.Clear();
        pool[_builderPoolCount++] = builder;
    }

    /// <summary>
    /// Caches the composite format strings built from .NET placeholder tails, so that the format is
    /// concatenated once per distinct specifier instead of once per placeholder evaluation. The set of
    /// distinct tails is bounded by the translation files an application loads.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _compositeFormats = new(StringComparer.Ordinal);

    /// <summary>
    /// Turns the part of a .NET placeholder that follows its name into a composite format string.
    /// </summary>
    /// <param name="tail">Everything after the placeholder name, for example <c>":N2"</c>, <c>",10"</c>,
    /// or <c>",10:N2"</c>.</param>
    /// <returns>A composite format string that formats a single argument.</returns>
    /// <remarks>The tail already carries the separator that introduces it — <c>','</c> for an alignment and
    /// <c>':'</c> for a format specifier — which is exactly the composite-format syntax
    /// <c>{index[,alignment][:format]}</c>. It is therefore appended directly after the index. A tail that
    /// begins with anything else is not valid placeholder syntax; it is treated as a bare format specifier,
    /// which is what the previous implementation did for every tail.</remarks>
    private static string GetCompositeFormat(string tail)
        => _compositeFormats.GetOrAdd(
            tail,
            static t => (t.Length > 0 && (t[0] == ':' || t[0] == ','))
                ? "{0" + t + "}"
                : "{0:" + t + "}");

    private string GetPlaceholderValue(string placeholderContent, bool shouldUnescape, ref int placeholderIndex, Func<string, int, object?> getPlaceholderValueFunc, TextFormat textProcessingMode, CultureInfo culture, ref Func<string, int, (object?, int)>? nestedProcessor)
    {
        string placeholderName;
        string tail;
        int placeholderPositional = -1; // a numeric representation of a positional placeholder in Arb

        int pointer = 0;
        char c;

        object? value;

        // if the placeholder is empty, we request the value by index. Since we have no formatting specifiers, we use default conversion to string.
        if (placeholderContent.Length == 0)
        {
            value = getPlaceholderValueFunc(string.Empty, placeholderIndex);
            if (value is null)
                return string.Empty;

            return Utils.ToText(value, culture);
        }

        // Arb requires that the placeholder name is a valid Dart identifier, and identifiers may start with a letter or an underscore
        if (textProcessingMode == TextFormat.Arb || textProcessingMode == TextFormat.ArbNoEscaping)
        {
            c = placeholderContent[0];

            // arb uses '@' as the first character after '{' to indicate a non-translatable value, which emitted as is (without '@', of course)
            if (c == '@')
                return placeholderContent.Substring(1);

            if (c != '_' && !char.IsLetter(c))
                throw new TemplateParserException($"Invalid placeholder name in placeholder '{placeholderContent}'");
        }

        bool isPositional = true;

        // find the name of the placeholder
        while (pointer < placeholderContent.Length)
        {
            c = placeholderContent[pointer];
            if (!char.IsLetterOrDigit(c) && c != '_')
                break;
            if (isPositional && !char.IsDigit(c))
                isPositional = false;
            pointer++;
        }

        // if we reached the end of the content, then the whole content is a name of the placeholder
        if (pointer == placeholderContent.Length)
        {
            placeholderName = placeholderContent;
            tail = string.Empty;
        }
        else
        {
            placeholderName = placeholderContent.Substring(0, pointer);
            tail = placeholderContent.Substring(pointer);
        }

        // if the placeholder is positional, i.e., is a number, we obtain the position
        if (isPositional && (!int.TryParse(placeholderName, out placeholderPositional)))
        {
            placeholderPositional = -1;
            isPositional = false;
        }

        // process a placeholder according to .NET rules, if requested
        if (textProcessingMode == TextFormat.DotNet)
        {
            // obtain the value for the placeholder
            value = getPlaceholderValueFunc(placeholderName, placeholderPositional >= 0 ? placeholderPositional : placeholderIndex);

            // a null value indicates that a placeholder value was not found. In this case, return an empty string. If one needs to return "null", they should include a placeholder value that is a string "null".
            if (value is null)
                return string.Empty;

            if (tail.Length > 0)
                return string.Format(culture, GetCompositeFormat(tail), value);
            else
                return Utils.ToText(value, culture);
        }

        // process a placeholder according to Arb rules, if requested
        if (textProcessingMode == TextFormat.Arb || textProcessingMode == TextFormat.ArbNoEscaping)
        {
            Placeholder? placeholder = null;

            string? placeholderType = null;

            // Here, there's some quite confusing logic happening.
            // A placeholder is replaced when it is declared in a placeholder attribute (see Arb description for details), or when a replacement value is provided in the parameters of the formatting function.

            if (isPositional)
            {
                // obtain the value for the placeholder
                value = getPlaceholderValueFunc(placeholderName, placeholderPositional);

                // a null value indicates that a placeholder value was not found. In this case, return an empty string. If one needs to return "null", they should include a placeholder value that is a string "null".
                if (value is null)
                    return placeholderContent;
            }
            else
            if (Placeholders is not null)
            {
                // According to Arb rules, if placeholders are specified, then each placeholder used in the text must have an entry in the placeholder list.
                // If it does not, the literal value of the placeholder is returned (i.e., the placeholder is considered to not be a placeholder).
                placeholder = FindDeclaredPlaceholder(placeholderName);
                if (placeholder is null)
                    return string.Concat("{", placeholderContent, "}");

                value = getPlaceholderValueFunc(placeholderName, placeholderIndex);
                if (value is null)
                    return placeholderContent;

                if (placeholder.Type is not null)
                {
                    placeholderType = placeholder.Type;

                    if (placeholderType.Equals("num", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!Utils.IsBoxedNumber(value))
                            // throw new TemplateParserException($"The placeholder '{placeholderName}' was declared as numeric, but a value of type {value.GetType().Name} was provided for use by the formatter");
                            placeholderType = "String";
                    }
                    else
                    if (placeholderType.Equals("int", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!Utils.IsBoxedIntegerNumber(value))
                            //throw new TemplateParserException($"The placeholder '{placeholderName}' was declared as integer, but a value of type {value.GetType().Name} was provided for use by the formatter");
                            placeholderType = "String";
                    }
                    else
                    if (placeholderType.Equals("DateTime", StringComparison.OrdinalIgnoreCase))
                    {
#if NET9_0_OR_GREATER
                        if (value is not DateTime && (value is not DateOnly) && (value is not TimeOnly) && (value is not DateTimeOffset))
                        {
#else
                                    if (value is not DateTime)
                        {
#endif
                            //throw new TemplateParserException($"The placeholder '{placeholderName}' was declared as DateTime, but a value of type {value.GetType().Name} was provided for use by the formatter");
                            placeholderType = "String";
                        }
                                }
                }
            }
            else
            {
                value = getPlaceholderValueFunc(placeholderName, placeholderIndex);
                if (value is null)
                    return placeholderContent;
            }

            // Built at most once per enclosing template evaluation instead of once per placeholder. Every
            // value it closes over is constant for the duration of that evaluation.
            nestedProcessor ??= (content, index) => (InternalProcessTemplatedText(content, shouldUnescape, ref index, getPlaceholderValueFunc, culture, textProcessingMode), index);

            try
            {
                if (placeholderType is null)
                {
                    return Utils.FormatArbUnknownPlaceholder(ref placeholderIndex, value, nestedProcessor, /*getParamValueFunc, */tail, culture);
                }
                else
                if (placeholderType.Equals("num", StringComparison.OrdinalIgnoreCase) || placeholderType.Equals("int", StringComparison.OrdinalIgnoreCase))
                {
                    // format a number
                    if (!string.IsNullOrEmpty(placeholder!.Format))
                        return Utils.FormatArbNumber(ref placeholderIndex, value, nestedProcessor, /*getParamValueFunc, */placeholder, tail, culture);
                    else
                    if (tail.Length > 0)
                        return Utils.FormatArbUnknownPlaceholder(ref placeholderIndex, value, nestedProcessor, tail, culture); // an ICU argument, such as {count, plural, ...}
                    else
                        return Utils.ToText(value, culture);
                }
                else
                if (placeholderType.Equals("DateTime", StringComparison.OrdinalIgnoreCase))
                {
                    // format a number
                    return Utils.FormatArbDateTime(value, placeholder!, culture);
                }
                else
                {
                    // catch-all
                    return Utils.FormatArbString(ref placeholderIndex, value, nestedProcessor, /*getParamValueFunc, */tail, culture);
                }
            }
            catch (TemplateParserException ex)
            {
                throw new TemplateParserException($"{ex.Message} in placeholder '{placeholderName}'", ex);
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Analyzes the templated text and produces a C# method signature whose parameter list
    /// matches the placeholders found in the text. Used by the Generator to emit a
    /// strongly-typed wrapper around <see cref="ProcessTemplatedValue(CultureInfo, TextFormat, object?[])"/>.
    /// </summary>
    /// <param name="parameters">An optional list of parameters obtained from the <see cref="CollectPlaceholders(string, TextFormat)"/> method. May be empty, in which case, CollectPlaceholders will be called for the entry's text.</param>
    /// <param name="textProcessingMode">The text-processing mode that drives placeholder parsing.</param>
    /// <param name="includeCultureInfo">Whether the signature starts with a <c>CultureInfo culture</c> parameter, which precedes the parameters of the placeholders.</param>
    /// <param name="methodName">The name of the generated method. Defaults to "Filled".</param>
    /// <returns>A C# method signature, e.g. <c>public string Filled(string name, int count, DateTime when)</c>.</returns>
    public string BuildFilledMethodSignature(List<(string Name, string Type)>? parameters, TextFormat textProcessingMode, bool includeCultureInfo = false, string methodName = "Filled")
    {
        string? inputText = !string.IsNullOrEmpty(EscapedText) ? EscapedText : Text;

        parameters ??= string.IsNullOrEmpty(inputText)
            ? new List<(string Name, string Type)>()
            : CollectPlaceholders(inputText!, textProcessingMode);

        var sb = new StringBuilder();
        sb.Append("public string ").Append(methodName);
        sb.Append('(');
        if (includeCultureInfo)
        {
            sb.Append("CultureInfo culture");
            if (parameters.Count > 0)
                sb.Append(", ");
        }

        for (int i = 0; i < parameters.Count; i++)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append(parameters[i].Type);
            sb.Append(' ');
            sb.Append(parameters[i].Name);
        }

        sb.Append(')');
        return sb.ToString();
    }

    public List<(string Name, string Type)> CollectPlaceholders(string inputText, TextFormat textProcessingMode)
    {
        var result = new List<(string Name, string Type)>();

        if (textProcessingMode != TextFormat.DotNet
            && textProcessingMode != TextFormat.Arb
            && textProcessingMode != TextFormat.ArbNoEscaping
            && textProcessingMode != TextFormat.Apple)
        {
            return result;
        }

        // running map: sanitised-name -> (index in result, current type)
        var byName = new Dictionary<string, int>(StringComparer.Ordinal);

        void Add(string rawName, string inferredType, bool isPositional, int positionalIndex, int runningIndex)
        {
            string baseName = rawName;
            if (isPositional || string.IsNullOrEmpty(baseName))
            {
                int idx = positionalIndex >= 0 ? positionalIndex : runningIndex;
                baseName = "arg" + idx.ToString(CultureInfo.InvariantCulture);
            }

            string identifier = SanitizeIdentifier(baseName);

            if (byName.TryGetValue(identifier, out int existing))
            {
                var prev = result[existing];
                if (!string.Equals(prev.Type, inferredType, StringComparison.Ordinal))
                {
                    result[existing] = (prev.Name, "object");
                }

                return;
            }

            byName[identifier] = result.Count;
            result.Add((identifier, inferredType));
        }

        int pointer = 0;
        bool inQuotes = false;
        int placeholderIndex = -1;

        while (pointer < inputText.Length)
        {
            char c = inputText[pointer];

            // .NET backslash escapes — skip the escape sequence so '{' inside is not misread.
            if (textProcessingMode == TextFormat.DotNet && c == Utils.C_BACKSLASH)
            {
                pointer++;
                if (pointer < inputText.Length)
                {
                    char nc = inputText[pointer];
                    if (nc == 'u' && pointer + 4 < inputText.Length)
                        pointer += 5;
                    else
                        pointer++;
                }

                continue;
            }

            // Arb single-quote escaping (mirrors InternalProcessTemplatedText).
            if (textProcessingMode == TextFormat.Arb && c == Utils.C_SINGLE_QUOTE)
            {
                pointer++;
                if (pointer == inputText.Length)
                {
                    inQuotes = !inQuotes;
                    continue;
                }

                if (inputText[pointer] == Utils.C_SINGLE_QUOTE)
                {
                    pointer++;
                    continue;
                }

                inQuotes = !inQuotes;
                c = inputText[pointer];
            }

            // Apple printf-style placeholder.
            if (textProcessingMode == TextFormat.Apple && c == '%')
            {
                pointer++;
                if (pointer >= inputText.Length)
                    break;

                char pc = inputText[pointer];

                // %% literal
                if (pc == '%')
                {
                    pointer++;
                    continue;
                }

                // %#@TOKEN@ — Apple String Catalog substitution token
                if (pc == '#')
                {
                    pointer++;
                    if (pointer < inputText.Length && inputText[pointer] == '@')
                    {
                        pointer++;
                        int tokenStart = pointer;
                        while (pointer < inputText.Length && inputText[pointer] != '@')
                            pointer++;
                        if (pointer < inputText.Length && pointer > tokenStart)
                        {
                            string tokenName = inputText.Substring(tokenStart, pointer - tokenStart);
                            pointer++;
                            placeholderIndex++;
                            Add(tokenName, "string", isPositional: false, positionalIndex: -1, runningIndex: placeholderIndex);
                            continue;
                        }
                    }

                    continue;
                }

                int specStart = pointer - 1;

                // optional positional index n$
                int positionalIdx = -1;
                int digitStart = pointer;
                while (pointer < inputText.Length && char.IsDigit(inputText[pointer]))
                    pointer++;
                if (pointer < inputText.Length && inputText[pointer] == '$' && pointer > digitStart)
                {
                    positionalIdx = int.Parse(inputText.Substring(digitStart, pointer - digitStart), CultureInfo.InvariantCulture) - 1;
                    pointer++;
                }
                else
                {
                    pointer = digitStart;
                }

                // skip flags / width / precision (digits, '.', '-', '+', ' ', '#', '0')
                while (pointer < inputText.Length)
                {
                    char fc = inputText[pointer];
                    if (char.IsDigit(fc) || fc == '.' || fc == '-' || fc == '+' || fc == ' ' || fc == '#' || fc == '0')
                        pointer++;
                    else
                        break;
                }

                // optional length modifier
                if (pointer < inputText.Length && (inputText[pointer] == 'l' || inputText[pointer] == 'h' || inputText[pointer] == 'z' || inputText[pointer] == 'q'))
                {
                    pointer++;
                    if (pointer < inputText.Length && inputText[pointer] == 'l')
                        pointer++;
                }

                if (pointer >= inputText.Length)
                    break;

                char spec = inputText[pointer];
                pointer++;

                string? specType = spec switch
                {
                    '@' => "string",
                    's' => "string",
                    'd' => "int",
                    'i' => "int",
                    'x' => "int",
                    'X' => "int",
                    'o' => "int",
                    'u' => "uint",
                    'f' => "double",
                    'e' => "double",
                    'E' => "double",
                    'g' => "double",
                    'G' => "double",
                    'c' => "char",
                    _ => null,
                };

                if (specType is null)
                    continue;

                placeholderIndex++;
                int resolvedIndex = positionalIdx >= 0 ? positionalIdx : placeholderIndex;
                Add(string.Empty, specType, isPositional: true, positionalIndex: resolvedIndex, runningIndex: placeholderIndex);
                _ = specStart;
                continue;
            }

            // Curly-brace placeholder for DotNet / Arb / ArbNoEscaping.
            if (c == '{' && !inQuotes
                && (textProcessingMode == TextFormat.DotNet
                    || textProcessingMode == TextFormat.Arb
                    || textProcessingMode == TextFormat.ArbNoEscaping))
            {
                pointer++;
                if (pointer >= inputText.Length)
                    break;

                // {{ — escaped literal in DotNet
                if (textProcessingMode == TextFormat.DotNet && inputText[pointer] == '{')
                {
                    pointer++;
                    continue;
                }

                int startOfParam = pointer;
                int openBraceCount = 1;
                while (pointer < inputText.Length && openBraceCount > 0)
                {
                    char ic = inputText[pointer];
                    if (ic == '}')
                        openBraceCount--;
                    else if (ic == '{')
                        openBraceCount++;
                    pointer++;
                }

                if (openBraceCount != 0)
                    break;

                string content = inputText.Substring(startOfParam, pointer - startOfParam - 1);
                placeholderIndex++;

                if (content.Length == 0)
                {
                    Add(string.Empty, textProcessingMode == TextFormat.DotNet ? "object" : "string",
                        isPositional: true, positionalIndex: -1, runningIndex: placeholderIndex);
                    continue;
                }

                // Arb: {@literal} is not a placeholder.
                if ((textProcessingMode == TextFormat.Arb || textProcessingMode == TextFormat.ArbNoEscaping)
                    && content[0] == '@')
                {
                    continue;
                }

                // split into name + tail (mirrors GetPlaceholderValue)
                int p = 0;
                bool isPositional = true;
                while (p < content.Length)
                {
                    char ch = content[p];
                    if (!char.IsLetterOrDigit(ch) && ch != '_')
                        break;
                    if (isPositional && !char.IsDigit(ch))
                        isPositional = false;
                    p++;
                }

                string name = p == content.Length ? content : content.Substring(0, p);
                string tail = p == content.Length ? string.Empty : content.Substring(p);

                int posIdx = -1;
                if (isPositional && !int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out posIdx))
                {
                    posIdx = -1;
                    isPositional = false;
                }

                string inferredType;
                if (textProcessingMode == TextFormat.DotNet)
                {
                    inferredType = MapDotNetFormatSpec(tail);
                }
                else
                {
                    inferredType = MapArbType(name);
                }

                Add(name, inferredType, isPositional, posIdx, placeholderIndex);
                continue;
            }

            pointer++;
        }

        return result;
    }

    /// <summary>
    /// Returns the names of the placeholders of the text as they are written in it (e.g., "Remote" for <c>{Remote}</c>, "0" for <c>{0}</c>, "count" for <c>{count, plural, ...}</c>), each name once,
    /// in the order of the first appearance.
    /// <para>In the Arb modes, with <paramref name="includeNested"/>, the placeholders in the branches of the ICU <c>plural</c>, <c>selectordinal</c>, and <c>select</c> arguments are included too.
    /// In the Apple mode, the names are those of the parameters of the generated <c>Filled</c> methods ("arg0", "arg1", ..., and the names of the substitution tokens). In the other modes,
    /// a text has no placeholders, and the list is empty.</para>
    /// </summary>
    /// <param name="inputText">The text, usually <see cref="EscapedText"/> or, when that is empty, <see cref="Text"/>.</param>
    /// <param name="textProcessingMode">The text processing mode.</param>
    /// <param name="includeNested">Whether the placeholders in the branches of ICU arguments are included.</param>
    /// <returns>The names.</returns>
    public IList<string> CollectPlaceholderNames(string inputText, TextFormat textProcessingMode, bool includeNested = true)
    {
        List<string> result = [];
        if (string.IsNullOrEmpty(inputText))
            return result;

        if (textProcessingMode == TextFormat.Apple)
        {
            foreach ((string name, _) in CollectPlaceholders(inputText, textProcessingMode))
                result.Add(name);

            return result;
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach ((string name, string tail) in CollectPlaceholderTokens(inputText, textProcessingMode))
        {
            if (seen.Add(name))
                result.Add(name);

            if (includeNested && tail.Length > 0 && (textProcessingMode == TextFormat.Arb || textProcessingMode == TextFormat.ArbNoEscaping))
                CollectNestedPlaceholderNames(tail, textProcessingMode, seen, result);
        }

        return result;
    }

    /// <summary>
    /// Returns the placeholders of the text at its top level, in the order in which they appear (a placeholder used twice is returned twice): the name as written in the text and the tail
    /// that follows the name (e.g., ":0.00" or ",-7" in the DotNet mode, ", plural, ..." in the Arb modes). Placeholders without a name (<c>{}</c>) and the literals of the Arb modes
    /// (<c>{@literal}</c>) are skipped.
    /// </summary>
    /// <param name="inputText">The text.</param>
    /// <param name="textProcessingMode">The text processing mode; only DotNet, Arb, and ArbNoEscaping have placeholders in braces.</param>
    /// <returns>The placeholders.</returns>
    internal static List<(string Name, string Tail)> CollectPlaceholderTokens(string inputText, TextFormat textProcessingMode)
    {
        List<(string Name, string Tail)> result = [];

        if (textProcessingMode != TextFormat.DotNet && textProcessingMode != TextFormat.Arb && textProcessingMode != TextFormat.ArbNoEscaping)
            return result;

        int pointer = 0;
        bool inQuotes = false;

        while (pointer < inputText.Length)
        {
            char c = inputText[pointer];

            // .NET backslash escapes: an escaped character is never the start of a placeholder
            if (textProcessingMode == TextFormat.DotNet && c == Utils.C_BACKSLASH)
            {
                pointer += 2;
                continue;
            }

            // Arb single-quote escaping, as in InternalProcessTemplatedText
            if (textProcessingMode == TextFormat.Arb && c == Utils.C_SINGLE_QUOTE)
            {
                pointer++;
                if (pointer < inputText.Length && inputText[pointer] == Utils.C_SINGLE_QUOTE)
                {
                    pointer++;
                    continue;
                }

                inQuotes = !inQuotes;
                continue;
            }

            if (c != '{' || inQuotes)
            {
                pointer++;
                continue;
            }

            pointer++;
            if (pointer >= inputText.Length)
                break;

            // {{ is an escaped brace in the DotNet mode
            if (textProcessingMode == TextFormat.DotNet && inputText[pointer] == '{')
            {
                pointer++;
                continue;
            }

            int start = pointer;
            int depth = 1;
            while (pointer < inputText.Length && depth > 0)
            {
                if (inputText[pointer] == '}')
                    depth--;
                else
                if (inputText[pointer] == '{')
                    depth++;
                pointer++;
            }

            if (depth != 0)
                break;

            string content = inputText.Substring(start, pointer - start - 1);
            if (content.Length == 0 || content[0] == '@')
                continue;

            int nameEnd = 0;
            while (nameEnd < content.Length && (char.IsLetterOrDigit(content[nameEnd]) || content[nameEnd] == '_'))
                nameEnd++;

            if (nameEnd == 0)
                continue;

            result.Add((content.Substring(0, nameEnd), content.Substring(nameEnd)));
        }

        return result;
    }

    /// <summary>
    /// Collects the names of the placeholders in the branches of an ICU argument, given the tail of the argument (e.g., ", plural, one{# file of {owner}} other{# files of {owner}}").
    /// </summary>
    private static void CollectNestedPlaceholderNames(string tail, TextFormat textProcessingMode, HashSet<string> seen, List<string> result)
    {
        int pointer = 0;
        while (pointer < tail.Length)
        {
            if (tail[pointer] != '{')
            {
                pointer++;
                continue;
            }

            int start = pointer + 1;
            int depth = 1;
            pointer++;
            while (pointer < tail.Length && depth > 0)
            {
                if (tail[pointer] == '}')
                    depth--;
                else
                if (tail[pointer] == '{')
                    depth++;
                pointer++;
            }

            if (depth != 0)
                return;

            string branch = tail.Substring(start, pointer - start - 1);
            foreach ((string name, string nestedTail) in CollectPlaceholderTokens(branch, textProcessingMode))
            {
                if (seen.Add(name))
                    result.Add(name);

                if (nestedTail.Length > 0)
                    CollectNestedPlaceholderNames(nestedTail, textProcessingMode, seen, result);
            }
        }
    }

    private string MapArbType(string placeholderName)
    {
        if (Placeholders is null)
            return "string";

        var p = Placeholders.FirstOrDefault(x => x.Name.Equals(placeholderName, StringComparison.OrdinalIgnoreCase));
        if (p?.Type is null)
            return "string";

        if (p.Type.Equals("int", StringComparison.OrdinalIgnoreCase))
            return "int";
        if (p.Type.Equals("num", StringComparison.OrdinalIgnoreCase))
            return "double";
        if (p.Type.Equals("DateTime", StringComparison.OrdinalIgnoreCase))
            return "DateTime";

        return "string";
    }

    private static string MapDotNetFormatSpec(string tail)
    {
        if (string.IsNullOrEmpty(tail) || tail[0] != ':' || tail.Length < 2)
            return "object";

        string spec = tail.Substring(1);

        // Date/time single-letter standard format strings (case-sensitive).
        if (spec.Length == 1)
        {
            switch (spec[0])
            {
                case 'd':
                case 't':
                case 'T':
                case 'U':
                case 'o':
                case 'O':
                case 'r':
                case 'R':
                case 's':
                    return "DateTime";
                case 'D':
                case 'X':
                case 'x':
                    return "int";
                case 'F':
                case 'E':
                case 'e':
                case 'N':
                case 'P':
                    return "double";
                case 'G':
                case 'g':
                case 'f':
                    return "object";
            }
        }

        char head = spec[0];
        if (head == 'D' || head == 'X' || head == 'x')
            return "int";
        if (head == 'F' || head == 'E' || head == 'e' || head == 'N' || head == 'P' || head == 'R')
            return "double";

        return "object";
    }

    private static readonly HashSet<string> _csharpKeywords = new(StringComparer.Ordinal)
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

    private static string SanitizeIdentifier(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "@arg";

        var sb = new StringBuilder(raw.Length);
        char first = raw[0];
        if (first != '_' && !char.IsLetter(first))
            sb.Append('_');

        foreach (char c in raw)
        {
            if (c == '_' || char.IsLetterOrDigit(c))
                sb.Append(c);
            else
                sb.Append('_');
        }

        string name = sb.ToString();
        if (_csharpKeywords.Contains(name))
            name = "@" + name;

        return name;
    }

    #region Internal use

    /// <summary>
    /// For internal use only.
    /// </summary>
    public void Lock()
    {
        _locked = true;
    }

    /// <summary>
    /// For internal use only.
    /// </summary>
    public void Unlock()
    {
        _locked = false;
    }

    private void CheckNotLocked()
    {
        if (_locked)
        {
            throw new InvalidOperationException("A translation entry should not be modified by event handlers. When handling an event, create a new entry or set Text or EscapedText.");
        }
    }

    /// <summary>
    /// Compares two TranslationEntry instances based on their hierarchical Key property.
    /// Parents come before their children, and children of the same parent are sorted alphabetically.
    /// </summary>
    /// <param name="left">The first TranslationEntry to compare.</param>
    /// <param name="right">The second TranslationEntry to compare.</param>
    /// <returns>A negative number if left comes before right, zero if equal, or a positive number if left comes after right.</returns>
    public static int CompareByHierarchicalKey(TranslationEntry? left, TranslationEntry? right)
    {
        if (ReferenceEquals(left, right))
            return 0;

        if (left is null)
            return -1;

        if (right is null)
            return 1;

        return HierarchicalKeyComparer.CompareKeys(left.Key, right.Key);

        /*// Split keys by '.' to get segments
        var leftSegments = left.Key.Split('.');
        var rightSegments = right.Key.Split('.');

        // Compare segment by segment
        int minSegments = Math.Min(leftSegments.Length, rightSegments.Length);
        for (int i = 0; i < minSegments; i++)
        {
            int segmentComparison = string.CompareOrdinal(leftSegments[i], rightSegments[i]);
            if (segmentComparison != 0)
                return segmentComparison;
        }

        // All segments up to minSegments are equal.
        // The key with fewer segments (parent) comes before the key with more segments (child).
        return leftSegments.Length.CompareTo(rightSegments.Length);*/
    }
    #endregion
}
