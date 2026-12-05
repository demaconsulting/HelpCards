## Presentation Subsystem Verification Design

This document describes how the Presentation subsystem is verified.

### Verification Approach

The subsystem is verified by integration tests in `PresentationTests.cs` that create catalogs with the builder of the
Composition subsystem from the embedded `simple` fixture and from in-memory sources, and then use only the public face
of the Presentation subsystem: `HelpRenderOptions` and the `Render` members of `HelpCatalog`. Output is compared exactly
with golden files of the `render` fixture; the golden files are the recorded output of the `simple` fixture in every
format and link style, each followed by one line feed. The Markdown and JSON golden files are the byte-for-byte evidence
that the body reflow of the text format leaves those formats unchanged. Nothing is mocked. The contract documents of the
specification are checked verbatim at unit level.

### Test Environment

- xUnit v3 under the .NET SDK, run by `build.ps1` and CI on every supported target framework.
- The golden files are embedded in the test assembly by the packaged MSBuild targets, with the other fixtures, and use
  LF line endings only.
- The determinism scenario changes the current culture of the test thread and restores it; there are no sleeps and no
  timing assertions.

### Acceptance Criteria

The subsystem passes when every scenario below passes on every target framework. Every rendering must equal its golden
file exactly, every JSON document must be one line of ASCII with the contract version and no null, wrapping must keep
every line of a text card within the width (except a single word or code span that is longer), Markdown and JSON must
keep the body exactly as the links are written, and the output must not depend on the culture of the machine.

### Test Scenarios

- **Text golden files**: the guide card and the index of the `simple` fixture as text.
- **Markdown**: the guide card as Markdown equals the golden file and does not change when a narrow width is set.
- **JSON golden files**: the card, the index, and the examples document as JSON.
- **Link styles**: the command and the Markdown link style golden files, the JSON command, and a custom command
  template; a link to an example of the containing card is the full command in the command style, a link that names the
  card in the Markdown style, and short in the plain style, and the JSON body and its links agree; a plain link that
  starts a sentence of a text card starts with a capital letter, and one inside a sentence does not; a command link
  that starts a sentence is a capitalized phrase followed by the command, still wrapped within the width.
- **Examples**: the examples document with the own examples in full and the descendants only listed, the card with the
  content of its examples in fences, and one example alone as exactly its content.
- **Expected results**: the examples document of the `runnable` fixture shows the exit code and the expected output
  after the fence, one example alone is exactly its content, and the JSON examples document appends `exitCode` and
  `expect`.
- **Lists**: the index down to the roots, a card list, search results, and the sentence for no results.
- **Wrapping**: a narrow width wraps the generated lines and the body to the same width, as the narrow golden file
  records, and a width of zero switches wrapping off.
- **Width bound**: every card, the index, the card list, the examples documents, and a search of every sample source
  (the embedded fixtures, including the `search` excerpts of real tool cards, and the default-embedding library) in
  text at widths 80 and 40 keep every line within the width, except headings, code, tables, and one word, code span, or
  command longer than the width; a second test proves that the audit tells these exceptions from a paragraph line.
- **Body reflow**: a text card whose body holds a code span longer than a line keeps every line within the width with
  the span broken at its spaces, while Markdown keeps it on one line; a text card whose links expand to long commands
  fits the width with every command whole, its list
  item aligned, and its words in order; the Markdown card and the JSON body equal the formatted body, and the JSON
  document is the same at the widths 20, 78, and 0.
- **Options**: the defaults, and the argument errors for a width, a format, and a command template.
- **JSON contract**: a card of the contract source with commands, a replaced top-level object, and the error document
  of every code on one line of ASCII.
- **JSON error body**: a callback that writes the members of an error replaces the default members inside the default
  envelope and inside a replaced top-level object, the text it writes is escaped to ASCII, and an unknown code is still
  rejected.
- **Determinism**: two renderings under two cultures are equal, use LF only, and have no trailing line feed.
