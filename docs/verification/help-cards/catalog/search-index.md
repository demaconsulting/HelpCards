### SearchIndex Verification Design

#### Verification Approach

The index is tested directly in `SearchIndexTests.cs` through the internal index of catalogs created from the embedded
`big` fixture and from small in-memory sources. A golden file pins the ranking of ten queries over the twelve cards,
including the matched fields, the weak flags, and the order of equal scores. No mocks, and no timing: the scale
scenario proves results, not speed.

#### Test Environment

Standard xUnit v3 runner; the embedded fixtures; no sleeps or timers.

#### Acceptance Criteria

All tests in `SearchIndexTests.cs` pass, and the ranking report equals the golden file `ranking.expected.txt` of the
`cli` fixture exactly.

#### Test Scenarios

- **Ranking golden**: ten queries (a word, a plural, two words, an alias, a path, a prefix, a phrase, and one without a
  match) with scores, matched fields, and weak flags.
- **Fields**: one card for each field scores the weight of that field plus the bonuses.
- **Coverage**: a card that matches two of three words gains 33 of the coverage bonus of 50.
- **Prefixes**: a prefix scores less than a word, needs three letters, and is not used for tags.
- **Mounts**: the name of a mount does not make the cards below it match.
- **Body and headings**: a word of the body scores the body weight, a word of a heading the heading weight, a number
  sign in fenced code is body text, an example description is body text, and a word in a title or an alias ranks
  above the same word repeated in a body.
- **Stemming**: plurals for neutral and English catalogs, none for German, none for short words; inflected forms
  (`suppressed`, `suppressing`, `suppression`, `suppresses`, `mappings`, `mapped`, `libraries`, `matches`,
  `configured`, a capitalized word, and `MD013`) match their stem; double `s` is kept; a German word is compared as
  written; singulars and plurals (`bus`/`buses`, `status`/`statuses`, `class`/`classes`, `analysis`/`analyses`,
  `release`/`releases`, `box`/`boxes`, `policy`/`policies`, `rule`/`rules`) find each other both ways; `news`
  does not find `new`, and `basis` and `bonus` keep their final `s`.
- **Unicode**: a decomposed accented word is found by the precomposed one, full-width letters and digits by ASCII, and a
  letter outside the Basic Multilingual Plane by its other case.
- **Stop words**: a question keeps only its content words; a query of stop words only is searched as written;
  `arrow between boxes` ranks the card named by `arrow` first and strong above a card that has all three words only in
  its body.
- **Weak**: a body-only match is weak; a card whose metadata matches some of the words (`camera angle for 3d model`
  without `angle`) is not; a title match is not, and its body is not reported; a summary prefix below an exact heading
  word is not weak.
- **Score order and demotion**: a weak card that scores 62 is listed before a card whose title matched (46), which is
  then weak too; with twelve more cards so that `render` is not common, a card with both words of
  `render turbulence` in its body (58, weak) is listed before nine cards with `Render` in their title (55), which are
  weak because they rank below it; a card whose title matched (88) above the first weak card stays strong while the
  title card below that weak card is weak (`SearchIndex_Search_StrongResultsAboveFirstWeak_StayStrong`).
- **Common words**: with `render` on ten of ten cards, `render turbulence` scores the body card 55 and each title card
  17 (`title` still reported) and every result is weak (`SearchIndex_Search_WordOnMostCards_DoesNotMakeAResultStrong`,
  `SearchIndex_Search_CommonWord_CountsAQuarterOfItsWeight`); `render` alone keeps full weights
  (`SearchIndex_Search_QueryOfCommonWordsOnly_KeepsFullWeights`); in a view of the title card alone, four cards have no
  common word and five cards do (`SearchIndex_Search_SmallCatalog_HasNoCommonWords`); a view of two of the ten cards
  gives the same scores (`SearchIndex_Search_CommonWordsAcrossViews_AreCountedOnTheWholeCatalog`).
- **Coverage of rare words**: in ten requirement-tool cards that all carry `requirement` and `file`,
  `split requirements across multiple files` ranks `includes/hierarchy` (64, summary) above
  `requirements-file/sections` (51, id) (`SearchIndex_Search_CoverageOfRareWords_OutranksIdMatchOfCommonWords`).
- **Earlier wins**: questions shaped like `orphaned requirements` and `child requirement not found` keep the named
  card first and strong.
- **Scale**: two hundred cards with a paragraph each find every card first by its own body word.
- **Normalization**: repeated words, case, punctuation, and an empty query; null arguments throw.
- **Order**: equal scores are ordered by depth and then by id.
- **Score range** (`SearchIndex_CombineScore_HugeMatchedWeight_KeepsTheShareOfTheCoverageBonus`,
  `SearchIndex_CombineScore_SumBeyondTheIntRange_SaturatesAtMaxValue`, through the internal seam `CombineScore`): a
  matched weight of 100 million of 100 million earns the full coverage bonus of 50 and 200 million of 300 million earns
  33, without wrapping; a sum beyond `int.MaxValue` saturates at it, and a sum 200 below it gains both bonuses in full.
- **Suggestions**: distance, order, the count limit, case, the third of the length for long words, and the arguments;
  `seq` ranks `sequence` and `mermaid/sequence` ahead of `er`, two changes away
  (`SearchIndex_Suggest_UniquePrefix_RanksAheadOfTypos`); `deliver` finds `app/deliverables` by its last segment,
  `VEGA` finds `vega-lite` and `vega-lite/data` by their first, and `diag/seq` finds `diagram/sequence` segment by
  segment (`SearchIndex_Suggest_PrefixOfAnySegment_FindsTheCandidate`); `con`, which starts four far names, suggests
  none of them, while it suggests all three of a list of three
  (`SearchIndex_Suggest_AmbiguousPrefix_CountsOnlyByDistance`).
- **Same on every target**: a ligature, mathematical letters, digits of another script, a combining tilde, and a lone
  surrogate give the same results and scores on .NET 8 and later and on .NET Framework 4.8.1, which runs the
  netstandard2.0 build and its scalar reading without `Rune`.
