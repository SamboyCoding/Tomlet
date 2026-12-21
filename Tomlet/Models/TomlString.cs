using System;
using System.Text;
using Tomlet.Extensions;

namespace Tomlet.Models;

public class TomlString : TomlValue
{
    public static TomlString Empty => new("");

    private readonly string _value;

    public TomlString(string? value)
    {
        this._value = value ?? throw new ArgumentNullException(nameof(value), "TomlString's value cannot be null");
    }

    public string Value => _value;

    public TomlStringKind? PreferredKind { get; set; }

    public override string StringValue => Value;

    public override string SerializedValue => SerializeValue(TomlSpecVersion.Toml1_1);

    public override string SerializeValue(TomlSpecVersion specVersion)
    {
        var hasForbiddenControlChars = HasForbiddenControlChars(Value);

        if (PreferredKind.HasValue)
        {
            switch (PreferredKind.Value)
            {
                case TomlStringKind.Basic:
                    return FormatStandardString(specVersion);
                case TomlStringKind.MultilineBasic:
                    return FormatMultilineBasicString(specVersion);
                case TomlStringKind.Literal:
                    if (!hasForbiddenControlChars && !Value.RuntimeCorrectContains('\'') && !Value.RuntimeCorrectContains('\n'))
                        return LiteralStringSerializedForm;
                    return FormatStandardString(specVersion);
                case TomlStringKind.MultilineLiteral:
                    if (!hasForbiddenControlChars && !Value.Contains("'''"))
                        return MultiLineLiteralStringSerializedForm;
                    return FormatMultilineBasicString(specVersion);
            }
        }

        if (hasForbiddenControlChars)
            return FormatStandardString(specVersion);

        if (!Value.RuntimeCorrectContains('\''))
        {
            if (Value.RuntimeCorrectContains('\\'))
                return Value.RuntimeCorrectContains('\n') ? MultiLineLiteralStringSerializedForm : LiteralStringSerializedForm;
        }

        if (Value.RuntimeCorrectContains('\'') && !Value.RuntimeCorrectContains('"'))
            return FormatStandardString(specVersion);
        if (Value.RuntimeCorrectContains('"') && !Value.RuntimeCorrectContains('\'') && !Value.RuntimeCorrectContains('\n'))
            return LiteralStringSerializedForm;
        if (Value.RuntimeCorrectContains('"') && !Value.RuntimeCorrectContains('\''))
            return MultiLineLiteralStringSerializedForm;

        return FormatStandardString(specVersion);
    }

    private static bool HasForbiddenControlChars(string value)
    {
        foreach (var c in value)
        {
            if (c is (< '\u0020' and not '\t' and not '\n') or '\u007f')
                return true;
        }

        return false;
    }

    internal string FormatStandardString(TomlSpecVersion specVersion) =>
        $"\"{TomlUtils.EscapeStringValue(Value, specVersion).Replace("\"", "\\\"")}\"";

    internal string FormatMultilineBasicString(TomlSpecVersion specVersion)
    {
        var sb = new StringBuilder(Value.Length + 8);
        sb.Append("\"\"\"\n");

        var consecutiveQuotes = 0;
        for (var i = 0; i < Value.Length; i++)
        {
            var c = Value[i];
            if (c == '"')
            {
                consecutiveQuotes++;
                if (consecutiveQuotes >= 3 || i == Value.Length - 1)
                {
                    sb.Append("\\\"");
                    consecutiveQuotes = 0;
                }
                else
                {
                    sb.Append('"');
                }

                continue;
            }

            consecutiveQuotes = 0;

            switch (c)
            {
                case '\\':
                    sb.Append(@"\\");
                    break;
                case '\r':
                    break;
                case '\b':
                    sb.Append(@"\b");
                    break;
                case '\f':
                    sb.Append(@"\f");
                    break;
                case '\u001b':
                    sb.Append(specVersion >= TomlSpecVersion.Toml1_1 ? @"\e" : @"\u001b");
                    break;
                case < '\u0020' when c != '\t' && c != '\n':
                case '\u007f':
                    sb.Append(specVersion >= TomlSpecVersion.Toml1_1 ? $@"\x{(int) c:x2}" : $@"\u{(int) c:x4}");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        sb.Append("\"\"\"");
        return sb.ToString();
    }

    internal string StandardStringSerializedForm => FormatStandardString(TomlSpecVersion.Toml1_1);
    internal string LiteralStringSerializedForm => $"'{Value}'";
    internal string MultiLineLiteralStringSerializedForm => $"'''\n{Value}'''";
}