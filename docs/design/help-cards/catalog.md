## Catalog Subsystem Design

![Catalog Structure](CatalogView.svg)

### Overview

The Catalog subsystem holds what composition produced and gives it to callers: the immutable model of cards,
examples, links, and results, the frozen data that a catalog and all of its views share, filtered views, path and
example lookup, and the problem model with the exception that carries it. The public face is `HelpCatalog`.

The subsystem contains these units:

- **HelpCatalog** (public) creates a catalog from a configuration callback, exposes the cards, roots, sources, tags,
  and diagnostics, looks up cards and examples, and makes views. The type is partial so that the Presentation
  subsystem adds the `Render` members next to it.
- **HelpCard** (public) is one card as a view shows it. With it go the public supporting types `HelpExample`,
  `HelpExampleReference`, `HelpLink`, `HelpSourceInfo`, `HelpPathResolution`, and `HelpSearchResult`, and the
  internal `BodyPiece`.
- **HelpProblem** (public) is the problem value; with it go `HelpSeverity`, `HelpCatalogException`, and the internal
  `RuleIds`.
- **CatalogData** (internal) is the frozen data. The internal `CardNode`, `ResolvedPart`, and `ResolvedLink` are its
  supporting types.
- **CatalogScope** (internal) is the set of cards a view shows and the tree they form when hidden cards are lifted out.
  The name differs from the SysML2 view `CatalogView` on purpose.
- **PathResolver** (internal) resolves a path of names and aliases; `PathMatch` is its result.
- **ExampleResolver** (internal) finds examples by name.
- **SearchIndex** (internal) ranks the visible cards for a query and finds the names closest to a word that was not
  found. With it goes the public `HelpSearchOptions`.

### Interfaces

| Interface | Direction | Purpose |
| --- | --- | --- |
| `HelpCatalog.Create(configure)` | Inbound (adopters) | Create a catalog; throws `HelpCatalogException` |
| `Cards`, `Roots`, `Sources`, `Diagnostics`, `TagNames` | Inbound | Read the catalog |
| `Find`, `Resolve`, `GetChildren`, `GetSeeAlso` | Inbound | Look up cards |
| `FindExamples`, `FindExample` | Inbound | Look up examples |
| `Search`, `Suggest` | Inbound | Rank cards for a query, and suggest names close to a word |
| `Filter`, `FilterSource` (experimental), `Where`, `Without` | Inbound | Make views |
| `Render*`, `FormatBody` | Inbound | Render the view (bodies in the Presentation subsystem) |
| `HelpCatalogBuilder.Compose()` | Outbound (Composition) | Obtain the frozen data |
| `HelpCard.BodyPieces`, `HelpCatalog.Scope` | Inbound (Presentation) | Render cards in several styles |

The Catalog subsystem and the Composition subsystem depend on each other in one direction per use: the catalog calls the
builder to create its data, and the builder fills the data types of the catalog. The search index is the one place where
the ranking and the suggestion rules live; `HelpCatalog`, `PathResolver`, the command-line helper, and the agent tool
all use it.

### Design

**Frozen data and views.** Composition creates one `CatalogData` with a `CardNode` per card in depth-first order. A
catalog is a `CatalogData` seen through a `CatalogScope`. The scope of a new catalog shows everything; a view restricts
the scope of its parent by intersection, so views of views compose. Everything a scope needs is computed when the scope
is created, so views are immutable and cheap to share between threads.

**Hiding.** A hidden card does not hide its children: each visible descendant is lifted to its nearest visible
ancestor, or to the roots, and keeps its order. `Find` and `Resolve` walk the real tree through hidden cards but return
nothing for a hidden target, and report it like an unknown segment. See-also entries to hidden cards are dropped, a
link to a hidden card is written as its title, a link to a hidden example as `an example`, and an external link to a
hidden or absent target as its display text.

**Cards per view.** Each catalog creates its own `HelpCard` objects, because a card's parent, children, see-also list,
and body depend on the view. The body is computed on first access with a thread-safe `Lazy`; no rendered output of any
other style is cached. The plain-style body is written by `HelpCard` itself; the Presentation subsystem formats the
same `BodyPieces` in other styles.

**Lookup.** A path is split on `/` and white space; the first segment matches a root name or alias, each later
segment a child name or alias, ignoring case, after NFC normalization. Examples are found depth first, a card's own
examples before those of its children.

**Search and suggestions.** The search index is built from the frozen data on first search, with a thread-safe `Lazy`,
and is shared by every view. It indexes the names, the metadata, the headings, and the text of every card, with English
stemming for English and neutral catalogs, and ranks the metadata above the text. A word on at least five cards and on
more than half of the cards of the catalog is common and counts a quarter of its weight, unless every word of the query
is common; a card in whose metadata no other word matched is a weak result, and so is every card that ranks below a weak
result, which labels the results without changing their rank and keeps the strong results the run at the top. A view
only decides which cards the search may return, so it cannot change a ranking (the common words are counted on the whole
catalog), and a hidden card is never found or suggested. A suggestion ranks a name, alias, or id that the typed word
only starts ahead of the misspellings, when the word completes to at most three names. Source and tag restrictions of
the options are applied as views. A path that fails at its first segment suggests the global id of the closest visible
card of the whole view, not only of the level that failed; a path that fails later suggests the closest visible card
below its valid prefix or named exactly by the failing word, else the valid prefix itself. The cards that have a name or
an alias anywhere in the tree can be listed, so that the integration can report a shared bare name as ambiguous.

**Failure model.** Defective sources throw `HelpCatalogException` with every error; argument errors throw
`ArgumentException` or `ArgumentNullException`; unknown tags (only for a closed vocabulary), sources, and ids in a
view are argument errors. Callbacks, such as `Where` predicates, run on the calling thread, are called at once, and
are not kept.

The unit design documents describe each unit in detail; the verification design describes how the subsystem is tested
through the public face and the builder.
