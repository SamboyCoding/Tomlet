using System;
using System.Collections.Generic;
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

    public override string StringValue => Value;

    public override string SerializedValue => SerializeValue(TomlSpecVersion.Toml1_1);

    public override string SerializeValue(TomlSpecVersion specVersion)
    {
        foreach (var c in Value)
        {
            if (c is (< '\u0020' and not '\t' and not '\n') or '\u007f')
                return FormatStandardString(specVersion);
        }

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

    internal string FormatStandardString(TomlSpecVersion specVersion) => $"\"{TomlUtils.EscapeStringValue(Value, specVersion)}\"";
    internal string StandardStringSerializedForm => FormatStandardString(TomlSpecVersion.Toml1_1);
    internal string LiteralStringSerializedForm => $"'{Value}'";
    internal string MultiLineLiteralStringSerializedForm => $"'''\n{Value}'''";
}