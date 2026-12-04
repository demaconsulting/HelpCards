# Versioning, Compatibility, and Security

## Releases and the Public Surface

The first release is `0.1.0-beta.1`. The public surface is the set of public types of the namespaces `Loading`,
`Composition`, `Catalog`, `Presentation`, `Integration`, and `Testing` below `DemaConsulting.HelpCards`; everything else
is internal and can change in any release. The surface is frozen at 1.0 after the first adopters ship: from then on
members are only added, never removed or changed. `HelpSource` and `HelpCatalogBuilder` use only types of the Base Class
Library in their signatures, so exposing a source never forces another package on your callers.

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
  reference. The README lists the release that introduced each key.
- **Beta note (0.1.0-beta.4).** Before this release there was no escape for a literal `{{`: `\{{tool}}` was a backslash
  followed by the value of `tool`. Since 0.1.0-beta.4 the text `\{{` is the escape: the backslash is dropped, the braces
  are kept, and the text after it is not read as a token. A card that has a backslash directly before `{{` changes
  meaning, so remove the backslash (or write the text another way) when you upgrade. See *Writing a Literal `{{`* in the
  guide to writing cards.

## JSON Compatibility

The JSON documents carry `helpSchemaVersion`, now 1. Within version 1, new keys appear only at the end of an object and
keys are never removed or reordered. A reader should ignore keys it does not know. With the default settings the
documents of the command-line helper and of the catalog are the same contract. A tool that sets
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
