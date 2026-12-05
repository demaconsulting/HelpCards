#if !NET
using System.Globalization;
using System.Text;

namespace DemaConsulting.HelpCards.Integration;

/// <content>
///     The JSON reader that the arguments are read with on .NET Standard 2.0, which has no <c>System.Text.Json</c>.
/// </content>
/// <remarks>
///     <para>
///         The package must not depend on other packages, and <c>System.Text.Json</c> is not part of .NET Standard 2.0,
///         so this target reads the arguments with these types instead. They have the names and the members of the
///         <c>System.Text.Json</c> types that <see cref="Read"/> uses, so the reading code is the same on every target
///         framework, and they accept and reject the same text: strict RFC 8259 JSON without comments or trailing
///         commas, at most 64 levels deep, with repeated property names allowed.
///     </para>
///     <para>
///         A rejection is a <see cref="FormatException"/>, which <see cref="Read"/> catches under the name
///         <c>JsonException</c>, with the message that <c>System.Text.Json</c> gives for the same mistake, with the line
///         number and the byte position in the line. Text with a lone surrogate is refused with an
///         <see cref="ArgumentException"/>, and a string or name whose escapes form a lone surrogate throws an
///         <see cref="InvalidOperationException"/> when it is read, as with <c>System.Text.Json</c>.
///     </para>
/// </remarks>
internal static partial class AgentArgumentReader
{
    /// <summary>
    ///     The kinds of JSON value.
    /// </summary>
    private enum JsonValueKind
    {
        /// <summary>No value.</summary>
        Undefined,

        /// <summary>An object.</summary>
        Object,

        /// <summary>An array.</summary>
        Array,

        /// <summary>A string.</summary>
        String,

        /// <summary>A number.</summary>
        Number,

        /// <summary>The literal <c>true</c>.</summary>
        True,

        /// <summary>The literal <c>false</c>.</summary>
        False,

        /// <summary>The literal <c>null</c>.</summary>
        Null,
    }


    /// <summary>
    ///     One property of a JSON object.
    /// </summary>
    /// <param name="rawName">The name as written between the quotes, with its escapes.</param>
    /// <param name="value">The value.</param>
    private sealed class JsonProperty(string rawName, JsonElement value)
    {
        /// <summary>
        ///     Gets the name with its escapes decoded.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when the escapes form a lone surrogate.</exception>
        public string Name => JsonText.Unescape(rawName);

        /// <summary>
        ///     Gets the value.
        /// </summary>
        public JsonElement Value { get; } = value;
    }

    /// <summary>
    ///     One JSON value.
    /// </summary>
    private sealed class JsonElement
    {
        /// <summary>
        ///     The properties of an object; empty for every other kind.
        /// </summary>
        private readonly IReadOnlyList<JsonProperty> _properties;

        /// <summary>
        ///     The text of a string between its quotes, with its escapes, or of a number; empty for every other kind.
        /// </summary>
        private readonly string _text;

        /// <summary>
        ///     Creates a value.
        /// </summary>
        /// <param name="kind">The kind of the value.</param>
        /// <param name="text">The raw text of a string or a number, else empty.</param>
        /// <param name="properties">The properties of an object, else empty.</param>
        public JsonElement(JsonValueKind kind, string text, IReadOnlyList<JsonProperty> properties)
        {
            ValueKind = kind;
            _text = text;
            _properties = properties;
        }

        /// <summary>
        ///     Gets the kind of the value.
        /// </summary>
        public JsonValueKind ValueKind { get; }

        /// <summary>
        ///     Gets the properties of an object in the order in which they are written.
        /// </summary>
        /// <returns>The properties.</returns>
        public IEnumerable<JsonProperty> EnumerateObject()
        {
            return _properties;
        }

        /// <summary>
        ///     Gets a string value with its escapes decoded.
        /// </summary>
        /// <returns>The string.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the escapes form a lone surrogate.</exception>
        public string GetString()
        {
            return JsonText.Unescape(_text);
        }

        /// <summary>
        ///     Gets a number as an integer when it is written as one, without a fraction or an exponent, and fits.
        /// </summary>
        /// <param name="value">Receives the integer, or 0.</param>
        /// <returns><see langword="true"/> when the number is such an integer.</returns>
        public bool TryGetInt32(out int value)
        {
            return int.TryParse(_text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>
    ///     A parsed JSON text.
    /// </summary>
    private sealed class JsonDocument : IDisposable
    {
        /// <summary>
        ///     Creates the document.
        /// </summary>
        /// <param name="root">The value of the text.</param>
        private JsonDocument(JsonElement root)
        {
            RootElement = root;
        }

        /// <summary>
        ///     Gets the value of the text.
        /// </summary>
        public JsonElement RootElement { get; }

        /// <summary>
        ///     Parses a JSON text.
        /// </summary>
        /// <param name="json">The text.</param>
        /// <returns>The document.</returns>
        /// <exception cref="ArgumentException">Thrown when the text holds a lone surrogate.</exception>
        /// <exception cref="FormatException">Thrown when the text is not valid JSON.</exception>
        public static JsonDocument Parse(string json)
        {
            return new JsonDocument(new JsonText(json).ParseDocument());
        }

        /// <summary>
        ///     Releases nothing; the document holds no pooled memory.
        /// </summary>
        public void Dispose()
        {
            // Nothing to release: the values are ordinary managed objects
        }
    }

    /// <summary>
    ///     The parser of one JSON text.
    /// </summary>
    private sealed class JsonText
    {
        /// <summary>
        ///     The deepest nesting of objects and arrays that is accepted.
        /// </summary>
        private const int MaxDepth = 64;

        /// <summary>
        ///     The reason for a string that ends before its closing quote.
        /// </summary>
        private const string EndOfStringMessage = "Expected end of string, but instead reached end of data.";

        /// <summary>
        ///     The reason for text that ends inside an object or an array.
        /// </summary>
        private const string OpenContainerMessage =
            "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed.";

        /// <summary>
        ///     The text.
        /// </summary>
        private readonly string _json;

        /// <summary>
        ///     The index of the next character to read.
        /// </summary>
        private int _index;

        /// <summary>
        ///     The number of objects and arrays that are open.
        /// </summary>
        private int _depth;

        /// <summary>
        ///     Creates the parser.
        /// </summary>
        /// <param name="json">The text.</param>
        public JsonText(string json)
        {
            _json = json;
        }

        /// <summary>
        ///     Decodes the escapes of the raw text of a string.
        /// </summary>
        /// <param name="raw">The text between the quotes, whose escapes the parser has checked.</param>
        /// <returns>The string.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the escapes form a lone surrogate.</exception>
        public static string Unescape(string raw)
        {
            if (raw.IndexOf('\\') < 0)
            {
                return raw;
            }

            var builder = new StringBuilder(raw.Length);
            var index = 0;
            while (index < raw.Length)
            {
                var character = raw[index++];
                if (character != '\\')
                {
                    builder.Append(character);
                    continue;
                }

                var escape = raw[index++];
                if (escape != 'u')
                {
                    builder.Append(DecodeShortEscape(escape));
                    continue;
                }

                var unit = ReadHex(raw, index);
                index += 4;
                if (char.IsLowSurrogate(unit))
                {
                    throw InvalidSurrogate(unit);
                }

                builder.Append(unit);
                if (!char.IsHighSurrogate(unit))
                {
                    continue;
                }

                // A high surrogate must be followed by the escape of a low surrogate
                if (index + 6 > raw.Length || raw[index] != '\\' || raw[index + 1] != 'u')
                {
                    throw new InvalidOperationException(
                        "Cannot read incomplete UTF-16 JSON text as string with missing low surrogate.");
                }

                var low = ReadHex(raw, index + 2);
                if (!char.IsLowSurrogate(low))
                {
                    throw InvalidSurrogate(low);
                }

                builder.Append(low);
                index += 6;
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Parses the whole text as one value with nothing but white space after it.
        /// </summary>
        /// <returns>The value.</returns>
        /// <exception cref="ArgumentException">Thrown when the text holds a lone surrogate.</exception>
        /// <exception cref="FormatException">Thrown when the text is not valid JSON.</exception>
        public JsonElement ParseDocument()
        {
            // The text is transcoded to UTF-8 before it is read, which a lone surrogate cannot survive
            var index = 0;
            while (index < _json.Length)
            {
                if (char.IsHighSurrogate(_json[index]) && index + 1 < _json.Length && char.IsLowSurrogate(_json[index + 1]))
                {
                    index += 2;
                }
                else if (char.IsSurrogate(_json[index]))
                {
                    throw new ArgumentException("Cannot transcode invalid UTF-16 string to UTF-8 JSON text.");
                }
                else
                {
                    index++;
                }
            }

            SkipWhiteSpace();
            if (_index >= _json.Length)
            {
                throw Error(
                    "The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, while reading the input.",
                    _index);
            }

            var root = ParseValue();
            SkipWhiteSpace();
            if (_index < _json.Length)
            {
                throw Error($"'{Show(_index)}' is invalid after a single JSON value. Expected end of data.", _index);
            }

            return root;
        }

        /// <summary>
        ///     Gets the character of a short escape such as <c>\n</c>.
        /// </summary>
        /// <param name="escape">The character after the backslash, which the parser has checked.</param>
        /// <returns>The character it stands for.</returns>
        private static char DecodeShortEscape(char escape)
        {
            return escape switch
            {
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => escape,
            };
        }

        /// <summary>
        ///     Reads four hexadecimal digits that the parser has checked.
        /// </summary>
        /// <param name="raw">The text.</param>
        /// <param name="index">The index of the first digit.</param>
        /// <returns>The UTF-16 unit.</returns>
        private static char ReadHex(string raw, int index)
        {
            return (char)int.Parse(raw.Substring(index, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///     Creates the exception for an escape that forms a lone surrogate.
        /// </summary>
        /// <param name="unit">The UTF-16 unit that is not the expected surrogate.</param>
        /// <returns>The exception.</returns>
        private static InvalidOperationException InvalidSurrogate(char unit)
        {
            return new InvalidOperationException(
                $"Cannot read invalid UTF-16 JSON text as string. Invalid surrogate value: '0x{(int)unit:X}'.");
        }

        /// <summary>
        ///     Tells whether a character is JSON white space.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><see langword="true"/> for space, tab, line feed, and carriage return.</returns>
        private static bool IsWhiteSpace(char character)
        {
            return character is ' ' or '\t' or '\n' or '\r';
        }

        /// <summary>
        ///     Tells whether a character is a decimal digit.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><see langword="true"/> for <c>0</c> to <c>9</c>.</returns>
        private static bool IsDigit(char character)
        {
            return character is >= '0' and <= '9';
        }

        /// <summary>
        ///     Tells whether a character is a hexadecimal digit.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <returns><see langword="true"/> for <c>0</c> to <c>9</c>, <c>a</c> to <c>f</c>, and <c>A</c> to <c>F</c>.</returns>
        private static bool IsHexDigit(char character)
        {
            return IsDigit(character) || character is >= 'a' and <= 'f' or >= 'A' and <= 'F';
        }

        /// <summary>
        ///     Parses one value at the current position, after white space.
        /// </summary>
        /// <returns>The value.</returns>
        private JsonElement ParseValue()
        {
            var character = _json[_index];
            return character switch
            {
                '{' => ParseObject(),
                '[' => ParseArray(),
                '"' => new JsonElement(JsonValueKind.String, ParseString(), []),
                't' => ParseLiteral("true", JsonValueKind.True),
                'f' => ParseLiteral("false", JsonValueKind.False),
                'n' => ParseLiteral("null", JsonValueKind.Null),
                _ when character == '-' || IsDigit(character) => new JsonElement(JsonValueKind.Number, ParseNumber(), []),
                _ => throw Error($"'{Show(_index)}' is an invalid start of a value.", _index),
            };
        }

        /// <summary>
        ///     Parses an object whose opening brace is at the current position.
        /// </summary>
        /// <returns>The object.</returns>
        private JsonElement ParseObject()
        {
            Open("object");
            var properties = new List<JsonProperty>();
            SkipWhiteSpace();
            if (Peek() == '}')
            {
                return Close(JsonValueKind.Object, properties);
            }

            while (true)
            {
                if (_index >= _json.Length)
                {
                    throw Error(OpenContainerMessage, _index);
                }

                if (_json[_index] != '"')
                {
                    throw Error($"'{Show(_index)}' is an invalid start of a property name. Expected a '\"'.", _index);
                }

                var name = ParseString();
                SkipWhiteSpace();
                if (_index >= _json.Length)
                {
                    throw Error("Expected a value, but instead reached end of data.", _index);
                }

                if (_json[_index] != ':')
                {
                    throw Error($"'{Show(_index)}' is invalid after a property name. Expected a ':'.", _index);
                }

                _index++;
                SkipWhiteSpace();
                if (_index >= _json.Length)
                {
                    throw Error(OpenContainerMessage, _index);
                }

                properties.Add(new JsonProperty(name, ParseValue()));
                if (!ReadSeparator('}', "object"))
                {
                    return Close(JsonValueKind.Object, properties);
                }
            }
        }

        /// <summary>
        ///     Parses an array whose opening bracket is at the current position.
        /// </summary>
        /// <remarks>
        ///     The items are checked and then dropped: the arguments never read inside an array.
        /// </remarks>
        /// <returns>The array.</returns>
        private JsonElement ParseArray()
        {
            Open("array");
            SkipWhiteSpace();
            if (Peek() == ']')
            {
                return Close(JsonValueKind.Array, []);
            }

            while (true)
            {
                if (_index >= _json.Length)
                {
                    throw Error(OpenContainerMessage, _index);
                }

                ParseValue();
                if (!ReadSeparator(']', "array"))
                {
                    return Close(JsonValueKind.Array, []);
                }
            }
        }

        /// <summary>
        ///     Enters an object or array whose opening character is at the current position.
        /// </summary>
        /// <param name="kind">The word for the container in the depth message.</param>
        private void Open(string kind)
        {
            if (++_depth > MaxDepth)
            {
                throw Error($"The maximum configured depth of {MaxDepth} has been exceeded. Cannot read next JSON {kind}.", _index);
            }

            _index++;
        }

        /// <summary>
        ///     Leaves an object or array whose closing character is at the current position.
        /// </summary>
        /// <param name="kind">The kind of the container.</param>
        /// <param name="properties">The properties of an object, else empty.</param>
        /// <returns>The container.</returns>
        private JsonElement Close(JsonValueKind kind, IReadOnlyList<JsonProperty> properties)
        {
            _depth--;
            _index++;
            return new JsonElement(kind, string.Empty, properties);
        }

        /// <summary>
        ///     Reads what follows a value inside a container: a comma before the next member, or the closing character.
        /// </summary>
        /// <param name="close">The closing character of the container.</param>
        /// <param name="kind">The word for the container in the trailing comma message.</param>
        /// <returns>
        ///     <see langword="true"/> after a comma, positioned at the next member; <see langword="false"/> when the
        ///     current position is the closing character.
        /// </returns>
        private bool ReadSeparator(char close, string kind)
        {
            SkipWhiteSpace();
            if (_index >= _json.Length)
            {
                throw Error(OpenContainerMessage, _index);
            }

            var character = _json[_index];
            if (character == close)
            {
                return false;
            }

            if (character is '}' or ']')
            {
                throw Error($"'{character}' is invalid without a matching open.", _index);
            }

            if (character != ',')
            {
                throw Error($"'{Show(_index)}' is invalid after a value. Expected either ',', '}}', or ']'.", _index);
            }

            var comma = _index++;
            SkipWhiteSpace();
            if (_index >= _json.Length)
            {
                throw Error("Expected start of a property name or value, but instead reached end of data.", comma);
            }

            if (_json[_index] == close)
            {
                throw Error(
                    $"The JSON {kind} contains a trailing comma at the end which is not supported in this mode. Change the reader options.",
                    _index);
            }

            return true;
        }

        /// <summary>
        ///     Parses a string whose opening quote is at the current position and checks its escapes.
        /// </summary>
        /// <returns>The text between the quotes, with its escapes.</returns>
        private string ParseString()
        {
            var start = ++_index;
            while (true)
            {
                if (_index >= _json.Length)
                {
                    throw Error(EndOfStringMessage, _index);
                }

                var character = _json[_index];
                if (character == '"')
                {
                    return _json.Substring(start, _index++ - start);
                }

                if (character < ' ')
                {
                    throw Error(
                        $"'0x{(int)character:X2}' is invalid within a JSON string. The string should be correctly escaped.",
                        _index);
                }

                _index++;
                if (character == '\\')
                {
                    CheckEscape();
                }
            }
        }

        /// <summary>
        ///     Checks the escape whose backslash has just been read.
        /// </summary>
        private void CheckEscape()
        {
            if (_index >= _json.Length)
            {
                throw Error(EndOfStringMessage, _index);
            }

            var escape = _json[_index];
            if (escape is '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't')
            {
                _index++;
                return;
            }

            if (escape != 'u')
            {
                throw Error(
                    $"'{Show(_index)}' is an invalid escapable character within a JSON string. The string should be correctly escaped.",
                    _index);
            }

            _index++;
            for (var digit = 0; digit < 4; digit++, _index++)
            {
                if (_index >= _json.Length)
                {
                    throw Error(EndOfStringMessage, _index);
                }

                if (!IsHexDigit(_json[_index]))
                {
                    throw Error(
                        $"'{Show(_index)}' is not a hex digit following '\\u' within a JSON string. The string should be correctly escaped.",
                        _index);
                }
            }
        }

        /// <summary>
        ///     Parses a number whose first character is at the current position.
        /// </summary>
        /// <returns>The text of the number.</returns>
        private string ParseNumber()
        {
            var start = _index;
            if (_json[_index] == '-')
            {
                _index++;
                RequireDigit("immediately after a sign character ('+' or '-')");
            }

            // The integer part is a single zero or a run of digits that does not start with zero
            if (_json[_index] == '0')
            {
                _index++;
                if (_index < _json.Length && IsDigit(_json[_index]))
                {
                    throw Error($"Invalid leading zero before '{_json[_index]}'.", _index);
                }
            }
            else
            {
                SkipDigits();
            }

            if (_index < _json.Length && _json[_index] == '.')
            {
                _index++;
                RequireDigit("immediately after a decimal point ('.')");
                SkipDigits();
            }

            if (_index < _json.Length && _json[_index] is 'e' or 'E')
            {
                _index++;
                if (_index < _json.Length && _json[_index] is '+' or '-')
                {
                    _index++;
                }

                RequireDigit("immediately after a sign character ('+' or '-')");
                SkipDigits();
            }

            CheckEndOfNumber();
            return _json.Substring(start, _index - start);
        }

        /// <summary>
        ///     Requires a digit at the current position of a number.
        /// </summary>
        /// <param name="after">Where in the number the digit is expected, for the message.</param>
        private void RequireDigit(string after)
        {
            if (_index >= _json.Length)
            {
                throw Error("Expected a digit ('0'-'9'), but instead reached end of data.", _index);
            }

            if (!IsDigit(_json[_index]))
            {
                throw Error($"'{Show(_index)}' is invalid within a number, {after}. Expected a digit ('0'-'9').", _index);
            }
        }

        /// <summary>
        ///     Moves past a run of digits.
        /// </summary>
        private void SkipDigits()
        {
            while (_index < _json.Length && IsDigit(_json[_index]))
            {
                _index++;
            }
        }

        /// <summary>
        ///     Requires a delimiter, or the end of a text that is a lone number, after a number.
        /// </summary>
        private void CheckEndOfNumber()
        {
            if (_index >= _json.Length)
            {
                // A number cannot be seen to end inside an object or an array that the text does not close
                if (_depth > 0)
                {
                    throw Error($"'{_json[_index - 1]}' is an invalid end of a number. Expected a delimiter.", _index);
                }

                return;
            }

            var character = _json[_index];
            if (!IsWhiteSpace(character) && character is not (',' or '}' or ']'))
            {
                throw Error($"'{Show(_index)}' is an invalid end of a number. Expected a delimiter.", _index);
            }
        }

        /// <summary>
        ///     Parses a literal whose first character is at the current position.
        /// </summary>
        /// <param name="literal">The literal that the first character starts.</param>
        /// <param name="kind">The kind of the literal.</param>
        /// <returns>The value.</returns>
        private JsonElement ParseLiteral(string literal, JsonValueKind kind)
        {
            var start = _index;
            for (var offset = 0; offset < literal.Length; offset++, _index++)
            {
                if (_index >= _json.Length || _json[_index] != literal[offset])
                {
                    // The message quotes the text up to and including the first character that differs
                    var length = Math.Min(_index + 1, _json.Length) - start;
                    throw Error(
                        $"'{_json.Substring(start, length)}' is an invalid JSON literal. Expected the literal '{literal}'.",
                        Math.Min(_index, _json.Length));
                }
            }

            return new JsonElement(kind, string.Empty, []);
        }

        /// <summary>
        ///     Moves past white space.
        /// </summary>
        private void SkipWhiteSpace()
        {
            while (_index < _json.Length && IsWhiteSpace(_json[_index]))
            {
                _index++;
            }
        }

        /// <summary>
        ///     Gets the character at a position, or the null character at the end.
        /// </summary>
        /// <returns>The character.</returns>
        private char Peek()
        {
            return _index < _json.Length ? _json[_index] : '\0';
        }

        /// <summary>
        ///     Shows a character in a message: printable ASCII as it is, anything else as its first UTF-8 byte.
        /// </summary>
        /// <param name="index">The index of the character.</param>
        /// <returns>The text for the message.</returns>
        private string Show(int index)
        {
            var character = _json[index];
            if (character is >= ' ' and < '\u007F')
            {
                return character.ToString();
            }

            var length = char.IsHighSurrogate(character) ? 2 : 1;
            var first = Encoding.UTF8.GetBytes(_json.Substring(index, length))[0];
            return $"0x{first:X2}";
        }

        /// <summary>
        ///     Creates the exception for invalid JSON with the line number and the byte position in the line.
        /// </summary>
        /// <param name="reason">The reason.</param>
        /// <param name="index">The index of the character where the text is invalid.</param>
        /// <returns>The exception.</returns>
        private FormatException Error(string reason, int index)
        {
            var lineStart = _json.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            if (index == 0)
            {
                lineStart = 0;
            }

            var line = 0;
            for (var position = 0; position < lineStart; position++)
            {
                if (_json[position] == '\n')
                {
                    line++;
                }
            }

            var bytes = Encoding.UTF8.GetByteCount(_json.Substring(lineStart, index - lineStart));
            return new FormatException(
                $"{reason} LineNumber: {line.ToString(CultureInfo.InvariantCulture)} | BytePositionInLine: {bytes.ToString(CultureInfo.InvariantCulture)}.");
        }
    }
}
#endif
