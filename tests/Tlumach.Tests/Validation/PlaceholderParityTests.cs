// <copyright file="PlaceholderParityTests.cs" company="Allied Bits Ltd.">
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

using Tlumach.TestUtilities;
using Tlumach.Validation;

namespace Tlumach.Tests.Validation;

/// <summary>
/// Tests of the comparison of the placeholders of translated texts with those of the default texts (TLUMACHVAL014), and of the use of the validation from a unit test of an application.
/// </summary>
public class PlaceholderParityTests
{
    private const string ArbConfig = "{\n  \"defaultFile\": \"Strings.arb\",\n  \"generatedNamespace\": \"App\",\n  \"generatedClass\": \"Strings\",\n  \"textProcessingMode\": \"DotNet\"\n}\n";

    [Fact]
    public void SamePlaceholdersInAnyOrderAreAccepted()
    {
        using TempProject project = new();
        project.AddConfig("Strings.arbcfg", ArbConfig);
        project.Add("Strings.arb", "{\n  \"Moved\": \"Moved {Item} from {From} to {To}\"\n}\n");
        project.Add("Strings_de.arb", "{\n  \"Moved\": \"{Item} von {From} nach {To} verschoben, {Item}\"\n}\n");

        ProjectValidationReport report = project.Validate();

        Assert.DoesNotContain(report.Messages, m => m.Code == ValidationCodes.PlaceholderMismatch);
    }

    [Fact]
    public void AddedPlaceholderIsReported()
    {
        using TempProject project = new();
        project.AddConfig("Strings.arbcfg", ArbConfig);
        project.Add("Strings.arb", "{\n  \"Failed\": \"Login failed for {User}\"\n}\n");
        string german = project.Add("Strings_de.arb", "{\n  \"Failed\": \"Anmeldung von {User} mit {Password} fehlgeschlagen\"\n}\n");

        ProjectValidationReport report = project.Validate();

        ValidationMessage message = Assert.Single(report.Messages, m => m.Code == ValidationCodes.PlaceholderMismatch);
        Assert.Equal(ValidationSeverity.Warning, message.Severity);
        Assert.Equal(german, message.FilePath);
        Assert.Equal(2, message.Line);
        Assert.Contains("'Failed'", message.Message, StringComparison.Ordinal);
        Assert.Contains("adds {Password}", message.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("lacks", message.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DroppedPlaceholderIsReported()
    {
        using TempProject project = new();
        project.AddConfig("Strings.arbcfg", ArbConfig);
        project.Add("Strings.arb", "{\n  \"Failed\": \"KMIP handshake from {Remote} failed: {Reason}\"\n}\n");
        project.Add("Strings_de.arb", "{\n  \"Failed\": \"KMIP-Handshake fehlgeschlagen: {Reason}\"\n}\n");

        ProjectValidationReport report = project.Validate();

        ValidationMessage message = Assert.Single(report.Messages, m => m.Code == ValidationCodes.PlaceholderMismatch);
        Assert.Contains("lacks {Remote}", message.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSpecifiersAndEscapedBracesAreNotPlaceholders()
    {
        using TempProject project = new();
        project.AddConfig("Strings.arbcfg", ArbConfig);
        project.Add("Strings.arb", "{\n  \"Took\": \"{{Request}} took {Elapsed:0.00} ms [{Severity,-7}]\"\n}\n");
        project.Add("Strings_de.arb", "{\n  \"Took\": \"[{Severity,-5}] {{Anfrage}} dauerte {Elapsed:N1} ms\"\n}\n");

        ProjectValidationReport report = project.Validate();

        Assert.DoesNotContain(report.Messages, m => m.Code == ValidationCodes.PlaceholderMismatch);
    }

    [Fact]
    public void PlaceholdersInIcuBranchesAreCompared()
    {
        using TempProject project = new();
        project.AddConfig("Strings.jsoncfg", TempProject.JsonConfig("Strings.json", extra: "\"textProcessingMode\": \"Arb\""));
        project.Add("Strings.json", "{\n  \"Removed\": \"{count, plural, one{# object of {owner}} other{# objects of {owner}}}\"\n}\n");
        project.Add("Strings_pl.json", "{\n  \"Removed\": \"{count, plural, one{# obiekt} few{# obiekty} many{# obiektów} other{# obiektu}}\"\n}\n");

        ProjectValidationReport report = project.Validate();

        ValidationMessage message = Assert.Single(report.Messages, m => m.Code == ValidationCodes.PlaceholderMismatch);
        Assert.Contains("lacks {owner}", message.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The test that an application writes: validate the configuration in the source directory and fail on any difference between the translations and the default file.
    /// </summary>
    [Fact]
    public void ApplicationTestFindsEveryDifference()
    {
        using TempProject project = new();
        string config = project.Write("Translations/Strings.arbcfg", ArbConfig);
        project.Write("Translations/Strings.arb", "{\n  \"A\": \"Text {X}\",\n  \"B\": \"Only in the default file\"\n}\n");
        project.Write("Translations/Strings_de.arb", "{\n  \"A\": \"Text {Y}\",\n  \"C\": \"Only in the translation\"\n}\n");

        // Only the path of the configuration is needed; the directory of the project is used to resolve the names in the configuration
        ConfigurationValidationReport report = TranslationValidator.ValidateConfiguration(config, isGeneratorInput: true, projectDirectory: project.Directory);

        string[] parityCodes = [ValidationCodes.PlaceholderMismatch, ValidationCodes.KeyMissingFromTranslation, ValidationCodes.KeyNotInDefault];
        List<ValidationMessage> problems = report.Messages.Where(m => parityCodes.Contains(m.Code) || m.Severity == ValidationSeverity.Error).ToList();

        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, m => m.Code == ValidationCodes.PlaceholderMismatch && m.Message.Contains("adds {Y}", StringComparison.Ordinal) && m.Message.Contains("lacks {X}", StringComparison.Ordinal));
        Assert.Contains(problems, m => m.Code == ValidationCodes.KeyMissingFromTranslation && m.Message.Contains("'B'", StringComparison.Ordinal));
        Assert.Contains(problems, m => m.Code == ValidationCodes.KeyNotInDefault && m.Message.Contains("'C'", StringComparison.Ordinal));
    }
}
