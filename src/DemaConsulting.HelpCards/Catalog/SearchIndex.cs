using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     The search index of a catalog: the tokens of every card by field, and the scoring that ranks cards for a query.
/// </summary>
/// <remarks>
///     <para>
///         An index is built once for the frozen data of a catalog, on the first search, and then only read, so any
///         number of threads and any number of views can use it. A view does not own an index: it passes the cards it
///         shows and the index scores exactly those. The tokens of each field are kept sorted and distinct, so a query
///         word is looked up by binary search and the text of a card is never scanned again after the build.
///     </para>
///     <para>
///         A query is split into lower-case tokens of letters and digits. When the culture of the catalog is English
///         or neutral, the stop words are dropped from the query (unless it has nothing else) and the query and the
///         cards are stemmed by the same light English rules, so <c>suppressed</c> finds <c>suppress</c>; the tokens
///         left are the significant words of the query. For each token the best score of any field counts: an exact
///         match of a field token scores more than a prefix match, and the fields are ranked alias, local id, example
///         name, title, tag, summary, heading, and body, so a word of the title or an alias always outranks the same
///         word in the body. The sum of the tokens is raised by a coverage bonus of 50 times the fraction of the
///         tokens that matched, rounded down (50 for a card that matched every token, so a one-word query scores as
///         if the bonus were all or nothing), and by 100 when the whole query equals an id, a name, or an alias of
///         the card. The coverage bonus is fractional rather than all or nothing so that a card named by most words
///         of a question is not outranked by a card that happens to contain every word somewhere in its body.
///     </para>
///     <para>
///         Words that most cards of the catalog share, such as the main noun of a tool, say little about which card a
///         question is about. A token is common when at least five cards of the catalog data, and more than half of
///         them, carry it in any field (by the same exact or prefix rule as the scoring; the whole catalog counts, not
///         the view, so a view never changes a ranking). A common token counts a quarter of its field score, rounded
///         down, and a quarter of the share of a discriminating token in the coverage bonus, which becomes
///         <c>50 * matched weight / total weight</c> with weight 1 for a common token and 4 for any other. When every
///         token of the query is common, none is treated as common, so a one-word query and a query without common
///         words score exactly as before the rule. A catalog of fewer than five cards has no common words.
///     </para>
///     <para>
///         A result is weak when no discriminating token of the query (a token that is not common) matched any
///         metadata field (alias, id, example name, title, tag, or summary), so that the card was found only by its
///         headings, its body, or words that most cards share: the card may be related, but it is not about the query.
///         A card that matched only some tokens is not weak when a discriminating one matched its metadata; it only
///         scores less. A metadata match counts even when a heading or the body scored more for the same token, so an
///         exact heading word never hides a prefix of the summary. The weak flag is a label, not a rank: the results
///         are ordered by score alone, so a weak card that matches every word of the query can rank above a card
///         whose metadata matched one of them. Such a card, and every result below the first weak one, is marked weak
///         too, so the strong results are always the run at the top of the rank order and a list can show them first
///         and the possibly related ones after them without reordering anything.
///     </para>
/// </remarks>
internal sealed partial class SearchIndex
{
    /// <summary>
    ///     The names of the indexed fields in the fixed order in which matches are reported.
    /// </summary>
    private static readonly string[] FieldNames = ["alias", "id", "example", "title", "tag", "summary", "heading", "body"];

    /// <summary>
    ///     The score of an exact token match in each field, in the order of <see cref="FieldNames"/>.
    /// </summary>
    private static readonly int[] ExactScores = [40, 40, 25, 30, 20, 10, 8, 4];

    /// <summary>
    ///     The score of a prefix match in each field, in the order of <see cref="FieldNames"/>; zero for no prefix match.
    /// </summary>
    private static readonly int[] PrefixScores = [20, 20, 12, 15, 0, 5, 4, 2];

    /// <summary>
    ///     The index of the first field that only gives a weak match; this field and the ones after it are the headings
    ///     and the body, which are reported only for a token that matched nowhere better.
    /// </summary>
    private const int FirstWeakField = 6;

    /// <summary>
    ///     The index of the heading field in <see cref="FieldNames"/>.
    /// </summary>
    private const int HeadingField = 6;

    /// <summary>
    ///     The index of the body field in <see cref="FieldNames"/>.
    /// </summary>
    private const int BodyField = 7;

    /// <summary>
    ///     The least length of a query token that may match as a prefix.
    /// </summary>
    private const int MinimumPrefixLength = 3;

    /// <summary>
    ///     The coverage bonus of a card that matched every token of the query; a card that matched a part of the
    ///     tokens gains the same part of it, rounded down.
    /// </summary>
    private const int CoverageBonus = 50;

    /// <summary>
    ///     The bonus when the whole query equals an id, a name, or an alias of the card.
    /// </summary>
    private const int WholeQueryBonus = 100;

    /// <summary>
    ///     The least number of cards that carry a word before it can be common.
    /// </summary>
    private const int CommonMinimumCards = 5;

    /// <summary>
    ///     The weight of a common word: a quarter of <see cref="DiscriminatingWeight"/>.
    /// </summary>
    private const int CommonWeight = 1;

    /// <summary>
    ///     The weight of a word that is not common; field scores are scaled by <c>weight / DiscriminatingWeight</c>.
    /// </summary>
    private const int DiscriminatingWeight = 4;

    /// <summary>
    ///     The indexed cards by global id.
    /// </summary>
    private readonly Dictionary<string, IndexedCard> _cards;

    /// <summary>
    ///     Whether the English stop words and stemming rules apply.
    /// </summary>
    private readonly bool _english;

    /// <summary>
    ///     Creates an index over the cards of the data.
    /// </summary>
    /// <param name="data">The data. Must not be null.</param>
    private SearchIndex(CatalogData data)
    {
        // The stop words and the stemming rules are English; other cultures keep their words as they are written
        var language = data.Culture.TwoLetterISOLanguageName;
        _english = language.Length == 0 || language == "iv" || string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
        _cards = data.Cards.ToDictionary(node => node.Id, node => Index(node), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Builds the index of the data.
    /// </summary>
    /// <param name="data">The data. Must not be null.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    public static SearchIndex Build(CatalogData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new SearchIndex(data);
    }

    /// <summary>
    ///     Ranks cards for a query.
    /// </summary>
    /// <remarks>
    ///     The common words of the query are found once per search over every card of the catalog (see the class
    ///     remarks), which about doubles the cost of a search; it stays linear in the cards and reads only the index.
    /// </remarks>
    /// <param name="cards">The cards to search, in any order. Must not be null.</param>
    /// <param name="query">The query. Must not be null.</param>
    /// <returns>
    ///     The cards with a score above zero by score descending, then local depth ascending, then global id in ordinal
    ///     order, each marked weak or not, every result after the first weak one weak; empty when the query has no token.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public IReadOnlyList<HelpSearchResult> Search(IEnumerable<CardNode> cards, string query)
    {
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(query);

        // A repeated word must not count twice
        var tokens = TokenizeQuery(query);
        if (tokens.Count == 0)
        {
            return [];
        }

        // The weights depend on the whole catalog, never on the view, so a view never changes a ranking
        var whole = NormalizeWholeQuery(query);
        var weights = Weights(tokens);
        var scored = new List<(HelpSearchResult Result, int Depth)>();
        foreach (var node in cards)
        {
            var indexed = _cards[node.Id];
            var result = Score(indexed, tokens, weights, whole);
            if (result is not null)
            {
                scored.Add((result, indexed.Depth));
            }
        }

        // The score alone orders the results; the weak flag is a label and never moves a result
        var ordered = scored
            .OrderByDescending(entry => entry.Result.Score)
            .ThenBy(entry => entry.Depth)
            .ThenBy(entry => entry.Result.Id, StringComparer.Ordinal)
            .Select(entry => entry.Result);
        return CardNode.Freeze(DemoteAfterFirstWeak(ordered));
    }

    /// <summary>
    ///     Marks every result after the first weak one as weak, so the strong results are a run at the top of the list.
    /// </summary>
    /// <remarks>
    ///     A result is strong only when a discriminating word of the query matched its metadata and no weak result ranks
    ///     above it. A card that a weak card outranks matched the query worse than a card that was found only in its text
    ///     (often through a generic word such as <c>find</c> or <c>draw</c>), so presenting it as a strong answer under a
    ///     weak one would mislead. With this rule the results keep their rank order and still split cleanly into the
    ///     strong answers followed by the possibly related leads, and the text, Markdown, and JSON forms agree.
    /// </remarks>
    /// <param name="ordered">The results in rank order.</param>
    /// <returns>The same results in the same order, with every result after the first weak one marked weak.</returns>
    private static IEnumerable<HelpSearchResult> DemoteAfterFirstWeak(IEnumerable<HelpSearchResult> ordered)
    {
        var weakSeen = false;
        foreach (var result in ordered)
        {
            weakSeen |= result.IsWeak;
            yield return weakSeen && !result.IsWeak ? result with { IsWeak = true } : result;
        }
    }

    /// <summary>
    ///     Splits text into lower-case tokens of letters and digits without any stemming.
    /// </summary>
    /// <remarks>
    ///     The text is first brought to Unicode normalization form KC (see <see cref="Normalize"/>) and then read by
    ///     Unicode scalar value, not by UTF-16 code unit, so a letter outside the Basic Multilingual Plane is one letter
    ///     of a word. A token is a run of letters and digits; a combining mark inside a word belongs to it. Each letter
    ///     is lower-cased by the invariant culture, so the tokens do not depend on the culture of the machine.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <returns>The tokens in order.</returns>
    private static IEnumerable<string> Split(string text)
    {
#if NET
        var builder = new StringBuilder();
        foreach (var rune in Normalize(text).EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || (builder.Length > 0 && IsCombiningMark(rune)))
            {
                var lower = Rune.ToLowerInvariant(rune);
                if (lower.IsBmp)
                {
                    builder.Append((char)lower.Value);
                }
                else
                {
                    builder.Append(lower.ToString());
                }
            }
            else if (builder.Length > 0)
            {
                yield return builder.ToString();
                builder.Clear();
            }
        }

        if (builder.Length > 0)
        {
            yield return builder.ToString();
        }
#else
        return SplitByScalar(Normalize(text));
#endif
    }

#if !NET
    /// <summary>
    ///     Splits normalized text into tokens as <see cref="Split"/> does on .NET 8 and later, for .NET Standard 2.0,
    ///     which has no <c>Rune</c>.
    /// </summary>
    /// <remarks>
    ///     The text is read by scalar value: a surrogate pair (<see cref="char.IsSurrogatePair(string, int)"/>) is one
    ///     scalar, classified (<see cref="char.IsLetterOrDigit(string, int)"/> and the Unicode category of the pair)
    ///     and lower-cased as a whole, and a lone surrogate reads as the replacement character, a symbol that ends a
    ///     word, as <c>EnumerateRunes</c> reads it. A scalar of the Basic Multilingual Plane is classified and
    ///     lower-cased with the <see cref="char"/> methods, which follow the same invariant rules as those of
    ///     <c>Rune</c>.
    /// </remarks>
    /// <param name="normalized">The text in normalization form KC.</param>
    /// <returns>The tokens in order.</returns>
    private static IEnumerable<string> SplitByScalar(string normalized)
    {
        var builder = new StringBuilder();
        var index = 0;
        while (index < normalized.Length)
        {
            var character = normalized[index];
            var pair = char.IsSurrogatePair(normalized, index);
            var lone = !pair && char.IsSurrogate(character);
            var letterOrDigit = !lone && char.IsLetterOrDigit(normalized, index);
            if (letterOrDigit || (builder.Length > 0 && !lone && IsCombiningMark(CharUnicodeInfo.GetUnicodeCategory(normalized, index))))
            {
                if (pair)
                {
                    builder.Append(char.ConvertFromUtf32(char.ConvertToUtf32(normalized, index)).ToLowerInvariant());
                }
                else
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
            }
            else if (builder.Length > 0)
            {
                yield return builder.ToString();
                builder.Clear();
            }

            index += pair ? 2 : 1;
        }

        if (builder.Length > 0)
        {
            yield return builder.ToString();
        }
    }

    /// <summary>
    ///     Determines whether a Unicode category is a combining mark, which belongs to the word it follows.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns><see langword="true"/> for a non-spacing, spacing, or enclosing mark.</returns>
    private static bool IsCombiningMark(UnicodeCategory category)
    {
        return category is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
    }
#endif

    /// <summary>
    ///     Brings text to Unicode normalization form KC, the one form in which the cards and the queries are compared.
    /// </summary>
    /// <remarks>
    ///     Form KC composes a letter and its combining accent into one character, so <c>cafe</c> with a combining acute
    ///     accent equals <c>café</c> typed with the precomposed letter, and it also folds compatibility characters
    ///     such as full-width letters and digits and ligatures to the plain characters a reader types. Only the index
    ///     and the queries are normalized; the cards are shown as written. ASCII text is already normalized and is
    ///     returned as it is; text that cannot be normalized, such as a lone surrogate, is searched as written. Form KC is
    ///     chosen over form C because a search should not depend on how a character was encoded or typed; letters are
    ///     then lower-cased by the invariant culture, a simple case mapping that is the same on every machine (full
    ///     case folding, such as <c>ß</c> to <c>ss</c>, is not available in the base class library).
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <returns>The normalized text.</returns>
    private static string Normalize(string text)
    {
#if NET
        if (Ascii.IsValid(text))
#else
        if (text.All(character => character <= '\u007F'))
#endif
        {
            return text;
        }

        try
        {
            return text.Normalize(NormalizationForm.FormKC);
        }
        catch (Exception exception) when (exception is ArgumentException or PlatformNotSupportedException)
        {
            // Invalid UTF-16, or a runtime without normalization data, leaves the text as it is written
            return text;
        }
    }

#if NET
    /// <summary>
    ///     Determines whether a Unicode scalar value is a combining mark, which belongs to the word it follows.
    /// </summary>
    /// <param name="rune">The scalar value.</param>
    /// <returns><see langword="true"/> for a non-spacing, spacing, or enclosing mark.</returns>
    private static bool IsCombiningMark(Rune rune)
    {
        return Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
    }
#endif

    /// <summary>
    ///     Brings a query into the form in which ids are compared: lower case, with every run of spaces and slashes
    ///     replaced by one slash and no slash at either end.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The normalized query.</returns>
    private static string NormalizeWholeQuery(string query)
    {
        var builder = new StringBuilder();
        foreach (var character in Normalize(query).ToLowerInvariant())
        {
            if (character is ' ' or '/' or '\t' or '\r' or '\n')
            {
                if (builder.Length > 0 && builder[^1] != '/')
                {
                    builder.Append('/');
                }
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString().TrimEnd('/');
    }

    /// <summary>
    ///     Splits the text of a card into tokens and stems them by the rules of the culture.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The tokens in order.</returns>
    private IEnumerable<string> Tokenize(string text)
    {
        return _english ? Split(text).Select(Stem) : Split(text);
    }

    /// <summary>
    ///     Splits a query into its distinct tokens: without the stop words, unless the query has nothing else, and
    ///     stemmed by the same rules as the cards.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The distinct tokens in order of first appearance; empty when the query has no word.</returns>
    private List<string> TokenizeQuery(string query)
    {
        var words = Split(query).ToList();
        if (!_english)
        {
            return words.Distinct(StringComparer.Ordinal).ToList();
        }

        // A query of stop words only is still searched for, so "do" can find a card about "do"
        var content = words.Where(word => !IsStopWord(word)).ToList();
        if (content.Count > 0)
        {
            words = content;
        }

        return words.Select(Stem).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    ///     Reads the fields of a card into an indexed card.
    /// </summary>
    /// <param name="node">The card.</param>
    /// <returns>The indexed card.</returns>
    private IndexedCard Index(CardNode node)
    {
        // The body is split once into the text of its headings and the rest; example descriptions count as body
        var (headings, body) = SplitBody(node);
        foreach (var example in node.Examples)
        {
            body.Append(example.Description).Append('\n');
        }

        // The local id has no mount prefix, so the name of a mount does not boost the cards below it
        var fields = new[]
        {
            Sorted(node.Aliases.SelectMany(Tokenize)),
            Sorted(Tokenize(node.LocalId)),
            Sorted(node.Examples.SelectMany(example => Tokenize(example.Name))),
            Sorted(Tokenize(node.Title)),
            Sorted(node.Tags.SelectMany(Tokenize)),
            Sorted(Tokenize(node.Summary)),
            Sorted(Tokenize(headings.ToString())),
            Sorted(Tokenize(body.ToString())),
        };
        var names = new List<string> { NormalizeName(node.Id), NormalizeName(node.LocalId), NormalizeName(node.Name) };
        names.AddRange(node.Aliases.Select(NormalizeName));
        var depth = node.LocalId.Count(character => character == '/');
        return new IndexedCard(node, fields, names, depth);
    }

    /// <summary>
    ///     Brings an id, a name, or an alias into the form in which the whole query is compared with it.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The normalized, lower-case name.</returns>
    private static string NormalizeName(string name)
    {
        return Normalize(name).ToLowerInvariant();
    }

    /// <summary>
    ///     Separates the body of a card into the text of its headings and the remaining text.
    /// </summary>
    /// <remarks>
    ///     The body is read as written, with the text of each link that has one; the title of a linked card is not
    ///     indexed, because it belongs to the other card. A line is a heading when it is an ATX heading outside a
    ///     fenced code block. The lines that open and close a fence are left out, and the code inside a fence is body
    ///     text, because readers search for the names that appear in code.
    /// </remarks>
    /// <param name="node">The card.</param>
    /// <returns>The text of the headings and the remaining text, each line ended by a line feed.</returns>
    private static (StringBuilder Headings, StringBuilder Body) SplitBody(CardNode node)
    {
        var text = string.Concat(node.Body.Select(part => part.Text ?? part.Link?.Text ?? string.Empty));
        var headings = new StringBuilder();
        var body = new StringBuilder();
        string? fence = null;
        foreach (var line in text.Split('\n'))
        {
            // A fence is closed by a line of the same character that is at least as long as the opening
            var match = FencePattern().Match(line);
            if (match.Success)
            {
                var marker = match.Groups["fence"].Value;
                if (fence is null)
                {
                    fence = marker;
                    continue;
                }

                if (marker[0] == fence[0] && marker.Length >= fence.Length && line.Trim().Length == marker.Length)
                {
                    fence = null;
                    continue;
                }
            }

            var target = fence is null && HeadingPattern().IsMatch(line) ? headings : body;
            target.Append(line).Append('\n');
        }

        return (headings, body);
    }

    /// <summary>
    ///     Matches an ATX heading line of Markdown: up to three spaces, one to six number signs, and a space or the end.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^ {0,3}#{1,6}(?:[ \t]|$)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex HeadingPattern();
#else
    private static Regex HeadingPattern() => HeadingPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="HeadingPattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex HeadingPatternRegex = new(@"^ {0,3}#{1,6}(?:[ \t]|$)", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches the line that opens or closes a fenced code block: up to three spaces and three backticks or tildes.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^ {0,3}(?<fence>`{3,}|~{3,})", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex FencePattern();
#else
    private static Regex FencePattern() => FencePatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="FencePattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex FencePatternRegex = new(@"^ {0,3}(?<fence>`{3,}|~{3,})", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Sorts tokens in ordinal order without repeats, for lookup by binary search.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <returns>The distinct tokens in ordinal order.</returns>
    private static string[] Sorted(IEnumerable<string> tokens)
    {
        var sorted = tokens.Distinct(StringComparer.Ordinal).ToArray();
        Array.Sort(sorted, StringComparer.Ordinal);
        return sorted;
    }

    /// <summary>
    ///     Weighs the tokens of a query by how many cards of the catalog carry them.
    /// </summary>
    /// <remarks>
    ///     The document frequency of a token is the number of cards of the catalog data (every card, also those that a
    ///     view hides) with a field that the token matches by the rule of the scoring: an exact field token, or, for a
    ///     token of three or more letters, the start of one, except in the tags, which match only exactly. A token is
    ///     common when it is on at least <see cref="CommonMinimumCards"/> cards and on more than half of them; a common
    ///     token weighs <see cref="CommonWeight"/> and any other token <see cref="DiscriminatingWeight"/>. When every
    ///     token is common, none is treated as common, so a query of the main noun of a tool alone still ranks by it.
    ///     The frequencies are counted for each search from the frozen index, so no state is shared or cached.
    /// </remarks>
    /// <param name="tokens">The distinct tokens of the query.</param>
    /// <returns>The weight of each token, in the order of the tokens.</returns>
    private int[] Weights(IReadOnlyList<string> tokens)
    {
        var common = new bool[tokens.Count];
        for (var index = 0; index < tokens.Count; index++)
        {
            var frequency = _cards.Values.Count(card => Matches(card, tokens[index]));
            common[index] = frequency >= CommonMinimumCards && frequency > _cards.Count - frequency;
        }

        // A query of common words only keeps full weights, so it ranks as it would without the rule
        var allCommon = Array.TrueForAll(common, value => value);
        return common.Select(value => value && !allCommon ? CommonWeight : DiscriminatingWeight).ToArray();
    }

    /// <summary>
    ///     Determines whether a token matches any field of a card.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <param name="token">The query token.</param>
    /// <returns><see langword="true"/> when the token scores in at least one field.</returns>
    private static bool Matches(IndexedCard card, string token)
    {
        for (var field = 0; field < FieldNames.Length; field++)
        {
            if (ScoreField(card.Fields[field], token, field) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Scores one card for the tokens of a query.
    /// </summary>
    /// <remarks>
    ///     For each token the best field counts, scaled by the weight of the token (a common token counts a quarter of
    ///     its field score, rounded down). Every field among alias, id, example, title, tag, and summary that matched
    ///     the token is reported; the heading and the body are reported only for a token whose best field they are, so
    ///     that a card found by its title does not also list the body that repeats the word. The coverage bonus is the
    ///     weighted share of the matched tokens (<c>50 * matched weight / total weight</c>, rounded down); with no
    ///     common token it is <c>50 * matched / tokens</c>. Only a discriminating token that matched a metadata field
    ///     makes the result strong. Everything is computed in 64-bit integers and saturated at
    ///     <see cref="int.MaxValue"/> (see <see cref="CombineScore"/>), so the score is the same on every target and
    ///     machine and never wraps.
    /// </remarks>
    /// <param name="indexed">The card.</param>
    /// <param name="tokens">The distinct tokens of the query.</param>
    /// <param name="weights">The weight of each token (see <see cref="Weights"/>).</param>
    /// <param name="whole">The normalized whole query.</param>
    /// <returns>The result, or <see langword="null"/> when the score is zero.</returns>
    private static HelpSearchResult? Score(IndexedCard indexed, IReadOnlyList<string> tokens, int[] weights, string whole)
    {
        var total = 0L;
        var matchedWeight = 0L;
        var totalWeight = 0L;
        var strong = false;
        var fieldMatched = new bool[FieldNames.Length];
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            var weight = weights[index];
            totalWeight += weight;
            var best = 0;
            var bestField = -1;
            for (var field = 0; field < FieldNames.Length; field++)
            {
                var score = ScoreField(indexed.Fields[field], token, field);
                if (score <= 0)
                {
                    continue;
                }

                // A metadata match of a discriminating word makes the card about the query, whichever field scored
                // best; a common word is still reported but never makes a result strong
                if (field < FirstWeakField)
                {
                    fieldMatched[field] = true;
                    strong |= weight == DiscriminatingWeight;
                }

                if (score > best)
                {
                    best = score;
                    bestField = field;
                }
            }

            if (best == 0)
            {
                continue;
            }

            total += (long)best * weight / DiscriminatingWeight;
            matchedWeight += weight;
            if (bestField is HeadingField or BodyField)
            {
                fieldMatched[bestField] = true;
            }
        }

        // Every matched token earns its weighted share of the coverage bonus; one token of one matched earns all of it
        var cardScore = CombineScore(total, matchedWeight, totalWeight, indexed.Names.Contains(whole, StringComparer.Ordinal));

        // Zero scores are not results
        if (cardScore == 0)
        {
            return null;
        }

        var matchedOn = FieldNames.Where((_, field) => fieldMatched[field]);
        var node = indexed.Node;
        return new HelpSearchResult(node.Id, node.Title, node.Summary, node.SourceName, cardScore, CardNode.Freeze(matchedOn))
        {
            // Weak means no discriminating word in the metadata; a missing word only lowers the coverage bonus
            IsWeak = !strong,
        };
    }

    /// <summary>
    ///     Combines the weighted field scores of a card with its coverage and whole-query bonuses, in 64-bit arithmetic,
    ///     saturating at <see cref="int.MaxValue"/> so that no query can wrap a score.
    /// </summary>
    /// <remarks>
    ///     The coverage bonus is <c>50 * matched weight / total weight</c>, rounded down, and the whole-query bonus is
    ///     added when the whole query is a name of the card. Every value is non-negative, so only the upper bound is
    ///     clamped.
    /// </remarks>
    /// <param name="fieldTotal">The sum of the weighted best field scores of the matched tokens.</param>
    /// <param name="matchedWeight">The sum of the weights of the matched tokens.</param>
    /// <param name="totalWeight">The sum of the weights of all tokens; at least 1, as a search has at least one token.</param>
    /// <param name="wholeQuery">Whether the whole query is a name of the card.</param>
    /// <returns>The score, at most <see cref="int.MaxValue"/>.</returns>
    internal static int CombineScore(long fieldTotal, long matchedWeight, long totalWeight, bool wholeQuery)
    {
        var total = fieldTotal + (CoverageBonus * matchedWeight / totalWeight) + (wholeQuery ? WholeQueryBonus : 0);
        return (int)Math.Min(total, int.MaxValue);
    }

    /// <summary>
    ///     Scores one token against the tokens of one field.
    /// </summary>
    /// <param name="fieldTokens">The distinct tokens of the field in ordinal order.</param>
    /// <param name="token">The query token.</param>
    /// <param name="field">The index of the field.</param>
    /// <returns>The exact score, else the prefix score, else zero.</returns>
    private static int ScoreField(string[] fieldTokens, string token, int field)
    {
        var position = Array.BinarySearch(fieldTokens, token, StringComparer.Ordinal);
        if (position >= 0)
        {
            return ExactScores[field];
        }

        // The tokens that start with the query token sort directly after it, so only the next token needs a look
        var next = ~position;
        return token.Length >= MinimumPrefixLength
            && next < fieldTokens.Length
            && fieldTokens[next].StartsWith(token, StringComparison.Ordinal)
                ? PrefixScores[field]
                : 0;
    }

    /// <summary>
    ///     A card with its tokens by field.
    /// </summary>
    /// <param name="Node">The card.</param>
    /// <param name="Fields">The distinct tokens of each field in ordinal order, in the order of the field names.</param>
    /// <param name="Names">The lower-case global id, local id, name, and aliases of the card.</param>
    /// <param name="Depth">The depth of the local id, zero for a root of its source.</param>
    private sealed record IndexedCard(CardNode Node, string[][] Fields, IReadOnlyList<string> Names, int Depth);
}
