### PathResolver Design

![Catalog Structure](CatalogView.svg)

#### Purpose

`PathResolver` turns a path such as `requirements tags` into a card, and says where and why a path fails. It is the one
place where the rules of path lookup live: segments, names, aliases, case, and hidden cards.

#### Data Model

The class is static and stateless. Its result `PathMatch` is a record with the card (or null), the global id of the
parent whose children were searched, the segment that matched nothing, the visible names of the level that failed, the
global id of the suggested card, (for callers that want more than one) the global ids of the suggested cards, best
first, and the remainder: the segments after the parent, from the failing one to the end.

#### Key Methods

- **`Resolve(scope, path)`** splits the path on `/` and white space, drops empty segments, and walks the real tree: the
  first segment is matched against the names and aliases of the roots, each later one against those of the children of
  the card found so far, with `OrdinalIgnoreCase` after NFC normalization of the segment (text that is not valid Unicode
  is used as it is). The walk goes through hidden cards. A segment that matches nothing, or a final card that is hidden,
  fails with the parent, the segment, and the names of the visible cards at that level. A hidden card is never named in
  the outcome: when the failing parent is hidden, the parent is its nearest visible ancestor (null when there is
  none), and the names are those of the visible children of the hidden card, because the walk follows the real tree.
  The suggestion is the global id of the closest visible candidate, ranked by `SearchIndex.SuggestCards` from the
  failing segment (compared with names and aliases), the path typed up to it (compared with global and local ids), and
  the parent of the level that failed (whose children win ties and which is itself left out); a candidate whose name,
  alias, or id the typed words only start (`mermaid flow` for `mermaid/flowchart`, `svg arr` for `svg/arrows`)
  ranks ahead of the misspellings, so it is suggested instead of a short name a few changes away or the valid
  prefix. When the first segment
  failed, the candidates are every visible card of the view, because a reader often types a name or an alias at the
  wrong level, such as `trace-matrix` for `reports/matrix`. When a later segment failed, the prefix before it was valid,
  so the candidates are the visible descendants of the parent (found through the chain of parent ids, which holds for
  mounted sources too) and the visible cards whose name or alias equals the failing segment exactly (a name at the
  wrong level, such as `mermaid arrows` for `svg/arrows`). When none of them is close, the suggestion is the parent
  itself, the longest valid prefix (or its nearest visible ancestor), and the remainder holds the words after it, so a
  caller can say which word to leave out. Comparing the whole typed path with every id let a cousin win: in CanvasNet,
  the path of the settings of one Mermaid chart type followed by the extra word `more` suggested the settings of
  another chart type, whose id is nine changes from the 27 typed characters, the most a third of them accepts. A
  suggestion is a global id so that it is always a path that resolves.
  An empty path names nothing, lists the roots, and has no suggestion.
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
