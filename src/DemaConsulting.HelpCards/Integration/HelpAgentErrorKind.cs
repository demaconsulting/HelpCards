namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     Why a call of the knowledge tool did not give the answer that was asked for.
/// </summary>
/// <remarks>
///     <para>
///         A host maps the kind to the result type of its agent framework: <see cref="InvalidArguments"/>,
///         <see cref="NotFound"/>, and <see cref="Ambiguous"/> are mistakes the model can correct from the text (deny or
///         refuse the call with the text), and <see cref="InternalError"/> is a failure of the tool.
///     </para>
///     <para>
///         The values are fixed. A minor release may add kinds; a host treats a kind it does not know as a generic
///         error, and <see cref="HelpAgentResult.IsError"/> stays the authority on whether a call failed.
///     </para>
/// </remarks>
public enum HelpAgentErrorKind
{
    /// <summary>
    ///     An answer: the index, a card, an example, search results (also a search that found nothing), or a part of a
    ///     long answer.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The arguments cannot be used: not JSON, not an object, an unknown property, a value of the wrong type or out
    ///     of range, or a query together with a topic or an example.
    /// </summary>
    InvalidArguments = 1,

    /// <summary>
    ///     A topic, example, source, or tag names nothing; the text suggests or lists the valid names.
    /// </summary>
    NotFound = 2,

    /// <summary>
    ///     A local id, a name or an alias, or an example name matches several; the text lists the choices.
    /// </summary>
    Ambiguous = 3,

    /// <summary>
    ///     The catalog could not answer (a recoverable exception); the text names only the type of the exception.
    /// </summary>
    InternalError = 4,
}
