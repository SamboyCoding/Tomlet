using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tomlet;

public static class TomlNumberUtils
{
    private static readonly Regex DecimalIntRegex = new(@"^[+-]?(?:0|[1-9](?:_?[0-9])*)$", RegexOptions.Compiled);
    private static readonly Regex HexIntRegex = new(@"^0x[0-9a-fA-F](?:_?[0-9a-fA-F])*$", RegexOptions.Compiled);
    private static readonly Regex OctIntRegex = new(@"^0o[0-7](?:_?[0-7])*$", RegexOptions.Compiled);
    private static readonly Regex BinIntRegex = new(@"^0b[01](?:_?[01])*$", RegexOptions.Compiled);
    private static readonly Regex FloatRegex = new(@"^[+-]?(?:0|[1-9](?:_?[0-9])*)(?:(?:\.[0-9](?:_?[0-9])*(?:[eE][+-]?[0-9](?:_?[0-9])*)?)|(?:[eE][+-]?[0-9](?:_?[0-9])*))$", RegexOptions.Compiled);

    public static long? GetLongValue(string input)
    {
        if (string.IsNullOrEmpty(input))
            return null;

        try
        {
            if (HexIntRegex.IsMatch(input))
                return Convert.ToInt64(input.Substring(2).Replace("_", ""), 16);

            if (OctIntRegex.IsMatch(input))
                return Convert.ToInt64(input.Substring(2).Replace("_", ""), 8);

            if (BinIntRegex.IsMatch(input))
                return Convert.ToInt64(input.Substring(2).Replace("_", ""), 2);

            if (DecimalIntRegex.IsMatch(input))
                return Convert.ToInt64(input.Replace("_", ""), 10);

            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static double? GetDoubleValue(string input)
    {
        if (string.IsNullOrEmpty(input))
            return null;

        if (input is "nan" or "+nan" or "-nan")
            return double.NaN;
        if (input is "inf" or "+inf")
            return double.PositiveInfinity;
        if (input == "-inf")
            return double.NegativeInfinity;

        if (!FloatRegex.IsMatch(input))
            return null;

        if (double.TryParse(input.Replace("_", ""), TomlNumberStyle.FloatingPoint, CultureInfo.InvariantCulture, out var val))
            return val;

        return null;
    }
}