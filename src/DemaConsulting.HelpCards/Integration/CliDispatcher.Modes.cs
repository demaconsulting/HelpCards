using System.Text;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The answers of the modes of a help command: the index, a card, examples, one example, a search, and a list of the
///     cards that have a tag.
/// </summary>
internal sealed partial class CliDispatcher
{
    /// <summary>
    ///     Selects the answer of the mode of a request.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="request">The request.</param>
    /// <param name="render">The render options of the request.</param>
    /// <returns>The text to write or the failure.</returns>
    private CliOutcome Execute(HelpCatalog catalog, CliRequest request, HelpRenderOptions render)
    {
        // The sources of the request restrict every mode, so unknown names are reported before any work is done
        var sources = ResolveSources(catalog, request.Sources, out var sourceFailure);
        if (sourceFailure is not null)
        {
            return CliOutcome.Fail(sourceFailure);
        }

        var view = sources.Count == 0 ? catalog : catalog.FilterSource(sources);
        return request.Mode switch
        {
            CliMode.Index => CliOutcome.Success(RenderIndex(view, request, render)),
            CliMode.Search => Search(view, sources, request, render),
            CliMode.Tags => ListTagged(view, sources, request, render),
            _ => ShowCard(view, request, render),
        };
    }

    /// <summary>
    ///     Writes the index: the usage, the preamble, the sections of the tool, the topics, and the options.
    /// </summary>
    /// <param name="view">The catalog view.</param>
    /// <param name="request">The request.</param>
    /// <param name="render">The render options.</param>
    /// <returns>The document.</returns>
    private string RenderIndex(HelpCatalog view, CliRequest request, HelpRenderOptions render)
    {
        // Only the roots are listed unless the whole tree was asked for
        var depth = request.All ? int.MaxValue : 0;
        if (request.Format == HelpFormat.Json)
        {
            return view.RenderIndex(render, depth, _options.UsageLines);
        }

        var blocks = new List<string>();
        if (_options.UsageLines is { Count: > 0 } usage)
        {
            blocks.Add("Usage:\n" + string.Join("\n", usage.Select(line => "  " + line)));
        }

        if (!string.IsNullOrWhiteSpace(_options.IndexPreamble))
        {
            blocks.Add(_options.IndexPreamble);
        }

        foreach (var section in _options.IndexSections ?? [])
        {
            blocks.Add(string.Join("\n", section.Lines.Select(line => "  " + line).Prepend(section.Heading)));
        }

        blocks.Add(HelpStrings.TopicsHeading(CommandFor(TopicPlaceholder)) + "\n" + view.RenderIndex(CreatePathOptions(render), depth));

        // One line of every option, so a person sees how to search, list, and format without asking for usage
        var options = $"{HelpStrings.Label(HelpStrings.OptionsLabel, false)} "
            + string.Join(", ", CliArgumentParser.GetOptionsUsage(_options.EnableLanguageOption));
        blocks.Add(Wrap(options, render, "  "));
        return string.Join("\n\n", blocks);
    }

    /// <summary>
    ///     Creates the render options of the topics of the index and of the search results: those of the request, with
    ///     each card written as the path a person types after the help command instead of the whole command.
    /// </summary>
    /// <remarks>
    ///     The heading of the list shows the command once; repeating it on every line only pushed the summaries to the
    ///     right, to about 36 columns at a width of 80. The path can be typed as it is, because a path may separate its
    ///     segments with spaces.
    /// </remarks>
    /// <param name="render">The render options of the request.</param>
    /// <returns>The options.</returns>
    private static HelpRenderOptions CreatePathOptions(HelpRenderOptions render)
    {
        return new HelpRenderOptions
        {
            Format = render.Format,
            LinkStyle = render.LinkStyle,
            CommandTemplate = "{path}",
#if NET
            JsonEnvelope = render.JsonEnvelope,
#endif
            Width = render.Width,
            IncludeTags = render.IncludeTags,
            IncludeAliases = render.IncludeAliases,
        };
    }

    /// <summary>
    ///     Wraps one generated line at the width of the text format, or leaves it on one line in Markdown.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="render">The render options of the request.</param>
    /// <param name="hangingIndent">The indent of the lines after the first.</param>
    /// <returns>The wrapped text without a trailing line feed.</returns>
    private static string Wrap(string text, HelpRenderOptions render, string hangingIndent)
    {
        var builder = new StringBuilder();
        TextWrapper.Append(builder, text, WrapWidth(render), string.Empty, hangingIndent);
        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>
    ///     Gets the width at which the helper wraps the lines it writes itself: the width of the text format, and 0
    ///     (no wrapping) for Markdown and JSON.
    /// </summary>
    /// <param name="render">The render options of the request.</param>
    /// <returns>The width.</returns>
    private static int WrapWidth(HelpRenderOptions render)
    {
        return render.Format == HelpFormat.Text ? render.Width : 0;
    }

    /// <summary>
    ///     Answers a search.
    /// </summary>
    /// <remarks>
    ///     In text and Markdown the results are listed as paths under the heading
    ///     <c>Help cards matching '{query}' ({command}):</c>, like the topics of the index, in rank order, with the weak
    ///     results that rank after the last strong result under <c>Possibly related:</c>; when every result is weak, a
    ///     blank line follows the heading and the list is headed <c>No strong matches; possibly related:</c>. JSON keeps
    ///     the full command of every result. A search that finds nothing is one sentence without a heading.
    /// </remarks>
    /// <param name="view">The catalog view, restricted to the sources of the request.</param>
    /// <param name="sources">The source names of the request, spelled as the catalog spells them.</param>
    /// <param name="request">The request.</param>
    /// <param name="render">The render options.</param>
    /// <returns>The results as text or JSON.</returns>
    private CliOutcome Search(HelpCatalog view, IReadOnlyList<string> sources, CliRequest request, HelpRenderOptions render)
    {
        var tags = ResolveTags(view, request.Tags, out var tagFailure);
        if (tagFailure is not null)
        {
            return CliOutcome.Fail(tagFailure);
        }

        // Tags that nobody uses cannot match, whether or not the catalog has a vocabulary
        var results = request.Tags.Count > 0 && tags.Count == 0
            ? []
            : view.Search(request.Name!, new HelpSearchOptions { Tags = tags, Sources = sources });
        if (request.Format == HelpFormat.Json || results.Count == 0)
        {
            return CliOutcome.Success(view.RenderSearch(request.Name!, results, render));
        }

        var list = view.RenderSearch(request.Name!, results, CreatePathOptions(render));
        // The command in parentheses is one word, so the heading never breaks inside it
        var heading = new StringBuilder();
        TextWrapper.AppendWords(heading, HelpStrings.SearchHeadingWords(request.Name!, CommandFor(TopicPlaceholder)), WrapWidth(render), string.Empty, HintIndent);

        // A list of weak results only starts with its own label line, which a blank line sets apart from the heading
        if (results.All(result => result.IsWeak))
        {
            heading.Append('\n');
        }

        return CliOutcome.Success(heading + list);
    }

    /// <summary>
    ///     Lists the cards that have any of the tags.
    /// </summary>
    /// <param name="view">The catalog view, restricted to the sources of the request.</param>
    /// <param name="sources">The source names of the request, spelled as the catalog spells them.</param>
    /// <param name="request">The request.</param>
    /// <param name="render">The render options.</param>
    /// <returns>The list as text or JSON.</returns>
    private static CliOutcome ListTagged(HelpCatalog view, IReadOnlyList<string> sources, CliRequest request, HelpRenderOptions render)
    {
        var tags = ResolveTags(view, request.Tags, out var tagFailure);
        if (tagFailure is not null)
        {
            return CliOutcome.Fail(tagFailure);
        }

        IReadOnlyList<HelpCard> cards = tags.Count == 0 ? [] : view.Filter(tags).Cards;
        return CliOutcome.Success(view.RenderCardList(cards, tags, sources, render));
    }

    /// <summary>
    ///     Answers the modes that start at a card: the card itself, its examples, or one example.
    /// </summary>
    /// <param name="view">The catalog view.</param>
    /// <param name="request">The request.</param>
    /// <param name="render">The render options.</param>
    /// <returns>The document or the failure.</returns>
    private CliOutcome ShowCard(HelpCatalog view, CliRequest request, HelpRenderOptions render)
    {
        var card = FindCard(view, request.Path, out var failure);
        if (card is null)
        {
            return CliOutcome.Fail(failure!);
        }

        return request.Mode switch
        {
            CliMode.Examples => CliOutcome.Success(view.RenderExamples(card, render)),
            CliMode.Example => ShowExample(view, card, request.Name!, render),
            _ => CliOutcome.Success(view.Render(card, render)),
        };
    }
}
