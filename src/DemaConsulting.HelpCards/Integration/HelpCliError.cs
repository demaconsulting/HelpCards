namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The data of a failed help command, handed to <see cref="HelpCliOptions.JsonError"/> so that a tool can write the
///     error in the shape of its own JSON contract.
/// </summary>
/// <remarks>
///     The record is immutable. It carries what the default error document carries: the same code, message, hint, and
///     candidates, so a tool that writes its own error body loses no information. Errors are produced by the helper
///     only: the constructor is internal.
/// </remarks>
public sealed record HelpCliError
{
    /// <summary>
    ///     Creates the data of an error.
    /// </summary>
    /// <param name="code">The code of the error.</param>
    /// <param name="message">The message for a reader.</param>
    /// <param name="hint">The hint for the reader, or <see langword="null"/> when there is none.</param>
    /// <param name="candidates">The global ids or names that could have been meant; empty when there is none.</param>
    internal HelpCliError(string code, string message, string? hint, IReadOnlyList<string> candidates)
    {
        Code = code;
        Message = message;
        Hint = hint;
        Candidates = candidates;
    }

    /// <summary>
    ///     Gets one of <c>usage-error</c> (wrong arguments), <c>not-found</c> (a card, example, tag, or source that does
    ///     not exist), <c>ambiguous</c> (a name that matches several), or <c>catalog-error</c> (a defective or missing
    ///     catalog).
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the message for a reader.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the hint for the reader, or <see langword="null"/> when there is none.
    /// </summary>
    public string? Hint { get; }

    /// <summary>
    ///     Gets the global ids or names that could have been meant, for <c>not-found</c> and <c>ambiguous</c>; empty for
    ///     every other code and when there is none.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; }
}
