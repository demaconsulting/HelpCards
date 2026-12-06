# Writing Cards

A card is a Markdown file with a block of front matter. This chapter describes the file layout, every key of the front
matter, the names that cards and examples carry, links, tokens, examples, and translations.

## File Layout

The files of a source live below one folder, by default the `Help` folder of the project. The path of a file below
that folder, without the extension, is the **local id** of the card.

| File | Meaning |
| --- | --- |
| `Help/build.md` | The card `build`, a root card |
| `Help/build/compile.md` | The card `build/compile`, a child of `build` |
| `Help/_source.md` | Describes the source; not a card. Needs a `name:` unless `WithName` is used |
| `Help/build/compile.de.md` | The German translation of the card `build/compile` |
| `Help/build/sample.yaml` | A data file that an example of `build` or `build/compile` can name |

A folder never needs a card of its own, but a card `a/b` needs its parent `a`: a missing parent is the error
`parent-missing`. Every file name is a *segment*, a name made of lower-case letters and digits with single hyphens
between them, at most 48 characters, so `compile`, `flow-chart`, and `step2` are valid and `Compile`, `my_card`, and
`a--b` are not. A local id has one to eight segments. The names are stored in lower case and compared without regard
to case.

## The Card File

A card file is a line with three hyphens, the front matter, another line with three hyphens, an optional blank line, and
the body. Line endings can be LF or CRLF, and a byte order mark is ignored. This card uses every construct that the
front matter accepts (the examples use `save-as`, so the source declares `schema: 2` in `_source.md`; see *Examples*):

```yaml
---
# Full-line comments are allowed between entries.
title: Flow charts
summary: Nodes, edges, sections, and the direction of a flow chart.
aliases:
  - flow-chart
tags:
  - authoring
order: 20
children:
  - settings
see-also:
  - mermaid/style
  - plexus:graph/layout
examples:
  - name: flow
    kind: source
    language: mermaid
    file: flow.mmd
    description: A small flow chart with two sections.
  - name: render
    kind: command
    language: shell
    content: '{{tool}} render flow.mmd -o flow.png'
    description: Render the chart.
  - name: config
    kind: source
    language: yaml
    save-as: settings.yaml
    content: |
      title: Demo
      sections:
        - name: Plan
    description: A minimal inline configuration file.
x-audience: agent
---
Body in Markdown.
```

### Keys

A file is an **overlay** when it has the key `extends`, a **translation** when its name has a culture suffix such as
`.de`, and a **card** otherwise. In the table, R means required, O optional, and a hyphen means not allowed. A key
that is not allowed is the error `key-unknown`, and its message lists the allowed keys.

| Key | Value | Card | Overlay | Translation | `_source.md` |
| --- | --- | --- | --- | --- | --- |
| `title` | One-line scalar | R | O | O | O |
| `summary` | One-line scalar | R | O | O | O |
| `aliases` | List of alternative names | O | - | O (added) | O (names the mount root) |
| `tags` | List of unique segments | O | - | - | - |
| `order` | Integer, at most seven digits | O | - | - | - |
| `children` | Child names that set the order | O | - | - | O (orders the source roots) |
| `see-also` | List of references | O | O | - | - |
| `examples` | List of examples | O | O | O (`name`, `description`) | - |
| `extends` | One reference | - | R | - | - |
| `optional` | `true` or `false` | - | O | - | - |
| `schema` | Integer, default 1; 1 and 2 are read, use 2 | - | - | - | O |
| `name` | Segment | - | - | - | R (or `HelpSource.WithName`) |
| `language` | Culture name, default `en` | - | - | - | O |
| `x-` followed by a name | One-line scalar | O | O | - | O |

Keys that start with `x-` carry your own data. HelpCards keeps them in `HelpCard.Extensions` and otherwise ignores
them. A missing required key is `key-missing`, and a value of the wrong shape is `value-invalid`.

### Scalars

A value is a plain, a single-quoted, or a double-quoted scalar. A single-quoted scalar writes a quote as two quotes.
A double-quoted scalar knows two escapes only, a backslash and a quote. A plain scalar must not start with one of the
characters `[ { | > & * ! # % @` or a backtick, must not contain a colon followed by a space or a space followed by a
hash character, and must not end with a colon. When a value needs one of those, quote it:

```yaml
title: 'Setup: first steps'
summary: "Use the \"help\" command"
```

A command example starts with the token `{{tool}}`, and a plain scalar must not start with a brace, so always quote
the content of a command (`content: '{{tool}} check *.yaml'`). The same goes for any value that starts with a
character of the list above, for example a glob that starts with `*`.

Tabs in the indentation, duplicate keys, flow collections such as `[a, b]`, anchors, aliases, tags, trailing
comments, and nesting deeper than a list of maps are errors. `title` and `summary` are single lines.

### The Literal Block

The only values that can span several lines are the `content` and the `expect` of an example, written as a literal block
with `|` or `|-`. The block starts on the next line. Its indentation is that of its first non-blank line and must be
deeper than the key. The block ends at the first non-blank line with less indentation. Blank lines inside the block are
kept, a line that starts with a hash character inside the block is content, and the indentation is removed. Trailing
line feeds are removed, so `|` and `|-` give the same text. The forms `|+`, `|2`, and the folded `>` are errors, and a
block anywhere else is the error `block-scalar-not-allowed`.

### The Body

The body is Markdown. It must not contain a line that starts with `# ` outside a fenced block, because the title is the
first-level heading, and it must not contain the generated headings `## Subtopics`, `## Examples`, and `## See also`.
The test helpers report both as the warning `heading-reserved`. Only those four headings are reserved: you may use `##`
subheadings of your own, and deeper levels, to structure a long card. Give every fenced block a language so that readers
and tools can format it.

### Write for the Terminal

Most readers see a card as plain text in a terminal, and agents read it too, so write the body for that first:

- Tables: do not use them. Write a list of options, each with a short description, instead.
- Markup: keep it light. Use backticks only where code must be told apart from prose, and do not start items with
  bold lead-ins.
- Commands: show the real command in a short fenced `shell` block.
- Links: use links to examples and cards only as parenthetical references, such as "(full file: `[[guide#run]]`)" or
  "(more in `[[build/compile]]`)", never as the subject of a sentence. Write the links without the backticks shown here,
  because a link inside a code span is not expanded.
- Order: say what the topic does first, then the common usage, then the details.
- Placeholders: write them in upper case, such as `FILE` or `N`. A placeholder like `<file>` disappears when the
  Markdown is rendered.
- Wrapping: do not wrap text by hand around links. Text output re-flows paragraphs and list items after links are
  expanded, at the width of the rest of the card. A code span that fits a line moves whole; one that is longer than a
  line is broken at its spaces, never inside a word. Code, tables, headings, and a line
  that ends with two spaces or a backslash keep their line breaks. Markdown and JSON output keep the body as written.

## Names, Aliases, and Tags

The name of a card is its file name. An alias is another name for the same card, so `tool help start` can print the
card `guide`. Aliases are listed in the key `aliases`, each alias is unique among its siblings and roots,
and the lookup ignores case. An alias of a translation is added to the aliases of the neutral file for the readers of
that culture.

The grammar of an alias depends on the file that declares it. An alias in a neutral file is a segment like a card name:
lower-case ASCII letters and digits in groups separated by single hyphens, 1 to 48 characters. An alias in a translation
may use any Unicode lower-case letters (and other letters) and digits in groups separated by single hyphens, 1 to 48
characters, and is normalized to Unicode form NFC; it never contains `/`, `:`, `#`, `|`, or white space.

Search ranks a card first by its aliases, name, example names, title, tags, and summary, and only then by its `##`
headings and body text, so put the words readers search for (the name of a rule, an error, or an option) in the title,
an alias, or the summary of the card that is about them. A card found only by its headings or body is marked as a weak
match: it still ranks by how well it matches, and the text lists show it under `Possibly related:` when it ranks after
every strong match (a weak match that outranks a strong one keeps its place in the main list). Words that most
cards of the catalog contain, typically the main noun of the tool (`requirement` in a requirements tool, `render` in a
renderer), count only a quarter and never make a card a match by themselves, so a title such as `Render options` is not
found as an answer to `render turbulence`. Put the words that tell a card apart from its siblings in its title, aliases,
and summary.

Tags group cards across the tree. They are free-form segments by default. A catalog can declare a closed vocabulary
and a set of tags that every card must have at least one of; see the chapter *Composing Sources*. Readers filter by
tag with `catalog.Filter(...)` and with the option `--tag` of the command-line helper.

## Order and Children

Siblings are ordered in three steps. The entries of the key `children` of the parent come first, in the order listed.
The remaining siblings follow, ordered by the key `order`, where a card without `order` sorts after every card that
has one. Ties are broken by name. Each entry of `children` must exist and appear only once; the errors are
`children-unknown` and `children-duplicate`. The key `order` compares siblings of one source only. The roots of a
source are ordered by the `children` key of `_source.md` in the same way.

## See Also

The key `see-also` lists references to related cards, written as `localId` or `source:localId`. The rendered card
lists them under *See also*. A reference that does not resolve is the error `see-also-target`.

## Links

Links connect the text of one card to another card or example. All of them are checked when the catalog is built, and
a forward reference to a card that is defined later is valid.

| Link | Meaning |
| --- | --- |
| `[[build/compile]]` | The card with the local id `build/compile` |
| `[[build/compile#settings]]` | The example `settings` of that card, else of the one card below it that has it |
| `[[#settings]]` | The example `settings` of the card that holds the link, found in the same way |
| `[[other:build/compile\|the compile card]]` | A card of the declared source `other`, shown as the given text |
| `[[other:build/compile#settings\|the settings]]` | An example of a card of the source `other` |

Local links use the **local id** of the card, so they keep working when an application mounts your source under a
prefix. A bare link first looks for the id in the source of the card and then in the sources that it imports; if both
have the card, the link is ambiguous (`ambiguous-reference`) and needs the form `source:id`. Links with a source
name name a *declared* source, the `name` of its `_source.md`. They are the way to refer to a library that is not a
dependency of yours: when the source is absent from the application, the link degrades to its display text, and only
the validator can ask that every external source be present. When the source is present but has no such card, it is
an error. Renaming the declared name of a source breaks every external link that names it, so treat it as public
contract.

Links are recognized in the body, outside fenced blocks and inline code spans, so `` `[[x]]` `` is plain text. Text
that starts like a link but is not one is the error `link-syntax`. In an overlay, `[[#name]]` refers to the examples
of the card that the overlay extends. A link to an example finds the card's own example first; when the card has none
of that name and two or more cards below it do, the link is ambiguous (`ambiguous-reference`) and you write
`[[card#name]]` with the card that owns the example.

How a link is shown depends on the rendering. In plain text a card link reads ``the card `a/b` ``; in the command style
that the command-line helper uses it becomes the command that prints the card, and a link to an example becomes the full
command that prints the example (`tool help guide --example run`), also when the example belongs to the card that holds
the link; in Markdown it is a Markdown link whose target names the card (`[run](guide#run)`). Only the plain text style,
which is prose for the card being read, writes the short ``the example `run` ``.

You can begin a sentence with a link: in every built-in style a link that starts a sentence still starts with a capital
letter. In plain text it reads ``The card `a/b` lists...``. In the command style it is a phrase that names the target
followed by the command, ``The card `a/b` (`tool help a b`) lists...`` or
``The example `run` (`tool help guide --example run`) shows...``. In Markdown a link to an example is preceded by
`The example` (`The example [run](guide#run) shows...`), while a card link shows the title of the card. A link to a
hidden example reads `An example`. A link starts a sentence at the start of the body, after a blank line, after only a
list, heading, or quote marker on its line, or after a period, an exclamation mark, or a question mark. A line break
alone does not start a sentence, and neither do the periods of `e.g.` and `i.e.`. Text written by a link callback of
the host is shown as it is.

## Tokens

A token is a name in double braces, such as `{{tool}}` or `{{version}}`. The library replaces tokens with text when it
reads a file, in the title, the summary, the descriptions, contents, and `expect` fragments of examples, the data files
of examples, and the body, including code blocks and code spans. Token names are letters and digits and are
case-sensitive; an unknown token is the error `token-unknown` at its line.

Two tokens always exist: `tool` and `version`. They come from the builder, `ToolName` and `ToolVersion`; the tool
name defaults to the name of the first source and the version to nothing. Further tokens belong to one source and are
set when the source is created:

```csharp
var source = HelpSource.FromAssembly(typeof(MyLibHelp).Assembly)
    .WithTokens(new Dictionary<string, string> { ["maxItems"] = "42" });
```

The cards of that source write `{{maxItems}}`. A source sees only its own tokens, the tokens of the sources it imports,
and the two built-in tokens. A name defined twice in that scope is the error `token-redefined`, and the built-in names
cannot be redefined.

### Writing a Literal `{{`

To show double braces that are not a token, write the escape `\{{`. The library drops the backslash and keeps the
braces, and it does not read the text after the escape as a token, so `\{{Package}}` shows as `{{Package}}` and is never
`token-unknown`. This works wherever tokens are replaced: the title, the summary, the descriptions, contents and
`expect` of examples, the data files of examples, and the body. For example, a Mermaid hexagon node in a data file:

```text
graph TD
  pkg\{{Package}}
```

shows as `pkg{{Package}}`. An unknown `{{token}}` that is not escaped is still the error `token-unknown`. Every other
backslash is kept as written (`C:\dir` is unchanged). In `\\{{tool}}` the first backslash is literal and the second one
escapes, so the result is `\{{tool}}`; there is no way to put a backslash directly before a replaced token. The
validator does not check for stray backslashes.

In a double-quoted front-matter value the only escapes are `\\` and `\"`, so `"\{{x}}"` is a syntax error there. Write
`"\\{{x}}"`, or use a single-quoted value (`'\{{x}}'`), a plain value, or a literal block, where a backslash needs no
escape.

**Beta note.** Before 0.1.0-beta.4 there was no escape: `\{{tool}}` was a backslash followed by the value of `tool`.
Remove such a backslash, or write the text another way, when you upgrade.

To keep a whole example free of tokens and escapes, use the example key `tokens: false` (see *Examples* below) instead
of escaping every occurrence.

## Examples

An example is a named, ready-to-use piece of text attached to a card. Each item of `examples` has these keys.

| Key | Meaning |
| --- | --- |
| `name` | A segment, unique within the card (see below) |
| `kind` | `command`, `source`, or `snippet` |
| `language` | One lower-case word such as `shell`, `yaml`, or `csharp` |
| `description` | One line that says what the example shows |
| `file` | A data file next to the card that holds the text (schema 1: also the name to save it as) |
| `save-as` | Schema 2 only: the name to save the text of a `source` or `snippet` as |
| `content` | The text itself, a single line or a literal block |
| `exit` | A `command` only: the exit code the command is expected to end with, from 0 to 255 (default 0) |
| `expect` | A `command` only: text that the output must contain, a single line or a literal block |
| `tokens` | `true` (default) or `false` to take `content` or the data file without replacing tokens |

The kinds differ in how they use `file`, `save-as`, and `content` (schema 2):

| Kind | `content` | `save-as` | `file` | Meaning |
| --- | --- | --- | --- | --- |
| `command` | Required, one line | Not allowed | Not allowed | One command line that starts with the tool name |
| `source` | Inline text | Required with `content` | Not with `content` | A complete file; inline, or read from `file` |
| `snippet` | Inline text | Required with `content` | Not with `content` | A fragment that never claims to work alone |

A `source` or `snippet` has inline `content` with `save-as`, or a `file` (and then an optional `save-as`, which defaults
to the last segment of `file`). `file` together with `content` is `value-invalid`, and so is a `save-as` or `file` on a
command; an example with neither `content` nor `file` is `key-missing`. Two source examples of one card that are
saved under the same name are the validator warning `save-as-duplicate`.

**Schema 1.** A source without a `schema` key (or with `schema: 1`) is read as it always was: there is no `save-as`, and
a `source` or `snippet` needs a `file`, which is the name to save the text as (the whole path, with its folders) and the
data file to read when there is no `content`. The key `save-as` in such a source is `key-unknown` and the message tells
you to add `schema: 2` to `_source.md`. Schema 1 stays supported by every 0.x and 1.x release; to migrate a source, add
`schema: 2`, rename `file` to `save-as` in each example that has both `file` and `content`, and give an example that
has only `file` a `save-as` with its old path when the folders of the old name matter (the new default is the last
segment of `file`). The schema belongs to one source, so a library migrates on its own.

The data file of a `source` or `snippet` without `content` is read from the folder of the card and must exist and be
valid, otherwise the catalog reports `example-file-missing` or `example-invalid`. File names use letters, digits,
dots, hyphens, and underscores, `/` separates folders, and `..`, a leading `/`, and a drive are not allowed. The text
of an example is normalized: CRLF becomes LF, a trailing line feed is removed, tokens are replaced (unless the example
has `tokens: false`), and a file is read as UTF-8.

An example name is unique within its *card*, counting examples that overlays add: two examples of one card with the
same name are the error `duplicate-example`, while different cards, including a parent and its children, may use the
same name (so the example of every card can be called `settings` or `check`). A reader who asks a card for an example
by name finds the card's own example first; if the card has none of that name, the cards below it are searched, and the
name must then be unique among them (the command line and the agent tool list the qualified names `card#name` to choose
from when it is not). `card#name` always names one card.

**Beta note.** Before 0.1.0-beta.3 an example name had to be unique across a card and every card below it (the first
segment of its id). Cards that were valid stay valid with the same meaning; the new rule only allows more.

### What to Put in an Example

Use an example to show text that a **user writes or copies**, in a form that a **user authors**:

- A `command` is the command line to run. State what it gives with `exit` and `expect` (see below) instead of showing
  the output.
- A `source` is a complete file in a format that a user writes by hand, such as a settings file, a requirements file,
  or a source file of the tool. Show a whole file, not a fragment, so a test can save it and run the commands on it;
  use a `snippet` for a fragment.
- Do not show a file that the tool itself produces (a report, a log, a results file, an export). Explain its format in
  the text of the card, and prove it with `expect` on the command that produces it. A produced file in a card
  goes stale silently when the tool changes, and a test cannot tell.
- Test data belongs in the test project of the product, not in a card. A data file next to a card is for an
  example that a user reads and saves, not for data that a test of the product needs.

A data file below the `Help` folder is embedded like a card. Check that your `.gitignore` does not exclude its name
(for example `*.xml` or `*.trx`): an ignored file exists on your machine and is missing in a clean checkout, and the
catalog then reports `example-file-missing` only in the build of the server. `git status --ignored` lists what is
ignored.

### Expected Results

A command example can state the result a correct run gives, so that a test can run every example of a card and compare.
`exit` is the expected exit code. `expect` is the text the output must contain: a single line, or a literal block in
which every non-blank line is one fragment. Every fragment must appear in the output, in any order, and the case is
compared as written. Tokens such as `{{tool}}` are replaced in `expect` like in the content.

```yaml
examples:
  - name: check-missing
    kind: command
    language: shell
    content: '{{tool}} check absent.yaml'
    exit: 2
    expect: |
      Cannot open absent.yaml
      1 error
    description: Check a file that does not exist.
```

The keys are additive and need no schema change. An `exit` or `expect` on a `source` or `snippet`, an `exit` that is not
an integer from 0 to 255, and an `expect` that is empty or starts with a blank line are the error `value-invalid`. The
examples document of the card prints the result after the example (the line `Expected exit code: 2` and one line
`Expected output contains: ...` per fragment), the JSON documents add `exitCode` and `expect` when they are stated, and
printing one example alone still prints exactly its content. HelpCards never starts a process: your own test runs the
command and compares the result.

### Examples Without Tokens

An example that contains many literal double braces, such as a template, is easier to write with the key
`tokens: false`. The `content` of the example, or its data file, is then copied as written: tokens are not replaced and
`\{{` is not an escape. Line endings still become LF, a trailing line feed is still removed, and the content must still
not be empty.

```yaml
examples:
  - name: template
    kind: snippet
    language: mermaid
    file: template.mmd
    tokens: false
    description: A diagram with hexagon nodes.
```

The key covers only the `content` and the data file; the `description` and the `expect` of the example still have their
tokens replaced, and the escape still works there. A data file that several examples name is read once, so one example
can turn tokens off and another can leave them on. The value must be `true` or `false`; anything else is the error
`value-invalid`. The key is additive, is allowed for every kind, in cards and overlays, and needs no schema change.
The validator reads whole files, so a token that only appears inside such an example still counts as used for
`unused-token`.

## Cultures

A translation is a file with a culture suffix before the extension, for example `compile.de.md` or `compile.de-DE.md`.
The suffix is two or three letters and optional subtags. The culture of the catalog is chosen by the application with
`HelpCatalogBuilder.Culture`; the default is the invariant culture, which reads only the neutral files, and HelpCards
never reads the current culture of the thread.

For each card the loader tries the culture, then the culture with its last subtag removed, then the neutral file, so
`de-DE` tries `de-DE`, `de`, and the neutral file. The first existing file supplies the body, and a source never mixes
bodies. A translation can contain only `title`, `summary`, `aliases`, `examples` items with `name` and `description`,
and a body; any other key is `translation-key`. A missing title, summary, or example description falls back to the
neutral text one by one, and a translation with an empty body is ignored in favor of the neutral file. A translation
without a neutral file is the error `translation-orphan`. `HelpCard.Culture` is the culture of the file that supplied
the body, and for a neutral file it is the `language` of the source, `en` by default.

The headings and labels that HelpCards generates, such as *Cards* and *See also*, are English in this release, and the
keys of the JSON documents are never translated.

## Front-Matter Syntax Reference

The front matter of a card is a restricted subset of YAML. HelpCards reads it with its own small parser instead of a
YAML library, and every other construct is an error that names the file, the line, and a rule id. This section lists
exactly what is accepted and what is rejected.

### Why a Restricted Parser

- **Adopters stay dependency-free.** HelpCards is embedded in command-line tools and libraries. A YAML library would
  become a dependency of every one of them, with its own transitive packages and version conflicts.
- **Errors are exact.** The parser reports every defect with the file, the line, and a rule id. A syntax error ends
  only the file that has it, so one run lists the broken cards of every file.
- **No dialect drift.** YAML parsers disagree about unquoted values such as `no`, `on`, `1.0`, or `0x1F`. Here a
  value is read as written, the key decides whether it is text, a number, or a flag, and the few constructs that
  could be read in two ways are errors that ask you to quote the value.
- **Small and checkable.** The accepted subset is small enough to document in two tables, and each construct in the
  tables has a test.

### Accepted Constructs

A card is a `---` line, the front matter, a `---` line, and the Markdown body. In the tests, a test name in the table
below is the part after `FrontMatterDecoder_TryDecode_`.

| Construct | Example | Test |
| --- | --- | --- |
| Plain scalar | `title: Flow charts` | `PlainScalar_Accepted` |
| Single-quoted scalar (`''` is a quote) | `title: 'It''s: fine'` | `SingleQuotedScalar_Accepted` |
| Double-quoted scalar (`\\` and `\"` only) | `title: "Say \"hi\""` | `DoubleQuotedScalar_Accepted` |
| Full-line comment between entries | `# a note` | `FullLineComments_Accepted` |
| List of scalars, indented | `tags:` then `  - authoring` | `IndentedListOfScalars_Accepted` |
| List of scalars at the first column | `tags:` then `- authoring` | `ListAtFirstColumn_Accepted` |
| List of maps (examples) | `examples:` then `  - name: run` | `ListOfMaps_Accepted` |
| Colon without a space inside a value | `title: a:b` | `ColonWithoutSpaceInValue_Accepted` |
| Empty value | `x-note:` | `EmptyValue_Accepted` |
| Extension key | `x-audience: agent` | `ExtensionKey_Accepted` |
| Literal block `\|` for example `content` | `content: \|` then indented lines | `ExampleBlockScalarPipe_Accepted` |
| Literal block `\|-` for example `content` | `content: \|-` | `ExampleBlockScalarPipeMinus_Accepted` |
| Literal block `\|` for example `expect` | `expect: \|` then lines | `ExampleExpectBlockScalar_Accepted` |
| Blank, `#`, and nested lines in a block | lines kept as content | `BlockScalarKeepsBlankHashAndNestedLines_Accepted` |
| Trailing blank lines in a block | removed | `BlockScalarTrailingBlankLines_Accepted` |
| LF or CRLF line endings | | `CrLfLineEndings_Accepted` |
| Byte order mark | stripped | `ByteOrderMark_Accepted` |
| Blank line before the body | | `BlankLineBeforeBody_Accepted` |
| No body | | `NoBody_Accepted` |
| `---` line inside the body | a thematic break | `ThematicBreakInBody_Accepted` |
| The full example of the specification | | `SpecificationExample_Accepted` |

### Rejected Constructs

Every rejected construct is reported with the rule id `syntax` unless the table says otherwise. The test names carry the
same prefix as above, and each ends in `_Rejected`.

| Construct | Example | Test |
| --- | --- | --- |
| Missing opening `---` | the file starts with `title: A` | `MissingOpeningDelimiter` |
| Missing closing `---` | the front matter never ends | `MissingClosingDelimiter` |
| Flow sequence | `tags: [a, b]` | `FlowSequence` |
| Flow sequence as a list item | `- [a]` | `FlowSequenceAsListItem` |
| Flow mapping | `x-a: {b: c}` | `FlowMapping` |
| Anchor | `title: &anchor value` | `Anchor` |
| Alias | `summary: *anchor` | `Alias` |
| Tag | `title: !!str value` | `Tag` |
| Trailing comment | `summary: text # comment` | `TrailingComment` |
| Comment after a quoted value | `title: 'text' # comment` | `CommentAfterQuotedValue` |
| Plain value starting with `#` | `title: #tag` | `ValueStartingWithHash` |
| Plain value starting with `%` | `x-note: %y` | `ValueStartingWithPercent` |
| Plain value starting with `@` | `title: @user` | `ValueStartingWithAt` |
| Plain value starting with a backtick | ``title: `code` `` | `ValueStartingWithBacktick` |
| Plain value containing a colon and a space | `title: Note: this` | `PlainValueWithColonSpace` |
| Plain value ending with a colon | `title: Setup:` | `PlainValueEndingWithColon` |
| Tab in the indentation | a tab before `- a` | `TabInIndentation` |
| Duplicate key | `title` twice | `DuplicateKey` |
| Duplicate key in a list item | `name` twice in one example | `DuplicateKeyInListItem` |
| Nested mapping below a key | `meta:` then `  author: me` | `NestedMappingBelowKey` |
| List inside a list item | `kind:` then `- x` in an example | `ListInsideListItem` |
| Document marker | `--- !tag` | `DocumentMarker` |
| Document end marker | `...` | `DocumentEndMarker` |
| Unterminated single quote | `title: 'open` | `UnterminatedSingleQuote` |
| Unterminated double quote | `title: "open` | `UnterminatedDoubleQuote` |
| Unsupported escape | `title: "a\nb"` | `UnsupportedEscape` |
| Text after a closing quote | `title: "a" b` | `TextAfterClosingQuote` |
| Block scalar for an ordinary key (`block-scalar-not-allowed`) | `summary: \|` | `BlockScalarForOrdinaryKey` |
| Block scalar as a list item (`block-scalar-not-allowed`) | `- \|` | `BlockScalarAsListItem` |
| `content` block outside examples (`block-scalar-not-allowed`) | `content: \|` | `BlockScalarContentOutsideExamples` |
| `expect` block outside examples (`block-scalar-not-allowed`) | `expect: \|` | `BlockScalarExpectOutsideExamples` |
| Other example key (`block-scalar-not-allowed`) | `description: \|` | `BlockScalarForOtherExampleKey` |
| Keep indicator | `content: \|+` | `BlockScalarKeepIndicator` |
| Indentation indicator | `content: \|2` | `BlockScalarIndentationIndicator` |
| Folded block scalar | `content: >` | `FoldedBlockScalar` |
| List item without a key | `- a` | `ListItemWithoutKey` |
| Unexpected indentation | `  stray: b` | `UnexpectedIndentation` |
| Space before the colon of a key | `title : A` | `KeyWithSpaceBeforeColon` |
| Empty list item | `-` | `EmptyListItem` |
| Misaligned keys in a list item | keys of one item at two columns | `MisalignedKeysInListItem` |

A file that is syntactically valid is then checked against the key matrix (see *Keys* above): an unknown key is
`key-unknown`, a missing required key is `key-missing`, and a value of the wrong shape is `value-invalid`. Keys that
start with `x-` are always allowed and are kept in `HelpCard.Extensions`. The chapter *Versioning, Compatibility, and
Security* lists the release that introduced each key.
