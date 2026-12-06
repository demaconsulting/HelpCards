### HelpCli Design

![Integration Structure](IntegrationView.svg)

#### Purpose

`HelpCli` is the command-line helper that a tool adds in front of its own argument parser. It decides whether a command
line is a help command, runs it, and gives the tool a footer sentence for its usage text. It is independent of any
command-line library.

#### Data Model

An immutable object holding the verb and a `CliDispatcher` created from the checked options. The public supporting types
are `HelpCliOptions` (tool name and version, verb, the catalog configuration action or, instead of it, a catalog
factory, usage lines, preamble, index sections, fallback resolver, output and error writers or the providers that return
them when a command writes, command template, default width, language option, and width provider), `HelpCliSection` (a
heading and lines), `HelpCliAnswer` (text and exit code), `HelpCliError` (the code, message, unwrapped hint, and
candidates of a failure and the `Width` at which the helper wraps its text, handed to `TextError` and `JsonError`;
created only by the helper, its constructor is internal), and `HelpCliExitCodes` (the exit codes of success, usage
errors, and internal errors, each from 0 to 255, default 0, 2, and 70). `HelpCliOptions` also holds the contract
settings of a tool with a contract of its own: `TextError` (returns the text of an error in text and Markdown, or null
for nothing, on every target), `JsonEnvelope` (the callback of `HelpRenderOptions.JsonEnvelope`), `JsonError` (writes
the members of a JSON error inside the envelope), and `ExitCodes`. `HelpCliError.FormatHint(label)` writes the hint
after a label of the tool: each sentence on its own line, the first after the label, the later ones indented by the
length of the label, and the continuations of a sentence wider than `Width` two spaces deeper, with
`TextWrapper.Append`, so no line exceeds `Width` unless it holds one word that no layout can fit; a `Width` of 0 wraps
nothing, and an empty label gives the layout of the default text. When the label leaves fewer than 20 columns, or fewer
than half of `Width`, after the continuation indent (`Width - (label length + 2) < Math.Min(20, Width / 2)`), the label
stands on a line of its own, without its trailing spaces and wrapped at `Width` when it is wider, and the hint follows
below it in the layout of the default text; an empty hint gives an empty string, never the label alone. This is the
stacking rule of two-column lists (`TextRenderer.Lists`), so a long label at a narrow `--width` cannot push every line
past `Width`. The label is stacked in the same way when a word of the hint fits in the layout of the default text but
not after the label (`HasWordThatFitsOnlyWithoutLabel`): the first word of a sentence has `Width` columns there and any
later word `Width - 2`, since it may start a continuation line, and after the label each has the length of the label
less. A later word longer than its continuation room cannot fit after another word either, because the line before it
holds at least the indent, one character, and a space, so the inline layout overflows exactly when a word is longer than
its room less the label. So no line exceeds `Width` unless it holds a single word that no layout can fit: a hint word
longer than its room in the default layout (as in the default text itself), after its label or indent, or a word of a
stacked label longer than `Width`. A 75-character address after `Hint: ` at `Width` 80 is the case this covers; a word
that does not fit even without the label keeps the label inline, since stacking would not bring it within `Width`. The
rule lives in `FormatHint` and `TextWrapper` is unchanged: the wrapper always keeps the first word with its prefix, and
every rendering and the default error text share it, so they stay byte-identical. The hint is unwrapped because a host
that prefixed `Hint: ` to a hint that the helper had already wrapped at the full width ran 6 columns past it (CanvasNet,
82 columns at `--width 80`); giving the host the width and a label-aware wrap is additive and keeps the default text
byte-identical. The helper keeps the options object by reference; the checks are made at `Create`, and the writers,
usage lines, sections, fallback, and other settings are read from the object each time a command runs.

`HelpCliOptions.ConfigureCatalog` is the single place where a tool describes how its catalog is built. The helper sets
`ToolName`, `ToolVersion` (when `Version` is set), and `Culture` (when the `--lang` option gave one) on the builder and
then calls the action, so the tool name and the version are written once. `GetCatalogConfiguration(culture)` returns
that same sequence as an `Action<HelpCatalogBuilder>` for `HelpCardValidator.Validate` and `AssertValid`, so the tests
of a tool validate the composition that users get. `CatalogFactory` stays for tools that build the whole catalog
themselves and then set the name and the version on their own builder; exactly one of the two must be set.

#### Key Methods

- **`Create(options)`** checks the options and creates the helper. It rejects null options, options with neither or both
  of `ConfigureCatalog` and `CatalogFactory`, an output or error writer set together with its provider, a tool name or
  verb that is white space, a verb with white space or a leading hyphen, a tool name with a brace, and, through
  `HelpRenderOptions`, a white-space command template and a default width that is not 0 or 20 to 500. It never builds
  the catalog and does no I/O.
- **`HelpCliOptions.GetCatalogConfiguration(culture)`** returns the builder action that the helper itself applies (name,
  version, culture, then `ConfigureCatalog`) and throws `InvalidOperationException` when `ConfigureCatalog` is not set.
- **`HelpCliExitCodes`** checks each of its three codes when it is set and throws `ArgumentOutOfRangeException` for a
  value outside 0 to 255; `HelpCliOptions.ExitCodes` rejects null. Routing of the output stays with `OutputProvider` and
  `ErrorProvider`, the way to send help through the writers or the logger of a host.
- **`TryRun(args, out exitCode)`** returns false with exit code 0 unless there is a first argument that equals the verb,
  ignoring case; otherwise it runs the remaining arguments and returns true.
- **`Run(helpArguments)`** runs a help command whose verb is already removed.
- **`Footer`** is the constant sentence `Run '{tool} {verb}' for topics and examples.`

#### Error Handling

Programming mistakes throw `ArgumentException`, `ArgumentNullException`, or, for an exit code outside 0 to 255,
`ArgumentOutOfRangeException`. Help commands never throw for their input; a defective catalog is, by default, exit code
70. The callbacks of the tool are not guarded: an exception from `JsonEnvelope`, `JsonError`, `OutputProvider`,
`ErrorProvider`, or `FallbackResolver`, and the `ArgumentException` for a `JsonEnvelope` callback that returns null,
propagate out of `Run` and `TryRun`, so the tool decides how it fails. Only a `HelpCatalogException` from the catalog
configuration or factory is turned into the internal error code.

#### Dependencies

`CliDispatcher`, `HelpRenderOptions`, and, for `GetCatalogConfiguration`, the public `HelpCatalogBuilder` of the
Composition subsystem.

#### Callers

The tools that adopt HelpCards, usually from `Main` and from the tool's own usage text.
