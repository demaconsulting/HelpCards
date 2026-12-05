# System Design

This document provides the system-level design for HelpCards.

![HelpCards Structure](HelpCardsView.svg)

## Architecture

HelpCards is a .NET library for authoring help and knowledge content as Markdown cards with YAML
front matter, embedded in assemblies and served as command-line help for people and as searchable
knowledge for AI agents. It has no dependencies beyond the .NET Base Class Library, so every
adopting tool or library stays dependency-free.

A *card* is a Markdown file with restricted-subset front matter. A *source* is the set of cards of
one library or tool, found as embedded resources of an assembly, as files of a directory, or as
in-memory text. A *catalog* is the immutable, thread-safe tree of cards built from a source. The
system is organized into six subsystems that follow the life of a card from file to output:

- **Loading** finds the files of a source, decodes the front matter, reads cards, overlays,
  translations, and the source description, substitutes tokens, selects the culture variant, and
  parses bodies into text and link parts. Its public face is `HelpSource`.
- **Composition** registers the source, runs the one composition pipeline, orders siblings,
  validates every reference, and collects all problems. Its public face is `HelpCatalogBuilder`.
- **Catalog** holds the frozen data, the immutable model (`HelpCard`, `HelpExample`, and the
  result types), filtered views, path and example lookup, and the problem model. Its public face
  is `HelpCatalog`, a partial class to which Presentation adds the `Render` members; it also ranks cards for a
  query (`Search`) and suggests close names (`Suggest`).
- **Presentation** renders cards, indexes, examples, search results, and card lists as text,
  Markdown, or JSON with three link styles. Its public face is `HelpRenderOptions`.
- **Integration** connects the catalog to its readers: `HelpCli` gives a tool a help command for people (index, card,
  examples, example, search, and tags, in text, Markdown, and JSON), and `HelpAgentTool` gives an AI agent one
  provider-neutral knowledge tool. Neither creates the catalog or reads a resource before it is needed.
- **Testing** gives adopters a collect-all validator, example helpers, and a runner that runs the command examples
  through the adopter's own delegate and compares the results the examples state, for their own test suites. It has no
  test-framework reference and starts no process.

The subsystems depend on each other in one direction for building a catalog: Composition uses
Loading and produces the data that Catalog freezes; Presentation reads the Catalog model; Integration uses Catalog and
Presentation; Testing uses all of them through their public faces. Packaged MSBuild files (see *Resource Embedding*
below) are part of the NuGet package and run in the consuming project's build, not at run time.

## External Interfaces

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `HelpSource` factories | Inbound | Resource names, directory, or dictionary | UTF-8 text; creation does no I/O |
| `HelpCatalog.Create(configure)` | Inbound | Builder callback | Throws `HelpCatalogException` for defects |
| `HelpCatalog` lookup, views, `Render*` | Outbound | Immutable model and strings | Thread-safe; LF only |
| `HelpCatalog.Search`, `Suggest` | Outbound | Ranked results and names | Thread-safe; ordinal order |
| `HelpRenderOptions` | Inbound | Options object | `Width` 0 or 20 to 500 |
| `HelpCli` | Inbound | Command-line arguments | Factory only for the help verb; exit codes 0, 2, 70 (mappable) |
| `HelpAgentTool` | Inbound | JSON arguments, text answers | Exact schema; never throws for input |
| `HelpCardValidator` and helpers | Outbound | Problem lists and values | No test-framework reference |
| Packaged props and targets | Inbound | MSBuild properties | `HelpCardsEnabled`, `HelpCardsDirectory` |

The public surface consists of the types named above and their members, plus the card, example,
link, problem, and result types they return, `HelpSearchOptions`, and the option and answer types of the helper and the
tool; `HelpCardValidator` and helpers stand for the validator,
`HelpValidationOptions`, `IHelpCardRule`, `HelpExamples`, `ExampleCommandLine`, `HelpExampleRunner` (with
`HelpExampleInvocation`, `HelpExampleOutcome`, and `HelpExampleRunReport`), and `HelpCardMarkdown`.
Everything else is `internal`. The signature closure of `HelpSource` and `HelpCatalogBuilder`
contains only Base Class Library types.

### Public API Baseline

The public surface is recorded, with full signatures and nullability, in `PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt` next to the library project, and the build checks it with the public API analyzer: a public
member that is not recorded (RS0016) or a recorded member that no longer exists (RS0017) fails the build. One pair of
files serves every target framework because the surface is the same for all of them. Until 1.0.0 ships every line is
unshipped; the release of 1.0.0 moves them to the shipped file. The analyzer is a build-only reference, so the package
stays free of dependencies. The rules against several public overloads with optional parameters (RS0026, RS0027) are
suppressed only on the shipped overloads of `HelpCardValidator.Validate`, `HelpCardValidator.AssertValid`, and
`HelpExampleRunner.Run`, so they still apply to every new member.

Members whose shape is not yet proven by adopters are public but experimental: they carry the .NET `Experimental`
attribute with a diagnostic id `HELPCARDS` and three digits, one id per feature, never reused, and the baseline records
the id in front of each of their lines. The registry is `HELPCARDS001` `HelpCatalog.FilterSource`, `HELPCARDS002`
`HelpCliOptions.EnableLanguageOption`, `HELPCARDS003` `HelpCliOptions.OutputWidthProvider`, `HELPCARDS004`
`HelpCardValidator.CompareToDirectory`, `HELPCARDS005` `HelpExampleRunner.Materialize`, `HELPCARDS006`
`HelpValidationOptions.RequireExternalSources`, and `HELPCARDS007` the type `HelpCardMarkdown`. An experimental member
may change or be removed in a minor release; a minor release that makes it stable removes the attribute. The library
and its tests use these members themselves and therefore suppress the seven ids in their project files.

### Resource Embedding

The package ships `build\DemaConsulting.HelpCards.props` and `build\DemaConsulting.HelpCards.targets`
(not `buildTransitive`, so only a project that references HelpCards directly embeds cards). The props
file imports early and only defaults `HelpCardsEnabled` to `true`. The targets file imports after the
project body, so a `HelpCardsDirectory` or `HelpCardsPrefix` override in the project is honored; it
defaults the directory to `Help` and the prefix to `{AssemblyName}.Help` and embeds every file below the
directory with the logical name `{prefix}/{relative path}`. MSBuild writes `RecursiveDir` with the
platform separator, so the loader converts `\` to `/` when it lists resources.

## Dependencies

HelpCards has no runtime OTS items and no Shared Packages: it is implemented exclusively against the .NET Base
Class Library (JSON output uses `System.Text.Json`, which ships with every supported runtime). The OTS tools that
build, test, and document it never ship, so they are not dependencies of the system: they are the parts of the
`Toolchain` in `docs/sysml2/model/tools.sysml` (see *OTS Integration Design*).

## Risk Control Measures

N/A - HelpCards has no safety-critical functionality
requiring risk control measures (IEC 62304 §5.3.3).

## Data Flow

A catalog is built by one pipeline that runs inside `HelpCatalog.Create`. Errors are collected, the
build fails after the last step if any error exists, and each step still runs on the data that
survived earlier steps (a file with a syntax error contributes nothing, and references to its id are
not reported):

1. **Validate builder input**: source names, mounts, imports (they must be added before their importer),
   and the schema of every source, in registration order.
2. **Read files**: for each source in registration order, list its files in ordinal order, read
   `_source.md` and its translations, and group files into cards, overlays, translations, and data
   files. Names that fit no pattern are rejected.
3. **Read cards**: choose the culture variant per file, decode the front matter, build the card
   definition, substitute tokens (the tokens of the source, of the sources it imports, and the
   built-ins), and parse the body into text and link parts.
4. **Register cards**: compute global ids (mounted sources get the mount as prefix and a generated
   root card), detect collisions and cards under another source's cards, and order siblings.
5. **Check the tree**: parent exists, `children` entries are unique and exist, example kinds and
   files are valid, tags satisfy the optional vocabulary.
6. **Apply overlays**: sources in registration order and, inside a source, by ordinal file path; an
   overlay replaces title and summary and appends body, see-also entries, and examples to the card it
   extends.
7. **Resolve references** in a final pass over the final tree, in the scope of the source that wrote
   each text and its imports: links, see-also entries, and examples. Links to absent sources degrade.
8. **Check uniqueness**: example names (per card), expected roots, and sibling and root names and aliases.
9. **Freeze**: build the immutable catalog data. Warnings are produced only by the validator.

Rendering is a pure function of the immutable catalog and the render options; no rendered output is cached (only the
plain-style body of a card is computed lazily, once, and kept with the card). A catalog never reads files after `Create`
returns.

## Design Constraints

- **Dependency-free**: only Base Class Library APIs are used, and a test proves that the library
  references no assemblies beyond the framework.
- **Determinism**: all output has LF line endings, no ANSI sequences, and is byte-identical on every
  machine; comparisons of names are ordinal or ordinal-ignore-case, never culture-sensitive.
- **Thread safety**: every public member of the catalog and result types is safe for concurrent use;
  caller callbacks run on the caller's thread.
- **Failure model**: card defects throw `HelpCatalogException` carrying every problem; bad arguments
  throw `ArgumentException` or `ArgumentNullException`; the library never throws
  `InvalidOperationException` directly.
- **Several sources**: a catalog composes any number of sources in registration order, flat or mounted;
  a source can import only sources that were added before it. The command-line helper and the agent tool serve a
  catalog as a whole; per-source agent tools are not part of the current system.
- **Deferred catalog**: a tool creates the help helper without a catalog; the catalog factory is called only after the
  help verb was recognized, never for another command, for the footer, or for a usage error.
- **Compliance**: All functionality must be traceable to requirements.
- **Quality**: Zero warnings, complete documentation of every member, and tests for every requirement.

### Platform Support

The library targets the following frameworks, enabling broad compatibility across supported .NET
runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `netstandard2.0` | .NET Standard 2.0 (implemented by .NET Framework 4.8.1 and later) |
| `net8.0` | .NET 8 LTS |
| `net9.0` | .NET 9 |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on the following operating systems:

- **Windows** — primary developer and CI platform
- **Linux** — CI/CD and containerized environments
- **macOS** — developer workstations using Apple platforms

Portability is achieved by restricting the implementation exclusively to Base Class Library (BCL)
APIs available across all target frameworks. No platform-specific native interop or OS-specific
APIs are used. The package has no dependencies on any target: where .NET Standard 2.0 lacks an API, the
netstandard2.0 build uses source-only polyfills compiled into the assembly (the Polyfill package, a build-only
reference) or an internal equivalent selected with `#if NET`: a JSON writer and reader in place of
`System.Text.Json`, cached regular expressions in place of the source generator, and a set in place of the frozen
and read-only sets. Only the three callbacks that hand the caller a `System.Text.Json` writer
(`HelpRenderOptions.JsonEnvelope`, `HelpCliOptions.JsonEnvelope`, and `HelpCliOptions.JsonError`) are absent from the
netstandard2.0 build.

### Integration Patterns

- **NuGet Packaging**: Standard .NET library packaging; the package also carries the MSBuild files
  that embed help cards in referencing projects
- **CI/CD Integration**: Automated build, test, and quality validation
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
