using System.Text;

namespace DemaConsulting.HelpCards.Presentation;

/// <summary>
///     Wraps generated text and the words of body paragraphs to a width with a first-line prefix and a hanging
///     indent.
/// </summary>
/// <remarks>
///     The lines the library generates are wrapped with <see cref="Append"/>; the paragraphs and list items of a body
///     are wrapped with <see cref="AppendWords"/> by <see cref="BodyReflower"/> in the text format. In generated
///     text, words are the runs of characters between spaces. No word is ever split, and a word that is longer than
///     the width stands on a line of its own. The prefix counts toward the width. A width of 0 switches wrapping off.
///     The wrapper is stateless and uses ordinal rules only, so the result does not depend on the culture of the
///     machine.
/// </remarks>
internal static class TextWrapper
{
    /// <summary>
    ///     Appends text to a builder as wrapped lines, each ending with a line feed.
    /// </summary>
    /// <param name="builder">The builder to append to. Must not be null.</param>
    /// <param name="text">The text to wrap. Must not be null. Runs of spaces collapse to one space.</param>
    /// <param name="width">The line width, or 0 for no wrapping.</param>
    /// <param name="firstPrefix">The text that starts the first line, such as <c>- </c> or an indent.</param>
    /// <param name="restPrefix">The text that starts every later line, the hanging indent.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static void Append(StringBuilder builder, string text, int width, string firstPrefix, string restPrefix)
    {
        ArgumentNullException.ThrowIfNull(text);

        // The words are the runs between spaces; the fill itself is shared with the words of a body
        AppendWords(builder, text.Split(' ', StringSplitOptions.RemoveEmptyEntries), width, firstPrefix, restPrefix);
    }

    /// <summary>
    ///     Appends words that the caller has already split as wrapped lines, each ending with a line feed.
    /// </summary>
    /// <remarks>
    ///     This is the one fill algorithm of the library: <see cref="Append"/> uses it for generated text, and
    ///     <see cref="BodyReflower"/> uses it for the paragraphs of a body, whose words may hold spaces (an inline
    ///     code span such as an expanded command is one word). A word is never split, even when it contains spaces,
    ///     and a word that is longer than the width stands on a line of its own. Words are joined by one space.
    /// </remarks>
    /// <param name="builder">The builder to append to. Must not be null.</param>
    /// <param name="words">The words in order. Must not be null. An empty list writes nothing.</param>
    /// <param name="width">The line width, or 0 for no wrapping.</param>
    /// <param name="firstPrefix">The text that starts the first line, such as <c>- </c> or an indent.</param>
    /// <param name="restPrefix">The text that starts every later line, the hanging indent.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static void AppendWords(
        StringBuilder builder,
        IReadOnlyList<string> words,
        int width,
        string firstPrefix,
        string restPrefix)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(firstPrefix);
        ArgumentNullException.ThrowIfNull(restPrefix);

        // No word writes nothing, so an empty summary leaves no stray prefix behind
        if (words.Count == 0)
        {
            return;
        }

        var line = new StringBuilder(firstPrefix);
        var lineHasWord = false;
        foreach (var word in words)
        {
            // Start a new line when the word does not fit and the line already holds a word
            if (lineHasWord && width > 0 && line.Length + 1 + word.Length > width)
            {
                builder.Append(line).Append('\n');
                line.Clear().Append(restPrefix);
                lineHasWord = false;
            }

            if (lineHasWord)
            {
                line.Append(' ');
            }

            line.Append(word);
            lineHasWord = true;
        }

        builder.Append(line).Append('\n');
    }

    /// <summary>
    ///     Appends text that is wrapped at a hanging indent that is as wide as the first-line prefix.
    /// </summary>
    /// <param name="builder">The builder to append to. Must not be null.</param>
    /// <param name="text">The text to wrap. Must not be null.</param>
    /// <param name="width">The line width, or 0 for no wrapping.</param>
    /// <param name="prefix">The text that starts the first line; later lines start with spaces of the same length.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static void AppendHanging(StringBuilder builder, string text, int width, string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        Append(builder, text, width, prefix, new string(' ', prefix.Length));
    }
}
