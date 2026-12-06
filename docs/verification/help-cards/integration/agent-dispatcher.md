### AgentDispatcher Verification Design

#### Verification Approach

The dispatcher is tested through the tool in `AgentDispatcherTests.cs`, over catalogs created from the embedded
`simple`, `big`, `lib-a`, and `lib-b` fixtures and from in-memory sources, including two mounted sources that have the
same card and example names. Answers are compared with exact expected text. No mocks.

#### Test Environment

Standard xUnit v3 runner; the embedded fixtures; no sleeps or timers.

#### Acceptance Criteria

All tests in `AgentDispatcherTests.cs` pass; every miss says what to send instead.

#### Test Scenarios

- **Index**: the configured depth, one block for each source, restriction by source and tag, unknown names, and a tag
  in a catalog without tags.
- **Topic**: the Markdown card with the content of its examples, a path, an alias, any case, an unqualified local id, an
  ambiguous local id, a bare name that one card has anywhere (the card) and that two cards share (ambiguous with both
  global ids), and an unknown topic with and without suggestions, whose suggestions are global ids that resolve; an
  unknown word after a valid topic names the word and suggests the topic
  (`AgentDispatcher_Answer_UnknownWordAfterValidTopic_SuggestsThePrefix`).
- **Example**: one example with its fence, a fence that is longer than the backticks in the content, the topic that
  limits the search, an unknown topic, a missing example with suggestions, and several matches.
- **Query**: the best cards, the limits of the call and of the options, restriction by source and tag, no match, and
  the weak matches listed under `Possibly related:` after the strong ones, or alone under
  `No strong matches; possibly related:` when every match is weak, and a best card that is weak listed first, in rank
  order, with every card below it in the same group (`AgentDispatcher_Answer_QueryWhoseBestCardIsWeak_ListsItFirst`).
- **Errors**: wrong arguments answered through the tool.
- **Continuation**: an example keeps its topic and name, a topic keeps the topic, a search keeps the query, source,
  tag, and maximum, and the index keeps the source and tag; the offset is never kept.
- **Kinds**: the index, a card, an example, and searches with and without results are answers; an unknown topic,
  example, source, or tag (also a topic that limits an example) is not found; an ambiguous local id, a shared name, and
  an example name of several cards are ambiguous.
