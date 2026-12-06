namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     The suggestion part of the search index: the closest names to a word that was not found.
/// </summary>
internal sealed partial class SearchIndex
{
    /// <summary>
    ///     The distance that is always accepted, however short the word is.
    /// </summary>
    private const int MinimumAcceptedDistance = 2;

    /// <summary>
    ///     The divisor of the length of a word that gives the accepted distance of a longer word.
    /// </summary>
    private const int LengthDivisor = 3;

    /// <summary>
    ///     Finds the candidates that are closest to a word.
    /// </summary>
    /// <remarks>
    ///     The distance is the case-insensitive Levenshtein distance. A candidate is accepted when its distance is at
    ///     most the larger of two and a third of the length of the word. The result is ordered by distance and then by
    ///     the candidate in ordinal order, and every spelling appears once.
    /// </remarks>
    /// <param name="word">The word that was not found. Must not be null.</param>
    /// <param name="candidates">The names, aliases, and ids to choose from. Must not be null.</param>
    /// <param name="maxCount">The most suggestions to return. Must be at least one.</param>
    /// <returns>The suggestions, closest first; empty when none is close enough.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="word"/> or <paramref name="candidates"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCount"/> is less than one.</exception>
    public static IReadOnlyList<string> Suggest(string word, IEnumerable<string> candidates, int maxCount)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);

        var lower = word.Trim().ToLowerInvariant();
        var found = new List<(int Distance, string Candidate)>();
        foreach (var candidate in candidates.Distinct(StringComparer.Ordinal))
        {
            var distance = AcceptedDistance(lower, candidate);
            if (distance != int.MaxValue)
            {
                found.Add((distance, candidate));
            }
        }

        return CardNode.Freeze(found
            .OrderBy(entry => entry.Distance)
            .ThenBy(entry => entry.Candidate, StringComparer.Ordinal)
            .Take(maxCount)
            .Select(entry => entry.Candidate));
    }

    /// <summary>
    ///     Ranks the cards of a whole catalog view by how close they are to a path that named nothing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A reader who types a name at the wrong level (an alias of a card two levels down, or the leaf name of a
    ///         card without its parent) means a card that exists elsewhere, so every given card is a candidate, not only
    ///         the cards at the level where the walk failed. Each card has two kinds of keys: its name and its aliases,
    ///         compared with the segment that failed, and its global id and local id, compared with the path typed up to
    ///         that segment with its segments joined by <c>/</c>. The distance of a card is the smallest distance of a key
    ///         that the rule of <see cref="Suggest"/> accepts for the compared text (case-insensitive Levenshtein, at most
    ///         the larger of two and a third of its length); a card with no accepted key is left out. An exact name or
    ///         alias of a card anywhere has distance zero and wins.
    ///     </para>
    ///     <para>
    ///         The order is distance ascending, then the cards at the level that failed (the children of
    ///         <paramref name="levelParentId"/>, or the roots when it is <see langword="null"/>) before the others, then
    ///         global depth ascending, then global id in ordinal order, so the result is complete and deterministic. The
    ///         caller passes only the cards a view shows, so a hidden card is never suggested, and chooses the candidates
    ///         (the path resolver passes the whole view at the top level and the subtree of the valid prefix below it);
    ///         the card whose children were searched is left out, because the failure already names it.
    ///     </para>
    /// </remarks>
    /// <param name="cards">The visible candidate cards to choose from. Must not be null.</param>
    /// <param name="segment">The segment that matched nothing. Must not be null.</param>
    /// <param name="path">The path typed up to and including that segment, segments joined by <c>/</c>. Must not be null.</param>
    /// <param name="levelParentId">The global id of the card whose children were searched, or <see langword="null"/> for the roots.</param>
    /// <param name="maxCount">The most cards to return. Must be at least one.</param>
    /// <returns>The closest cards, best first; empty when none is close.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cards"/>, <paramref name="segment"/>, or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCount"/> is less than one.</exception>
    public static IReadOnlyList<CardNode> SuggestCards(
        IEnumerable<CardNode> cards,
        string segment,
        string path,
        string? levelParentId,
        int maxCount)
    {
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);

        var word = segment.Trim().ToLowerInvariant();
        var typed = path.Trim().ToLowerInvariant();
        var found = new List<(int Distance, bool Sibling, int Depth, CardNode Node)>();
        foreach (var node in cards)
        {
            // The card whose children were searched is already named by the failure, so it is no suggestion
            if (string.Equals(node.Id, levelParentId, StringComparison.Ordinal))
            {
                continue;
            }

            // The name keys are compared with the failing segment, the id keys with the typed path
            var distance = node.Aliases.Prepend(node.Name)
                .Select(key => AcceptedDistance(word, key))
                .Concat([AcceptedDistance(typed, node.Id), AcceptedDistance(typed, node.LocalId)])
                .Min();
            if (distance == int.MaxValue)
            {
                continue;
            }

            var sibling = string.Equals(node.ParentId, levelParentId, StringComparison.Ordinal);
            var depth = node.Id.Count(character => character == '/');
            found.Add((distance, sibling, depth, node));
        }

        return CardNode.Freeze(found
            .OrderBy(entry => entry.Distance)
            .ThenBy(entry => entry.Sibling ? 0 : 1)
            .ThenBy(entry => entry.Depth)
            .ThenBy(entry => entry.Node.Id, StringComparer.Ordinal)
            .Take(maxCount)
            .Select(entry => entry.Node));
    }

    /// <summary>
    ///     Computes the distance between lower-case text and a key when the rule of <see cref="Suggest"/> accepts it.
    /// </summary>
    /// <remarks>
    ///     A key whose length differs by more than the accepted distance cannot be close, so the work is skipped.
    /// </remarks>
    /// <param name="text">The lower-case text that was typed.</param>
    /// <param name="key">The name, alias, or id to compare it with.</param>
    /// <returns>The distance, or <see cref="int.MaxValue"/> when it is above the accepted distance for the text.</returns>
    private static int AcceptedDistance(string text, string key)
    {
        var accepted = Math.Max(MinimumAcceptedDistance, text.Length / LengthDivisor);
        var other = key.ToLowerInvariant();
        if (Math.Abs(other.Length - text.Length) > accepted)
        {
            return int.MaxValue;
        }

        var distance = Distance(text, other, accepted);
        return distance <= accepted ? distance : int.MaxValue;
    }

    /// <summary>
    ///     Computes the Levenshtein distance between two strings, giving up early once it exceeds a limit.
    /// </summary>
    /// <param name="first">The first string.</param>
    /// <param name="second">The second string.</param>
    /// <param name="limit">The distance above which the exact value does not matter.</param>
    /// <returns>The distance, or a value above <paramref name="limit"/> when the distance exceeds it.</returns>
    private static int Distance(string first, string second, int limit)
    {
        var previous = new int[second.Length + 1];
        var current = new int[second.Length + 1];
        for (var column = 0; column <= second.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= first.Length; row++)
        {
            current[0] = row;
            var rowMinimum = current[0];
            for (var column = 1; column <= second.Length; column++)
            {
                var cost = first[row - 1] == second[column - 1] ? 0 : 1;
                current[column] = Math.Min(Math.Min(previous[column] + 1, current[column - 1] + 1), previous[column - 1] + cost);
                rowMinimum = Math.Min(rowMinimum, current[column]);
            }

            // The smallest value of a row never decreases, so a row above the limit settles the result
            if (rowMinimum > limit)
            {
                return limit + 1;
            }

            (previous, current) = (current, previous);
        }

        return previous[second.Length];
    }
}
