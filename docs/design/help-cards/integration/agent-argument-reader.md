### AgentArgumentReader Design

![Integration Structure](IntegrationView.svg)

#### Purpose

`AgentArgumentReader` turns the JSON text of a call into checked arguments, or into the message that tells the agent
what to send instead. It is the only place that knows the argument schema.

#### Data Model

The class is static and stateless. Its results are `AgentArguments` (topic, example, query, source, tag, a result
maximum, and an offset, each possibly absent) and `AgentReadResult` (the arguments or the message).

The .NET 8 and later builds parse with `System.Text.Json`. The package has no dependencies and .NET Standard 2.0 has no
`System.Text.Json`, so the netstandard2.0 build parses with nested `JsonDocument`, `JsonElement`, and `JsonProperty`
types of its own (`AgentArgumentReader.Json.cs`, compiled for that target only) that have the members `Read` uses. They
accept and reject the same text (strict JSON, no comments or trailing commas, at most 64 levels, repeated names
allowed), report the same reason with the same line number and byte position, read an integer the same way, and throw
the same exceptions for lone surrogates; a rejection is a `FormatException`, which `Read` catches under the name
`JsonException`.

#### Key Methods

- **`Read(argumentsJson)`** returns empty arguments for null, empty, or white-space text, JSON `null`, and an empty
  object. Invalid JSON gives
  `The arguments are not valid JSON ({reason}). Send a JSON object, such as {} for the index or {"query":"words to find"} to search.`,
  with the reason of the parser without its position; JSON that is not an object gives
  `The arguments must be a JSON object.` A repeated property counts once, the last. The first unknown property in
  ordinal order gives `Unknown argument 'x'. Valid arguments: topic, example, query, source, tag, maxResults, offset.`
  before the types are checked. A text property that is not a string, a `maxResults` that is not an integer from 1 to
  20, or an `offset` that is not an integer of 0 or more (`The argument 'offset' must be an integer of 0 or more.`)
  gives a message that names it. A `null`, empty, or white-space text property is absent; text is trimmed. After the
  values are read, a `query` together with a `topic` or an `example` gives
  `Send 'query' alone: it searches the cards, while 'topic' reads one card and 'example' one example. Use separate calls.`,
  because a search and a read are different questions and answering one while ignoring the other would hide the mistake;
  a `topic` with an `example` is accepted (the topic limits where the example is looked for). The check is on the read
  values, so the .NET Standard 2.0 reader gives the same message.

#### Error Handling

Nothing in the text can make the reader throw `JsonException`: it is caught and reported. Other exceptions of the JSON
parser, for example for text that is not valid UTF-16, pass to the boundary of the tool.

#### Dependencies

`System.Text.Json` of the base class library.

#### Callers

`HelpAgentTool`.
