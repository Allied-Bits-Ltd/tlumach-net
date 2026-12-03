# Managing Languages

## Initial Setup

To start, you need a [configuration file](config-file.md) and one or more [translation files](glossary.md#TranslationFile). These files may come in a number of supported [formats](files-formats.md) and can be created in any text editor or translation tool.

You will likely either include the files as .NET resources or just include them as content files with your project and load them from the disk. One more option is to keep files in a custom location and handle the <xref:Tlumach.TranslationManager.OnFileContentNeeded> event to provide the contents of the translation files.

## Collecting Available Languages

In the simplest case, your code knows what languages you support. However, it may be more convenient to keep language and translation management in one place, in <xref:Tlumach.TranslationManager>.

This class has methods that let you enumerate available translations so that you can present them as options for a user to choose from:

* <xref:Tlumach.TranslationManager.ListCulturesInConfiguration> - this method returns the list of references to translation files explicitly provided in the configuration file. You can use the <xref:Tlumach.TranslationManager.ListCultures(System.Collections.Generic.IList{System.String})> method to convert the list of filenames into the list of cultures.
* <xref:Tlumach.TranslationManager.ListTranslationFiles(System.Reflection.Assembly,System.String)> - this method returns the list of translation files in the assembly or on the disk depending on the parameters and the settings of the translation manager. You can use the <xref:Tlumach.TranslationManager.ListCultures(System.Collections.Generic.IList{System.String})> method to convert the list of filenames into the list of cultures.
* <xref:Tlumach.TranslationManager.ListCultures(System.Collections.Generic.IList{System.String})> - converts the filename lists obtained using the above-mentioned methods into the list of CultureInfo objects, suitable for further use. Note that this method lists the cultures based on filenames - for CSV and TSV formats, it does not currently scan the files for included translations.

You can refer to the sample projects to see how handy these methods are in presenting the list of translations in your UI.

## Servers and the Invariant Globalization Mode

Servers and containers often run in the globalization-invariant mode of .NET (the `InvariantGlobalization` project property or the `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` environment variable), which loads no ICU or NLS culture data. In this mode:

* Cultures other than the invariant one can be created only when the project also sets `<PredefinedCulturesOnly>false</PredefinedCulturesOnly>`. With the default setting of the mode, `new CultureInfo("de-AT")` throws <xref:System.Globalization.CultureNotFoundException>, and <xref:Tlumach.TranslationManager.ListCultures(System.Collections.Generic.IList{System.String})> skips every file.
* A culture carries only its name: `TwoLetterISOLanguageName` is "iv" and `Parent` is the invariant culture for every culture. Tlumach therefore derives the language and the fallback chain from the name of the culture (<xref:Tlumach.Base.LanguageTags>): for "zh-Hans-CN", the translation manager tries "zh-Hans-CN", "zh-Hans", and "zh" (in the `translations` section of the configuration and in the names of files), and then the default translation. The fallback works the same way with and without culture data, and it cannot be turned off.
* <xref:Tlumach.TranslationManager.ListCultures(System.Collections.Generic.IList{System.String})> returns the culture of a file named with a language only (`Strings_de.json`) as the neutral culture "de", because the mode cannot map a language to its specific culture.
* The plural rules of ICU messages follow the language of the name, so they work as with culture data.
* Numbers and dates in placeholders are formatted with the data of the culture object, which is the invariant data in this mode: "1,234.5" in every language. This is how .NET behaves in this mode; format the values yourself, or do not use the mode, if your texts need the formats of the language.

## Switching Current Language

Switching current language makes sense in the applications that produce text in one language at a time (mostly, desktop and mobile applications). If you have a server application that serves client requests, you will likely use the language of the client, and the "current language" concept will not be applicable to your scenario.

If you use generated translation units (directly or by binding XAML elements to these units), the language of the interface is defined by the <xref:Tlumach.TranslationManager.CurrentCulture> property. Assign the culture which you want to be used in your UI to this property.

If you access <xref:Tlumach.TranslationManager> directly by calling its `GetValue()` methods, you can also use the <xref:Tlumach.TranslationManager.CurrentCulture> property, but this does not give you a huge benefit, because the methods that return a translation unit either accept a culture as a parameter or call an overload which accepts it and pass the value of the property there.
