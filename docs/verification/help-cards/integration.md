## Integration Subsystem Verification Design

This document describes how the Integration subsystem is verified.

### Verification Approach

The subsystem is verified by integration tests in `IntegrationTests.cs` that create catalogs with the builder of the
Composition subsystem from the embedded fixtures and from in-memory sources, create the command-line helper and the
knowledge tool over them, and then use only their public faces: `HelpCli`, `HelpCliOptions`, `HelpAgentTool`, and
`HelpAgentToolOptions`. The helper writes to in-memory writers and a counting catalog factory records when the catalog
is created; a counting file provider records every listing and read. Nothing is mocked. The golden files of the `cli`
fixture are compared at unit level and in the system tests.

### Test Environment

- xUnit v3 under the .NET SDK, run by `build.ps1` and CI on every supported target framework.
- The fixtures and golden files are embedded in the test assembly by the packaged MSBuild targets; golden files use LF
  only.
- The width of the console is supplied by a function of the test, never read from the machine; there are no sleeps and
  no timing assertions.

### Acceptance Criteria

The subsystem passes when every scenario below passes on every target framework. A command that is not a help command
must never create the catalog or read a resource; every exit code and error channel must follow the contract; every
wrong argument of the tool, a query together with a topic included, must be answered with text; and no answer may be
longer than the limit.

### Test Scenarios

- **Gate**: no arguments, an option, another command, and a different verb return false without creating the catalog or
  reading a resource, and the footer is constant; the help verb creates the catalog once.
- **Option table**: the index, a card, examples, one example, a search, a tag listing, and a source restriction each
  answer in text, Markdown, and JSON, and the JSON documents have the expected kinds.
- **Failures**: a usage error exits with 2 on the error writer, an unknown card exits with 2, and a defective catalog
  exits with 70; the JSON forms are documents on the output, for a not-found card and for an ambiguous example (with
  its candidates).
- **Restrictions and misses**: a source restriction hides the other source; an unknown source, tag, card, and example
  exit with 2 and name the valid names or the closest name; one example prints as exactly its content.
- **Help options and search words**: `--help` gives the index and `-h` with a path gives the card; a search of three
  unquoted words finds the card; an unknown path of two words suggests a search for them.
- **Names anywhere**: a bare name that two cards share is ambiguous in the help command and in the knowledge tool, and
  a leaf name typed at the top level suggests the command of its card.
- **Text chrome**: the index of the whole tree lists the topics as paths to type under a heading that shows the command
  and ends with the options line; a card found by its alias leaves out its tags and aliases in text, and JSON keeps the
  tags.
- **Extensions**: a preamble and sections in the index, a fallback answer with its exit code, the width of the console,
  the culture passed to the factory, and a command template.
- **Catalog configuration and writers**: the tool name and the version set once in the options reach the cards, the
  commands, and the JSON documents, and the same configuration validates the catalog of the tests; output and error
  providers route the writes of a command and a silent provider writes nothing.
- **Tool contract**: an envelope, an error body, and exit codes of the tool apply to a usage error, a name that is not
  found, and a catalog that cannot be created, in JSON, and to the success document; a helper that sets none of them
  keeps the default envelope, body, and exit codes; a text error callback of the tool writes a usage error and an
  unknown card at width 40 in its layout, with the labeled hint within the width and the exit code of the tool
  (`Integration_Cli_TextError_WritesTheLayoutOfTheToolWithinTheWidth`).
- **Tool creation**: the default name and a name chosen by a host, the schema text, the generated description, and
  options that are checked at once (a bad name, a limit out of range, null catalog).
- **Tool calls**: over a catalog of two sources, the index with one block for each source, a card, an example, and a
  search with a limit.
- **Tool arguments**: invalid JSON, a non-object, an unknown property, a wrong type, an out-of-range maximum, unknown
  names, and a lone surrogate are all answered with text and never throw.
- **Budget**: a long card is cut at a line end within the limit with the trailer that names the next call, and
  following the next offsets reads the card in parts that each fit the limit to its last line, with an offset past the
  end answered as invalid arguments; using the tool reads no file after the catalog is created and hostile text never
  makes it throw. The exceptions of the tool boundary and the
  pass-through of unrecoverable ones are verified at the unit level (`HelpAgentTool`).
- **Structured result**: over two mounted libraries, the index and a search without results are answers, an unknown
  property is invalid arguments, an unknown topic and source are not found, and each text equals the plain answer.
