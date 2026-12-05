using System.Text.Json;
using System.Text.Json.Nodes;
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
        "{\"type\":\"object\",\"properties\":{\"topic\":{\"type\":\"string\",\"description\":\"Card id or path as listed by the index; names and aliases work, case does not matter.\"},\"example\":{\"type\":\"string\",\"description\":\"Example name, or card-id#name when several cards have an example of that name. With topic, only that card and the cards below it are searched.\"},\"query\":{\"type\":\"string\",\"description\":\"Words to search the cards for; they are matched against card ids, aliases, titles, summaries, tags, example names, headings, and body text.\"},\"source\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to one source (library) name.\"},\"tag\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to cards with this tag.\"},\"maxResults\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":20,\"description\":\"The most search results to return.\"},\"offset\":{\"type\":\"integer\",\"minimum\":0,\"description\":\"Where to continue a long answer: copy the offset from the Truncated line of the previous answer. Omit it to start at the beginning.\"}},\"additionalProperties\":false}";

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
    ///     Proves that an answer over the limit is cut at the last line end within reach, that the whole text with the
    ///     trailer stays within the limit, and that the trailer names the remaining characters and the exact next call.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongAnswer_IsCutAtALineEndWithinTheLimit()
    {
        // Arrange: a card whose body is many short lines
        var catalog = LongCatalog();
        var full = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 200000 }).Invoke("{\"topic\":\"long\"}");
        var limited = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var result = limited.InvokeResult("{\"topic\":\"long\"}");

        // Assert
        var cut = result.Text;
        var marker = cut.IndexOf(TrailerStart, StringComparison.Ordinal);
        var kept = cut[..marker];
        var next = Assert.IsType<int>(result.NextOffset);
        Assert.True(cut.Length <= 1000);
        Assert.StartsWith(kept, full, StringComparison.Ordinal);
        Assert.Equal('\n', full[kept.Length]);
        Assert.Equal(kept.Length + 1, next);
        Assert.Equal(
            $"\n\n[Truncated: {full.Length - next} of {full.Length} characters remain. Continue with: {{\"topic\":\"long\",\"offset\":{next}}}]",
            cut[marker..]);
        Assert.DoesNotContain("[Truncated", full, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the line that says the query was ignored is kept within the limit after the trailer of the first
    ///     part, and that the continuation call drops the ignored query.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongAnswerWithIgnoredQuery_KeepsTheNoticeWithinTheLimit()
    {
        // Arrange
        var tool = HelpAgentTool.Create(LongCatalog(), new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var first = tool.InvokeResult("{\"topic\":\"long\",\"query\":\"line\"}");
        var second = tool.Invoke($"{{\"topic\":\"long\",\"query\":\"line\",\"offset\":{first.NextOffset}}}");

        // Assert
        Assert.True(first.Text.Length <= 1000);
        Assert.Contains($"Continue with: {{\"topic\":\"long\",\"offset\":{first.NextOffset}}}]", first.Text, StringComparison.Ordinal);
        Assert.EndsWith("]\nIgnored 'query' because 'topic' was given.", first.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Ignored", second, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an answer without line ends is cut at the room of the part and never splits a surrogate pair,
    ///     wherever the pair falls.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongSingleLine_IsCutWithoutSplittingAPair()
    {
        // Act / Assert: move a pair across every position near the end of the room of the first part
        for (var pad = 600; pad < 1000; pad++)
        {
            var answer = new string('a', pad) + "\U0001F600" + new string('b', 2000);
            var tool = new HelpAgentTool("help", "d", _ => Found(answer), 1000);
            var parts = ReadParts(tool, "{}");
            Assert.All(parts, part => Assert.True(part.Text.Length <= 1000));
            Assert.All(parts, part => Assert.False(char.IsHighSurrogate(Body(part.Text)[^1])));
            Assert.All(parts, part => Assert.False(char.IsLowSurrogate(Body(part.Text)[0])));
            AssertCoversWithoutGapOrOverlap(answer, parts);
        }
    }

    /// <summary>
    ///     Proves that no text the tool returns is longer than the limit, for any budget and any shape of answer, and
    ///     that the parts cover the whole answer.
    /// </summary>
    /// <param name="max">The output limit.</param>
    /// <param name="shape">The shape of the answer: lines, single, surrogates, notice, or longTopic.</param>
    [Theory]
    [InlineData(1000, "lines")]
    [InlineData(1001, "lines")]
    [InlineData(2000, "lines")]
    [InlineData(16000, "lines")]
    [InlineData(1000, "single")]
    [InlineData(1001, "surrogates")]
    [InlineData(16000, "surrogates")]
    [InlineData(1000, "notice")]
    [InlineData(2000, "notice")]
    [InlineData(1000, "longTopic")]
    public void HelpAgentTool_Invoke_AnyBudgetAndAnswer_NeverExceedsTheLimit(int max, string shape)
    {
        // Arrange
        var answer = shape switch
        {
            "single" => new string('x', 50000),
            "surrogates" => string.Concat(Enumerable.Repeat("a\U0001F600", 20000)),
            _ => LongBody(3000),
        };
        var json = shape switch
        {
            "notice" => "{\"topic\":\"long\",\"query\":\"line\"}",
            "longTopic" => $"{{\"topic\":\"{new string('t', 600)}\"}}",
            _ => "{\"topic\":\"long\"}",
        };
        var tool = new HelpAgentTool("help", "d", _ => Found(answer), max, AgentDispatcher.IgnoredNotice, AgentDispatcher.ContinuationArguments);

        // Act
        var parts = ReadParts(tool, json);

        // Assert
        Assert.True(parts.Count > 1);
        Assert.All(parts, part => Assert.True(part.Text.Length <= max, $"{part.Text.Length} > {max}"));
        Assert.All(parts, part => Assert.Equal(HelpAgentErrorKind.None, part.ErrorKind));
        AssertCoversWithoutGapOrOverlap(answer, parts);
    }

    /// <summary>
    ///     Proves that the continuation calls of a long card read the whole answer: every part after the first says where
    ///     it continues, the last part has no trailer, and no character is lost or repeated.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_ContinuationCalls_ReadTheWholeAnswerWithoutGapOrOverlap()
    {
        // Arrange
        var catalog = LongCatalog();
        var full = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 200000 }).Invoke("{\"topic\":\"long\"}");
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var parts = ReadParts(tool, "{\"topic\":\"long\"}");

        // Assert
        Assert.True(parts.Count > 5);
        Assert.DoesNotContain("[Continued", parts[0].Text, StringComparison.Ordinal);
        Assert.All(parts.Skip(1), part => Assert.StartsWith("[Continued from character ", part.Text, StringComparison.Ordinal));
        Assert.All(parts.SkipLast(1), part => Assert.Contains(TrailerStart, part.Text, StringComparison.Ordinal));
        Assert.DoesNotContain("[Truncated:", parts[^1].Text, StringComparison.Ordinal);
        Assert.Null(parts[^1].NextOffset);
        AssertCoversWithoutGapOrOverlap(full, parts);
    }

    /// <summary>
    ///     Proves that the continuation call writes a query with characters beyond ASCII as System.Text.Json with the
    ///     relaxed encoder writes it, on every target framework: letters, a ligature, the soft hyphen, and the
    ///     characters of HTML as they are; the no-break space, the line separator, the byte order mark, a private use
    ///     character, and a letter outside the Basic Multilingual Plane as escapes.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_ContinuationCallBeyondAscii_IsWrittenAlikeOnEveryTarget()
    {
        // Arrange
        var tool = new HelpAgentTool("help", "d", _ => Found(LongBody(400)), 1000, AgentDispatcher.IgnoredNotice, AgentDispatcher.ContinuationArguments);
        var byteOrderMark = "\\u" + 0xFEFF.ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
        var json = "{\"query\":\"caf\\u00e9\\u00a0\\ufb01\\u2028" + byteOrderMark + "\\ue000\\ud835\\udc07\\u00ad<>&'`x\"}";

        // Act
        var result = tool.InvokeResult(json);

        // Assert
        var expected = "{\"query\":\"caf\u00e9\\u00A0\ufb01\\u2028" + byteOrderMark + "\\uE000\\uD835\\uDC07\u00ad<>&'`x\",\"offset\":" + result.NextOffset + "}";
        Assert.Contains($"Continue with: {expected}]", result.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the trailer names the exact call that continues the answer: the arguments that shaped it, in the
    ///     order of the schema, escaped as JSON, and the offset.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_TruncatedAnswer_NamesTheExactContinuationCall()
    {
        // Arrange
        var answer = LongBody(400);
        var tool = new HelpAgentTool("help", "d", _ => Found(answer), 1000, AgentDispatcher.IgnoredNotice, AgentDispatcher.ContinuationArguments);
        var calls = new (string Json, string Call)[]
        {
            ("{}", "{{\"offset\":{0}}}"),
            ("{\"tag\":\"t\",\"source\":\"s\"}", "{{\"source\":\"s\",\"tag\":\"t\",\"offset\":{0}}}"),
            ("{\"maxResults\":3,\"query\":\"say \\\"hi\\\"\",\"tag\":\"t\"}", "{{\"query\":\"say \\\"hi\\\"\",\"tag\":\"t\",\"maxResults\":3,\"offset\":{0}}}"),
            ("{\"example\":\"run\",\"topic\":\"guide\",\"query\":\"x\"}", "{{\"topic\":\"guide\",\"example\":\"run\",\"offset\":{0}}}"),
        };

        // Act / Assert
        foreach (var (json, call) in calls)
        {
            var result = tool.InvokeResult(json);
            var expected = string.Format(System.Globalization.CultureInfo.InvariantCulture, call, result.NextOffset);
            Assert.Contains($"Continue with: {expected}]", result.Text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a continuation call too long to repeat within a quarter of the limit is replaced by the short
    ///     trailer that names only the offset, and that the part still fits the limit.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongArguments_UseTheShortContinuationForm()
    {
        // Arrange
        var answer = LongBody(400);
        var tool = new HelpAgentTool("help", "d", _ => Found(answer), 1000, AgentDispatcher.IgnoredNotice, AgentDispatcher.ContinuationArguments);
        var json = $"{{\"topic\":\"{new string('t', 300)}\"}}";

        // Act
        var result = tool.InvokeResult(json);

        // Assert
        Assert.True(result.Text.Length <= 1000);
        Assert.EndsWith(
            $"characters remain. Continue with the same arguments and \"offset\":{result.NextOffset}]",
            result.Text,
            StringComparison.Ordinal);
        Assert.DoesNotContain(new string('t', 300), result.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an offset at or past the end of the answer is an argument error that says how long the answer is,
    ///     and that an offset given by hand inside a surrogate pair starts at the pair.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_OffsetPastTheEnd_IsInvalidArguments()
    {
        // Arrange
        var answer = "ab\U0001F600" + LongBody(100);
        var tool = new HelpAgentTool("help", "d", _ => Found(answer), 1000);

        // Act
        var past = tool.InvokeResult($"{{\"offset\":{answer.Length}}}");
        var last = tool.InvokeResult($"{{\"offset\":{answer.Length - 1}}}");
        var inside = tool.InvokeResult("{\"offset\":3}");
        var start = tool.InvokeResult("{\"offset\":0}");

        // Assert
        Assert.Equal(HelpAgentErrorKind.InvalidArguments, past.ErrorKind);
        Assert.Equal(
            $"The offset {answer.Length} is past the end of the answer, which has {answer.Length} characters. Call again without offset to start at the beginning.",
            past.Text);
        Assert.Equal($"[Continued from character {answer.Length - 1} of {answer.Length}.]\n\n{answer[^1]}", last.Text);
        Assert.StartsWith($"[Continued from character 2 of {answer.Length}.]\n\n\U0001F600", inside.Text, StringComparison.Ordinal);
        Assert.Equal(tool.Invoke(null), start.Text);
    }

    /// <summary>
    ///     Proves that the next offset of a cut answer is the offset its trailer names, and that a complete answer, its
    ///     last part, and a failure have none.
    /// </summary>
    [Fact]
    public void HelpAgentTool_InvokeResult_CutAnswer_GivesTheNextOffset()
    {
        // Arrange
        var tool = HelpAgentTool.Create(LongCatalog(), new HelpAgentToolOptions { MaxOutputChars = 1000 });
        var full = HelpAgentTool.Create(LongCatalog(), new HelpAgentToolOptions { MaxOutputChars = 200000 });

        // Act
        var cut = tool.InvokeResult("{\"topic\":\"long\"}");
        var parts = ReadParts(tool, "{\"topic\":\"long\"}");
        var complete = full.InvokeResult("{\"topic\":\"long\"}");
        var failure = tool.InvokeResult("{\"topic\":\"nothing\"}");

        // Assert
        Assert.NotNull(cut.NextOffset);
        Assert.Contains($"\"offset\":{cut.NextOffset}}}]", cut.Text, StringComparison.Ordinal);
        Assert.Null(parts[^1].NextOffset);
        Assert.Null(complete.NextOffset);
        Assert.Null(failure.NextOffset);
    }

    /// <summary>
    ///     Proves that a failure message longer than the limit is cut within the limit with the number of omitted
    ///     characters, is never paged, and ignores an offset.
    /// </summary>
    [Fact]
    public void HelpAgentTool_Invoke_LongFailure_IsCutWithTheOmittedCount()
    {
        // Arrange
        var message = LongBody(300);
        var tool = new HelpAgentTool("help", "d", _ => new AgentReply(message, HelpAgentErrorKind.NotFound), 1000);

        // Act
        var result = tool.InvokeResult(null);
        var withOffset = tool.InvokeResult("{\"offset\":5000}");

        // Assert
        var marker = result.Text.IndexOf("\n\n[Truncated: ", StringComparison.Ordinal);
        Assert.True(result.Text.Length <= 1000);
        Assert.StartsWith(result.Text[..marker], message, StringComparison.Ordinal);
        Assert.Equal($"\n\n[Truncated: {message.Length - marker} characters omitted.]", result.Text[marker..]);
        Assert.Null(result.NextOffset);
        Assert.Equal((HelpAgentErrorKind.NotFound, result.Text), (withOffset.ErrorKind, withOffset.Text));
    }

    /// <summary>
    ///     The start of the line that ends a part that is not the last.
    /// </summary>
    private const string TrailerStart = "\n\n[Truncated: ";

    /// <summary>
    ///     Creates a body of many short numbered lines.
    /// </summary>
    /// <param name="lines">The number of lines.</param>
    /// <returns>The body.</returns>
    private static string LongBody(int lines)
    {
        return string.Join("\n", Enumerable.Range(1, lines).Select(number => $"Line number {number} of the body."));
    }

    /// <summary>
    ///     Creates a catalog with one card <c>long</c> of 400 lines.
    /// </summary>
    /// <returns>The catalog.</returns>
    private static HelpCatalog LongCatalog()
    {
        return CatalogBuilding.FromFiles(("long.md", SourceReading.Card(title: "Long", body: LongBody(400))));
    }

    /// <summary>
    ///     Reads every part of an answer, following the next offset of each result.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <param name="json">The arguments of the first call.</param>
    /// <returns>The results, first to last.</returns>
    private static List<HelpAgentResult> ReadParts(HelpAgentTool tool, string json)
    {
        var parts = new List<HelpAgentResult> { tool.InvokeResult(json) };
        while (parts[^1].NextOffset is { } next)
        {
            var arguments = JsonNode.Parse(json)!.AsObject();
            arguments["offset"] = next;
            parts.Add(tool.InvokeResult(arguments.ToJsonString()));
            Assert.True(parts.Count < 10000, "The parts make no progress.");
        }

        return parts;
    }

    /// <summary>
    ///     Gets the text of a part without the header, the trailer, and the notice.
    /// </summary>
    /// <param name="text">The text of the part.</param>
    /// <returns>The characters of the full answer that the part holds.</returns>
    private static string Body(string text)
    {
        var start = text.StartsWith("[Continued from character ", StringComparison.Ordinal)
            ? text.IndexOf("\n\n", StringComparison.Ordinal) + 2
            : 0;
        var trailer = text.LastIndexOf(TrailerStart, StringComparison.Ordinal);
        var notice = text.LastIndexOf("\nIgnored 'query'", StringComparison.Ordinal);
        var end = notice >= 0 ? notice : text.Length;
        if (trailer >= 0)
        {
            end = trailer;
        }

        return text[start..end];
    }

    /// <summary>
    ///     Asserts that the parts hold the full answer in order: each part starts where the previous one stopped, and
    ///     only the line feed at a cut is skipped.
    /// </summary>
    /// <param name="full">The full answer.</param>
    /// <param name="parts">The parts, first to last.</param>
    private static void AssertCoversWithoutGapOrOverlap(string full, IReadOnlyList<HelpAgentResult> parts)
    {
        var position = 0;
        foreach (var part in parts)
        {
            var body = Body(part.Text);
            Assert.Equal(full.Substring(position, body.Length), body);
            var end = position + body.Length;
            var next = part.NextOffset ?? full.Length;
            Assert.True(next == end || (next == end + 1 && full[end] == '\n'), $"Gap or overlap at {end}.");
            position = next;
        }

        Assert.Equal(full.Length, position);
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
