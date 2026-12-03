# Configuration Files

Configuration files contain basic information for the translation manager to be able to load translations. If you use [Generator](generator.md) and generated translation units, the configuration file must also include a couple of lines for the generator to use.

One configuration file is needed for one [translation set](glossary.md). A project with translations may include as many sets as needed. For example, in a server project, one set may contain log messages and another set may contain messages for clients.

## Configuration File Formats

Configuration file can be specified in one of the following formats:

* JSON (.jsoncfg, .arbcfg extensions) - the format and the syntax of the configuration file is the same for simple JSON and Arb formats
* INI (.cfg extension) - the syntax follows the one of simple INI files
* TOML (.tomlcfg extension) - the syntax follows the one of TOML files
* XML (.resxcfg, .xlfcfg, .xmlcfg) - simple XML syntax

The format of a particular configuration file is determined by Tlumach from the file extension.

Configuration files do _not_ need to be of the same [format](files-formats.md) as the translation files. It is perfectly correct to have, for example, a configuration file in INI format and translations in the Arb format.

For CSV and TSV files, use a configuration file in any supported format (INI will be enough).

Configuration files in any format may and should contain the same information; there are no entries specific to a certain translation file format.

## Configuration File Content

A sample .cfg file in INI format:

```ini
defaultFile=sample.arb
defaultLocale=en-UK
usingNamespace=Tlumach.Avalonia
generatedClass=Strings
generatedNamespace=Tlumach.Sample
textProcessingMode=Arb
delayedUnitsCreation=true
onlyDeclareKeys=false
createFilledMethods=true
createStringAccessors=true
stringAccessorsClass=Texts
stringAccessorsCulture=manager
createLoggerMethods=true
loggerMethodsClass=StringsLogger

[translations]
de-AT=sample_de-AT.toml
de=sample_de.toml
pl=sample.pl.resx
sk=sample_sk.ini
hr=sample_hr.json
uk=sample_uk.tsv
```

Configuration files may contain entries in the root key and optionally, in the "translation" key.

* **defaultFile** - the only required entry. It references the [default file](glossary.md). The reference may include a relative path, which may be useful when [translation files](glossary.md) are stored in a dedicated directory.
* **defaultLocale** - a specifier of the locale of the default file. It is optional except for XLIFF, CSV and TSV formats. The setting is required when dealing with XLIFF and recommended with CSV and TSV formats to choose the right column in the file that contains more than one column with translation units. Also, specifying the locale helps the translation manager to speed up loading of translation files in some scenarios. The value is exposed in code as <xref:Tlumach.Base.TranslationConfiguration.DefaultFileLocale>. Earlier versions of this documentation named the setting `defaultFileLocale`; that name is still accepted as a deprecated alias, but `defaultLocale` takes precedence when both are present and is the only name written by the [writers](writers.md).
* **usingNamespace** - this optional setting is used only when you use Generator and only in Avalonia, UWP, and WinUI (including Uno Platform) projects. The setting must be set to "Tlumach.Avalonia", "Tlumach.UWP", or "Tlumach.WinUI" respectively. Generator will use the value as the prefix in the "TranslationUnit" class name in the generated code so that this code references the class from the corresponding namespace. Alternatively, the value may be set in the project properties.
* **generatedClass** - tells [Generator](generator.md) which name it should give to the class it generates. This is a required entry if your project uses Generator.
* **generatedNamespace** - tells [Generator](generator.md) which namespace the generated class should belong to. This is a required entry if your project uses Generator.
* **textProcessingMode** - an optional <xref:Tlumach.Base.TextFormat> value if it is different from the one that the parser uses by default. It is possible to change the value in runtime.
* **delayedUnitsCreation** - when set to "true", tells [Generator](generator.md) to generate the code which postpones creation of object instances of generated translation units to when they are requested. This option can give certain improvement of speed of UI loading in applications with multiple windows/views. In opposite, in web and server applications, if you access the same generated translation units from code repeatedly, this option will cause a minor speed penalty (object references will be checked for null before being accessed).
* **onlyDeclareKeys** - when set to "true", tells [Generator](generator.md) not to create instances of <xref:Tlumach.TranslationUnit> and only generate string constants for keys of translation units.
* **createFilledMethods** - when set to "true", tells [Generator](generator.md) to generate key-specific translation unit classes for keys with placeholders. Those classes contain "Filled()" methods with parameters that correspond to placeholders.
* **createStringAccessors** - when set to "true", tells [Generator](generator.md) to generate a nested class with string accessors in the generated class and in every generated group class. The accessors are `public static string` properties, one per key, which is what the attributes that localize through a resource type and the name of a property require. See [Localization of Data Annotations](data-annotations.md). The option is ignored when `onlyDeclareKeys` is set, because there are then no translation units for the accessors to read.
* **stringAccessorsClass** - the name of the class generated because of `createStringAccessors`. The default is "Texts". Change it if a key or a group of your translation is named "Texts"; Generator reports such a conflict as a compiler warning and leaves the accessors of that class out.
* **stringAccessorsCulture** - the culture that the accessors generated because of `createStringAccessors` read. The default, "manager", reads <xref:Tlumach.TranslationManager>.CurrentCulture, which is a single value for the whole process. Set it to "ambient" to read `CultureInfo.CurrentCulture` instead, which is what a web application that localizes requests needs.
* **createLoggerMethods** - when set to "true", tells [Generator](generator.md) to generate a class with extension methods of `Microsoft.Extensions.Logging.ILogger`, one per key of the default file that has logging metadata (`x-log-level` and the other properties described in [Structured Logging](logging.md)). The methods write structured log messages, whose text is translated to the current culture of the translation manager and whose `{OriginalFormat}` is the text of the default file. The project must reference the `Microsoft.Extensions.Logging.Abstractions` package. The MSBuild property `TlumachGeneratorCreateLoggerMethods` does the same.
* **loggerMethodsClass** - the name of the class generated because of `createLoggerMethods`. The default is the name of the generated class followed by "Logger" (e.g., "StringsLogger"). The MSBuild property `TlumachGeneratorLoggerMethodsClass` does the same.
* **translations** - an optional **section** which includes references to [locale-specific files](glossary.md). Like in `defaultFile`, the references may include a relative path. The keys of the references under the `translations` section may be locale names or language codes as described in the [Files and Formats](files-formats.md) topic.

## Inclusion in Translation Projects

### Use with Generator

When a configuration file is added into a project with translations, add it as an additional file:

```xml
<ItemGroup>
    <AdditionalFiles Include="Sample.cfg" />
</ItemGroup>
```

In the properties of this file in the Visual Studio IDE, set "Build Action" to "C# Analyzer additional file".

This will let Generator see this file as configuration.

The configuration file will not be included in resources, but this is not needed - Generator will include the necessary information to the generated source code. If you, for whatever reason, need a copy in resources, you can make a copy of this file and include the copy into the project as an Embedded Resource and set its name as a resource using the LogicalName parameter:

```xml
<ItemGroup>
    <EmbeddedResource Include="SampleForResource.cfg">
        <LogicalName>Sample.cfg</LogicalName>
    </EmbeddedResource>
</ItemGroup>
```

### Use with Translation Files (no Generator)

If you are not using Generator, you will need the config file to create an instance of <xref:Tlumach.TranslationManager>. For this, include the configuration file as an Embedded Resource to your project and address it when calling a <xref:Tlumach.TranslationManager> constructor. If you enabled loading of files from the disk, you can omit embedding the file into resources and just use the <xref:Tlumach.TranslationManager> constructor that accepts the file path.
