using System.Text.Json;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Integration;

/// <summary>
///     Unit tests for the contract settings of <see cref="CliDispatcher"/>: the JSON envelope, the body of a JSON error, and
///     the exit codes that a tool with a JSON contract of its own sets in the options.
/// </summary>
public partial class CliDispatcherTests
{
    /// <summary>
    ///     Creates a harness over the simple catalog that follows the contract of the tool.
    /// </summary>
    /// <returns>The harness.</returns>
    private static CliHarness ToolHarness()
    {
        return new CliHarness(
            CatalogBuilding.Simple(),
            jsonEnvelope: ToolContract.Envelope,
            jsonError: ToolContract.ErrorBody,
            exitCodes: ToolContract.ExitCodes);
    }

#if NET
    /// <summary>
    ///     Proves that the envelope of the tool wraps every kind of JSON document of the helper, each with <c>ok</c> true
    ///     and the contract of the tool and not the default envelope.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonEnvelope_WrapsEveryKindOfDocument()
    {
        // Arrange
        var big = HelpCatalog.Create(builder => builder.AddSource(CatalogBuilding.Fixture("big")));
        (HelpCatalog Catalog, string[] Arguments, string Kind)[] commands =
        [
            (CatalogBuilding.Simple(), ["--json"], "index"),
            (CatalogBuilding.Simple(), ["guide", "--json"], "card"),
            (CatalogBuilding.Simple(), ["guide", "--examples", "--json"], "examples"),
            (CatalogBuilding.Simple(), ["guide", "--example", "run", "--json"], "example"),
            (CatalogBuilding.Simple(), ["--search", "guide", "--json"], "search"),
            (big, ["--tag", "quality", "--json"], "cards"),
        ];

        foreach (var (catalog, arguments, kind) in commands)
        {
            var harness = new CliHarness(catalog, jsonEnvelope: ToolContract.Envelope);

            // Act
            var code = harness.Run(arguments);

            // Assert
            Assert.Equal(0, code);
            var output = harness.Output.ToString();
            Assert.StartsWith($"{{\"schemaVersion\":2,\"ok\":true,\"command\":\"help\",\"kind\":\"{kind}\",", output, StringComparison.Ordinal);
            Assert.DoesNotContain("helpSchemaVersion", output, StringComparison.Ordinal);
            using var document = JsonDocument.Parse(output);
            Assert.Equal(kind, document.RootElement.GetProperty("kind").GetString());
        }
    }
#endif

#if NET
    /// <summary>
    ///     Proves that a usage error is written in the error shape of the tool inside its envelope, to the output, and
    ///     exits with the exit code of the tool.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UsageErrorInJson_IsTheErrorShapeOfTheTool()
    {
        // Arrange
        var harness = ToolHarness();

        // Act
        var code = harness.Run("--json", "--search", "a", "--examples");

        // Assert
        Assert.Equal(1, code);
        Assert.Equal(
            "{\"schemaVersion\":2,\"ok\":false,\"command\":\"help\",\"kind\":\"error\","
                + "\"error\":{\"code\":\"usage-error\",\"message\":\"Options '--examples' and '--search' cannot be combined.\"}}\n",
            harness.Output.ToString());
        Assert.Empty(harness.Error.ToString());
    }
#endif

#if NET
    /// <summary>
    ///     Proves that a name that is not found is written with its hint in the error shape of the tool, and that the
    ///     error body receives the candidates of the failure.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_NotFoundInJson_WritesTheHintAndGivesTheCandidatesToTheBody()
    {
        // Arrange
        HelpCliError? received = null;
        var harness = new CliHarness(
            CatalogBuilding.Simple(),
            jsonEnvelope: ToolContract.Envelope,
            jsonError: (writer, error) =>
            {
                received = error;
                ToolContract.ErrorBody(writer, error);
            },
            exitCodes: ToolContract.ExitCodes);

        // Act
        var code = harness.Run("guide", "--example", "nope", "--json");

        // Assert
        Assert.Equal(1, code);
        using var document = JsonDocument.Parse(harness.Output.ToString());
        var error = document.RootElement.GetProperty("error");
        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("not-found", error.GetProperty("code").GetString());
        Assert.Contains("no example 'nope'", error.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.Contains("tool help guide --examples", error.GetProperty("hint").GetString(), StringComparison.Ordinal);
        Assert.False(error.TryGetProperty("candidates", out _));
        Assert.NotNull(received);
        Assert.Equal("not-found", received.Code);
        Assert.Equal(["guide#run", "guide#settings", "guide#fragment", "guide/setup#check"], received.Candidates);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the error body receives the code, the message, and the hint of every kind of failure, and an
    ///     empty list of candidates for the codes that have none, including a catalog that was not created.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonError_ReceivesTheDataOfEveryFailure()
    {
        // Arrange
        var received = new List<HelpCliError>();
        void Body(Utf8JsonWriter writer, HelpCliError error)
        {
            received.Add(error);
            ToolContract.ErrorBody(writer, error);
        }

        var usage = new CliHarness(CatalogBuilding.Simple(), jsonError: Body);
        var missing = new CliHarness(CatalogBuilding.Simple(), jsonError: Body);
        var broken = new CliHarness(factory: _ => null!, jsonError: Body);

        // Act
        usage.Run("--bogus", "--json");
        missing.Run("qqqqqqqq", "--json");
        broken.Run("--json");

        // Assert
        Assert.Equal(["usage-error", "not-found", "catalog-error"], received.Select(error => error.Code));
        Assert.Equal("Unknown option '--bogus'.", received[0].Message);
        Assert.NotNull(received[0].Hint);
        Assert.Empty(received[0].Candidates);
        Assert.Equal(["guide", "reference"], received[1].Candidates);
        Assert.Equal("Help is unavailable: the tool created no catalog.", received[2].Message);
        Assert.Null(received[2].Hint);
        Assert.Empty(received[2].Candidates);
        Assert.StartsWith("{\"helpSchemaVersion\":1,\"ok\":false,\"kind\":\"error\",\"error\":{\"code\":\"usage-error\"", usage.Output.ToString(), StringComparison.Ordinal);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the error body of the tool and the envelope of the tool are independent settings: each works
    ///     without the other, and the default body stays inside a custom envelope.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_EnvelopeAndErrorBody_AreIndependentSettings()
    {
        // Arrange
        var envelopeOnly = new CliHarness(CatalogBuilding.Simple(), jsonEnvelope: ToolContract.Envelope);
        var bodyOnly = new CliHarness(CatalogBuilding.Simple(), jsonError: ToolContract.ErrorBody);

        // Act
        var envelopeCode = envelopeOnly.Run("qqqqqqqq", "--json");
        var bodyCode = bodyOnly.Run("--json", "--search", "a", "--examples");

        // Assert: the default body in the envelope of the tool, and the body of the tool in the default envelope
        Assert.Equal(2, envelopeCode);
        Assert.StartsWith(
            "{\"schemaVersion\":2,\"ok\":false,\"command\":\"help\",\"kind\":\"error\",\"code\":\"not-found\",\"message\":\"Unknown help card 'qqqqqqqq'.\",",
            envelopeOnly.Output.ToString(),
            StringComparison.Ordinal);
        Assert.EndsWith("\"candidates\":[\"guide\",\"reference\"]}\n", envelopeOnly.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, bodyCode);
        Assert.Equal(
            "{\"helpSchemaVersion\":1,\"ok\":false,\"kind\":\"error\","
                + "\"error\":{\"code\":\"usage-error\",\"message\":\"Options '--examples' and '--search' cannot be combined.\"}}\n",
            bodyOnly.Output.ToString());
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the error body receives the code, the message, and the hint of an ambiguous example name and the
    ///     qualified names as candidates.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonError_Ambiguous_ReceivesTheQualifiedNamesAsCandidates()
    {
        // Arrange: two roots of one source mounted below one card have an example of the same name
        const string example = "examples:\n  - name: x\n    kind: command\n    language: shell\n    content: tool x\n    description: An example.\n";
        var files = new[]
        {
            ("a.md", SourceReading.Card(title: "A", extraFrontMatter: example)),
            ("b.md", SourceReading.Card(title: "B", extraFrontMatter: example.Replace("tool x", "tool y"))),
        };
        var source = HelpSource.FromFiles(SourceReading.Files(files), "lib");
        var catalog = HelpCatalog.Create(builder => builder.AddMountedSource(source, "m"));
        HelpCliError? received = null;
        var harness = new CliHarness(catalog, jsonError: (writer, error) => { received = error; ToolContract.ErrorBody(writer, error); }, exitCodes: ToolContract.ExitCodes);

        // Act
        var code = harness.Run("m", "--example", "x", "--json");

        // Assert
        Assert.Equal(1, code);
        Assert.NotNull(received);
        Assert.Equal("ambiguous", received.Code);
        Assert.Equal("The example name 'x' matches several examples.", received.Message);
        Assert.Equal("Use one of: m/a#x, m/b#x.", received.Hint);
        Assert.Equal(["m/a#x", "m/b#x"], received.Candidates);
        Assert.Contains("\"error\":{\"code\":\"ambiguous\"", harness.Output.ToString(), StringComparison.Ordinal);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the error body receives the known sources as candidates for a source that does not exist.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonError_UnknownSource_ReceivesTheKnownSourcesAsCandidates()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder.AddSource(CatalogBuilding.LibA()).AddSource(CatalogBuilding.LibB()));
        HelpCliError? received = null;
        var harness = new CliHarness(catalog, jsonError: (writer, error) => { received = error; ToolContract.ErrorBody(writer, error); }, exitCodes: ToolContract.ExitCodes);

        // Act
        var code = harness.Run("--source", "lib-c", "--json");

        // Assert
        Assert.Equal(1, code);
        Assert.NotNull(received);
        Assert.Equal("not-found", received.Code);
        Assert.Equal("Unknown help source 'lib-c'.", received.Message);
        Assert.Equal("Known sources: lib-a, lib-b.", received.Hint);
        Assert.Equal(["lib-a", "lib-b"], received.Candidates);
        Assert.Contains("\"error\":{\"code\":\"not-found\"", harness.Output.ToString(), StringComparison.Ordinal);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the error body receives the known tags as candidates for a tag that does not exist.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonError_UnknownTag_ReceivesTheKnownTagsAsCandidates()
    {
        // Arrange
        HelpCliError? received = null;
        var harness = new CliHarness(
            CatalogBuilding.Create(CatalogBuilding.Fixture("big")),
            jsonError: (writer, error) => { received = error; ToolContract.ErrorBody(writer, error); },
            exitCodes: ToolContract.ExitCodes);

        // Act
        var code = harness.Run("--tag", "nope", "--json");

        // Assert
        Assert.Equal(1, code);
        Assert.NotNull(received);
        Assert.Equal("not-found", received.Code);
        Assert.Equal("Unknown tag 'nope'.", received.Message);
        Assert.Equal("Known tags: build, quality, release.", received.Hint);
        Assert.Equal(["build", "quality", "release"], received.Candidates);
        Assert.Contains("\"error\":{\"code\":\"not-found\"", harness.Output.ToString(), StringComparison.Ordinal);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that <c>--format json</c> asks for the contract of the tool exactly like <c>--json</c>, for a usage
    ///     error that is reported before any catalog exists and for a name that is not found.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonError_FormatJson_UsesTheContractOfTheTool()
    {
        // Arrange
        var usage = ToolHarness();
        var notFound = ToolHarness();

        // Act
        var usageCode = usage.Run("--format", "json", "--bogus");
        var notFoundCode = notFound.Run("qqqqqqqq", "--format", "json");

        // Assert
        Assert.Equal([1, 1], new[] { usageCode, notFoundCode });
        Assert.StartsWith("{\"schemaVersion\":2,\"ok\":false,\"command\":\"help\",\"kind\":\"error\",\"error\":{\"code\":\"usage-error\"", usage.Output.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("{\"schemaVersion\":2,\"ok\":false,\"command\":\"help\",\"kind\":\"error\",\"error\":{\"code\":\"not-found\"", notFound.Output.ToString(), StringComparison.Ordinal);
        Assert.Empty(usage.Error.ToString());
        Assert.Empty(notFound.Error.ToString());
    }
#endif

    /// <summary>
    ///     Proves that the error body does not change the text and Markdown errors, which are not JSON.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonErrorBody_DoesNotChangeTheTextError()
    {
        // Arrange
        var harness = ToolHarness();

        // Act
        var code = harness.Run("qqqqqqqq");

        // Assert
        Assert.Equal(1, code);
        Assert.StartsWith("Error: Unknown help card 'qqqqqqqq'.\n", harness.Error.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Output.ToString());
    }

    /// <summary>
    ///     Proves that a tool that exits with 1 for every failure gets 1 for a usage error, a name that is not found, and
    ///     a defective catalog, in text and in JSON, and 0 for a success.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_ExitCodesOfTheTool_AreUsedForEveryFailure()
    {
        // Arrange
        var broken = HelpSource.FromFiles(
            SourceReading.Files(("a.md", SourceReading.Card(body: "See [[missing]]."))),
            "test");
        var harness = ToolHarness();
        var defective = new CliHarness(
            factory: _ => CatalogBuilding.Create(broken),
            jsonEnvelope: ToolContract.Envelope,
            jsonError: ToolContract.ErrorBody,
            exitCodes: ToolContract.ExitCodes);
        var nullCatalog = new CliHarness(factory: _ => null!, exitCodes: ToolContract.ExitCodes);

        // Act
        var success = harness.Run("guide");
        var usage = harness.Run("--bogus");
        var notFound = harness.Run("nothing");
        var exampleMissing = harness.Run("guide", "--example", "nope", "--json");
        var defectiveText = defective.Run();
        var defectiveJson = defective.Run("--json");
        var withoutCatalog = nullCatalog.Run();

        // Assert
        Assert.Equal(0, success);
        Assert.Equal([1, 1, 1, 1, 1, 1], new[] { usage, notFound, exampleMissing, defectiveText, defectiveJson, withoutCatalog });
#if NET
        Assert.Contains("\"error\":{\"code\":\"catalog-error\",\"message\":\"Help is unavailable: Help card 'a.md'", defective.Output.ToString(), StringComparison.Ordinal);
#else
        // .NET Standard 2.0 has no error body callback: the default body is written
        Assert.Contains("\"code\":\"catalog-error\",\"message\":\"Help is unavailable: Help card 'a.md'", defective.Output.ToString(), StringComparison.Ordinal);
#endif
    }

    /// <summary>
    ///     Proves that the three exit codes are independent: a tool can give success, usage errors, and defective
    ///     catalogs different numbers, and the answer of a fallback resolver keeps the exit code it chose.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_ExitCodes_AreMappedIndependentlyAndNotForTheFallback()
    {
        // Arrange
        var codes = new HelpCliExitCodes { Success = 10, UsageError = 20, InternalError = 30 };
        var ok = new CliHarness(CatalogBuilding.Simple(), exitCodes: codes, fallback: words => words[0] == "run" ? new HelpCliAnswer("Help of run.", 5) : null);
        var broken = new CliHarness(factory: _ => null!, exitCodes: codes);

        // Act
        var success = ok.Run("guide");
        var usage = ok.Run("--bogus");
        var fallback = ok.Run("run");
        var internalError = broken.Run();

        // Assert
        Assert.Equal([10, 20, 5, 30], new[] { success, usage, fallback, internalError });
    }

    /// <summary>
    ///     Proves that with none of the contract settings the documents and the exit codes are those of the helper, and
    ///     that an explicit default mapping changes nothing.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_ContractSettingsUnset_KeepDocumentsAndExitCodes()
    {
        // Arrange
        var plain = new CliHarness(CatalogBuilding.Simple());
        var explicitDefaults = new CliHarness(CatalogBuilding.Simple(), exitCodes: new HelpCliExitCodes { Success = 0, UsageError = 2, InternalError = 70 });
        string[][] commands = [["guide", "--json"], ["--json"], ["nothing", "--json"], ["--bogus", "--json"], ["nothing"], ["--bogus"]];

        // Act
        var plainCodes = commands.Select(plain.Run).ToArray();
        var explicitCodes = commands.Select(explicitDefaults.Run).ToArray();

        // Assert
        Assert.Equal([0, 0, 2, 2, 2, 2], plainCodes);
        Assert.Equal(plainCodes, explicitCodes);
        Assert.Equal(plain.Output.ToString(), explicitDefaults.Output.ToString());
        Assert.Equal(plain.Error.ToString(), explicitDefaults.Error.ToString());
        Assert.StartsWith("{\"helpSchemaVersion\":1,\"ok\":true,\"kind\":\"card\",", plain.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the text error callback of the tool receives the error with its unwrapped hint, its candidates,
    ///     and the width of the request, and that its text is written instead of the default lines, in text and in
    ///     Markdown, for a usage error at the default width, with the exit codes unchanged and JSON untouched.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_TextError_ReceivesUnwrappedHintAndWidthAndWritesItsText()
    {
        // Arrange
        var errors = new List<HelpCliError>();
        var harness = new CliHarness(CatalogBuilding.LongExampleNames(), textError: error =>
        {
            errors.Add(error);
            return $"Tool error {errors.Count}: {error.Code}";
        });
        var silent = new CliHarness(CatalogBuilding.LongExampleNames(), textError: _ => string.Empty);

        // Act
        var textCode = harness.Run("gallery", "--example", "missing", "--width", "80");
        var markdownCode = harness.Run("qqqqqqqq", "--format", "markdown");
        var usageCode = harness.Run("--width");
        var jsonCode = harness.Run("qqqqqqqq", "--json");
        var silentCode = silent.Run("qqqqqqqq");

        // Assert: the text of the tool replaces the default lines; JSON does not call the callback
        Assert.Equal((2, 2, 2, 2, 2), (textCode, markdownCode, usageCode, jsonCode, silentCode));
        Assert.Equal("Tool error 1: not-found\nTool error 2: not-found\nTool error 3: usage-error\n", harness.Error.ToString());
        Assert.Equal(3, errors.Count);
        Assert.Empty(silent.Error.ToString());

        // Assert: the hint is one unwrapped sentence per line, with every name in the candidates
        var example = errors[0];
        Assert.Equal(80, example.Width);
        Assert.Equal(2, example.Hint!.Split('\n').Length);
        Assert.True(example.Hint.Split('\n')[0].Length > 80);
        Assert.Equal(8, example.Candidates.Count);

        // Assert: Markdown is not wrapped, and a usage error has the default width and no candidates
        Assert.Equal((0, "not-found"), (errors[1].Width, errors[1].Code));
        Assert.Equal((78, 0), (errors[2].Width, errors[2].Candidates.Count));
    }

    /// <summary>
    ///     Proves that a text error callback that returns null writes nothing, in text and in Markdown, and keeps the
    ///     exit code, so a tool can capture the error and report it itself.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_TextErrorReturningNull_WritesNothingAndKeepsTheExitCode()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.LongExampleNames(), textError: _ => null);

        // Act
        var textCode = harness.Run("qqqqqqqq");
        var markdownCode = harness.Run("qqqqqqqq", "--format", "markdown");

        // Assert
        Assert.Equal((2, 2), (textCode, markdownCode));
        Assert.Empty(harness.Error.ToString());
        Assert.Empty(harness.Output.ToString());
    }

    /// <summary>
    ///     Proves that without a text error callback the default text wraps each long hint sentence at the width with a
    ///     hanging indent of two spaces, as the hint did before it was left unwrapped for the callback.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_WithoutTextError_WritesTheDefaultLines()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.LongExampleNames());

        // Act
        var code = harness.Run("gallery", "--example", "missing", "--width", "80");

        // Assert
        var lines = harness.Error.ToString().TrimEnd('\n').Split('\n');
        Assert.Equal(2, code);
        Assert.Equal("Error: The help card 'gallery' has no example 'missing'.", lines[0]);
        Assert.StartsWith("Examples: render-a-diagram", lines[1], StringComparison.Ordinal);
        Assert.StartsWith("  render-a-diagram", lines[2], StringComparison.Ordinal);
        Assert.Equal("List the examples of 'gallery' with 'tool help gallery --examples'.", lines[^1]);
        Assert.All(lines, line => Assert.True(line.Length <= 80, line));
    }
}
