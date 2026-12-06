### TextRenderer Design

![Presentation Structure](PresentationView.svg)

#### Purpose

`TextRenderer` writes every text and Markdown document: a card, the index, the examples of a card, one example,
search results, and a list of cards. Markdown is the same layout as text without wrapping and with bold labels.

#### Data Model

The class is static, stateless, and partial: `TextRenderer.cs` holds the card document and the shared helpers,
`TextRenderer.Examples.cs` holds the example documents and the fence, and `TextRenderer.Lists.cs` holds the index, the
card list, and the search results. The document being written is a `StringBuilder` in which every line ends with a line
feed; the last line feed is removed when the document is finished.

#### Key Methods

- **`RenderCard`** writes `# {Title}`, the wrapped summary, the aliases and tags lines (each left out when the options
  turn it off), the body with its links formatted, and the sections `## Subtopics` (the children), `## Examples`, and
  `## See also` (the related cards that are not also children), each only when it has entries. Examples are one bullet
  each, `- name: description` or `- name (file): description`, without the kind, or `### name [kind] file` sections
  with the description and the fenced content when the options ask for it; the kind stays there because only a library
  caller or an agent asks for content inside the card, and the kind tells it whether to run or save the content. With
  the command style, the hint sentence follows the examples, wrapped without a hanging indent. When
  the effective wrapping width of the context is greater than zero (text only; Markdown has width 0), the formatted body
  is passed to `BodyReflower.Reflow` at that width, so the body and the generated lines share one width; otherwise the
  body is copied as the link formatter writes it.
- **Expected results.** After the fence of a command example, in `RenderExamples` and in the example sections of
  `RenderCard`, `AppendExpectedResult` writes `Expected exit code: N` when the exit code is not 0 and one line
  `Expected output contains: fragment` per fragment, from `HelpStrings`, wrapped like other generated lines. An example
  that states no result gets nothing, so existing documents do not change.
- **`RenderExamples`** writes `# {Title}: examples`, each own example in full under `## name` or `## name (file)`, the
  hint for printing one alone for commands, and `## Subtopics with examples` with a bullet and the example names for
  each descendant that has examples; the content of those examples is not printed.
- **`RenderExample`** returns exactly the content of the example; the expected result is never part of it.
- **Hints** (command style only) are written as generated text, one line each: `PrintExamplesHint` names the command
  of the card with the suffix `--examples` and `PrintOneExampleHint` with `--example <name>`; a card shows both, an
  examples document the second. The command and its options at the end of a hint are one word for the wrapper, so it
  moves to the next line as a whole when it does not fit after the label and is never split, and a reader can copy it
  from one line.
- **Parameters**: every method takes a non-null `RenderContext` and the non-null card, list, or text it renders;
  each returns the finished document.
- **`RenderIndex`**, **`RenderCardList`**, and **`RenderSearch`** write two columns: the label (indented two spaces per
  level in the index), padded to the widest label, two spaces, and the summary wrapped at the hanging indent. When the
  wrapping width leaves fewer than 20 columns for the summaries (or fewer than half of the width, below a width of 40),
  the whole list is stacked instead: each label on its own line and its summary below it, four spaces deeper than the
  label and wrapped at the width, so a long label never squeezes a summary to one word per line. Markdown (width 0)
  always has two columns. An empty list writes one sentence. `RenderSearch` lists the results in the order given, which
  is the rank order of the search, and puts only the weak results that come after the last result that is not weak after
  a blank line under `Possibly related:` (bold in Markdown); a weak result that outranks a strong one stays in its place
  in the main list (the search never gives such a list, because it marks every result below a weak one weak, but a
  caller may pass results in another order). It decides the label column and whether to stack from the labels of both
  parts, so the summaries line up; a list of weak results only is that group alone, under
  `No strong matches; possibly related:`, so that it does not read as leads that follow answers that are missing. The
  results arrive ranked and limited by the search; the grouping never moves a result and drops none, so a higher-scoring
  result is never printed after a lower-scoring one. Grouping every weak result after the strong ones was the earlier
  rule; with CanvasNet, `render turbulence` then printed the best card, `svg/supported` (weak, 58), after seven options
  cards that scored 55. An inline marker on each weak line was rejected: it would add a syntax to the two-column list of
  text and Markdown that every consumer parses, while the trailing group keeps the existing layout and label.
- **`CreateFence`** returns a fence of at least three backticks and one more than the longest run in the content.

#### Error Handling

Null arguments throw `ArgumentNullException`; an unknown example throws `ArgumentException` through the context.
Rendering never fails for the content of a card.

#### Dependencies

`RenderContext`, `LinkFormatter`, `TextWrapper`, `BodyReflower`, `HelpStrings`, `HelpCard`, `HelpExample`, and
`HelpSearchResult`.

#### Callers

The `Render*` members of `HelpCatalog` when the format is `Text` or `Markdown`.
