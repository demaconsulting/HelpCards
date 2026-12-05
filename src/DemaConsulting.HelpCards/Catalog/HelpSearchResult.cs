namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     One hit of a search over a catalog.
/// </summary>
/// <remarks>
///     The record is immutable and compares by value, including the fields that <see cref="MatchedOn"/> lists (two results
///     are equal when their fields and the listed names are equal). The ranking and the matched field names are defined by
///     <see cref="HelpCatalog.Search"/>. Results are produced by the search only: the constructor is internal, so a result
///     always describes a real hit of a catalog.
/// </remarks>
public sealed record HelpSearchResult
{
    /// <summary>
    ///     Creates a result.
    /// </summary>
    /// <param name="id">The global id of the card that matched.</param>
    /// <param name="title">The title of the card.</param>
    /// <param name="summary">The summary of the card.</param>
    /// <param name="sourceName">The name of the source of the card.</param>
    /// <param name="score">The relevance score; higher is better.</param>
    /// <param name="matchedOn">The names of the fields that matched, such as <c>id</c> or <c>title</c>.</param>
    internal HelpSearchResult(string id, string title, string summary, string sourceName, int score, IReadOnlyList<string> matchedOn)
    {
        Id = id;
        Title = title;
        Summary = summary;
        SourceName = sourceName;
        Score = score;
        MatchedOn = matchedOn;
    }

    /// <summary>
    ///     Gets the global id of the card that matched.
    /// </summary>
    public string Id { get; }

    /// <summary>
    ///     Gets the title of the card.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     Gets the summary of the card.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    ///     Gets the name of the source of the card.
    /// </summary>
    public string SourceName { get; }

    /// <summary>
    ///     Gets the relevance score; higher is better. Scores order the results of one search; they are not comparable
    ///     between searches or releases.
    /// </summary>
    public int Score { get; }

    /// <summary>
    ///     Gets the names of the fields that matched, such as <c>id</c> or <c>title</c>. The set of names is open: a minor
    ///     release may add new names.
    /// </summary>
    public IReadOnlyList<string> MatchedOn { get; }

    /// <summary>
    ///     Determines whether another result has the same values, comparing <see cref="MatchedOn"/> by its items.
    /// </summary>
    /// <param name="other">The other result, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when every field is equal and the matched field names are the same in order.</returns>
    public bool Equals(HelpSearchResult? other)
    {
        return other is not null
            && Id == other.Id
            && Title == other.Title
            && Summary == other.Summary
            && SourceName == other.SourceName
            && Score == other.Score
            && MatchedOn.SequenceEqual(other.MatchedOn);
    }

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(HelpSearchResult?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Id);
        hash.Add(Title);
        hash.Add(Summary);
        hash.Add(SourceName);
        hash.Add(Score);
        foreach (var name in MatchedOn)
        {
            hash.Add(name);
        }

        return hash.ToHashCode();
    }
}
