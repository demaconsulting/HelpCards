using System.Globalization;
using System.Text;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     The test of the character escaping of the JSON documents, which is the same on every target framework.
/// </summary>
/// <remarks>
///     The .NET 8 and later builds write the documents with <c>System.Text.Json</c> and the .NET Standard 2.0 build,
///     tested on .NET Framework 4.8.1, with its own writer. Both must give the same bytes for every UTF-16 unit.
/// </remarks>
public partial class JsonDocumentWriterTests
{
    /// <summary>
    ///     Proves that every UTF-16 unit is written as the contract says: printable ASCII as it is, quote and backslash
    ///     after a backslash, the five short escapes, every other character as an upper-case <c>\uXXXX</c>, a surrogate
    ///     pair as two escapes, and a lone surrogate as the replacement character.
    /// </summary>
    [Fact]
    public void JsonDocumentWriter_WriteError_EveryCharacter_IsEscapedAlikeOnEveryTarget()
    {
        // Arrange: every unit outside the surrogate range, a surrogate pair, and both kinds of lone surrogate
        var message = new StringBuilder();
        for (var unit = 0; unit <= char.MaxValue; unit++)
        {
            if (!char.IsSurrogate((char)unit))
            {
                message.Append((char)unit);
            }
        }

        message.Append("\ud83d\ude00").Append('\ud800').Append('x').Append('\udc00');
        var text = message.ToString();

        // Act
        var document = JsonDocumentWriter.WriteError(null, JsonDocumentWriter.UsageErrorCode, text);

        // Assert
        Assert.Equal(
            "{\"helpSchemaVersion\":1,\"ok\":false,\"kind\":\"error\",\"code\":\"usage-error\",\"message\":\"" + Escape(text) + "\"}",
            document);
    }

    /// <summary>
    ///     Escapes a text by the rules of the contract, independently of either writer.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The body of the JSON string.</returns>
    private static string Escape(string text)
    {
        var builder = new StringBuilder();
        var index = 0;
        while (index < text.Length)
        {
            var unit = text[index];
            var pair = char.IsHighSurrogate(unit) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]);
            index += pair ? 2 : 1;
            builder.Append(unit switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\t' => "\\t",
                '\n' => "\\n",
                '\f' => "\\f",
                '\r' => "\\r",
                >= ' ' and < '\u007f' => unit.ToString(),
                _ when pair => Hex(unit) + Hex(text[index - 1]),
                _ when char.IsSurrogate(unit) => Hex((char)0xFFFD),
                _ => Hex(unit),
            });
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Gets the <c>\uXXXX</c> escape of one UTF-16 unit with upper-case digits.
    /// </summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The escape.</returns>
    private static string Hex(char unit)
    {
        return "\\u" + ((int)unit).ToString("X4", CultureInfo.InvariantCulture);
    }
}
