### CliDispatcher Design

![Integration Structure](IntegrationView.svg)

#### Purpose

`CliDispatcher` runs one help command. It decides in which order things happen, selects the answer of the mode, and
writes it to the right writer with the right exit code.

#### Data Model

A dispatcher holds the options of the helper and the command template, and nothing else, so one dispatcher serves any
number of commands, including concurrent ones. The writers are read from the options on each command: a fixed writer,
else the result of the provider (called each time the dispatcher writes), else the console. The class is partial:
`CliDispatcher.cs` holds the flow, the writing, the width, and the creation of the catalog; `CliDispatcher.Modes.cs`
holds the answers of the modes; `CliDispatcher.Lookup.cs` holds the lookups and failures for sources, tags, cards, and
examples. `CliOutcome` is the text or the `CliFailure` (code, message, hint, candidates) of a mode.

#### Key Methods

- **`Run(arguments)`** parses the arguments; a usage error is reported before any catalog exists, as JSON when the
  arguments ask for JSON. It creates the render options (the command link style, the command template, the width, and
  no tags or aliases in text and Markdown, which JSON keeps), offers a card command to the fallback resolver, and then
  builds the catalog: with `HelpCatalog.Create` and the
  configuration of the options (`GetCatalogConfiguration` with the culture of the request) or, for options with a
  factory, by calling the factory with that culture.
  The fallback is offered for plain card commands only: `--examples` and `--example` with a subject that only the tool
  owns are answered by the catalog as not found. A `HelpCatalogException` becomes the internal error code of the options
  (70 by default) with `Help is unavailable: {first problem}`; so does a factory that returns nothing. The mode then
  selects the answer and the outcome is written.
- **Index** writes, in text, the usage lines under `Usage:`, the preamble, each section as its heading and indented
  lines, the heading `Help topics ({command}):` (the command template with `<topic>` as the path) with the index lines
  of the roots (the whole tree for `--all`), and the line `Options:` with `CliArgumentParser.GetOptionsUsage` wrapped
  at the width with a hanging indent of two spaces, separated by blank lines. The topics are rendered with the
  command template `{path}`, so each line shows the path a person types after the command in the heading. There is no
  footer: `Footer` stays for the usage text of the tool. In JSON the index is the index document with the usage lines.
- **Card, examples, example** resolve the path with `HelpCatalog.Resolve`. A path of one word that fails at the top
  while two or more cards anywhere have that word as their name or an alias (`HelpCatalog.FindByName`) is `ambiguous`:
  `The name '{name}' matches several help cards.` with the hint `Use one of: {ids}.` and the global ids as candidates.
  Otherwise an unknown card is `not-found` with a hint of one sentence per line: `Did you mean '{command}'?` with the
  command that prints the suggested card (see `PathResolver`) when there is one, or, when the suggestion is the valid
  prefix of the path, `Did you mean '{command}', without '{words}'?` with the words after the prefix; the names at that
  level, the first ten of them followed by `, and N more` when two or more are left (all eleven when one is left)
  (`Topics: ...` or
  `Subtopics of '{parent}': ...`), a line that names what it lists (`List the topics with '{command}'.` or
  `List the subtopics of '{parent}' with '{command}'.`, left out when the suggestion is the prefix, whose command is the
  same) (built from the command template, also at the first level), or that the parent has no subtopics, and
  `Search with '{command} --search "<words>"'.`, where `{command}` is the command template with an empty path and its
  runs of spaces collapsed (`tool help` by default, `tool man` for `{tool} man {path}`), so the search hint runs with
  any template, and where the placeholder is replaced by the typed words when there were several words or one word with
  no close name other than its valid prefix (and no word holds a double quote). In text the lines are wrapped at the
  width with a hanging indent of two spaces; in JSON they are joined by line feeds and the candidates hold every name.
  An example name is searched in the card and below it with `FindExamples`, which returns only the card's own example
  when it has one of the name; none is `not-found` with the example names (the card's own by name and those of the cards
  below as `card#name`, each once, the first ten followed by `, and N more`, and wrapped like the not-found hint) and
  `List the examples of '{card}' with '{command} --examples'.`, several (in cards below a card that has none) is
  `ambiguous` with the qualified names.
- **Search and tags** validate the sources and tags against the catalog (an unknown one is `not-found` with the known
  ones), then call `Search` or filter by tag; the sources restrict the view first. In text and Markdown the search
  results are written as paths (the command template `{path}`, as for the topics of the index) under the heading
  `Help cards matching '{query}' ({command} <topic>):`, wrapped at the width with a hanging indent of two spaces from
  `HelpStrings.SearchHeadingWords`, so the command in parentheses is never broken, in rank order with the weak results
  that rank after the last strong one under `Possibly related:`; when every result is weak, a blank line follows the
  heading and the list is headed `No strong matches; possibly related:`, so the label does not sit directly under the
  heading as if it were part of it. At a width of 80 a path of 35 characters leaves 43 columns for the summaries
  instead of 36. JSON keeps the full `command` of every result, and a search that finds
  nothing is one sentence without a heading.
- **Width** is the width of the command, else the default of the options; `auto` is the console width, from the provider
  of the options or from the console when the helper writes to it (no output writer and no output provider) and the
  output is not redirected, clamped to 40 to 120, and 78 without one.

#### Error Handling

Failures are values (`CliFailure`) with a code; `usage-error`, `not-found`, and `ambiguous` exit with the usage error
code of the options (2 by default) and `catalog-error` with the internal error code (70 by default); success exits with
the success code (0 by default), and the exit code of a fallback answer is never mapped. Text and Markdown errors go to
the error writer as `Error: {message}` and the lines of the optional hint, where a line wider than the wrap width of the
request (the default width of the options for a usage error) is wrapped with a hanging indent of two spaces, so every
sentence starts at column 0 and its continuation lines are indented by two spaces, and a line that fits is kept as it
is. The hints are built unwrapped, one sentence per line, and wrapped only here, so the text is the same as when they
were wrapped as they were built. When `TextError` is set, the dispatcher instead writes the text that the callback
returns (nothing for an empty or null text), giving it a `HelpCliError` with the code, message, unwrapped hint,
candidates (empty for the codes that have none), and the wrap width (0 for Markdown); JSON errors are the error document
on the output, written through the `JsonEnvelope` callback of the options when there is one and, when `JsonError` is
set, with the members that the callback writes (given a `HelpCliError` with the code, message, hint, and candidates,
which are empty for the codes that have none) in place of the default members. The same envelope is passed to every
document of the modes through the render options, and to the usage errors that are reported before they exist. All
writing uses a single line feed at the end and line feeds only inside. Null arguments throw `ArgumentNullException`. The
dispatcher does not guard the callbacks of the tool: an exception from `JsonEnvelope`, `JsonError`, a writer provider,
or the fallback resolver, and the `ArgumentException` for an envelope that returns null, propagate out of `Run`. The
text of a fallback answer is written to the output as it is, also for JSON requests, so it bypasses the envelope and the
error body.

#### Dependencies

`CliArgumentParser`, `HelpCatalog` (lookup, views, search, rendering), `JsonDocumentWriter` for the error document,
`HelpRenderOptions`, and, from the Presentation subsystem, `HelpStrings` for the index heading and the not-found hint
and `TextWrapper` to wrap the lines the dispatcher writes itself.

#### Callers

`HelpCli`.
