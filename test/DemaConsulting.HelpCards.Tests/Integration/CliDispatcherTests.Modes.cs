using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Integration;

/// <summary>
///     Unit tests for the answers of the modes of <see cref="CliDispatcher"/>, compared with golden files where the
///     whole document matters.
/// </summary>
public partial class CliDispatcherTests
{
    /// <summary>
    ///     Creates a harness over the twelve-card fixture.
    /// </summary>
    /// <returns>The harness.</returns>
    private static CliHarness BigHarness()
    {
        return new CliHarness(CatalogBuilding.Create(CatalogBuilding.Fixture("big")));
    }

    /// <summary>
    ///     Proves that the index lists the usage, the preamble, the sections, the roots, and the options in text, and
    ///     matches the golden file.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Index_WritesUsagePreambleSectionsTopicsAndOptions()
    {
        // Arrange
        var harness = new CliHarness(
            CatalogBuilding.Simple(),
            usage: ["tool [options]", "tool help [PATH]"],
            preamble: "Tool does things.",
            sections: [new HelpCliSection("Commands:", ["build  Build it"])]);

        // Act
        var code = harness.Run();

        // Assert
        Assert.Equal(0, code);
        GoldenFiles.AssertEqual("cli", "index.text.expected.txt", harness.Output.ToString().TrimEnd('\n'));
        Assert.Empty(harness.Error.ToString());
    }

    /// <summary>
    ///     Proves that the index without usage, preamble, or sections is the topics, each as the path a person types
    ///     after the command in the heading, and the options, without the footer that points at the index itself.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Index_ShowsTopicPathsWithoutFooter()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());

        // Act
        harness.Run();

        // Assert
        var output = harness.Output.ToString();
        Assert.StartsWith("Help topics (tool help <topic>):\nguide      How to set up", output, StringComparison.Ordinal);
        Assert.DoesNotContain("tool help guide", output, StringComparison.Ordinal);
        Assert.DoesNotContain("for topics and examples", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Usage:", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the index ends with one line that lists every option of a help command with the placeholder of
    ///     its value, wrapped at the width with a hanging indent.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Index_ListsHelpOptionsOnOneLine()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());

        // Act
        harness.Run("--width", "200");

        // Assert
        Assert.EndsWith(
            "\n\nOptions: --search <words>, --tag <tag>, --all, --examples, --example <name>, --json, "
            + "--format <text|markdown|json>, --width <n|auto>, --source <name>, --help, -h\n",
            harness.Output.ToString(),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the options line of the index lists the language option when the tool enables it.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_IndexWithLanguageOption_ListsLang()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple(), language: true);

        // Act
        harness.Run("--width", "200");

        // Assert
        Assert.EndsWith("--source <name>, --lang <culture>, --help, -h\n", harness.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--all</c> lists the whole tree and matches the golden file.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_IndexAll_ListsTheWholeTree()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());

        // Act
        harness.Run("--all");

        // Assert
        GoldenFiles.AssertEqual("cli", "index.all.expected.txt", harness.Output.ToString().TrimEnd('\n'));
    }

    /// <summary>
    ///     Proves that the JSON index carries the usage lines of the tool and matches the golden file.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_IndexInJson_CarriesUsageLinesAndMatchesGolden()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple(), usage: ["tool [options]", "tool help [PATH]"]);

        // Act
        var code = harness.Run("--json");
        var without = new CliHarness(CatalogBuilding.Simple());
        without.Run("--format", "json");

        // Assert
        Assert.Equal(0, code);
        GoldenFiles.AssertEqual("cli", "index.expected.json", harness.Output.ToString().TrimEnd('\n'));
        Assert.DoesNotContain("\"usage\"", without.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a card is written with commands for its links and matches the golden file; Markdown has bold labels.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Card_WritesTheCardWithCommandLinks()
    {
        // Arrange
        var text = new CliHarness(CatalogBuilding.Simple());
        var markdown = new CliHarness(CatalogBuilding.Simple());

        // Act
        text.Run("guide");
        markdown.Run("guide", "--format", "markdown");

        // Assert
        GoldenFiles.AssertEqual("cli", "card.text.expected.txt", text.Output.ToString().TrimEnd('\n'));
        Assert.StartsWith("# Guide\n\nHow to set up and use the tool.\n\n", markdown.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("`tool help guide setup`", markdown.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a link that starts a sentence of a card starts with a capital letter: the help command writes a
    ///     phrase that names the target, followed by the command in parentheses.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_LinkStartingASentence_StartsWithACapital()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(
                title: "A",
                summary: "A card.",
                extraFrontMatter: "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: tool run\n"
                    + "    description: Run.\n",
                body: "Read this first. [[a#run]] shows the output."))));

        // Act
        harness.Run("a");

        // Assert: the sentence reads the same once the line breaks are spaces
        var output = harness.Output.ToString().Replace('\n', ' ');
        Assert.Contains(
            "Read this first. The example `run` (`tool help a --example run`) shows the output.",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain("first. `tool", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a card in text and in Markdown leaves out the lines of its tags and its aliases, and that an
    ///     alias still finds the card.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_TextCard_HidesTagsAndAliases()
    {
        // Arrange
        var text = new CliHarness(CatalogBuilding.Simple());
        var markdown = new CliHarness(CatalogBuilding.Simple());

        // Act
        var code = text.Run("start");
        markdown.Run("guide", "--format", "markdown");

        // Assert
        Assert.Equal(0, code);
        Assert.StartsWith("# Guide\n", text.Output.ToString(), StringComparison.Ordinal);
        foreach (var output in new[] { text.Output.ToString(), markdown.Output.ToString() })
        {
            Assert.DoesNotContain("Tags:", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Also known as:", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that the JSON card document still carries the tags and the aliases of the card.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_JsonCard_KeepsTagsAndAliases()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());

        // Act
        harness.Run("guide", "--json");

        // Assert
        Assert.Contains("\"aliases\":[\"start\"],\"tags\":[\"tutorial\",\"authoring\"]", harness.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a path may be written as words, with slashes, by an alias, and in any case.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_CardPath_AcceptsWordsSlashesAliasesAndCase()
    {
        // Arrange
        var outputs = new List<string>();

        // Act
        foreach (var arguments in new[] { new[] { "guide", "setup" }, ["guide/setup"], ["START", "Setup"], ["guide setup"] })
        {
            var harness = new CliHarness(CatalogBuilding.Simple());
            Assert.Equal(0, harness.Run(arguments));
            outputs.Add(harness.Output.ToString());
        }

        // Assert
        Assert.All(outputs, output => Assert.Equal(outputs[0], output));
        Assert.StartsWith("# Setup\n", outputs[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--examples</c> prints the examples of the card in full, only lists the cards below it that have
    ///     examples, and matches the golden file.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Examples_PrintsOwnExamplesAndListsDescendants()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());

        // Act
        var code = harness.Run("guide", "--examples");

        // Assert
        Assert.Equal(0, code);
        GoldenFiles.AssertEqual("cli", "examples.text.expected.txt", harness.Output.ToString().TrimEnd('\n'));
        Assert.DoesNotContain("tool --version", harness.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--example</c> prints exactly the content of one example, found in the card or below it, also in
    ///     the qualified form, and as a document in JSON.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Example_PrintsExactlyTheContent()
    {
        // Arrange
        var own = new CliHarness(CatalogBuilding.Simple());
        var below = new CliHarness(CatalogBuilding.Simple());
        var qualified = new CliHarness(CatalogBuilding.Simple());
        var json = new CliHarness(CatalogBuilding.Simple());

        // Act
        var ownCode = own.Run("guide", "--example", "RUN");
        var belowCode = below.Run("guide", "--example", "check");
        var qualifiedCode = qualified.Run("guide", "--example", "guide/setup#check");
        var jsonCode = json.Run("guide", "--example", "run", "--json");

        // Assert
        Assert.Equal(0, ownCode + belowCode + qualifiedCode + jsonCode);
        Assert.Equal("simple run input.txt\n", own.Output.ToString());
        Assert.Equal("simple --version\n", below.Output.ToString());
        Assert.Equal("simple --version\n", qualified.Output.ToString());
        Assert.StartsWith("{\"helpSchemaVersion\":1,\"ok\":true,\"kind\":\"example\",\"id\":\"guide\",\"example\":{\"card\":\"guide\",\"name\":\"run\"", json.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an example that does not exist is reported with the names of the examples that do.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_ExampleNotFound_ListsTheExamplesOfTheCardAndBelow()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Simple());
        var json = new CliHarness(CatalogBuilding.Simple());
        var leaf = new CliHarness(CatalogBuilding.Simple());

        // Act
        var code = harness.Run("guide", "--example", "nope");
        var jsonCode = json.Run("guide", "--example", "nope", "--json");
        var leafCode = leaf.Run("guide/usage", "--example", "nope");

        // Assert
        Assert.Equal(2, code);
        Assert.Equal(
            "Error: The help card 'guide' has no example 'nope'.\n"
                + "Examples: run, settings, fragment, guide/setup#check.\n"
                + "List the examples of 'guide' with 'tool help guide --examples'.\n",
            harness.Error.ToString());
        Assert.Equal(2, jsonCode);
        Assert.Contains("\"candidates\":[\"guide#run\",\"guide#settings\",\"guide#fragment\",\"guide/setup#check\"]", json.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, leafCode);
        Assert.Contains("'guide/usage' has no examples.", leaf.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the hint of an example that does not exist names the examples of the cards below by their
    ///     qualified names, so that two cards with examples of the same names list each example once.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownExampleWithDescendants_ListsQualifiedNamesOnce()
    {
        // Arrange
        const string examples = "examples:\n"
            + "  - name: requirements\n    kind: command\n    language: shell\n    content: tool a\n    description: D.\n"
            + "  - name: matrix\n    kind: command\n    language: shell\n    content: tool b\n    description: D.\n";
        var catalog = CatalogBuilding.FromFiles(
            ("p.md", SourceReading.Card(title: "P")),
            ("p/a.md", SourceReading.Card(title: "A", extraFrontMatter: examples)),
            ("p/b.md", SourceReading.Card(title: "B", extraFrontMatter: examples)));
        var harness = new CliHarness(catalog);

        // Act
        var code = harness.Run("p", "--example", "nope");

        // Assert
        Assert.Equal(2, code);
        Assert.Equal(
            "Error: The help card 'p' has no example 'nope'.\n"
                + "Examples: p/a#requirements, p/a#matrix, p/b#requirements, p/b#matrix.\n"
                + "List the examples of 'p' with 'tool help p --examples'.\n",
            harness.Error.ToString());
    }

    /// <summary>
    ///     Proves that an unknown card is reported with the closest name, the names under its parent, and the command
    ///     for their summaries, in text and in JSON, matching the golden files.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownCard_SuggestsAndListsTheNamesAtThatLevel()
    {
        // Arrange
        var text = new CliHarness(CatalogBuilding.Simple());
        var json = new CliHarness(CatalogBuilding.Simple());

        // Act
        var textCode = text.Run("guide", "usages");
        var jsonCode = json.Run("guide", "setups", "--json");

        // Assert
        Assert.Equal(2, textCode);
        GoldenFiles.AssertEqual("cli", "notfound.text.expected.txt", text.Error.ToString().TrimEnd('\n'));
        Assert.Empty(text.Output.ToString());
        Assert.Equal(2, jsonCode);
        GoldenFiles.AssertEqual("cli", "notfound.expected.json", json.Output.ToString().TrimEnd('\n'));
        Assert.Empty(json.Error.ToString());
    }

    /// <summary>
    ///     Proves that an unknown first word lists the topics, that no suggestion is written when nothing is close at the
    ///     top level, and that a card without children says so and suggests itself without the unknown word.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownCard_TopLevelFarNameAndLeafParent()
    {
        // Arrange
        var top = new CliHarness(CatalogBuilding.Simple());
        var leaf = new CliHarness(CatalogBuilding.Simple());
        var close = new CliHarness(CatalogBuilding.Simple());

        // Act
        top.Run("qqqqqqqq");
        leaf.Run("guide/usage/x");
        close.Run("guid");

        // Assert
        Assert.Equal(
            "Error: Unknown help card 'qqqqqqqq'.\nTopics: guide, reference.\n"
            + "List the topics with 'tool help'.\nSearch with 'tool help --search \"qqqqqqqq\"'.\n",
            top.Error.ToString());
        Assert.Equal(
            "Error: Unknown help card 'x' under 'guide/usage'.\nDid you mean 'tool help guide usage', without 'x'?\n"
            + "'guide/usage' has no subtopics.\nSearch with 'tool help --search \"guide/usage/x\"'.\n",
            leaf.Error.ToString());
        Assert.StartsWith("Error: Unknown help card 'guid'.\nDid you mean 'tool help guide'?\nTopics: guide, reference.\n", close.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a word after a valid path that is the start of a subtopic suggests the command of that subtopic,
    ///     not the valid prefix without the word.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_PrefixOfSubtopic_SuggestsTheSubtopic()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.Diagrams());

        // Act
        var code = harness.Run("diagram", "chart", "sett");

        // Assert: sett is four changes from settings, too far for a typo, but the start of its name
        Assert.Equal(2, code);
        Assert.StartsWith(
            "Error: Unknown help card 'sett' under 'diagram/chart'.\nDid you mean 'tool help diagram chart settings'?\n",
            harness.Error.ToString(),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown word after a valid path suggests the command of that path and names the word to leave
    ///     out, instead of a cousin of the path, and leaves out the list line, whose command would be the same.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownWordAfterValidPath_SuggestsThePrefixWithoutTheWord()
    {
        // Arrange
        var leaf = new CliHarness(CatalogBuilding.Diagrams());
        var inner = new CliHarness(CatalogBuilding.Diagrams());

        // Act
        var code = leaf.Run("diagram", "chart", "settings", "more");
        inner.Run("diagram", "chart", "more");

        // Assert
        Assert.Equal(2, code);
        Assert.Equal(
            "Error: Unknown help card 'more' under 'diagram/chart/settings'.\n"
            + "Did you mean 'tool help diagram chart settings', without 'more'?\n"
            + "'diagram/chart/settings' has no subtopics.\n"
            + "Search with 'tool help --search \"diagram chart settings more\"'.\n",
            leaf.Error.ToString());
        Assert.Equal(
            "Error: Unknown help card 'more' under 'diagram/chart'.\n"
            + "Did you mean 'tool help diagram chart', without 'more'?\n"
            + "Subtopics of 'diagram/chart': settings.\n"
            + "Search with 'tool help --search \"diagram chart more\"'.\n",
            inner.Error.ToString());
    }

    /// <summary>
    ///     Proves that the hint of an unknown card lists the first ten names of the level and counts the others, while
    ///     the JSON candidates hold all of them, and that ten names are listed without a count.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownCardUnderManyChildren_ListsTenAndCountsTheRest()
    {
        // Arrange
        var ids = Enumerable.Range(1, 16).Select(index => $"topic{index:00}").ToArray();
        var many = new CliHarness(CatalogBuilding.FromIds(ids));
        var manyJson = new CliHarness(CatalogBuilding.FromIds(ids));
        var ten = new CliHarness(CatalogBuilding.FromIds(ids.Take(10).ToArray()));

        // Act
        many.Run("zzzzzzzz");
        manyJson.Run("zzzzzzzz", "--json");
        ten.Run("zzzzzzzz");

        // Assert: the wrapped hint reads as one sentence once its hanging indent is joined
        var text = many.Error.ToString().Replace("\n  ", " ");
        Assert.Contains(
            "Topics: topic01, topic02, topic03, topic04, topic05, topic06, topic07, topic08, topic09, topic10, and 6 more.\n",
            text,
            StringComparison.Ordinal);
        Assert.Contains("List the topics with 'tool help'.", text, StringComparison.Ordinal);
        Assert.Contains("\"topic16\"]", manyJson.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("topic09, topic10.\n", ten.Error.ToString().Replace("\n  ", " "), StringComparison.Ordinal);
        Assert.DoesNotContain("more", ten.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that eleven names, one over the limit of ten, are all listed instead of ten and "and 1 more".
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownCardUnderElevenChildren_ListsAllEleven()
    {
        // Arrange
        var ids = Enumerable.Range(1, 11).Select(index => $"topic{index:00}").ToArray();
        var harness = new CliHarness(CatalogBuilding.FromIds(ids));

        // Act
        harness.Run("zzzzzzzz");

        // Assert
        var text = harness.Error.ToString().Replace("\n  ", " ");
        Assert.Contains($"Topics: {string.Join(", ", ids)}.\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("more", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a search heading wider than the width wraps before the command in parentheses, never inside it.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_SearchHeadingWiderThanTheWidth_KeepsTheCommandTogether()
    {
        // Arrange: the query and the command take 82 columns together
        var harness = new CliHarness(CatalogBuilding.FromIds("guide"), verb: "help", template: "reqstream help {path}");

        // Act
        harness.Run("--search", "split", "requirements", "across", "multiple", "files", "guide", "--width", "80");

        // Assert
        var lines = harness.Output.ToString().Split('\n');
        Assert.Equal("Help cards matching 'split requirements across multiple files guide'", lines[0]);
        Assert.Equal("  (reqstream help <topic>):", lines[1]);
    }

    /// <summary>
    ///     Proves that the line that tells how to list the names says what it lists: the topics, or the subtopics of
    ///     the card that was searched.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownCard_ListHintNamesWhatItLists()
    {
        // Arrange
        var top = new CliHarness(CatalogBuilding.Simple());
        var child = new CliHarness(CatalogBuilding.Simple());

        // Act
        top.Run("guid");
        child.Run("guide", "usages");

        // Assert
        Assert.Contains("\nList the topics with 'tool help'.\n", top.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains("\nList the subtopics of 'guide' with 'tool help guide'.\n", child.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the hint of an example that does not exist lists the first ten example names and counts the
    ///     others, and says how to list them all.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownExampleOfManyExamples_ListsTenAndCountsTheRest()
    {
        // Arrange: a card with twelve examples
        var examples = "examples:\n" + string.Concat(Enumerable.Range(1, 12).Select(index =>
            $"  - name: e{index:00}\n    kind: command\n    language: shell\n    content: tool {index}\n    description: D.\n"));
        var harness = new CliHarness(CatalogBuilding.FromFiles(("a.md", SourceReading.Card(title: "A", extraFrontMatter: examples))));

        // Act
        var code = harness.Run("a", "--example", "nope");

        // Assert
        Assert.Equal(2, code);
        Assert.Equal(
            "Error: The help card 'a' has no example 'nope'.\n"
                + "Examples: e01, e02, e03, e04, e05, e06, e07, e08, e09, e10, and 2 more.\n"
                + "List the examples of 'a' with 'tool help a --examples'.\n",
            harness.Error.ToString());
    }

    /// <summary>
    ///     Proves that the hint of an unknown topic tells how to search instead, in text and in the JSON hint.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownTopic_SuggestsSearch()
    {
        // Arrange
        var text = new CliHarness(CatalogBuilding.Simple());
        var json = new CliHarness(CatalogBuilding.Simple());

        // Act
        text.Run("guid");
        json.Run("guid", "--json");

        // Assert
        Assert.Contains("\nSearch with 'tool help --search \"<words>\"'.\n", text.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains("tool help --search \\\"<words>\\\"", json.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an unknown path of several words, or of one word with no close name, suggests a search for the
    ///     words that were typed, quoted, while a misspelled name with a suggestion keeps the placeholder.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_UnknownPathOfSeveralWords_SuggestsSearchWithTheWords()
    {
        // Arrange
        var several = new CliHarness(CatalogBuilding.Simple());
        var far = new CliHarness(CatalogBuilding.Simple());
        var close = new CliHarness(CatalogBuilding.Simple());

        // Act
        several.Run("how", "to", "suppress");
        far.Run("qqqqqqqq");
        close.Run("guid");

        // Assert
        Assert.EndsWith("Search with 'tool help --search \"how to suppress\"'.\n", several.Error.ToString(), StringComparison.Ordinal);
        Assert.EndsWith("Search with 'tool help --search \"qqqqqqqq\"'.\n", far.Error.ToString(), StringComparison.Ordinal);
        Assert.EndsWith("Search with 'tool help --search \"<words>\"'.\n", close.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a search lists the matching cards with commands, in text and in JSON, matching the golden files,
    ///     and that no match is a sentence with exit code 0.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Search_ListsRankedCards()
    {
        // Arrange
        var text = BigHarness();
        var json = BigHarness();
        var none = BigHarness();

        // Act
        var textCode = text.Run("--search", "build");
        var jsonCode = json.Run("--search", "build", "--json");
        var noneCode = none.Run("--search", "zebra");

        // Assert
        Assert.Equal(0, textCode + jsonCode + noneCode);
        GoldenFiles.AssertEqual("cli", "search.text.expected.txt", text.Output.ToString().TrimEnd('\n'));
        GoldenFiles.AssertEqual("cli", "search.expected.json", json.Output.ToString().TrimEnd('\n'));
        Assert.Equal("No help cards match 'zebra'.\n", none.Output.ToString());
    }

    /// <summary>
    ///     Proves that a text search lists the cards as paths under a heading that shows the command once, so that at
    ///     a width of 80 the summaries keep at least 40 columns beside the longest path.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_SearchText_ListsPathsUnderHeading()
    {
        // Arrange: a path of 35 characters, as long as the longest path of a requirements tool
        var harness = new CliHarness(CatalogBuilding.FromIds("troubleshooting", "troubleshooting/requirements-errors"));

        // Act
        var code = harness.Run("--search", "requirements", "errors", "--width", "80");

        // Assert
        var lines = harness.Output.ToString().TrimEnd('\n').Split('\n');
        Assert.Equal(0, code);
        Assert.Equal("Help cards matching 'requirements errors' (tool help <topic>):", lines[0]);
        Assert.StartsWith("troubleshooting requirements-errors  The card", lines[1], StringComparison.Ordinal);
        Assert.True(80 - lines[1].IndexOf("The card", StringComparison.Ordinal) >= 40, lines[1]);
    }

    /// <summary>
    ///     Proves that a search of several words ranks the card that matches every word first, keeps the card that
    ///     matches only some of them in its metadata strong in JSON, and, when no card is a strong match, lists the cards
    ///     in text after a blank line under <c>No strong matches; possibly related:</c>.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_SearchMultiWord_RanksAndMarksWeak()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));
        var json = new CliHarness(catalog);
        var text = new CliHarness(catalog);

        // Act
        var jsonCode = json.Run("--search", "wrap", "suppressed", "--json");
        var textCode = text.Run("--search", "stale");

        // Assert
        Assert.Equal((0, 0), (jsonCode, textCode));
        using var document = System.Text.Json.JsonDocument.Parse(json.Output.ToString());
        var results = document.RootElement.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal("wrapping", results[0].GetProperty("id").GetString());
        Assert.False(results[0].GetProperty("weak").GetBoolean());
        Assert.Equal("suppression", results[1].GetProperty("id").GetString());
        Assert.False(results[1].GetProperty("weak").GetBoolean());
        Assert.StartsWith(
            "Help cards matching 'stale' (tool help <topic>):\n\nNo strong matches; possibly related:\n",
            text.Output.ToString(),
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a search lists the results by score and that a weak best card makes every result weak: in JSON the
    ///     best card is first and every result is marked weak, and in text the same eight results are shown in rank
    ///     order, the weak best card first, under <c>No strong matches; possibly related:</c> after a blank line, so no
    ///     result below a weak one is presented as an answer.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_SearchBestCardIsWeak_KeepsItFirstAndMarksTheRestWeak()
    {
        // Arrange: render is on ten of twenty-two cards, so the title cards match a discriminating word in their titles
        var catalog = CatalogBuilding.GenericTitlesAmongOthers();
        var json = new CliHarness(catalog);
        var text = new CliHarness(catalog);

        // Act
        var jsonCode = json.Run("--search", "render turbulence", "--json");
        var textCode = text.Run("--search", "render turbulence", "--width", "80");

        // Assert
        Assert.Equal((0, 0), (jsonCode, textCode));
        using var document = System.Text.Json.JsonDocument.Parse(json.Output.ToString());
        var results = document.RootElement.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal(8, results.Count);
        Assert.Equal("supported", results[0].GetProperty("id").GetString());
        Assert.All(results, result => Assert.True(result.GetProperty("weak").GetBoolean()));
        var lines = text.Output.ToString().Split('\n');
        Assert.Equal(
            ("Help cards matching 'render turbulence' (tool help <topic>):", string.Empty, "No strong matches; possibly related:"),
            (lines[0], lines[1], lines[2]));
        Assert.StartsWith("supported ", lines[3], StringComparison.Ordinal);
        Assert.Equal(8, lines.Skip(3).Count(line => line.Length > 0 && line[0] != ' '));
    }

    /// <summary>
    ///     Proves that a search may be restricted by tags and by sources, which repeat.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_SearchWithTagsAndSources_RestrictsTheCards()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder.AddSource(CatalogBuilding.Fixture("big")).AddSource(CatalogBuilding.LibA()));
        var tagged = new CliHarness(catalog);
        var sourced = new CliHarness(catalog);
        var restricted = new CliHarness(catalog);

        // Act
        tagged.Run("--search", "program", "--tag", "quality", "--tag", "RELEASE");
        sourced.Run("--search", "graph", "--source", "LIB-A", "--source", "big");
        restricted.Run("--search", "program", "--tag", "quality", "--json");

        // Assert
        Assert.Contains("\ntest coverage ", tagged.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\ndeploy production ", tagged.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("build compile", tagged.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\ngraph ", sourced.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"source\":\"big\"", restricted.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that <c>--tag</c> alone lists the cards that have any of the tags, in text and in JSON, matching the
    ///     golden file, and that an unknown tag lists the known ones.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Tags_ListsCardsWithAnyTag()
    {
        // Arrange
        var json = BigHarness();
        var many = BigHarness();
        var unknown = BigHarness();
        var unknownJson = BigHarness();

        // Act
        var jsonCode = json.Run("--tag", "quality", "--json");
        many.Run("--tag", "quality", "--tag", "build");
        var unknownCode = unknown.Run("--tag", "nope");
        unknownJson.Run("--tag", "nope", "--json");

        // Assert
        Assert.Equal(0, jsonCode);
        GoldenFiles.AssertEqual("cli", "tags.expected.json", json.Output.ToString().TrimEnd('\n'));
        Assert.Contains("tool help build clean", many.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("tool help test unit", many.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("tool help deploy", many.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, unknownCode);
        GoldenFiles.AssertEqual("cli", "tag-unknown.expected.txt", unknown.Error.ToString().TrimEnd('\n'));
        Assert.Contains("\"candidates\":[\"build\",\"quality\",\"release\"]", unknownJson.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a catalog without any tag lists no cards for a tag and finds nothing for a tagged search.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_TagsInACatalogWithoutTags_FindNothing()
    {
        // Arrange
        var harness = new CliHarness(CatalogBuilding.FromIds("a", "b"));
        var search = new CliHarness(CatalogBuilding.FromIds("a", "b"));

        // Act
        var code = harness.Run("--tag", "x");
        search.Run("--search", "card", "--tag", "x");

        // Assert
        Assert.Equal(0, code);
        Assert.Equal("There are no help cards.\n", harness.Output.ToString());
        Assert.Equal("No help cards match 'card'.\n", search.Output.ToString());
    }

    /// <summary>
    ///     Proves that <c>--source</c> restricts the index, and that an unknown source lists the known ones.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_Source_RestrictsTheIndexAndReportsUnknownNames()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder.AddSource(CatalogBuilding.LibA()).AddSource(CatalogBuilding.LibB()));
        var restricted = new CliHarness(catalog);
        var all = new CliHarness(catalog);
        var unknown = new CliHarness(catalog);
        var unknownJson = new CliHarness(catalog);

        // Act
        restricted.Run("--source", "lib-b");
        all.Run();
        var code = unknown.Run("--source", "lib-c");
        unknownJson.Run("--source", "lib-c", "--json");

        // Assert
        Assert.Contains("\nchart", restricted.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("\ngraph", restricted.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\ngraph", all.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, code);
        Assert.Equal("Error: Unknown help source 'lib-c'.\nKnown sources: lib-a, lib-b.\n", unknown.Error.ToString());
        Assert.Contains("\"code\":\"not-found\"", unknownJson.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"candidates\":[\"lib-a\",\"lib-b\"]", unknownJson.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the sources of a tag listing appear in the filter of the JSON document.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_TagsWithSource_WritesTheFilterToTheDocument()
    {
        // Arrange
        var harness = BigHarness();

        // Act
        harness.Run("--tag", "quality", "--source", "BIG", "--json");

        // Assert
        Assert.Contains("\"filter\":{\"tags\":[\"quality\"],\"sources\":[\"big\"]}", harness.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an example name that matches several examples below one mount is ambiguous, lists the qualified
    ///     names to choose from, and that the qualified name selects one.
    /// </summary>
    [Fact]
    public void CliDispatcher_Run_ExampleNameInTwoRootsBelowAMount_IsAmbiguous()
    {
        // Arrange: two roots of one source have an example of the same name, which is allowed across roots
        const string example = "examples:\n  - name: x\n    kind: command\n    language: shell\n    content: tool x\n    description: An example.\n";
        var files = new[]
        {
            ("a.md", SourceReading.Card(title: "A", extraFrontMatter: example)),
            ("b.md", SourceReading.Card(title: "B", extraFrontMatter: example.Replace("tool x", "tool y"))),
        };
        var source = HelpSource.FromFiles(SourceReading.Files(files), "lib");
        var catalog = HelpCatalog.Create(builder => builder.AddMountedSource(source, "m"));
        var ambiguous = new CliHarness(catalog);
        var json = new CliHarness(catalog);
        var chosen = new CliHarness(catalog);

        // Act
        var code = ambiguous.Run("m", "--example", "x");
        json.Run("m", "--example", "x", "--json");
        var chosenCode = chosen.Run("m", "--example", "m/b#x");

        // Assert
        Assert.Equal(2, code);
        Assert.Equal(
            "Error: The example name 'x' matches several examples.\nUse one of: m/a#x, m/b#x.\n",
            ambiguous.Error.ToString());
        Assert.Contains("\"code\":\"ambiguous\"", json.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"candidates\":[\"m/a#x\",\"m/b#x\"]", json.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, chosenCode);
        Assert.Equal("tool y\n", chosen.Output.ToString());
    }

    /// <summary>
    ///     Proves that <c>--example</c> prints the example of the card itself when a card below it has the same name,
    ///     and that the card below is chosen by its own command.
    /// </summary>
    [Fact]
    public void CliDispatcher_Example_OwnCardExample_BeatsDescendantWithSameName()
    {
        // Arrange: the parent and its child both have an example x
        const string example = "examples:\n  - name: x\n    kind: command\n    language: shell\n    content: tool x\n    description: An example.\n";
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "A", extraFrontMatter: example)),
            ("a/b.md", SourceReading.Card(title: "B", extraFrontMatter: example.Replace("tool x", "tool y"))));
        var parent = new CliHarness(catalog);
        var child = new CliHarness(catalog);

        // Act
        var parentCode = parent.Run("a", "--example", "x");
        var childCode = child.Run("a/b", "--example", "x");

        // Assert
        Assert.Equal((0, 0), (parentCode, childCode));
        Assert.Equal("tool x\n", parent.Output.ToString());
        Assert.Equal("tool y\n", child.Output.ToString());
    }
}
