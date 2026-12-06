using System.Text;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The data of a failed help command, handed to <see cref="HelpCliOptions.TextError"/> and
///     <c>HelpCliOptions.JsonError</c> so that a tool can write the error in its own layout or in the shape of its own
///     JSON contract.
/// </summary>
/// <remarks>
///     The record is immutable. It carries what the default error carries: the same code, message, hint, and
///     candidates, so a tool that writes its own error loses no information, and the width at which the helper would
///     have wrapped it. Errors are produced by the helper only: the constructor is internal.
/// </remarks>
public sealed record HelpCliError
{
    /// <summary>
    ///     The fewest columns that the hint must keep after the continuation indent of the label before the label is put
    ///     on a line of its own; it mirrors the stacking rule of two-column lists.
    /// </summary>
    private const int MinimumHintColumn = 20;

    /// <summary>
    ///     Creates the data of an error.
    /// </summary>
    /// <param name="code">The code of the error.</param>
    /// <param name="message">The message for a reader.</param>
    /// <param name="hint">The hint for the reader, or <see langword="null"/> when there is none.</param>
    /// <param name="candidates">The global ids or names that could have been meant; empty when there is none.</param>
    /// <param name="width">The width at which the helper wraps the text of the error, or 0 for none.</param>
    internal HelpCliError(string code, string message, string? hint, IReadOnlyList<string> candidates, int width)
    {
        Code = code;
        Message = message;
        Hint = hint;
        Candidates = candidates;
        Width = width;
    }

    /// <summary>
    ///     Gets one of <c>usage-error</c> (wrong arguments), <c>not-found</c> (a card, example, tag, or source that does
    ///     not exist), <c>ambiguous</c> (a name that matches several), or <c>catalog-error</c> (a defective or missing
    ///     catalog).
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the message for a reader.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the hint for the reader, or <see langword="null"/> when there is none.
    /// </summary>
    /// <remarks>
    ///     The hint has one sentence per line, joined by line feeds, and is never wrapped: the helper wraps it only when
    ///     it writes the default text, writing each sentence at column 0 and continuing a sentence that is wider than
    ///     the width on lines indented by two spaces. A host that writes the hint after a label such as <c>Hint: </c>
    ///     uses <see cref="FormatHint"/>, which keeps every line within <see cref="Width"/>, except a line that holds a
    ///     single word that no layout can fit.
    /// </remarks>
    public string? Hint { get; }

    /// <summary>
    ///     Gets the global ids or names that could have been meant, for <c>not-found</c> and <c>ambiguous</c>; empty for
    ///     every other code and when there is none.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; }

    /// <summary>
    ///     Gets the width at which the helper wraps the text of this error: the width of a text request (its
    ///     <c>--width</c>, the console width for <c>--width auto</c>, else <see cref="HelpCliOptions.DefaultWidth"/>),
    ///     <see cref="HelpCliOptions.DefaultWidth"/> for a usage error whose request could not be read, and 0 (no
    ///     wrapping) for Markdown and JSON.
    /// </summary>
    public int Width { get; }

    /// <summary>
    ///     Formats the hint after a label, wrapped at <see cref="Width"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each sentence of the hint starts a line: the first after the label, every later one indented by as many
    ///         spaces as the label is long, so the sentences line up under each other. A sentence wider than the width
    ///         continues on lines indented two spaces further, so a reader sees where each sentence starts. With an
    ///         empty label the layout is that of the default text of the helper. For example, a tool that writes
    ///         <c>Error: {message}</c> and then <c>error.FormatHint("Hint: ")</c> gets
    ///         <c>Hint: Did you mean 'tool help guide'?</c> followed by <c>      Topics: guide, reference.</c>, within
    ///         the width of the request.
    ///     </para>
    ///     <para>
    ///         When the label leaves fewer than 20 columns, or fewer than half of the width, after the continuation
    ///         indent, as a long label does at a narrow <c>--width</c>, the label stands on a line of its own, without
    ///         its trailing spaces and wrapped at the width when it is wider, and the hint follows below it in the
    ///         layout of the default text. This is the rule by which two-column lists put a summary below its name.
    ///         The label is stacked in the same way when a word of the hint, such as a long address, would fit the
    ///         width in the layout of the default text but not after the label or its indent.
    ///     </para>
    ///     <para>
    ///         So no line is wider than <see cref="Width"/> unless it holds a single word that no layout can fit: a
    ///         word of the hint longer than the width at the start of a sentence, or than the width less two
    ///         elsewhere, after its label or indent, or a word of a stacked label longer than the width. A width of 0
    ///         wraps nothing and never stacks the label. An empty hint gives an empty string, without the label.
    ///     </para>
    /// </remarks>
    /// <param name="label">The text before the first line, such as <c>Hint: </c>; may be empty. Must not be null.</param>
    /// <returns>The lines joined by line feeds, without a trailing line feed; <see langword="null"/> when there is no hint.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="label"/> is null.</exception>
    public string? FormatHint(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (Hint is null)
        {
            return null;
        }

        // The continuation lines are the narrowest column, so they decide whether the label leaves enough room; a word
        // that fits only without the label also stacks, so the label never pushes a word past the width
        if (Width > 0 &&
            (Width - (label.Length + 2) < Math.Min(MinimumHintColumn, Width / 2) ||
             HasWordThatFitsOnlyWithoutLabel(Hint, label.Length)))
        {
            return FormatStackedHint(Hint, label);
        }

        // Later sentences align under the first; continuations of a sentence sit two spaces deeper
        var builder = new StringBuilder();
        AppendSentences(builder, Hint, label, new string(' ', label.Length), new string(' ', label.Length + 2));
        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>
    ///     Tells whether a word of the hint is too long for its place after the label but fits in the layout of the
    ///     default text.
    /// </summary>
    /// <remarks>
    ///     In both layouts the first word of a sentence follows the label or an indent as long as the label, and
    ///     a later word that does not fit after the word before it starts a continuation line two columns deeper. A
    ///     later word too long for that continuation line cannot fit after another word either, since every line before
    ///     the word holds at least the indent, one character, and a space. So a word fits after the label exactly when
    ///     it is no longer than the room of its place less the length of the label, and stacking helps exactly when it
    ///     is longer than that but no longer than the room of its place.
    /// </remarks>
    /// <param name="hint">The hint, one sentence per line.</param>
    /// <param name="labelLength">The length of the label.</param>
    /// <returns><see langword="true"/> when stacking the label lets a word fit the width.</returns>
    private bool HasWordThatFitsOnlyWithoutLabel(string hint, int labelLength)
    {
        foreach (var sentence in hint.Split('\n'))
        {
            var words = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < words.Length; i++)
            {
                // The first word of a sentence starts its line; any later word may start a continuation line
                var room = i == 0 ? Width : Width - 2;
                if (words[i].Length > room - labelLength && words[i].Length <= room)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Formats the hint below a label that stands on lines of its own.
    /// </summary>
    /// <param name="hint">The hint, one sentence per line.</param>
    /// <param name="label">The label, which leaves too little room for the hint after it.</param>
    /// <returns>The lines joined by line feeds, without a trailing line feed; empty when the hint has no words.</returns>
    private string FormatStackedHint(string hint, string label)
    {
        // The hint below the label has the layout of the default text
        var body = new StringBuilder();
        AppendSentences(body, hint, string.Empty, string.Empty, "  ");
        if (body.Length == 0)
        {
            return string.Empty;
        }

        // A label of spaces only is an indent that does not fit, so the hint stands alone
        var head = label.TrimEnd(' ');
        if (head.Length == 0)
        {
            return body.ToString().TrimEnd('\n');
        }

        // A label that fits is kept as it is; a wider one is wrapped at its spaces
        var builder = new StringBuilder();
        if (head.Length <= Width)
        {
            builder.Append(head).Append('\n');
        }
        else
        {
            TextWrapper.Append(builder, head, Width, string.Empty, string.Empty);
        }

        return builder.Append(body).ToString().TrimEnd('\n');
    }

    /// <summary>
    ///     Appends each sentence of the hint, wrapped at <see cref="Width"/>.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="hint">The hint, one sentence per line.</param>
    /// <param name="firstPrefix">The text before the first sentence.</param>
    /// <param name="indent">The text before every later sentence.</param>
    /// <param name="continuation">The text before the continuation lines of a sentence.</param>
    private void AppendSentences(
        StringBuilder builder,
        string hint,
        string firstPrefix,
        string indent,
        string continuation)
    {
        var first = true;
        foreach (var sentence in hint.Split('\n'))
        {
            TextWrapper.Append(builder, sentence, Width, first ? firstPrefix : indent, continuation);
            first = false;
        }
    }
}
