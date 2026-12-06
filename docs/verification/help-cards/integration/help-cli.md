### HelpCli Verification Design

#### Verification Approach

The helper is tested directly in `HelpCliTests.cs` with a harness that wires in-memory writers and a counting catalog
factory. Factories that throw prove that the catalog is not created. No mocks.

#### Test Environment

Standard xUnit v3 runner; the embedded `simple` fixture.

#### Acceptance Criteria

All tests in `HelpCliTests.cs` and `HelpCliTests.Contract.cs` pass.

#### Test Scenarios

- **Creation and footer**: creating the helper and reading the footer never call the factory; the footer is constant.
- **Gate**: no arguments, an option, a word, a similar word, and a different position of the verb return false without
  writing; the verb in any case runs the command; the verb alone writes the index.
- **Verb**: another verb replaces `help` in the gate and the footer.
- **Run**: the arguments after the verb, and null arguments.
- **Options**: invalid tool names, verbs, templates, and widths are rejected; options with neither or both of the
  catalog configuration and the factory, and a writer together with its provider, are rejected.
- **Catalog configuration**: the catalog is built only after the verb is seen; the tool name, the version, and the
  culture of the language option reach the cards, and the action of the tool may override them;
  `GetCatalogConfiguration` applies the same settings and throws `InvalidOperationException` without a configuration.
- **Writers**: a provider is called when the helper writes (not at creation), so the writer can change between commands;
  a provider that returns null writes to the console (the console writers are replaced for the test and restored); a
  provider is not the console for automatic width.
- **Contract settings** (`HelpCliTests.Contract.cs`): the envelope, the error body, and the exit codes are returned as
  set; the defaults of the options (no envelope, no error body, exit codes 0, 2, and 70); an exit code outside 0 to 255
  and a null set of exit codes are rejected; an exception of the error body or the envelope callback, and an envelope
  that returns null, propagate out of `Run` and `TryRun`; no text error callback by default; the result of the text
  error callback is annotated nullable (`HelpCliOptions_TextError_AllowsANullResult`, read through
  `NullabilityInfoContext` on .NET).
- **Hint format** (`HelpCliError_FormatHint_LabelAndWidth_KeepsEveryLineWithinTheWidth`): the error of an example that
  does not exist, captured through the text error callback at `--width 80`, has `Width` 80, and its hint after
  `Hint: ` keeps every line within 80 columns, with the first sentence after the label, the continuations at column 8,
  and the next sentence at column 6; with an empty label the continuations are at column 2; in Markdown (`Width` 0) the
  two sentences are two unwrapped lines; an error without a hint gives null; a null label throws.
- **Long labels**: a 44-character label at width 20 is wrapped on lines of its own and the hint follows below it in the
  layout of the default text, every line within 20 columns
  (`HelpCliError_FormatHint_LabelLongerThanTheWidth_WrapsTheLabelAndPutsTheHintBelowIt`); a label of one 31-character
  word stands alone as the one word that does not fit, and every hint line fits
  (`HelpCliError_FormatHint_LabelWithoutSpacesLongerThanTheWidth_StandsAloneAndTheHintFits`); at width 40 an
  18-character label keeps the aligned layout and a 19-character label is stacked, and at width 20 a label as long as
  the width stands on its own line as it is
  (`HelpCliError_FormatHint_LabelLeavingTooLittleRoom_StacksFromTheThreshold`); at width 0 the long label keeps the
  aligned layout, and an empty hint gives an empty string
  (`HelpCliError_FormatHint_LongLabelAtWidthZeroOrEmptyHint_KeepsItsLayout`).
- **Long words**: at width 20 an 18-character first word after `Hint: ` puts the label on its own line, so the word
  starts at column 0 (`HelpCliError_FormatHint_FirstWordTooWideAfterTheLabel_StacksTheLabel`); an 18-character first
  word of a later sentence and a 17-character later word of a sentence do the same, so the word starts at column 0 or
  continues at column 2 (`HelpCliError_FormatHint_LaterWordTooWideAfterTheIndent_StacksTheLabel`); a 75-character
  address after `Hint: ` at width 80 stands below the label within 80 columns
  (`HelpCliError_FormatHint_LongAddressAtWidth80_StacksTheLabel`); and a 21-character word at width 20, which no layout
  can fit, keeps the label inline (`HelpCliError_FormatHint_WordLongerThanTheWidth_KeepsTheLabelInline`). Each line of
  every case is within the width except that one word.
