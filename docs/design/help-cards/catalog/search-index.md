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
it passes the cards it shows. The document frequency of a query token, the number of cards of the data (all of them,
also those a view hides) with a field that the token matches by the scoring rule, is counted for each search from the
index and is not stored, so no state is shared between searches.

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

The exact weight of each of the six metadata fields is above the heading and body weights, and the coverage bonus
depends only on how many words matched, not where, so a card that has a whole word in its title, aliases, tags, or
summary outranks a card that only has it in its text.

**Performance.** The text of a card is tokenized once, when the index is built; a search looks each query token up in
each field with one binary search (an exact hit, or else the next token, which is the only one that can start with
the query token). A search costs about the number of cards times the number of query tokens times eight lookups, twice:
once over every card of the data for the document frequencies of the tokens, and once over the given cards for the
scores. A catalog of a few hundred cards with long bodies therefore answers without scanning any text again. The cost
is a design property, not a tested one: the tests prove that a catalog of two hundred cards finds each card, not how
fast.

#### Key Methods

- **`Build(data)`** reads the cards of the data into tokens. The text is first normalized to Unicode form KC (NFKC), so
  a letter with a combining accent equals the precomposed letter and full-width forms and ligatures equal the plain
  characters; form KC rather than form C is used because a search must not depend on how a character was encoded or
  typed, and only the index and the query are normalized, never the shown text. Tokens are runs of letters and digits,
  read by Unicode scalar value (a letter outside the Basic Multilingual Plane is one letter), with a combining mark
  inside a word kept in it, lower-cased by the invariant culture (a simple case mapping that is the same everywhere).
  ASCII text skips normalization, and text that cannot be normalized is read as written. .NET Standard 2.0 has no
  `Rune`, so its build reads the scalar values with `char.IsSurrogatePair`, `char.ConvertToUtf32`, and the Unicode
  category of the pair or character, reads a lone surrogate as the replacement character (a word break, as
  `EnumerateRunes` does), and lower-cases a pair as a string by the invariant culture; the tokens are the same as on
  .NET 8 and later for every character that the Unicode data of the running framework assigns. The ids, names, and
  aliases for the whole-query bonus and the whole query are normalized the same way. The body is read as written with
  the text of its links (not the titles of linked cards); a line is a heading when it is an ATX heading outside a fenced
  code block, the fence lines are skipped, and code inside a fence is body text, because readers search for the names in
  code. The descriptions of the examples are body text.
- **`Stem(word)`** applies, when the culture of the catalog is neutral or English, the same light rules to the cards and
  to the query: a word with a character other than `a` to `z` (such as `md013`) is kept; otherwise a plural ending is
  removed, conservatively so that the singular and the plural meet and no unrelated words do: `ies` to `y` from five
  letters (`libraries`), `ses` after `y` to `sis` (`analyses` to `analysis`), `es` after `ss`, `us`, `x`, `ch`, or `sh`
  when at least three letters remain (`classes`, `buses`, `statuses`, `boxes`, `matches`), or else a final `s` from five
  letters unless it follows `s`, `u`, or `i` (`rules`, but not `class`, `status`, `basis`, or the four-letter `news`,
  which must not find `new`); a missed plural still finds its singular as a prefix. Then `ing` or `ed` (not `eed`)
  leaving at least three letters, or `ion` after `s` or `t` leaving at least four, then a final double consonant other
  than `l`, `s`, or `z` is made single when three letters remain, then a final `e` of a word of five letters or more is
  dropped. A stem need not be a word; it only has to be the same for the forms of one word (`suppressed`, `suppressing`,
  `suppression` give `suppress`; `mappings`, `mapped`, `map` give `map`). Words of three letters or fewer never change.
- **`Search(cards, query)`** tokenizes the query; for a neutral or English catalog it drops the stop words unless
  nothing else is left, stems the rest, drops repeated tokens, and scores each given card. The tokens left are the
  significant words of the query. The stop words are the articles, pronouns, auxiliary verbs, question words, and
  connectives that join the topic words of a question: `a`, `about`, `an`, `and`, `are`, `as`, `at`, `be`, `between`,
  `but`, `by`, `can`, `do`, `does`, `for`, `from`, `how`, `i`, `in`, `into`, `is`, `it`, `its`, `me`, `my`, `of`, `on`,
  `or`, `should`, `so`, `than`, `that`, `the`, `their`, `them`, `then`, `there`, `these`, `they`, `this`, `those`, `to`,
  `was`, `we`, `were`, `what`, `when`, `where`, `which`, `why`, `will`, `with`, `would`, `you`, `your`. Words that carry
  meaning in help text are deliberately not stop words: `not` (as in "not found"), `use`, `make`, `get`, `need`,
  `all`, `any`, and the number words. Each token is then weighed: a token is **common** when its document frequency
  `df` is at least five and `2 * df > N`, where `N` is the number of cards of the data; a common token weighs 1 and
  any other (a **discriminating** token) weighs 4, except that when every token is common none is treated as common.
  For each query token the best field counts: the exact weight when a field has the token, else the prefix weight when
  the token has at least three letters and a field token starts with it, multiplied by the weight of the token and
  divided by 4, rounded down. Every metadata field that matched is reported, and the heading or the body only for a
  token whose best field it is, in the fixed order alias, id, example, title, tag, summary, heading, body. The sum is
  raised by the coverage bonus, `50 * matched weight / total weight` in integer arithmetic (rounded down), and by 100
  when the query, lower case with runs of spaces and slashes read as one slash, equals the global id, local id, name,
  or an alias of the card. Without a common token every weight is 4, so the score is the sum of the field scores plus
  `50 * matched / tokens`, exactly the rule before common words. The sums and the bonuses are computed in 64-bit
  integers by `CombineScore`, an internal seam that the tests reach with synthetic weights, and a score above
  `int.MaxValue` is saturated at that value, so no query, however long, can wrap a score negative and reorder the
  results; for every ordinary query the arithmetic, and so every score, is unchanged. Cards with a score of zero are
  left out. A result is weak (`IsWeak`) when no discriminating token matched any metadata field (alias, id, example,
  title, tag, summary), so that the card was found only through its headings, its body, or common words; a card that
  matched only some tokens is not weak when a discriminating one matched its metadata. A metadata match is tracked
  apart from the best score, so a prefix of a summary word keeps a card strong even when an exact heading word scored
  more for the same token. The order is score descending, depth ascending, global id ordinal; `IsWeak` is a label and
  never changes the order. After ordering, `DemoteAfterFirstWeak` marks every result below the first weak one weak too,
  so the results that are not weak are always the run at the top of the list.

  **Why this ranking.** An earlier rule added a bonus of 50 only when every token matched and marked a card weak when
  any token was missing. A connective such as `between` in `arrow between boxes` was a token that the card about arrows
  lacks, so that card lost the bonus and was marked weak, while long cards that happened to contain all three words in
  their body collected it and ranked first. Three changes fix that with the fewest rules: connectives are stop words;
  the bonus is proportional to the share of the significant words that matched, so a card that names most of a question
  keeps most of the bonus; and weak means "found only through headings or body", so a card about the query is strong
  even when it lacks a word. For a one-word query the coverage bonus is 50 exactly as before, so single-word scores,
  stemming, plural, and normalization behavior are unchanged. The arithmetic is 64-bit integer, saturated at
  `int.MaxValue`, and every tie is broken by depth and ordinal id, so the order is deterministic and the same on every
  target, including .NET Standard 2.0. Alternatives that were measured on the help of three adopting tools and
  rejected: stop words alone left questions such as `camera angle for 3d model` weak, and an extra term for the share
  of metadata matches added constants without improving any target query.

  **Why the weak flag does not order the results.** A first version listed the strong results before the weak ones. With
  the combined help of the CanvasNet viewer and tool (119 cards), `render turbulence` then put the nine cards with
  `Render` in their title (30 + 25 = 55) before the one card that names both words in its body (4 + 4 + 50 = 58), and
  the default limit of eight results dropped that card, so neither a reader nor an agent saw it. The score already ranks
  metadata above body for each word and more words of the query above fewer, so the score alone orders the results, the
  flag only labels them, and the text renderers group under `Possibly related:` only the weak results that rank after
  the last strong one, so the printed order is the rank order. Coverage weights of 100 and of the square of the share,
  an extra 25 when every word matched, and half the weight below a majority of the words were measured on the same three
  catalogs and rejected: each moved `transparent background png`, `junit test name with namespace`, or
  `user drew circles on the picture` below its previous place. The margin is known and small: a card with both words of
  a two-word query in its body (at least 58) always outranks a card with one of them in its title, tag, summary, or an
  example name (at most 55), but not a card whose id or alias is one of the words (40 + 25 = 65); such a card is named
  by that word, so it is a fair lead, and the full match still outranks every card that matched only title or summary.

  **Why a result below a weak one is weak.** With the label alone, the 0.1.0-beta.8 trials printed weak cards inside the
  strong list: ReqStream's `find tests not linked to any requirement` showed three weak cards above `troubleshooting`
  (47, strong only through the generic word `find`), and CanvasPilot's `draw an arrow between two boxes` showed the weak
  `svg/style` (73) second, above three strong cards. A card that a weak card outranks matched the query worse than a
  card found only in its text, so presenting it as an answer under a lead misleads. Demoting every result below the
  first weak one keeps the rank order, splits every list cleanly into the strong answers and the possibly related leads,
  keeps the JSON `weak` key equal to the text grouping, and needs no constant. Measured on every search query of the
  three trial capture folders (33 queries), no card moved and no score changed; 8 queries that showed a strong card
  below a weak one in the top eight now show none, and every expected card that was strong and above every weak card
  stays strong. Alternatives considered and rejected: listing the strong results first (rejected above: it drops the
  best card of `render turbulence`); demoting a result whose score is under a share of the top strong score (a share of
  a half made `vega-lite/style` weak for `how do I make my chart colors look good`, at 74 of 149, and no share separated
  the two trial complaints from the targets); and requiring a share of the score from metadata matches (the coverage
  bonus is most of the score of a one-word match in a summary, so a correct strong match fell below any useful share). A
  weak label now depends on the cards a view shows, because a hidden weak card no longer ranks above the others; the
  scores and the order still do not.

  **Why common words count a quarter.** In the help of the three adopting tools the main noun of each tool is on
  nearly every card: `requirement` and `file` on 22 of the 22 ReqStream cards, `render` on 72 of the 119 CanvasNet
  cards, `draw` on 113 of the 120 CanvasPilot cards. Counted in full, such a word in an id outranked the summary that
  answers the question (`split requirements across multiple files` put `includes/hierarchy` sixth, behind
  `requirements-file/*` at 120 against 100), and it made every result strong, so the weak label said nothing. With the
  quarter weight in the field score and in the coverage bonus, `includes/hierarchy` scores 64 against 51, and only a
  discriminating word in the metadata makes a result strong. The rule is two integer thresholds, so it is stated
  exactly and is the same on every target: at least five cards keeps small catalogs (where one card is a fifth of the
  data) free of common words, and more than half names the words that most cards share. Variants measured on the same
  three catalogs and rejected: a share of a third made `chart colors look good` fall from fourth to eighteenth and weak;
  a share of three fifths left `render` uncommon in CanvasPilot; an extra bonus of 25 or 50 for the weighted share of
  metadata matches moved `put a label on the arrow` and `transparent background png` down; a coverage weight of 100
  moved `transparent background png` to nineteenth; and an inverse document frequency with logarithms would need
  floating point, which is harder to state and to keep the same on every target. One target became weak but rose:
  `font size of node labels` finds `mermaid/style` fifth instead of seventh, because its summary has only the common
  word `size`. The fallback for a query of common words only keeps one-word queries, and every query without a common
  word, exactly as before.
- **`Suggest(word, candidates, maxCount)`** compares the lower-cased word with each distinct candidate by Levenshtein
  distance and accepts a distance up to the larger of two and a third of the length of the word. A candidate whose
  length differs by more than that is skipped without computing, and the computation stops early once a whole row is
  over the limit, so a long hostile word costs little. A candidate is also a prefix match when the word is the start
  of one of its slash-separated segments and shorter than it (`deliver` for `app/deliverables`, `vega` for
  `vega-lite`), or, for a word of several segments, when each segment of the word starts the segment of a candidate
  of as many segments at the same place (`mermaid/seq` for `mermaid/sequence`). The prefix matches count only when the
  word completes to at most three different segments (`PrefixCompletionLimit`, the default number of suggestions); a
  prefix that completes to more says nothing about which one was meant. The rank is exact match, then prefix match,
  then accepted distance (`Tier`), then distance, then, among the prefix matches, the number of segments, then ordinal.
- **`SuggestCards(cards, segment, path, levelParentId, maxCount)`** ranks whole cards for a path that failed, for the
  path resolver. Each given card (the visible candidates the resolver chose, except the parent of the level that failed)
  is compared by its name and aliases with the failing segment and by its global and local ids with the path typed up to
  that segment, each key with the acceptance rule of `Suggest` for the compared text; the card's distance is its
  smallest accepted key distance. A card is a prefix match when the failing segment starts its name or an alias, or
  when the typed path has as many segments as its global or local id and starts each of them (`IdCompletion`), so
  `vega` finds the root `vega-lite` and not `vega-lite/data`; the prefix matches count under the same limit of three
  different completions. The order is the rank (exact, prefix, distance), then distance, then the cards of the level
  that failed, then global depth, then global id in ordinal order, so an exact name or alias of a card anywhere wins and
  ties are deterministic.

  **Why a prefix ranks ahead of a typo.** The 0.1.0-beta.8 trials typed the start of a name far more often than a
  misspelling: `mermaid/seq` suggested `mermaid/er` and `mermaid/pie` (two and three changes away) and not
  `mermaid/sequence`; `mermaid flow` suggested `class`; `svg arr` fell back to the valid prefix `svg`; and `deliver` and
  `vega` found nothing, because `deliverables` and `vega-lite` are five changes away. Edit distance alone favors short
  names, so a prefix rank is added before it rather than a larger accepted distance, which would have suggested more
  unrelated short names. The typos keep their place after the prefix matches, so the misspelled names of the trial
  captures (an alias without a letter, a root without its last letter, and `mermaid giant`) suggest what they did
  before.

#### Error Handling

Null arguments throw `ArgumentNullException`; a count below one throws `ArgumentOutOfRangeException`. A query without a
word gives an empty list.

#### Dependencies

`CatalogData` and `CardNode` (with the resolved body parts and the examples); `HelpSearchResult` for the results.

#### Callers

`HelpCatalog.Search` and `HelpCatalog.Suggest`, and `PathResolver` for the suggestions of a failed path.
