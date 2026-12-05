using DemaConsulting.HelpCards.Integration;

namespace DemaConsulting.HelpCards.Tests.Integration;

/// <summary>
///     Unit tests for the JSON reading of <see cref="AgentArgumentReader"/>: the same text is accepted or rejected,
///     with the same message, on every target framework.
/// </summary>
/// <remarks>
///     The .NET 8 and later builds read the arguments with <c>System.Text.Json</c> and the .NET Standard 2.0 build,
///     tested on .NET Framework 4.8.1, with its own reader. The expected texts are those of <c>System.Text.Json</c>,
///     so these tests prove that both builds give an agent the same answer.
/// </remarks>
public partial class AgentArgumentReaderTests
{
    /// <summary>
    ///     The prefix of the message for text that is not JSON.
    /// </summary>
    private const string NotJson = "The arguments are not valid JSON (";

    /// <summary>
    ///     The suffix of the message for text that is not JSON.
    /// </summary>
    private const string NotJsonEnd = "). Send a JSON object, such as {} for the index or {\"query\":\"words to find\"} to search.";

    /// <summary>
    ///     Gets text that is not JSON and the reason the reader reports for it.
    /// </summary>
    public static TheoryData<string, string> InvalidJson { get; } = new()
    {
        { "{\"a\":1,}", "The JSON object contains a trailing comma at the end which is not supported in this mode. Change the reader options. LineNumber: 0 | BytePositionInLine: 7" },
        { "[1,]", "The JSON array contains a trailing comma at the end which is not supported in this mode. Change the reader options. LineNumber: 0 | BytePositionInLine: 3" },
        { "{\"a\"", "Expected a value, but instead reached end of data. LineNumber: 0 | BytePositionInLine: 4" },
        { "[1 2]", "'2' is invalid after a value. Expected either ',', '}', or ']'. LineNumber: 0 | BytePositionInLine: 3" },
        { "nul", "'nul' is an invalid JSON literal. Expected the literal 'null'. LineNumber: 0 | BytePositionInLine: 3" },
        { "{\"a\":tru}", "'tru}' is an invalid JSON literal. Expected the literal 'true'. LineNumber: 0 | BytePositionInLine: 8" },
        { "{\"a\":true,\"b\":f}", "'f}' is an invalid JSON literal. Expected the literal 'false'. LineNumber: 0 | BytePositionInLine: 15" },
        { "{\"a\":\"\\x\"}", "'x' is an invalid escapable character within a JSON string. The string should be correctly escaped. LineNumber: 0 | BytePositionInLine: 7" },
        { "{\"a\":\"\\u12G4\"}", "'G' is not a hex digit following '\\u' within a JSON string. The string should be correctly escaped. LineNumber: 0 | BytePositionInLine: 10" },
        { "{\"t\":\"a\tb\"}", "'0x09' is invalid within a JSON string. The string should be correctly escaped. LineNumber: 0 | BytePositionInLine: 7" },
        { "{\"a\":\"abc", "Expected end of string, but instead reached end of data. LineNumber: 0 | BytePositionInLine: 9" },
        { "{\"a\":\"\\", "Expected end of string, but instead reached end of data. LineNumber: 0 | BytePositionInLine: 7" },
        { "{}x", "'x' is invalid after a single JSON value. Expected end of data. LineNumber: 0 | BytePositionInLine: 2" },
        { "[1]x", "'x' is invalid after a single JSON value. Expected end of data. LineNumber: 0 | BytePositionInLine: 3" },
        { "true" + "x", "'x' is invalid after a single JSON value. Expected end of data. LineNumber: 0 | BytePositionInLine: 4" },
        { "{\"a\":1}}", "'}' is invalid after a single JSON value. Expected end of data. LineNumber: 0 | BytePositionInLine: 7" },
        { "{'a':1}", "''' is an invalid start of a property name. Expected a '\"'. LineNumber: 0 | BytePositionInLine: 1" },
        { "{,}", "',' is an invalid start of a property name. Expected a '\"'. LineNumber: 0 | BytePositionInLine: 1" },
        { "{\"\u00e9\":1,]", "']' is an invalid start of a property name. Expected a '\"'. LineNumber: 0 | BytePositionInLine: 8" },
        { "{\"\u00e9\":\"\u00e9\",x}", "'x' is an invalid start of a property name. Expected a '\"'. LineNumber: 0 | BytePositionInLine: 11" },
        { "{\"a\" 1}", "'1' is invalid after a property name. Expected a ':'. LineNumber: 0 | BytePositionInLine: 5" },
        { "{\"a\",", "',' is invalid after a property name. Expected a ':'. LineNumber: 0 | BytePositionInLine: 4" },
        { "{\"a\":01}", "Invalid leading zero before '1'. LineNumber: 0 | BytePositionInLine: 6" },
        { "{\"a\":-}", "'}' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 6" },
        { "[--1]", "'-' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 2" },
        { "{\"a\":1.}", "'}' is invalid within a number, immediately after a decimal point ('.'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 7" },
        { "{\"a\":1.5e}", "'}' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 9" },
        { "1.5e+}", "'}' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 5" },
        { "{\"a\":1E}", "'}' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9'). LineNumber: 0 | BytePositionInLine: 7" },
        { "-", "Expected a digit ('0'-'9'), but instead reached end of data. LineNumber: 0 | BytePositionInLine: 1" },
        { "0x", "'x' is an invalid end of a number. Expected a delimiter. LineNumber: 0 | BytePositionInLine: 1" },
        { "{\"a\":1x}", "'x' is an invalid end of a number. Expected a delimiter. LineNumber: 0 | BytePositionInLine: 6" },
        { "{\"a\":1", "'1' is an invalid end of a number. Expected a delimiter. LineNumber: 0 | BytePositionInLine: 6" },
        { "{", "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed. LineNumber: 0 | BytePositionInLine: 1" },
        { "[", "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed. LineNumber: 0 | BytePositionInLine: 1" },
        { "{\"a\":", "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed. LineNumber: 0 | BytePositionInLine: 5" },
        { "{\"a\":1 ", "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed. LineNumber: 0 | BytePositionInLine: 7" },
        { "[1,", "Expected start of a property name or value, but instead reached end of data. LineNumber: 0 | BytePositionInLine: 2" },
        { "{\"a\":[1}", "'}' is invalid without a matching open. LineNumber: 0 | BytePositionInLine: 7" },
        { "{\"a\":1]", "']' is invalid without a matching open. LineNumber: 0 | BytePositionInLine: 6" },
        { "/*c*/{}", "'/' is an invalid start of a value. LineNumber: 0 | BytePositionInLine: 0" },
        { "\u0001", "'0x01' is an invalid start of a value. LineNumber: 0 | BytePositionInLine: 0" },
        { (char)0xFEFF + "{}", "'0xEF' is an invalid start of a value. LineNumber: 0 | BytePositionInLine: 0" },
        { "\u00a0{}", "'0xC2' is an invalid start of a value. LineNumber: 0 | BytePositionInLine: 0" },
        { "\n\n {\"a\":\n1,\"b\":x}", "'x' is an invalid start of a value. LineNumber: 3 | BytePositionInLine: 6" },
        { "{\"a\":" + new string('[', 70) + "}", "The maximum configured depth of 64 has been exceeded. Cannot read next JSON array. LineNumber: 0 | BytePositionInLine: 68" },
    };

    /// <summary>
    ///     Proves that text that is not JSON is rejected with the reason and position that System.Text.Json reports,
    ///     whichever build of the library reads it.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <param name="reason">The expected reason.</param>
    [Theory]
    [MemberData(nameof(InvalidJson))]
    public void AgentArgumentReader_Read_InvalidJson_ReportsTheReasonOfSystemTextJson(string json, string reason)
    {
        // Arrange / Act
        var result = AgentArgumentReader.Read(json);

        // Assert
        Assert.Null(result.Arguments);
        Assert.Equal(NotJson + reason + NotJsonEnd, result.Error);
    }

    /// <summary>
    ///     Proves that escapes in names and values, white space, literals and numbers inside arrays, and repeated names
    ///     are read alike on every target framework.
    /// </summary>
    [Fact]
    public void AgentArgumentReader_Read_ValidJsonForms_AreReadAlike()
    {
        // Arrange
        const string escaped = "{\"\\u0074\\u006F\\u0070\\u0069\\u0063\":\"\\u0061\\/b\\\\c\\\"d\\b\\f\\n\\r\\t\",\"example\":\"\\ud83d\\ude00\"}";
        const string repeated = " {\"topic\":\"first\",\r\n\t\"topic\":\"last\",\"maxResults\":7} ";

        // Act
        var escapedResult = AgentArgumentReader.Read(escaped);
        var repeatedResult = AgentArgumentReader.Read(repeated);
        var arrayResult = AgentArgumentReader.Read("[{\"a\":[true,false,null,1.5e-3,\"s\"]}]");
        var stringResult = AgentArgumentReader.Read("\"text\"");

        // Assert: the trailing white space of the decoded topic is trimmed, the backspace is not white space
        Assert.Equal(new AgentArguments("a/b\\c\"d\b", "\ud83d\ude00", null, null, null, null), escapedResult.Arguments);
        Assert.Equal(new AgentArguments("last", null, null, null, null, 7), repeatedResult.Arguments);
        Assert.Equal("The arguments must be a JSON object.", arrayResult.Error);
        Assert.Equal("The arguments must be a JSON object.", stringResult.Error);
    }

    /// <summary>
    ///     Proves that a number is an integer only when written as one: a fraction, an exponent, or a value beyond
    ///     the range of an integer is refused, while minus zero is the integer 0.
    /// </summary>
    /// <param name="number">The number as written.</param>
    [Theory]
    [InlineData("5.0")]
    [InlineData("5e0")]
    [InlineData("-0")]
    [InlineData("2147483648")]
    public void AgentArgumentReader_Read_MaxResultsNotAnIntegerInRange_IsRefused(string number)
    {
        // Arrange / Act
        var result = AgentArgumentReader.Read("{\"maxResults\":" + number + "}");

        // Assert
        Assert.Equal("The argument 'maxResults' must be an integer from 1 to 20.", result.Error);
    }

    /// <summary>
    ///     Proves that a string whose escapes form a lone surrogate throws the invalid operation exception of
    ///     System.Text.Json when it is read, and that text with a lone surrogate throws its argument exception.
    /// </summary>
    [Fact]
    public void AgentArgumentReader_Read_LoneSurrogates_ThrowTheExceptionsOfSystemTextJson()
    {
        // Act
        var missingLow = Assert.Throws<InvalidOperationException>(() => AgentArgumentReader.Read("{\"topic\":\"x\\uD83D\"}"));
        var loneLow = Assert.Throws<InvalidOperationException>(() => AgentArgumentReader.Read("{\"topic\":\"\\uDC00\"}"));
        var wrongLow = Assert.Throws<InvalidOperationException>(() => AgentArgumentReader.Read("{\"topic\":\"\\uD800\\u0041\"}"));
        var rawLone = Assert.Throws<ArgumentException>(() => AgentArgumentReader.Read("{\"topic\":\"a\ud800\"}"));

        // Assert
        Assert.Equal("Cannot read incomplete UTF-16 JSON text as string with missing low surrogate.", missingLow.Message);
        Assert.Equal("Cannot read invalid UTF-16 JSON text as string. Invalid surrogate value: '0xDC00'.", loneLow.Message);
        Assert.Equal("Cannot read invalid UTF-16 JSON text as string. Invalid surrogate value: '0x41'.", wrongLow.Message);
        Assert.Equal("Cannot transcode invalid UTF-16 string to UTF-8 JSON text.", rawLone.Message);
    }
}
