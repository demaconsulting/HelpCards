using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     Unit tests for <see cref="LinkFormatter"/>: the three link styles, the command template, card labels, and the
///     callback of the caller.
/// </summary>
public class LinkFormatterTests
{
    /// <summary>
    ///     The card id that contains the links of the tests.
    /// </summary>
    private const string Containing = "guide";

    /// <summary>
    ///     Creates a context over a catalog whose tool is named <c>tool</c>.
    /// </summary>
    /// <param name="options">The options of the call.</param>
    /// <returns>The context.</returns>
    private static RenderContext Context(HelpRenderOptions? options)
    {
        var catalog = CatalogBuilding.Create(
            HelpSource.FromFiles(SourceReading.Files(("a.md", SourceReading.Card())), "lib"),
            builder => builder.ToolName("tool"));
        return RenderContext.Create(catalog, options);
    }

    /// <summary>
    ///     Creates the link to a card.
    /// </summary>
    /// <returns>The link to <c>a/b</c> titled <c>Bee</c>.</returns>
    private static HelpLink CardLink() => new("a/b", null, null, "Bee", null, null);

    /// <summary>
    ///     Creates the link to an example of another card.
    /// </summary>
    /// <returns>The link to the example <c>x</c> of <c>a/b</c>.</returns>
    private static HelpLink ExampleLink() => new("a/b", "x", "a/b", "Bee", null, null);

    /// <summary>
    ///     Creates the short link to an example of the containing card.
    /// </summary>
    /// <returns>The link <c>[[#x]]</c> whose example belongs to the containing card.</returns>
    private static HelpLink LocalLink() => new(null, "x", Containing, "Guide", null, null);

    /// <summary>
    ///     Creates the external link to a card of a source.
    /// </summary>
    /// <returns>The link to <c>s/a/b</c> with the display text <c>the text</c>.</returns>
    private static HelpLink ExternalLink() => new("s/a/b", null, null, "Bee", "the text", "s");

    /// <summary>
    ///     Proves that the plain style names a card, an example, and an external card in words.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_PlainStyle_WritesWords()
    {
        // Arrange
        var context = Context(null);

        // Act / Assert
        Assert.Equal("the card `a/b`", LinkFormatter.FormatLink(context, CardLink(), Containing));
        Assert.Equal("the example `x` of the card `a/b`", LinkFormatter.FormatLink(context, ExampleLink(), Containing));
        Assert.Equal("the card `s/a/b`", LinkFormatter.FormatLink(context, ExternalLink(), Containing));
    }

    /// <summary>
    ///     Proves that the command style writes the command that prints the target.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_CommandStyle_WritesCommands()
    {
        // Arrange
        var context = Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Act / Assert
        Assert.Equal("`tool help a b`", LinkFormatter.FormatLink(context, CardLink(), Containing));
        Assert.Equal("`tool help a b --example x`", LinkFormatter.FormatLink(context, ExampleLink(), Containing));
        Assert.Equal("`tool help s a b`", LinkFormatter.FormatLink(context, ExternalLink(), Containing));
    }

    /// <summary>
    ///     Proves that the Markdown style writes Markdown links, with the display text of an external link.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_MarkdownStyle_WritesMarkdownLinks()
    {
        // Arrange
        var context = Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown });

        // Act / Assert
        Assert.Equal("[Bee](a/b)", LinkFormatter.FormatLink(context, CardLink(), Containing));
        Assert.Equal("[x of Bee](a/b#x)", LinkFormatter.FormatLink(context, ExampleLink(), Containing));
        Assert.Equal("[the text](s/a/b)", LinkFormatter.FormatLink(context, ExternalLink(), Containing));
    }

    /// <summary>
    ///     Proves that the plain style writes the short form for an example of the containing card, which is prose
    ///     about the card being read.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_PlainStyleLocalExample_IsShort()
    {
        // Arrange / Act
        var text = LinkFormatter.FormatLink(Context(null), LocalLink(), Containing);

        // Assert
        Assert.Equal("the example `x`", text);
    }

    /// <summary>
    ///     Proves that the command style writes the full command for an example of the containing card, so the text can
    ///     be run from anywhere.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_CommandStyleLocalExample_WritesFullCommand()
    {
        // Arrange
        var context = Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, CommandTemplate = "{tool} man {path}" });

        // Act
        var text = LinkFormatter.FormatLink(context, LocalLink(), Containing);
        var withTemplate = LinkFormatter.FormatLink(Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command }), LocalLink(), Containing);

        // Assert
        Assert.Equal("`tool man guide --example x`", text);
        Assert.Equal("`tool help guide --example x`", withTemplate);
    }

    /// <summary>
    ///     Proves that the Markdown style writes a link whose target names the card of the example, with the example
    ///     name as text, for an example of the containing card.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_MarkdownStyleLocalExample_NamesTheCard()
    {
        // Arrange
        var context = Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown });

        // Act
        var text = LinkFormatter.FormatLink(context, LocalLink(), Containing);

        // Assert
        Assert.Equal("[x](guide#x)", text);
    }

    /// <summary>
    ///     Proves that a local example of another card than the containing one is written as a full example link.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_LocalExampleOfOtherCard_UsesTheExampleForm()
    {
        // Arrange: the example of the link belongs to a card below the containing card
        var link = new HelpLink(null, "x", "guide/setup", "Setup", null, null);

        // Act / Assert
        Assert.Equal(
            "the example `x` of the card `guide/setup`",
            LinkFormatter.FormatLink(Context(null), link, Containing));
        Assert.Equal(
            "`tool help guide setup --example x`",
            LinkFormatter.FormatLink(Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command }), link, Containing));
        Assert.Equal(
            "[x of Setup](guide/setup#x)",
            LinkFormatter.FormatLink(Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown }), link, Containing));
    }

    /// <summary>
    ///     Proves that a callback replaces every style and receives the link it is asked to write.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLink_Callback_OverridesLinkStyle()
    {
        // Arrange
        var seen = new List<HelpLink>();
        var context = Context(new HelpRenderOptions
        {
            LinkStyle = HelpLinkStyle.Command,
            LinkFormatter = link =>
            {
                seen.Add(link);
                return $"<{link.CardId}>";
            },
        });
        var link = CardLink();

        // Act
        var text = LinkFormatter.FormatLink(context, link, Containing);

        // Assert
        Assert.Equal("<a/b>", text);
        Assert.Same(link, Assert.Single(seen));
    }

    /// <summary>
    ///     Proves that a callback that returns null is written as empty text, for a link and for a label.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLinkAndLabel_CallbackReturnsNull_WritesEmptyText()
    {
        // Arrange
        var context = Context(new HelpRenderOptions { LinkFormatter = _ => null! });

        // Act
        var link = LinkFormatter.FormatLink(context, CardLink(), Containing);
        var label = LinkFormatter.FormatLabel(context, "a/b", "Bee", "lib");

        // Assert
        Assert.Equal(string.Empty, link);
        Assert.Equal(string.Empty, label);
    }

    /// <summary>
    ///     Proves that the command template is filled in with the tool and the path with spaces for slashes.
    /// </summary>
    [Fact]
    public void LinkFormatter_Command_Template_ReplacesToolAndPath()
    {
        // Arrange
        var defaultContext = Context(null);
        var custom = Context(new HelpRenderOptions { CommandTemplate = "{tool} --man {path} --plain" });

        // Act / Assert
        Assert.Equal("tool help a b c", LinkFormatter.Command(defaultContext, "a/b/c"));
        Assert.Equal("tool --man a b --plain", LinkFormatter.Command(custom, "a/b"));
    }

    /// <summary>
    ///     Proves that card labels are the id, the command, a Markdown link, or what the callback writes.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatLabel_EveryStyleAndCallback_WritesTheLabel()
    {
        // Arrange
        HelpLink? seen = null;
        var callback = Context(new HelpRenderOptions
        {
            LinkFormatter = link =>
            {
                seen = link;
                return "custom";
            },
        });

        // Act / Assert
        Assert.Equal("a/b", LinkFormatter.FormatLabel(Context(null), "a/b", "Bee", "s"));
        Assert.Equal(
            "tool help a b",
            LinkFormatter.FormatLabel(Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command }), "a/b", "Bee", "s"));
        Assert.Equal(
            "[Bee](a/b)",
            LinkFormatter.FormatLabel(Context(new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown }), "a/b", "Bee", "s"));
        Assert.Equal("custom", LinkFormatter.FormatLabel(callback, "a/b", "Bee", "s"));
        Assert.Equal(("a/b", "Bee", "s"), (seen!.CardId, seen.Title, seen.SourceName));
    }

    /// <summary>
    ///     Writes the <c>examples</c> front matter of one command example named <c>run</c>.
    /// </summary>
    private const string RunExample =
        "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: tool run\n    description: Run.\n";

    /// <summary>
    ///     Formats the body of a card <c>a</c> in a catalog of the tool <c>tool</c> that also has the card <c>x</c>
    ///     titled <c>X</c>; both cards have the example <c>run</c>.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="options">The options of the call, or <see langword="null"/> for the plain style.</param>
    /// <returns>The formatted body.</returns>
    private static string Body(string body, HelpRenderOptions? options = null)
    {
        var catalog = CatalogBuilding.Create(
            HelpSource.FromFiles(
                SourceReading.Files(
                    ("a.md", SourceReading.Card(title: "A", summary: "A card.", extraFrontMatter: RunExample, body: body)),
                    ("x.md", SourceReading.Card(title: "X", summary: "X card.", extraFrontMatter: RunExample))),
                "lib"),
            builder => builder.ToolName("tool"));
        return LinkFormatter.FormatBody(RenderContext.Create(catalog, options), catalog.Find("a")!);
    }

    /// <summary>
    ///     Formats the body of a card <c>a</c> in the plain style.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <returns>The formatted body.</returns>
    private static string PlainBody(string body) => Body(body);

    /// <summary>
    ///     Proves that a plain link that starts a sentence is written with a capital letter: at the start of the body,
    ///     after the end of a sentence, after a blank line, and after a list, heading, or quote marker.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="expected">The formatted body.</param>
    [Theory]
    [InlineData("[[x]] explains it.", "The card `x` explains it.")]
    [InlineData("Read this. [[x]] explains it.", "Read this. The card `x` explains it.")]
    [InlineData("Is it here?\n[[x]] is.", "Is it here?\nThe card `x` is.")]
    [InlineData("Intro\n\n[[x]] explains it.", "Intro\n\nThe card `x` explains it.")]
    [InlineData("Intro.\n\n- [[x]] explains it.", "Intro.\n\n- The card `x` explains it.")]
    [InlineData("Intro.\n\n## [[x]]", "Intro.\n\n## The card `x`")]
    [InlineData("Intro.\n\n> [[x]] says so.", "Intro.\n\n> The card `x` says so.")]
    public void LinkFormatter_FormatBody_PlainLinkAtSentenceStart_IsCapitalized(string body, string expected)
    {
        // Act
        var formatted = PlainBody(body);

        // Assert
        Assert.Equal(expected, formatted);
    }

    /// <summary>
    ///     Proves that a plain link inside a sentence stays in lower case, also at the start of a line that continues a
    ///     sentence of the line before it.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="expected">The formatted body.</param>
    [Theory]
    [InlineData("See [[x]] for more.", "See the card `x` for more.")]
    [InlineData("A line without punctuation\n[[x]] continues.", "A line without punctuation\nthe card `x` continues.")]
    [InlineData("Note: [[x]].", "Note: the card `x`.")]
    [InlineData("Use one, e.g. [[x]].", "Use one, e.g. the card `x`.")]
    [InlineData("That is, i.e. [[x]].", "That is, i.e. the card `x`.")]
    public void LinkFormatter_FormatBody_PlainLinkMidSentence_StaysLowerCase(string body, string expected)
    {
        // Act
        var formatted = PlainBody(body);

        // Assert
        Assert.Equal(expected, formatted);
        Assert.DoesNotContain("The card", formatted, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a command link that starts a sentence is written as a capitalized phrase that names the target,
    ///     followed by the command in parentheses, for a card link and for an example link.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="expected">The formatted body.</param>
    [Theory]
    [InlineData("[[x]] explains it.", "The card `x` (`tool help x`) explains it.")]
    [InlineData("Read this. [[x#run]] runs it.", "Read this. The example `run` (`tool help x --example run`) runs it.")]
    [InlineData("Intro\n\n- [[x]] explains it.", "Intro\n\n- The card `x` (`tool help x`) explains it.")]
    [InlineData("Is it?\n[[#run]] is.", "Is it?\nThe example `run` (`tool help a --example run`) is.")]
    public void LinkFormatter_FormatBody_CommandLinkAtSentenceStart_StartsWithCapital(string body, string expected)
    {
        // Act
        var formatted = Body(body, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Assert
        Assert.Equal(expected, formatted);
    }

    /// <summary>
    ///     Proves that a command link inside a sentence is the bare command, also at the start of a line that continues
    ///     a sentence of the line before it.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="expected">The formatted body.</param>
    [Theory]
    [InlineData("See [[x]] for more.", "See `tool help x` for more.")]
    [InlineData("A line\n[[x]] continues.", "A line\n`tool help x` continues.")]
    public void LinkFormatter_FormatBody_CommandLinkMidSentence_IsTheCommand(string body, string expected)
    {
        // Act
        var formatted = Body(body, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Assert
        Assert.Equal(expected, formatted);
        Assert.DoesNotContain("(`", formatted, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a Markdown link to an example that starts a sentence is preceded by <c>The example</c>, while a
    ///     card link, which shows the title, and a link inside a sentence are written as they are.
    /// </summary>
    /// <param name="body">The body of the card.</param>
    /// <param name="expected">The formatted body.</param>
    [Theory]
    [InlineData("[[x#run]] runs it.", "The example [run of X](x#run) runs it.")]
    [InlineData("[[#run]] runs it.", "The example [run](a#run) runs it.")]
    [InlineData("[[x]] explains it.", "[X](x) explains it.")]
    [InlineData("See [[x#run]].", "See [run of X](x#run).")]
    public void LinkFormatter_FormatBody_MarkdownExampleLinkAtSentenceStart_IsNamed(string body, string expected)
    {
        // Act
        var formatted = Body(body, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown });

        // Assert
        Assert.Equal(expected, formatted);
    }

    /// <summary>
    ///     Proves that the text of the link callback is written as it is, also at the start of a sentence.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatBody_CallbackAtSentenceStart_IsWrittenAsItIs()
    {
        // Arrange
        var options = new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command, LinkFormatter = link => $"see {link.CardId}" };

        // Act
        var formatted = Body("[[x]] explains it. Read this. [[x]] too.", options);

        // Assert
        Assert.Equal("see x explains it. Read this. see x too.", formatted);
    }

    /// <summary>
    ///     Proves that the body of the simple card is written in the command style from its parsed pieces.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatBody_CommandStyle_ReplacesEveryVisibleLink()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });

        // Act
        var body = LinkFormatter.FormatBody(context, catalog.Find("guide")!);

        // Assert: local example, example link, external card, and absent external text
        Assert.Contains("Start with `simple help guide setup` and then read `simple help guide usage`.", body, StringComparison.Ordinal);
        Assert.Contains("Run it with `simple help guide --example run` or see `simple help guide --example settings` for", body, StringComparison.Ordinal);
        Assert.Contains("`simple help reference limits`", body, StringComparison.Ordinal);
        Assert.Contains("the thing", body, StringComparison.Ordinal);
        Assert.DoesNotContain("[[other", body, StringComparison.Ordinal);
        Assert.Contains("`[[x]]`", body, StringComparison.Ordinal);
        Assert.DoesNotContain("[[guide", body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the plain style of the formatter equals the body that the card writes for itself.
    /// </summary>
    [Fact]
    public void LinkFormatter_FormatBody_PlainStyle_EqualsCardBody()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var context = RenderContext.Create(catalog, null);

        // Act / Assert: every card of the fixture, so every kind of link is covered
        foreach (var card in catalog.Cards)
        {
            Assert.Equal(card.Body, LinkFormatter.FormatBody(context, card));
        }
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void LinkFormatter_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var context = Context(null);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => LinkFormatter.FormatBody(null!, null!));
        Assert.Throws<ArgumentNullException>(() => LinkFormatter.FormatBody(context, null!));
        Assert.Throws<ArgumentNullException>(() => LinkFormatter.FormatLink(context, null!, Containing));
        Assert.Throws<ArgumentNullException>(() => LinkFormatter.FormatLabel(null!, "a", "A", "s"));
        Assert.Throws<ArgumentNullException>(() => LinkFormatter.Command(context, null!));
    }
}
