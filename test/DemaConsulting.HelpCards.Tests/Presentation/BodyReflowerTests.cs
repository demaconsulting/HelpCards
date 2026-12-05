using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     Unit tests for <see cref="BodyReflower"/>: paragraphs and list items are re-filled at the width, code spans are
///     never split, and code, tables, headings, quotes, rules, hard breaks, and blank lines are kept.
/// </summary>
/// <remarks>
///     The reflower is a pure function from a formatted body and a width to a body, so every test passes a string in
///     and compares the string that comes out. Nothing is mocked.
/// </remarks>
public class BodyReflowerTests
{
    /// <summary>
    ///     Proves that a long paragraph is broken between words so that no line is longer than the width.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_LongParagraph_WrapsWithinWidth()
    {
        // Arrange
        const string body = "one two three four five six seven eight nine ten eleven twelve";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal("one two three four\nfive six seven eight\nnine ten eleven\ntwelve", result);
        Assert.All(result.Split('\n'), line => Assert.True(line.Length <= 20, line));
    }

    /// <summary>
    ///     Proves that short lines wrapped by hand are joined up to the width and that a paragraph keeps its indent.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_ShortLines_AreJoinedUpToTheWidth()
    {
        // Arrange
        const string body = "Short\nlines are\njoined.\n\n  An indented\n  paragraph.";

        // Act
        var result = BodyReflower.Reflow(body, 40);

        // Assert
        Assert.Equal("Short lines are joined.\n\n  An indented paragraph.", result);
    }

    /// <summary>
    ///     Proves that re-flowing a re-flowed body at the same width gives the same body when no wrapped line starts
    ///     with a word that reads as a list marker.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_ReflowedBodyWithoutWrappedMarkers_IsUnchangedByASecondReflow()
    {
        // Arrange
        const string body = "A paragraph with `a code span` and words that wrap over several lines.\n\n"
            + "- An item whose text is long enough to wrap\n  onto a second line.\n"
            + "1. A numbered item that also wraps around.";
        var once = BodyReflower.Reflow(body, 30);

        // Act
        var twice = BodyReflower.Reflow(once, 30);

        // Assert
        Assert.NotEqual(body, once);
        Assert.Equal(once, twice);
    }

    /// <summary>
    ///     Proves that bullet items keep their markers and task boxes and that their continuation lines are aligned
    ///     under the item text.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_BulletList_KeepsMarkersAndAlignsContinuation()
    {
        // Arrange
        const string body = "- alpha beta gamma delta\n* one\n  two three four five\n+ x\n- [x] done task with words";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(
            "- alpha beta gamma\n  delta\n* one two three four\n  five\n+ x\n- [x] done task with\n      words",
            result);
    }

    /// <summary>
    ///     Proves that numbered items keep their numbers and delimiters, that the next number of an open list starts
    ///     the next item, and that continuation lines are aligned under the item text, three or four columns in.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_NumberedList_KeepsMarkersAndAlignsContinuation()
    {
        // Arrange
        const string body = "1. first item text that wraps\n\n2) second\n   item\n10) tenth item that wraps too";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(
            "1. first item text\n   that wraps\n\n2) second item\n10) tenth item that\n    wraps too",
            result);
    }

    /// <summary>
    ///     Proves that a line inside a paragraph, or indented to the text of a list item, that starts with a number
    ///     other than 1, such as a year, or with a marker and no text, is text of that block and does not start a list
    ///     item.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_MarkerThatCannotInterruptAParagraph_ContinuesTheBlock()
    {
        // Arrange
        const string year = "It was released in\n2024. The tool then grew a lot and was\nused widely.";
        const string yearInItem = "- released in\n  2024. The tool grew";
        const string loneBullet = "Some text\n*\nmore";

        // Act
        var yearResult = BodyReflower.Reflow(year, 40);
        var yearInItemResult = BodyReflower.Reflow(yearInItem, 40);
        var loneBulletResult = BodyReflower.Reflow(loneBullet, 40);

        // Assert
        Assert.Equal("It was released in 2024. The tool then\ngrew a lot and was used widely.", yearResult);
        Assert.Equal("- released in 2024. The tool grew", yearInItemResult);
        Assert.Equal("Some text * more", loneBulletResult);
    }

    /// <summary>
    ///     Proves that a list marker of another kind directly below a list item, or below a lazy line of it, at the
    ///     level of that item or of an outer item, starts a new list, as in Markdown, even when it is a number other
    ///     than 1.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_DifferentListKindAfterItem_StartsNewList()
    {
        // Arrange
        const string bulletThenNumber = "- a\n2. b";
        const string delimiterChange = "1. a\n2) b";
        const string bulletChange = "* a\n- b";
        const string unindentedYear = "- released in\n2024. The tool grew";
        const string outerLevel = "- a\n  - b\n  2. c";
        const string lazyLineYear = "- a\nb\n2024. x";

        // Act
        var bulletThenNumberResult = BodyReflower.Reflow(bulletThenNumber, 40);
        var delimiterChangeResult = BodyReflower.Reflow(delimiterChange, 40);
        var bulletChangeResult = BodyReflower.Reflow(bulletChange, 40);
        var unindentedYearResult = BodyReflower.Reflow(unindentedYear, 40);
        var outerLevelResult = BodyReflower.Reflow(outerLevel, 40);
        var lazyLineYearResult = BodyReflower.Reflow(lazyLineYear, 40);

        // Assert
        Assert.Equal(bulletThenNumber, bulletThenNumberResult);
        Assert.Equal(delimiterChange, delimiterChangeResult);
        Assert.Equal(bulletChange, bulletChangeResult);
        Assert.Equal(unindentedYear, unindentedYearResult);
        Assert.Equal(outerLevel, outerLevelResult);
        Assert.Equal("- a b\n2024. x", lazyLineYearResult);
    }

    /// <summary>
    ///     Proves that the next number of an open numbered list, at the top level and inside a nested list, starts its
    ///     own item without a blank line before it.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_SiblingNumberedItems_StartTheirOwnItems()
    {
        // Arrange
        const string body = "1. first item\n2. second item\n   - nested bullet\n     1. deep one\n     2. deep two\n"
            + "3. third item";

        // Act
        var result = BodyReflower.Reflow(body, 40);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that nested items and a paragraph inside an item keep the indent of their own level.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_NestedList_KeepsTheIndentOfEachLevel()
    {
        // Arrange
        const string body = "- parent item with words\n  - child item with more words\n    still child\n\n"
            + "  A paragraph in the parent item.\n- next";

        // Act
        var result = BodyReflower.Reflow(body, 24);

        // Assert
        Assert.Equal(
            "- parent item with words\n  - child item with more\n    words still child\n\n"
            + "  A paragraph in the\n  parent item.\n- next",
            result);
    }

    /// <summary>
    ///     Proves that an inline code span that fits a line, such as an expanded command, moves to the next line as a
    ///     whole, also when it uses a longer backtick run or crosses a line break of the source.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_CodeSpanThatFitsALine_MovesWhole()
    {
        // Arrange
        const string command = "Run `tool help a --example run` now and ``a `b` c`` too.";
        const string across = "A span `across\nlines` stays whole.";

        // Act
        var commandResult = BodyReflower.Reflow(command, 30);
        var acrossResult = BodyReflower.Reflow(across, 30);

        // Assert
        Assert.Equal("Run\n`tool help a --example run`\nnow and ``a `b` c`` too.", commandResult);
        Assert.Equal("A span `across lines` stays\nwhole.", acrossResult);
    }

    /// <summary>
    ///     Proves that a code span with spaces that is longer than a whole line is broken at its single spaces, with the
    ///     backticks on the first and the last piece, while a run of two spaces inside it is not a break point.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_CodeSpanLongerThanALine_BreaksAtSpaces()
    {
        // Arrange
        const string body = "Use `tool help guide --example settings` here.";
        const string doubleSpace = "See `a  b c d e f g h i j k l m n o p` now.";

        // Act
        var result = BodyReflower.Reflow(body, 20);
        var spaced = BodyReflower.Reflow(doubleSpace, 20);

        // Assert
        Assert.Equal("Use `tool help guide\n--example settings`\nhere.", result);
        Assert.Equal("See `a  b c d e f g\nh i j k l m n o p`\nnow.", spaced);
    }

    /// <summary>
    ///     Proves that a code span without a space that is longer than the width stands on a line of its own and is not
    ///     split, because breaking inside a token would change it.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_CodeSpanWithoutSpaces_StaysWhole()
    {
        // Arrange
        const string body = "Use `tool-help-guide-example-settings` here.";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal("Use\n`tool-help-guide-example-settings`\nhere.", result);
    }

    /// <summary>
    ///     Proves that a code span broken at its spaces reads as the same span when the body is re-flowed again, so a
    ///     second re-flow at the same width gives the same body.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_BrokenCodeSpan_IsStableWhenReflowedAgain()
    {
        // Arrange
        const string body = "- Item with `a very long command with many words that never fits` in it.";
        var first = BodyReflower.Reflow(body, 24);

        // Act
        var second = BodyReflower.Reflow(first, 24);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal("- Item with `a very long\n  command with many\n  words that never fits`\n  in it.", first);
    }

    /// <summary>
    ///     Proves that backtick and tilde fences, a fence inside a list item, and an unclosed fence are copied unchanged,
    ///     even when their lines are longer than the width or look like list items.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_FencedCodeBlock_IsCopiedUnchanged()
    {
        // Arrange
        const string body = "Text before.\n"
            + "```shell\na very long line of code that is much longer than twenty\n- not an item\n```\n"
            + "~~~\ntilde fence line that is long enough to wrap\n~~~\n"
            + "- item\n  ```\n  indented fence in an item that is long\n  ```\n\n"
            + "````\nunclosed fence line that runs on and on";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that an indented code block is copied unchanged, even when its lines are longer than the width.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_IndentedCodeBlock_IsCopiedUnchanged()
    {
        // Arrange
        const string body = "Paragraph.\n\n    indented code line that is longer than twenty\n    second code line\n\nAfter.";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that an indented code block inside a list item is copied unchanged, while a paragraph of the item is
    ///     re-filled at the indent of the item.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_IndentedCodeInListItem_IsCopiedUnchanged()
    {
        // Arrange
        const string body = "- an item with words\n\n      indented code inside the item that is long\n\n"
            + "  A paragraph in the item.";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(
            "- an item with words\n\n      indented code inside the item that is long\n\n  A paragraph in the\n  item.",
            result);
    }

    /// <summary>
    ///     Proves that a line indented four or more spaces directly below a paragraph line continues the paragraph and
    ///     is not read as code.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_LazyIndentedLine_ContinuesTheParagraph()
    {
        // Arrange
        const string body = "A paragraph that\n    continues here with an indented line.";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal("A paragraph that\ncontinues here with\nan indented line.", result);
    }

    /// <summary>
    ///     Proves that pipe tables, with or without a leading pipe and directly after a paragraph line, are copied
    ///     unchanged, even when their rows are longer than the width.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_PipeTable_IsCopiedUnchanged()
    {
        // Arrange
        const string body = "| Name | Description |\n| --- | --- |\n| a | a row that is much longer than the width |\n\n"
            + "Name | Value\n--- | ---\nx | a second table without a leading pipe that is long\n\n"
            + "A paragraph line\n| h1 | h2 |\n|----|:--:|\n| 1 | a cell that is longer than twenty |";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that headings longer than the width and runs of blank lines, including white-space-only lines, are
    ///     copied unchanged.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_HeadingsAndBlankLines_AreCopiedUnchanged()
    {
        // Arrange
        const string body = "## A heading that is much longer than the width\n\n\n   \nText.\n### Another long heading right after text";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that block quotes, thematic breaks, and setext headings are copied unchanged.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_QuotesRulesAndSetextHeadings_AreCopiedUnchanged()
    {
        // Arrange
        const string body = "> A quoted line that is much longer than the width\n> second\n\n---\n***\n- - -\n\n"
            + "A setext title that is longer than twenty\n=====\n\nSecond title\n---";

        // Act
        var result = BodyReflower.Reflow(body, 20);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that the underline of a setext heading is recognized when it is indented up to three spaces, and that
    ///     an underline indented four or more spaces is text of the paragraph above it.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_IndentedUnderline_IsSetextUpToThreeSpaces()
    {
        // Arrange
        const string threeSpaces = "Title\n   ===";
        const string fourSpaces = "Title\n    ===";

        // Act
        var threeSpacesResult = BodyReflower.Reflow(threeSpaces, 40);
        var fourSpacesResult = BodyReflower.Reflow(fourSpaces, 40);

        // Assert
        Assert.Equal(threeSpaces, threeSpacesResult);
        Assert.Equal("Title ===", fourSpacesResult);
    }

    /// <summary>
    ///     Proves that an underline of <c>=</c> or of one or two <c>-</c> below the text of a list item is text of the
    ///     item, and that three <c>-</c> there are copied as a thematic break.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_UnderlineBelowListItemText_IsTextOfTheItem()
    {
        // Arrange
        const string equalsUnderline = "- a\n  ===";
        const string dashesUnderline = "- a\n  --";
        const string thematicBreak = "- a\n  ---";

        // Act
        var equalsUnderlineResult = BodyReflower.Reflow(equalsUnderline, 40);
        var dashesUnderlineResult = BodyReflower.Reflow(dashesUnderline, 40);
        var thematicBreakResult = BodyReflower.Reflow(thematicBreak, 40);

        // Assert
        Assert.Equal("- a ===", equalsUnderlineResult);
        Assert.Equal("- a --", dashesUnderlineResult);
        Assert.Equal(thematicBreak, thematicBreakResult);
    }

    /// <summary>
    ///     Proves that an underline indented four or more spaces from the margin, below a paragraph of a list item, is
    ///     text of that paragraph, or is copied as a thematic break when it is three or more <c>-</c>.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_UnderlineBelowParagraphOfItemIndentedFour_IsTextOrThematicBreak()
    {
        // Arrange
        const string equalsUnderline = "1.  a\n\n    T\n    ===";
        const string thematicBreak = "1.  a\n\n    T\n    ---";

        // Act
        var equalsUnderlineResult = BodyReflower.Reflow(equalsUnderline, 40);
        var thematicBreakResult = BodyReflower.Reflow(thematicBreak, 40);

        // Assert
        Assert.Equal("1.  a\n\n    T ===", equalsUnderlineResult);
        Assert.Equal(thematicBreak, thematicBreakResult);
    }

    /// <summary>
    ///     Proves that a line with a tab in its indent, or a tab after its marker, below an open block is read as text
    ///     of that block, so no text is lost or reordered.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_TabInIndentOrAfterMarker_IsTextOfOpenBlock()
    {
        // Arrange
        const string tabIndent = "Some text\n\tmore text";
        const string tabAfterMarker = "- a\n-\tb";

        // Act
        var tabIndentResult = BodyReflower.Reflow(tabIndent, 40);
        var tabAfterMarkerResult = BodyReflower.Reflow(tabAfterMarker, 40);

        // Assert
        Assert.Equal("Some text more text", tabIndentResult);
        Assert.Equal("- a -\tb", tabAfterMarkerResult);
    }

    /// <summary>
    ///     Proves that a list marker to the left of the text of an item but four or more columns from the margin, which
    ///     Markdown reads as text, keeps its line, so a wrong guess only keeps a line break.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_DeepMarkerBelowItem_KeepsItsLine()
    {
        // Arrange
        const string body = "-    a\n    2. b";

        // Act
        var result = BodyReflower.Reflow(body, 40);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that a line that ends with two spaces or a backslash keeps its break and its marker.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_HardLineBreaks_AreKept()
    {
        // Arrange
        const string body = "First line ends with two spaces  \nsecond line ends with a backslash\\\nthird line\nand fourth.";

        // Act
        var result = BodyReflower.Reflow(body, 40);

        // Assert
        Assert.Equal(
            "First line ends with two spaces  \nsecond line ends with a backslash\\\nthird line and fourth.",
            result);
    }

    /// <summary>
    ///     Proves that a width of zero returns the body unchanged.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_WidthZero_ReturnsTheBodyUnchanged()
    {
        // Arrange
        const string body = "A line that is much longer than any width we would choose for wrapping.\nshort\nlines";

        // Act
        var result = BodyReflower.Reflow(body, 0);

        // Assert
        Assert.Equal(body, result);
    }

    /// <summary>
    ///     Proves that a null body and a negative width are rejected.
    /// </summary>
    [Fact]
    public void BodyReflower_Reflow_InvalidArguments_Throw()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => BodyReflower.Reflow(null!, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => BodyReflower.Reflow("text", -1));
    }
}
