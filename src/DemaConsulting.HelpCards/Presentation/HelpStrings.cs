namespace DemaConsulting.HelpCards.Presentation;

/// <summary>
///     The English chrome of a rendering: headings, labels, and hint sentences.
/// </summary>
/// <remarks>
///     Every word that the library writes around authored content is defined here and nowhere else, so chrome is one
///     seam: it is English in this release, it is never localized, and JSON keys do not use it. The strings are
///     constants and functions of their arguments only, so they cannot depend on the culture of the machine.
/// </remarks>
internal static class HelpStrings
{
    /// <summary>
    ///     The heading text of the section that lists the children of a card, its subtopics.
    /// </summary>
    public const string SubtopicsHeading = "Subtopics";

    /// <summary>
    ///     The heading text of the section that lists the examples of a card.
    /// </summary>
    public const string ExamplesHeading = "Examples";

    /// <summary>
    ///     The heading text of the section that lists the related cards of a card.
    /// </summary>
    public const string SeeAlsoHeading = "See also";

    /// <summary>
    ///     The heading text of the section of an examples document that lists the subtopics with examples.
    /// </summary>
    public const string ExamplesBelowHeading = "Subtopics with examples";

    /// <summary>
    ///     The label before the aliases of a card.
    /// </summary>
    public const string AliasesLabel = "Also known as";

    /// <summary>
    ///     The label before the tags of a card.
    /// </summary>
    public const string TagsLabel = "Tags";

    /// <summary>
    ///     The label before the example names of a card below.
    /// </summary>
    public const string ExampleNamesLabel = "Examples";

    /// <summary>
    ///     The text written for an examples document of a card that has no examples of its own.
    /// </summary>
    public const string NoOwnExamples = "This card has no examples of its own.";

    /// <summary>
    ///     The text written for a list of cards that is empty.
    /// </summary>
    public const string NoCards = "There are no help cards.";

    /// <summary>
    ///     The label before the options of a help command at the end of the index.
    /// </summary>
    public const string OptionsLabel = "Options";

    /// <summary>
    ///     The placeholder for the words of a search in a hint.
    /// </summary>
    public const string SearchWordsPlaceholder = "<words>";

    /// <summary>
    ///     Gets the heading line of the topics of the index, which shows how a topic is typed.
    /// </summary>
    /// <param name="command">The command that prints a topic, with a placeholder for it, such as <c>tool help &lt;topic&gt;</c>.</param>
    /// <returns>The line without a line break, such as <c>Help topics (tool help &lt;topic&gt;):</c>.</returns>
    public static string TopicsHeading(string command)
    {
        return $"Help topics ({command}):";
    }

    /// <summary>
    ///     Gets the line that suggests the name closest to one that names nothing.
    /// </summary>
    /// <param name="suggestion">The suggested name.</param>
    /// <returns>The sentence, such as <c>Did you mean 'setup'?</c>.</returns>
    public static string DidYouMean(string suggestion)
    {
        return $"Did you mean '{suggestion}'?";
    }

    /// <summary>
    ///     Gets the line that lists the names a path may take at the place where it named nothing.
    /// </summary>
    /// <param name="parent">The id of the card the names are below, or <see langword="null"/> for the roots.</param>
    /// <param name="names">The names, in order. Must not be empty.</param>
    /// <returns>The sentence, such as <c>Topics: a, b.</c> or <c>Subtopics of 'a': b, c.</c>.</returns>
    public static string ValidNames(string? parent, IReadOnlyList<string> names)
    {
        var label = parent is null ? "Topics" : $"Subtopics of '{parent}'";
        return $"{label}: {string.Join(", ", names)}.";
    }

    /// <summary>
    ///     Gets the line that tells how to list the valid names with their summaries.
    /// </summary>
    /// <param name="listCommand">The command that lists the valid names.</param>
    /// <returns>The sentence.</returns>
    public static string ListHint(string listCommand)
    {
        return $"List them with '{listCommand}'.";
    }

    /// <summary>
    ///     Gets the line that tells that a card has no cards below it, so that no name below it can be found.
    /// </summary>
    /// <param name="parent">The id of the card.</param>
    /// <returns>The sentence.</returns>
    public static string NoSubtopics(string parent)
    {
        return $"'{parent}' has no subtopics.";
    }

    /// <summary>
    ///     Gets the line that tells how to search instead of naming a card.
    /// </summary>
    /// <param name="searchCommand">The command that searches.</param>
    /// <returns>The sentence.</returns>
    public static string SearchHint(string searchCommand)
    {
        return $"Search with '{searchCommand}'.";
    }

    /// <summary>
    ///     Gets the command that searches for words, with the words quoted so that it can be typed as written.
    /// </summary>
    /// <param name="helpCommand">The help command of the tool, such as <c>tool help</c>.</param>
    /// <param name="words">The words to search for, or <see cref="SearchWordsPlaceholder"/>.</param>
    /// <returns>The command, such as <c>tool help --search "two words"</c>.</returns>
    public static string SearchCommand(string helpCommand, string words)
    {
        return $"{helpCommand} --search \"{words}\"";
    }

    /// <summary>
    ///     Gets the second-level heading line of a section, such as <c>## Subtopics</c>.
    /// </summary>
    /// <param name="title">The heading text.</param>
    /// <returns>The heading line without a line break.</returns>
    public static string Heading(string title)
    {
        return $"## {title}";
    }

    /// <summary>
    ///     Gets the title line of an examples document.
    /// </summary>
    /// <param name="cardTitle">The title of the card.</param>
    /// <returns>The line without a line break.</returns>
    public static string ExamplesTitle(string cardTitle)
    {
        return $"# {cardTitle}: examples";
    }

    /// <summary>
    ///     Gets the hint that tells how to print the examples of a card in full.
    /// </summary>
    /// <remarks>
    ///     The command ends the line, so that it can be copied; a card shows this hint and
    ///     <see cref="PrintOneExampleHint"/> on lines of their own.
    /// </remarks>
    /// <param name="command">The command that prints the card.</param>
    /// <returns>The line.</returns>
    public static string PrintExamplesHint(string command)
    {
        return $"Print them in full with: {command} --examples";
    }

    /// <summary>
    ///     Gets the hint that tells how to print one example alone.
    /// </summary>
    /// <param name="command">The command that prints the card.</param>
    /// <returns>The sentence.</returns>
    public static string PrintOneExampleHint(string command)
    {
        return $"Print one alone with: {command} --example <name>";
    }

    /// <summary>
    ///     Gets the line that tells the exit code a command example is expected to end with.
    /// </summary>
    /// <param name="exitCode">The expected exit code.</param>
    /// <returns>The line without a line break.</returns>
    public static string ExpectedExitCode(int exitCode)
    {
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Expected exit code: {exitCode}");
    }

    /// <summary>
    ///     Gets the line that tells one fragment the output of a command example is expected to contain.
    /// </summary>
    /// <param name="fragment">The expected fragment of output.</param>
    /// <returns>The line without a line break.</returns>
    public static string ExpectedOutputContains(string fragment)
    {
        return $"Expected output contains: {fragment}";
    }

    /// <summary>
    ///     Gets the text written for a search that found nothing.
    /// </summary>
    /// <param name="query">The query that was searched for.</param>
    /// <returns>The sentence.</returns>
    public static string NoResults(string query)
    {
        return $"No help cards match '{query}'.";
    }

    /// <summary>
    ///     Gets the note written after search results that are all weak matches.
    /// </summary>
    /// <param name="query">The query that was searched for.</param>
    /// <returns>The sentence.</returns>
    public static string WeakMatchesNote(string query)
    {
        return $"None of these cards is a strong match for '{query}'.";
    }

    /// <summary>
    ///     Gets the note written after search results of which some, but not all, are weak matches, naming them.
    /// </summary>
    /// <param name="ids">The ids of the weak results, best first.</param>
    /// <returns>The sentence.</returns>
    public static string WeakMatchesList(IEnumerable<string> ids)
    {
        return $"Weak matches, related but not about the query: {string.Join(", ", ids)}.";
    }

    /// <summary>
    ///     Gets the label of a labeled line, in plain text or in Markdown with a bold label.
    /// </summary>
    /// <param name="label">The label without a colon.</param>
    /// <param name="markdown">Whether the label is written in bold for Markdown.</param>
    /// <returns>The label with its colon, such as <c>Tags:</c> or <c>**Tags:**</c>.</returns>
    public static string Label(string label, bool markdown)
    {
        return markdown ? $"**{label}:**" : $"{label}:";
    }
}
