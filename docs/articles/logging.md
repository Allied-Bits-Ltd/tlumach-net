# Structured Logging

An application that logs through `Microsoft.Extensions.Logging` usually declares its messages with `[LoggerMessage]`. That attribute requires a constant message template, so the messages cannot be translated. Tlumach [Generator](generator.md) can generate the logging methods instead: one extension method of `ILogger` per key of the default translation that carries logging metadata. A generated method checks the level, writes a structured state with the placeholders as named properties, and formats the message in the language of the translation manager only when the logger asks for the text.

## Turning the Methods On

Set the `createLoggerMethods` option in the [configuration file](config-file.md):

```ini
defaultFile=Strings.arb
generatedNamespace=MyServer.Localization
generatedClass=Strings
textProcessingMode=DotNet
createLoggerMethods=true
```

or set the MSBuild property in the project with translations, and make it visible to the compiler (the package ships no .props file):

```xml
<PropertyGroup>
    <TlumachGeneratorCreateLoggerMethods>true</TlumachGeneratorCreateLoggerMethods>
</PropertyGroup>
<ItemGroup>
    <CompilerVisibleProperty Include="TlumachGeneratorCreateLoggerMethods" />
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="8.0.0" />
</ItemGroup>
```

As for the other options, the property and the setting of the configuration file are combined with a logical or. With the option off, the generated code does not change.

The generated code uses `ILogger`, `LogLevel`, and `EventId` from the `Microsoft.Extensions.Logging.Abstractions` package, which **the project must reference itself**; the `AlliedBits.Tlumach` package does not depend on it. When the option is on and the compilation has no `Microsoft.Extensions.Logging.ILogger`, Generator reports the error **TLUMACHGEN002** and generates the class without the logger methods.

## Logging Metadata

The metadata is read from the default file only; translations contain only texts. Logging metadata is supported for ARB files, where it is placed into the metadata object of the key (the `@key` object), next to `description` and `placeholders`:

```json
{
    "Kmip_HandshakeFailed": "KMIP TLS handshake from {Remote} failed: {Reason}",
    "@Kmip_HandshakeFailed": {
        "description": "A TLS handshake of a KMIP client has failed.",
        "x-log-level": "Warning",
        "x-log-event-id": 3005,
        "x-log-event-name": "KmipHandshakeFailed",
        "x-log-exception": true,
        "placeholders": {
            "Remote": { "type": "String" },
            "Reason": { "type": "String" }
        }
    },
    "ServiceStarted": "The service has started",
    "@ServiceStarted": { "x-log-level": "Information", "x-log-event-id": 1000 },
    "Title": "Key Gateway"
}
```

| Property | Required | Meaning |
|---|---|---|
| `x-log-level` | Yes | The log level: `Trace`, `Debug`, `Information`, `Warning`, `Error`, or `Critical` (case is ignored). Only the keys with this property get a logger method, so one set can mix log messages and other texts. Any other value is reported as the error **TLUMACHGEN003**, and the key gets no method. |
| `x-log-event-id` | No | The id of the event, an integer (a JSON number or a string with a number). The default is 0. Two keys of one set with the same non-zero id are reported as the warning **TLUMACHGEN004**; a value that is not an integer, as **TLUMACHGEN003**. |
| `x-log-event-name` | No | The name of the event. The default is the key. |
| `x-log-exception` | No | `true` adds an `Exception? exception` parameter after the logger. The default is `false`. |

The ARB parser keeps every property of the metadata whose name starts with `x-` (the prefix ARB recommends for custom attributes) in <xref:Tlumach.Base.TranslationEntry.CustomProperties>.

## Generated Code

The methods are generated into a top-level static class in `generatedNamespace` (extension methods cannot be declared in the generated class, which is not static, nor in a nested class). The class is named after the generated class with the `Logger` suffix (`StringsLogger` for `Strings`); set `loggerMethodsClass` in the configuration file, or the `TlumachGeneratorLoggerMethodsClass` property, to choose another name. When the name is the name of the generated class, Generator emits a compiler warning (`#warning`) instead of the class.

For the key above, Generator emits:

```csharp
public static class StringsLogger
{
    ///<summary>
    ///Writes the log message of the 'Kmip_HandshakeFailed' key in the current culture of the translation manager.
    ///<para>Original:
    ///"KMIP TLS handshake from {Remote} failed: {Reason}"</para>
    ///<para>Level: Warning. Event id: 3005 (KmipHandshakeFailed).</para>
    ///</summary>
    public static void Kmip_HandshakeFailed(this ILogger logger, Exception? exception, string? Remote, string? Reason)
    {
        if (!logger.IsEnabled(LogLevel.Warning))
            return;

        logger.Log(LogLevel.Warning, new EventId(3005, "KmipHandshakeFailed"), new __LogState_Kmip_HandshakeFailed(Remote, Reason), exception, __LogState_Kmip_HandshakeFailed.Format);
    }

    private readonly struct __LogState_Kmip_HandshakeFailed : IReadOnlyList<KeyValuePair<string, object?>>
    {
        internal const string OriginalFormat = "KMIP TLS handshake from {Remote} failed: {Reason}";
        // ... the entries "Remote", "Reason", and "{OriginalFormat}"; ToString() returns the translated message
    }
}
```

(The real code uses fully qualified names.) The application calls it as any other logging method:

```csharp
logger.Kmip_HandshakeFailed(ex, remoteEndPoint.ToString(), ex.Message);
```

* A method is named after the key; the characters that an identifier cannot have, including the dots of grouped keys, become underscores.
* The parameters follow the placeholders in the order of their first appearance in the default text. A positional placeholder (`{0}`) gives a parameter named `arg0`, as in the `Filled` methods; a name that is a C# keyword gets the `@` prefix (`@class`), and a name that clashes with `logger` or `exception` gets an underscore appended.
* The type of a parameter is taken from the `placeholders` metadata of the key: `String` gives `string`, `int` gives `int`, `num` and `double` give `double`, `DateTime` gives `DateTime`, `bool` gives `bool`. A placeholder without a declared type, and with any other type, gives `object?`.
* The generated code compiles with C# 7.3; nullable annotations are emitted only for C# 8 and later.

## Behavior

1. The method checks `logger.IsEnabled(level)` first. When the level is off, nothing is allocated and nothing is formatted.
2. It calls `logger.Log(level, new EventId(id, name), state, exception, formatter)`.
3. The state is a `readonly struct` that implements `IReadOnlyList<KeyValuePair<string, object?>>`, like the state of the methods generated for `[LoggerMessage]`: one entry per placeholder, named exactly as in the template (`Remote`, `Reason`) and holding the value as it was passed, followed by the `{OriginalFormat}` entry.
4. `{OriginalFormat}` holds the template of the **default** translation, whatever the language of the message. Log systems that group events by their template (Seq, Elasticsearch, Application Insights, Serilog) therefore see one event type for all languages.
5. The formatter, and `ToString()` of the state, return the text of the key in <xref:Tlumach.TranslationManager.CurrentCulture> of the translation manager of the generated class, formatted with the values: the same text as `Filled(TranslationManager.CurrentCulture, ...)`, which follows <xref:Tlumach.TranslationManager.UseContextCulture> (the `useContextCulture` option). The text is formatted only when the formatter is called, so a provider that does not need the text pays nothing for it.
6. A key that the current translation lacks falls back to the basic culture and to the default translation, as for every other text.

## Templates of Microsoft.Extensions.Logging

`{OriginalFormat}` is a valid message template of `Microsoft.Extensions.Logging`:

* In the `DotNet` text processing mode, the text has the syntax of those templates already: `{{` and `}}` stand for braces, a format specifier and an alignment follow the name (`{Elapsed:0.00}`, `{Severity,-7}`), and the text is taken as it is (the backslash escapes of the mode are resolved first). The names of the state entries never include the format or the alignment (`Elapsed`, `Severity`).
* In the `Arb` and `ArbNoEscaping` modes, an ICU argument becomes a plain hole (`{count, plural, one{# object} other{# objects}}` becomes `{count}`), a quoted text and an `{@literal}` become literal text, and literal braces are doubled.
* In the modes without placeholders, the braces of the text are doubled.
* The `Apple` mode is not supported; a key with logging metadata in that mode is reported as **TLUMACHGEN003**.

## See Also

* [Generator](generator.md)
* [Configuration Files](config-file.md)
* [Servers and the invariant globalization mode](language-management.md#servers-and-the-invariant-globalization-mode)
