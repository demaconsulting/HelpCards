### LinkFormatter Design

![Presentation Structure](PresentationView.svg)

#### Purpose

`LinkFormatter` is the one place where links are written. It turns a visible link of a body, the label of a card in a
list, and the command that prints a card into text in the plain, command, or Markdown style, or into whatever the
callback of the caller returns.

#### Data Model

The class is static and stateless. It reads the options through the `RenderContext` it is given and the link through
`HelpLink`, which carries the global ids, the title, the display text, and the source.

| Link | Plain | Command | Markdown |
| --- | --- | --- | --- |
| Card | the card `a/b` | `tool help a b` | `[Title](a/b)` |
| Example | the example `x` of the card `a/b` | `tool help a b --example x` | `[x of Title](a/b#x)` |
| Example of the containing card (`g`) | the example `x` | `tool help g --example x` | `[x](g#x)` |
| External card | the card `s/a/b` | `tool help s a b` | `[text](s/a/b)` |

#### Key Methods

- **`FormatBody(context, card)`** walks the body pieces of the card in order, copies text, and replaces each visible
  link with `FormatLink`. A link that starts a sentence of the body written so far starts with a capital letter in
  every built-in style: the plain style capitalizes its first letter (``The card `a` ``); the command style writes
  ``The card `a` `` or ``The example `x` `` followed by the command in parentheses
  (``The example `x` (`tool help a --example x`)``), naming an example without its card because the command already
  names the card; the Markdown style writes `The example` before a link to an example that has no display text, and
  leaves a card link, which shows the already capitalized title, as it is. A link inside a sentence and the text of
  the callback are written as they are.
- **Sentence start** (`StartsSentence`): a link starts a sentence when nothing but white space comes before it, a
  blank line comes before it, only a list, task, heading, or quote marker comes before it on its line, or a period,
  exclamation mark, or question mark is the last character before it that is not white space, except the period of
  `e.g.` or `i.e.`. A line break alone does not start a sentence, because a hand-wrapped sentence continues on the
  next line. The check reads the body backward from its end and copies only the current line, to match the markers,
  so its cost for each link is the length of that line and of the white space before the link, not of the whole body.
  `CapitalizeAtSentenceStart` applies the same rule for `HelpCard`, which writes the plain body and the text of a
  link to a hidden example with it, so the plain body stays equal to the plain style.
- **`FormatLink(context, link, containingCardId)`** calls the callback when one is set; otherwise it writes the style of
  the options. The short form applies only in the plain style and only to the `[[#x]]` form whose example belongs to the
  containing card; the command style writes the full command and the Markdown style a target with the card, so a
  copied link works from anywhere (a bare `#x` fragment would point at an anchor that the generated headings lack).
- **`FormatLabel(context, id, title, sourceName)`** writes the label of a card in a list: the id, the command, a
  Markdown link, or what the callback writes for a link to the card.
- **`Command(context, id)`** fills in the command template with the tool name and the id with slashes replaced by
  spaces.

#### Error Handling

Null arguments throw `ArgumentNullException`. A callback that returns null is treated as empty text. Titles and display
text are written as they are: a square bracket in a title is not escaped in the Markdown style, so a title that holds
one produces a link that a Markdown reader may misread.

#### Dependencies

`RenderContext`, `HelpRenderOptions`, `HelpCard` (its body pieces), and `HelpLink`.

#### Callers

`TextRenderer`, `JsonDocumentWriter` (for the command and the body), and `HelpCatalog.FormatBody`.
