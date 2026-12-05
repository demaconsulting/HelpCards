### AgentArgumentReader Verification Design

#### Verification Approach

The reader is tested directly in `AgentArgumentReaderTests.cs` and `AgentArgumentReaderTests.Json.cs` by reading JSON
text and comparing the arguments or the message. No mocks, no catalog.

#### Test Environment

Standard xUnit v3 runner on every test target framework, including .NET Framework 4.8.1 (Windows), which runs the
netstandard2.0 build and its own JSON reader.

#### Acceptance Criteria

All tests in both files pass on every test target framework; every row of the argument table of the contract has a test.

#### Test Scenarios

- **Nothing to ask for**: null, empty, white space, JSON null, and empty objects.
- **Valid properties**: all properties, trimmed text, absent text, repeated properties, the limits of `maxResults`,
  and an `offset` of 0.
- **Invalid JSON**: several malformed texts, the two objects to send (valid in every catalog), and a document that is
  too deep.
- **Not an object**: arrays, strings, numbers, and booleans.
- **Unknown property**: the first in ordinal order, before the types.
- **Wrong types**: each text property, each wrong `maxResults` (including `5.0`), each wrong `offset` (negative, text,
  a fraction, too large), and the order in which types are checked.
- **Query alone**: a query with a topic, with an example, and with both is rejected with the same message, and a topic
  with an example is accepted.
- **Same on every target**: malformed texts of every kind give the reason, line number, and byte position of
  `System.Text.Json`; escapes, white space, literals, numbers, and repeated names are read alike; numbers that are not
  integers in range are refused; and lone surrogates throw the exceptions of `System.Text.Json`.
