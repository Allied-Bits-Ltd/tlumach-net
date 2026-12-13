![Tlumach](Tlumach.png "Tlumach")

# Tlumach

![Made in Europe](https://img.shields.io/badge/Made%20in-Europe-blue?style=flat&logo=european-union&logoColor=yellow)

[![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/Allied-Bits-Ltd/tlumach-net/build-test.yml "GitHub Actions Workflow Status")](https://github.com/Allied-Bits-Ltd/tlumach-net/actions/workflows/build-test.yml)
[![NuGet](https://img.shields.io/nuget/v/AlliedBits.Tlumach.svg)](https://www.nuget.org/packages/AlliedBits.Tlumach) [![downloads](https://img.shields.io/nuget/dt/AlliedBits.Tlumach)](https://www.nuget.org/packages/AlliedBits.Tlumach)

Tlumach.NET is a flexible library that provides translation and localization support to all kinds of .NET applications: from desktop WinForms, UWP, WPF, WinUI, and console to mobile MAUI and Avalonia to server MVC, Razor Pages, and Blazor.

Tlumach.NET can be used together with [Tlumach Tools](https://github.com/Allied-Bits-Ltd/tlumach-tools) to automate the handling of translations.

## Why Tlumach

Tlumach supports different formats of translation files and works with multiple languages and locales concurrently (even within one thread).
Also, Tlumach can use translations stored in external files, resources, or in custom locations, which makes maintenance of translations easier than dealing with resource compilation and language DLLs.
Finally, the application language can be switched without restarting the application.
And if you are bound to .resx format, Tlumach supports .resx files in their source form (no compilation required).

## Features

The features of Tlumach include:

* Integration with XAML (in WPF, UWP, WinUI, Uno Platform, MAUI, and Avalonia projects) via bindings to provide localized UI. The markup extension is provided for easy integration.
* Integration with Windows Forms: the `TranslationProvider` component adds translation keys to controls, menu items, and list view columns in the Visual Studio Designer, and the `BindTranslation` methods bind controls to translation units in code. The controls are updated when the language changes.
* Integration with Blazor (Server, WebAssembly, static SSR, Hybrid): the `TlumachText` component, the `TlumachComponentBase` helpers, and the `TlumachCultureSelector` component show translations in the language of each user and switch it live; `Tlumach.AspNetCore` stores the chosen culture in a cookie.
* Integration with ASP.NET Core MVC and Razor Pages: the `IHtmlLocalizer` and `IViewLocalizer` implementations that take the texts of views and pages from Tlumach, the `tlumach-key` and `<tlumach-text>` tag helpers, the `Html.Tlumach` helper, the `<tlumach-culture-selector>` tag helper, and the localization of model binding messages and display names of models.
* Localization of Data Annotations: localized validation attributes, string accessors generated for resource types, and the localization of data annotations of ASP.NET Core through `IStringLocalizer`.
* Localization of FluentValidation messages, rule messages, display names, and error codes through the separate `AlliedBits.Tlumach.FluentValidation` package.
* Translations in server-side templates (emails, reports, documents) through the separate `AlliedBits.Tlumach.Scriban`, `AlliedBits.Tlumach.Fluid` (Liquid), and `AlliedBits.Tlumach.HandlebarsNet` packages, rendered concurrently in the language of each user.
* Localization of the texts built into MudBlazor components, in the language of each user of a Blazor application, through the separate `AlliedBits.Tlumach.MudBlazor` package.
* Localization of the texts built into Syncfusion Blazor components, in the language of each user of a Blazor application, through the separate `AlliedBits.Tlumach.Syncfusion.Blazor` package.
* Dependency Injection support and integration with Microsoft.Extensions.Localization.
* Low-level use via the translation manager or by accessing generated translation units, which enable syntax checking in design time.
* The Generator class to generate source code with translation units for static use and for XAML UIs during compilation of the project.
* Suitable for server and web applications thanks to the possibility to obtain translations for different languages/locales concurrently, even within one thread.
* Suitable as a source of localized Razor and Blazor pages due to the optional automatic web-safe encoding of strings.
* Support for on-the-fly switching of current language/locale with automatic update of the UI (for XAML UIs).
* Automatic fallback to the basic locale (e.g., "de-AT" -> "de-DE") translation or to the default translation if a translation for a particular key is not available in the locale-specific translation.
* Handling of translation files in JSON, Arb (JSON with additional features, used in Dart/Flutter), simple INI, TOML, CSV and TSV, and .NET ResX formats as well as the industry-standard XLIFF 2.2 and Apple-specific .xcstrings (XCode String Catalog) format.
* Loading of translations from assembly resources, from disk files, or from a custom source (via events).
* Smart search for localized files using ISO 639-1 names (e.g., "de" or "hr") and using RFC 5646 locale identifiers (e.g., "de-AT", "pt-BR"). It is also possible to specify custom names for files with translations via a configuration file or to provide translation files via events, making it possible to fetch the translations from the network.
* Support for multiple translation sets in one project. For example, you can keep server log strings in one file and client messages in another.
* Each translation set can have a hierarchy of groups of translation entries, enabling easy management of translations (depending on the source format).
* Automatic recognition and support for templated strings in Arb and .NET formats. This includes support for .NET- and Arb-style placeholders and support of main Unicode and ICU features ("number", "select", "plural", "selectordinal", "date", "time", "datetime" placeholder kinds) in Arb-style placeholders. (Note: placeholder style is independent of the file format, i.e., you can use Arb-style placeholders in a ResX or TOML translation file.)
* The possibility to control the found translation entries or provide entries for missing keys via events (it may be necessary if an application should use some phrases configured by a user rather than from translations).
* Writer classes for export of translations in all supported formats (useful when you need to automate conversion between translation formats). Writers are available in a separate [AlliedBits.Tlumach.Writers](https://www.nuget.org/packages/AlliedBits.Tlumach.Writers) package.
* Compatibility with AOT compilation.

## Packages

Since version 2.0, Tlumach is distributed as a core package and a set of integration packages.

The core package, [AlliedBits.Tlumach](https://www.nuget.org/packages/AlliedBits.Tlumach), contains the translation manager, the parsers of translation files, the generator, and the localized validation attributes. It is all that console, server, and other applications without a UI framework need, and it is the package to reference from projects with translations, except for WinUI (and Uno Platform), UWP, and Avalonia, whose projects with translations reference the integration package of the platform.

The integrations with application frameworks are in separate packages, each of which depends on the core package of exactly the same version:

* XAML and desktop: [AlliedBits.Tlumach.WPF](https://www.nuget.org/packages/AlliedBits.Tlumach.WPF), [AlliedBits.Tlumach.WinForms](https://www.nuget.org/packages/AlliedBits.Tlumach.WinForms), [AlliedBits.Tlumach.WinUI](https://www.nuget.org/packages/AlliedBits.Tlumach.WinUI) (also for Uno Platform), [AlliedBits.Tlumach.UWP](https://www.nuget.org/packages/AlliedBits.Tlumach.UWP), [AlliedBits.Tlumach.MAUI](https://www.nuget.org/packages/AlliedBits.Tlumach.MAUI), and [AlliedBits.Tlumach.Avalonia](https://www.nuget.org/packages/AlliedBits.Tlumach.Avalonia).
* Web: [AlliedBits.Tlumach.Blazor](https://www.nuget.org/packages/AlliedBits.Tlumach.Blazor), [AlliedBits.Tlumach.AspNetCore](https://www.nuget.org/packages/AlliedBits.Tlumach.AspNetCore) (ASP.NET Core, MVC, and Razor Pages), [AlliedBits.Tlumach.MudBlazor](https://www.nuget.org/packages/AlliedBits.Tlumach.MudBlazor), and [AlliedBits.Tlumach.Syncfusion.Blazor](https://www.nuget.org/packages/AlliedBits.Tlumach.Syncfusion.Blazor).
* Dependency injection and `IStringLocalizer`: [AlliedBits.Tlumach.Extensions.Localization](https://www.nuget.org/packages/AlliedBits.Tlumach.Extensions.Localization).
* Validation and templates: [AlliedBits.Tlumach.FluentValidation](https://www.nuget.org/packages/AlliedBits.Tlumach.FluentValidation), [AlliedBits.Tlumach.Scriban](https://www.nuget.org/packages/AlliedBits.Tlumach.Scriban), [AlliedBits.Tlumach.Fluid](https://www.nuget.org/packages/AlliedBits.Tlumach.Fluid), and [AlliedBits.Tlumach.HandlebarsNet](https://www.nuget.org/packages/AlliedBits.Tlumach.HandlebarsNet).
* Export and conversion of translations: [AlliedBits.Tlumach.Writers](https://www.nuget.org/packages/AlliedBits.Tlumach.Writers).

See the [Packages](https://alliedbits.com/tlumach/articles/referencing.html) article of the documentation for the contents and the dependencies of each package.

### Upgrading from 1.x

Up to version 1.12, the `AlliedBits.Tlumach` package contained all integrations. When upgrading from 1.x, add the integration packages that your application uses. All packages of Tlumach must have the same version.

## Supported platforms and frameworks

The core package (`AlliedBits.Tlumach`) supports:

* .NET 11.0 (a dedicated set of assemblies is provided)
* .NET 10.0 (a dedicated set of assemblies is provided)
* .NET 9.0 (a dedicated set of assemblies is provided)
* Anything that loads .NET Standard 2.0 assemblies

...on any operating system capable of running .NET 9+ or loading .NET Standard 2.0 assemblies.

The integration packages target .NET 9.0, .NET 10.0, and .NET 11.0 (with platform-specific assemblies where the framework requires them); the Windows Forms package also supports .NET Framework 4.7.2, and the Writers package also .NET Standard 2.0.

## Documentation

Tlumach documentation can be conveniently read in the [Tlumach section of Allied Bits site](https://alliedbits.com/tlumach/).
The source files of the documentation are available in the [Tlumach repository on GitHub](https://github.com/Allied-Bits-Ltd/tlumach-net), in the "docs" directory.

## Help and support

For general discussions and suggestions, you are welcome to use the [Discussions section](https://github.com/Allied-Bits-Ltd/tlumach-net/discussions).

If you need help with issues or want to report a bug, [please open an issue](https://github.com/Allied-Bits-Ltd/tlumach-net/issues/new/choose) and include the necessary details (including the relevant configuration and translation files) to help us better understand the problem. Providing this information will aid in resolving the issue effectively.

## Getting started

There are several ways to use Tlumach depending on what type of application you have. The included samples cover the use with XAML-based frameworks (most common scenario for desktop and mobile development), and they also show how a text and its translations can be accessed from code (useful in web applications and servers). For a formal guidance on getting started, please check the [Getting Started section](https://alliedbits.com/tlumach/articles/index.html#GettingStarted) of the documentation.

## Tlumach is Used

Tlumach is known to be used in the following applications:

* [ABCalc](https://alliedbits.com/abcalc/) - an advanced programmable calculator
* [NStamp](https://nstamp.com/) - the service for secure digital timestamping and irrefutable proof of existence
* [KeysGateway](https://github.com/Allied-Bits-Ltd/KeysGateway) - a key-management gateway
