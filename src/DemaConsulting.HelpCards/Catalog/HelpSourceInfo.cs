namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     The description of one source that contributed to a catalog.
/// </summary>
/// <remarks>
///     The values come from the source's <c>_source.md</c> (with defaults applied) and from how the source was
///     registered. The record is immutable and compares by value. Descriptions are produced by the catalog only: the
///     constructor is internal.
/// </remarks>
public sealed record HelpSourceInfo
{
    /// <summary>
    ///     Creates a description.
    /// </summary>
    /// <param name="name">The declared name of the source.</param>
    /// <param name="mount">The mount id of the source, or <see langword="null"/> when the source is flat.</param>
    /// <param name="title">The title of the source; its name when none is declared.</param>
    /// <param name="summary">The summary of the source; <c>Help cards of {name}.</c> when none is declared.</param>
    /// <param name="language">The culture of the neutral files of the source, <c>en</c> by default.</param>
    /// <param name="schema">The card format major version the source declares.</param>
    internal HelpSourceInfo(string name, string? mount, string title, string summary, string language, int schema)
    {
        Name = name;
        Mount = mount;
        Title = title;
        Summary = summary;
        Language = language;
        Schema = schema;
    }

    /// <summary>
    ///     Gets the declared name of the source.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the mount id of the source, or <see langword="null"/> when the source is flat.
    /// </summary>
    public string? Mount { get; }

    /// <summary>
    ///     Gets the title of the source; its name when none is declared.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     Gets the summary of the source; <c>Help cards of {name}.</c> when none is declared.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    ///     Gets the culture of the neutral files of the source, <c>en</c> by default.
    /// </summary>
    public string Language { get; }

    /// <summary>
    ///     Gets the card format major version the source declares.
    /// </summary>
    public int Schema { get; }
}
