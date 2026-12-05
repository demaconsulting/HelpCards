namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     The English word rules of the search index: the stop words and the light stemming.
/// </summary>
/// <remarks>
///     The rules apply only to catalogs whose culture is English or neutral, and the same stemming is applied to the
///     query and to the cards, so a rule only has to map the forms of one word to the same stem; the stem need not be a
///     word. The rules are deliberately few and guarded by lengths, so short words and names stay as they are.
/// </remarks>
internal sealed partial class SearchIndex
{
    /// <summary>
    ///     The least number of letters that a stem keeps after <c>ing</c> or <c>ed</c> is removed or a double letter
    ///     is made single.
    /// </summary>
    private const int MinimumStemLength = 3;

    /// <summary>
    ///     The least number of letters that a stem keeps after <c>ion</c> is removed.
    /// </summary>
    private const int MinimumIonStemLength = 4;

    /// <summary>
    ///     The least length of a word that may lose a plain plural <c>s</c>; shorter words such as <c>news</c>,
    ///     <c>lens</c>, or <c>gas</c> are too often singular to guess.
    /// </summary>
    private const int PluralLength = 5;

    /// <summary>
    ///     The least number of letters that a stem keeps after a plural <c>es</c> is removed, so <c>buses</c> keeps
    ///     <c>bus</c> and <c>uses</c> keeps its ending.
    /// </summary>
    private const int EsStemLength = 3;

    /// <summary>
    ///     The least length of a plural such as <c>analyses</c> that may take the singular ending of <c>analysis</c>.
    /// </summary>
    private const int AnalysesLength = 6;

    /// <summary>
    ///     The least length of a word that may lose <c>ies</c> for <c>y</c>.
    /// </summary>
    private const int IesLength = 5;

    /// <summary>
    ///     The least length of a word that may lose a final <c>e</c>.
    /// </summary>
    private const int FinalELength = 5;

    /// <summary>
    ///     The English words that carry no topic and are dropped from a query.
    /// </summary>
    /// <remarks>
    ///     The list holds articles, pronouns, auxiliary verbs, question words, and connectives such as <c>between</c>
    ///     and <c>about</c>, which join the topic words of a question without naming a topic. Words that carry meaning
    ///     in help text are deliberately kept: <c>not</c> (as in "not found"), <c>use</c>, <c>make</c>, <c>get</c>,
    ///     <c>need</c>, <c>all</c>, <c>any</c>, and the number words.
    /// </remarks>
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "a", "about", "an", "and", "are", "as", "at", "be", "between", "but", "by", "can", "do", "does", "for", "from",
        "how", "i", "in", "into", "is", "it", "its", "me", "my", "of", "on", "or", "should", "so", "than", "that",
        "the", "their", "them", "then", "there", "these", "they", "this", "those", "to", "was", "we", "were", "what",
        "when", "where", "which", "why", "will", "with", "would", "you", "your",
    };

    /// <summary>
    ///     Determines whether a lower-case word is an English stop word.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns><see langword="true"/> when the word is dropped from queries.</returns>
    private static bool IsStopWord(string word)
    {
        return StopWords.Contains(word);
    }

    /// <summary>
    ///     Reduces a lower-case word to its stem by light English rules.
    /// </summary>
    /// <remarks>
    ///     A word with a character other than <c>a</c> to <c>z</c>, such as a digit (<c>md013</c>), is kept as it is.
    ///     The steps, in order: a plural ending (see <see cref="RemovePlural"/>); then
    ///     <c>ing</c>, <c>ed</c> (not <c>eed</c>), or <c>ion</c> after <c>s</c> or <c>t</c>; then a final double
    ///     consonant other than <c>l</c>, <c>s</c>, or <c>z</c> is made single; then a final <c>e</c> of a long word is
    ///     dropped. So <c>suppressed</c>, <c>suppressing</c>, <c>suppression</c>, and <c>suppresses</c> become
    ///     <c>suppress</c>, and <c>mappings</c>, <c>mapping</c>, and <c>mapped</c> become <c>map</c>.
    /// </remarks>
    /// <param name="word">The lower-case word.</param>
    /// <returns>The stem.</returns>
    private static string Stem(string word)
    {
        if (!word.All(character => character is >= 'a' and <= 'z'))
        {
            return word;
        }

        var stem = RemovePlural(word);
        stem = RemoveSuffix(stem);
        stem = MakeDoubleSingle(stem);
        return stem.Length >= FinalELength && stem[^1] == 'e' ? stem[..^1] : stem;
    }

    /// <summary>
    ///     Removes a plural ending from a word, so that the singular and the plural of a word have the same stem.
    /// </summary>
    /// <remarks>
    ///     The rules are conservative: a word is changed only where the ending is almost always a plural, because a
    ///     wrong guess joins unrelated words (<c>new</c> and <c>news</c>), while a missed plural still finds its
    ///     singular as a prefix. In order: <c>ies</c> to <c>y</c> in a word of five letters or more
    ///     (<c>libraries</c>); <c>ses</c> after <c>y</c> to <c>sis</c> (<c>analyses</c> to <c>analysis</c>); <c>es</c> after <c>ss</c>, <c>us</c>,
    ///     <c>x</c>, <c>ch</c>, or <c>sh</c> when at least three letters remain (<c>classes</c>, <c>buses</c>,
    ///     <c>statuses</c>, <c>boxes</c>, <c>matches</c>), so the singular, which has no ending to remove, has the same
    ///     stem; otherwise a final <c>s</c> of a word of five letters or more, unless it follows <c>s</c>, <c>u</c>, or
    ///     <c>i</c>, where it belongs to the word (<c>class</c>, <c>status</c>, <c>basis</c>). A word that ends in
    ///     <c>e</c> and its plural meet after the final <c>e</c> is dropped (<c>releases</c>, <c>release</c>).
    /// </remarks>
    /// <param name="word">The word.</param>
    /// <returns>The word without its plural ending, or the word when it has none.</returns>
    private static string RemovePlural(string word)
    {
        if (word.Length >= IesLength && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        // A plural such as analyses takes the singular ending of analysis
        if (word.Length >= AnalysesLength && word.EndsWith("ses", StringComparison.Ordinal) && word[^4] == 'y')
        {
            return word[..^2] + "is";
        }

        // The ending es is removed whole only after the endings whose plural always adds es
        if (word.EndsWith("es", StringComparison.Ordinal) && word.Length - 2 >= EsStemLength)
        {
            var stem = word[..^2];
            if (stem.EndsWith("ss", StringComparison.Ordinal)
                || stem.EndsWith("us", StringComparison.Ordinal)
                || stem.EndsWith('x')
                || stem.EndsWith("ch", StringComparison.Ordinal)
                || stem.EndsWith("sh", StringComparison.Ordinal))
            {
                return stem;
            }
        }

        return word.Length >= PluralLength && word[^1] == 's' && word[^2] is not ('s' or 'u' or 'i') ? word[..^1] : word;
    }

    /// <summary>
    ///     Removes one verb or noun ending from a word: <c>ing</c>, <c>ed</c>, or <c>ion</c> after <c>s</c> or <c>t</c>.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The word without the ending, or the word when the stem would be too short.</returns>
    private static string RemoveSuffix(string word)
    {
        if (word.EndsWith("ing", StringComparison.Ordinal) && word.Length - 3 >= MinimumStemLength)
        {
            return word[..^3];
        }

        if (word.EndsWith("ed", StringComparison.Ordinal)
            && !word.EndsWith("eed", StringComparison.Ordinal)
            && word.Length - 2 >= MinimumStemLength)
        {
            return word[..^2];
        }

        if (word.EndsWith("ion", StringComparison.Ordinal)
            && word.Length - 3 >= MinimumIonStemLength
            && word[^4] is 's' or 't')
        {
            return word[..^3];
        }

        return word;
    }

    /// <summary>
    ///     Makes a final double consonant single, except <c>ll</c>, <c>ss</c>, and <c>zz</c>, when the stem stays long
    ///     enough.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The word with a single final consonant, or the word unchanged.</returns>
    private static string MakeDoubleSingle(string word)
    {
        return word.Length > MinimumStemLength
            && word[^1] == word[^2]
            && word[^1] is not ('a' or 'e' or 'i' or 'o' or 'u' or 'l' or 's' or 'z')
                ? word[..^1]
                : word;
    }
}
