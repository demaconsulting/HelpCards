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
    ///     The label before the weak results of a search, which may be related to the query but are not about it.
    /// </summary>
    public const string PossiblyRelatedLabel = "Possibly related";

    /// <summary>
    ///     The label before the results of a search that are all weak, which says that no result is about the query.
    /// </summary>
    public const string NoStrongMatchesLabel = "No strong matches; possibly related";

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
    ///     Gets the line that suggests the card closest to a path that names nothing.
    /// </summary>
    /// <param name="suggestion">The command that prints the suggested card, such as <c>tool help guide setup</c>.</param>
    /// <returns>The sentence, such as <c>Did you mean 'tool help guide setup'?</c>.</returns>
    public static string DidYouMean(string suggestion)
    {
        return $"Did you mean '{suggestion}'?";
    }

    /// <summary>
    ///     Gets the line that suggests the longest valid prefix of a path and names the words to leave out.
    /// </summary>
    /// <param name="suggestion">The command that prints the prefix, such as <c>tool help guide setup</c>.</param>
    /// <param name="dropped">The words after the prefix, joined by spaces, such as <c>more</c>.</param>
    /// <returns>The sentence, such as <c>Did you mean 'tool help guide setup', without 'more'?</c>.</returns>
    public static string DidYouMeanWithout(string suggestion, string dropped)
    {
        return $"Did you mean '{suggestion}', without '{dropped}'?";
    }

    /// <summary>
    ///     Gets the line that lists the names a path may take at the place where it named nothing.
    /// </summary>
    /// <param name="parent">The id of the card the names are below, or <see langword="null"/> for the roots.</param>
    /// <param name="names">The names, in order. Must not be empty.</param>
    /// <param name="max">The most names to list; the others are counted.</param>
    /// <returns>
    ///     The sentence, such as <c>Topics: a, b.</c>, <c>Subtopics of 'a': b, c.</c>, or
    ///     <c>Topics: a, b, and 3 more.</c>.
    /// </returns>
    public static string ValidNames(string? parent, IReadOnlyList<string> names, int max)
    {
        var label = parent is null ? "Topics" : $"Subtopics of '{parent}'";
        return $"{label}: {CappedList(names, max)}.";
    }

    /// <summary>
    ///     Gets the line that lists the example names a card offers where an example named nothing.
    /// </summary>
    /// <param name="names">The example names, in order. Must not be empty.</param>
    /// <param name="max">The most names to list; the others are counted.</param>
    /// <returns>The sentence, such as <c>Examples: run, check.</c> or <c>Examples: a, b, and 2 more.</c>.</returns>
    public static string ExampleNames(IReadOnlyList<string> names, int max)
    {
        return $"Examples: {CappedList(names, max)}.";
    }

    /// <summary>
    ///     Gets the line that tells how to list the valid names with their summaries, naming what it lists.
    /// </summary>
    /// <remarks>
    ///     The line names its subject (the topics, or the subtopics of a card) rather than saying "them", so that it
    ///     reads clearly after a "Did you mean" line that names another card.
    /// </remarks>
    /// <param name="parent">The id of the card whose subtopics are listed, or <see langword="null"/> for the topics.</param>
    /// <param name="listCommand">The command that lists the valid names.</param>
    /// <returns>
    ///     The sentence, such as <c>List the topics with 'tool help'.</c> or
    ///     <c>List the subtopics of 'guide' with 'tool help guide'.</c>.
    /// </returns>
    public static string ListHint(string? parent, string listCommand)
    {
        var subject = parent is null ? "the topics" : $"the subtopics of '{parent}'";
        return $"List {subject} with '{listCommand}'.";
    }

    /// <summary>
    ///     Gets the line that tells how to list the examples of a card in full.
    /// </summary>
    /// <param name="cardId">The id of the card.</param>
    /// <param name="examplesCommand">The command that prints the examples of the card.</param>
    /// <returns>The sentence, such as <c>List the examples of 'guide' with 'tool help guide --examples'.</c>.</returns>
    public static string ExamplesListHint(string cardId, string examplesCommand)
    {
        return $"List the examples of '{cardId}' with '{examplesCommand}'.";
    }

    /// <summary>
    ///     Joins names with commas, listing at most a number of them and counting the others, but listing every name
    ///     when only one is over the number.
    /// </summary>
    /// <param name="names">The names, in order.</param>
    /// <param name="max">The most names to list.</param>
    /// <returns>The names, such as <c>a, b, c</c> or <c>a, b, and 3 more</c>.</returns>
    private static string CappedList(IReadOnlyList<string> names, int max)
    {
        // Counting one name as "and 1 more" takes as much room as the name, so one over the limit is listed
        return names.Count <= max + 1
            ? string.Join(", ", names)
            : $"{string.Join(", ", names.Take(max))}, and {names.Count - max} more";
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
        return "Expected exit code: " + exitCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
    ///     Gets the words of the heading of the search results of a help command, which shows how a result is typed.
    /// </summary>
    /// <remarks>
    ///     The words joined by single spaces are the heading line, such as
    ///     <c>Help cards matching 'x' (tool help &lt;topic&gt;):</c>. The command in parentheses is one word, so a
    ///     heading wrapped at a width never breaks inside it: <c>(tool help</c> at the end of one line and
    ///     <c>&lt;topic&gt;):</c> on the next would not read as a command.
    /// </remarks>
    /// <param name="query">The query that was searched for.</param>
    /// <param name="command">The command that prints a card, with a placeholder for its path.</param>
    /// <returns>The words of the heading, the last of which is the command in parentheses with the colon.</returns>
    public static IReadOnlyList<string> SearchHeadingWords(string query, string command)
    {
        var words = $"Help cards matching '{query}'".Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        words.Add($"({command}):");
        return words;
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
