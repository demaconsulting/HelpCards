# Command-Line Integration

`HelpCli` adds a help command to a tool. It is independent of any argument-parsing library: the tool hands it the
raw arguments before its own parser runs, and it answers only when the first argument is the help verb.

## The Integration Recipe

There are two integration points, both before the tool's own parser, and one line in the usage text:

```csharp
using DemaConsulting.HelpCards.Integration;

internal static class Program
{
    private static readonly HelpCli Help = HelpCli.Create(new HelpCliOptions
    {
        ToolName = "tool",
        Version = "1.4.0",
        ConfigureCatalog = (builder, culture) => builder.AddSource(MyLibHelp.Source),
    });

    public static int Main(string[] args)
    {
        if (Help.TryRun(args, out var exitCode))
        {
            return exitCode;
        }

        // The tool's own commands. At the end of its usage text:
        Console.WriteLine(Help.Footer);
        return 0;
    }
}
```

`TryRun` returns `false` at once, without creating the catalog and without touching any resource, unless there is at
least one argument and the first one equals the verb, ignoring case. `Footer` is a constant sentence, `Run 'tool
help' for topics and examples.`, that also needs no catalog. A normal run of your tool therefore pays nothing for
help. The catalog is built the first time a help command arrives. The helper creates the catalog builder, sets
the tool name from `ToolName`, the version from `Version`, and the culture of the `--lang` option, and then calls
`ConfigureCatalog(builder, culture)`, where the culture is the one the user asked for or `null`. You state the tool
name and the version once, in the options; they are the `{{tool}}` and `{{version}}` of the cards, the commands in
the links, and the version of the JSON documents. The action can still call `ToolName` or `ToolVersion` on the builder
to override them. The older `CatalogFactory` (a function from the culture to a whole catalog) still works, but then you
set `ToolName` and `ToolVersion` on your own builder as well; set exactly one of the two.

If building the catalog throws a `HelpCatalogException`, the helper prints `Help is unavailable: {first problem}` and
exits with 70. A tool that wants to answer a `help` call with its own text uses the `FallbackResolver` described below.

## Command Grammar

```text
tool help [PATH...] [OPTIONS]
```

The words of `PATH` form one path, split on slashes and white space, so `tool help build compile` and
`tool help build/compile` are the same. Names and aliases work and case does not matter. Options can appear
anywhere, `--` ends the options, and a value option takes the next argument only; a value that starts with `--` is not
consumed. Option names are case-sensitive, and an unknown option is a usage error that lists the valid ones. Every
option can appear once, except `--tag` and `--source`, which can repeat and combine with OR.

| Option | Value | Applies to | Meaning |
| --- | --- | --- | --- |
| `--json` | none | all | Same as `--format json`; a different `--format` as well is a usage error |
| `--format` | `text`, `markdown`, `json` | all | The output format; the default is `text` |
| `--examples` | none | needs a PATH | Prints the card's examples in full and lists cards below it with examples |
| `--example` | name | needs a PATH | Prints one example alone; `card#name` is accepted |
| `--search` | words | all words | Searches for the value and every other word; combines with `--tag` and `--source` |
| `--tag` | tag | no PATH | Lists the cards that have any of the tags; repeatable |
| `--source` | source name | no PATH | Limits the index, `--search`, and `--tag` to the sources; repeatable |
| `--all` | none | no PATH | Lists the whole tree in the index instead of the roots |
| `--width` | 20 to 500, or `auto` | text | Wrapping width; `auto` is the console width, or 78; not for Markdown |
| `--lang` | culture name | all | Chooses the culture; exists only when `EnableLanguageOption` is set |
| `--help`, `-h` | none | all | Accepted anywhere and repeatable; the command answers with help as it would without it |

The helper works in one of six modes: the **index** (no path, no mode option), a **card** (a path), **examples**
(`--examples`), one **example** (`--example`), **search** (`--search`), and **tags** (`--tag`). These combinations are
usage errors: two mode options together (`--examples`, `--example`, `--search`), `--examples` or `--example` with
`--tag` or `--all`, `--search` with `--all`, `--examples` or `--example` without a path, and a
path together with `--tag`, `--source`, or `--all`. `--search` may be combined with `--tag` and `--source`. `--tag` with
`--all` is also a usage error: this is an intentional addition to the option table of the specification (6.12), because
`--all` widens the index to the whole tree while `--tag` lists the cards that have a tag, and the two cannot both apply.
With `--width auto`, the console width is clamped to 40 to 120 columns, and 78 is used when the output is redirected.

With `--search`, the words that are not options are part of the query in the order they were typed, so
`tool help --search suppress a rule` searches for `suppress a rule` without quotes. In text and Markdown the results
are listed as paths under a heading that shows the command once, like the topics of the index, always in rank order.
The weak matches (see `weak` under *JSON Output* below) follow the strong ones under `Possibly related:`. A result that
ranks below a weak match is weak too, so the list is always the strong matches first and the possibly related ones
after them, and a result is never printed after one that scores less:

```text
Help cards matching 'stale paragraph' (tool help <topic>):
wrapping         The line-length and wrap settings, and the line-length and
                 paragraph-wrap rules.

Possibly related:
evidence         Record a review as a PDF, index the records, and say where
                 the index is.
plan-and-report  What the review plan and the review report show, and how to
                 write them.
```

When every match is weak, a blank line follows the heading and the list says so:

```text
Help cards matching 'stale' (tool help <topic>):

No strong matches; possibly related:
evidence         Record a review as a PDF, index the records, and say where
                 the index is.
plan-and-report  What the review plan and the review report show, and how to
                 write them.
```

The JSON `results` keep the full `command` of each card. `--help` and `-h` are accepted anywhere: `tool help --help`
prints the index and `tool help guide -h` prints the card.

`--lang` takes a culture name of 2 or 3 letters followed by subtags of 2 to 8 letters or digits, such as `de` or
`de-DE`; any other value is a usage error. A well-formed name for which no card has a translation is not an error: the
neutral files are shown. The name is not checked against the operating system, so the answer does not depend on the
machine (on a machine whose runtime has no culture data, for example with invariant globalization, translations cannot
be selected and the neutral files are shown).

## What Is Printed

A success prints the rendering and a line feed to the output writer and exits with 0. Text and Markdown errors go to
the error writer as `Error: {message}` with an optional second line for the hint; JSON errors are a document on the
output writer. The exit codes are:

| Exit code | Meaning |
| --- | --- |
| 0 | Success |
| 2 | Usage error, or a card, example, tag, or source that is not found or not unique |
| 70 | The catalog could not be built: a defect in a source |

These are the defaults; a tool with exit codes of its own maps them with `HelpCliOptions.ExitCodes` (see [A Tool with
a JSON Contract of Its Own](#a-tool-with-a-json-contract-of-its-own)).

The index is the usage lines, a blank line, the preamble, the sections, the topics, a blank line, and one line that
lists the options of the help command (with `--lang` only when `EnableLanguageOption` is set). The heading of the topics
shows the command once, and each topic is the path to type after it, indented by level with `--all`. The index has no
footer; `HelpCli.Footer` is for the usage text of the tool:

```text
Usage:
  tool [options]
  tool help [PATH]

Tool does things.

Commands:
  build  Build it

Help topics (tool help <topic>):
guide      How to set up and use the tool.
reference  Facts about limits and options.

Options: --search <words>, --tag <tag>, --all, --examples, --example <name>,
  --json, --format <text|markdown|json>, --width <n|auto>, --source <name>,
  --help, -h
```

Links in cards appear as commands that the user can paste. A card printed with `tool help guide` says ``Start with
`tool help guide setup` `` and ``Run it with `tool help guide --example run` ``, and ends with the lists of child
cards (`## Subtopics`), examples, and related cards (`## See also`, without the cards already listed as subtopics). A
link to an example is always the full command, also when the example belongs to the card that holds the link, so it
works wherever it is copied (the Markdown style likewise names the card in the target, `[run](guide#run)`). In text and
Markdown the helper leaves out the `Also known as:` and `Tags:` lines of a card (a tool that renders a card itself does
the same with `IncludeTags = false` and `IncludeAliases = false`); the aliases still find the card and
are searched, and the JSON card document keeps both. Examples are listed by name, with the file name in parentheses
for an example that has one, such as `- settings (guide/settings.yaml): A settings file.`; the kind is in JSON.

A path that does not exist gives a hint with one sentence per line: the command that prints the closest card (anywhere
in the help when the first word is unknown, also when you typed the name or an alias of a card at the wrong level, so
`tool help matrix` suggests `tool help reports matrix`; below the valid part of the path when a later word is unknown; a
card whose name, alias, or id starts with the word you typed comes before a name a few letters away, so
`tool help mermaid seq` suggests `tool help mermaid sequence` and `tool help vega` suggests `tool help vega-lite`,
unless the word starts more than three names), the names at that level (the first ten, then `and N more`, or all of them
when only one more is left; the JSON `candidates` always hold all of them), a line that names what it lists (the topics,
or the subtopics of a card) with the command that lists them, and how to search instead. When the path was several
words, or one word with no close name, the search command carries those words, so `tool help how to suppress` suggests
`tool help --search "how to suppress"`; otherwise it shows `<words>`. Both commands follow `CommandTemplate`, so with
`{tool} man {path}` the hint says `tool man --search ...`. For example:

```text
Error: Unknown help card 'usages' under 'guide'.
Did you mean 'tool help guide usage'?
Subtopics of 'guide': setup, usage.
List the subtopics of 'guide' with 'tool help guide'.
Search with 'tool help --search "guide usages"'.
```

When the words up to the unknown one form a valid path and no card below it is close to that word or starts with it
(only a card whose name or alias is exactly the word is still suggested from elsewhere), the suggestion is that valid
path, and the hint names the words to leave out; the line that lists the subtopics is then left out, because its command
is the suggestion:

```text
Error: Unknown help card 'more' under 'guide/usage'.
Did you mean 'tool help guide usage', without 'more'?
'guide/usage' has no subtopics.
Search with 'tool help --search "guide usage more"'.
```

A single word that is not a topic but is the name or an alias of two or more cards elsewhere is ambiguous: the command
exits with 2, says `The name 'marks' matches several help cards.`, and lists their ids (`Use one of: svg/marks,
vega-lite/marks.`), which are also the JSON `candidates` of the `ambiguous` error. A word that one card elsewhere has
stays not found, with that card as the suggestion, because paths are strict.

`--examples` prints each example of the card in a fenced block, then a hint for printing one alone, and then lists the
descendant cards with examples without printing their content. `--example run` prints exactly the content of that
example and nothing else, so the output can be piped. An example name that does not exist exits with 2 and lists the
examples that do: those of the card by name and those of the cards below as `card#name`, the first ten followed by
`and N more`, and then `List the examples of 'card' with 'tool help card --examples'.` An example name that matches
several examples is ambiguous and exits with 2; use `card#name`.

At a narrow `--width`, a list whose labels leave too little room for the summaries (the index with `--all`, search
results, tag listings) puts each summary on the line below its label instead of squeezing it into a narrow column. Each
sentence of an error and of its hint starts at column 0, and a sentence wider than the width continues on lines indented
by two spaces, such as the `Valid options:` line of an unknown option. A tool that writes the errors in its own layout
sets `TextError` (see *Writing Errors in the Layout of the Tool* below) and writes the hint with
`HelpCliError.FormatHint("Hint: ")`, which keeps every line within the width. Every line of text output, including the
lines of an error, fits the width; only a
heading, code, a table, and one word, code span without a space, or command that is longer than the width can be
wider (a code span with spaces that is longer than a line is broken at its spaces), because breaking
them would change them.

## Customizing the Helper

| Option of `HelpCliOptions` | Meaning |
| --- | --- |
| `ToolName` | Required: the name used in commands, a word without braces |
| `Version` | The version of the tool; with `ConfigureCatalog` it is the catalog's `ToolVersion` too |
| `Verb` | The help verb; the default is `help` |
| `ConfigureCatalog` | Required, or `CatalogFactory`: `(builder, culture)` adds the sources |
| `CatalogFactory` | The older alternative: builds the whole catalog; not combined with `ConfigureCatalog` |
| `GetCatalogConfiguration(culture)` | A method: the same configuration as an action for the validator |
| `UsageLines` | The usage lines at the top of the index |
| `IndexPreamble` | A paragraph between the usage lines and the topics |
| `IndexSections` | A list of `HelpCliSection(heading, lines)` printed between the preamble and the topics |
| `FallbackResolver` | Offered the path words of a card command before the catalog is searched |
| `Output`, `Error` | The writers; the defaults are the console |
| `OutputProvider`, `ErrorProvider` | Return the writer when a command writes; `null` is the console |
| `JsonEnvelope` | The top-level object of every JSON document, errors included |
| `JsonError` | The members of a JSON error, from a `HelpCliError` |
| `TextError` | The text of an error in text and Markdown, from a `HelpCliError`; empty or `null` writes nothing |
| `ExitCodes` | `HelpCliExitCodes`: `Success`, `UsageError`, `InternalError`; 0, 2, 70 by default |
| `CommandTemplate` | The template for command links, `{tool}` and `{path}`; the default is `{tool} help {path}` |
| `DefaultWidth` | The wrapping width, 78 by default |
| `EnableLanguageOption` | Adds `--lang` |
| `OutputWidthProvider` | Supplies the console width for `--width auto`, which helps in tests |

A `FallbackResolver` lets a tool keep answers that are not cards. It receives the path words and returns a
`HelpCliAnswer(text, exitCode)` or `null` to continue with the cards. A tool can print the usage of its own command
`build` this way and let the cards document everything else. The resolver is offered plain card commands only
(`help build`); `help build --examples` and `help build --example x` go to the catalog, which does not know the subject
and answers with a not-found error. The options object is kept by the helper, not copied; do not change it after you
create a helper from it.

The text of a `HelpCliAnswer` is written to the output as it is, also with `--json`: an answer of the fallback resolver
bypasses `JsonEnvelope` and `JsonError`, so a tool that needs JSON for its own subjects returns that JSON itself. The
exit code of the answer is kept as it is and is not mapped by `ExitCodes`.

A provider is the way to follow an option that the tool reads after it created the helper, such as `--silent`:
`OutputProvider = () => silent ? TextWriter.Null : null`, with `ErrorProvider` likewise, is evaluated each time a
command writes. A provider counts as a writer that is not the console, so `--width auto` uses
`OutputWidthProvider` or 78. The routing settings are `Output`, `OutputProvider`, `Error`, and `ErrorProvider`.
Providers are also how help goes through the writers or the logger of a host application: return a `TextWriter` that
forwards to them, and every answer, JSON documents and JSON errors included, is written there. A forwarding writer must
be given to `ErrorProvider` (or `Error`) as well as to `OutputProvider` (or `Output`), because text and Markdown errors
are written to the error writer. The helper does not catch what a provider throws.

To prove in a test that the cards of the tool are valid in the composition that users get, pass the same
configuration to the validator:

```csharp
HelpCardValidator.AssertValid(options.GetCatalogConfiguration());
```

`Run(arguments)` is the same helper without the verb check, for a tool whose own parser has already recognized the
help command and removed the verb.

## JSON Output

`--json` and `HelpRenderOptions.Format = HelpFormat.Json` produce one document per call on a single line, with ASCII
characters only, a fixed key order, and no `null`: an absent value is left out and a list is always present. With the
default envelope every document starts with the keys `helpSchemaVersion` (now 1), `ok`, and `kind`; `ok` is `true`
except for an `error` document, which has `"ok": false`. New keys appear only at the end of an
object in later minor releases; keys are never removed or reordered within version 1.

| `kind` | Content |
| --- | --- |
| `index` | `tool`, `version`, `usage`, `sources`, and `cards` |
| `card` | `id`, `title`, `summary`, `aliases`, `tags`, `source`, `culture`, `body`, `children`, `seeAlso`, `examples` |
| `examples` | `id`, `examples`, and `cards`: the descendants with examples |
| `example` | `id` and `example` |
| `search` | `query` and `results` |
| `cards` | `filter` with `tags` and `sources`, and `cards` for the tag listing |
| `error` | `ok` is `false`, `code`, `message`, `hint`, and `candidates` |

The entries of the lists have these keys:

- `sources` of an index: `name`, `title`, `summary`.
- `cards` of an index: `id`, `title`, `summary`, `aliases`, `tags`, `source`, `depth`, `command`.
- `children` and `seeAlso` of a card: `id`, `title`, `summary`.
- `examples` of a card or an examples document, and `example` of an example document (which adds `card`): `name`,
  `kind`, `language`, `fileName`, `description`, `content`.
- `cards` of an examples document: `id`, `summary`, `command`, and `examples`, the names of the examples.
- `results` of a search: `id`, `title`, `summary`, `source`, `score`, `matchedOn`, `weak`, `command`. `matchedOn` names
  the fields that matched, from `alias`, `id`, `example`, `title`, `tag`, `summary`, `heading`, and `body`; the set is
  open, and a later release may add names, so ignore a name you do not know. `score` only orders the results of one
  search and may change between releases; compare results by their order, not by their scores. `weak` is `true` when
  none of the discriminating words of the query matched the card's id, aliases, title, summary, tags, or example names,
  so the card was found only through its headings, its body text, or words that most cards share. The significant words
  of a query are the words left after the common English words are dropped; a significant word is common when at least
  five cards of the catalog, and more than half of all its cards, contain it in any field (as a whole word, or for a
  word of three letters or more as the start of a word, except in the tags), and the discriminating words are the
  significant words that are not common. When every significant word of the query is common, none is treated as common,
  so a one-word query of the main noun of a tool behaves as without the rule. A common word still matches, is listed in
  `matchedOn`, and counts a quarter of its weight in the score, but it never makes a result strong. The common words are
  counted on the whole catalog, not on the cards a source or tag restriction keeps. A result that ranks below a weak
  result is weak too, so the results that are not weak always come first. The results are ordered by score; `weak` does
  not change the order. A weak result may be related but is not about the query; a result missing some words of the
  query is not weak if its metadata matched one discriminating word and no weak result ranks above it, it only scores
  less.
- `cards` of a tag listing: `id`, `title`, `summary`, `tags`, `source`, `command`.
- `links` of a card: `cardId`, and `text`, `exampleName`, and `exampleCardId` when they apply.

The `command` key appears on cards only when the document is made by the command-line helper (it is the command that
shows the card). A `card` document also has a `links` list of the visible link targets of the body. The error codes are
`usage-error`, `not-found`, `ambiguous`, and `catalog-error`. This is a not-found error, formatted here for reading:

```json
{
  "helpSchemaVersion": 1,
  "ok": false,
  "kind": "error",
  "code": "not-found",
  "message": "Unknown help card 'setups' under 'guide'.",
  "hint": "Did you mean 'tool help guide setup'?\nSubtopics of 'guide': setup, usage.\nList the subtopics of 'guide' with 'tool help guide'.\nSearch with 'tool help --search \"guide setups\"'.",
  "candidates": ["guide/setup", "guide/usage"]
}
```

A tool that must keep an existing JSON envelope sets `HelpRenderOptions.JsonEnvelope`, a callback that receives the
kind (not `ok`) and a function that writes the fields, and returns the whole document. The callback replaces the
default envelope, so `helpSchemaVersion`, `ok`, and `kind` appear only if it writes them. HelpCards then writes the
fields of the document after the members that the callback wrote itself. The callback receives a `System.Text.Json`
writer, so it exists on .NET 8 and later only: the netstandard2.0 build of the package (for .NET Framework and other
.NET Standard consumers) always writes the default envelope.

## A Tool with a JSON Contract of Its Own

A tool whose `--json` output already has a contract can use `HelpCli` end to end by setting three options, all
optional and independent. With none of them set, the documents and the exit codes are exactly those described above.
`JsonEnvelope` and `JsonError` hand the callback a `System.Text.Json` writer and exist on .NET 8 and later only; on the
netstandard2.0 build a tool can still set `ExitCodes`.

- `JsonEnvelope` has the shape and the meaning of `HelpRenderOptions.JsonEnvelope` and is used for every JSON document
  that the helper writes: cards, examples, the index, search and tag results, and errors.
- `JsonError` receives the writer and a `HelpCliError` (`Code`, `Message`, `Hint`, and `Candidates`, which is empty for
  the codes that have none) and writes the members of the error in the shape of the tool. They are written inside the
  envelope in effect, so the two options combine; without `JsonError` the members are `code`, `message`, `hint`, and
  `candidates`.
- `ExitCodes` is a `HelpCliExitCodes`. `Success` (default 0) is the code of an answered command, `UsageError`
  (default 2) that of wrong arguments and of a card, example, tag, or source that is not found or not unique, and
  `InternalError` (default 70) that of a catalog that is defective or could not be created. Each must be from 0 to 255,
  and the exit code of a `HelpCliAnswer` of the fallback resolver is never changed.

A tool whose documents look like `{"schemaVersion":2,"ok":true,"command":"help","kind":"card",...}`, whose errors are
`{"schemaVersion":2,"ok":false,"command":"help","kind":"error","error":{"code":...,"message":...,"hint":...}}`, and that
exits with 1 for every failure sets:

```csharp
var help = HelpCli.Create(new HelpCliOptions
{
    ToolName = "tool",
    ConfigureCatalog = (builder, culture) => builder.AddSource(Cards),
    JsonEnvelope = (kind, writeFields) =>
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 2);
            writer.WriteBoolean("ok", kind != "error");
            writer.WriteString("command", "help");
            writer.WriteString("kind", kind);
            writeFields(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    },
    JsonError = (writer, error) =>
    {
        writer.WriteStartObject("error");
        writer.WriteString("code", error.Code);
        writer.WriteString("message", error.Message);
        if (error.Hint is not null)
        {
            writer.WriteString("hint", error.Hint);
        }

        writer.WriteEndObject();
    },
    ExitCodes = new HelpCliExitCodes { UsageError = 1, InternalError = 1 },
});
```

The helper makes the result ASCII, as it does for the default envelope. Text and Markdown errors are not JSON, so
`JsonError` does not change them. The helper does not catch what the callbacks throw: an exception from `JsonEnvelope`,
`JsonError`, a provider, or the fallback resolver, and the `ArgumentException` for an envelope that returns `null`,
propagates out of `Run` and `TryRun`, so the tool decides how it fails. To send everything through the writers or the
logger of the host, give `OutputProvider` and `ErrorProvider` (see [Customizing the Helper](#customizing-the-helper)).
The agent tool does not read any of these options.

### Writing Errors in the Layout of the Tool

A tool whose text errors have a layout of their own, such as `Error: {code}: {message}` followed by a hint after
`Hint: `, sets `TextError` (on every target, netstandard2.0 included). When a command fails in text or Markdown, the
helper calls it with the `HelpCliError` of the failure and writes the string it returns, followed by one line feed, to
the error writer instead of its own lines; an empty or `null` string writes nothing, so a tool can also capture the
error and report it later. The exit code and the JSON errors do not change.

The error carries the same code, message, hint, and candidates as for `JsonError`, and `Width`: the width at which the
helper wraps the text of this error, which is the width of the request (`--width`, the console width for
`--width auto`, else `DefaultWidth`), `DefaultWidth` for a usage error whose request could not be read, and 0 for
Markdown. `Hint` is never wrapped: one sentence per line. `FormatHint(label)` lays it out after a label: the first
sentence after the label, each later sentence indented by the length of the label, and a sentence wider than `Width`
continued on lines indented two spaces further. A label that leaves too little room, such as a long label at a narrow
`--width`, stands on its own line and the hint follows below it, as in the default text; so does a label after which a
word of the hint, such as a long address, would not fit although it fits without the label. No line is then wider than
`Width` unless it holds a single word that does not fit even without the label:

```csharp
TextError = error =>
{
    var text = $"Error: {error.Code}: {error.Message}";
    var hint = error.FormatHint("Hint: ");
    return hint is null ? text : $"{text}\n{hint}";
},
```

At `--width 80` an example that does not exist then reads:

```text
Error: not-found: The help card 'gallery' has no example 'missing'.
Hint: Examples: render-a-diagram-with-a-long-example-name-1,
        render-a-diagram-with-a-long-example-name-2,
        ...
      List the examples of 'gallery' with 'tool help gallery --examples'.
```

`FormatHint` returns `null` when there is no hint and throws `ArgumentNullException` for a `null` label; with an empty
label it gives the layout of the default text. The callback runs on the calling thread and must be thread-safe, and the
helper does not catch what it throws.

## Rendering Without the Helper

The helper is a thin layer over the catalog. An application that wants its own commands calls the catalog directly with
`HelpRenderOptions`:

```csharp
var options = new HelpRenderOptions
{
    Format = HelpFormat.Markdown,
    LinkStyle = HelpLinkStyle.Command,
    CommandTemplate = "{tool} help {path}",
    Width = 100,
};

string page = catalog.Render(card, options);
string index = catalog.RenderIndex(options, maxDepth: 1);
```

| Option | Meaning |
| --- | --- |
| `Format` | `Text` (default), `Markdown`, or `Json` |
| `LinkStyle` | `Plain` (default), `Command`, or `Markdown`; shapes how `[[links]]` and lists appear |
| `CommandTemplate` | The command for the `Command` style; `{path}` is the global id with spaces for slashes |
| `LinkFormatter` | A callback that writes every link of a visible target itself; overrides `LinkStyle` |
| `Width` | The wrapping width, 78 by default, 0 for none, otherwise 20 to 500 |
| `IncludeTags` | Show the tags line, `true` by default |
| `IncludeAliases` | Show the `Also known as:` line, `true` by default |
| `IncludeExampleContent` | List examples with their content, `false` by default |
| `JsonEnvelope` | Replaces the top-level object of JSON documents |

The output has LF line endings, no final newline, and no color codes, and it is the same on every machine. In text,
the generated lines and the paragraphs and list items of the body (after its links are expanded) are wrapped at one
width; code, tables, and headings keep their lines. Markdown and JSON are never wrapped and keep the body as written.
