### HelpStrings Design

![Presentation Structure](PresentationView.svg)

#### Purpose

`HelpStrings` holds every word that a rendering writes around authored content: the headings `Subtopics`, `Examples`,
and `See also`, the heading of the subtopics with examples, the labels `Also known as` and `Tags`, the hint sentences
for printing examples, the lines that state the expected exit code and output of a command example, and the sentences
for an empty list. The literal heading markers (#, ##, and ###) are layout and stay with TextRenderer; this unit holds
the words. It also holds the sentences of the command-line helper: the heading and the options label of the help index
and the hint lines of a path that names nothing. Chrome is English in this release and is never localized; this unit is
the seam where localization would be added.

#### Data Model

The class is static. The headings and labels are constants (SubtopicsHeading, ExamplesHeading, SeeAlsoHeading,
ExamplesBelowHeading, AliasesLabel, TagsLabel, ExampleNamesLabel for the example names of a descendant, NoOwnExamples
for a card with no examples of its own, NoCards for an empty catalog, OptionsLabel for the options line of the help
index, and SearchWordsPlaceholder for the words of a search in a hint); the hints and sentences are functions of
their arguments only, so they cannot depend on the culture of the machine. JSON keys are not chrome and are not defined
here.

#### Key Methods

- **`Heading(title)`** and **`ExamplesTitle(cardTitle)`** write the second-level heading and the title of an examples
  document.
- **`PrintExamplesHint(command)`** and **`PrintOneExampleHint(command)`** write the hint lines, each ending with the
  command and its options so that the renderer can keep them whole.
- **`ExpectedExitCode(exitCode)`** and **`ExpectedOutputContains(fragment)`** write the lines that follow a command
  example with an expected result.
- **`NoResults(query)`** writes the sentence for a search without results.
- **`PossiblyRelatedLabel`** is the label before the weak search results that follow the strong ones,
  **`NoStrongMatchesLabel`** (`No strong matches; possibly related`) the label of a list of weak results only, and
  **`SearchHeadingWords(query, command)`**
  gives the words of the heading of the search results of the help command, which joined read
  `Help cards matching 'x' (tool help <topic>):`; the command in parentheses is one word, so a heading wrapped at the
  width never breaks inside it (ReqStream broke `(reqstream help` / `<topic>):` at width 80).
- **`TopicsHeading(command)`** writes the heading of the topics of the help index, such as
  `Help topics (tool help <topic>):`.
- **`DidYouMean(suggestion)`**, **`DidYouMeanWithout(suggestion, dropped)`**, **`ValidNames(parent, names, max)`**,
  **`ListHint(parent, command)`**, **`NoSubtopics(parent)`**, **`SearchHint(command)`**, and
  **`SearchCommand(helpCommand, words)`** write the lines of the hint of a path that names nothing: the command of the
  closest card, or of the valid prefix with the words to leave out (`Did you mean 'tool help a b', without 'c'?`),
  `Topics: a, b.` or
  `Subtopics of 'p': a, b.` (at most `max` names, then `, and N more`; when only one name is over `max` it is listed,
  because `and 1 more` takes as much room as the name), a line that names what it lists
  (`List the topics with '...'.` or `List the subtopics of 'p' with '...'.`, so that it reads clearly after a
  "Did you mean" line that names another card), that a card has no subtopics, and how to search with the words quoted.
- **`ExampleNames(names, max)`** and **`ExamplesListHint(cardId, command)`** write the lines of the hint of an example
  that does not exist: `Examples: a, b.` with the same cap and count, and `List the examples of 'c' with '...'.`.
- **`Label(label, markdown)`** writes a label with its colon, in bold for Markdown.

#### Error Handling

None: the unit has no failure cases.

#### Dependencies

None.

#### Callers

`TextRenderer` and `CliDispatcher`.
