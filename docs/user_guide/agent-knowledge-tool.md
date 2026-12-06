# Agent Knowledge Tool

`HelpAgentTool` lets an AI agent read the cards of a catalog. It is one tool for the whole catalog, with an index, a
card, an example, and a search operation. It does not depend on any agent framework: it has a name, a description, a
JSON schema for its parameters, and a method that takes the arguments as JSON text and returns text.

## Creating the Tool

```csharp
using DemaConsulting.HelpCards.Integration;

HelpAgentTool tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions
{
    Name = "myapp_help",
    MaxResults = 8,
    MaxOutputChars = 16000,
    IndexDepth = 2,
});

// With the agent framework of your choice:
//   register tool.Name, tool.Description, and tool.ParametersSchema,
//   and answer each call with tool.Invoke(argumentsJson), or with tool.InvokeResult(argumentsJson)
//   when the framework can report a refused or failed call.
string answer = tool.Invoke("""{"topic":"getting-started"}""");
```

A combined catalog of several libraries is one tool, so the agent has one place to ask. Use views to give an agent
a restricted catalog.

| Option | Default | Meaning |
| --- | --- | --- |
| `Name` | `help` | The tool name: a lower-case letter, then letters, digits, or underscores; 64 at most |
| `Description` | Generated | The description; the generated one lists each source with its summary |
| `MaxResults` | 8 | The default number of search results, 1 to 20 |
| `MaxOutputChars` | 16000 | The longest text the tool returns, markers included, 1000 to 200000 characters |
| `IndexDepth` | 2 | How deep the index goes, 0 to 8 |
| `ToolName` | The catalog's tool name | The name used in the text of the answers |

An option outside its range is an `ArgumentException` when the tool is created.

## The Parameter Schema

`tool.ParametersSchema` is a JSON Schema for the arguments. It is always the same text for the same version of the
library, the same for every catalog, and its descriptions name no card of any catalog, so a host can cache it and
compare it. It is written here in a readable form; the property returns it on one line without white space:

```json
{
  "type": "object",
  "properties": {
    "topic": {
      "type": "string",
      "description": "Card id or path as listed by the index; names and aliases work, case does not matter."
    },
    "example": {
      "type": "string",
      "description": "Example name, or card-id#name when several cards have an example of that name. With topic, only that card and the cards below it are searched."
    },
    "query": {
      "type": "string",
      "description": "Words to search the cards for; they are matched against card ids, aliases, titles, summaries, tags, example names, headings, and body text. Not together with topic or example."
    },
    "source": {
      "type": "string",
      "description": "Restrict the index or the search to one source (library) name."
    },
    "tag": {
      "type": "string",
      "description": "Restrict the index or the search to cards with this tag."
    },
    "maxResults": {
      "type": "integer",
      "minimum": 1,
      "maximum": 20,
      "description": "The most search results to return."
    },
    "offset": {
      "type": "integer",
      "minimum": 0,
      "description": "Where to continue a long answer: copy the offset from the Truncated line of the previous answer. Omit it to start at the beginning."
    }
  },
  "additionalProperties": false
}
```

## The Arguments

`Invoke` accepts the arguments as a JSON object. It never throws for bad input: every failure is a plain-text answer
that says what to send instead.

| Arguments | Answer |
| --- | --- |
| `null`, empty, blank, JSON `null`, or `{}` | The index in Markdown down to `IndexDepth`, one block per source |
| `{"topic":"build/compile"}` | The card in Markdown with its examples in full |
| `{"example":"run"}` | The example, or the list of `card#name` choices when several cards have one |
| `{"topic":"build","example":"run"}` | The example, searched in that card and the cards below it |
| `{"query":"install"}` | The search results in rank order, the weak matches last under **Possibly related:** |
| `{"source":"plexus"}` or `{"tag":"tutorial"}` | The index restricted to the source or the tag |
| `{"query":"graph","source":"plexus","maxResults":3}` | A search restricted and shortened |
| `{"topic":"build/compile","offset":1873}` | The part of a long answer that starts at that offset |

A search lists the strong matches first and the weak matches, the leads that only mention the query, after them under
**Possibly related:**; when every match is weak, the list is headed **No strong matches; possibly related:**.

These rules decide the answer when several arguments appear. When `example` is present the tool answers it, and a
`topic` only limits where it looks. Otherwise a `topic` is answered, and otherwise a `query`. A `query` is never
combined with a `topic` or an `example`: a search and a read are different questions, so such a call is refused as
invalid arguments with
`Send 'query' alone: it searches the cards, while 'topic' reads one card and 'example' one example. Use separate calls.`
A property that is `null`, empty, or blank counts as absent, and the text of a property that is given is trimmed of
leading and trailing white space. A number for `maxResults` must be written as an integer: `5.0` is rejected.

| Input | Answer |
| --- | --- |
| Not valid JSON | `The arguments are not valid JSON ({reason}).` and the objects `{}` and `{"query":"words to find"}` |
| JSON that is not an object | `The arguments must be a JSON object.` |
| An unknown property | `Unknown argument 'x'. Valid arguments: ...` with the seven names of the schema |
| A property of the wrong type | `The argument 'topic' must be a string.`, or the range of `maxResults` or `offset` |
| `query` with `topic` or `example` | `Send 'query' alone: ...` (send the search and the read as separate calls) |
| An offset at or past the end | `The offset 9000 is past the end of the answer, which has 8000 characters. ...` |
| A topic that is not found | Up to five suggested ids that can be sent as the topic; the valid prefix names the word |
| A topic that several cards have | `The topic 'marks' matches several cards: ...` with their ids |
| An example that is not found | Up to five suggestions of example names, then card names |
| A search without results | `No cards match 'x'. Call with no arguments for the index.` |
| A tag in a catalog without any tag | `No cards have the tag 'x'; this help has no tags.` |

A topic is found by the global id or the path, names and aliases included. An unqualified local id of a mounted source
also works when exactly one card has it, and so does a bare name or alias that exactly one card anywhere in the tree
has (`marks` for `shapes/marks`). A local id, name, or alias that several cards have is ambiguous, and the answer
lists their ids. A card answer is plain Markdown with the `Plain` link style, so a link reads
as the id of a card that the agent can ask for next. The `source` argument is the declared name of a source (the `name`
of its `_source.md`), not the mount that the application chose for it; the ids in the answers carry the mount.

## Output Budget and Paging

`MaxOutputChars` is a hard ceiling: no text the tool returns is longer, the lines below included. A host can size the
context of its agent on it. An answer that does not fit is served in parts. A part that is not the last ends with the
exact call that gives the next part:

```text
[Truncated: 6127 of 8000 characters remain. Continue with: {"topic":"build/compile","offset":1873}]
```

The agent copies the call; it never computes an offset. Every part after the first starts with a line that says where
it continues:

```text
[Continued from character 1873 of 8000.]
```

A part without a `[Truncated:` line is the last one. The rules of the protocol:

- Offsets count characters (UTF-16 code units) of the full answer, the text that the same call gives with an unlimited
  budget and without these lines. A part ends at a line end when one is within reach, and the line feed at the cut is
  skipped; a part never splits a surrogate pair.
- The continuation call repeats only the arguments that shaped the answer, in the order of the schema: the topic and
  the example of an example, the topic of a card, the query, source, tag, and `maxResults` of a search, and the source
  and tag of the index. When that call would take more than a quarter of the budget, the line names only the offset:
  `Continue with the same arguments and "offset":1873`.
- An offset at or past the end is an argument error (`InvalidArguments`). Answers are the same for the same catalog and
  options, so an offset stays valid while the host keeps its catalog; a host that rebuilds its catalog may shift them.
- `HelpAgentResult.NextOffset` is the offset of the next part, or `null` for a complete answer, a last part, and a
  failure, so a host can page by itself.
- A failure is never paged. A message that is longer than the budget, which only happens when it repeats very long
  arguments, is cut and ends with `[Truncated: {n} characters omitted.]`.

## Structured Results

`Invoke` returns text, which is all that most agent frameworks need. `InvokeResult` returns a `HelpAgentResult` with the
same `Text`, an `ErrorKind`, and `IsError`, for frameworks that report a refused or failed call differently from an
answer:

| `ErrorKind` | When | What a host does |
| --- | --- | --- |
| `None` | An answer: index, card, example, or search results (also none found) | Return the text |
| `InvalidArguments` | Not JSON, unknown property, wrong type or range, `query` with `topic` | Refuse with the text |
| `NotFound` | A topic, example, source, or tag names nothing; the text suggests | Refuse with the text |
| `Ambiguous` | A local id, name, alias, or example name matches several; the text lists them | Refuse with the text |
| `InternalError` | The catalog could not answer; the text names the exception type | Report a tool failure |

The model can correct the three middle kinds from the text, so a host refuses the call and passes the text on. A later
minor release may add kinds: treat a kind you do not know as an error, and rely on `IsError` to tell an answer from a
failure. A sketch for a framework with a refusal result and for an `AIFunction` of `Microsoft.Extensions.AI` (HelpCards
references neither):

```csharp
HelpAgentResult result = tool.InvokeResult(argumentsJson);

// A framework with a refusal result, such as ToolResult.Denied
ToolResult reply = result.ErrorKind switch
{
    HelpAgentErrorKind.None => ToolResult.Success(result.Text),
    HelpAgentErrorKind.InternalError => ToolResult.Failure(result.Text),
    _ => ToolResult.Denied(result.Text),
};

// Microsoft.Extensions.AI: a function result that the model reads, an exception for a failure of the tool
AIFunction function = AIFunctionFactory.Create(
    (string arguments) =>
    {
        HelpAgentResult answer = tool.InvokeResult(arguments);
        return answer.ErrorKind == HelpAgentErrorKind.InternalError
            ? throw new InvalidOperationException(answer.Text)
            : answer.Text;
    },
    tool.Name,
    tool.Description);
```

## Schema Compatibility

The schema has no `required` property and uses plain types, so it can be registered as it is with the GitHub Copilot
SDK, Anthropic, Ollama, and OpenAI without strict mode. The strict mode of OpenAI requires every property in `required`
and accepts an absent value only as `null`. The tool treats `null` as absent, so a host that uses strict mode registers
a derived schema: list all seven names in `required` and make each type nullable, for example
`"topic":{"type":["string","null"],...}` and `"maxResults":{"type":["integer","null"],...}`, and pass the arguments to
`Invoke` unchanged. Keep `minimum` and `maximum` only where the strict mode of your model accepts them.

## Failure Boundary and Security

`Invoke` catches the exceptions that a defective catalog or bad input can cause, `HelpCatalogException`,
`ArgumentException`, `InvalidOperationException`, `KeyNotFoundException`, `FormatException`, and `JsonException`, and
answers `The help tool could not answer ({ExceptionTypeName}).` without the text of the exception (the kind
`InternalError`). It does not catch
fatal conditions such as running out of memory or a canceled operation.

The arguments of an agent are untrusted input. The tool never uses them as a file name or a path: after the catalog is
built the tool performs no file input or output, and no code is run anywhere. The cards themselves are trusted
content that the developers of the application wrote.
