using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Tomlet.Attributes;
using Tomlet.Exceptions;
using Tomlet.Extensions;
using Tomlet.Models;

namespace Tomlet;

public class TomlParser
{
    private static readonly char[] TrueChars = {'t', 'r', 'u', 'e'};
    private static readonly char[] FalseChars = {'f', 'a', 'l', 's', 'e'};

    private readonly TomlParserOptions _options;
    private int _lineNumber = 1;

    private TomlTable? _currentTable;

    public TomlParser(TomlParserOptions? options = null)
    {
        _options = options ?? TomlParserOptions.Default;
    }

    // ReSharper disable once UnusedMember.Global
    [ExcludeFromCodeCoverage]
    public static TomlDocument ParseFile(string filePath, TomlParserOptions? options = null)
    {
        var fileContent = File.ReadAllText(filePath);
        var parser = new TomlParser(options);
        return parser.Parse(fileContent);
    }

    public TomlDocument Parse(string input)
    {
        try
        {
            var document = new TomlDocument();
            using var reader = new TomletStringReader(input);

            string? lastPrecedingComment = null;
            while (reader.TryPeek(out _))
            {
                //We have more to read.
                //By the time we get back to this position in the main loop, we've fully consumed any structure.
                //So that means we're at the start of a line - which could be a comment, table-array or table header, a key-value pair, or just whitespace.
                _lineNumber += reader.SkipAnyNewlineOrWhitespace(_lineNumber);

                lastPrecedingComment = ReadAnyPotentialMultilineComment(reader);

                if (!reader.TryPeek(out var nextChar))
                    break;

                if (nextChar == '[')
                {
                    reader.Read(); //Consume the [

                    //Table or table-array?
                    if (!reader.TryPeek(out var potentialSecondBracket))
                        throw new TomlEndOfFileException(_lineNumber);

                    TomlValue valueFromSquareBracket;
                    if (potentialSecondBracket != '[')
                        valueFromSquareBracket = ReadTableStatement(reader, document);
                    else
                        valueFromSquareBracket = ReadTableArrayStatement(reader, document);

                    valueFromSquareBracket.Comments.PrecedingComment = lastPrecedingComment;

                    continue; //Restart loop.
                }

                ReadKeyValuePair(reader, out var keyParts, out var value);

                value.Comments.PrecedingComment = lastPrecedingComment;
                lastPrecedingComment = null;

                if (_currentTable != null)
                    _currentTable.ParserPutValue(keyParts, value, _lineNumber);
                else
                    document.ParserPutValue(keyParts, value, _lineNumber);

                //Read up until the end of the line, ignoring any comments or whitespace
                reader.SkipWhitespace();

                //Ensure we have a newline
                reader.SkipPotentialCarriageReturn(_lineNumber);
                if (!reader.ExpectAndConsume('\n') && reader.TryPeek(out var shouldHaveBeenLf))
                    //Not EOF and found a non-newline char
                    throw new TomlMissingNewlineException(_lineNumber, (char) shouldHaveBeenLf);

                _lineNumber++; //We've consumed a newline, move to the next line number.
            }

            document.TrailingComment = lastPrecedingComment;

            return document;
        }
        catch (Exception e) when (e is not TomlException)
        {
            throw new TomlInternalException(_lineNumber, e);
        }
    }

    private void ReadKeyValuePair(TomletStringReader reader, out List<string> keyParts, out TomlValue value)
    {
        keyParts = ReadKeyParts(reader, c => c.IsEquals() || c.IsHashSign());

        reader.SkipWhitespace();
        if (!reader.ExpectAndConsume('='))
        {
            if (reader.TryPeek(out var shouldHaveBeenEquals))
                throw new TomlMissingEqualsException(_lineNumber, (char) shouldHaveBeenEquals);

            throw new TomlEndOfFileException(_lineNumber);
        }

        reader.SkipWhitespace();

        value = ReadValue(reader);
    }

    private List<string> ReadKeyParts(TomletStringReader reader, Func<int, bool> charSignalsEndOfKey)
    {
        var parts = new List<string>();
        reader.SkipWhitespace();

        if (!reader.TryPeek(out var firstChar))
            throw new TomlEndOfFileException(_lineNumber);

        if (firstChar.IsEquals())
            throw new NoTomlKeyException(_lineNumber);

        while (reader.TryPeek(out var nextChar))
        {
            if (nextChar.IsPeriod())
                throw new TomlDoubleDottedKeyException(_lineNumber);

            if (charSignalsEndOfKey(nextChar))
            {
                if (parts.Count > 0)
                    throw new TomlDoubleDottedKeyException(_lineNumber);

                return parts;
            }

            var wasQuoted = false;
            var part = string.Empty;
            if (nextChar.IsDoubleQuote())
            {
                wasQuoted = true;
                reader.Read();
                if (reader.TryPeek(out var maybeSecond) && maybeSecond.IsDoubleQuote())
                {
                    reader.Read();
                    if (reader.TryPeek(out var maybeThird) && maybeThird.IsDoubleQuote())
                        throw new TomlTripleQuotedKeyException(_lineNumber);

                    part = string.Empty;
                }
                else
                {
                    try
                    {
                        part = ReadSingleLineBasicString(reader, false).StringValue;
                    }
                    catch (UnterminatedTomlStringException)
                    {
                        throw new UnterminatedTomlKeyException(_lineNumber);
                    }

                    if (!reader.ExpectAndConsume('"'))
                        throw new UnterminatedTomlKeyException(_lineNumber);
                }
            }
            else if (nextChar.IsSingleQuote())
            {
                wasQuoted = true;
                reader.Read();
                if (reader.TryPeek(out var maybeSecond) && maybeSecond.IsSingleQuote())
                {
                    reader.Read();
                    if (reader.TryPeek(out var maybeThird) && maybeThird.IsSingleQuote())
                        throw new TomlTripleQuotedKeyException(_lineNumber);

                    part = string.Empty;
                }
                else
                {
                    try
                    {
                        part = ReadSingleLineLiteralString(reader, false).StringValue;
                    }
                    catch (UnterminatedTomlStringException)
                    {
                        throw new UnterminatedTomlKeyException(_lineNumber);
                    }

                    if (!reader.ExpectAndConsume('\''))
                        throw new UnterminatedTomlKeyException(_lineNumber);
                }
            }
            else
            {
                var sb = new StringBuilder();
                while (reader.TryPeek(out var bareChar))
                {
                    bareChar.EnsureLegalChar(_lineNumber);

                    if (bareChar.IsWhitespace() || bareChar.IsPeriod() || bareChar.IsNewline() || charSignalsEndOfKey(bareChar))
                        break;

                    if (!bareChar.IsValidBareKeyChar())
                        throw new InvalidTomlKeyException(((char) bareChar).ToString());

                    sb.Append((char) reader.Read());
                }

                if (sb.Length == 0)
                    throw new NoTomlKeyException(_lineNumber);

                part = sb.ToString();
            }

            parts.Add(part);

            var whitespaceCount = reader.SkipWhitespace();

            if (!reader.TryPeek(out var afterPart))
                return parts;

            if (afterPart.IsPeriod())
            {
                reader.Read();
                reader.SkipWhitespace();
                if (!reader.TryPeek(out _))
                    throw new TomlEndOfFileException(_lineNumber);
                continue;
            }

            if (charSignalsEndOfKey(afterPart))
                return parts;

            if (!wasQuoted && whitespaceCount > 0)
                throw new TomlWhitespaceInKeyException(_lineNumber);

            return parts;
        }

        throw new TomlEndOfFileException(_lineNumber);
    }

    private TomlValue ReadValue(TomletStringReader reader)
    {
        if (!reader.TryPeek(out var startOfValue))
            throw new TomlEndOfFileException(_lineNumber);

        TomlValue value;
        switch (startOfValue)
        {
            case '[':
                //Array
                value = ReadArray(reader);
                break;
            case '{':
                //Inline table
                value = ReadInlineTable(reader);
                break;
            case '"':
            case '\'':
                //Basic or Literal String, maybe multiline
                var startQuote = reader.Read();
                var maybeSecondQuote = reader.Peek();
                if (maybeSecondQuote != startQuote)
                    //Second char is not first, this is a single-line string.
                    value = startQuote.IsSingleQuote() ? ReadSingleLineLiteralString(reader) : ReadSingleLineBasicString(reader);
                else
                {
                    reader.Read(); //Consume second char

                    //Check the third char. If it's another quote, we have a multiline string. If it's whitespace, a newline, part of an inline array, or a #, we have an empty string.
                    //Anything else is an error.
                    var maybeThirdQuote = reader.Peek();
                    if (maybeThirdQuote == startQuote)
                    {
                        reader.Read(); //Consume the third opening quote, for simplicity's sake.
                        value = startQuote.IsSingleQuote() ? ReadMultiLineLiteralString(reader) : ReadMultiLineBasicString(reader);
                    }
                    else if (maybeThirdQuote.IsWhitespace() || maybeThirdQuote.IsNewline() || maybeThirdQuote.IsHashSign() || maybeThirdQuote.IsComma() || maybeThirdQuote.IsEndOfArrayChar() || maybeThirdQuote == -1)
                    {
                        value = TomlString.Empty;
                    }
                    else
                    {
                        throw new TomlStringException(_lineNumber);
                    }
                }

                break;
            case '+':
            case '-':
            case '0':
            case '1':
            case '2':
            case '3':
            case '4':
            case '5':
            case '6':
            case '7':
            case '8':
            case '9':
            case 'i':
            case 'n':
                //I kind of hate that but it's probably fast.
                //Number. Maybe floating-point.
                //i and n indicate special floating point values (inf and nan).

                var stringValue = reader.ReadWhile(valueChar => !valueChar.IsEquals() && !valueChar.IsNewline() && !valueChar.IsHashSign() && !valueChar.IsComma() && !valueChar.IsEndOfArrayChar() && !valueChar.IsEndOfInlineObjectChar())
                    .Trim(' ', '\t');

                if (stringValue.Contains(':') || stringValue.Contains('T') || stringValue.Contains('t') || stringValue.Contains(' ') || stringValue.Contains('Z') || stringValue.Contains('z'))
                    value = TomlDateTimeUtils.ParseDateString(stringValue, _lineNumber, _options.SpecVersion) ?? throw new InvalidTomlDateTimeException(_lineNumber, stringValue);
                else if (stringValue.Contains('.') || ((stringValue.Contains('e') || stringValue.Contains('E')) && !stringValue.StartsWith("0x")) || stringValue.Contains('n') || stringValue.Contains('i'))
                    value = TomlDouble.Parse(stringValue) ?? TomlDateTimeUtils.ParseDateString(stringValue, _lineNumber, _options.SpecVersion) ?? throw new InvalidTomlNumberException(_lineNumber, stringValue);
                else
                    value = TomlLong.Parse(stringValue) ?? TomlDateTimeUtils.ParseDateString(stringValue, _lineNumber, _options.SpecVersion) ?? throw new InvalidTomlNumberException(_lineNumber, stringValue);

                break;
            case 't':
            {
                //Either "true" or an error
                var charsRead = reader.ReadChars(4);

                if (!TrueChars.SequenceEqual(charsRead))
                    throw new TomlInvalidValueException(_lineNumber, (char) startOfValue);

                value = TomlBoolean.True;
                break;
            }
            case 'f':
            {
                //Either "false" or an error
                var charsRead = reader.ReadChars(5);

                if (!FalseChars.SequenceEqual(charsRead))
                    throw new TomlInvalidValueException(_lineNumber, (char) startOfValue);

                value = TomlBoolean.False;
                break;
            }
            default:
                throw new TomlInvalidValueException(_lineNumber, (char) startOfValue);
        }

        reader.SkipWhitespace();
        value.Comments.InlineComment = ReadAnyPotentialInlineComment(reader);

        return value;
    }

    private TomlValue ReadSingleLineBasicString(TomletStringReader reader, bool consumeClosingQuote = true)
    {
        var content = new StringBuilder();

        var escapeMode = false;
        var unicodeDigitsRemaining = 0;

        var unicodeStringBuilder = new StringBuilder();
        while (reader.TryPeek(out var nextChar))
        {
            nextChar.EnsureLegalChar(_lineNumber);
            if (nextChar == '"' && !escapeMode)
                break;

            reader.Read();

            if (nextChar == '\\' && !escapeMode)
            {
                escapeMode = true;
                continue;
            }

            if (escapeMode)
            {
                escapeMode = false;
                var toAppend = HandleEscapedChar(nextChar, out unicodeDigitsRemaining);

                if (toAppend.HasValue)
                    content.Append(toAppend.Value);
                continue;
            }

            if (unicodeDigitsRemaining > 0)
            {
                if (!((char) nextChar).IsHexDigit())
                    throw new InvalidTomlEscapeException(_lineNumber, $"\\{UnicodeEscapePrefix(unicodeDigitsRemaining)}{unicodeStringBuilder}{(char) nextChar}");

                unicodeStringBuilder.Append((char) nextChar);

                if (unicodeStringBuilder.Length == unicodeDigitsRemaining)
                {
                    content.Append(DecipherUnicodeEscapeSequence(unicodeStringBuilder.ToString(), unicodeDigitsRemaining));

                    unicodeDigitsRemaining = 0;
                    unicodeStringBuilder = new StringBuilder();
                }

                continue;
            }

            if (nextChar.IsNewline())
                throw new UnterminatedTomlStringException(_lineNumber);

            content.Append((char) nextChar);
        }

        if (escapeMode || unicodeDigitsRemaining > 0)
            throw new InvalidTomlEscapeException(_lineNumber, $"\\{(unicodeDigitsRemaining > 0 ? UnicodeEscapePrefix(unicodeDigitsRemaining) : ' ')}{unicodeStringBuilder}");

        if (consumeClosingQuote)
        {
            if (!reader.ExpectAndConsume('"'))
                throw new UnterminatedTomlStringException(_lineNumber);
        }

        return new TomlString(content.ToString());
    }

    private static char UnicodeEscapePrefix(int digits) => digits switch
    {
        2 => 'x',
        4 => 'u',
        _ => 'U'
    };

    private string DecipherUnicodeEscapeSequence(string unicodeString, int expectedDigits)
    {
        if (unicodeString.Any(c => !c.IsHexDigit()))
            throw new InvalidTomlEscapeException(_lineNumber, $"\\{UnicodeEscapePrefix(expectedDigits)}{unicodeString}");

        var codePoint = int.Parse(unicodeString, NumberStyles.HexNumber);
        if (codePoint is >= 0xD800 and <= 0xDFFF || codePoint > 0x10FFFF)
            throw new InvalidTomlEscapeException(_lineNumber, $"\\{UnicodeEscapePrefix(expectedDigits)}{unicodeString}");

        return char.ConvertFromUtf32(codePoint);
    }

    private char? HandleEscapedChar(int escapedChar, out int unicodeDigitsRemaining, bool allowNewline = false)
    {
        unicodeDigitsRemaining = 0;

        char toAppend;
        switch (escapedChar)
        {
            case 'b':
                toAppend = '\b';
                break;
            case 't':
                toAppend = '\t';
                break;
            case 'n':
                toAppend = '\n';
                break;
            case 'f':
                toAppend = '\f';
                break;
            case 'r':
                toAppend = '\r';
                break;
            case 'e' when _options.SpecVersion >= TomlSpecVersion.Toml1_1:
                toAppend = '\u001b';
                break;
            case '"':
                toAppend = '"';
                break;
            case '\\':
                toAppend = '\\';
                break;
            case 'x' when _options.SpecVersion >= TomlSpecVersion.Toml1_1:
                unicodeDigitsRemaining = 2;
                return null;
            case 'u':
                unicodeDigitsRemaining = 4;
                return null;
            case 'U':
                unicodeDigitsRemaining = 8;
                return null;
            default:
                if (allowNewline && escapedChar.IsNewline())
                    return null;
                throw new InvalidTomlEscapeException(_lineNumber, $"\\{(char) escapedChar}");
        }

        return toAppend;
    }

    private TomlValue ReadSingleLineLiteralString(TomletStringReader reader, bool consumeClosingQuote = true)
    {
        //Literally (hah) just read until a single-quote
        var stringContent = reader.ReadWhile(valueChar => !valueChar.IsSingleQuote() && !valueChar.IsNewline());
            
        foreach (var i in stringContent.Select(c => (int) c)) 
            i.EnsureLegalChar(_lineNumber);

        if (!reader.TryPeek(out var terminatingChar))
            //Unexpected EOF
            throw new TomlEndOfFileException(_lineNumber);

        if (!terminatingChar.IsSingleQuote())
            throw new UnterminatedTomlStringException(_lineNumber);

        if (consumeClosingQuote)
            reader.Read(); //Consume terminating quote.

        return new TomlString(stringContent);
    }

    private TomlValue ReadMultiLineLiteralString(TomletStringReader reader)
    {
        var content = new StringBuilder();
        var closed = false;
        _lineNumber += reader.SkipAnyNewline(_lineNumber);
        while (reader.TryPeek(out _))
        {
            var nextChar = reader.Read();
            nextChar.EnsureLegalChar(_lineNumber);

            if (nextChar == '\r' && (!reader.TryPeek(out var afterCr) || afterCr != '\n'))
                throw new TomlUnescapedUnicodeControlCharException(_lineNumber, '\r');

            if (!nextChar.IsSingleQuote())
            {
                content.Append((char) nextChar);

                if (nextChar == '\n')
                    _lineNumber++;

                continue;
            }

            if (!reader.TryPeek(out var potentialSecondQuote) || !potentialSecondQuote.IsSingleQuote())
            {
                content.Append('\'');
                continue;
            }

            reader.Read();

            if (!reader.TryPeek(out var potentialThirdQuote) || !potentialThirdQuote.IsSingleQuote())
            {
                content.Append('\'');
                content.Append('\'');
                continue;
            }

            reader.Read();

            if (!reader.TryPeek(out var afterThirdQuote) || !afterThirdQuote.IsSingleQuote())
            {
                closed = true;
                break;
            }

            reader.Read();
            content.Append('\'');

            if (!reader.TryPeek(out var potentialFifthQuote) || !potentialFifthQuote.IsSingleQuote())
            {
                closed = true;
                break;
            }

            reader.Read();
            content.Append('\'');

            if (!reader.TryPeek(out var potentialSixthQuote) || !potentialSixthQuote.IsSingleQuote())
            {
                closed = true;
                break;
            }

            throw new TripleQuoteInTomlMultilineLiteralException(_lineNumber);
        }

        if (!closed)
            throw new UnterminatedTomlStringException(_lineNumber);

        return new TomlString(content.ToString());
    }

    private TomlValue ReadMultiLineBasicString(TomletStringReader reader)
    {
        var content = new StringBuilder();
        var closed = false;

        var escapeMode = false;
        var unicodeDigitsRemaining = 0;

        var unicodeStringBuilder = new StringBuilder();

        _lineNumber += reader.SkipAnyNewline(_lineNumber);

        while (reader.TryPeek(out _))
        {
            var nextChar = reader.Read();
            nextChar.EnsureLegalChar(_lineNumber);

            if (nextChar == '\r' && (!reader.TryPeek(out var afterCr) || afterCr != '\n'))
                throw new TomlUnescapedUnicodeControlCharException(_lineNumber, '\r');

            if (nextChar == '\\' && !escapeMode)
            {
                escapeMode = true;
                continue;
            }

            if (escapeMode)
            {
                escapeMode = false;

                if (nextChar.IsWhitespace() || nextChar.IsNewline())
                {
                    var backtrack = 0;
                    var skipWhitespace = false;
                    while (reader.TryPeek(out var nextCharOnLine))
                    {
                        backtrack++;
                        reader.Read();

                        if (nextCharOnLine.IsNewline())
                        {
                            skipWhitespace = true;
                            break;
                        }

                        if (!nextCharOnLine.IsWhitespace())
                            break;
                    }

                    reader.Backtrack(backtrack);

                    if (skipWhitespace)
                    {
                        _lineNumber += reader.SkipAnyNewlineOrWhitespace(_lineNumber);
                        continue;
                    }
                }

                var toAppend = HandleEscapedChar(nextChar, out unicodeDigitsRemaining, true);

                if (toAppend.HasValue)
                    content.Append(toAppend.Value);
                else if (nextChar.IsNewline())
                {
                    if (nextChar == '\r' && !reader.ExpectAndConsume('\n'))
                        throw new TomlUnescapedUnicodeControlCharException(_lineNumber, '\r');

                    _lineNumber++;
                    _lineNumber += reader.SkipAnyNewlineOrWhitespace(_lineNumber);
                }

                continue;
            }

            if (unicodeDigitsRemaining > 0)
            {
                if (!((char) nextChar).IsHexDigit())
                    throw new InvalidTomlEscapeException(_lineNumber, $"\\{UnicodeEscapePrefix(unicodeDigitsRemaining)}{unicodeStringBuilder}{(char) nextChar}");

                unicodeStringBuilder.Append((char) nextChar);

                if (unicodeStringBuilder.Length == unicodeDigitsRemaining)
                {
                    content.Append(DecipherUnicodeEscapeSequence(unicodeStringBuilder.ToString(), unicodeDigitsRemaining));

                    unicodeDigitsRemaining = 0;
                    unicodeStringBuilder = new StringBuilder();
                }

                continue;
            }

            if (!nextChar.IsDoubleQuote())
            {
                if (nextChar == '\n')
                    _lineNumber++;

                content.Append((char) nextChar);
                continue;
            }

            if (!reader.TryPeek(out var potentialSecondQuote) || !potentialSecondQuote.IsDoubleQuote())
            {
                content.Append('"');
                continue;
            }

            reader.Read();

            if (!reader.TryPeek(out var potentialThirdQuote) || !potentialThirdQuote.IsDoubleQuote())
            {
                content.Append('"');
                content.Append('"');
                continue;
            }

            reader.Read();

            if (!reader.TryPeek(out var afterThirdQuote) || !afterThirdQuote.IsDoubleQuote())
            {
                closed = true;
                break;
            }

            reader.Read();
            content.Append('"');

            if (!reader.TryPeek(out var potentialFifthQuote) || !potentialFifthQuote.IsDoubleQuote())
            {
                closed = true;
                break;
            }

            reader.Read();
            content.Append('"');

            if (!reader.TryPeek(out var potentialSixthQuote) || !potentialSixthQuote.IsDoubleQuote())
            {
                closed = true;
                break;
            }

            throw new TripleQuoteInTomlMultilineSimpleStringException(_lineNumber);
        }

        if (!closed)
            throw new UnterminatedTomlStringException(_lineNumber);

        return new TomlString(content.ToString());
    }

    private TomlArray ReadArray(TomletStringReader reader)
    {
        if (!reader.ExpectAndConsume('['))
            throw new ArgumentException("Internal Tomlet Bug: ReadArray called and first char is not a [");

        _lineNumber += reader.SkipAnyCommentNewlineWhitespaceEtc(_lineNumber);

        var result = new TomlArray();

        while (reader.TryPeek(out _))
        {
            _lineNumber += reader.SkipAnyCommentNewlineWhitespaceEtc(_lineNumber);

            if (!reader.TryPeek(out var nextChar))
                throw new TomlEndOfFileException(_lineNumber);

            if (nextChar.IsEndOfArrayChar())
                break;

            result.ArrayValues.Add(ReadValue(reader));

            _lineNumber += reader.SkipAnyNewlineOrWhitespace(_lineNumber);

            if (!reader.TryPeek(out var postValueChar))
                throw new TomlEndOfFileException(_lineNumber);

            if (postValueChar.IsEndOfArrayChar())
                break;

            if (!postValueChar.IsComma())
                throw new TomlArraySyntaxException(_lineNumber, (char) postValueChar);

            reader.ExpectAndConsume(',');
        }

        if (!reader.ExpectAndConsume(']'))
            throw new TomlEndOfFileException(_lineNumber);

        return result;
    }

    private TomlTable ReadInlineTable(TomletStringReader reader)
    {
        if (!reader.ExpectAndConsume('{'))
            throw new ArgumentException("Internal Tomlet Bug: ReadInlineTable called and first char is not a {");

        var allowMultilineAndTrailingComma = _options.SpecVersion >= TomlSpecVersion.Toml1_1;

        if (allowMultilineAndTrailingComma)
            _lineNumber += reader.SkipAnyCommentNewlineWhitespaceEtc(_lineNumber);
        else
            reader.SkipWhitespace();

        if (!reader.TryPeek(out var firstChar))
            throw new TomlEndOfFileException(_lineNumber);

        var result = new TomlTable {Defined = true};

        if (!firstChar.IsEndOfInlineObjectChar())
        {
            while (reader.TryPeek(out _))
            {
                if (allowMultilineAndTrailingComma)
                    _lineNumber += reader.SkipAnyCommentNewlineWhitespaceEtc(_lineNumber);
                else
                    reader.SkipWhitespace();

                if (!reader.TryPeek(out var nextChar))
                    throw new TomlEndOfFileException(_lineNumber);

                if (nextChar.IsNewline())
                    throw new NewLineInTomlInlineTableException(_lineNumber);

                if (nextChar.IsEndOfInlineObjectChar())
                {
                    if (allowMultilineAndTrailingComma)
                        break;

                    throw new TomlInlineTableSeparatorException(_lineNumber, (char) nextChar);
                }

                try
                {
                    ReadKeyValuePair(reader, out var keyParts, out var value);
                    result.ParserPutValue(keyParts, value, _lineNumber);
                }
                catch (TomlException ex) when (ex is TomlMissingEqualsException or NoTomlKeyException or TomlWhitespaceInKeyException or InvalidTomlKeyException)
                {
                    throw new InvalidTomlInlineTableException(_lineNumber, ex);
                }

                if (allowMultilineAndTrailingComma)
                    _lineNumber += reader.SkipAnyCommentNewlineWhitespaceEtc(_lineNumber);
                else
                    reader.SkipWhitespace();

                if (!reader.TryPeek(out var postValueChar))
                    throw new TomlEndOfFileException(_lineNumber);

                if (reader.ExpectAndConsume(','))
                    continue;

                if (postValueChar.IsEndOfInlineObjectChar())
                    break;

                throw new TomlInlineTableSeparatorException(_lineNumber, (char) postValueChar);
            }
        }

        if (!reader.ExpectAndConsume('}'))
            throw new TomlEndOfFileException(_lineNumber);

        result.Locked = true;
        return result;
    }

    private TomlTable ReadTableStatement(TomletStringReader reader, TomlDocument document)
    {
        var keyParts = ReadKeyParts(reader, c => c.IsEndOfArrayChar() || c.IsNewline());

        if (!reader.TryPeek(out _))
            throw new TomlEndOfFileException(_lineNumber);

        if (!reader.ExpectAndConsume(']'))
            throw new UnterminatedTomlTableNameException(_lineNumber);

        if (keyParts.Count == 0)
            throw new NoTomlKeyException(_lineNumber);

        var fullKeyName = string.Join(".", keyParts.ToArray());
        var parent = ResolveTableParent(document, keyParts);
        var finalKey = keyParts[keyParts.Count - 1];

        var table = (TomlTable?) null;
        if (parent.Entries.TryGetValue(finalKey, out var existing))
        {
            if (existing is not TomlTable existingTable)
                throw new TomlKeyRedefinitionException(_lineNumber, fullKeyName);

            if (existingTable.Locked)
                throw new TomlTableLockedException(_lineNumber, fullKeyName);

            if (existingTable.Defined || existingTable.DefinedByDottedKey)
                throw new TomlTableRedefinitionException(_lineNumber, fullKeyName);

            table = existingTable;
            table.Defined = true;
        }
        else
        {
            table = new TomlTable {Defined = true};
            parent.Entries[finalKey] = table;
        }

        reader.SkipWhitespace();
        table.Comments.InlineComment = ReadAnyPotentialInlineComment(reader);
        reader.SkipPotentialCarriageReturn(_lineNumber);

        if (reader.TryPeek(out var shouldBeNewline) && !shouldBeNewline.IsNewline())
            throw new TomlMissingNewlineException(_lineNumber, (char) shouldBeNewline);

        _currentTable = table;

        return table;
    }

    private TomlArray ReadTableArrayStatement(TomletStringReader reader, TomlDocument document)
    {
        if (!reader.ExpectAndConsume('['))
            throw new ArgumentException("Internal Tomlet Bug: ReadTableArrayStatement called and first char is not a [");

        var keyParts = ReadKeyParts(reader, c => c.IsEndOfArrayChar() || c.IsNewline());

        if (!reader.ExpectAndConsume(']') || !reader.ExpectAndConsume(']'))
            throw new UnterminatedTomlTableArrayException(_lineNumber);

        if (keyParts.Count == 0)
            throw new NoTomlKeyException(_lineNumber);

        var fullKeyName = string.Join(".", keyParts.ToArray());
        var parent = ResolveTableParent(document, keyParts);
        var finalKey = keyParts[keyParts.Count - 1];

        var array = (TomlArray?) null;
        if (parent.Entries.TryGetValue(finalKey, out var existing))
        {
            if (existing is not TomlArray existingArray)
                throw new TomlTableArrayAlreadyExistsAsNonArrayException(_lineNumber, fullKeyName);

            if (!existingArray.IsLockedToBeTableArray)
                throw new TomlNonTableArrayUsedAsTableArrayException(_lineNumber, fullKeyName);

            array = existingArray;
        }
        else
        {
            array = new TomlArray {IsLockedToBeTableArray = true};
            parent.Entries[finalKey] = array;
        }

        _currentTable = new TomlTable {Defined = true};
        array.ArrayValues.Add(_currentTable);

        reader.SkipWhitespace();
        _currentTable.Comments.InlineComment = ReadAnyPotentialInlineComment(reader);
        reader.SkipPotentialCarriageReturn(_lineNumber);

        if (reader.TryPeek(out var shouldBeNewline) && !shouldBeNewline.IsNewline())
            throw new TomlMissingNewlineException(_lineNumber, (char) shouldBeNewline);

        return array;
    }

    private TomlTable ResolveTableParent(TomlDocument document, IList<string> keyParts)
    {
        var parent = (TomlTable) document;
        for (var i = 0; i < keyParts.Count - 1; i++)
        {
            var part = keyParts[i];
            if (parent.Entries.TryGetValue(part, out var existing))
            {
                if (existing is TomlTable subTable)
                {
                    if (subTable.Locked)
                        throw new TomlTableLockedException(_lineNumber, part);

                    parent = subTable;
                }
                else if (existing is TomlArray {IsLockedToBeTableArray: true} array)
                    parent = (TomlTable) array.ArrayValues[array.ArrayValues.Count - 1];
                else
                    throw new TomlDottedKeyParserException(_lineNumber, part);
            }
            else
            {
                var subTable = new TomlTable();
                parent.Entries[part] = subTable;
                parent = subTable;
            }
        }

        return parent;
    }

    private string? ReadAnyPotentialInlineComment(TomletStringReader reader)
    {
        if (!reader.ExpectAndConsume('#'))
            return null; //No comment
            
        var ret = reader.ReadWhile(c => !c.IsNewline());
        foreach (var c in ret)
            ((int) c).EnsureLegalChar(_lineNumber);

        ret = ret.Trim(' ', '\t');

        if (ret.Length < 1)
            return null;

        return ret;
    }

    private string? ReadAnyPotentialMultilineComment(TomletStringReader reader)
    {
        var ret = new StringBuilder();
        while (reader.ExpectAndConsume('#'))
        {
            var line = reader.ReadWhile(c => !c.IsNewline());

            if (line.Length > 0 && line[0] == ' ')
                line = line.Substring(1);

            foreach (var i in line.Select(c => (int) c))
                i.EnsureLegalChar(_lineNumber);

            ret.Append(line);

            _lineNumber += reader.SkipAnyNewlineOrWhitespace(_lineNumber);
        }

        if (ret.Length == 0)
            return null;

        return ret.ToString();
    }
}