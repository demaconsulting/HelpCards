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
    ///     uses <see cref="FormatHint"/>, which keeps every line within <see cref="Width"/>.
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
    ///     Each sentence of the hint starts a line: the first after the label, every later one indented by as many spaces
    ///     as the label is long, so the sentences line up under each other. A sentence wider than the width continues on
    ///     lines indented two spaces further, so a reader sees where each sentence starts. No line is wider than
    ///     <see cref="Width"/> unless it holds a single word that is longer; a width of 0 wraps nothing. With an empty
    ///     label the layout is that of the default text of the helper. For example, a tool that writes
    ///     <c>Error: {message}</c> and then <c>error.FormatHint("Hint: ")</c> gets
    ///     <c>Hint: Did you mean 'tool help guide'?</c> followed by <c>      Topics: guide, reference.</c>, within the
    ///     width of the request.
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

        // Later sentences align under the first; continuations of a sentence sit two spaces deeper
        var indent = new string(' ', label.Length);
        var continuation = new string(' ', label.Length + 2);
        var builder = new StringBuilder();
        var first = true;
        foreach (var sentence in Hint.Split('\n'))
        {
            TextWrapper.Append(builder, sentence, Width, first ? label : indent, continuation);
            first = false;
        }

        return builder.ToString().TrimEnd('\n');
    }
}
