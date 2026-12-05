#if !NET
using System.Globalization;
using System.Text;

namespace DemaConsulting.HelpCards.Presentation;

/// <content>
///     The JSON writer that the documents are written with on .NET Standard 2.0, which has no <c>System.Text.Json</c>.
/// </content>
internal static partial class JsonDocumentWriter
{
    /// <summary>
    ///     Writes compact JSON text with the members of <c>System.Text.Json.Utf8JsonWriter</c> that the documents use,
    ///     so the same document code compiles for every target framework.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The package must not depend on other packages, and <c>System.Text.Json</c> is not part of
    ///         .NET Standard 2.0, so this target writes its JSON with this writer instead. The output is the output
    ///         of <c>Utf8JsonWriter</c> with <c>JavaScriptEncoder.UnsafeRelaxedJsonEscaping</c>: no white space;
    ///         <c>"</c> and <c>\</c> escaped with a backslash; backspace, tab, line feed, form feed, and carriage return
    ///         as <c>\b</c>, <c>\t</c>, <c>\n</c>, <c>\f</c>, and <c>\r</c>; every other control character, every
    ///         space other than the ASCII space, the line and paragraph separators, the byte order mark, private use
    ///         and unassigned characters, and every character outside the Basic Multilingual Plane as <c>\uXXXX</c>
    ///         with upper-case digits (a surrogate pair as two escapes, a lone surrogate as the escape of the
    ///         replacement character); every other character as it is; and integers in invariant digits. Which
    ///         characters are unassigned is the knowledge of the running framework, so a character that a newer
    ///         Unicode version assigns can be escaped here but not on .NET 8 and later.
    ///     </para>
    ///     <para>
    ///         The writer trusts its callers to write a well-formed document; it does not check the nesting. An
    ///         instance writes one document and is not safe for concurrent use.
    ///     </para>
    /// </remarks>
    internal sealed class Utf8JsonWriter
    {
        /// <summary>
        ///     The upper-case hexadecimal digits of an escape.
        /// </summary>
        private const string HexDigits = "0123456789ABCDEF";

        /// <summary>
        ///     The replacement character, which stands for a lone surrogate.
        /// </summary>
        private const char ReplacementCharacter = (char)0xFFFD;

        /// <summary>
        ///     The byte order mark, the one format character that the relaxed encoder escapes.
        /// </summary>
        private const char ByteOrderMark = (char)0xFEFF;

        /// <summary>
        ///     The JSON text written so far.
        /// </summary>
        private readonly StringBuilder _json = new();

        /// <summary>
        ///     Whether the next value or property name follows a sibling and needs a separating comma.
        /// </summary>
        private bool _needsComma;

        /// <summary>
        ///     Writes the start of an object.
        /// </summary>
        public void WriteStartObject()
        {
            StartValue();
            _json.Append('{');
            _needsComma = false;
        }

        /// <summary>
        ///     Writes a property name and the start of an object as its value.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        public void WriteStartObject(string propertyName)
        {
            WritePropertyName(propertyName);
            WriteStartObject();
        }

        /// <summary>
        ///     Writes the end of an object.
        /// </summary>
        public void WriteEndObject()
        {
            _json.Append('}');
            _needsComma = true;
        }

        /// <summary>
        ///     Writes the start of an array.
        /// </summary>
        public void WriteStartArray()
        {
            StartValue();
            _json.Append('[');
            _needsComma = false;
        }

        /// <summary>
        ///     Writes a property name and the start of an array as its value.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        public void WriteStartArray(string propertyName)
        {
            WritePropertyName(propertyName);
            WriteStartArray();
        }

        /// <summary>
        ///     Writes the end of an array.
        /// </summary>
        public void WriteEndArray()
        {
            _json.Append(']');
            _needsComma = true;
        }

        /// <summary>
        ///     Writes a property name; the next call writes its value.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        public void WritePropertyName(string propertyName)
        {
            StartValue();
            AppendString(propertyName);
            _json.Append(':');
            _needsComma = false;
        }

        /// <summary>
        ///     Writes a property with a string value, or with <c>null</c> when the value is <see langword="null"/>.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="value">The value.</param>
        public void WriteString(string propertyName, string? value)
        {
            WritePropertyName(propertyName);
            WriteStringValue(value);
        }

        /// <summary>
        ///     Writes a string value, or <c>null</c> when the value is <see langword="null"/>.
        /// </summary>
        /// <param name="value">The value.</param>
        public void WriteStringValue(string? value)
        {
            StartValue();
            if (value is null)
            {
                _json.Append("null");
            }
            else
            {
                AppendString(value);
            }

            _needsComma = true;
        }

        /// <summary>
        ///     Writes a property with an integer value.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="value">The value.</param>
        public void WriteNumber(string propertyName, int value)
        {
            WritePropertyName(propertyName);
            StartValue();
            _json.Append(value.ToString(CultureInfo.InvariantCulture));
            _needsComma = true;
        }

        /// <summary>
        ///     Writes a property with a Boolean value.
        /// </summary>
        /// <param name="propertyName">The property name.</param>
        /// <param name="value">The value.</param>
        public void WriteBoolean(string propertyName, bool value)
        {
            WritePropertyName(propertyName);
            StartValue();
            _json.Append(value ? "true" : "false");
            _needsComma = true;
        }

        /// <summary>
        ///     Gets the JSON text written so far.
        /// </summary>
        /// <returns>The JSON text.</returns>
        public override string ToString()
        {
            return _json.ToString();
        }

        /// <summary>
        ///     Writes the comma that separates a value or property name from the sibling before it.
        /// </summary>
        private void StartValue()
        {
            if (_needsComma)
            {
                _json.Append(',');
            }
        }

        /// <summary>
        ///     Appends a JSON string literal with the escapes described on the class.
        /// </summary>
        /// <param name="text">The text.</param>
        private void AppendString(string text)
        {
            _json.Append('"');
            for (var index = 0; index < text.Length; index++)
            {
                var character = text[index];
                switch (character)
                {
                    case '"':
                        _json.Append("\\\"");
                        break;
                    case '\\':
                        _json.Append("\\\\");
                        break;
                    case '\b':
                        _json.Append("\\b");
                        break;
                    case '\t':
                        _json.Append("\\t");
                        break;
                    case '\n':
                        _json.Append("\\n");
                        break;
                    case '\f':
                        _json.Append("\\f");
                        break;
                    case '\r':
                        _json.Append("\\r");
                        break;
                    default:
                        AppendOther(text, ref index);
                        break;
                }
            }

            _json.Append('"');
        }

        /// <summary>
        ///     Appends a character that has no short escape: printable ASCII and the characters of
        ///     <see cref="IsWrittenAsIs"/> as they are, a valid surrogate pair as two escapes, a lone surrogate as the
        ///     escape of the replacement character, and anything else as one escape.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The index of the character; moved past the low surrogate of a pair.</param>
        private void AppendOther(string text, ref int index)
        {
            var character = text[index];
            if (character is >= ' ' and < FirstEscapedCharacter || (character > FirstEscapedCharacter && IsWrittenAsIs(character)))
            {
                _json.Append(character);
            }
            else if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                AppendEscape(character);
                AppendEscape(text[++index]);
            }
            else
            {
                AppendEscape(char.IsSurrogate(character) ? ReplacementCharacter : character);
            }
        }

        /// <summary>
        ///     Determines whether a character of the Basic Multilingual Plane beyond ASCII is written as it is, as the
        ///     relaxed encoder of <c>System.Text.Json</c> writes it.
        /// </summary>
        /// <param name="character">The character, not a surrogate.</param>
        /// <returns>
        ///     <see langword="false"/> for controls, spaces, line and paragraph separators, the byte order mark, private
        ///     use, surrogates, and unassigned characters; <see langword="true"/> otherwise.
        /// </returns>
        private static bool IsWrittenAsIs(char character)
        {
            return character != ByteOrderMark
                && CharUnicodeInfo.GetUnicodeCategory(character) is not (UnicodeCategory.Control
                    or UnicodeCategory.SpaceSeparator
                    or UnicodeCategory.LineSeparator
                    or UnicodeCategory.ParagraphSeparator
                    or UnicodeCategory.PrivateUse
                    or UnicodeCategory.Surrogate
                    or UnicodeCategory.OtherNotAssigned);
        }

        /// <summary>
        ///     Appends the <c>\uXXXX</c> escape of one UTF-16 unit with upper-case digits.
        /// </summary>
        /// <param name="unit">The UTF-16 unit.</param>
        private void AppendEscape(char unit)
        {
            _json.Append("\\u")
                .Append(HexDigits[(unit >> 12) & 0xF])
                .Append(HexDigits[(unit >> 8) & 0xF])
                .Append(HexDigits[(unit >> 4) & 0xF])
                .Append(HexDigits[unit & 0xF]);
        }
    }
}
#endif
