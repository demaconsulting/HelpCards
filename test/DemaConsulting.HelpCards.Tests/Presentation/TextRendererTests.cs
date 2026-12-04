using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     Unit tests for <see cref="TextRenderer"/>: the card document in text and Markdown, the golden files of the
///     <c>simple</c> fixture, wrapping, sections, and link styles. The example documents and the lists are tested in
///     the other parts of this class.
/// </summary>
public partial class TextRendererTests
{
    /// <summary>
    ///     Creates a small tree of in-memory cards used by several tests: card <c>a</c> with aliases, tags, a body link,
    ///     a command example, and a child, and card <c>c</c> that refers to <c>a</c>.
    /// </summary>
    /// <returns>The catalog; its source and tool are named <c>test</c>.</returns>
    private static HelpCatalog Tree()
    {
        var a = SourceReading.Card(
            title: "A",
            summary: "The first card.",
            extraFrontMatter: "aliases:\n  - alpha\n  - first\ntags:\n  - t1\n  - t2\n"
                + "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: tool run\n"
                + "    description: Runs it.\n",
            body: "Body of A. See [[a/b]].");
        return CatalogBuilding.FromFiles(
            ("a.md", a),
            ("a/b.md", SourceReading.Card(title: "B", summary: "The child.", body: "Child body.")),
            ("c.md", SourceReading.Card(title: "C", summary: "Related.", extraFrontMatter: "see-also:\n  - a\n")));
    }

    /// <summary>
    ///     Proves that the guide card of the simple fixture renders as the text golden file.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_Text_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.text.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the guide card renders as the Markdown golden file.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_Markdown_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Format = HelpFormat.Markdown });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.markdown.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the command link style renders the guide card as its golden file, with the two hint lines.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_CommandStyle_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.command.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the Markdown link style renders the guide card as its golden file.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_MarkdownLinkStyle_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(
            catalog,
            new HelpRenderOptions { Format = HelpFormat.Markdown, LinkStyle = HelpLinkStyle.Markdown });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.markdown-links.expected.txt", text);
    }

    /// <summary>
    ///     Proves that the example content is written in fences when it is asked for, as the golden file records.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_ExampleContent_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(
            catalog,
            new HelpRenderOptions { IncludeExampleContent = true, LinkStyle = HelpLinkStyle.Command });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.content.expected.txt", text);
    }

    /// <summary>
    ///     Proves that a narrow width wraps the generated lines and re-flows the body at the same width.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SimpleGuide_NarrowWidth_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Width = 30 });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("guide")!);

        // Assert
        GoldenFiles.AssertEqual("guide.narrow.expected.txt", text);
    }

    /// <summary>
    ///     Proves the exact layout of a card with aliases, tags, a body, children, and examples.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_FullCard_WritesTheSectionsInOrder()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Equal(
            "# A\n\nThe first card.\nAlso known as: alpha, first\nTags: t1, t2\n\nBody of A. See the card `a/b`.\n\n"
            + "## Subtopics\n\n- a/b\n  The child.\n\n## Examples\n\n- run: Runs it.",
            text);
    }

    /// <summary>
    ///     Proves that a card without aliases, tags, children, examples, and related cards has only the header and body.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_PlainCard_OmitsEmptySections()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a/b")!);

        // Assert
        Assert.Equal("# B\n\nThe child.\n\nChild body.", text);
    }

    /// <summary>
    ///     Proves that a card without a body has no body block and no stray blank lines.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_EmptyBody_WritesNoBodyBlock()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(title: "A", summary: "Summary.", body: string.Empty)));
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Equal("# A\n\nSummary.", text);
    }

    /// <summary>
    ///     Proves that the related cards are listed in a see-also section and that tags can be switched off.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SeeAlsoAndTagsOption_AreRespected()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { IncludeTags = false });

        // Act
        var related = TextRenderer.RenderCard(context, catalog.Find("c")!);
        var withoutTags = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.EndsWith("\n\n## See also\n\n- a\n  The first card.", related, StringComparison.Ordinal);
        Assert.DoesNotContain("Tags:", withoutTags, StringComparison.Ordinal);
        Assert.Contains("Also known as: alpha, first", withoutTags, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the Markdown format writes bold labels and does not wrap, with the layout of the text format.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_Markdown_WritesBoldLabelsAndDoesNotWrap()
    {
        // Arrange
        var longSummary = string.Join(' ', Enumerable.Repeat("word", 40));
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "A", summary: longSummary, extraFrontMatter: "aliases:\n  - one\ntags:\n  - t1\n")));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Format = HelpFormat.Markdown });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Equal($"# A\n\n{longSummary}\n**Also known as:** one\n**Tags:** t1\n\nBody text.", text);
    }

    /// <summary>
    ///     Proves that generated lines wrap at the width with a hanging indent and that the body is re-flowed at the
    ///     same width.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_Width_WrapsGeneratedLinesAndBodyText()
    {
        // Arrange
        var body = "An authored line that is deliberately much longer than the width of twenty characters.";
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(
                title: "A",
                summary: "A summary that needs two lines.",
                extraFrontMatter: "aliases:\n  - alpha\n  - beta\n  - gamma\n",
                body: body)));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Width = 20 });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Equal(
            "# A\n\nA summary that needs\ntwo lines.\nAlso known as:\n  alpha, beta, gamma\n\n"
            + "An authored line\nthat is deliberately\nmuch longer than the\nwidth of twenty\ncharacters.",
            text);
    }

    /// <summary>
    ///     Creates a card whose body has links that are much longer once they are written in the command style: card
    ///     <c>a</c> with the command example <c>run</c> and the child <c>a/b</c> with the command example <c>more</c>.
    /// </summary>
    /// <returns>The catalog; its source and tool are named <c>test</c>.</returns>
    private static HelpCatalog LongLinks()
    {
        var a = SourceReading.Card(
            title: "A",
            summary: "Summary.",
            extraFrontMatter: "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: tool run\n"
                + "    description: Runs it.\n",
            body: "Run [[#run]] or read [[a/b]] and then [[a/b#more]] for the details of the settings file.");
        var b = SourceReading.Card(
            title: "B",
            summary: "The child.",
            extraFrontMatter: "examples:\n  - name: more\n    kind: command\n    language: shell\n    content: tool more\n"
                + "    description: More.\n");
        return CatalogBuilding.FromFiles(("a.md", a), ("a/b.md", b));
    }

    /// <summary>
    ///     Proves that a body whose links expand to long commands, which used to overflow the width, is re-flowed within
    ///     the width and that no expanded command is split.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_CommandStyleLongLink_WrapsBodyWithinWidth()
    {
        // Arrange
        var catalog = LongLinks();
        var card = catalog.Find("a")!;
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 40 });
        var formatted = LinkFormatter.FormatBody(context, card);

        // Act
        var text = TextRenderer.RenderCard(context, card);

        // Assert: the expanded body is one line much wider than 40, and the card is re-flowed within 40 columns
        Assert.DoesNotContain('\n', formatted);
        Assert.True(formatted.Length > 40);
        Assert.StartsWith(
            "# A\n\nSummary.\n\n"
            + "Run `test help a --example run` or read\n`test help a b` and then\n`test help a b --example more` for the\n"
            + "details of the settings file.\n\n## Subtopics\n",
            text,
            StringComparison.Ordinal);
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 40, line));
    }

    /// <summary>
    ///     Proves that list items are re-flowed with their markers and aligned continuation lines, while fenced code,
    ///     indented code, and tables are kept as written.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_ListsAndBlocks_AreReflowedOrKept()
    {
        // Arrange
        const string blocks = "```shell\ntool run --a-very-long-option-that-is-not-wrapped\n```\n\n"
            + "    indented code that is longer than thirty characters\n\n"
            + "| Option | Meaning of the option in a long cell |\n| --- | --- |";
        var body = "Intro text that is long enough to be wrapped at thirty.\n\n"
            + "- A bullet item that is long enough to wrap\n  with a continuation line.\n"
            + "1. A numbered item that wraps as well.\n\n"
            + blocks;
        var catalog = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(title: "A", summary: "Summary.", body: body)));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Width = 30 });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Equal(
            "# A\n\nSummary.\n\n"
            + "Intro text that is long enough\nto be wrapped at thirty.\n\n"
            + "- A bullet item that is long\n  enough to wrap with a\n  continuation line.\n"
            + "1. A numbered item that wraps\n   as well.\n\n"
            + blocks,
            text);
    }

    /// <summary>
    ///     Proves that the Markdown format copies the body exactly as the link formatter writes it, whatever the width.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_Markdown_CopiesBodyUnchanged()
    {
        // Arrange
        var catalog = LongLinks();
        var card = catalog.Find("a")!;
        var context = RenderContext.Create(
            catalog,
            new HelpRenderOptions { Format = HelpFormat.Markdown, LinkStyle = HelpLinkStyle.Command, Width = 20 });

        // Act
        var text = TextRenderer.RenderCard(context, card);

        // Assert
        Assert.StartsWith(
            $"# A\n\nSummary.\n\n{LinkFormatter.FormatBody(context, card)}\n\n## Subtopics\n",
            text,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a width of zero copies the body of a text card exactly as the link formatter writes it.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_WidthZero_CopiesBodyUnchanged()
    {
        // Arrange
        var catalog = LongLinks();
        var card = catalog.Find("a")!;
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 0 });

        // Act
        var text = TextRenderer.RenderCard(context, card);

        // Assert
        Assert.StartsWith(
            $"# A\n\nSummary.\n\n{LinkFormatter.FormatBody(context, card)}\n\n## Subtopics\n",
            text,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the command style writes the hint lines only when the card has examples.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_CommandStyle_HintsOnlyWithExamples()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Act
        var withExamples = TextRenderer.RenderCard(context, catalog.Find("a")!);
        var without = TextRenderer.RenderCard(context, catalog.Find("a/b")!);

        // Assert
        Assert.EndsWith(
            "- run: Runs it.\n\nPrint them in full with: test help a --examples\n"
            + "Print one alone with: test help a --example <name>",
            withExamples,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Print", without, StringComparison.Ordinal);
        Assert.Contains("- test help a b\n  The child.", withExamples, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the fence of example content is one backtick longer than the longest run in the content.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_ExampleContentWithBackticks_UsesALongerFence()
    {
        // Arrange: a snippet whose content holds a run of three backticks
        var card = SourceReading.Card(
            title: "A",
            summary: "Summary.",
            extraFrontMatter: "examples:\n  - name: fenced\n    kind: snippet\n    language: markdown\n    file: f.md.txt\n"
                + "    description: Holds a fence.\n");
        var catalog = CatalogBuilding.FromFiles(("a.md", card), ("f.md.txt", "Use ```code``` here"));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { IncludeExampleContent = true });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.EndsWith("### fenced [snippet] f.md.txt\n\nHolds a fence.\n\n````markdown\nUse ```code``` here\n````", text, StringComparison.Ordinal);
        Assert.Equal("```", TextRenderer.CreateFence("plain"));
        Assert.Equal("`````", TextRenderer.CreateFence("a ```` b"));
    }

    /// <summary>
    ///     Proves that rendering has LF line endings, no trailing line feed, no tabs, and no escape characters.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_EveryCardAndFormat_UsesLfOnlyAndNoTrailingNewline()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act / Assert
        foreach (var format in new[] { HelpFormat.Text, HelpFormat.Markdown })
        {
            var context = RenderContext.Create(catalog, new HelpRenderOptions { Format = format, LinkStyle = HelpLinkStyle.Command });
            foreach (var card in catalog.Cards)
            {
                var text = TextRenderer.RenderCard(context, card);
                Assert.DoesNotContain('\r', text);
                Assert.DoesNotContain('\u001b', text);
                Assert.False(text.EndsWith('\n'));
                Assert.DoesNotContain('\t', text);
                Assert.All(text.Split('\n'), line => Assert.Equal(line.TrimEnd(), line));
            }
        }
    }

    /// <summary>
    ///     Proves that the text of an author is copied unchanged, while the lines the renderer generates have no tab and
    ///     no trailing space.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_AuthoredTabsAndTrailingSpaces_AreCopiedAndGeneratedLinesAreClean()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(title: "Authored", body: "One\tTwo  \nThree")));
        var context = RenderContext.Create(catalog, new HelpRenderOptions { Format = HelpFormat.Text });

        // Act
        var lines = TextRenderer.RenderCard(context, catalog.Find("a")!).Split('\n');

        // Assert
        Assert.Contains("One\tTwo  ", lines);
        Assert.All(lines.Where(line => line.StartsWith('#')), line => Assert.Equal(line.TrimEnd(), line));
        Assert.All(lines.Where(line => line.StartsWith('#')), line => Assert.DoesNotContain('\t', line));
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderCard(null!, catalog.Find("a")!));
        Assert.Throws<ArgumentNullException>(() => TextRenderer.RenderCard(context, null!));
    }

    /// <summary>
    ///     Proves that the children of a card are listed under the heading Subtopics.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_Children_ListedUnderSubtopicsHeading()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.Contains("\n## Subtopics\n\n- a/b\n  The child.\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("## Cards", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a related card that is also a child is listed once, under the subtopics, and that the other
    ///     related cards stay in the see-also list.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_SeeAlsoChild_IsNotRepeated()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "A", summary: "Parent.", extraFrontMatter: "see-also:\n  - a/b\n  - c\n")),
            ("a/b.md", SourceReading.Card(title: "B", summary: "The child.")),
            ("c.md", SourceReading.Card(title: "C", summary: "Related.")));
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.EndsWith("## Subtopics\n\n- a/b\n  The child.\n\n## See also\n\n- c\n  Related.", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a card leaves out the line of its aliases when the options turn it off, and keeps it by default.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_AliasesHidden_OmitsAliasLine()
    {
        // Arrange
        var catalog = Tree();
        var hidden = RenderContext.Create(catalog, new HelpRenderOptions { IncludeAliases = false });
        var shown = RenderContext.Create(catalog, null);

        // Act
        var hiddenText = TextRenderer.RenderCard(hidden, catalog.Find("a")!);
        var shownText = TextRenderer.RenderCard(shown, catalog.Find("a")!);

        // Assert
        Assert.StartsWith("# A\n\nThe first card.\nTags: t1, t2\n", hiddenText, StringComparison.Ordinal);
        Assert.Contains("Also known as: alpha, first\n", shownText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the examples list of a card names each example with its file name and description and without
    ///     the kind.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_Examples_ListedWithoutKindLabels()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(
            title: "A",
            extraFrontMatter: "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: tool run\n"
                + "    description: Runs it.\n"
                + "  - name: conf\n    kind: source\n    language: yaml\n    file: conf.yaml\n    content: 'a: 1'\n"
                + "    description: A file.\n")));
        var context = RenderContext.Create(catalog, null);

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);

        // Assert
        Assert.EndsWith("## Examples\n\n- run: Runs it.\n- conf (conf.yaml): A file.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("[command]", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the hint after the examples list wraps at the width without a hanging indent.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_ExamplesHint_HasNoHangingIndent()
    {
        // Arrange
        var catalog = Tree();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 40 });

        // Act
        var text = TextRenderer.RenderCard(context, catalog.Find("a")!);
        var hint = text[text.IndexOf("Print them", StringComparison.Ordinal)..].Split('\n').TakeWhile(line => line.Length > 0).ToList();

        // Assert
        Assert.True(hint.Count > 1);
        Assert.All(hint, line => Assert.False(line.StartsWith(' '), line));
    }

    /// <summary>
    ///     Proves that the examples hints of a card are one line each and that a command that does not fit after its
    ///     label moves to the next line whole, so that it can be copied.
    /// </summary>
    [Fact]
    public void TextRenderer_RenderCard_NarrowExamplesHint_KeepsCommandWhole()
    {
        // Arrange
        var catalog = Tree();
        var wide = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 78 });
        var narrow = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, Width = 30 });

        // Act
        var wideText = TextRenderer.RenderCard(wide, catalog.Find("a")!);
        var narrowText = TextRenderer.RenderCard(narrow, catalog.Find("a")!);

        // Assert
        Assert.EndsWith(
            "\n\nPrint them in full with: test help a --examples\nPrint one alone with: test help a --example <name>",
            wideText,
            StringComparison.Ordinal);
        Assert.EndsWith(
            "\n\nPrint them in full with:\ntest help a --examples\nPrint one alone with:\n"
            + "test help a --example <name>",
            narrowText,
            StringComparison.Ordinal);
    }
}
