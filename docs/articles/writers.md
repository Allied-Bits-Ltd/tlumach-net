# Writers

## Overview

While [parsers](files-formats.md) read translation files in various formats and load them into memory, **writers** do the opposite — they serialize translations from the <xref:Tlumach.TranslationManager> back to files in different formats. Writers enable you to export translations, convert between formats, implement translation workflows, and support round-trip editing (read → modify → write).

Tlumach provides writers for all [supported file formats](files-formats.md): JSON, ARB, INI, TOML, CSV, TSV, ResX, XLIFF, and Apple String Catalog. Like parsers, writers follow a hierarchical architecture with format-specific base classes and concrete implementations.

## Adding Writers to Your Project

The writers are in the `Tlumach.Writers` assembly (.NET Standard 2.0, .NET 9, .NET 10, and .NET 11), namespace `Tlumach.Writers`, which is shipped as the separate package `AlliedBits.Tlumach.Writers`. The package brings the core
`AlliedBits.Tlumach` package with it.

Add a package reference to "AlliedBits.Tlumach.Writers" to your project:

```cmd
dotnet add package AlliedBits.Tlumach.Writers
```

or, in the project file:

```xml
<ItemGroup>
    <PackageReference Include="AlliedBits.Tlumach.Writers" Version="2.*" />
</ItemGroup>
```

If you use the source code, add the _Tlumach.Base_, _Tlumach_, and _Tlumach.Writers_ projects to your solution and reference them from your project.

## Writer Architecture

All writers inherit from a common base class hierarchy that organizes implementations by file format family:

```
BaseWriter (abstract)
├── BaseJsonWriter (abstract)
│   ├── JsonWriter
│   ├── ArbWriter
│   └── StringCatWriter
├── BaseKeyValueWriter (abstract)
│   ├── IniWriter
│   └── TomlWriter
├── BaseTableWriter (abstract)
│   ├── CsvWriter
│   └── TsvWriter
└── BaseXmlWriter (abstract)
    ├── ResxWriter
    └── XliffWriter
```

### BaseWriter

The root <xref:Tlumach.Writers.BaseWriter> class defines the writer contract:

- **FormatName** — Display name of the format (e.g., "JSON", "INI")
- **ConfigExtension** — File extension for configuration files (e.g., ".jsoncfg")
- **TranslationExtension** — File extension for translation files (e.g., ".json")
- **WriteConfiguration()** — Serializes the translation configuration
- **WriteTranslation(culture)** — Writes a single culture's translations to a file
- **WriteTranslations(cultures)** — Writes multiple cultures' translations in one file (table formats only)

### Format-Specific Base Classes

Format families share common behavior through specialized base classes:

- **BaseJsonWriter** — Handles JSON, ARB, and Apple String Catalog formats; defines the `IndentationStep` property (default: 2 spaces), which is used by `JsonWriter` and `StringCatWriter`
- **BaseKeyValueWriter** — Handles INI and TOML formats; organizes translations into sections and key-value pairs
- **BaseTableWriter** — Handles CSV and TSV formats; writes translations as rows in a tabular structure
- **BaseXmlWriter** — Handles ResX and XLIFF formats; works with XML DOM structures

## Basic Usage

### Creating and Using a Writer

To write translations, instantiate the appropriate writer, then call one of its methods:

```csharp
using Tlumach;
using Tlumach.Writers;
using System.Globalization;

// Assume you have a TranslationManager instance
var translationManager = new TranslationManager();
// ... load translations ...

// Write a single culture to JSON
var jsonWriter = new JsonWriter();
using (var fileStream = File.Create("translations.en.json"))
{
    jsonWriter.WriteTranslation(translationManager, new CultureInfo("en"), fileStream);
}

// Write the configuration file
using (var fileStream = File.Create("translations.jsoncfg"))
{
    jsonWriter.WriteConfiguration(translationManager, fileStream);
}
```

### Single-Culture vs. Multi-Culture Formats

Most formats (JSON, ARB, INI, TOML, ResX, XLIFF) store **one culture per file**. For these formats, call <xref:Tlumach.Writers.BaseWriter.WriteTranslation(Tlumach.TranslationManager,System.Globalization.CultureInfo,System.IO.Stream)> once per culture:

```csharp
var cultures = new[] { new CultureInfo("en"), new CultureInfo("de") };
foreach (var culture in cultures)
{
    var filename = culture.Name == "en" 
        ? "strings.json" 
        : $"strings_{culture.Name}.json";
    using (var stream = File.Create(filename))
    {
        jsonWriter.WriteTranslation(translationManager, culture, stream);
    }
}
```

Table formats (CSV, TSV) and Apple String Catalog (.xcstrings) support **multiple cultures in one file**. Use <xref:Tlumach.Writers.BaseWriter.WriteTranslations(Tlumach.TranslationManager,System.Collections.Generic.IReadOnlyCollection{System.Globalization.CultureInfo},System.IO.Stream)>:

```csharp
var csvWriter = new CsvWriter();
var cultures = new[] { new CultureInfo("en"), new CultureInfo("de"), new CultureInfo("fr") };
using (var stream = File.Create("all_translations.csv"))
{
    csvWriter.WriteTranslations(translationManager, cultures, stream);
}
```

The CSV and TSV writers write a row for every key of the default translation (the first translation, when the default culture is among the written ones). A key that exists only in a translation for another culture is not written: the default translation defines the set of keys.

The default translation can be requested by the locale of the default file (`defaultLocale` in the configuration, e.g. "en"), also when the translations come from one file per culture, such as JSON files; this is how such files are converted into one table. When it is requested as the invariant culture, its column is named after that locale, because every column of a table needs a locale name.

### Writing the Invariant Culture

To write the default translation (the one without a specific locale), pass <xref:System.Globalization.CultureInfo.InvariantCulture>:

```csharp
using (var stream = File.Create("default.json"))
{
    jsonWriter.WriteTranslation(translationManager, CultureInfo.InvariantCulture, stream);
}
```

## Format-Specific Notes

### JSON

<xref:Tlumach.Writers.JsonWriter> serializes translations as a hierarchical JSON object. Dot-separated keys create nested structures:

```json
{
  "App": {
    "Title": "My Application",
    "Settings": {
      "Language": "Language"
    }
  },
  "Menu": {
    "File": "File",
    "Edit": "Edit"
  }
}
```

Control indentation with the <xref:Tlumach.Writers.BaseJsonWriter.IndentationStep> property:

```csharp
var writer = new JsonWriter { IndentationStep = 4 };
```

The `IndentationStep` property applies only to the translation files written by `JsonWriter` and `StringCatWriter`. Configuration files written by `WriteConfiguration()` always use an indentation of two spaces.

### ARB

<xref:Tlumach.Writers.ArbWriter> writes ARB (Application Resource Bundle) format, which extends JSON with metadata support. ARB is commonly used in translation workflows, especially with tools like Google Translator Toolkit.

```json
{
  "appTitle": "My Application",
  "@@locale": "en",
  "@appTitle": {
    "context": "application title"
  }
}
```

Unlike `JsonWriter`, `ArbWriter` does not use the `IndentationStep` property: it always indents the properties of the file by two spaces and the metadata of an entry by further steps of two spaces.

### INI

<xref:Tlumach.Writers.IniWriter> writes Windows INI format. Dot-separated keys become section headers:

```ini
[App.Settings]
Language=Language
Theme=Theme

[Menu]
File=File
Edit=Edit
```

### TOML

<xref:Tlumach.Writers.TomlWriter> writes TOML format, which is human-friendly and supports advanced string features:

```toml
[App]
Title = "My Application"

[App.Settings]
Language = "Language"
Theme = "Theme"

[Menu]
File = "File"
Edit = "Edit"
```

The writer automatically handles string quoting and escaping according to TOML syntax rules.

### CSV

<xref:Tlumach.Writers.CsvWriter> writes comma-separated values with proper escaping. Each row represents one translation unit, and columns hold the key and one or more culture translations.

Control the separator character via the <xref:Tlumach.Writers.CsvWriter.SeparatorChar> property (default: comma):

```csharp
var csvWriter = new CsvWriter { SeparatorChar = ';' };
```

Note: Excel typically exports CSV with a semicolon as separator.

### TSV

<xref:Tlumach.Writers.TsvWriter> writes tab-separated values, similar to `CsvWriter` but using tabs as separators. TSV is often preferred over CSV for translation workflows because tabs are rarely used within text content and minimal escaping is needed. A value that contains a tab or a line break, or that starts with a double quote, is enclosed in double quotes, with every double quote inside doubled; <xref:Tlumach.Base.TsvParser> reads such values back (see <xref:Tlumach.Base.TsvParser.ExpectQuotes>). Other values, including those with a double quote in the middle, are written as they are.

### ResX

<xref:Tlumach.Writers.ResxWriter> writes .NET ResX format (XML). This format is native to the .NET ecosystem and is useful when integrating translations with .NET resource systems:

```xml
<?xml version="1.0" encoding="utf-8"?>
<root>
  <data name="AppTitle" xml:space="preserve">
    <value>My Application</value>
  </data>
  <data name="Menu.File" xml:space="preserve">
    <value>File</value>
  </data>
</root>
```

Each culture's translations are written to a separate file with the naming pattern `filename.culture.resx` (e.g., `strings.en.resx`, `strings.de.resx`).

### Apple String Catalog

<xref:Tlumach.Writers.StringCatWriter> writes Apple String Catalog format (`.xcstrings`). Unlike most other writers, a single output file holds translations for **all** provided locales — both `WriteTranslation()` (single culture) and `WriteTranslations()` (multiple cultures) are supported.

The output is Xcode-compatible JSON with 2-space indentation and ` : ` key-value separators:

```json
{
  "sourceLanguage" : "en",
  "strings" : {
    "Hello World" : {
      "comment" : "A greeting shown on launch",
      "localizations" : {
        "en" : {
          "stringUnit" : {
            "state" : "translated",
            "value" : "Hello World"
          }
        },
        "fr" : {
          "stringUnit" : {
            "state" : "translated",
            "value" : "Bonjour le monde"
          }
        }
      }
    }
  },
  "version" : "1.0"
}
```

The `sourceLanguage` field is derived from `TranslationConfiguration.DefaultFileLocale` when set; otherwise it defaults to the name of the first supplied culture. The per-entry `comment` from <xref:Tlumach.Base.TranslationEntry.Comment> is included when present. Locales that have no translation for a given key are omitted from that key's `localizations` block.

`StringCatWriter` inherits from `BaseJsonWriter`, so the `IndentationStep` property is available and controls JSON indentation (default: 2). The configuration file extension is `.jsoncfg` (shared with the JSON writer; the ARB writer uses `.arbcfg`).

### XLIFF

<xref:Tlumach.Writers.XliffWriter> writes XLIFF 2.2 (XML Localization Interchange File Format), a standardized bitext format used in professional translation workflows. XLIFF files contain both source and target language text side-by-side, making them ideal for translation services and translation memory systems.

```xml
<?xml version="1.0" encoding="utf-8"?>
<xliff version="2.2" srcLang="en" trgLang="de" xmlns="urn:oasis:names:tc:xliff:document:2.2">
  <file id="strings">
    <unit id="AppTitle">
      <segment>
        <source>My Application</source>
        <target>Meine Anwendung</target>
      </segment>
    </unit>
  </file>
</xliff>
```

The `SourceFile` and `TargetFile` properties of the writer control additional metadata in the XLIFF output.

`srcLang` is the locale of the source translation. Most formats (JSON, INI, TOML, ResX, and others) do not record it, so it is then taken from the `SourceLanguage` property of the writer, then from `DefaultFileLocale` of the configuration, and is "und" (undetermined) when neither is set. `trgLang` is the locale of the target translation or, when the translation does not record it, the name of the target culture given to `WriteTranslations`. For a monolingual file written with `WriteTranslation`, `srcLang` is the name of the culture given to it. For more detailed information, see the [XLIFF Guide](XLIFF.md).

## Common Scenarios

### Format Conversion

Convert translations from one format to another:

```csharp
// Load from INI
IniParser.Use();
var translationManager = new TranslationManager();
translationManager.LoadFromDisk = true;
translationManager.LoadDefaultTranslation("translations.ini");

// Write to JSON
var jsonWriter = new JsonWriter();
var cultureInfo = new CultureInfo("en");
using (var stream = File.Create("translations.json"))
{
    jsonWriter.WriteTranslation(translationManager, cultureInfo, stream);
}
```

### Batch Export

Export translations for multiple cultures and formats:

```csharp
var cultures = new[] { new CultureInfo("en"), new CultureInfo("de"), new CultureInfo("fr") };
var exportDirectory = "exports";
Directory.CreateDirectory(exportDirectory);

var jsonWriter = new JsonWriter();
var csvWriter = new CsvWriter();

// Export to JSON (one file per culture)
foreach (var culture in cultures)
{
    var filename = Path.Combine(exportDirectory, $"strings_{culture.Name}.json");
    using (var stream = File.Create(filename))
    {
        jsonWriter.WriteTranslation(translationManager, culture, stream);
    }
}

// Also export all at once to CSV
using (var stream = File.Create(Path.Combine(exportDirectory, "all_strings.csv")))
{
    csvWriter.WriteTranslations(translationManager, cultures, stream);
}
```

### Round-Trip Editing

Read translations, modify them, and write them back:

```csharp
// Load
JsonParser.Use();
var translationManager = new TranslationManager();
translationManager.LoadFromDisk = true;
translationManager.LoadDefaultTranslation("strings.json");

// Modify (e.g., via UI or programmatically)
var translation = translationManager.GetTranslation(new CultureInfo("en"));
if (translation.TryGetValue("AppTitle", out var entry))
{
    // Modify the translation text
    // ...
}

// Write back
var jsonWriter = new JsonWriter();
using (var stream = File.Create("strings_updated.json"))
{
    jsonWriter.WriteTranslation(translationManager, new CultureInfo("en"), stream);
}
```

### Exporting for Translation Services

Prepare translations for external translation services (e.g., converting to XLIFF for professional translation):

```csharp
// Load current translations
JsonParser.Use();
var translationManager = new TranslationManager();
translationManager.LoadFromDisk = true;
translationManager.LoadDefaultTranslation("strings.json");

// Export to XLIFF for translation
var xliffWriter = new XliffWriter();
var sourceLanguage = new CultureInfo("en");
var targetLanguage = new CultureInfo("de");

using (var stream = File.Create("strings_de.xliff"))
{
    xliffWriter.WriteTranslation(translationManager, targetLanguage, stream);
}
```

### Configuration File Export

Export the translation configuration:

```csharp
var jsonWriter = new JsonWriter();
using (var stream = File.Create("translations.jsoncfg"))
{
    jsonWriter.WriteConfiguration(translationManager, stream);
}
```

The configuration file includes settings like the default file, default locale, and generated class namespace.

## Advanced Topics

### Implementing a Custom Writer

To create a writer for a custom or unsupported format, extend the appropriate base class:

```csharp
using Tlumach.Base;
using Tlumach.Writers;

public class CustomYamlWriter : BaseWriter
{
    public override string FormatName => "YAML";
    public override string ConfigExtension => ".yamlcfg";
    public override string TranslationExtension => ".yaml";

    public override void WriteConfiguration(TranslationManager translationManager, Stream stream)
    {
        // Implement configuration serialization
    }

    public override void WriteTranslations(TranslationManager translationManager, 
        IReadOnlyCollection<CultureInfo> cultures, Stream stream)
    {
        throw new NotSupportedException("YAML format does not support multiple cultures per file.");
    }

    public override void WriteTranslation(TranslationManager translationManager, 
        CultureInfo culture, Stream stream)
    {
        var translation = translationManager.GetTranslation(culture)
            ?? throw new TlumachException($"No translation found for culture {culture.Name}");

        // Implement translation serialization to YAML
    }

    protected override void InternalWriteTranslations(TranslationManager translationManager,
        IReadOnlyCollection<CultureInfo> cultures, Stream stream)
    {
        throw new NotSupportedException("YAML format does not support multiple cultures per file.");
    }
}
```

### Format-Specific Configuration

Many writers expose properties to customize output:

- **JsonWriter** and **StringCatWriter** — `IndentationStep` (default: 2)
- **CsvWriter** — `SeparatorChar` (default: ',')
- **XliffWriter** — `SourceFile`, `TargetFile` (metadata properties), `SourceLanguage` (the `srcLang` of a source translation without a locale)

Example:

```csharp
var csvWriter = new CsvWriter { SeparatorChar = ';' };
var jsonWriter = new JsonWriter { IndentationStep = 4 };
```

### Error Handling

Writers throw exceptions if the operation is not supported for the format. For example, calling `WriteTranslations()` on a `JsonWriter` (which supports only one culture per file) throws a <xref:Tlumach.Base.TlumachException>:

```csharp
var jsonWriter = new JsonWriter();
var cultures = new[] { new CultureInfo("en"), new CultureInfo("de") };

try
{
    using (var stream = File.Create("translations.json"))
    {
        // This throws an exception because JSON does not support multiple cultures per file
        jsonWriter.WriteTranslations(translationManager, cultures, stream);
    }
}
catch (TlumachException ex)
{
    Console.WriteLine($"Error: {ex.Message}");
}
```

### Preserving Entry Order

By default, writers sort entries hierarchically by key. To preserve the original entry order from parsing, set the <xref:Tlumach.Base.BaseParser.KeepEntryOrder> property to `true` before parsing:

```csharp
BaseParser.KeepEntryOrder = true;
JsonParser.Use();
// ... load translations ...
```

## Related Topics

- [Translation Files and Formats](files-formats.md) — Overview of supported file formats and parsers
- [Strings and Translations](strings.md) — Working with translation units and the TranslationManager
- [Templates and Placeholders](placeholders.md) — Formatting and parameterizing translation text
- [Language Management](language-management.md) — Handling locales and language fallback
- [XLIFF Guide](XLIFF.md) — Detailed information about XLIFF format support
- [Apple String Catalog](files-formats.md#apple-string-catalog) — Apple `.xcstrings` format details
