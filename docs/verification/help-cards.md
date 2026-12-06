# System Verification Design

This document describes the system-level verification strategy for HelpCards.

## Verification Approach

The HelpCards system is verified through system-level integration tests that
exercise the library as a whole from the perspective of a consumer. Tests use the packaged
MSBuild files exactly as an adopting project would, build catalogs from sources, and assert on
observable outputs, without relying on knowledge of internal implementation details. No mocking
or stubbing is required at the system level — the entire integrated system is exercised as it
would be used by a real caller.

System tests reside in `HelpCardsTests.cs` within the
`DemaConsulting.HelpCards.Tests` project. Fixture sources are embedded in that project through the
packaged targets with `HelpCardsDirectory` set to `Fixtures`, so every fixture is loaded the way an
adopter's embedded cards are loaded.

## Test Environment

- **Framework**: xUnit v3 running under the .NET SDK
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline
- **Dependencies**: No external services, databases, or network access required
- **Projects**: the test project imports the packaged props and targets; the source-less project
  `DemaConsulting.HelpCards.Tests.EmbeddingDefault` keeps every embedding default and is loaded by
  assembly name
- **Isolation**: Each test method builds its own inputs; no shared mutable state between tests

## External Interface Simulation

The system has no external interfaces requiring simulation. It is a pure in-process .NET library
with no network calls or platform services. System tests call the public API directly
with controlled inputs and verify returned values and thrown exceptions. File system access is
limited to temporary directories created by the tests themselves.

## Test Scenarios

### Embedding: Default Directory Uses the Assembly Name Prefix

**Test**: `HelpCards_Embedding_DefaultDirectory_UsesAssemblyNamePrefix`

Loads the source-less project that keeps every default and lists its embedded resources. Asserts
that every file of its `Help` folder is embedded under the assembly name followed by `.Help/`.

### Embedding: Overridden Directory Embeds Every File

**Test**: `HelpCards_Embedding_OverriddenDirectory_EmbedsEveryFileUnderPrefix`

Lists the resources of the test project, which overrides `HelpCardsDirectory`. Asserts that the
files of the embedding fixture, including a nested folder and a non-Markdown data file, are embedded
with `/` separators after the loader's separator conversion.

### Embedding: Embedded Resource Reads Authored Content

**Test**: `HelpCards_Embedding_EmbeddedResource_ReadsAuthoredContent`

Reads one embedded card as UTF-8 text and asserts that it holds the authored content.

### Sources: Assembly and Memory

**Tests**: `HelpCards_Sources_Assembly_ReadsEmbeddedCards`, `HelpCards_Sources_Memory_ReadsFiles`

Reads the same kind of cards from the embedded fixture of the test assembly and from in-memory text, creates a
catalog from each, and asserts that each yields its cards and titles; the embedded assembly
source also yields the source name from its description and the content of an example read from a data file.

### Sources: Construction Performs No I/O

**Test**: `HelpCards_Sources_Construction_PerformsNoIo`

Creates sources over a directory that does not exist yet, and over an assembly prefix that matches nothing, and derives
other sources from them with a name, tokens, and an import. Then it creates the directory with a card and asserts that
a catalog created afterwards finds the card, which proves that creating and deriving sources read nothing.

### Front Matter: Valid Subset

**Test**: `HelpCards_FrontMatter_ValidSubset_ReadsCard`

Reads a card that uses comments, single- and double-quoted values, a list, a list of maps with a literal
block for example content, and an extension key, and asserts every value.

### Front Matter: Unsupported Constructs and Unknown Keys

**Tests**: `HelpCards_FrontMatter_UnsupportedConstruct_ReportsFileAndLine`,
`HelpCards_FrontMatter_UnknownKey_ReportsKeyAndAllowedKeys`

Reads a card with a flow sequence and a card with a misspelled key, and asserts that the problems carry the
rule, the file, and the line, and that the key problem names the key and the allowed keys.

### Front Matter: Extension Keys and Schema

**Test**: `HelpCards_FrontMatter_ExtensionKeysAndSchema_AreKeptAndEnforced`

Creates a catalog whose card has two extension keys and a source description with schema 1, and asserts the extensions
of the card and the schema of the source. Creates a catalog from a source description that omits the schema and asserts
that the schema is 1, one with schema 2 and asserts that the schema is 2, and one with schema 3 and asserts the single
`schema-unsupported` problem.

### Tokens: Replacement and Unknown Tokens

**Tests**: `HelpCards_Tokens_BuiltInAndSourceTokens_AreReplaced`, `HelpCards_Tokens_UnknownToken_ReportsFileAndLine`,
`HelpCards_Tokens_EscapeAndOptOut_ShowLiteralBraces`

Reads cards that use the built-in tokens and a token of the source, and a card with an unknown token on its
second body line; asserts the replaced text and the exact file and line of the problem. Creates a catalog from files
whose card has an example with an escaped data file (`pkg\{{Package}}`), one with `tokens: false` and a data file
`pkg{{Package}}`, and an escape in the body; asserts with `FindExample` that both examples give `pkg{{Package}}` and
that the body shows `{{`, and that a real unknown token next to an escape still fails with `token-unknown`.

### Cultures: Per-File Selection With Fallback

**Test**: `HelpCards_Cultures_Translation_IsSelectedPerFileWithFallback`

Creates catalogs for `de-DE` and for the neutral culture and asserts that the language translation is used for
the translated card only and that the neutral culture ignores translations.

### Links: Recognition and Typos

**Test**: `HelpCards_Links_OutsideCode_AreRecognizedAndTyposReported`

Creates a catalog from a body with a local link, a link to a source that is absent, and a link in a code span, and
asserts the text of the body; creates a catalog from a body with a typo and asserts the rule and the line of the
problem.

### Diagnostics: Fields and Collection of All Defects

**Tests**: `HelpCards_Diagnostics_Defects_AreReportedWithAllFields`,
`HelpCards_Diagnostics_SeveralDefectiveFiles_AreAllCollected`

Creates a catalog from a source with a bad file name and asserts all six fields of the problem in the exception;
creates a catalog from a source with three different defects in three files and one valid card and asserts that all
defects are reported and the valid file is not.

### Catalog: Tree, Aliases, Tags, Examples, and Links

**Tests**: `HelpCards_Catalog_SimpleFixture_ExposesTreeAliasesTagsExamplesAndLinks`,
`HelpCards_Catalog_Create_IsImmutableAndReadsNoFilesAfterwards`

Creates a catalog from the embedded `simple` fixture and asserts the cards in depth-first order, the children, the tags,
the see-also cards, the example kinds, and a body with plain-style links, a link to an absent library written as text,
and a code span that is not a link. A second test creates a catalog over a directory, deletes the files of the
directory, and proves that the catalog still answers with the same cards, bodies, views, and renderings, and cannot be
changed.

### Ordering: Children List, Order, and Name

**Test**: `HelpCards_Ordering_OrderFixture_FollowsChildrenOrderThenName`

Creates a catalog from the `order` fixture and asserts the roots and the children of one card in the order the
children list, the order values, and the names give.

### References: Forward and Broken

**Test**: `HelpCards_References_BrokenAndForwardReferences_AreHandled`

Creates a catalog whose first card links forward, and tries to create a catalog from a source with a broken see-also
entry, card link, and example link; asserts the plain text of the forward link and the rule and line of each broken
reference.

### Multiple Sources: Mounts, Imports, Overlays, and Links

**Tests**: `HelpCards_MultiSource_MountedLibrariesAndApp_ComposeOneCatalog`,
`HelpCards_MultiSource_AbsentSources_DegradeToDisplayTextAndSkipOptionalOverlays`,
`HelpCards_MultiSource_Collisions_AreCollectedInOneException`

Creates a catalog from the embedded `lib-a` and `lib-b` libraries mounted under their names and the `app` source added
flat after them, which imports `lib-a`. Asserts the roots and sources in registration order, the tokens and bare links
of the application, the overlay that changes a library card, and the links between the libraries. A second test
creates a catalog from a source with a link, a see-also entry, and an optional overlay for a source that is not
present, and asserts the display text, the empty see-also list, and the informational problems. A third test asserts
that a shared card id, a shared mount, and a shared source name are reported together in one exception, and that the
problem of a clash names the source it clashes with.

### Lookup: Paths and Examples

**Test**: `HelpCards_Lookup_PathsAndExamples_FindCardsAndExamples`

Finds a card by alias path, finds nothing for an unqualified id, lists the valid names of a failed path, and finds
examples by name and by card form.

### Examples: Names per Card

**Test**: `HelpCards_Examples_Names_AreUniquePerCardAndResolveOwnCardFirst`

Creates a catalog in which a card and its child both have an example of the same name and a card without examples has
two children that both have it. Asserts that the links of the card name their own owners, that `FindExamples` returns
every match without a limit, only the card's own example for a limiting card that owns the name, and both cards below
a card that has none, and that a repeated name in one card is `duplicate-example` and a link that finds the name in
two cards below it is `ambiguous-reference`.

### Views: Subsets and Hidden Targets

**Test**: `HelpCards_Views_FilterSourceWhereWithout_ShowSubsetsAndHideTargets`

Combines a tag view with an id view, asserts the lifted roots, that the catalog is unchanged, that a hidden card is
written as its title in another card, and that an unknown id is an argument error.

### Vocabulary: Tags and Expected Roots

**Test**: `HelpCards_Tags_VocabularyAndExpectedRoots_AreEnforced`

Creates a catalog with a closed tag vocabulary, a required tag, and expected roots that the source does not match, and
asserts the rules of all problems in display order.

### Diagnostics: Failure Model

**Test**: `HelpCards_Diagnostics_CreateFailure_ThrowsCatalogExceptionForDefectsAndArgumentExceptionForMisuse`

Creates a catalog from a source with two defects and asserts that the catalog exception carries both errors, and that
a null callback and a builder without a source are argument errors.

### Thread Safety and Determinism

**Tests**: `HelpCards_ThreadSafety_ParallelUse_IsConsistent`, `HelpCards_ThreadSafety_ParallelRendering_IsConsistent`,
`HelpCards_Determinism_CreateTwice_IsEqualRegardlessOfCurrentCulture`,
`HelpCards_Determinism_RenderTwice_IsEqualRegardlessOfCurrentCulture`

Fifty parallel workers share one catalog, make views with a counted predicate, read bodies, search, ask for suggestions,
and resolve a failed path; every result is equal and every call is counted. Forty parallel workers render the guide card
as text and JSON and with a counted link callback in a view; every output equals the expected one and the callback is
called the same number of times by every worker. Two creations and two renderings under the current cultures `tr-TR` and
`de-DE` give equal results.

### Rendering: Text, Markdown, and JSON Golden Files

**Tests**: `HelpCards_Rendering_SimpleFixtureText_EqualsGolden`,
`HelpCards_Rendering_SimpleFixtureMarkdown_EqualsGolden`, `HelpCards_Rendering_SimpleFixtureJson_EqualsGolden`

Renders the guide card and the index of the embedded `simple` fixture as text, Markdown, and JSON, and compares each
with its golden file exactly. A golden file holds the output followed by one line feed.

### Rendering: Link Styles and Examples

**Tests**: `HelpCards_Rendering_LinkStyles_WriteTargetsInEachStyle`,
`HelpCards_Rendering_Examples_ArePrintedInFullOrAlone`

Formats the guide body in the plain, command, and Markdown styles and with a callback, and asserts one link of each,
including the link to an example of the guide card itself (short only in the plain style; the full command or a link
that names the card in the others). Renders the examples document of the guide card in the command style and compares it
with its golden file, and prints one example of a card below it alone, asserting that the result is exactly its content.

### Examples: Save-As and File

**Test**: `HelpCards_Examples_SaveAsAndFile_Schema2SplitsAndSchema1StillReads`

Reads the schema 2 `runnable` fixture and asserts the save-as names of its source examples, including the name that
defaults to the last segment of a file, and reads the schema 1 `simple` fixture and asserts that the whole path of the
file is still the name. Composes three defective sources and asserts the rule and the message of each: inline content
in schema 2 without `save-as` (`key-missing`), `file` together with `content` in schema 2 (`value-invalid`), and
`save-as` in a source of schema 1 (`key-unknown` with the hint about schema 2).

### Examples: Expected Results

**Test**: `HelpCards_Examples_ExpectedResults_AreReadExposedAndShown`

Creates the catalog of the embedded `runnable` fixture, whose command examples state `exit` and `expect`, and asserts
the exit code and the fragments of a command with a literal block and of one with a plain value. Renders the examples
document and asserts the expected-result lines after the fence, renders one example as JSON and asserts the appended
`exitCode` and `expect`, prints one example alone and asserts that it is exactly its content, and creates a catalog with
an exit code of 300 and asserts the one `value-invalid` problem.

### Rendering: Card Lists and Wrapping

**Test**: `HelpCards_Rendering_CardListsAndWrapping_WrapTextToOneWidth`

Renders the list of all cards as text and as Markdown and asserts one aligned line per card, equal in both formats and
without a trailing line feed. Renders the index at width 30 and asserts that text lines are wrapped to the width and
that Markdown is not wrapped. Renders the guide card at width 30 and asserts that every line, body included, fits the
width unless it is one unbreakable word, and that the Markdown card at width 30 equals its golden file.

### Rendering: Expanded Links Reflow in Text Only

**Test**: `HelpCards_Rendering_ExpandedLinks_ReflowInTextOnly`

Formats the body of the guide card of the `simple` fixture in the command style and asserts that an expanded line is
wider than 78 columns. Renders the card as text at the default width and asserts that every line fits 78 columns
unless it is one unbreakable word, with the expanded commands whole. Renders the card as Markdown with Markdown links
and asserts that it equals its golden file, and renders it as JSON and asserts that the body equals the formatted body.

### JSON Contract

**Test**: `HelpCards_JsonContract_Documents_AreOneAsciiLineWithoutNull`

Renders the index, a card, examples, one example, search results, and a card list as JSON; parses each, asserts the
contract version, the success flag, the kind, that the text contains no null and no character outside printable ASCII.

### No Dependencies

**Test**: `HelpCards_NoDependencies_ReferencedAssemblies_AreFrameworkOnly`

Reads the assemblies that the library assembly references and asserts that each is part of the framework.

### Public API Surface

**Test**: `HelpCards_PublicApi_ExportedTypes_MatchTheFrozenSurface`

Lists every exported type of the library assembly with the names of its public members, without the members that the
compiler writes, and compares the list exactly with the documented surface of this release. Each experimental type or
member is listed with its diagnostic id (such as `[HELPCARDS001]`), so a member that loses or gains the experimental
marking also fails the test. A type or member that becomes public by accident, or one that is missing, fails the test.

### Cultures: Catalog

**Test**: `HelpCards_Cultures_Catalog_ExposesTranslatedCardsWithBodyCulture`

Creates the `i18n` fixture for `de-DE` and asserts the translated title and the culture of the body of three cards: a
region translation, a language translation, and a card without translation.

### Validation: Problems and Assertion

**Test**: `HelpCards_Validation_SourcesAndCatalogs_ReportProblemsAndAssert`

Validates the embedded `simple` fixture and gets no problem, validates a source with a broken link and gets the error
without an exception, validates a source with a long summary and gets one warning, and asserts that `AssertValid` throws
one exception with the same error and accepts a catalog that only has a warning. It also validates a card with a long
line inside a fenced block with a line limit only and gets one `line-length` warning, and with a fence limit as well and
gets none. The other quality warnings of the requirement are verified by the scenarios of the Testing subsystem
(`docs/verification/help-cards/testing.md`).

### Validation: Running the Examples

**Test**: `HelpCards_Validation_RunExamples_MaterializesRunsAndReportsMismatches`

Runs every command example of the embedded `runnable` fixture through a delegate that returns the stated results and
asserts that three commands ran in catalog order with the arguments after the tool name, that the files of the card were
saved, and that the report succeeded (CRLF in the output accepted). Runs it again with a delegate that gives another
exit code and other output and asserts the `example-exit-code` and `example-output` problems and the exception of
`AssertSucceeded`.

### Validation: Examples and Command Lines

**Test**: `HelpCards_Validation_Examples_AreEnumeratedAndCommandsParsed`

Enumerates the examples of the `simple` fixture, takes the first command, and asserts that it parses into the
arguments after the tool name and that a command with a pipe is rejected with the character in the error.

### Validation: Markdown Helpers

**Test**: `HelpCards_Validation_MarkdownHelpers_ReadHeadingsSectionsAndBullets`

Reads the headings, the bullets of one section, and the text of another section of a body that has a fenced block
with a line that looks like a heading, and asserts that the fenced line is ignored.

### Validation: Embedded Resources and a Directory

**Test**: `HelpCards_Validation_CompareToDirectory_ReportsFilesOnOneSideOnly`

Copies the embedded `simple` source to a temporary directory, removes one file and adds one, and asserts that both
are reported, in path order, with the rule `resources-mismatch`.

### Search: Ranking and Suggestions

**Tests**: `HelpCards_Search_BigFixture_MatchesRankingGolden`, `HelpCards_Search_LimitsAndViews_RestrictResults`,
`HelpCards_Search_InflectedAndBodyWords_FindCardsAndFlagWeakMatches`,
`HelpCards_Search_NaturalLanguageQuestion_FindsTheNamedCardFirstAndStrong`,
`HelpCards_Search_GenericWordQuery_KeepsTheCardThatMatchesEveryWord`,
`HelpCards_Search_ResultBelowAWeakResult_IsWeakInEveryFormat`, `HelpCards_Suggestions_UnknownNames_SuggestClosest`

Ranks ten queries over the twelve-card `big` fixture under the Turkish culture and compares the scores and matched
fields with the golden report. A second test limits a search by count, tag, and source and asserts that a card hidden
by a view is not found. A third test searches the `search` fixture, short excerpts of real tool cards, for an
inflected word and for a word of the body only, and asserts the card found first and its weak flag. A fourth test
asks two questions in natural language, with connective words and a word that the named card lacks, and asserts that
the named card is first and strong. A fifth test searches a catalog in which nine cards have, in their title, one word
of a two-word query that every card carries, and one card has both words in its body, and asserts that the catalog and
the knowledge tool keep that card first, that every result is weak, and that the knowledge tool lists them under
`No strong matches; possibly related:`. A sixth test searches three cards where a card found only in its body ranks
between two cards whose titles matched, and asserts that the card below it is weak in the results, in the text
grouping under `Possibly related:`, and in the JSON `weak` keys. Asks for
suggestions for a misspelled name, alias, and id, for the start of a name too far for a typo (`deploy roll`, `roll`),
and for the global id of the closest card of a failed path, also for a leaf name typed at the top level, and for the
longest valid prefix of `diagram chart settings more`.

### Command Line: Help Verb and Options

**Tests**: `HelpCards_Cli_HelpVerb_RunsHelpAndLeavesOtherCommandsAlone`, `HelpCards_Cli_Options_SelectModesAndFormats`,
`HelpCards_Cli_OptionRules_RejectConflictsAndFilterBySource`, `HelpCards_Cli_HelpOption_PrintsIndex`

Passes commands that are not help to a helper whose factory throws and asserts that none is answered and the catalog is
never created; runs the help verb with a card path and compares the card with its golden file; runs the index, the
examples, a search, and a tag listing and compares each with its golden file; runs a card in Markdown and one example
alone and asserts the Markdown layout and the exact content. The option-rules test runs nine combinations that cannot be
combined and asserts exit code 2, the message that names the pair, and an empty output; runs a search with a tag and
with a source and an index with a source over two mounted libraries and asserts that the results are restricted; and
asserts the error of an unknown source. The help-option test runs `help --help` and `help -h` and asserts the same index
with exit code 0, and a search of two unquoted words that finds its card.

### Command Line: Width

**Tests**: `HelpCards_Cli_EveryFixtureCard_FitsWidth`, `HelpCards_Cli_LongCommandSpanInBody_FitsWidth`,
`HelpCards_Cli_HostHintLabel_FitsWidth`

A card whose body holds a command of more than eighty characters in a code span is printed at `--width 80` with every
line within the width. Runs the help command with `--width 80` and `--width 40` over every sample catalog (the embedded
fixture sources and the default-embedding library): the index, the full index, every card, the examples of every card,
an unknown topic, and a search. Every line of the output and of the error output must fit the width, except a heading,
code, a table, or one word, code span, or command longer than the width. A tool that writes the errors itself as
`Error: {code}: {message}` with the hint after `Hint: ` (through the text error callback and `FormatHint`) keeps every
line of an unknown example with long names and of an unknown word after a valid path within 80 columns.

### Command Line: Exit Codes and Extensions

**Tests**: `HelpCards_Cli_Failures_UseExitCodes`, `HelpCards_Cli_Extensions_FallbackSectionsWidthAndLanguage`

Runs an unknown card in text and JSON and a defective catalog, and asserts the exit codes 2 and 70, the channel, and the
golden files. Runs a helper with index sections, a fallback resolver, a console width, and the language option, and
asserts the sections, the answer and exit code of the resolver, and the culture the factory received. Runs a helper with
usage lines, a preamble, and a command template and asserts the layout of the index and the commands in the topics and
the links.

### Command Line: Configuration and Writers

**Tests**: `HelpCards_Cli_Configuration_ToolNameAndVersionAreSetOnce`,
`HelpCards_Cli_Writers_ProvidersRouteOutputAtCommandTime`

Creates a helper whose options hold the tool name, the version, and a catalog configuration, and asserts that the cards,
the commands of the links, and the JSON index show the one name and the one version, that the validator accepts the
catalog of `GetCatalogConfiguration`, and that options with both a configuration and a factory are rejected. Creates a
helper with writer providers, runs a card and an unknown card, switches a flag that makes the providers return a silent
writer, runs two more commands, and asserts that the silent ones wrote nothing.

### Command Line: Tool Contract

**Tests**: `HelpCards_Cli_ToolContract_EnvelopeErrorBodyAndExitCodesFollowTheTool`,
`HelpCards_Cli_ToolContract_UnsetKeepsTheDefaultDocumentsAndExitCodes`, `HelpCards_Cli_HostHintLabel_FitsWidth`

Creates a helper whose options hold an envelope, an error body, and the exit code 1 for every failure, as a tool with an
established JSON contract sets them, and routes the writes through providers. Runs a card as JSON, a usage error as
JSON, and an unknown card as text, and asserts the envelope of the tool, the error shape of the tool written inside it
character for character, the exit codes 0, 1, and 1, and the text error on the error writer. Runs a helper that sets
none of the three and asserts the default envelope, the default error body, and the exit codes 0, 2, and 70.

### Agent Tool: Calls, Schema, and Resilience

**Tests**: `HelpCards_AgentTool_Calls_AnswerIndexCardExampleAndSearch`,
`HelpCards_AgentTool_SourceAndTag_RestrictIndexAndSearch`, `HelpCards_AgentTool_Schema_IsTheSpecifiedText`,
`HelpCards_AgentTool_BudgetAndBoundary_CutAnswersAndNeverThrowForBadInput`

Creates the tool under the name `canvasnet_help` and asks for the index, a card, an example, and a search; compares the
schema with the text of the contract; cuts a long card at the output limit and sends text that is not JSON, JSON that is
not an object, and values of the wrong type, asserting that every call is answered with text. Asks over two mounted
libraries for the index and a search restricted by\nsource and by tag, for an unknown source and tag, and for an example
scoped by a topic, and asserts the cards that appear\nand the valid values that the answers name.

### Agent Tool: Long Answers in Parts

**Test**: `HelpCards_AgentTool_LongCard_IsReadCompletelyInParts`

Creates the tool with an output limit of 1000 over a card of 300 lines and follows, as an agent does, the call that each
trailer names until an answer has none; asserts that every answer fits the limit and that every line of the card
appears in exactly one answer.

### Agent Tool: Structured Result

**Test**: `HelpCards_AgentTool_Result_TellsTheHostWhetherAndWhyACallFailed`

Over the mounted libraries and the application, asks for a card, a search without results, a maximum out of range, and
an unknown topic through the structured result, and asserts that the first two are answers and the others are invalid
arguments and not found, with the same text as the plain answer.

### Platforms

The platform requirements (operating systems and runtimes) are verified by the rendering scenario
`HelpCards_Rendering_SimpleFixtureText_EqualsGolden`, which runs the whole pipeline from the embedded resources of the
test assembly to the rendered text; CI evidence per platform and runtime is selected with a source filter.

## Acceptance Criteria

A system-level test run passes when all scenarios above pass without error or exception beyond
those explicitly asserted. Any unexpected exception, wrong exception type, or wrong return value
constitutes a failure. The packed NuGet package is additionally checked by FileAssert to contain
the props and targets files under `build/`.
