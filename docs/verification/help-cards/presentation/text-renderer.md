### TextRenderer Verification Design

#### Verification Approach

The renderer is tested directly in `TextRendererTests.cs`, `TextRendererTests.Examples.cs`, and
`TextRendererTests.Lists.cs`. Whole documents are compared exactly with the golden files of the `render` fixture, and
the exact layout of small documents is checked against strings in the tests, over catalogs created from the embedded
`simple` fixture and from in-memory sources. No mocks.

#### Test Environment

Standard xUnit v3 runner; the embedded fixtures with their golden files; in-memory sources.

#### Acceptance Criteria

All tests in the three files pass; every golden comparison is exact.

#### Test Scenarios

- **Card**: the text, Markdown, command, Markdown-link, example-content, and narrow-width golden files; the exact layout
  of a full card; a plain card, an empty body, see-also entries, and tags switched off; the children under the heading
  Subtopics; a related card that is also a child listed once; the aliases switched off; the examples listed with their
  name and file name and without their kind.
- **Markdown and wrapping**: bold labels, no wrapping, and wrapping of generated lines with a hanging indent and of
  the body at the same width.
- **Body reflow**: a body whose links expand to long commands, which used to overflow, fits the width with no command
  split; list items are re-filled with their markers while a fence, an indented code block, and a table are kept; the
  Markdown format and a width of zero copy the body exactly as the link formatter writes it.
- **Hints and fences**: the command hints only for cards with examples, one line each, wrapped without a hanging indent
  and with the command moved whole to the next line at a narrow width; a fence that
  is longer than a run of backticks.
- **Output rules**: LF only, no trailing line feed, no trailing spaces, tabs, or escape characters for every card.
- **Examples document**: the golden, the exact layout with descendants, the plain style without hint, a source example
  with its file name, and a card without examples.
- **Expected results**: the lines after the fence of a command in the examples document (the exit code only when it is
  not 0, one line per fragment, nothing for examples that state no result), wrapped at a narrow width with the hanging
  indent in the card document with example content, and nothing added when one example is printed alone.
- **One example**: exactly the content, found ignoring case in the subtree; an unknown example is an argument error.
- **Index**: the text, Markdown, and command golden files; the padding and indent by depth; the depth limit; a long
  summary; an empty catalog view; at a width of 40, labels too long for two columns stacked with each summary below its
  label (also in the command golden at a width of 50), while Markdown keeps two columns.
- **Lists**: a card list and search results in the plain and command styles, and no results; search results with a
  command label too long for two columns at a width of 40 are stacked; mixed search results list the weak ones after a
  blank line under `Possibly related:` in one label column (bold in Markdown), and results that are all weak are only
  that group, under `No strong matches; possibly related:` (`TextRenderer_RenderSearch_AllWeak_SaysNoStrongMatches`);
  a weak result that outranks two strong ones stays first in the main list and only the weak result after
  the last strong one is grouped, in text and Markdown (`TextRenderer_RenderSearch_WeakAboveStrong_StaysInRankOrder`).
- **Arguments**: null arguments throw.
