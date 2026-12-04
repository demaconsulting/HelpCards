### SearchIndex Design

![Catalog Structure](CatalogView.svg)

#### Purpose

`SearchIndex` ranks the cards of a catalog for a query and finds the names that are closest to a word that was not
found. It holds the whole scoring and suggestion rules in one place, so that the command-line helper, the agent tool,
and adopters get the same ranking.

#### Data Model

The class is internal and partial: `SearchIndex.cs` holds the index and the scoring, `SearchIndex.Stemming.cs` holds
the English stop words and stemming rules, and `SearchIndex.Suggest.cs` holds the suggestions. An index belongs to one
`CatalogData` and is built on first use by a thread-safe `Lazy` of the data. It holds, for each card, the tokens of
eight fields (aliases, local id, example names, title, tags, summary, headings, body), each as a sorted array without
repeats, the lower-case global id, local id, name, and aliases for the whole-query bonus, and the depth of the local
id. It never changes after it is built, so any number of threads and views can use it. A view does not own an index;
it passes the cards it shows.

| Field | Exact weight | Prefix weight |
| --- | --- | --- |
| alias | 40 | 20 |
| id (local id, without a mount prefix) | 40 | 20 |
| example | 25 | 12 |
| title | 30 | 15 |
| tag | 20 | none |
| summary | 10 | 5 |
| heading (ATX headings of the body) | 8 | 4 |
| body (other body text and example descriptions) | 4 | 2 |

The exact weight of each of the six metadata fields is above the heading and body weights, and the bonus for all
words is the same for every card, so a card that has a whole word in its title, aliases, tags, or summary outranks a
card that only has it in its text.

**Performance.** The text of a card is tokenized once, when the index is built; a search looks each query token up in
each field with one binary search (an exact hit, or else the next token, which is the only one that can start with
the query token). A search costs about the number of cards times the number of query tokens times eight lookups, so a
catalog of a few hundred cards with long bodies answers without scanning any text again. The cost is a design property,
not a tested one: the tests prove that a catalog of two hundred cards finds each card, not how fast.

#### Key Methods

- **`Build(data)`** reads the cards of the data into tokens. Tokens are runs of letters and digits in lower case with
  the invariant culture. The body is read as written with the text of its links (not the titles of linked cards); a
  line is a heading when it is an ATX heading outside a fenced code block, the fence lines are skipped, and code inside
  a fence is body text, because readers search for the names in code. The descriptions of the examples are body text.
- **`Stem(word)`** applies, when the culture of the catalog is neutral or English, the same light rules to the cards
  and to the query: a word with a character other than `a` to `z` (such as `md013`) is kept; otherwise a plural ending
  is removed (`ies` to `y` from five letters, `es` after `ss`, `x`, `ch`, or `sh`, or a final `s` that does
  not follow `s`, from four letters), then `ing` or `ed` (not `eed`) leaving at least three letters, or `ion` after `s`
  or `t` leaving at least four, then a final double consonant other than `l`, `s`, or `z` is made single when three
  letters remain, then a final `e` of a word of five letters or more is dropped. A stem need not be a word; it only has
  to be the same for the forms of one word (`suppressed`, `suppressing`, `suppression` give `suppress`; `mappings`,
  `mapped`, `map` give `map`). Words of three letters or fewer never change.
- **`Search(cards, query)`** tokenizes the query; for a neutral or English catalog it drops the stop words (`a`, `an`,
  `and`, `are`, `as`, `at`, `be`, `by`, `can`, `do`, `does`, `for`, `from`, `how`, `i`, `in`, `is`, `it`, `my`, `of`,
  `on`, `or`, `the`, `to`, `what`, `when`, `where`, `which`, `with`) unless nothing else is left, stems the rest, drops
  repeated tokens, and scores each given card. For each query token the best field counts: the exact weight when a
  field has the token, else the prefix weight when the token has at least three letters and a field token starts with
  it. Every metadata field that matched is reported, and the heading or the body only for a token whose best field it
  is, in the fixed order alias, id, example, title, tag, summary, heading, body. The sum is raised by 50 when every
  token matched and by 100 when the query, lower case with runs of spaces and slashes read as one slash, equals the
  global id, local id, name, or an alias of the card. Cards with a score of zero are left out. The order is score
  descending, depth ascending, global id ordinal. A result is weak (`IsWeak`) when a token matched nothing in the
  card, or when every token that matched had the heading or the body as its best field.
- **`Suggest(word, candidates, maxCount)`** compares the lower-cased word with each distinct candidate by Levenshtein
  distance and accepts a distance up to the larger of two and a third of the length of the word. A candidate whose
  length differs by more than that is skipped without computing, and the computation stops early once a whole row is
  over the limit, so a long hostile word costs little. The order is distance, then ordinal.

#### Error Handling

Null arguments throw `ArgumentNullException`; a count below one throws `ArgumentOutOfRangeException`. A query without a
word gives an empty list.

#### Dependencies

`CatalogData` and `CardNode` (with the resolved body parts and the examples); `HelpSearchResult` for the results.

#### Callers

`HelpCatalog.Search` and `HelpCatalog.Suggest`, and `PathResolver` for the suggestion of a failed path.
