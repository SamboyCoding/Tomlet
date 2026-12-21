using System;

namespace Tomlet.Attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class TomlSerializeStringAsAttribute : Attribute
{
    public TomlStringKind Kind { get; }

    public TomlSerializeStringAsAttribute(TomlStringKind kind)
    {
        Kind = kind;
    }
}
