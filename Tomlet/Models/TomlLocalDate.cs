using System;
using System.Globalization;

namespace Tomlet.Models;

public class TomlLocalDate : TomlValue, ITomlValueWithDateTime
{
    private readonly DateTime _value;

    public TomlLocalDate(DateTime value)
    {
        _value = value;
    }
        
    public DateTime Value => _value;
        
    public override string StringValue => Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); //RFC 3339 full-date

    public static TomlLocalDate? Parse(string input)
    {
        if (!DateTime.TryParse(input, out var dt))
            return null;

        return new TomlLocalDate(dt);
    }
        
    public override string SerializedValue => StringValue;
}