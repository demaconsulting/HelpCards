### HelpAgentTool Verification Design

#### Verification Approach

The tool is tested directly in `HelpAgentToolTests.cs` over catalogs created from the embedded fixtures and from
in-memory sources. The recoverable-exception boundary is tested through the internal constructor, which takes the
function that answers a call, so that exceptions of every type can be thrown on purpose. A counting file provider proves
that no file is read. No other mocks.

#### Test Environment

Standard xUnit v3 runner; `Parallel.For` for the concurrency scenario; no sleeps or timers.

#### Acceptance Criteria

All tests in `HelpAgentToolTests.cs` pass; the schema equals the text of the contract byte for byte.

#### Test Scenarios

- **Schema**: the exact text with generic descriptions, one line, valid JSON, no additional properties.
- **Name**: the default, a name chosen by a host, and the longest valid name.
- **Creation**: every invalid name, range, description, and tool name, and the limits of the ranges.
- **Description**: the generated text with the product and sources, and a given text.
- **Budget**: a long card cut at a line end with the whole text and its trailer within the limit, a line without line
  ends cut without splitting a pair wherever the pair falls, every part within the limit for the limits 1000, 1001,
  2000, and 16000 and answers of lines, one long line, surrogate pairs, and a long topic, and a failure that is too
  long cut with the omitted count.
- **Paging**: the parts of a long card read the whole answer without gap or overlap, later parts start with their
  offset, the last has no trailer; the trailer names the exact call for the index, a restricted index, a search with
  escaped text, and an example with its topic; a long call uses the short trailer; an offset at the end is invalid
  arguments, one inside a pair starts at the pair, and 0 is the first part; the next offset matches the trailer and is
  null for a complete answer, a last part, and a failure.
- **Query with a topic**: a topic and a query together are invalid arguments with the message that says to send the
  query alone.
- **Boundary**: each recoverable exception becomes a message with the type name only; out-of-memory and cancellation
  pass; hostile text never throws.
- **Structured result**: the reader gives invalid arguments, the dispatcher gives answers, empty searches, and misses
  with their kinds, a reply of the dispatcher passes its kind through, the boundary gives an internal error, and the
  text equals the answer of `Invoke` for every kind of call.
- **No I/O and threads**: no listing or read after creation, and the same answers from many threads.
- **Same on every target**: a continuation call whose query holds letters beyond ASCII, a ligature, the soft hyphen,
  HTML characters, a no-break space, a line separator, a byte order mark, a private use character, and a letter outside
  the Basic Multilingual Plane is written alike on .NET 8 and later and on .NET Framework 4.8.1.
