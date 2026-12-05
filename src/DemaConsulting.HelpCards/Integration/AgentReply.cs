namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The reply of the dispatcher to one call: the full text and why the call failed, if it did.
/// </summary>
/// <remarks>
///     The reply is a value; the tool turns it into the public <see cref="HelpAgentResult"/> after it applies the output
///     limit.
/// </remarks>
/// <param name="Text">The full text of the reply.</param>
/// <param name="Kind">Why the call failed, or <see cref="HelpAgentErrorKind.None"/> for an answer.</param>
internal readonly record struct AgentReply(string Text, HelpAgentErrorKind Kind);
