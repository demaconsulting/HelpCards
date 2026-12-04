using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     Subsystem tests for Presentation: every rendered text line of every sample card stays within the width.
/// </summary>
public partial class PresentationTests
{
    /// <summary>
    ///     Proves that, at a common and at a narrow width, every text document of every sample card (the card, the
    ///     index, the examples, the card list, and search results) keeps its prose lines within the width; only a
    ///     heading, a table, code, or one word longer than the width may be wider.
    /// </summary>
    /// <param name="width">The width.</param>
    [Theory]
    [InlineData(80)]
    [InlineData(40)]
    public void Presentation_RenderText_EveryFixtureCard_FitsWidth(int width)
    {
        // Arrange: the command style and the hidden tags, as the command-line helper renders
        var options = new HelpRenderOptions
        {
            Width = width,
            LinkStyle = HelpLinkStyle.Command,
            CommandTemplate = "tool help {path}",
            IncludeTags = false,
        };
        var overflows = new List<string>();

        // Act: render every document of every card of every sample catalog
        foreach (var (name, catalog) in WidthAudit.SampleCatalogs())
        {
            var documents = new List<(string What, string Text)>
            {
                ("index", catalog.RenderIndex(options)),
                ("cards", catalog.RenderCardList(catalog.Cards, options)),
                ("search", catalog.RenderSearch("card", catalog.Search("card"), options)),
            };
            foreach (var card in catalog.Cards)
            {
                documents.Add((card.Id, catalog.Render(card, options)));
                documents.Add((card.Id + " examples", catalog.RenderExamples(card, options)));
            }

            var commands = WidthAudit.Commands(catalog, "tool");
            overflows.AddRange(documents.SelectMany(document =>
                WidthAudit.FindOverflows(document.Text, width, commands).Select(line => $"{name} {document.What}: {line}")));
        }

        // Assert: every offending line is listed in the message
        Assert.True(overflows.Count == 0, string.Join('\n', overflows));
    }

    /// <summary>
    ///     Proves that the width audit accepts the lines that cannot be narrower (code, a table row, a heading, a code
    ///     span, a command, and one long word) and reports the others.
    /// </summary>
    [Fact]
    public void Presentation_WidthAudit_Lines_AreClassified()
    {
        // Arrange: each wide line is 30 columns at a width of 20
        const string text =
            "```\n123456789 123456789 123456789\n```\n"
            + "| 123456789 | 123456789 | 12345 |\n"
            + "## 123456789 123456789 12345678\n"
            + "- `1234567 9 1234567 9 1234567`\n"
            + "- tool help aaaaaaaaa bbbbbbbbbb\n"
            + "  123456789012345678901234567890\n"
            + "\n    123456789 123456789 1234567\n"
            + "123456789 123456789 1234567890\n";

        // Act
        var overflows = WidthAudit.FindOverflows(text, 20, ["tool help aaaaaaaaa bbbbbbbbbb"]);

        // Assert: only the last line, a paragraph of three words, could have been wrapped
        Assert.Equal(["[30] 123456789 123456789 1234567890"], overflows);
    }

    /// <summary>
    ///     Proves that the width audit closes a fenced code block only at a fence of the same character that is at
    ///     least as long as the opening one and has nothing after it, as Markdown does.
    /// </summary>
    [Fact]
    public void Presentation_WidthAudit_MismatchedFences_StayInsideTheCodeBlock()
    {
        // Arrange: each wide line is 30 columns at a width of 20; the inner fences are code, the last line is prose
        const string text =
            "````\n~~~\n123456789 123456789 123456789\n```\n123456789 123456789 123456789\n``` text\n"
            + "123456789 123456789 123456789\n````\n"
            + "123456789 123456789 1234567890\n";

        // Act
        var overflows = WidthAudit.FindOverflows(text, 20, []);

        // Assert: only the paragraph after the real closing fence could have been wrapped
        Assert.Equal(["[30] 123456789 123456789 1234567890"], overflows);
    }
}
