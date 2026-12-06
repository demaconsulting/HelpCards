### CliDispatcher Verification Design

#### Verification Approach

The dispatcher is tested through the helper in `CliDispatcherTests.cs` and `CliDispatcherTests.Modes.cs`, with catalogs
created from the embedded `simple`, `big`, `lib-a`, and `lib-b` fixtures and from in-memory sources. A harness provides
in-memory writers, a counting factory, and a fixed console width. Documents are compared with the golden files of the
`cli` fixture, which are the recorded output of the helper, each followed by one line feed. No mocks.

#### Test Environment

Standard xUnit v3 runner; the embedded fixtures; no sleeps or console access.

#### Acceptance Criteria

All tests in the two files pass, every document equals its golden file exactly, and every error goes to the channel and
exit code of the contract.

#### Test Scenarios

- **Index**: the usage, preamble, section, topics, and options in text; the topics as paths to type under the heading
  that shows the command, and no footer; the options line, ending with the help options, with and
  without the language option; the whole tree; the
  JSON index with and without usage lines.
- **Card**: the card with command links in text and Markdown, a link that starts a sentence beginning with a capital
  letter, and the path as words, slashes, alias, and other case;
  the tags and aliases left out in text and Markdown (also when the card is found by its alias) and kept in JSON.
- **Examples**: the examples in full with the cards below only listed, one example alone, the qualified name, a missing
  example (the card's own examples by name and those below by qualified name, the first ten of twelve listed and the
  others counted, then the command that lists the examples of the card), two cards below with examples of the
  same names listed once each by qualified name, and an ambiguous name below a mount.
- **Not found**: the command of the closest card on its own line, also for an alias of a card below another card typed
  at the top level, the names at the level, a card without subtopics, and a far name at the top whose hint uses the
  command template; eleven names are all listed (`CliDispatcher_Run_UnknownCardUnderElevenChildren_ListsAllEleven`);
  more than eleven names list the first ten and count the others while the JSON candidates keep every
  name, and ten are listed without a count; the line after the names says what it lists (the topics, or the subtopics of
  the parent); the hint tells how to search, in text and in the JSON hint, with the typed words for several words or one
  far word and with the placeholder for a misspelled name. An unknown word after a valid path suggests the command of
  that path and names the word to leave out (`Did you mean 'tool help diagram chart settings', without 'more'?`), with
  no list line, for a leaf and for a card with subtopics, and so does the leaf `guide/usage/x`
  (`CliDispatcher_Run_UnknownWordAfterValidPath_SuggestsThePrefixWithoutTheWord`,
  `CliDispatcher_Run_UnknownCard_TopLevelFarNameAndLeafParent`); `diagram chart sett`, the start of the subtopic
  `settings`, suggests that subtopic instead (`CliDispatcher_Run_PrefixOfSubtopic_SuggestsTheSubtopic`).
- **Ambiguous name**: a bare name that two cards share exits with 2 and lists their global ids, in text and in JSON.
- **Error width**: a usage hint wider than the width continues on lines indented by two spaces; an unknown topic at a
  width of 30 wraps the error line with the same indent, at 80 keeps it on one line, and a usage
  error wraps at the default width of the options.
- **Search and tags**: ranked results with and without matches, restriction by tag and source, an unknown tag, and a
  catalog without tags; a search of two words ranks the card with both first and keeps the card with one word strong in
  JSON, a search whose results are all weak lists them after a blank line under
  `No strong matches; possibly related:` in text, and a search whose best card is weak keeps it first, marks every
  result weak in JSON, and lists all eight in rank order under that label in text
  (`CliDispatcher_Run_SearchBestCardIsWeak_KeepsItFirstAndMarksTheRestWeak`); a text search
  lists paths under a heading that shows the command, leaving at least 40 columns for the summaries at a width of 80,
  and a heading wider than 80 wraps before `(reqstream help <topic>):`, never inside it
  (`CliDispatcher_Run_SearchHeadingWiderThanTheWidth_KeepsTheCommandTogether`).
- **Sources**: the index restricted by source, an unknown source, and the filter of the JSON tag listing.
- **Failures and channels**: usage errors in text and JSON, a defective catalog, a factory that returns nothing, and
  line feeds only.
- **Tool contract** (`CliDispatcherTests.Contract.cs`): an envelope of the tool wraps the index, card, examples,
  example, search, and tag documents; an error body of the tool is written inside the envelope for a usage error and
  for a name that is not found, and receives the code, message, hint, and candidates of every kind of failure (usage
  error, unknown card, unknown example, ambiguous example name, unknown source, unknown tag, and a missing catalog);
  `--format json` asks for the contract of the tool like `--json`; the envelope and the error body work independently;
  text errors are unchanged; the exit codes of the tool apply to usage errors, names that are not found, and a defective
  or missing catalog, success and the other codes are mapped independently, and the exit code of a fallback answer is
  kept; with nothing set the documents and exit codes are those of the contract of the helper.
- **Text errors** (`CliDispatcher_Run_TextError_ReceivesUnwrappedHintAndWidthAndWritesItsText`,
  `CliDispatcher_Run_TextErrorReturningNull_WritesNothingAndKeepsTheExitCode`,
  `CliDispatcher_Run_WithoutTextError_WritesTheDefaultLines`): the text that the callback returns replaces the default
  lines for an unknown example at width 80, an unknown card in Markdown, and a usage error, and an empty text writes
  nothing; a null text writes nothing in text and in Markdown and keeps the exit code 2; the callback gets the unwrapped
  hint (one sentence wider than 80), every candidate, the width 80, 0 for Markdown, and the default width 78 with no
  candidates for a usage error; JSON does not call it; the exit codes stay 2; without the callback the default lines
  wrap each long hint sentence with a hanging indent of two spaces within 80.
- **Extensions**: the fallback answer before the catalog is created, no answer, the language, the default and explicit
  widths, `auto` with and without a console, and the command template.
