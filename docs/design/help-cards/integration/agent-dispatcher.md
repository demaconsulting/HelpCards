### AgentDispatcher Design

![Integration Structure](IntegrationView.svg)

#### Purpose

`AgentDispatcher` answers one call of the knowledge tool from checked arguments. It chooses the answer and writes it as
plain text that is also valid Markdown, with a message for every miss that says what to send instead.

#### Data Model

A dispatcher holds the catalog and the options of the tool, and nothing else, so any number of calls may run at the same
time. The class is partial: `AgentDispatcher.cs` holds the choice of the answer and the index;
`AgentDispatcher.Lookup.cs` holds the lookups of topics, examples, and search results. Every answer is an `AgentReply`
(`AgentReply.cs`), an internal value with the full text and its `HelpAgentErrorKind`: `None` for the index, a card, an
example, and search results (a search without results included), `NotFound` for a topic, example, source, or tag that
names nothing, and `Ambiguous` for a local id, a name or an alias, or an example name that matches several.

#### Key Methods

- **`Answer(arguments)`** applies the first rule that fits: an example, else a topic, else a query, else the index, and
  returns the `AgentReply`.
- **`ContinuationArguments(arguments)`** (static) gives the arguments that the call continuing a long answer repeats,
  following the choice of the answer: an example keeps the topic and the example, a topic keeps the topic, a query keeps
  the query, the source, the tag, and the maximum, and the index keeps the source and the tag. Arguments that did
  not shape the answer, such as a source given with a topic, are dropped. A query never arrives together with a topic
  or an example: the argument reader rejects that combination, so no part of a call is silently ignored.
- **Index** is a first line that says how to use the tool and the index in Markdown to the depth of the options; with
  several sources and no restriction, one block for each source with its title and summary. A `source` or `tag` argument
  restricts the index to a view; an unknown name is answered with the valid names, and a tag in a catalog that has no
  tag at all with `No cards have the tag '{tag}'; this help has no tags.`
- **Topic** resolves the exact path or global id with `Find`, else an unqualified local id when exactly one card has it,
  else the one card anywhere in the tree whose name or alias the topic is (`HelpCatalog.FindByName`), because the
  schema promises that names and aliases work. A card is rendered in Markdown with plain links and the content of its
  examples. A local id, a name, or an alias that several cards have is `Ambiguous` and lists their global ids, so an
  agent is never told that a name it saw does not exist; an unknown topic gets up to five suggested global ids
  (`HelpCatalog.SuggestIds`), each of which the agent can send back as the topic, and a pointer to the index. When the
  only suggestion is the longest valid prefix of the topic, the message names the word that is not below it:
  `No help card matches '{topic}': '{word}' is not below '{prefix}'. Did you mean: {prefix}?`.
- **Example** searches with `FindExamples`, limited to the card of the topic and the cards below it when a topic is
  given. One match is the description line with the kind, language, and file, and the content in a fence one backtick
  longer than the longest run in the content. A topic that owns an example of the name gives that one. Several matches
  list `card#name` values; none lists the closest example names, or the closest card names when no example name is
  close.
- **Query** searches the view that the source and tag arguments make, with the limit of the call or of the options, and
  lists the cards; no match points to the index. Weak results are flagged like the `weak` key of the JSON of the
  command-line helper: the rendered list keeps the rank order and puts the weak results that rank after the last strong
  one under `**Possibly related:**`, and a list of weak results only is that group alone, under
  `**No strong matches; possibly related:**`.

#### Error Handling

Every wrong or empty request is an answer, not an exception. Null arguments throw `ArgumentNullException`.

#### Dependencies

`HelpCatalog` (lookup, views, search, suggestions, rendering) and `SearchIndex` for the closest example names.

#### Callers

`HelpAgentTool`.
