using System.Text;

namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     Resolves a path such as <c>requirements tags</c> to a card by walking names and aliases.
/// </summary>
/// <remarks>
///     <para>
///         A path is split on <c>/</c> and white space. The first segment must match the name or an alias of a
///         root, and each later segment the name or an alias of a child of the card found so far. Matching ignores
///         case and is strict: the unqualified local id of a card is not a path unless it is also the global id.
///     </para>
///     <para>
///         The walk goes through hidden cards, because a hidden parent does not hide its children, but a hidden
///         target is reported like an unknown one so a view never reveals a card it hides. The class is static and
///         stateless and therefore safe for concurrent use.
///     </para>
///     <para>
///         A failed walk suggests the global ids of the closest visible cards of the whole view, not only of the level
///         that failed, because a reader often types the name or alias of a card at the wrong level (see
///         <see cref="SearchIndex.SuggestCards"/>). A bare name that several cards share is found by
///         <see cref="FindByName"/>, so that a caller can report it as ambiguous instead of as unknown.
///     </para>
/// </remarks>
internal static class PathResolver
{
    /// <summary>
    ///     Finds the visible card a path names.
    /// </summary>
    /// <param name="scope">The scope that decides what is visible.</param>
    /// <param name="path">The path. Must not be null.</param>
    /// <returns>The card, or <see langword="null"/> when the path names nothing or a hidden card.</returns>
    public static CardNode? Find(CatalogScope scope, string path)
    {
        // A lookup that only wants the card does not rank suggestions
        return Resolve(scope, path, 0).Card;
    }

    /// <summary>
    ///     Resolves a path and, when it fails, says where and what would have been valid.
    /// </summary>
    /// <param name="scope">The scope that decides what is visible.</param>
    /// <param name="path">The path. Must not be null.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PathMatch Resolve(CatalogScope scope, string path)
    {
        return Resolve(scope, path, 1);
    }

    /// <summary>
    ///     Suggests the global ids of the visible cards closest to a path that names nothing.
    /// </summary>
    /// <remarks>
    ///     The ranking is that of <see cref="SearchIndex.SuggestCards"/> over the whole view, for the segment where the
    ///     walk failed; every suggestion is a global id that resolves as a path in the same view. A path that resolves
    ///     to a visible card, or an empty path, has no suggestions.
    /// </remarks>
    /// <param name="scope">The scope that decides what is visible. Must not be null.</param>
    /// <param name="path">The path. Must not be null.</param>
    /// <param name="maxCount">The most suggestions to return. Must be at least one.</param>
    /// <returns>The global ids, closest first; empty when none is close.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCount"/> is less than one.</exception>
    public static IReadOnlyList<string> Suggest(CatalogScope scope, string path, int maxCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        return Resolve(scope, path, maxCount).Suggestions;
    }

    /// <summary>
    ///     Finds the visible cards whose name or one of whose aliases equals a word, anywhere in the tree.
    /// </summary>
    /// <remarks>
    ///     A reader who knows a card by its name may not know where it is; this lookup answers "which cards are called
    ///     this", so that a caller can open the one card or list the several. The word is compared in Unicode form C and
    ///     ignoring case, like a path segment. The cards are ordered by global depth and then by global id in ordinal
    ///     order.
    /// </remarks>
    /// <param name="scope">The scope that decides what is visible. Must not be null.</param>
    /// <param name="name">The word. Must not be null.</param>
    /// <returns>The cards, shallowest first; empty when no visible card has the name or alias.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static IReadOnlyList<CardNode> FindByName(CatalogScope scope, string name)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(name);

        var normalized = Normalize(name.Trim());
        return CardNode.Freeze(scope.Cards
            .Where(node => IsNamed(node, normalized))
            .OrderBy(node => node.Id.Count(character => character == '/'))
            .ThenBy(node => node.Id, StringComparer.Ordinal));
    }

    /// <summary>
    ///     Resolves a path and, when it fails, ranks up to a number of suggestions.
    /// </summary>
    /// <param name="scope">The scope that decides what is visible.</param>
    /// <param name="path">The path.</param>
    /// <param name="maxSuggestions">The most suggestions to rank; zero ranks none.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    private static PathMatch Resolve(CatalogScope scope, string path, int maxSuggestions)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(path);

        var data = scope.Data;
        var segments = path.Split(['/', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var level = data.RootIds.Select(id => data.Find(id)!).ToList();
        CardNode? parent = null;
        CardNode? found = null;
        for (var index = 0; index < segments.Length; index++)
        {
            found = Match(level, segments[index]);
            if (found is null)
            {
                return Failure(scope, parent, segments, index, level, maxSuggestions);
            }

            parent = found;
            level = found.ChildIds.Select(id => data.Find(id)!).ToList();
        }

        // An empty path names nothing; a hidden target is reported like an unknown segment
        if (found is null)
        {
            return Failure(scope, null, segments, -1, data.RootIds.Select(id => data.Find(id)!).ToList(), maxSuggestions);
        }

        if (!scope.IsVisible(found.Id))
        {
            var foundParent = found.ParentId is null ? null : data.Find(found.ParentId);
            var siblings = foundParent is null
                ? data.RootIds.Select(id => data.Find(id)!).ToList()
                : foundParent.ChildIds.Select(id => data.Find(id)!).ToList();
            return Failure(scope, foundParent, segments, segments.Length - 1, siblings, maxSuggestions);
        }

        return new PathMatch(found, null, null, []);
    }

    /// <summary>
    ///     Builds a failed outcome.
    /// </summary>
    /// <param name="scope">The scope that decides what is visible.</param>
    /// <param name="parent">The card whose children were searched, or <see langword="null"/> at the top level.</param>
    /// <param name="segments">The segments of the path.</param>
    /// <param name="failed">The index of the segment that matched nothing, or -1 for an empty path.</param>
    /// <param name="level">The cards that were searched.</param>
    /// <param name="maxSuggestions">The most suggestions to rank; zero ranks none.</param>
    /// <returns>The outcome with the visible names of the searched level and the closest visible cards.</returns>
    private static PathMatch Failure(
        CatalogScope scope,
        CardNode? parent,
        IReadOnlyList<string> segments,
        int failed,
        IReadOnlyList<CardNode> level,
        int maxSuggestions)
    {
        // A hidden card is never pointed at: report the nearest visible ancestor of the failing parent
        var visibleParentId = parent;
        while (visibleParentId is not null && !scope.IsVisible(visibleParentId.Id))
        {
            visibleParentId = visibleParentId.ParentId is null ? null : scope.Data.Find(visibleParentId.ParentId);
        }

        var names = level.Where(node => scope.IsVisible(node.Id)).Select(node => node.Name).ToList();
        var segment = failed < 0 ? null : segments[failed];
        if (segment is null || maxSuggestions == 0)
        {
            return new PathMatch(null, visibleParentId?.Id, segment, names);
        }

        // The closest visible cards of the whole view, so a name typed at the wrong level still finds its card
        var typed = string.Join("/", segments.Take(failed + 1).Select(Normalize));
        var suggestions = SearchIndex.SuggestCards(scope.Cards, Normalize(segment), typed, parent?.Id, maxSuggestions)
            .Select(node => node.Id)
            .ToList();
        return new PathMatch(null, visibleParentId?.Id, segment, names, suggestions.FirstOrDefault())
        {
            Suggestions = suggestions,
        };
    }

    /// <summary>
    ///     Determines whether a card has a name or an alias equal to a normalized word, ignoring case.
    /// </summary>
    /// <param name="node">The card.</param>
    /// <param name="normalized">The word in Unicode form C.</param>
    /// <returns><see langword="true"/> when the name or an alias equals the word.</returns>
    private static bool IsNamed(CardNode node, string normalized)
    {
        return string.Equals(node.Name, normalized, StringComparison.OrdinalIgnoreCase)
            || node.Aliases.Any(alias => string.Equals(alias, normalized, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Finds the card at one level whose name or alias equals a segment.
    /// </summary>
    /// <param name="level">The cards to search.</param>
    /// <param name="segment">The segment.</param>
    /// <returns>The card, or <see langword="null"/>.</returns>
    private static CardNode? Match(IReadOnlyList<CardNode> level, string segment)
    {
        var normalized = Normalize(segment);
        return level.FirstOrDefault(node => IsNamed(node, normalized));
    }

    /// <summary>
    ///     Normalizes text to NFC, the form in which aliases are stored.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The normalized text, or the text itself when it is not valid Unicode.</returns>
    private static string Normalize(string text)
    {
        try
        {
            return text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }
}
