namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     The search members of the catalog: ranked search and suggestions for a word that was not found.
/// </summary>
/// <remarks>
///     The work is done by the search index of the Catalog subsystem. The index belongs to the frozen data and is built
///     on the first search; a view only decides which cards the search may return, so it never changes a ranking.
/// </remarks>
public sealed partial class HelpCatalog
{
    /// <summary>
    ///     Searches the visible cards for a query and ranks them.
    /// </summary>
    /// <remarks>
    ///     The query is split into words. For an English or neutral catalog, common words such as <c>how</c>,
    ///     <c>the</c>, and <c>between</c> are ignored and the forms of a word match each other (<c>suppressed</c> finds
    ///     <c>suppress</c>). A card scores for each word that matches its aliases, ids, example names, title, tags,
    ///     summary, headings, or body text, in falling weights, more for a whole word than for the start of a word, plus
    ///     a coverage bonus in proportion to the share of the words that matched, and more when the whole query is its
    ///     name. A word that at least five cards of the catalog, and more than half of them, carry (such as the main
    ///     noun of a tool) is common: it counts a quarter of its weight in the score and in the coverage bonus, unless
    ///     every word of the query is common. The whole catalog counts, not the view, so a view never changes a ranking.
    ///     A result is marked <see cref="HelpSearchResult.IsWeak"/> when no word that is not common matched its
    ///     metadata, so it was found only in its headings, its text, or by words most cards share, and also when it ranks
    ///     below a weak result, so the strong results are always the run at the top of the list. Results are ordered by
    ///     score, then by how near the card is to the top of its source, then by id;
    ///     <see cref="HelpSearchResult.IsWeak"/> does not change the order, so a weak card that matches every word can
    ///     come before cards that match only some words in their metadata (and those cards are then weak too), and
    ///     <see cref="HelpSearchOptions.MaxResults"/> keeps the best results whether or not they are weak. Scores only
    ///     compare the results of one search and may change between releases. The index is built once, on the first
    ///     search of the catalog or any of its views.
    /// </remarks>
    /// <param name="query">The words to search for. Must not be null; a query without a word gives no result.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <returns>At most <see cref="HelpSearchOptions.MaxResults"/> results, best first.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the options name a source that does not exist or a tag outside a closed tag vocabulary, or when
    ///     <see cref="HelpSearchOptions.MaxResults"/> is less than one.
    /// </exception>
    public IReadOnlyList<HelpSearchResult> Search(string query, HelpSearchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        options ??= new HelpSearchOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxResults, 1);

        // The restrictions are views, so the index scores only the cards that the restricted view shows
        var view = this;
        if (options.Sources is { Count: > 0 })
        {
            view = view.FilterSource(options.Sources);
        }

        if (options.Tags is { Count: > 0 })
        {
            view = view.Filter(options.Tags);
        }

        var results = Scope.Data.Search.Search(view.Scope.Cards, query);
        return CardNode.Freeze(results.Take(options.MaxResults));
    }

    /// <summary>
    ///     Suggests the names of visible cards that are close to a word that was not found.
    /// </summary>
    /// <remarks>
    ///     The candidates are the names, aliases, and ids of the visible cards. A candidate whose name or id segment the
    ///     word starts (<c>deliver</c> for <c>deliverables</c>, <c>vega</c> for <c>vega-lite</c>) comes first when the
    ///     word completes to at most three different names; then come the candidates whose case-insensitive Levenshtein
    ///     distance from the word is at most the larger of two and a third of the length of the word, the closest first.
    ///     Ties are in ordinal order.
    /// </remarks>
    /// <param name="word">The word that was not found. Must not be null.</param>
    /// <param name="maxCount">The most suggestions to return; 3 unless given. Must be at least one.</param>
    /// <returns>The suggestions, closest first; empty when none is close.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="word"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCount"/> is less than one.</exception>
    public IReadOnlyList<string> Suggest(string word, int maxCount = 3)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        var candidates = Scope.Cards.SelectMany(node => node.Aliases.Append(node.Name).Append(node.Id));
        return SearchIndex.Suggest(word, candidates, maxCount);
    }
}
