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
    ///     The most different words that a typed prefix may complete to and still rank ahead of the edit-distance
    ///     candidates.
    /// </summary>
    /// <remarks>
    ///     A prefix that completes to one word (<c>deliver</c> to <c>deliverables</c>) or a few is what the reader meant
    ///     far more often than a short word at a small edit distance (<c>seq</c> to <c>er</c>). A prefix that completes to
    ///     more words than one list of suggestions shows (the default of three) does not say which one was meant, so its
    ///     completions are left to the edit distance like any other candidate.
    /// </remarks>
    private const int PrefixCompletionLimit = 3;

    /// <summary>
    ///     The rank of an exact match of a name, alias, or id: the best suggestion.
    /// </summary>
    private const int ExactTier = 0;

    /// <summary>
    ///     The rank of a unique or near-unique prefix match: after the exact matches, ahead of every typo.
    /// </summary>
    private const int PrefixTier = 1;

    /// <summary>
    ///     The rank of a candidate within the accepted edit distance: a typo.
    /// </summary>
    private const int DistanceTier = 2;

    /// <summary>
    ///     Finds the candidates that are closest to a word.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A candidate is an exact match when it equals the word ignoring case. It is a prefix match when the word,
    ///         ignoring case, is the start of one of its <c>/</c>-separated segments and shorter than it, so
    ///         <c>deliver</c> finds <c>app/deliverables</c> and <c>vega</c> finds <c>vega-lite</c>; a word with
    ///         several segments, such as <c>mermaid/seq</c>, is a prefix match of a candidate with as many segments when
    ///         each of its segments starts the segment at the same place, so it finds <c>mermaid/sequence</c>. It
    ///         is a typo when its case-insensitive Levenshtein distance is at most the larger of two and a third of the
    ///         length of the word.
    ///     </para>
    ///     <para>
    ///         The prefix matches rank ahead of the typos only when the word completes to at most three different
    ///         segments (a unique or near-unique prefix); a prefix that completes to more says nothing about which one was
    ///         meant, so those candidates count only by their distance. The result is ordered by that rank (exact, prefix,
    ///         typo), then by distance, then, among the prefix matches, by the number of segments (the shortest name first),
    ///         and then by the candidate in ordinal order, and every spelling appears once.
    ///     </para>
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

        // Every candidate gets its distance and, when the word starts one of its segments, the segment it completes to;
        // a word with several segments completes a candidate of as many segments, one segment at a time
        var lower = word.Trim().ToLowerInvariant();
        var wordSegments = lower.Split('/');
        var scored = candidates
            .Distinct(StringComparer.Ordinal)
            .Select(candidate => (
                Candidate: candidate,
                Distance: AcceptedDistance(lower, candidate),
                Completion: wordSegments.Length > 1
                    ? IdCompletion(wordSegments, candidate)
                    : Completion(lower, candidate.ToLowerInvariant().Split('/'))))
            .ToList();

        // A prefix ranks ahead of the typos only when it is unique or near-unique
        var prefixes = UsablePrefixes(scored.Select(entry => entry.Completion));
        var found = new List<(int Tier, int Distance, int Segments, string Candidate)>();
        foreach (var (candidate, distance, completion) in scored)
        {
            var tier = Tier(distance, completion, prefixes);
            if (tier != int.MaxValue)
            {
                var segments = tier == PrefixTier ? candidate.Count(character => character == '/') : 0;
                found.Add((tier, tier == PrefixTier ? 0 : distance, segments, candidate));
            }
        }

        return CardNode.Freeze(found
            .OrderBy(entry => entry.Tier)
            .ThenBy(entry => entry.Distance)
            .ThenBy(entry => entry.Segments)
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
    ///         the larger of two and a third of its length). An exact name or alias of a card anywhere has distance zero
    ///         and wins.
    ///     </para>
    ///     <para>
    ///         A card is a prefix match when the failing segment is the start of its name or of one of its aliases (so
    ///         <c>mermaid flow</c> finds <c>mermaid/flowchart</c> and <c>deliver</c> finds
    ///         <c>app/deliverables</c>), or when the typed path has as many segments as its global or local id and
    ///         each typed segment is the start of the segment of the id at the same place (so <c>vega</c> finds the root
    ///         <c>vega-lite</c> but not <c>vega-lite/data</c>). Prefix matches rank after the exact matches and ahead of
    ///         every edit-distance candidate when the candidates complete the prefix to at most three different words (a
    ///         unique or near-unique prefix); otherwise they count only by their distance, like any other candidate. A
    ///         card that matches by no rule is left out.
    ///     </para>
    ///     <para>
    ///         The order is that rank (exact, prefix, typo), then distance ascending, then the cards at the level that
    ///         failed (the children of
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
        var typedSegments = typed.Split('/');
        var scored = new List<(CardNode Node, int Distance, string? Completion)>();
        foreach (var node in cards)
        {
            // The card whose children were searched is already named by the failure, so it is no suggestion
            if (string.Equals(node.Id, levelParentId, StringComparison.Ordinal))
            {
                continue;
            }

            // The name keys are compared with the failing segment, the id keys with the typed path
            var names = node.Aliases.Prepend(node.Name).ToList();
            var distance = names
                .Select(key => AcceptedDistance(word, key))
                .Concat([AcceptedDistance(typed, node.Id), AcceptedDistance(typed, node.LocalId)])
                .Min();
            var completion = names.Select(key => Completion(word, [key.ToLowerInvariant()])).FirstOrDefault(text => text is not null)
                ?? IdCompletion(typedSegments, node.Id)
                ?? IdCompletion(typedSegments, node.LocalId);
            scored.Add((node, distance, completion));
        }

        // A prefix ranks ahead of the typos only when it is unique or near-unique
        var prefixes = UsablePrefixes(scored.Select(entry => entry.Completion));
        var found = new List<(int Tier, int Distance, bool Sibling, int Depth, CardNode Node)>();
        foreach (var (node, distance, completion) in scored)
        {
            var tier = Tier(distance, completion, prefixes);
            if (tier == int.MaxValue)
            {
                continue;
            }

            var sibling = string.Equals(node.ParentId, levelParentId, StringComparison.Ordinal);
            var depth = node.Id.Count(character => character == '/');
            found.Add((tier, tier == PrefixTier ? 0 : distance, sibling, depth, node));
        }

        return CardNode.Freeze(found
            .OrderBy(entry => entry.Tier)
            .ThenBy(entry => entry.Distance)
            .ThenBy(entry => entry.Sibling ? 0 : 1)
            .ThenBy(entry => entry.Depth)
            .ThenBy(entry => entry.Node.Id, StringComparer.Ordinal)
            .Take(maxCount)
            .Select(entry => entry.Node));
    }

    /// <summary>
    ///     Finds the segment that a lower-case word is a strict prefix of.
    /// </summary>
    /// <param name="word">The lower-case word that was typed.</param>
    /// <param name="segments">The lower-case segments of a name, alias, or id.</param>
    /// <returns>The first segment that starts with the word and is longer than it, or <see langword="null"/>.</returns>
    private static string? Completion(string word, IReadOnlyList<string> segments)
    {
        return word.Length == 0
            ? null
            : segments.FirstOrDefault(segment => segment.Length > word.Length && segment.StartsWith(word, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Finds the last segment of an id that a typed path is a segment-wise prefix of.
    /// </summary>
    /// <remarks>
    ///     The path and the id must have the same number of segments, so a path names a card at its own depth and never
    ///     the children of the card it completes to; each typed segment must start the segment at the same place, and at
    ///     least one must be shorter than it, because a path equal to the id is an exact match.
    /// </remarks>
    /// <param name="typedSegments">The lower-case segments of the typed path.</param>
    /// <param name="id">The global or local id of a card.</param>
    /// <returns>The lower-case last segment of the id, or <see langword="null"/> when the path is no prefix of it.</returns>
    private static string? IdCompletion(string[] typedSegments, string id)
    {
        var idSegments = id.ToLowerInvariant().Split('/');
        if (idSegments.Length != typedSegments.Length)
        {
            return null;
        }

        var shorter = false;
        for (var index = 0; index < idSegments.Length; index++)
        {
            if (typedSegments[index].Length == 0 || !idSegments[index].StartsWith(typedSegments[index], StringComparison.Ordinal))
            {
                return null;
            }

            shorter |= typedSegments[index].Length < idSegments[index].Length;
        }

        return shorter ? idSegments[idSegments.Length - 1] : null;
    }

    /// <summary>
    ///     Gets the completions of a prefix that may rank ahead of the edit-distance candidates.
    /// </summary>
    /// <param name="completions">The completion of each candidate, or <see langword="null"/> for a candidate that is no prefix match.</param>
    /// <returns>
    ///     The different completions when there are at most <see cref="PrefixCompletionLimit"/> of them; empty when the
    ///     prefix completes to more, because it does not say which one was meant.
    /// </returns>
    private static HashSet<string> UsablePrefixes(IEnumerable<string?> completions)
    {
        var distinct = new HashSet<string>(completions.OfType<string>(), StringComparer.Ordinal);
        return distinct.Count <= PrefixCompletionLimit ? distinct : new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets the rank of a candidate: exact, prefix, typo, or not a suggestion.
    /// </summary>
    /// <param name="distance">The accepted distance, or <see cref="int.MaxValue"/> when it is too far.</param>
    /// <param name="completion">The word the typed prefix completes to, or <see langword="null"/>.</param>
    /// <param name="prefixes">The completions that may rank as prefix matches (see <see cref="UsablePrefixes"/>).</param>
    /// <returns>
    ///     <see cref="ExactTier"/>, <see cref="PrefixTier"/>, or <see cref="DistanceTier"/>; <see cref="int.MaxValue"/>
    ///     when the candidate is no suggestion.
    /// </returns>
    private static int Tier(int distance, string? completion, HashSet<string> prefixes)
    {
        if (distance == 0)
        {
            return ExactTier;
        }

        if (completion is not null && prefixes.Contains(completion))
        {
            return PrefixTier;
        }

        return distance == int.MaxValue ? int.MaxValue : DistanceTier;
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
