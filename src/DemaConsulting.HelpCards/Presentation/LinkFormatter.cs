using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;

namespace DemaConsulting.HelpCards.Presentation;

/// <summary>
///     Writes links, card labels, and commands in the plain, command, and Markdown styles, or through the callback
///     of the caller.
/// </summary>
/// <remarks>
///     <para>
///         This is the one place where the three link styles are defined. A body is formatted from its parsed pieces
///         every time, so nothing is cached and every style sees the same targets. Only links to visible targets
///         arrive here; a link to a hidden target is already text. The callback of the caller, when set, replaces
///         the style for every link and every card label.
///     </para>
///     <para>
///         The formatter is stateless. A link to an example of the card that contains the link (<c>[[#x]]</c>) is
///         short only in the plain style (<c>the example `x`</c>), which is prose about the card being read. The
///         command style writes the full command that prints the example, and the Markdown style a link whose target
///         names the card, so the text can be copied and run, or followed, from anywhere.
///     </para>
///     <para>
///         A link that starts a sentence starts with a capital letter in every built-in style (see
///         <see cref="FormatBody"/>), so generated text never begins a sentence in lower case.
///     </para>
/// </remarks>
internal static partial class LinkFormatter
{
    /// <summary>
    ///     Writes the body of a card with every link formatted.
    /// </summary>
    /// <remarks>
    ///     A link that starts a sentence (see <see cref="StartsSentence"/>) starts with a capital letter in every built-in
    ///     style. The plain style capitalizes its words (<c>The card `a`</c>). The command style, whose command cannot
    ///     change case, writes a phrase that names the target followed by the command in parentheses
    ///     (<c>The example `x` (`tool help a --example x`)</c>). The Markdown style writes <c>The example</c> before a link
    ///     to an example that has no display text; a card link shows the title, which is already capitalized. A link
    ///     inside a sentence and the text of the link callback of the caller are written as they are.
    /// </remarks>
    /// <param name="context">The settings of the call. Must not be null.</param>
    /// <param name="card">The card, as the catalog view of the call shows it. Must not be null.</param>
    /// <returns>The Markdown body with the links written; text pieces are copied unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static string FormatBody(RenderContext context, HelpCard card)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(card);

        // Walk the pieces in body order: text is copied, each visible link is replaced by its formatted form
        var builder = new StringBuilder();
        foreach (var piece in card.BodyPieces)
        {
            builder.Append(piece.Text ?? FormatBodyLink(context, piece.Link!, card.Id, builder));
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Writes one link of a body, in the form for the start of a sentence when it starts one.
    /// </summary>
    /// <param name="context">The settings of the call.</param>
    /// <param name="link">The link to a visible target.</param>
    /// <param name="containingCardId">The global id of the card whose body holds the link.</param>
    /// <param name="written">The body written so far.</param>
    /// <returns>The text that replaces the link.</returns>
    private static string FormatBodyLink(RenderContext context, HelpLink link, string containingCardId, StringBuilder written)
    {
        // The callback of the caller owns its text, and a link inside a sentence is written as it is
        var text = FormatLink(context, link, containingCardId);
        if (context.Options.LinkFormatter is not null || !StartsSentence(written))
        {
            return text;
        }

        return context.Options.LinkStyle switch
        {
            HelpLinkStyle.Command => $"{SentencePhrase(link)} ({text})",
            HelpLinkStyle.Markdown => link.ExampleName is not null && link.Text is null ? $"The example {text}" : text,
            _ => Capitalize(text)
        };
    }

    /// <summary>
    ///     Writes the phrase that names the target of a command link that starts a sentence.
    /// </summary>
    /// <remarks>
    ///     An example is named without its card, because the command that follows the phrase already names the card.
    /// </remarks>
    /// <param name="link">The link.</param>
    /// <returns><c>The card `a/b`</c> or <c>The example `x`</c>.</returns>
    private static string SentencePhrase(HelpLink link)
    {
        return link.ExampleName is null
            ? $"The card `{link.CardId}`"
            : $"The example `{link.ExampleName}`";
    }

    /// <summary>
    ///     Gives text with a capital first letter.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with its first letter in upper case.</returns>
    private static string Capitalize(string text)
    {
        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : text;
    }

    /// <summary>
    ///     Gives text with a capital first letter when it starts a sentence of the body written so far, and unchanged
    ///     otherwise.
    /// </summary>
    /// <remarks>
    ///     The plain style is written by the formatter and by <see cref="HelpCard.Body"/>, and the text of a link to a
    ///     hidden example (<c>an example</c>) by <see cref="HelpCard"/>; all of them use the same rule, so the plain body
    ///     of the card equals the plain style of the formatter.
    /// </remarks>
    /// <param name="written">The body written so far. Must not be null.</param>
    /// <param name="text">The text, such as <c>the card `a`</c>. Must not be null.</param>
    /// <returns>The text, capitalized when it starts a sentence.</returns>
    internal static string CapitalizeAtSentenceStart(StringBuilder written, string text)
    {
        return StartsSentence(written) ? Capitalize(text) : text;
    }

    /// <summary>
    ///     Determines whether text written at the end of a body so far starts a sentence.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         It does when nothing but white space comes before it, when a blank line comes before it, when only a
    ///         list, task, heading, or block quote marker comes before it on its line, or when the last character before
    ///         it that is not white space ends a sentence (<c>.</c>, <c>!</c>, or <c>?</c>). The period of <c>e.g.</c>
    ///         and <c>i.e.</c> does not end a sentence. A line break alone does not start a sentence, because a
    ///         hand-wrapped sentence continues on the next line.
    ///     </para>
    ///     <para>
    ///         The body is read backward from its end and only the current line is copied, so the cost for each link is
    ///         the length of its line and of the white space before it, not of the whole body.
    ///     </para>
    /// </remarks>
    /// <param name="written">The body written so far.</param>
    /// <returns><see langword="true"/> when the next text starts a sentence.</returns>
    private static bool StartsSentence(StringBuilder written)
    {
        // Only a block marker before the text on its line
        var lineStart = written.Length;
        while (lineStart > 0 && written[lineStart - 1] != '\n')
        {
            lineStart--;
        }

        if (SentenceMarkerPattern().IsMatch(written.ToString(lineStart, written.Length - lineStart)))
        {
            return true;
        }

        // Skip the white space before the text; the start of the body or a blank line starts a sentence
        var index = written.Length - 1;
        var lineBreaks = 0;
        while (index >= 0 && char.IsWhiteSpace(written[index]))
        {
            if (written[index] == '\n')
            {
                lineBreaks++;
            }

            index--;
        }

        if (index < 0 || lineBreaks >= 2)
        {
            return true;
        }

        return written[index] switch
        {
            '!' or '?' => true,
            '.' => !EndsWithAbbreviation(written, index),
            _ => false
        };
    }

    /// <summary>
    ///     Determines whether the period at a position of the body ends the abbreviation <c>e.g.</c> or <c>i.e.</c>.
    /// </summary>
    /// <param name="written">The body written so far.</param>
    /// <param name="end">The position of the period.</param>
    /// <returns><see langword="true"/> when the word that ends at the period is <c>e.g.</c> or <c>i.e.</c>.</returns>
    private static bool EndsWithAbbreviation(StringBuilder written, int end)
    {
        // Read back the letters and periods of the word, at most as many as the abbreviations have
        const int length = 4;
        var start = end;
        while (start > 0 && end - start < length - 1 && IsWordCharacter(written[start - 1]))
        {
            start--;
        }

        if (end - start + 1 != length || (start > 0 && IsWordCharacter(written[start - 1])))
        {
            return false;
        }

        var word = written.ToString(start, length);
        return string.Equals(word, "e.g.", StringComparison.OrdinalIgnoreCase)
            || string.Equals(word, "i.e.", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Determines whether a character belongs to a word that may be an abbreviation: a letter or a period.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a letter or a period.</returns>
    private static bool IsWordCharacter(char character) => char.IsLetter(character) || character == '.';

    /// <summary>
    ///     Matches the start of a line that holds only a block marker: list, task box, heading, or block quote markers
    ///     with the spaces after them.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^[ \t]*(?:(?:>|#{1,6}|[-*+]|[0-9]{1,9}[.)])[ \t]+)+(?:\[[ xX]\][ \t]+)?$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SentenceMarkerPattern();
#else
    private static Regex SentenceMarkerPattern() => SentenceMarkerPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="SentenceMarkerPattern"/>; .NET Standard 2.0 has no regular expression
    ///     source generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex SentenceMarkerPatternRegex = new(@"^[ \t]*(?:(?:>|#{1,6}|[-*+]|[0-9]{1,9}[.)])[ \t]+)+(?:\[[ xX]\][ \t]+)?$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Writes one link of a body.
    /// </summary>
    /// <param name="context">The settings of the call. Must not be null.</param>
    /// <param name="link">The link to a visible target. Must not be null.</param>
    /// <param name="containingCardId">The global id of the card whose body holds the link.</param>
    /// <returns>The text that replaces the link.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static string FormatLink(RenderContext context, HelpLink link, string containingCardId)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(link);

        // The caller's callback wins over every style
        var formatter = context.Options.LinkFormatter;
        if (formatter is not null)
        {
            return formatter(link) ?? string.Empty;
        }

        var isLocal = link.CardId is null && string.Equals(link.ExampleCardId, containingCardId, StringComparison.Ordinal);
        return context.Options.LinkStyle switch
        {
            HelpLinkStyle.Command => FormatCommandLink(context, link),
            HelpLinkStyle.Markdown => FormatMarkdownLink(link, isLocal),
            _ => FormatPlainLink(link, isLocal)
        };
    }

    /// <summary>
    ///     Writes the label of a card in a list: the id, the command, a Markdown link, or what the callback writes.
    /// </summary>
    /// <param name="context">The settings of the call. Must not be null.</param>
    /// <param name="id">The global id of the card.</param>
    /// <param name="title">The title of the card.</param>
    /// <param name="sourceName">The name of the source of the card.</param>
    /// <returns>The label.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static string FormatLabel(RenderContext context, string id, string title, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The callback receives the same kind of link as a body link to the card
        var formatter = context.Options.LinkFormatter;
        if (formatter is not null)
        {
            return formatter(new HelpLink(id, null, null, title, null, sourceName)) ?? string.Empty;
        }

        return context.Options.LinkStyle switch
        {
            HelpLinkStyle.Command => Command(context, id),
            HelpLinkStyle.Markdown => $"[{title}]({id})",
            _ => id
        };
    }

    /// <summary>
    ///     Writes the command that prints a card by filling in the command template.
    /// </summary>
    /// <param name="context">The settings of the call. Must not be null.</param>
    /// <param name="id">The global id of the card.</param>
    /// <returns>The command, such as <c>tool help a b</c>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static string Command(RenderContext context, string id)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(id);

        // The path is the id with slashes replaced by spaces, so the command is what a person would type
        var template = context.Options.CommandTemplate ?? HelpRenderOptions.DefaultCommandTemplate;
        return template
            .Replace("{tool}", context.ToolName)
            .Replace("{path}", id.Replace('/', ' '));
    }

    /// <summary>
    ///     Writes a link in the plain style.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="isLocal">Whether the link is to an example of the containing card, which is written short.</param>
    /// <returns>The words that name the target.</returns>
    private static string FormatPlainLink(HelpLink link, bool isLocal)
    {
        if (link.ExampleName is null)
        {
            return $"the card `{link.CardId}`";
        }

        return isLocal
            ? $"the example `{link.ExampleName}`"
            : $"the example `{link.ExampleName}` of the card `{link.ExampleCardId}`";
    }

    /// <summary>
    ///     Writes a link in the command style.
    /// </summary>
    /// <param name="context">The settings of the call.</param>
    /// <param name="link">The link.</param>
    /// <returns>The command in a code span; an example link is the full command with the card that owns it.</returns>
    private static string FormatCommandLink(RenderContext context, HelpLink link)
    {
        return link.ExampleName is null
            ? $"`{Command(context, link.CardId!)}`"
            : $"`{Command(context, link.ExampleCardId!)} --example {link.ExampleName}`";
    }

    /// <summary>
    ///     Writes a link in the Markdown style.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="isLocal">Whether the link is to an example of the containing card, whose text is the example name.</param>
    /// <returns>The Markdown link; its target is always the card that owns the example.</returns>
    private static string FormatMarkdownLink(HelpLink link, bool isLocal)
    {
        // An external link shows the text its author wrote; an internal one shows the title of the card
        if (link.ExampleName is null)
        {
            return $"[{link.Text ?? link.Title ?? link.CardId}]({link.CardId})";
        }

        if (isLocal)
        {
            return $"[{link.ExampleName}]({link.ExampleCardId}#{link.ExampleName})";
        }

        var shown = link.Text ?? $"{link.ExampleName} of {link.Title ?? link.ExampleCardId}";
        return $"[{shown}]({link.ExampleCardId}#{link.ExampleName})";
    }
}
