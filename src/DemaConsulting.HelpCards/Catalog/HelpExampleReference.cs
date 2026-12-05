namespace DemaConsulting.HelpCards.Catalog;

/// <summary>
///     An example together with the card it belongs to.
/// </summary>
/// <remarks>
///     Example lookups search several cards, so a result must say which card owns the example. The record is
///     immutable and compares by value. References are produced by the lookups of the catalog only: the constructor is
///     internal.
/// </remarks>
public sealed record HelpExampleReference
{
    /// <summary>
    ///     Creates a reference.
    /// </summary>
    /// <param name="cardId">The global id of the card that owns the example.</param>
    /// <param name="example">The example.</param>
    internal HelpExampleReference(string cardId, HelpExample example)
    {
        CardId = cardId;
        Example = example;
    }

    /// <summary>
    ///     Gets the global id of the card that owns the example.
    /// </summary>
    public string CardId { get; }

    /// <summary>
    ///     Gets the example.
    /// </summary>
    public HelpExample Example { get; }
}
