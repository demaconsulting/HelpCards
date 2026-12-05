using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Loading;

namespace DemaConsulting.HelpCards.Presentation;

/// <summary>
///     Re-flows the paragraphs and list items of a formatted body to a width.
/// </summary>
/// <remarks>
///     <para>
///         A link such as <c>[[guide#run]]</c> is much shorter in the source than the text it becomes (the command
///         style writes <c>`tool help guide --example run`</c>), so a body that is wrapped by hand in the source has
///         lines of every length once its links are written. The text format therefore re-flows the body after its
///         links are written, at the width of the lines the library generates, so that every line of a card shares
///         one width. Markdown and JSON never use this class: they keep the body as written.
///     </para>
///     <para>
///         Only the text of paragraphs and list items is re-filled. Fenced and indented code blocks, pipe tables,
///         headings, block quotes, HTML lines, link reference definitions, thematic breaks, setext headings, lines
///         that start with a tab, and blank lines are copied unchanged, even when they are longer than the width.
///         A setext heading is kept where its underline is indented at most three spaces from the margin below a
///         paragraph that is not the text of a list item. Below the text of a list item, or indented deeper, an
///         underline of <c>=</c> or of one or two <c>-</c> is read as text; three or more <c>-</c> are copied as a
///         thematic break.
///         A list item keeps its marker and indentation exactly, and its continuation lines are aligned under its text.
///         A line inside a paragraph or item starts a new item at any list marker to the left of the text of an open
///         item, which is outside that item's paragraph, and otherwise only at a bullet or the number 1 followed by
///         text, so a wrapped line that starts with a number such as a year stays text. A line
///         that ends with two spaces or a backslash keeps its break and its marker. An inline code span, which holds
///         every command a link expands to, moves to the next line as a whole when it fits a line. A span that is
///         longer than a whole line is broken at its single inner spaces, so a long command never runs past the width;
///         a run of spaces is not a break point, and a span or word without a space that is longer than the width
///         stands on a line of its own, because breaking inside a token would change it.
///     </para>
///     <para>
///         The class is stateless and uses ordinal rules only, so it is safe for concurrent use and does not depend
///         on the culture of the machine. Re-flowing a re-flowed body at the same width gives the same body, unless a
///         word that reads as a list marker, such as <c>-</c> or <c>1.</c>, was wrapped to the start of a line.
///     </para>
/// </remarks>
internal static partial class BodyReflower
{
    /// <summary>
    ///     The extra indent, beyond the indent of the enclosing list item, that makes a line indented code.
    /// </summary>
    private const int CodeIndent = 4;

    /// <summary>
    ///     The most indent a line may have to start a block that is not inside a list item.
    /// </summary>
    private const int MaxBlockIndent = 3;

    /// <summary>
    ///     The most spaces after a list marker; more spaces mean that the item starts with indented code.
    /// </summary>
    private const int MaxListGap = 4;

    /// <summary>
    ///     The task boxes that stay part of the prefix of a list item.
    /// </summary>
    private static readonly string[] TaskBoxes = ["[ ] ", "[x] ", "[X] "];

    /// <summary>
    ///     Re-flows the paragraphs and list items of a formatted body to a width; a width of 0 returns the body
    ///     unchanged.
    /// </summary>
    /// <param name="body">
    ///     The body with its links already written, with LF line endings and no trailing line feed. Must not be null.
    /// </param>
    /// <param name="width">The line width, or 0 for no wrapping. Must not be negative.</param>
    /// <returns>The re-flowed body, with LF line endings and no trailing line feed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="body"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="width"/> is negative.</exception>
    public static string Reflow(string body, int width)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegative(width);

        // A width of 0 switches wrapping off, as it does for the generated lines
        if (width == 0)
        {
            return body;
        }

        return new Walker(body.Split('\n'), width).Run();
    }

    /// <summary>
    ///     Matches an ATX heading after the leading spaces of a line.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^#{1,6}(?:[ \t]|$)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex HeadingPattern();
#else
    private static Regex HeadingPattern() => HeadingPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="HeadingPattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex HeadingPatternRegex = new(@"^#{1,6}(?:[ \t]|$)", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches a thematic break after the leading spaces of a line: three or more of one of <c>*</c>, <c>-</c>,
    ///     and <c>_</c>, optionally separated by spaces.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^(?:(?:\*[ \t]*){3,}|(?:-[ \t]*){3,}|(?:_[ \t]*){3,})$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ThematicBreakPattern();
#else
    private static Regex ThematicBreakPattern() => ThematicBreakPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="ThematicBreakPattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex ThematicBreakPatternRegex = new(@"^(?:(?:\*[ \t]*){3,}|(?:-[ \t]*){3,}|(?:_[ \t]*){3,})$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches the underline of a setext heading.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^ {0,3}(?:=+|-+)[ \t]*$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SetextUnderlinePattern();
#else
    private static Regex SetextUnderlinePattern() => SetextUnderlinePatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="SetextUnderlinePattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex SetextUnderlinePatternRegex = new(@"^ {0,3}(?:=+|-+)[ \t]*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches the delimiter row of a pipe table, such as <c>| --- | :-: |</c>.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(
        @"^ {0,3}\|?[ \t]*:?-+:?[ \t]*(?:\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$",
        RegexOptions.CultureInvariant,
        1000)]
    private static partial Regex DelimiterRowPattern();
#else
    private static Regex DelimiterRowPattern() => DelimiterRowPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="DelimiterRowPattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex DelimiterRowPatternRegex = new(@"^ {0,3}\|?[ \t]*:?-+:?[ \t]*(?:\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches a link reference definition after the leading spaces of a line, such as <c>[id]: url</c>.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^\[[^\]]+\]:", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LinkReferencePattern();
#else
    private static Regex LinkReferencePattern() => LinkReferencePatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="LinkReferencePattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex LinkReferencePatternRegex = new(@"^\[[^\]]+\]:", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches the start of a list item: the indent, the marker (<c>-</c>, <c>*</c>, <c>+</c>, <c>1.</c>, or
    ///     <c>1)</c>), the spaces after it, and the content.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(
        @"^(?<indent> *)(?<marker>[-*+]|[0-9]{1,9}[.)])(?:(?<gap> +)(?<content>.*))?$",
        RegexOptions.CultureInvariant,
        1000)]
    private static partial Regex ListItemPattern();
#else
    private static Regex ListItemPattern() => ListItemPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="ListItemPattern"/>; .NET Standard 2.0 has no regular expression source
    ///     generator, so the expression is built once, with the same pattern, options, and timeout.
    /// </summary>
    private static readonly Regex ListItemPatternRegex = new(@"^(?<indent> *)(?<marker>[-*+]|[0-9]{1,9}[.)])(?:(?<gap> +)(?<content>.*))?$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Determines whether the text of a line, after its leading spaces, starts a block that is always copied
    ///     unchanged: a heading, a thematic break, a block quote, an HTML line, a table row, or a link reference
    ///     definition.
    /// </summary>
    /// <param name="text">The text of the line after its leading spaces; not empty.</param>
    /// <returns><see langword="true"/> when the line is copied unchanged.</returns>
    private static bool IsVerbatimStart(string text)
    {
        return text[0] is '>' or '<' or '|'
            || HeadingPattern().IsMatch(text)
            || ThematicBreakPattern().IsMatch(text)
            || LinkReferencePattern().IsMatch(text);
    }

    /// <summary>
    ///     Splits the text of one paragraph or list item into segments of words.
    /// </summary>
    /// <remarks>
    ///     Words are separated by spaces and line breaks outside code. Inside an inline code span, found with the
    ///     rule of <see cref="BodyParser.FindCode"/>, spaces belong to the word and a line break becomes one space, so
    ///     a span is never split. A line that ends with two or more spaces or with a backslash is a hard break: the
    ///     trailing spaces stay on the word before it and a new segment starts, so the break and its marker survive.
    /// </remarks>
    /// <param name="text">The text of the block without prefixes; its lines are joined by line feeds.</param>
    /// <returns>The segments in order; the first is never empty when the text has a word.</returns>
    private static List<List<string>> Tokenize(string text)
    {
        var code = BodyParser.FindCode(text);
        var segments = new List<List<string>> { new() };
        var word = new StringBuilder();

        // Ends the current word, if any, and adds it to the current segment
        void EndWord()
        {
            if (word.Length > 0)
            {
                segments[^1].Add(word.ToString());
                word.Clear();
            }
        }

        var position = 0;
        while (position < text.Length)
        {
            var c = text[position];

            // Code keeps every character in the word; a line break inside a span reads as one space
            if (code[position])
            {
                word.Append(c == '\n' ? ' ' : c);
                position++;
                continue;
            }

            if (c == ' ')
            {
                // A run of two or more spaces at the end of a line is a hard break that keeps its spaces
                var next = position;
                while (next < text.Length && text[next] == ' ' && !code[next])
                {
                    next++;
                }

                var atLineEnd = next == text.Length || text[next] == '\n';
                if (atLineEnd && next - position >= 2)
                {
                    word.Append(' ', next - position);
                    EndWord();
                    if (next < text.Length)
                    {
                        segments.Add([]);
                        next++;
                    }
                }
                else
                {
                    EndWord();
                }

                position = next;
                continue;
            }

            if (c == '\n')
            {
                // A line that ends with a backslash outside code is a hard break; the backslash stays on its word
                var hardBreak = position > 0 && text[position - 1] == '\\' && !code[position - 1];
                EndWord();
                if (hardBreak)
                {
                    segments.Add([]);
                }

                position++;
                continue;
            }

            word.Append(c);
            position++;
        }

        EndWord();
        return segments;
    }

    /// <summary>
    ///     Breaks each word that is longer than a line and holds the inner spaces of a code span into its pieces.
    /// </summary>
    /// <remarks>
    ///     A word from <see cref="Tokenize"/> holds a space only inside a code span, or at its end as the spaces of a
    ///     hard break. A word that fits the room of a line is kept, so a span that fits moves whole. A longer word is
    ///     split at each single space that has a character other than a space on both sides; a run of spaces is not a
    ///     break point, because it would read differently, and the trailing spaces of a hard break stay on the last
    ///     piece. The backticks stay where they were, on the first and the last piece. When the body is re-flowed again,
    ///     the line break inside the span reads as one space, so the span is rebuilt and broken the same way.
    /// </remarks>
    /// <param name="words">The words of one segment.</param>
    /// <param name="room">The width of a line after its prefix; zero or less keeps every word.</param>
    /// <returns>The words with the long spans broken.</returns>
    private static List<string> BreakLongSpans(List<string> words, int room)
    {
        var result = new List<string>(words.Count);
        foreach (var word in words)
        {
            // The trailing spaces of a hard break are no break point and stay on the last piece
            var core = word.TrimEnd(' ');
            if (room <= 0 || word.Length <= room || core.IndexOf(' ') < 0)
            {
                result.Add(word);
                continue;
            }

            var start = 0;
            for (var position = 1; position < core.Length - 1; position++)
            {
                if (core[position] == ' ' && core[position - 1] != ' ' && core[position + 1] != ' ')
                {
                    result.Add(core[start..position]);
                    start = position + 1;
                }
            }

            result.Add(core[start..] + word[core.Length..]);
        }

        return result;
    }

    /// <summary>
    ///     Walks the lines of one body, copying the lines that are kept and re-filling paragraphs and list items.
    /// </summary>
    /// <remarks>
    ///     One walker serves one call, so the class stays safe for concurrent use. Each line is classified by the
    ///     first rule that matches, in the order of <see cref="ProcessLine"/>; a line that cannot be classified with
    ///     certainty is copied unchanged or read as text of the open block, so a wrong guess never loses or
    ///     reorders text.
    /// </remarks>
    private sealed class Walker
    {
        /// <summary>
        ///     The lines of the body.
        /// </summary>
        private readonly string[] _lines;

        /// <summary>
        ///     The line width.
        /// </summary>
        private readonly int _width;

        /// <summary>
        ///     The re-flowed body, built with a line feed after every line.
        /// </summary>
        private readonly StringBuilder _output = new();

        /// <summary>
        ///     The authored lines of the open paragraph or list item; empty when no block is open.
        /// </summary>
        private readonly List<string> _blockLines = [];

        /// <summary>
        ///     The text of each line of the open block, without its prefix or leading spaces.
        /// </summary>
        private readonly List<string> _blockText = [];

        /// <summary>
        ///     The open list items, innermost last.
        /// </summary>
        private readonly List<OpenItem> _openItems = [];

        /// <summary>
        ///     The text that starts the first line of the open block: the indent, and for an item its marker.
        /// </summary>
        private string _firstPrefix = string.Empty;

        /// <summary>
        ///     The text that starts the later lines of the open block.
        /// </summary>
        private string _restPrefix = string.Empty;

        /// <summary>
        ///     Whether the open block is a paragraph rather than a list item; only a paragraph can become a setext
        ///     heading.
        /// </summary>
        private bool _blockIsParagraph;

        /// <summary>
        ///     The character of the open fence, or <c>'\0'</c> outside a fence.
        /// </summary>
        private char _fenceChar;

        /// <summary>
        ///     The length of the opening run of the open fence.
        /// </summary>
        private int _fenceLength;

        /// <summary>
        ///     Whether the walk is inside a pipe table, which runs to the next blank line.
        /// </summary>
        private bool _inTable;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Walker"/> class.
        /// </summary>
        /// <param name="lines">The lines of the body.</param>
        /// <param name="width">The line width; greater than 0.</param>
        public Walker(string[] lines, int width)
        {
            _lines = lines;
            _width = width;
        }

        /// <summary>
        ///     Gets a value indicating whether a paragraph or list item is open.
        /// </summary>
        private bool HasBlock => _blockLines.Count > 0;

        /// <summary>
        ///     Gets the indent that the content of the innermost open list item starts at, or 0 outside a list.
        /// </summary>
        private int BaseIndent => _openItems.Count > 0 ? _openItems[^1].ContentColumn : 0;

        /// <summary>
        ///     Walks all lines and returns the re-flowed body.
        /// </summary>
        /// <returns>The body without a trailing line feed.</returns>
        public string Run()
        {
            for (var index = 0; index < _lines.Length; index++)
            {
                ProcessLine(index);
            }

            Flush();

            // Every line, including the last, was written with a line feed; the body has none at its end
            return _output.ToString(0, _output.Length - 1);
        }

        /// <summary>
        ///     Classifies one line and copies it, starts a block with it, or adds it to the open block.
        /// </summary>
        /// <param name="index">The index of the line.</param>
        private void ProcessLine(int index)
        {
            var line = _lines[index];

            // Inside a fence every line is code; a long enough run of the fence character closes it
            if (_fenceChar != '\0')
            {
                Copy(line);
                if (BodyParser.IsFenceClose(line.TrimStart(' '), _fenceChar, _fenceLength))
                {
                    _fenceChar = '\0';
                }

                return;
            }

            // A blank line ends the open block and any table, and is copied as it is; lists stay open across it
            if (string.IsNullOrWhiteSpace(line))
            {
                Flush();
                _inTable = false;
                Copy(line);
                return;
            }

            // Every line of a table up to the next blank line is copied
            if (_inTable)
            {
                Copy(line);
                return;
            }

            var indent = line.Length - line.TrimStart(' ').Length;
            var text = line[indent..];

            // A fence opens a code block, also inside a list item
            if (BodyParser.TryGetFenceOpen(text, out var fenceChar, out var fenceLength))
            {
                OpenFence(line, indent, fenceChar, fenceLength);
                return;
            }

            // Outside a block, a leading tab has ambiguous columns and a deep indent is indented code: copy them
            if (!HasBlock && (text[0] == '\t' || indent >= BaseIndent + CodeIndent))
            {
                Copy(line);
                return;
            }

            // An underline below a paragraph makes it a setext heading, which keeps its lines
            if (HasBlock && _blockIsParagraph && SetextUnderlinePattern().IsMatch(line))
            {
                CopyBlock();
                Copy(line);
                return;
            }

            // A table starts at a header row that is followed by a delimiter row and runs to the next blank line
            if (IsTableHeader(index))
            {
                CopyStructure(line, indent);
                _inTable = true;
                return;
            }

            if (IsVerbatimStart(text))
            {
                CopyStructure(line, indent);
                return;
            }

            // A list item starts at any indent inside a list and at up to three spaces outside one; inside a paragraph
            // or item it starts only where CanInterrupt allows, otherwise the line is text of the block
            var item = ListItemPattern().Match(line);
            if (item.Success
                && (indent <= MaxBlockIndent || _openItems.Count > 0)
                && (!HasBlock || CanInterrupt(item, indent)))
            {
                StartItem(line, item, indent);
                return;
            }

            // Any other line continues the open block, or starts a paragraph
            if (HasBlock)
            {
                _blockLines.Add(line);
                _blockText.Add(line.TrimStart(' ', '\t'));
                return;
            }

            StartParagraph(line, indent);
        }

        /// <summary>
        ///     Determines whether a line is the header row of a pipe table.
        /// </summary>
        /// <param name="index">The index of the line.</param>
        /// <returns><see langword="true"/> when the line holds a pipe and the next line is a delimiter row.</returns>
        private bool IsTableHeader(int index)
        {
            if (index + 1 >= _lines.Length || !_lines[index].Contains('|', StringComparison.Ordinal))
            {
                return false;
            }

            var next = _lines[index + 1];
            return next.Contains('|', StringComparison.Ordinal) && DelimiterRowPattern().IsMatch(next);
        }

        /// <summary>
        ///     Determines whether a list item line may end the open paragraph or item and start an item.
        /// </summary>
        /// <remarks>
        ///     As in Markdown, the rule that limits how a list may interrupt a paragraph applies only inside the
        ///     paragraph's own item. A line whose indent is to the left of the text of an open item is outside that
        ///     item, so any list marker starts an item there: the next item of the same list, or a new list of another
        ///     kind or start number, such as <c>2.</c> below <c>- a</c> or <c>2)</c> below <c>1. a</c>. A line at or to
        ///     the right of the text of every open item is inside the paragraph, which a new list may interrupt only
        ///     with a bullet or the number 1 followed by text, so a wrapped line that starts with a year such as
        ///     <c>2024.</c>, or a lone <c>*</c>, stays text of the paragraph. The indent of the marker is not
        ///     checked against the item that holds the line, so a marker four or more columns to the right of that
        ///     item's text, which Markdown reads as text, also starts an item; this can only keep a line break.
        /// </remarks>
        /// <param name="item">The match of <see cref="ListItemPattern"/>.</param>
        /// <param name="indent">The leading spaces of the line.</param>
        /// <returns><see langword="true"/> when the line starts an item.</returns>
        private bool CanInterrupt(Match item, int indent)
        {
            var marker = item.Groups["marker"].Value;

            // A line to the left of the text of an open item is outside that item's paragraph: any marker starts an
            // item
            if (_openItems.Exists(open => open.ContentColumn > indent))
            {
                return true;
            }

            // Inside the paragraph a new list needs text, and a numbered one must start at 1
            if (!item.Groups["content"].Success || item.Groups["content"].Length == 0)
            {
                return false;
            }

            return marker[^1] is '-' or '*' or '+'
                || int.Parse(marker.Substring(0, marker.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture) == 1;
        }

        /// <summary>
        ///     Ends the open block and copies the line that opens a fence.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="indent">The leading spaces of the line.</param>
        /// <param name="fenceChar">The fence character.</param>
        /// <param name="fenceLength">The length of the opening run.</param>
        private void OpenFence(string line, int indent, char fenceChar, int fenceLength)
        {
            CopyStructure(line, indent);
            _fenceChar = fenceChar;
            _fenceLength = fenceLength;
        }

        /// <summary>
        ///     Ends the open block, closes the list items the line is outside of, and copies the line.
        /// </summary>
        /// <param name="line">The line of a block that is kept as it is.</param>
        /// <param name="indent">The leading spaces of the line.</param>
        private void CopyStructure(string line, int indent)
        {
            Flush();
            CloseListsDeeperThan(indent);
            Copy(line);
        }

        /// <summary>
        ///     Starts a list item, or copies its line when the item is empty or starts with a block that is kept.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="item">The match of <see cref="ListItemPattern"/>.</param>
        /// <param name="indent">The leading spaces of the line.</param>
        private void StartItem(string line, Match item, int indent)
        {
            Flush();
            CloseListsDeeperThan(indent);

            var marker = item.Groups["marker"].Value;
            var gap = item.Groups["gap"].Success ? item.Groups["gap"].Length : 0;
            var content = item.Groups["content"].Success ? item.Groups["content"].Value : string.Empty;

            // An empty item, and an item whose text starts with indented code, are copied; content starts one space
            // after the marker
            if (content.Length == 0 || gap > MaxListGap)
            {
                _openItems.Add(new OpenItem(indent + marker.Length + 1));
                Copy(line);
                return;
            }

            var column = indent + marker.Length + gap;
            _openItems.Add(new OpenItem(column));

            // An item whose text starts a fence or another kept block keeps its line
            if (BodyParser.TryGetFenceOpen(content, out var fenceChar, out var fenceLength))
            {
                Copy(line);
                _fenceChar = fenceChar;
                _fenceLength = fenceLength;
                return;
            }

            if (IsVerbatimStart(content))
            {
                Copy(line);
                return;
            }

            // The prefix is the authored text up to the item text, including a task box; later lines align under it
            var box = TaskBoxes.FirstOrDefault(candidate =>
                content.StartsWith(candidate, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(content[candidate.Length..]));
            var prefixLength = column + (box?.Length ?? 0);
            OpenBlock(line, line[..prefixLength], new string(' ', prefixLength), line[prefixLength..], false);
        }

        /// <summary>
        ///     Starts a paragraph that keeps the leading spaces of its first line.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="indent">The leading spaces of the line.</param>
        private void StartParagraph(string line, int indent)
        {
            // A paragraph indented to an open item belongs to it; a paragraph that is less indented ends the item
            CloseListsDeeperThan(indent);
            var prefix = line[..indent];
            OpenBlock(line, prefix, prefix, line[indent..], true);
        }

        /// <summary>
        ///     Opens a paragraph or list item with its first line.
        /// </summary>
        /// <param name="line">The authored line.</param>
        /// <param name="firstPrefix">The text that starts the first line of the block.</param>
        /// <param name="restPrefix">The text that starts the later lines of the block.</param>
        /// <param name="text">The text of the line after the prefix.</param>
        /// <param name="isParagraph">Whether the block is a paragraph rather than a list item.</param>
        private void OpenBlock(string line, string firstPrefix, string restPrefix, string text, bool isParagraph)
        {
            _blockLines.Add(line);
            _blockText.Add(text);
            _firstPrefix = firstPrefix;
            _restPrefix = restPrefix;
            _blockIsParagraph = isParagraph;
        }

        /// <summary>
        ///     Closes the list items whose content starts to the right of an indent.
        /// </summary>
        /// <param name="indent">The indent of a line that is not inside those items.</param>
        private void CloseListsDeeperThan(int indent)
        {
            while (_openItems.Count > 0 && _openItems[^1].ContentColumn > indent)
            {
                _openItems.RemoveAt(_openItems.Count - 1);
            }
        }

        /// <summary>
        ///     Re-fills the open block, if any, at the width and closes it.
        /// </summary>
        private void Flush()
        {
            if (!HasBlock)
            {
                return;
            }

            // Each segment between hard breaks is filled on its own; only the first starts with the marker
            var segments = Tokenize(string.Join('\n', _blockText));
            var room = _width - _restPrefix.Length;
            for (var index = 0; index < segments.Count; index++)
            {
                TextWrapper.AppendWords(
                    _output,
                    BreakLongSpans(segments[index], room),
                    _width,
                    index == 0 ? _firstPrefix : _restPrefix,
                    _restPrefix);
            }

            ClearBlock();
        }

        /// <summary>
        ///     Copies the authored lines of the open block unchanged and closes it.
        /// </summary>
        private void CopyBlock()
        {
            foreach (var line in _blockLines)
            {
                Copy(line);
            }

            ClearBlock();
        }

        /// <summary>
        ///     Closes the open block without writing it.
        /// </summary>
        private void ClearBlock()
        {
            _blockLines.Clear();
            _blockText.Clear();
        }

        /// <summary>
        ///     Copies one line unchanged.
        /// </summary>
        /// <param name="line">The line.</param>
        private void Copy(string line)
        {
            _output.Append(line).Append('\n');
        }

        /// <summary>
        ///     An open list item: the column its content starts at.
        /// </summary>
        /// <param name="ContentColumn">The column the text of the item starts at.</param>
        private readonly record struct OpenItem(int ContentColumn);
    }
}
