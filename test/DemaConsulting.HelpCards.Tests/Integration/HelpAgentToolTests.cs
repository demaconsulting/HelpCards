using System.Text.Json;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Integration;

/// <summary>
///     Unit tests for <see cref="HelpAgentTool"/>: creation, the schema, the output
///     budget, and the boundary at which exceptions become messages.
/// </summary>
public class HelpAgentToolTests
{
    /// <summary>
    ///     The schema of the specification, written out a second time so that a change of the constant is noticed.
    /// </summary>
    private const string ExpectedSchema =
        "{\"type\":\"object\",\"properties\":{\"topic\":{\"type\":\"string\",\"description\":\"Card id or path as listed by the index; names and aliases work, case does not matter.\"},\"example\":{\"type\":\"string\",\"description\":\"Example name, or card-id#name when several cards have an example of that name. With topic, only that card and the cards below it are searched.\"},\"query\":{\"type\":\"string\",\"description\":\"Words to search the cards for.\"},\"source\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to one source (library) name.\"},\"tag\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to cards with this tag.\"},\"maxResults\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":20,\"description\":\"The most search results to return.\"}},\"additionalProperties\":false}";

    /// <summary>
    ///     Proves that the schema is exactly the text of the specification, on one line, and valid JSON.
    /// </summary>
    [Fact]
    public void HelpAgentTool_ParametersSchema_IsTheSpecifiedTextByteForByte()
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple());

        // Act
        var schema = tool.ParametersSchema;
        using var document = JsonDocument.Parse(schema);

        // Assert
        Assert.Equal(ExpectedSchema, schema);
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(ExpectedSchema), System.Text.Encoding.UTF8.GetBytes(schema));
        Assert.DoesNotContain('\n', schema);
        Assert.False(document.RootElement.GetProperty("additionalProperties").GetBoolean());
    }

    /// <summary>
    ///     Proves that the tool is named <c>help</c> unless the options say otherwise, and that a host can choose a name
    ///     such as <c>canvasnet_help</c>.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Create_Name_DefaultsToHelpAndAcceptsAHostName()
    {
        // Arrange / Act
        var plain = HelpAgentTool.Create(CatalogBuilding.Simple());
        var named = HelpAgentTool.Create(CatalogBuilding.Simple(), new HelpAgentToolOptions { Name = "canvasnet_help" });
        var longest = HelpAgentTool.Create(CatalogBuilding.Simple(), new HelpAgentToolOptions { Name = "a" + new string('9', 63) });

        // Assert
        Assert.Equal("help", plain.Name);
        Assert.Equal("canvasnet_help", named.Name);
        Assert.Equal(64, longest.Name.Length);
    }

    /// <summary>
    ///     Proves that invalid names, ranges, and descriptions are rejected where the tool is created.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Create_InvalidArguments_Throw()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => HelpAgentTool.Create(null!));
        foreach (var name in new[] { string.Empty, "Help", "1help", "_help", "help-me", "help me", "a" + new string('b', 64) })
        {
            Assert.Throws<ArgumentException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Name = name }));
        }

        Assert.Throws<ArgumentException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Description = " " }));
        Assert.Throws<ArgumentException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { ToolName = " " }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxResults = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxResults = 21 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 999 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 200001 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { IndexDepth = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => HelpAgentTool.Create(catalog, new HelpAgentToolOptions { IndexDepth = 9 }));
        Assert.NotNull(HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxResults = 20, MaxOutputChars = 1000, IndexDepth = 0 }));
        Assert.NotNull(HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxResults = 1, MaxOutputChars = 200000, IndexDepth = 8 }));
    }

    /// <summary>
    ///     Proves that the generated description names the tool, lists every source with its summary, and gives the three
    ///     ways to call it, and that a given description is used as it is.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Create_Description_ListsSourcesAndUsageOrIsTheGivenText()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder
            .AddSource(CatalogBuilding.LibA())
            .AddSource(CatalogBuilding.LibB())
            .ToolName("charts"));

        // Act
        var generated = HelpAgentTool.Create(catalog).Description;
        var named = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { ToolName = "Chart Suite" }).Description;
        var given = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Description = "Mine." }).Description;

        // Assert
        Assert.StartsWith("Searchable help cards for charts. Sources:\n- lib-a: Graph and shape cards of the first fixture library.\n- lib-b: Chart cards of the second fixture library.\n", generated, StringComparison.Ordinal);
        Assert.Contains("no arguments for the index", generated, StringComparison.Ordinal);
        Assert.Contains("topic to read a card", generated, StringComparison.Ordinal);
        Assert.Contains("query to search", generated, StringComparison.Ordinal);
        Assert.StartsWith("Searchable help cards for Chart Suite.", named, StringComparison.Ordinal);
        Assert.Equal("Mine.", given);
    }

    /// <summary>
    ///     Proves that an answer over the limit is cut at the last line end at or before it, with the number of omitted
    ///     characters, and that an answer within the limit is untouched.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongAnswer_IsCutAtALineEndWithTheOmittedCount()
    {
        // Arrange: a card whose body is many short lines
        var body = string.Join("\n", Enumerable.Range(1, 400).Select(number => $"Line number {number} of the body."));
        var catalog = CatalogBuilding.FromFiles(("long.md", SourceReading.Card(title: "Long", body: body)));
        var full = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 200000 }).Invoke("{\"topic\":\"long\"}");
        var limited = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var cut = limited.Invoke("{\"topic\":\"long\"}");

        // Assert
        var marker = cut.IndexOf("\n\n[Truncated: ", StringComparison.Ordinal);
        var kept = cut[..marker];
        Assert.True(kept.Length <= 1000);
        Assert.StartsWith(kept, full, StringComparison.Ordinal);
        Assert.Equal('\n', full[kept.Length]);
        Assert.Equal(
            $"\n\n[Truncated: {full.Length - kept.Length} characters omitted. Ask for a narrower topic or an example.]",
            cut[marker..]);
        Assert.True(full.LastIndexOf('\n', 1000) == kept.Length);
        Assert.DoesNotContain("[Truncated", full, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the line that says the query was ignored survives the cut of a long answer, and that the whole
    ///     answer stays within the limit before the omission marker is added.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongAnswerWithIgnoredQuery_KeepsTheNoticeAfterTheCut()
    {
        // Arrange
        var body = string.Join("\n", Enumerable.Range(1, 400).Select(number => $"Line number {number} of the body."));
        var catalog = CatalogBuilding.FromFiles(("long.md", SourceReading.Card(title: "Long", body: body)));
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var answer = tool.Invoke("{\"topic\":\"long\",\"query\":\"line\"}");

        // Assert
        Assert.Contains("[Truncated: ", answer, StringComparison.Ordinal);
        Assert.EndsWith("\nIgnored 'query' because 'topic' was given.", answer, StringComparison.Ordinal);
        Assert.True(answer.IndexOf("\n\n[Truncated: ", StringComparison.Ordinal) <= 1000);
    }

    /// <summary>
    ///     Proves that a single line longer than the limit is cut at the limit without splitting a surrogate pair.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongSingleLine_IsCutAtTheLimitWithoutSplittingAPair()
    {
        // Arrange: the answer is one long line of characters outside the basic plane
        var tool = new HelpAgentTool("help", "d", _ => Found(new string('a', 999) + "\U0001F600" + new string('b', 100)), 1000);

        // Act
        var cut = tool.Invoke(null);

        // Assert
        var kept = cut[..cut.IndexOf("\n\n[Truncated: ", StringComparison.Ordinal)];
        Assert.Equal(999, kept.Length);
        Assert.Contains("102 characters omitted", cut, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the recoverable exceptions become a message with the name of the exception type only.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_RecoverableExceptions_BecomeAMessageWithoutTheirText()
    {
        // Arrange
        var problem = new HelpProblem(HelpSeverity.Error, "syntax", "s", "f.md", 1, "secret text");
        Exception[] exceptions =
        [
            new HelpCatalogException([problem]),
            new ArgumentException("secret text"),
            NullException("x"),
            RangeException("x"),
            new InvalidOperationException("secret text"),
            new KeyNotFoundException("secret text"),
            new FormatException("secret text"),
            new JsonException("secret text"),
        ];

        // Act / Assert
        foreach (var exception in exceptions)
        {
            var tool = new HelpAgentTool("help", "d", _ => throw exception, 1000);
            Assert.Equal($"The help tool could not answer ({exception.GetType().Name}).", tool.Invoke("{}"));
        }
    }

    /// <summary>
    ///     Proves that every result carries the kind of its answer: the reader gives invalid arguments, the dispatcher
    ///     gives answers and misses, and the boundary gives internal errors, and that the text is the text of Invoke.
    /// </summary>
    [Fact]
    public void HelpAgentTool_InvokeResult_Kinds_ComeFromTheReaderDispatcherAndBoundary()
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple());
        var ambiguous = new HelpAgentTool("help", "d", _ => new AgentReply("Choose.", HelpAgentErrorKind.Ambiguous), 1000);
        var failing = new HelpAgentTool("help", "d", _ => throw new KeyNotFoundException("secret text"), 1000);

        // Act
        var invalid = tool.InvokeResult("{");
        var unknown = tool.InvokeResult("{\"topic\":\"nothing\"}");
        var card = tool.InvokeResult("{\"topic\":\"guide\"}");
        var empty = tool.InvokeResult("{\"query\":\"qqq\"}");
        var passed = ambiguous.InvokeResult(null);
        var internalError = failing.InvokeResult(null);

        // Assert
        Assert.Equal(HelpAgentErrorKind.InvalidArguments, invalid.ErrorKind);
        Assert.Equal(HelpAgentErrorKind.NotFound, unknown.ErrorKind);
        Assert.Equal(HelpAgentErrorKind.None, card.ErrorKind);
        Assert.Equal(HelpAgentErrorKind.None, empty.ErrorKind);
        Assert.Equal((HelpAgentErrorKind.Ambiguous, "Choose."), (passed.ErrorKind, passed.Text));
        Assert.Equal((HelpAgentErrorKind.InternalError, "The help tool could not answer (KeyNotFoundException)."), (internalError.ErrorKind, internalError.Text));
        Assert.True(invalid.IsError && unknown.IsError && passed.IsError && internalError.IsError);
        Assert.False(card.IsError || empty.IsError);
    }

    /// <summary>
    ///     Proves that the text of the structured result is exactly the answer of Invoke for every kind of call.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("[1]")]
    [InlineData("{\"topic\":\"guide\",\"query\":\"usage\"}")]
    [InlineData("{\"example\":\"run\"}")]
    [InlineData("{\"example\":\"nope\"}")]
    [InlineData("{\"query\":\"setup\"}")]
    [InlineData("{\"source\":\"nope\"}")]
    public void HelpAgentTool_InvokeResult_Text_EqualsInvoke(string? json)
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple());

        // Act
        var result = tool.InvokeResult(json);

        // Assert
        Assert.Equal(tool.Invoke(json), result.Text);
        Assert.Equal(result.ErrorKind != HelpAgentErrorKind.None, result.IsError);
    }

    /// <summary>
    ///     Creates the reply of an answer.
    /// </summary>
    /// <param name="text">The text of the answer.</param>
    /// <returns>The reply.</returns>
    private static AgentReply Found(string text)
    {
        return new AgentReply(text, HelpAgentErrorKind.None);
    }

    /// <summary>
    ///     Creates a null-argument exception with a message that must never reach an agent.
    /// </summary>
    /// <param name="name">The name of the parameter of the exception.</param>
    /// <returns>The exception.</returns>
    private static ArgumentNullException NullException(string name)
    {
        return new ArgumentNullException(name, "secret text");
    }

    /// <summary>
    ///     Creates an out-of-range exception with a message that must never reach an agent.
    /// </summary>
    /// <param name="name">The name of the parameter of the exception.</param>
    /// <returns>The exception.</returns>
    private static ArgumentOutOfRangeException RangeException(string name)
    {
        return new ArgumentOutOfRangeException(name, "secret text");
    }

    /// <summary>
    ///     Proves that out-of-memory and cancellation conditions are not caught, as the contract says.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_NonRecoverableExceptions_Propagate()
    {
        // Arrange
        var memory = new HelpAgentTool("help", "d", _ => throw new OutOfMemoryException(), 1000);
        var cancelled = new HelpAgentTool("help", "d", _ => throw new OperationCanceledException(), 1000);

        // Act / Assert
        Assert.Throws<OutOfMemoryException>(() => memory.Invoke(null));
        Assert.Throws<OperationCanceledException>(() => cancelled.Invoke(null));
    }

    /// <summary>
    ///     Proves that arguments that are not JSON text at all, including a lone surrogate, never make the tool throw.
    /// </summary>
    [Theory]
    [InlineData("\uD800")]
    [InlineData("{\"topic\":\"\uD800\"}")]
    [InlineData("\0")]
    [InlineData("{\"topic\":\"a\"")]
    public void HelpAgentTool_Invoke_HostileText_NeverThrows(string text)
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple());

        // Act
        var answer = tool.Invoke(text);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(answer));
    }

    /// <summary>
    ///     Proves that using the tool reads no file, however many calls are made and from however many threads.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_ManyCallsAndThreads_ReadNoFileAndAgree()
    {
        // Arrange
        var files = new CountingFileProvider(SourceReading.Files(
            ("a.md", SourceReading.Card(title: "Alpha", summary: "The first card.")),
            ("b.md", SourceReading.Card(title: "Beta", summary: "The second card."))));
        var catalog = CatalogBuilding.Create(HelpSource.FromProvider(files, "test"));
        var tool = HelpAgentTool.Create(catalog);
        var (lists, reads) = (files.ListCount, files.ReadCount);
        var expected = new[] { tool.Invoke(null), tool.Invoke("{\"topic\":\"a\"}"), tool.Invoke("{\"query\":\"second\"}") };
        var differing = 0;

        // Act
        Parallel.For(0, 200, _ =>
        {
            var actual = new[] { tool.Invoke(null), tool.Invoke("{\"topic\":\"a\"}"), tool.Invoke("{\"query\":\"second\"}") };
            if (!expected.SequenceEqual(actual))
            {
                Interlocked.Increment(ref differing);
            }
        });

        // Assert
        Assert.Equal(0, differing);
        Assert.Equal((lists, reads), (files.ListCount, files.ReadCount));
    }
}
