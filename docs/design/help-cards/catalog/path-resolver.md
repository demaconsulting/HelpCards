### PathResolver Design

![Catalog Structure](CatalogView.svg)

#### Purpose

`PathResolver` turns a path such as `requirements tags` into a card, and says where and why a path fails. It is the one
place where the rules of path lookup live: segments, names, aliases, case, and hidden cards.

#### Data Model

The class is static and stateless. Its result `PathMatch` is a record with the card (or null), the global id of the
parent whose children were searched, the segment that matched nothing, the visible names of the level that failed, the
global id of the closest visible card of the whole view, and (for callers that want more than one) the global ids of
the closest cards, best first.

#### Key Methods

- **`Resolve(scope, path)`** splits the path on `/` and white space, drops empty segments, and walks the real tree: the
  first segment is matched against the names and aliases of the roots, each later one against those of the children of
  the card found so far, with `OrdinalIgnoreCase` after NFC normalization of the segment (text that is not valid Unicode
  is used as it is). The walk goes through hidden cards. A segment that matches nothing, or a final card that is hidden,
  fails with the parent, the segment, and the names of the visible cards at that level. A hidden card is never named in
  the outcome: when the failing parent is hidden, the parent is its nearest visible ancestor (null when there is
  none), and the names are those of the visible children of the hidden card, because the walk follows the real tree.
  The suggestion is the global id of the closest visible card of the whole view, ranked by
  `SearchIndex.SuggestCards` from the failing segment (compared with names and aliases), the path typed up to it
  (compared with global and local ids), and the parent of the level that failed (whose children win ties and which is
  itself left out). It is catalog-wide because a reader often types a name or an alias at the wrong level, such as
  `trace-matrix` for `reports/matrix`, and it is a global id so that it is always a path that resolves. An empty path
  names nothing, lists the roots, and has no suggestion.
- **`Find(scope, path)`** returns only the card of `Resolve`, without ranking suggestions.
- **`Suggest(scope, path, maxCount)`** returns up to `maxCount` suggested global ids for a path that fails, for the
  knowledge tool.
- **`FindByName(scope, name)`** returns the visible cards anywhere in the tree whose name or alias equals the word
  (NFC, ignoring case), by global depth and then by global id, so that a caller can tell a bare name that several cards
  share (ambiguous) from a name that no card has (not found).

#### Error Handling

Null arguments throw `ArgumentNullException`. A path that names nothing is a normal result, not an error.

#### Dependencies

`CatalogScope`, `CatalogData`, `CardNode`, and `SearchIndex` for the suggestions.

#### Callers

`HelpCatalog.Find`, `HelpCatalog.Resolve`, `HelpCatalog.FindByName`, and `HelpCatalog.SuggestIds`, and
`ExampleResolver` for the card forms of an example search.
