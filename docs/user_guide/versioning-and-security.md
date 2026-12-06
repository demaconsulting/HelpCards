# Versioning, Compatibility, and Security

## Releases and the Public Surface

The first release is `0.1.0-beta.1`. The public surface is the set of public types of the namespaces `Loading`,
`Composition`, `Catalog`, `Presentation`, `Integration`, and `Testing` below `DemaConsulting.HelpCards`; everything else
is internal and can change in any release. The surface is frozen at 1.0 after the first adopters ship: from then on
members are only added, never removed or changed, except the experimental members below. `HelpSource` and
`HelpCatalogBuilder` use only types of the Base Class Library in their signatures, so exposing a source never forces
another package on your callers.

The build enforces the surface. `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` next to the library project record
every public member with its full signature, its nullability, and the diagnostic id of an experimental member; a public
member that is not recorded, or a recorded member that no longer exists, fails the build. Until 1.0.0 ships every line
is unshipped; the release of 1.0.0 moves them to the shipped file, and from then on a line leaves the shipped file only
in a major release. Package validation against the published 1.0.0 package is planned as a second check after 1.0.0 is
on NuGet.

## The 1.0 Contract

These parts are frozen at 1.0 and change only in a major release:

- **The public API**: every type and member recorded in the public API baseline, except the experimental members.
- **The card format**: the front-matter keys, their scalar and block forms, the rules of schema 1 and schema 2, the
  `x-` extension keys, and the path, alias, link, and token rules (see *Card Format Compatibility* below).
- **The JSON contract**: `helpSchemaVersion` 1, its documents, and their keys and meanings; keys are only added at the
  end of an object (see *JSON Compatibility* below).
- **The agent tool schema**: the text of `HelpAgentTool.ParametersSchema`, byte for byte, and the meaning of each
  argument.
- **The agent tool protocol**: the meaning of each `HelpAgentErrorKind` and of `IsError`; the paging protocol, that is
  offsets in characters of the full answer, the continuation call that a cut part names, `NextOffset`, the rule that a
  part without a `[Truncated:` line is the last, and the hard ceiling of `MaxOutputChars`.

These parts may change in a minor release, so do not compare them byte for byte in your tests:

- **Text and Markdown layout and messages**: the rendered text and Markdown of cards, indexes, search results, and
  errors, and the wording of the answers and messages of the agent tool, including the trailer and header lines of a
  part (their protocol above stays). Test your own cards and behavior, not the chrome of the library.
- **`matchedOn`**: the JSON field and `HelpSearchResult.MatchedOn` name an open set of fields; a minor release may add
  names, for example when the search learns to read more of a card. Ignore names you do not know.
- **`score`**: the score orders the results of one search; it is relative, not comparable between searches or
  releases, and its values may change in any release.
- **New error kinds**: a minor release may add values to `HelpAgentErrorKind`; treat a value you do not know as an
  error.
- **Experimental members**: they may change, be removed, or become stable (see *Experimental APIs*).

## Experimental APIs

A few public members are experimental: they work and are tested, but too few adopters use them to freeze their shape.
Each is marked with the .NET `Experimental` attribute and a diagnostic id, so a call compiles only after you accept the
risk:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);HELPCARDS004</NoWarn>
</PropertyGroup>
```

A `#pragma warning disable HELPCARDS004` around the call works as well. The rules for experimental members:

- An experimental member may change or be removed in a minor release; it is not part of the frozen surface.
- The ids are `HELPCARDS` and three digits, assigned in order to one feature each (all members of a feature share the
  id, so they become stable together) and never reused.
- When a member becomes stable, a minor release removes its attribute; the diagnostic id is then no longer needed.

| Id | Member | Why it is experimental |
| --- | --- | --- |
| `HELPCARDS001` | `HelpCatalog.FilterSource` | Overlaps `Filter` and `Where`; no adopter uses it yet |
| `HELPCARDS002` | `HelpCliOptions.EnableLanguageOption` | Translated cards are not proven in a product yet |
| `HELPCARDS003` | `HelpCliOptions.OutputWidthProvider` | Console width detection may change its shape |
| `HELPCARDS004` | `HelpCardValidator.CompareToDirectory` | A packaging check without an adopter yet |
| `HELPCARDS005` | `HelpExampleRunner.Materialize` | `Run` covers the common need; no adopter yet |
| `HELPCARDS006` | `HelpValidationOptions.RequireExternalSources` | No adopter uses it yet |
| `HELPCARDS007` | `HelpCardMarkdown` (the type) | Parity-test helper without an adopter yet |

## Card Format Compatibility

The `schema` key of `_source.md` is the major version of the card format. Omitting it means schema 1.

- HelpCards reads schema 1 and schema 2. Schema 2 (introduced in 0.1.0-beta.3) separates the key `save-as`, the name
  to save an example as, from the key `file`, a companion data file; in schema 1 the key `file` meant both. Use schema 2
  for new sources. Schema 1 is supported by every 0.x and 1.x release: a loader supports every schema ever released
  until a major release removes one, after at least two minor releases that announced the removal in the release
  notes, and no removal is planned.
- To move a source to schema 2, add `schema: 2` to its `_source.md`; in each example that has `file` and `content`
  rename `file` to `save-as`; an example with only `file` keeps working but is now saved under the last segment of
  `file` (add `save-as` with the old path to keep its folders). Sources that import or mount each other may use
  different schemas.
- A source with a schema newer than the loader's maximum fails with the rule `schema-unsupported`; the message names the
  source, its schema, and the highest supported schema.
- New keys that add to the format never change the schema; a change of what an existing key means does (as `save-as` and
  `file` did). An unknown key without the prefix `x-` is an error inside a schema, so a library
  that uses a key introduced in a later release must reference at least that release of HelpCards in its package
  reference. The table below lists the release that introduced each key.
- **Beta note (0.1.0-beta.4).** Before this release there was no escape for a literal `{{`: `\{{tool}}` was a backslash
  followed by the value of `tool`. Since 0.1.0-beta.4 the text `\{{` is the escape: the backslash is dropped, the braces
  are kept, and the text after it is not read as a token. A card that has a backslash directly before `{{` changes
  meaning, so remove the backslash (or write the text another way) when you upgrade. See *Writing a Literal `{{`* in the
  guide to writing cards.

### Keys and the Release That Introduced Them

Every key of the first release is available from HelpCards 0.1.0. A library that uses a key introduced in a later
release must reference at least that version in its `PackageReference`. The table also lists the API members that
belong to a card-format feature.

| Key | Introduced in |
| --- | --- |
| `title`, `summary`, `aliases`, `tags`, `order`, `children`, `see-also`, `examples` | 0.1.0 |
| `extends`, `optional` (overlays) | 0.1.0 |
| `schema`, `name`, `language` (`_source.md`) | 0.1.0 |
| `x-*` (extensions) | 0.1.0 |
| `exit`, `expect` (command examples) | 0.1.0-beta.3 |
| `save-as` (examples), with `schema: 2` | 0.1.0-beta.3 |
| Same example name in several cards of one source (per-card names) | 0.1.0-beta.3 |
| `HelpCliOptions.ConfigureCatalog`, `GetCatalogConfiguration`, `OutputProvider`, `ErrorProvider` (API) | 0.1.0-beta.3 |
| `HelpCliOptions.JsonEnvelope`, `JsonError`, `ExitCodes`, `HelpCliError`, `HelpCliExitCodes` (API) | 0.1.0-beta.4 |
| `tokens` (examples) | 0.1.0-beta.4 |
| The escape `\{{` for a literal `{{` | 0.1.0-beta.4 |
| `HelpValidationOptions.MaxFenceLineLength` (API) | 0.1.0-beta.4 |
| `HelpCliOptions.TextError`, `HelpCliError.Width`, `HelpCliError.FormatHint` (API) | 0.1.0-beta.8 |

## JSON Compatibility

The JSON documents carry `helpSchemaVersion`, now 1. Within version 1, new keys appear only at the end of an object and
keys are never removed or reordered. A reader should ignore keys it does not know. Some values are open by design: the
`matchedOn` names of a search result may gain new names in a minor release (1.0 added `heading` and `body`, together
with the key `weak`), and `score` is relative: it only orders the results of one search, and the weights behind it may
change in any release, so a reader compares results by their order and never stores or compares scores. In 0.1.0 the
meaning of `weak` changed: it now means that no significant word of the query matched the metadata of the card (it no
longer also means that a word of the query was missing). The results are still ordered by score, so a weak result can
come before one that is not weak. In 0.1.0-beta.8 the words that most cards of a catalog share became common words: they
count a quarter of their weight and only the other words of the query make a result not weak, so scores change and
more results of a query that contains the main noun of a tool are weak; the text and Markdown lists keep the rank order
and group under `Possibly related:` only the weak results that rank after the last strong one. A path whose later word
is unknown now suggests a card below its valid part, or that valid part itself, instead of a close card anywhere.
In 0.1.0-beta.9 a result that ranks below a weak result is weak too, so `weak` is `true` for every result after the
first weak one and the text and Markdown lists always show the strong results first; the order and the scores do not
change. A list of weak results only is headed `No strong matches; possibly related:`, after a blank line under the
heading of the command-line helper. A suggestion ranks a card whose name, alias, or id the typed word starts ahead of
a card a few letters away.
A tool that writes text errors itself sets `HelpCliOptions.TextError` and labels the unwrapped hint with
`HelpCliError.FormatHint`, which keeps every line within `HelpCliError.Width`.
With the default
settings the documents of the command-line helper and of the catalog are the same contract. A tool that sets
`HelpCliOptions.JsonEnvelope` or `JsonError` (0.1.0-beta.4) replaces the top-level object or the body of the errors of
the helper with its own contract; the documents of such a helper follow the contract of the tool, not
`helpSchemaVersion`, and differ from the documents that the catalog renders. The helper then also maps the exit codes
with `HelpCliOptions.ExitCodes`.

## Output Compatibility

Rendered text is byte-identical across machines, cultures, and operating systems: LF line endings, no trailing line
feed, no color codes, and no dependence on the current culture. A tool that needs its own output format, such as an
existing JSON envelope, keeps it with `HelpRenderOptions.JsonEnvelope` and a `LinkFormatter` instead of re-implementing
the rendering.

## Compatibility with Earlier Help Engines

A library that has its own card loader can move to HelpCards one source at a time:

- Keep the resource names. The embedding targets use the same logical names as an embedded `Help` folder, so a library
  that already embeds `{Assembly}.Help/...` needs no change in names.
- Move the examples next to their cards and write `file:` relative to the card.
- Expose the cards as a `HelpSource`, add the tokens with `WithTokens`, and declare a related library with `Imports`.
- Replace tests that parse cards with `HelpCardValidator.AssertValid` and the example helpers.

## Security Notes

- **Cards are trusted content.** They are written and reviewed by the developers of the library and are embedded in its
  assembly. HelpCards does not execute anything that a card contains; an example is data.
- **Agent arguments are untrusted.** The agent tool treats them as text to search for and never as a path. The
  catalog performs no file input or output after it is created.
- **No public directory source.** Sources come from embedded resources or memory. The only disk access is
  `HelpCardValidator.CompareToDirectory` (a packaging check, not a unit test), which lists the file names below the
  folder you give it (it never reads their content); pass it the folder of your own repository and never a path from the
  input of a user.
- **Example file names cannot leave the card's folder.** The names allow letters, digits, dots, hyphens, and
  underscores with `/` between folders, and forbid `..`, a leading slash, and a drive.
- **No dependencies.** The library uses only the Base Class Library, so it adds nothing to the supply chain of an
  adopter beyond its own package.
