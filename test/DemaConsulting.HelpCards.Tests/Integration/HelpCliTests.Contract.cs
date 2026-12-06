using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Integration;

/// <summary>
///     Unit tests for the contract settings of <see cref="HelpCliOptions"/>: the defaults, the checks of the exit
///     codes that a tool with a JSON contract of its own sets, and what happens when its callbacks fail.
/// </summary>
public partial class HelpCliTests
{
    /// <summary>
    ///     A label of 44 characters, longer than a narrow width, for the hint format tests.
    /// </summary>
    private const string LongHintLabel = "A hint from the tool that has a long label: ";

#if NET
    /// <summary>
    ///     Proves that an exception of the error body callback of the tool is not caught: it propagates out of
    ///     <see cref="HelpCli.Run"/> and <see cref="HelpCli.TryRun"/> and nothing is written.
    /// </summary>
    [Fact]
    public void HelpCli_Run_JsonErrorThrows_PropagatesTheException()
    {
        // Arrange
        var harness = new CliHarness(
            CatalogBuilding.Simple(),
            jsonError: (_, _) => throw new InvalidOperationException("The tool failed."));

        // Act / Assert
        var exception = Assert.Throws<InvalidOperationException>(() => harness.Cli.Run(["qqqqqqqq", "--json"]));
        Assert.Equal("The tool failed.", exception.Message);
        Assert.Throws<InvalidOperationException>(() => harness.Cli.TryRun(["help", "qqqqqqqq", "--json"], out _));
        Assert.Empty(harness.Output.ToString());
    }
#endif

#if NET
    /// <summary>
    ///     Proves that an exception of the envelope callback of the tool propagates, for a document and for an error,
    ///     and that an envelope that returns null gives an argument exception.
    /// </summary>
    [Fact]
    public void HelpCli_Run_JsonEnvelopeThrowsOrReturnsNull_Propagates()
    {
        // Arrange
        var throwing = new CliHarness(
            CatalogBuilding.Simple(),
            jsonEnvelope: (_, _) => throw new InvalidOperationException("The envelope failed."));
        var returningNull = new CliHarness(CatalogBuilding.Simple(), jsonEnvelope: (_, _) => null!);

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => throwing.Cli.Run(["guide", "--json"]));
        Assert.Throws<InvalidOperationException>(() => throwing.Cli.Run(["qqqqqqqq", "--json"]));
        Assert.Throws<ArgumentException>(() => returningNull.Cli.Run(["guide", "--json"]));
        Assert.Throws<ArgumentException>(() => returningNull.Cli.Run(["qqqqqqqq", "--json"]));
    }
#endif

    /// <summary>
    ///     Proves that the hint of an error, formatted after a label, keeps every line within the width of the request:
    ///     the first sentence after the label, the later sentences under it, and the continuations of a long sentence
    ///     two spaces deeper; that a width of 0 wraps nothing; that no hint gives null; and that a null label throws.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LabelAndWidth_KeepsEveryLineWithinTheWidth()
    {
        // Arrange: capture the error of an example that does not exist, in text at width 80 and in Markdown
        HelpCliError? text = null;
        HelpCliError? markdown = null;
        HelpCliError? catalogError = null;
        var harness = new CliHarness(CatalogBuilding.LongExampleNames(), textError: error =>
        {
            text = error;
            return string.Empty;
        });
        var markdownHarness = new CliHarness(CatalogBuilding.LongExampleNames(), textError: error =>
        {
            markdown = error;
            return string.Empty;
        });
        var noCatalog = new CliHarness(factory: _ => null!, textError: error =>
        {
            catalogError = error;
            return string.Empty;
        });
        harness.Run("gallery", "--example", "missing", "--width", "80");
        markdownHarness.Run("gallery", "--example", "missing", "--format", "markdown");
        noCatalog.Run("guide");

        // Act
        var labeled = text!.FormatHint("Hint: ")!.Split('\n');
        var unwrapped = markdown!.FormatHint("Hint: ")!.Split('\n');
        var plain = text.FormatHint(string.Empty)!.Split('\n');

        // Assert: within 80 columns, sentences at column 6, continuations at column 8
        Assert.Equal(80, text.Width);
        Assert.All(labeled, line => Assert.True(line.Length <= 80, line));
        Assert.StartsWith("Hint: Examples: render-a-diagram", labeled[0], StringComparison.Ordinal);
        Assert.StartsWith("        render-a-diagram", labeled[1], StringComparison.Ordinal);
        Assert.StartsWith("      List the examples of 'gallery'", labeled[^1], StringComparison.Ordinal);
        Assert.All(plain, line => Assert.True(line.Length <= 80, line));
        Assert.StartsWith("  render-a-diagram", plain[1], StringComparison.Ordinal);

        // Assert: Markdown is not wrapped, one labeled or indented line per sentence
        Assert.Equal(0, markdown.Width);
        Assert.Equal(2, unwrapped.Length);
        Assert.StartsWith("Hint: Examples: ", unwrapped[0], StringComparison.Ordinal);
        Assert.StartsWith("      List the examples", unwrapped[1], StringComparison.Ordinal);

        // Assert: an error without a hint gives null, and the label is required
        Assert.Equal(("catalog-error", null), (catalogError!.Code, catalogError.Hint));
        Assert.Null(catalogError.FormatHint("Hint: "));
        Assert.Throws<ArgumentNullException>(() => text.FormatHint(null!));
    }

    /// <summary>
    ///     Proves that a label longer than the width stands on lines of its own, wrapped at the width, and that the hint
    ///     follows below it in the layout of the default text, so that no line is wider than the width.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LabelLongerThanTheWidth_WrapsTheLabelAndPutsTheHintBelowIt()
    {
        // Arrange
        var error = CreateHintError(20);

        // Act
        var lines = error.FormatHint(LongHintLabel)!.Split('\n');

        // Assert
        Assert.Equal(
            [
                "A hint from the tool",
                "that has a long",
                "label:",
                "Did you mean 'tool",
                "  help guide'?",
                "Topics: guide,",
                "  reference.",
            ],
            lines);
        Assert.All(lines, line => Assert.True(line.Length <= 20, line));
    }

    /// <summary>
    ///     Proves that a label without spaces that is longer than the width stands alone on its first line, as the one
    ///     word that does not fit, and that every line of the hint below it fits the width.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LabelWithoutSpacesLongerThanTheWidth_StandsAloneAndTheHintFits()
    {
        // Arrange
        var error = CreateHintError(20);
        var label = new string('x', 30) + ": ";

        // Act
        var lines = error.FormatHint(label)!.Split('\n');

        // Assert
        Assert.Equal(new string('x', 30) + ":", lines[0]);
        Assert.Equal("Did you mean 'tool", lines[1]);
        Assert.All(lines.Skip(1), line => Assert.True(line.Length <= 20, line));
    }

    /// <summary>
    ///     Proves the threshold of the stacked layout: at width 40 a label of 18 characters keeps the aligned layout and a
    ///     label of 19 characters stands on its own line above the hint, and at width 20 a label as long as the width
    ///     stands on its own line as it is, without its trailing space.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LabelLeavingTooLittleRoom_StacksFromTheThreshold()
    {
        // Arrange
        var wide = CreateHintError(40);
        var narrow = CreateHintError(20);
        var widthLabel = new string('h', 18) + ": ";

        // Act
        var aligned = wide.FormatHint("Hint for my tool: ");
        var stacked = wide.FormatHint("Hint for the tool: ");
        var atWidth = narrow.FormatHint(widthLabel);

        // Assert
        Assert.Equal(
            "Hint for my tool: Did you mean 'tool\n" +
            "                    help guide'?\n" +
            "                  Topics: guide,\n" +
            "                    reference.",
            aligned);
        Assert.Equal("Hint for the tool:\nDid you mean 'tool help guide'?\nTopics: guide, reference.", stacked);
        Assert.Equal(
            new string('h', 18) + ":\nDid you mean 'tool\n  help guide'?\nTopics: guide,\n  reference.",
            atWidth);
    }

    /// <summary>
    ///     Proves that a long label keeps the aligned layout at a width of 0, which wraps nothing, and that an empty hint
    ///     gives an empty text whatever the label, so a label is never written alone.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LongLabelAtWidthZeroOrEmptyHint_KeepsItsLayout()
    {
        // Arrange
        var unwrapped = CreateHintError(0);
        var empty = CreateHintError(20, string.Empty);

        // Act
        var lines = unwrapped.FormatHint(LongHintLabel)!.Split('\n');
        var nothing = empty.FormatHint(LongHintLabel);

        // Assert
        Assert.Equal(
            [LongHintLabel + "Did you mean 'tool help guide'?", new string(' ', LongHintLabel.Length) + "Topics: guide, reference."],
            lines);
        Assert.Equal(string.Empty, nothing);
    }

    /// <summary>
    ///     Proves that a first word that is not longer than the width, but does not fit after the label, puts the label
    ///     on a line of its own, so the word starts at column 0 and no line is wider than the width.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_FirstWordTooWideAfterTheLabel_StacksTheLabel()
    {
        // Arrange: at width 20, "Hint: " leaves 14 columns for an 18-character word
        var word = new string('w', 18);
        var error = CreateHintError(20, word + " fits.");

        // Act
        var hint = error.FormatHint("Hint: ");

        // Assert
        Assert.Equal("Hint:\n" + word + "\n  fits.", hint);
        Assert.All(hint!.Split('\n'), line => Assert.True(line.Length <= 20, line));
    }

    /// <summary>
    ///     Proves that the first word of a later sentence that does not fit after the indent of the label, and a later
    ///     word of a sentence that does not fit after the continuation indent, put the label on a line of its own, so
    ///     that no line is wider than the width.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LaterWordTooWideAfterTheIndent_StacksTheLabel()
    {
        // Arrange: at width 20, "Hint: " leaves 14 columns for a later sentence and 12 for a continuation, and the default layout 18
        var sentenceWord = new string('s', 18);
        var continuationWord = new string('c', 17);
        var laterSentence = CreateHintError(20, "Try this.\n" + sentenceWord);
        var laterWord = CreateHintError(20, "See " + continuationWord);

        // Act
        var sentenceHint = laterSentence.FormatHint("Hint: ");
        var wordHint = laterWord.FormatHint("Hint: ");

        // Assert
        Assert.Equal("Hint:\nTry this.\n" + sentenceWord, sentenceHint);
        Assert.Equal("Hint:\nSee\n  " + continuationWord, wordHint);
        Assert.All(sentenceHint!.Split('\n'), line => Assert.True(line.Length <= 20, line));
        Assert.All(wordHint!.Split('\n'), line => Assert.True(line.Length <= 20, line));
    }

    /// <summary>
    ///     Proves that a 75-character address after <c>Hint: </c> at width 80, which would end at column 81, puts the
    ///     label on a line of its own, so the address fits the width.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_LongAddressAtWidth80_StacksTheLabel()
    {
        // Arrange
        var address = "https://example.com/" + new string('a', 55);
        var error = CreateHintError(80, address + "\nList the examples.");

        // Act
        var hint = error.FormatHint("Hint: ");

        // Assert
        Assert.Equal(75, address.Length);
        Assert.Equal("Hint:\n" + address + "\nList the examples.", hint);
    }

    /// <summary>
    ///     Proves that a word longer than the width, which no layout can fit, keeps the label and the hint on one line,
    ///     as the single word that does not fit.
    /// </summary>
    [Fact]
    public void HelpCliError_FormatHint_WordLongerThanTheWidth_KeepsTheLabelInline()
    {
        // Arrange
        var word = new string('w', 21);
        var error = CreateHintError(20, word);

        // Act
        var hint = error.FormatHint("Hint: ");

        // Assert
        Assert.Equal("Hint: " + word, hint);
    }

    /// <summary>
    ///     Proves that the exit codes are checked when they are set: from 0 to 255, and the mapping is never null.
    /// </summary>
    [Fact]
    public void HelpCliExitCodes_Init_OutOfRangeOrNull_Throws()
    {
        // Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelpCliExitCodes { Success = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelpCliExitCodes { UsageError = 256 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelpCliExitCodes { InternalError = 1000 });
        Assert.Equal((0, 255), (new HelpCliExitCodes { UsageError = 0 }.UsageError, new HelpCliExitCodes { InternalError = 255 }.InternalError));
        Assert.Throws<ArgumentNullException>(() => new HelpCliOptions { ToolName = "t", ExitCodes = null! });
    }

#if NET
    /// <summary>
    ///     Proves that the envelope callback, the error body callback, and the exit codes are returned as they were set.
    /// </summary>
    [Fact]
    public void HelpCliOptions_ContractSettings_AreReturnedAsSet()
    {
        // Arrange
        var codes = new HelpCliExitCodes { Success = 10, UsageError = 20, InternalError = 30 };
        Func<string, Action<System.Text.Json.Utf8JsonWriter>, string> envelope = ToolContract.Envelope;
        Action<System.Text.Json.Utf8JsonWriter, HelpCliError> body = ToolContract.ErrorBody;

        // Act
        var options = new HelpCliOptions
        {
            ToolName = "t",
            JsonEnvelope = envelope,
            JsonError = body,
            ExitCodes = codes,
        };

        // Assert
        Assert.Same(codes, options.ExitCodes);
        Assert.Same(envelope, options.JsonEnvelope);
        Assert.Same(body, options.JsonError);
    }
#endif

#if NET
    /// <summary>
    ///     Proves that the public signature of the text error callback lets it return null: the callback and its result
    ///     are both annotated nullable, so a tool that captures the error and returns null compiles without a warning.
    /// </summary>
    [Fact]
    public void HelpCliOptions_TextError_AllowsANullResult()
    {
        // Arrange
        var context = new System.Reflection.NullabilityInfoContext();
        var property = typeof(HelpCliOptions).GetProperty(nameof(HelpCliOptions.TextError))!;

        // Act
        var info = context.Create(property);

        // Assert: the callback may be null, and so may the text it returns
        Assert.Equal(System.Reflection.NullabilityState.Nullable, info.ReadState);
        Assert.Equal(System.Reflection.NullabilityState.Nullable, info.GenericTypeArguments[1].ReadState);
    }
#endif

    /// <summary>
    ///     Proves that the exit codes default to 0, 2, and 70 and that the options default to no envelope and no error
    ///     body.
    /// </summary>
    [Fact]
    public void HelpCliOptions_Defaults_AreTheContractOfTheHelper()
    {
        // Act
        var options = new HelpCliOptions { ToolName = "t" };

        // Assert
        Assert.Equal((0, 2, 70), (options.ExitCodes.Success, options.ExitCodes.UsageError, options.ExitCodes.InternalError));
        Assert.Null(options.TextError);
#if NET
        Assert.Null(options.JsonEnvelope);
        Assert.Null(options.JsonError);
#endif
    }

    /// <summary>
    ///     Creates the data of a not-found error with a hint of two sentences, as the helper would hand it to the text
    ///     error callback at a width.
    /// </summary>
    /// <param name="width">The width at which the hint is wrapped, or 0 for none.</param>
    /// <param name="hint">The hint, one sentence per line.</param>
    /// <returns>The error.</returns>
    private static HelpCliError CreateHintError(
        int width,
        string hint = "Did you mean 'tool help guide'?\nTopics: guide, reference.") =>
        new("not-found", "No help card matches 'gide'.", hint, [], width);
}
