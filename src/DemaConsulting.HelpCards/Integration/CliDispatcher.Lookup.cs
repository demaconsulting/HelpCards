using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The lookups of a help command: sources, tags, cards, and examples, with the failures for names that match nothing
///     or several things.
/// </summary>
internal sealed partial class CliDispatcher
{
    /// <summary>
    ///     Matches the source names of a request to the sources of the catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="names">The names the user gave.</param>
    /// <param name="failure">Receives the failure for the first unknown name.</param>
    /// <returns>The names spelled as the catalog spells them.</returns>
    private static IReadOnlyList<string> ResolveSources(HelpCatalog catalog, IReadOnlyList<string> names, out CliFailure? failure)
    {
        failure = null;
        var result = new List<string>();
        var known = catalog.Sources.Select(source => source.Name).ToList();
        foreach (var name in names)
        {
            var match = known.FirstOrDefault(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                failure = new CliFailure(
                    JsonDocumentWriter.NotFoundCode,
                    $"Unknown help source '{name}'.",
                    $"Known sources: {string.Join(", ", known)}.",
                    known);
                return [];
            }

            result.Add(match);
        }

        return result;
    }

    /// <summary>
    ///     Matches the tags of a request to the tags of the cards of a view.
    /// </summary>
    /// <remarks>
    ///     When no card of the view has a tag there is nothing to check against and nothing to find, so the result is
    ///     empty and is not a failure.
    /// </remarks>
    /// <param name="view">The catalog view.</param>
    /// <param name="tags">The tags the user gave.</param>
    /// <param name="failure">Receives the failure for the first unknown tag.</param>
    /// <returns>The tags spelled as the cards spell them.</returns>
    private static IReadOnlyList<string> ResolveTags(HelpCatalog view, IReadOnlyList<string> tags, out CliFailure? failure)
    {
        failure = null;
        var result = new List<string>();
        if (view.TagNames.Count == 0)
        {
            return result;
        }

        foreach (var tag in tags)
        {
            var match = view.TagNames.FirstOrDefault(candidate => string.Equals(candidate, tag, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                failure = new CliFailure(
                    JsonDocumentWriter.NotFoundCode,
                    $"Unknown tag '{tag}'.",
                    $"Known tags: {string.Join(", ", view.TagNames)}.",
                    view.TagNames);
                return [];
            }

            result.Add(match);
        }

        return result;
    }

    /// <summary>
    ///     Finds the card that the words of a request name.
    /// </summary>
    /// <remarks>
    ///     A path is strict: it walks names and aliases from the top. When a path of one word fails at the top and two
    ///     or more cards elsewhere have that word as their name or an alias, the word is reported as ambiguous with the
    ///     global ids of those cards, because the reader named real cards and only has to choose one; a word that one
    ///     card elsewhere has stays not found, with that card as the suggestion.
    /// </remarks>
    /// <param name="view">The catalog view.</param>
    /// <param name="words">The words of the path.</param>
    /// <param name="render">The render options of the request, for the width of the hint.</param>
    /// <param name="failure">Receives the failure when no card was found.</param>
    /// <returns>The card, or <see langword="null"/>.</returns>
    private HelpCard? FindCard(HelpCatalog view, IReadOnlyList<string> words, HelpRenderOptions render, out CliFailure? failure)
    {
        var resolution = view.Resolve(string.Join(' ', words));
        if (resolution.Card is not null)
        {
            failure = null;
            return resolution.Card;
        }

        var bare = words.Count == 1 && resolution.ParentId is null && resolution.UnknownSegment is not null
            && words[0].IndexOf('/') < 0;
        var named = bare ? view.FindByName(words[0]) : [];
        failure = named.Count >= 2
            ? CreateAmbiguousName(words[0], named.Select(card => card.Id).ToList(), render)
            : CreateNotFound(resolution, words, render);
        return null;
    }

    /// <summary>
    ///     Writes the failure for a bare name that several cards share, with their global ids.
    /// </summary>
    /// <param name="name">The name the user typed.</param>
    /// <param name="ids">The global ids of the cards that have the name or alias, shallowest first.</param>
    /// <param name="render">The render options of the request, for the width of the hint.</param>
    /// <returns>The failure.</returns>
    private static CliFailure CreateAmbiguousName(string name, IReadOnlyList<string> ids, HelpRenderOptions render)
    {
        return new CliFailure(
            JsonDocumentWriter.AmbiguousCode,
            $"The name '{name}' matches several help cards.",
            Wrap($"Use one of: {string.Join(", ", ids)}.", render, HintIndent),
            ids);
    }

    /// <summary>
    ///     Writes the failure for a path that names no card, with the closest name, the names that were valid, and how to
    ///     list them or search instead.
    /// </summary>
    /// <remarks>
    ///     The hint has one sentence per line, so that the suggestion stands out. When the suggestion is the longest valid
    ///     prefix of the path, the first line names its command and the words to leave out, and the line that tells how
    ///     to list the subtopics is left out, because its command is the same. The valid names are always listed, the
    ///     first ten of them followed by the count of the others, and the next line names what it lists and the command
    ///     that lists them all; the JSON candidates always hold every name. In the text format a sentence that is wider
    ///     than the width of the request continues on lines indented by two spaces. When the request looks like a question rather than a misspelled name
    ///     (several words, or one word with no close name other than its valid prefix), the search command carries those
    ///     words, quoted, so that it
    ///     can be run as written; otherwise it shows a placeholder.
    /// </remarks>
    /// <param name="resolution">The resolution that failed.</param>
    /// <param name="words">The words of the path that the user typed.</param>
    /// <param name="render">The render options of the request.</param>
    /// <returns>The failure.</returns>
    private CliFailure CreateNotFound(HelpPathResolution resolution, IReadOnlyList<string> words, HelpRenderOptions render)
    {
        var parent = resolution.ParentId;
        var message = parent is null
            ? $"Unknown help card '{resolution.UnknownSegment}'."
            : $"Unknown help card '{resolution.UnknownSegment}' under '{parent}'.";
        var candidates = resolution.ValidNames.Select(name => parent is null ? name : $"{parent}/{name}").ToList();

        var hint = new List<string>();
        var prefix = parent is not null && string.Equals(resolution.Suggestion, parent, StringComparison.Ordinal);
        if (prefix)
        {
            // The suggestion is the valid part of the path, so the hint names the words that took it astray
            hint.Add(HelpStrings.DidYouMeanWithout(CommandFor(parent!), string.Join(' ', resolution.Remainder)));
        }
        else if (resolution.Suggestion is not null)
        {
            // The suggestion is a card anywhere in the catalog, so it is named by the command that prints it
            hint.Add(HelpStrings.DidYouMean(CommandFor(resolution.Suggestion)));
        }

        // The valid prefix is not a close name, so a request that only reaches it is searched as written too
        var asQuestion = (words.Count >= 2 || (words.Count == 1 && (resolution.Suggestion is null || prefix)))
            && !words.Any(word => word.Contains('"', StringComparison.Ordinal));
        var search = HelpStrings.SearchCommand(
            HelpCommand,
            asQuestion ? string.Join(' ', words) : HelpStrings.SearchWordsPlaceholder);
        if (resolution.ValidNames.Count > 0)
        {
            hint.Add(HelpStrings.ValidNames(parent, resolution.ValidNames, MaxHintNames));

            // The command that lists the subtopics is the suggestion itself when the prefix is suggested
            if (!prefix)
            {
                var where = parent is null ? HelpCommand : CommandFor(parent);
                hint.Add(HelpStrings.ListHint(parent, where));
            }
        }
        else if (parent is not null)
        {
            hint.Add(HelpStrings.NoSubtopics(parent));
        }

        hint.Add(HelpStrings.SearchHint(search));

        return new CliFailure(
            JsonDocumentWriter.NotFoundCode,
            message,
            string.Join("\n", hint.Select(line => Wrap(line, render, HintIndent))),
            candidates);
    }

    /// <summary>
    ///     Gets the help command of the tool without a path, such as <c>tool help</c>, from the command template, so
    ///     that the list and search hints can be run as written with any template.
    /// </summary>
    /// <remarks>
    ///     The template is filled with an empty path and every run of spaces that the empty path leaves is collapsed,
    ///     so <c>{tool} man {path}</c> gives <c>tool man</c>.
    /// </remarks>
    private string HelpCommand => string.Join(' ', CommandFor(string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    ///     Prints one example of a card or of the cards below it.
    /// </summary>
    /// <param name="view">The catalog view.</param>
    /// <param name="card">The card to start at.</param>
    /// <param name="name">The example name, or <c>card#name</c>.</param>
    /// <param name="render">The render options.</param>
    /// <returns>The content of the example, the example document, or a failure.</returns>
    private CliOutcome ShowExample(HelpCatalog view, HelpCard card, string name, HelpRenderOptions render)
    {
        var matches = view.FindExamples(name, card.Id);
        if (matches.Count == 0)
        {
            return CliOutcome.Fail(CreateNoExample(view, card, name, render));
        }

        if (matches.Count > 1)
        {
            var choices = matches.Select(match => $"{match.CardId}#{match.Example.Name}").ToList();
            return CliOutcome.Fail(new CliFailure(
                JsonDocumentWriter.AmbiguousCode,
                $"The example name '{name}' matches several examples.",
                $"Use one of: {string.Join(", ", choices)}.",
                choices));
        }

        var owner = view.Find(matches[0].CardId)!;
        return CliOutcome.Success(view.RenderExample(owner, matches[0].Example.Name, render));
    }

    /// <summary>
    ///     Writes the failure for an example that does not exist, with the examples that do.
    /// </summary>
    /// <remarks>
    ///     The card's own examples are named alone and the examples of the cards below it by their qualified name
    ///     <c>card#name</c>, so that two cards below with an example of the same name are not listed as the same name
    ///     twice, and every name in the hint can be typed after <c>--example</c>. Like the names of a card that is not
    ///     found, the first ten names are listed and the others counted, and the next line tells how to list them all;
    ///     the JSON candidates always hold all of them.
    /// </remarks>
    /// <param name="view">The catalog view.</param>
    /// <param name="card">The card the search started at.</param>
    /// <param name="name">The name the user gave.</param>
    /// <param name="render">The render options of the request, for the width of the hint.</param>
    /// <returns>The failure.</returns>
    private CliFailure CreateNoExample(HelpCatalog view, HelpCard card, string name, HelpRenderOptions render)
    {
        var available = new List<HelpExampleReference>();
        Collect(view, card, available);
        var choices = available.Select(item => $"{item.CardId}#{item.Example.Name}").ToList();

        var hint = new List<string>();
        if (available.Count == 0)
        {
            hint.Add($"'{card.Id}' has no examples.");
        }
        else
        {
            var names = available
                .Select(item => item.CardId == card.Id ? item.Example.Name : $"{item.CardId}#{item.Example.Name}")
                .Distinct(StringComparer.Ordinal)
                .ToList();
            hint.Add(HelpStrings.ExampleNames(names, MaxHintNames));
            hint.Add(HelpStrings.ExamplesListHint(card.Id, $"{CommandFor(card.Id)} --examples"));
        }

        return new CliFailure(
            JsonDocumentWriter.NotFoundCode,
            $"The help card '{card.Id}' has no example '{name}'.",
            string.Join("\n", hint.Select(line => Wrap(line, render, HintIndent))),
            choices);
    }

    /// <summary>
    ///     Collects the examples of a card and of the cards below it, depth first.
    /// </summary>
    /// <param name="view">The catalog view.</param>
    /// <param name="card">The card.</param>
    /// <param name="result">Receives the examples.</param>
    private static void Collect(HelpCatalog view, HelpCard card, List<HelpExampleReference> result)
    {
        result.AddRange(card.Examples.Select(example => new HelpExampleReference(card.Id, example)));
        foreach (var child in view.GetChildren(card))
        {
            Collect(view, child, result);
        }
    }

    /// <summary>
    ///     Writes the command that prints a card, from the command template.
    /// </summary>
    /// <param name="id">The global id of the card.</param>
    /// <returns>The command.</returns>
    private string CommandFor(string id)
    {
        return _commandTemplate
            .Replace("{tool}", _options.ToolName)
            .Replace("{path}", id.Replace('/', ' '));
    }
}
