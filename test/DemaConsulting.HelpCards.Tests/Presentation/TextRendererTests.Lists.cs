using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     The tests of the index, card list, and search documents of <see cref="TextRenderer"/>.
/// </summary>
public partial class TextRendererTests
{
    /// <summary>
    ///     Proves that the index of the simple fixture renders as its text golden file.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_SimpleFixture_Text_EqualsGolden()
    {
        // Arrange
        var context = RenderContext.Create(CatalogBuilding.Simple(), null);

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        GoldenFiles.AssertEqual("index.text.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the index of the simple fixture renders as its Markdown golden file.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_SimpleFixture_Markdown_EqualsGolden()
    {
        // Arrange
        var context = RenderContext.Create(CatalogBuilding.Simple(), new HelpRenderOptions { Format = HelpFormat.Markdown });

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        GoldenFiles.AssertEqual("index.markdown.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the index in the command style shows command paths, as its golden file records.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_SimpleFixture_CommandStyle_EqualsGolden()
    {
        // Arrange
        var context = RenderContext.Create(CatalogBuilding.Simple(), new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 50 });

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        GoldenFiles.AssertEqual("index.command.expected.txt", text);
    }

    /// <summary>
    ///     Proves the layout of the index: two spaces per level, labels padded to the widest, and summaries wrapped
    ///     at the hanging indent.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_Tree_PadsLabelsAndIndentsByDepth()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        Assert.Equal("a      The first card.\n  a/b  The child.\nc      Related.", text);
    }

    /// <summary>
    ///     Proves that a depth limit of zero lists only the roots and a limit of one adds their children.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_MaxDepth_LimitsTheLevels()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, null);

        // Act
        var roots = TextRenderer.RenderIndex(context, 0);
        var one = TextRenderer.RenderIndex(context, 1);

        // Assert
        Assert.Equal(2, roots.Split('\n').Length);
        Assert.Equal(5, one.Split('\n').Length);
        Assert.StartsWith("guide ", roots, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that summaries wrap at the hanging indent of the label column.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_LongSummary_WrapsAtHangingIndent()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "A", summary: "one two three four five six seven")));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Width = 20 });

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        Assert.Equal("a  one two three\n   four five six\n   seven", text);
    }

    /// <summary>
    ///     Proves that an index without cards says so instead of being empty.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_NoVisibleCards_WritesTheEmptySentence()
    {
        // Arrange
        var context = RenderContext.Create(CatalogBuilding.Simple().Where(_ => false), null);

        // Act
        var text = TextRenderer.RenderIndex(context, int.MaxValue);

        // Assert
        Assert.Equal("There are no help cards.", text);
    }

    /// <summary>
    ///     Proves that a list of cards has one line per card without indentation, in the order given.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCardList_Cards_WritesOneLineEach()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);
        var cards = new[] { catalog.Find("c")!, catalog.Find("a/b")! };

        // Act
        var text = TextRenderer.RenderCardList(context, cards);

        // Assert
        Assert.Equal("c    Related.\na/b  The child.", text);
        Assert.Equal("There are no help cards.", TextRenderer.RenderCardList(context, []));
    }

    /// <summary>
    ///     Proves that search results are written like a list, with commands in the command style, and that no results
    ///     name the query.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderSearch_Results_WritesLabelsAndSummaries()
    {
        // Arrange
        var catalog = Tree();
        IReadOnlyList<HelpSearchResult> results =
        [
            new("a/b", "B", "The child.", "test", 90, ["id", "title"]),
            new("c", "C", "Related.", "test", 40, ["summary"]),
        ];
        var plain = RenderContext.Create(catalog, null);
        var command = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Act / Assert
        Assert.Equal("a/b  The child.\nc    Related.", TextRenderer.RenderSearch(plain, "child", results));
        Assert.Equal("test help a b  The child.\ntest help c    Related.", TextRenderer.RenderSearch(command, "child", results));
        Assert.Equal("No help cards match 'zzz'.", TextRenderer.RenderSearch(plain, "zzz", []));
    }

    /// <summary>
    ///     Proves that the weak results are listed after a blank line under <c>Possibly related:</c>, in one column
    ///     width with the strong results, in text and with a bold label in Markdown.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderSearch_WeakResults_ListedUnderPossiblyRelated()
    {
        // Arrange
        var text = RenderContext.Create(Tree(), null);
        var markdown = RenderContext.Create(Tree(), new HelpRenderOptions { Format = HelpFormat.Markdown });
        var strong = new HelpSearchResult("c", "C", "Related.", "test", 90, ["id", "title"]);
        var weak = new HelpSearchResult("a/b", "B", "The child.", "test", 54, ["body"]) { IsWeak = true };

        // Act
        var mixed = TextRenderer.RenderSearch(text, "stale", [strong, weak]);
        var mixedMarkdown = TextRenderer.RenderSearch(markdown, "stale", [strong, weak]);

        // Assert
        Assert.Equal("c    Related.\n\nPossibly related:\na/b  The child.", mixed);
        Assert.Equal("c    Related.\n\n**Possibly related:**\na/b  The child.", mixedMarkdown);
    }

    /// <summary>
    ///     Proves that a weak result that outranks a strong result stays in its rank place in the main list, and that
    ///     only the weak results after the last strong result are grouped under <c>Possibly related:</c>, in text and
    ///     in Markdown.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderSearch_WeakAboveStrong_StaysInRankOrder()
    {
        // Arrange: weak 58, strong 55, strong 50, weak 30, in rank order
        var text = RenderContext.Create(Tree(), null);
        var markdown = RenderContext.Create(Tree(), new HelpRenderOptions { Format = HelpFormat.Markdown });
        HelpSearchResult[] results =
        [
            new("a", "A", "The first card.", "test", 58, ["body"]) { IsWeak = true },
            new("a/b", "B", "The child.", "test", 55, ["title"]),
            new("c", "C", "Related.", "test", 50, ["title"]),
            new("a", "A", "The first card.", "test", 30, ["body"]) { IsWeak = true },
        ];

        // Act
        var plain = TextRenderer.RenderSearch(text, "query", results);
        var bold = TextRenderer.RenderSearch(markdown, "query", results);

        // Assert: the best result is first although it is weak; only the last one is grouped
        Assert.Equal("a    The first card.\na/b  The child.\nc    Related.\n\nPossibly related:\na    The first card.", plain);
        Assert.Equal("a    The first card.\na/b  The child.\nc    Related.\n\n**Possibly related:**\na    The first card.", bold);
    }

    /// <summary>
    ///     Proves that a search whose results are all weak lists them only under a label that says that no result is a
    ///     strong match, in text and with a bold label in Markdown, so that a reader does not take the first card for
    ///     the answer.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderSearch_AllWeak_SaysNoStrongMatches()
    {
        // Arrange
        var text = RenderContext.Create(Tree(), null);
        var markdown = RenderContext.Create(Tree(), new HelpRenderOptions { Format = HelpFormat.Markdown });
        var weak = new HelpSearchResult("c", "C", "Related.", "test", 54, ["body"]) { IsWeak = true };

        // Act
        var plain = TextRenderer.RenderSearch(text, "stale", [weak]);
        var bold = TextRenderer.RenderSearch(markdown, "stale", [weak]);

        // Assert
        Assert.Equal("No strong matches; possibly related:\nc  Related.", plain);
        Assert.Equal("**No strong matches; possibly related:**\nc  Related.", bold);
    }

    /// <summary>
    ///     Proves that null arguments of the list renderers are rejected.
    /// </summary>
    [Fact]
    public void TextRenderer_Lists_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var context = RenderContext.Create(Tree(), null);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderIndex(null!, 0));
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderCardList(context, null!));
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderSearch(context, null!, []));
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderSearch(context, "q", null!));
    }

    /// <summary>
    ///     Creates two cards whose ids are too long for two columns at a width of 40.
    /// </summary>
    /// <returns>The catalog; its source and tool are named <c>test</c>.</returns>
    private static HelpCatalog LongIds()
    {
        return CatalogBuilding.FromFiles(
            ("configuration-and-settings.md", SourceReading.Card(
                title: "Configuration",
                summary: "Read the settings of the tool from a file.")),
            ("configuration-and-settings/environment-variables.md", SourceReading.Card(
                title: "Environment variables",
                summary: "Override a setting.")));
    }

    /// <summary>
    ///     Proves that an index whose labels leave fewer than twenty columns for the summaries at the width is stacked:
    ///     each label alone and its summary below it, four spaces deeper and wrapped at the width, and not one word per
    ///     line.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderIndex_NarrowWidth_StacksSummaryBelowLabel()
    {
        // Arrange
        var narrow = RenderContext.Create(LongIds(), new HelpRenderOptions { Width = 40 });
        var markdown = RenderContext.Create(LongIds(), new HelpRenderOptions { Format = HelpFormat.Markdown, Width = 40 });

        // Act
        var text = TextRenderer.RenderIndex(narrow, int.MaxValue);
        var columns = TextRenderer.RenderIndex(markdown, int.MaxValue);

        // Assert
        Assert.Equal(
            "configuration-and-settings\n    Read the settings of the tool from a\n    file.\n"
            + "  configuration-and-settings/environment-variables\n      Override a setting.",
            text);
        Assert.StartsWith("configuration-and-settings                          Read", columns, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that search results whose labels are too long for two columns at the width are stacked like the index.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderSearch_NarrowWidth_StacksSummaryBelowLabel()
    {
        // Arrange
        var catalog = LongIds();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 40 });
        var results = catalog.Search("override");

        // Act
        var text = TextRenderer.RenderSearch(context, "override", results);

        // Assert
        Assert.Equal("test help configuration-and-settings environment-variables\n    Override a setting.", text);
    }
}
