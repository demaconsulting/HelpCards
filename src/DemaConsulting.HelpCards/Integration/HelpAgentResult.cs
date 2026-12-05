namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The answer of one call of the knowledge tool, with what a host needs to map it to the result type of its agent
///     framework.
/// </summary>
/// <remarks>
///     The text is never longer than <see cref="HelpAgentToolOptions.MaxOutputChars"/>. The record is immutable and
///     compares by value. Results are produced by <see cref="HelpAgentTool.InvokeResult"/>
///     only: the constructor is internal. <see cref="Text"/> is the same text that <see cref="HelpAgentTool.Invoke"/>
///     returns for the same arguments.
/// </remarks>
public sealed record HelpAgentResult
{
    /// <summary>
    ///     Creates a result.
    /// </summary>
    /// <param name="text">The text for the agent. Must not be null.</param>
    /// <param name="errorKind">Why the call failed, or <see cref="HelpAgentErrorKind.None"/> for an answer.</param>
    /// <param name="nextOffset">The offset of the next part of a long answer, or <see langword="null"/>.</param>
    internal HelpAgentResult(string text, HelpAgentErrorKind errorKind, int? nextOffset)
    {
        Text = text;
        ErrorKind = errorKind;
        NextOffset = nextOffset;
    }

    /// <summary>
    ///     Gets the text for the agent: the answer, or the message that says what to send instead. Never null.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets why the call did not give the answer that was asked for; <see cref="HelpAgentErrorKind.None"/> for an
    ///     answer.
    /// </summary>
    public HelpAgentErrorKind ErrorKind { get; }

    /// <summary>
    ///     Gets a value indicating whether the call failed, that is whether <see cref="ErrorKind"/> is not
    ///     <see cref="HelpAgentErrorKind.None"/>.
    /// </summary>
    public bool IsError => ErrorKind != HelpAgentErrorKind.None;

    /// <summary>
    ///     Gets the offset of the next part when the answer was cut, or <see langword="null"/> when the text is the
    ///     complete answer, its last part, or a failure. It is the offset that the <c>[Truncated:</c> line of the text
    ///     names; a host that pages by itself passes it as the <c>offset</c> argument of the next call.
    /// </summary>
    public int? NextOffset { get; }
}
