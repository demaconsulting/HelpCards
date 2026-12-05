using System.Globalization;
#if NET
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
#else
using Utf8JsonWriter = DemaConsulting.HelpCards.Presentation.JsonDocumentWriter.Utf8JsonWriter;
#endif

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The output limit of the knowledge tool: answers served in parts that each fit the limit, and failures cut to it.
/// </summary>
/// <remarks>
///     <para>
///         The limit is a hard ceiling: every text the tool returns, with the line that names the next call, the line
///         that says where a part continues, and the line that names an ignored query, is at most
///         <see cref="HelpAgentToolOptions.MaxOutputChars"/> characters (UTF-16 code units). Offsets count characters of the full answer,
///         the text that the same call gives with an unlimited budget and without any of these lines, so the agent
///         copies them from the trailer and never computes them.
///     </para>
///     <para>
///         The answers are deterministic for a catalog and options, so a part asked for again with the same offset is
///         the same text. A part ends at the last line end within reach and the line feed itself is skipped; without a
///         line end it ends at the limit, one character earlier when that would split a surrogate pair.
///     </para>
/// </remarks>
public sealed partial class HelpAgentTool
{
    /// <summary>
    ///     The line that ends a part that is not the last: the remaining and total characters and the call to continue.
    /// </summary>
    private const string TrailerFormat = "\n\n[Truncated: {0} of {1} characters remain. Continue with: {2}]";

    /// <summary>
    ///     The line that ends a part when the continuation call would be too long to repeat: the remaining and total
    ///     characters and the offset of the next part.
    /// </summary>
    private const string ShortTrailerFormat =
        "\n\n[Truncated: {0} of {1} characters remain. Continue with the same arguments and \"offset\":{2}]";

    /// <summary>
    ///     The line that starts every part after the first: the offset of the part and the total characters.
    /// </summary>
    private const string HeaderFormat = "[Continued from character {0} of {1}.]\n\n";

    /// <summary>
    ///     The line that ends a failure message that had to be cut: the number of characters left out.
    /// </summary>
    private const string OmittedFormat = "\n\n[Truncated: {0} characters omitted.]";

    /// <summary>
    ///     The message for an offset at or past the end of the answer.
    /// </summary>
    private const string PastEndFormat =
        "The offset {0} is past the end of the answer, which has {1} characters. Call again without offset to start at the beginning.";

    /// <summary>
    ///     The share of the limit that the continuation call may take before the short trailer is used instead.
    /// </summary>
    private const int CallShareDivisor = 4;

#if NET
    /// <summary>
    ///     The settings of the writer of continuation calls: compact, and characters such as quotes in words kept readable.
    /// </summary>
    private static readonly JsonWriterOptions CallWriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = false,
    };
#endif

    /// <summary>
    ///     Serves the part of an answer that the offset of the arguments asks for.
    /// </summary>
    /// <param name="full">The full answer.</param>
    /// <param name="arguments">The checked arguments of the call.</param>
    /// <param name="notice">The line that names an ignored query, or <see langword="null"/>; shown with the first part only.</param>
    /// <returns>The part, or an argument error when the offset is at or past the end.</returns>
    private HelpAgentResult Page(string full, AgentArguments arguments, string? notice)
    {
        // An offset at or past the end cannot be served; offset 0 of an empty answer is the empty answer
        var total = full.Length;
        var offset = arguments.Offset ?? 0;
        if (offset > 0 && offset >= total)
        {
            var message = string.Format(CultureInfo.InvariantCulture, PastEndFormat, offset, total);
            return Failure(message, HelpAgentErrorKind.InvalidArguments);
        }

        // An offset given by hand may fall inside a surrogate pair; start at the pair instead
        if (offset > 0 && char.IsLowSurrogate(full[offset]))
        {
            offset--;
        }

        // The header marks a continuation, and the notice belongs to the first part only
        var header = offset > 0 ? string.Format(CultureInfo.InvariantCulture, HeaderFormat, offset, total) : string.Empty;
        var tail = offset == 0 && notice is not null ? "\n" + notice : string.Empty;
        var fixedLength = header.Length + tail.Length;
        if (fixedLength + (total - offset) <= _maxOutputChars)
        {
            return new HelpAgentResult(header + full[offset..] + tail, HelpAgentErrorKind.None, null);
        }

        // Reserve the trailer for the largest numbers it can hold, so the actual trailer always fits
        var call = ContinuationCall(_continuation(arguments), total);
        var useShort = call.Length > _maxOutputChars / CallShareDivisor;
        var reserve = Trailer(useShort, total, total, total, arguments).Length;
        var room = Math.Max(1, _maxOutputChars - fixedLength - reserve);

        // Cut at the last line end within reach, else at the room without splitting a surrogate pair
        var reach = offset + room;
        var end = full.LastIndexOf('\n', reach);
        if (end <= offset)
        {
            end = char.IsHighSurrogate(full[reach - 1]) && reach - 1 > offset ? reach - 1 : reach;
        }

        var next = full[end] == '\n' ? end + 1 : end;
        var text = header + full[offset..end] + Trailer(useShort, total - next, total, next, arguments) + tail;
        return new HelpAgentResult(Clamp(text, _maxOutputChars), HelpAgentErrorKind.None, next);
    }

    /// <summary>
    ///     Creates the result of a failure, cut to the limit when it is longer.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <returns>The result, without a next offset: failures are never paged.</returns>
    private HelpAgentResult Failure(string message, HelpAgentErrorKind kind)
    {
        return new HelpAgentResult(Fit(message, _maxOutputChars), kind, null);
    }

    /// <summary>
    ///     Writes the line that ends a part that is not the last.
    /// </summary>
    /// <param name="useShort">Whether to name only the offset instead of the whole call.</param>
    /// <param name="remaining">The characters after this part.</param>
    /// <param name="total">The characters of the full answer.</param>
    /// <param name="next">The offset of the next part.</param>
    /// <param name="arguments">The checked arguments of the call.</param>
    /// <returns>The line, with the two line feeds that separate it from the part.</returns>
    private string Trailer(bool useShort, int remaining, int total, int next, AgentArguments arguments)
    {
        return useShort
            ? string.Format(CultureInfo.InvariantCulture, ShortTrailerFormat, remaining, total, next)
            : string.Format(CultureInfo.InvariantCulture, TrailerFormat, remaining, total, ContinuationCall(_continuation(arguments), next));
    }

    /// <summary>
    ///     Writes the JSON of the call that gives the part at an offset: the arguments that shaped the answer, in the order
    ///     of the schema, and the offset.
    /// </summary>
    /// <param name="arguments">The arguments that shaped the answer.</param>
    /// <param name="offset">The offset of the part.</param>
    /// <returns>The JSON object on one line.</returns>
    private static string ContinuationCall(AgentArguments arguments, int offset)
    {
#if NET
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, CallWriterOptions))
        {
            WriteCall(writer, arguments, offset);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
#else
        // .NET Standard 2.0 has no System.Text.Json; the internal writer writes the same text as the relaxed encoder
        var writer = new Utf8JsonWriter();
        WriteCall(writer, arguments, offset);
        return writer.ToString();
#endif
    }

    /// <summary>
    ///     Writes the object of a continuation call.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="arguments">The arguments that shaped the answer.</param>
    /// <param name="offset">The offset of the part.</param>
    private static void WriteCall(Utf8JsonWriter writer, AgentArguments arguments, int offset)
    {
        writer.WriteStartObject();
        WriteText(writer, "topic", arguments.Topic);
        WriteText(writer, "example", arguments.Example);
        WriteText(writer, "query", arguments.Query);
        WriteText(writer, "source", arguments.Source);
        WriteText(writer, "tag", arguments.Tag);
        if (arguments.MaxResults is { } maxResults)
        {
            writer.WriteNumber("maxResults", maxResults);
        }

        writer.WriteNumber("offset", offset);
        writer.WriteEndObject();
    }

    /// <summary>
    ///     Writes a text property when it has a value.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="name">The name of the property.</param>
    /// <param name="value">The value, or <see langword="null"/> to write nothing.</param>
    private static void WriteText(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(name, value);
        }
    }

    /// <summary>
    ///     Cuts a failure message that is longer than the limit at a line end and says how much was left out.
    /// </summary>
    /// <param name="text">The message.</param>
    /// <param name="limit">The most characters of the result.</param>
    /// <returns>The message, cut when it was too long.</returns>
    private static string Fit(string text, int limit)
    {
        if (text.Length <= limit)
        {
            return text;
        }

        // Reserve the marker for the largest count it can hold, then cut at a line end or a character boundary
        var keep = Math.Max(1, limit - string.Format(CultureInfo.InvariantCulture, OmittedFormat, text.Length).Length);
        var cut = text.LastIndexOf('\n', keep);
        if (cut <= 0)
        {
            cut = char.IsHighSurrogate(text[keep - 1]) && keep > 1 ? keep - 1 : keep;
        }

        var result = text[..cut] + string.Format(CultureInfo.InvariantCulture, OmittedFormat, text.Length - cut);
        return Clamp(result, limit);
    }

    /// <summary>
    ///     Keeps a text within the limit without splitting a surrogate pair; a safety net that the reserved room makes
    ///     unnecessary.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="limit">The most characters.</param>
    /// <returns>The text, at most <paramref name="limit"/> characters long.</returns>
    private static string Clamp(string text, int limit)
    {
        if (text.Length <= limit)
        {
            return text;
        }

        var length = char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        return text[..length];
    }
}
