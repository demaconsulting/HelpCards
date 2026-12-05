### BodyReflower Verification Design

#### Verification Approach

The reflower is a pure function from a formatted body and a width to a body, so it is tested directly in
`BodyReflowerTests.cs`: each test passes a body in and compares the body that comes out exactly. Its dependencies,
`TextWrapper` of the same subsystem and the fence and code-span rules of `BodyParser`, are used as they are, because
they are the documented rules the reflower must agree with. No mocks.

#### Test Environment

Standard xUnit v3 runner; the bodies are string literals in the tests.

#### Acceptance Criteria

All tests in `BodyReflowerTests.cs` pass, and every comparison is exact.

#### Test Scenarios

- **Paragraph fill**: a long paragraph is broken between words within the width; short lines wrapped by hand are joined
  up to the width; an indented paragraph keeps its indent; a line indented four or more spaces below a paragraph line
  continues the paragraph and is not code.
- **Idempotence**: re-flowing a re-flowed body at the same width gives the same body when no wrapped line starts with a
  word that reads as a list marker.
- **Lists**: bullet items with `-`, `*`, and `+` and a task box, and numbered items with `1.`, `2)`, and `10)`, keep
  their markers and align their continuation lines under the item text; nested items and a paragraph inside an item keep
  the indent of their level; the next number of an open list starts its own item without a blank line, at the top level
  and in a nested list; a wrapped line that starts with a year such as `2024.`, in a paragraph or indented to the text
  of an item, and a lone `*` below a paragraph line, stay text of that block. A list marker of another kind directly
  below an item starts a new list: `2.` below `- a`, `2)` below `1. a`, `-` below `* a`, an unindented `2024.` below an
  item and below a lazy line of an item, and `2.` below a nested item at the indent of its parent.
- **Code spans**: an expanded command in a code span, a span with a longer backtick run, and a span that crosses a line
  break of the source move to the next line whole when they fit a line; a span with spaces longer than a line is broken
  at its single spaces (not at a run of two spaces) with the backticks on the first and last piece, and a second
  re-flow gives the same body; a span without a space longer than the width stands on a line of its own.
- **Verbatim blocks**: backtick and tilde fences, a fence inside an item, an unclosed fence, an indented code block,
  an indented code block inside a list item, pipe tables (with and without a leading pipe, and directly after a
  paragraph line), headings, runs of blank and white-space-only lines, block quotes, thematic breaks (including
  `- - -`), and setext headings come out unchanged, even when their lines are longer than the width. A setext underline
  indented three spaces is kept; one indented four spaces is text of the paragraph above it.
- **Uncertain lines**: an underline of `===` or `--` below the text of a list item is text of the item, while `---`
  there is copied as a thematic break; below a paragraph of an item, an underline indented four spaces from the margin
  is text of the paragraph and `---` is copied as a thematic break; a line with a tab in its indent, or a tab after its
  marker, is text of the open block; and `2. b` indented four spaces below `-    a`, which Markdown reads as text,
  keeps its line. In every case each word of the body comes out once and in order.
- **Hard breaks**: a line that ends with two spaces or a backslash keeps its break and its marker, and the lines after
  it are filled again.
- **No wrapping**: a width of zero returns the body unchanged.
- **Arguments**: a null body and a negative width throw.
