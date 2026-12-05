### HelpAgentTool Design

![Integration Structure](IntegrationView.svg)

#### Purpose

`HelpAgentTool` is the knowledge tool that gives an AI agent one way to read the help of a whole catalog. It is
independent of any agent framework: a host registers the name, description, and schema, and passes the JSON arguments
of each call to `Invoke`, which returns text, or to `InvokeResult`, which also says whether and why the call failed.

#### Data Model

An immutable object holding the name, the description, the schema, the output limit, and a function that answers checked
arguments (the `AgentDispatcher` of the catalog). `HelpAgentToolOptions` holds the name (`help`), the description, the
result limit (8), the output limit (16000), the index depth (2), and the product name. The static
method `Create` is the factory. The schema is a constant of the class and is the exact one-line text of the contract.
`HelpAgentResult` is the public result of a call: the text, the `HelpAgentErrorKind`, and `IsError` (the kind is not
`None`); its constructor is internal. `HelpAgentErrorKind` has the fixed values `None` (0), `InvalidArguments` (1),
`NotFound` (2), `Ambiguous` (3), and `InternalError` (4); a minor release may add values. `HelpAgentResult.NextOffset`
is the offset of the next part of a long answer, and null for a complete answer, its last part, and a failure. The
class is partial: `HelpAgentTool.cs` holds the factory, the schema, and the boundary; `HelpAgentTool.Paging.cs` holds
the output limit and the paging of long answers.

#### Key Methods

- **`HelpAgentTool.Create(catalog, options)`** checks the options (name pattern `^[a-z][a-z0-9_]{0,63}$`, results 1 to
  20, output 1000 to 200000, depth 0 to 8, descriptions and tool names that are not white space), generates the
  description when none is given, and creates the tool. The generated description names the product, lists every source
  with its summary, and gives the three ways to call the tool: no arguments, `topic` or `example`, and `query`; it ends
  with the sentence `A long answer ends with the exact call that continues it.`
- **`InvokeResult(argumentsJson)`** reads the arguments, asks the dispatcher for the reply, applies the output limit,
  and returns the text with the kind: `InvalidArguments` for arguments the reader rejects, the kind of the dispatcher's
  reply otherwise, and `InternalError` for a recoverable exception. A
  `HelpCatalogException`, `ArgumentException`, `InvalidOperationException`, `KeyNotFoundException`, `FormatException`,
  or `JsonException` becomes `The help tool could not answer ({ExceptionTypeName}).` and never the text of the
  exception.
- **`Invoke(argumentsJson)`** returns the text of `InvokeResult`, so both have one behavior.

#### Output Limit and Paging

`MaxOutputChars` is a hard ceiling: every text the tool returns, with every marker, is at most that many UTF-16 code
units. Offsets count code units of the full answer, the text that the same call gives with an unlimited limit and
without any marker. The texts, with `{call}` the continuation call as compact JSON:

| Piece | Text |
| --- | --- |
| Trailer (not the last part) | `\n\n[Truncated: {remaining} of {total} characters remain. Continue with: {call}]` |
| Short trailer (long call) | `... remain. Continue with the same arguments and "offset":{next}]` |
| Header (later parts) | `[Continued from character {offset} of {total}.]\n\n` |
| Ignored query (first part) | `\nIgnored 'query' because '{argument}' was given.`, appended last |
| Failure over the limit | `\n\n[Truncated: {omitted} characters omitted.]`, no continuation |
| Offset past the end | `The offset {offset} is past the end of the answer, which has {total} characters. ...` |

The short trailer is used when `{call}` is longer than a quarter of the limit. `{remaining}` is `total - next`. A part
without a trailer is the last one, and its `NextOffset` is null. The algorithm of a successful answer (`Page`):

1. An offset greater than 0 and at or past the end is `InvalidArguments`. An offset on a low surrogate moves back by
   one, so a part never starts inside a pair.
2. The header (offset greater than 0) and the notice (offset 0 only) are fixed. If they and the rest of the answer fit,
   the part is the rest of the answer, without a trailer.
3. Otherwise the trailer is reserved at its largest size (remaining, total, and next all equal to the total). The room
   is the limit minus the fixed pieces and the reserve; it is more than 500 at the smallest limit of 1000, because the
   call is at most a quarter of the limit before the short trailer is used.
4. The part ends at the last line feed within the room, which is skipped (the next part starts after it); without a
   line feed it ends at the room, one character earlier when that would split a pair.
5. The text is the header, the part, the trailer with the actual numbers, and the notice; a final clamp to the limit
   is a safety net that the reserve makes unused.

The continuation call holds the arguments that shaped the answer (`AgentDispatcher.ContinuationArguments`) in the order
of the schema and `offset`, written with `Utf8JsonWriter` and the relaxed encoder; the netstandard2.0 build, which has
no `System.Text.Json`, writes it with the internal writer of `JsonDocumentWriter`, which follows the same escaping
rules. A failure is never paged: it is
cut, if at all, with the omitted count, and an offset is ignored. Answers are deterministic for one catalog and options,
so an offset from a trailer gives the same next part when it is asked for again.

#### Error Handling

Programming mistakes in the options throw `ArgumentException`, `ArgumentOutOfRangeException`, or
`ArgumentNullException` when the tool is created. `Invoke` does not throw for any text; it does not catch out-of-memory,
cancellation, or other conditions of the process.

#### Dependencies

`AgentArgumentReader`, `AgentDispatcher`, and `HelpCatalog`.

#### Callers

Hosts that register the tool with an agent framework.
