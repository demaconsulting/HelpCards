### BodyReflower Design

![Presentation Structure](PresentationView.svg)

#### Purpose

`BodyReflower` re-flows the paragraphs and list items of a card body to a width in the text format. A link such as
`[[guide#run]]` is much shorter in the source than the text it becomes, for example
`` `tool help guide --example run` `` in the command style. A body that the author wrapped by hand therefore has lines
of every length once its links and tokens are expanded. The reflower runs after the links are written and fills every
paragraph and list item again at the width of the generated lines, so that every line of a text card shares one width.
It keeps everything else of the body as written.

#### Data Model

The class is static and has one entry point. One call creates a private `Walker`, which holds the state of the walk over
the lines of one body:

- **Output**: a `StringBuilder` in which every line ends with a line feed; the last line feed is removed at the end.
- **Open block**: the paragraph or list item that is being collected. It holds the authored lines (for a setext
  heading, which keeps them), the text of each line without its prefix, the first-line prefix, the hanging indent, and
  whether the block is a paragraph or an item.
- **Fence state**: the fence character and the length of the opening run, or none outside a fence.
- **Table state**: whether the walk is inside a pipe table, which runs to the next blank line.
- **List context**: a stack of the open list items, innermost last, each with the column its text starts at. It stays
  open across blank lines, so that an indented paragraph after a blank line stays in its item, and it is closed by a
  line that is less indented than an item.

The input and the output use LF line endings and have no trailing line feed. The rules are ordinal and do not depend on
the culture of the machine.

#### Key Methods

- **`Reflow(body, width)`** returns the body unchanged when the width is 0. Otherwise it splits the body on line feeds
  and classifies each line by the first rule that matches:
  1. Inside a fence, the line is copied; a line that `BodyParser.IsFenceClose` accepts closes the fence. An unclosed
     fence runs to the end of the body, as in the loader.
  2. A blank or white-space-only line ends the open block and any table and is copied as it is.
  3. Inside a table, the line is copied.
  4. A line that `BodyParser.TryGetFenceOpen` accepts opens a fence and is copied, also when it is indented inside an
     item.
  5. Outside an open block, a line whose leading white space has a tab is copied, because its columns are ambiguous.
     A line indented at least four columns beyond the content of the innermost item (or beyond column 0 outside a
     list) is indented code and is copied.
  6. An underline of `=` or `-` that is indented at most three spaces from the margin, below an open paragraph, is
     read as a setext heading: the paragraph lines and the underline are copied as written. A deeper underline falls
     through to the rules below.
  7. A line that holds a pipe and is followed by a delimiter row such as `| --- | :-: |` starts a table, which is
     copied up to the next blank line.
  8. An ATX heading, a thematic break (three or more `*`, `-`, or `_`, so `- - -` is not an item), a block quote
     (`>`), an HTML line (`<`), a table row that starts with `|`, and a link reference definition are copied.
  9. A list item (`-`, `*`, `+`, `1.`, or `1)` followed by one to four spaces) starts an item block. While a paragraph
     or item is open, the line starts an item as follows. A line whose indent is to the left of the text of an open item
     is outside that item's paragraph, so any marker starts an item: the next item of the same list, or a new list of
     another kind or start number, such as `2.` below `- a` or `2)` below `1. a`. A line at or to the right of the text
     of every open item is inside the paragraph, which a new list may interrupt only with a bullet, or the number 1,
     followed by text. Otherwise the line falls through to rule 10 and continues the open block. Examples are a wrapped
     line that starts with `2024.` in a paragraph or indented to the text of an item, and a lone `*`. The leading indent
     may be any width inside a list and at most three spaces outside one. Because the indent is not checked against the
     enclosing item, a marker four or more columns to the right of the text of the innermost item whose text the line
     reaches, or of the margin when it reaches none, also starts an item, although Markdown reads it as text (`2. b`
     indented four spaces below `-    a`); this can only keep a line break. The first-line prefix is the authored text
     up to the item text, including a task box `[ ]`, `[x]`, or `[X]`. The hanging indent is that many spaces, so
     continuation lines align under the item text. An empty item, an item with five or more spaces after the marker
     (indented code), and an item whose text starts a fence or another kept block are copied.
  10. Any other line continues the open block (with its leading white space removed) or starts a paragraph whose prefix
      is its own leading spaces.
- **Fill.** When a block ends, its lines are joined with line feeds and split into words. `BodyParser.FindCode` marks
  the inline code spans with the rule the loader used to decide what is not a link. A space or line feed outside code
  separates words. Inside a span the space belongs to the word and a line feed becomes one space, so a span, and with
  it every expanded command, is one word. A line that ends with two or more spaces or with a backslash is a hard break:
  the spaces stay on the word before it and a new segment starts. Before a segment is filled, a word that is longer
  than the room of a line (the width minus the hanging indent) and holds the inner spaces of a code span is split at
  each single space, so a command longer than a line never runs past the width; the backticks stay on the first and
  the last piece, a run of spaces is not a break point, and the trailing spaces of a hard break stay on the last
  piece. A span that fits a line still moves whole, and a span without a space stays whole. Each segment is filled
  with `TextWrapper.AppendWords` at the width, the first segment with the first-line prefix and the others with the
  hanging indent. A word that is still longer than the width stands on a line of its own. Re-flowing again reads the
  line break inside a broken span as one space, so the span is rebuilt and broken the same way.
- **Properties.** Short lines are joined, long lines are broken, and the prefix counts toward the width. Re-flowing a
  re-flowed body at the same width gives the same body, unless the first pass wrapped a word that reads as a list
  marker, such as `-` or `1.`, to the start of a line: the second pass reads that line as an item and indents the lines
  after it. The renderer re-flows a body once, so this does not affect output. A line that is not classified with
  certainty is copied or read as text of the open block, so text is never lost or reordered. A line that Markdown reads
  as a list item is never joined into the block above it, so a wrong guess there can only keep a line break. There are
  two exceptions, which are read as text of the open block although Markdown may give them their own structure. The
  first is a line with a tab in its indent or after its marker, because tabs are not expanded to columns. The second is
  a setext underline, a run of `=` or one or two `-`, below the text of a list item, or below a paragraph of an item
  when the underline is indented four or more spaces from the margin, which Markdown may read as a heading; three or
  more `-` are copied as a thematic break.

#### Error Handling

A null body throws `ArgumentNullException` and a negative width throws `ArgumentOutOfRangeException`. The content of a
body never causes an exception: every line is either copied or re-filled.

#### Dependencies

- `TextWrapper.AppendWords` fills the words of a block, so the body and the generated lines use one fill algorithm.
- `BodyParser.TryGetFenceOpen`, `BodyParser.IsFenceClose`, and `BodyParser.FindCode` of the Loading subsystem give the
  fence and code-span rules of the loader, so the reflower and the link parser agree on what is code.

#### Callers

`TextRenderer.RenderCard`, when the effective wrapping width of the context is greater than zero (text format only).
