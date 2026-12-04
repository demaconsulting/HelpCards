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
`NotFound` (2), `Ambiguous` (3), and `InternalError` (4); a minor release may add values.

#### Key Methods

- **`HelpAgentTool.Create(catalog, options)`** checks the options (name pattern `^[a-z][a-z0-9_]{0,63}$`, results 1 to
  20, output 1000 to 200000, depth 0 to 8, descriptions and tool names that are not white space), generates the
  description when none is given, and creates the tool. The generated description names the product, lists every source
  with its summary, and gives the three ways to call the tool: no arguments, `topic` or `example`, and `query`.
- **`InvokeResult(argumentsJson)`** reads the arguments, asks the dispatcher for the reply, cuts it to the output
  limit, and returns the text with the kind: `InvalidArguments` for arguments the reader rejects, the kind of the
  dispatcher's reply otherwise, and `InternalError` for a recoverable exception.
- **`Invoke(argumentsJson)`** returns the text of `InvokeResult`, so both have one behavior. The answer:
  An answer over the limit is cut at the last line feed at or before the limit, or at the limit when there is none,
  without splitting a surrogate pair, and
  `\n\n[Truncated: {n} characters omitted. Ask for a narrower topic or an example.]` is appended. The line that says the
  query was ignored (`AgentDispatcher.IgnoredNotice`) is appended last, after the cut, and its room is taken from the
  limit, so it is never cut away. A
  `HelpCatalogException`, `ArgumentException`, `InvalidOperationException`, `KeyNotFoundException`, `FormatException`,
  or `JsonException` becomes `The help tool could not answer ({ExceptionTypeName}).` and never the text of the
  exception.

#### Error Handling

Programming mistakes in the options throw `ArgumentException`, `ArgumentOutOfRangeException`, or
`ArgumentNullException` when the tool is created. `Invoke` does not throw for any text; it does not catch out-of-memory,
cancellation, or other conditions of the process.

#### Dependencies

`AgentArgumentReader`, `AgentDispatcher`, and `HelpCatalog`.

#### Callers

Hosts that register the tool with an agent framework.
