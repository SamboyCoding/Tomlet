using System.Text;
using Tomlet.Exceptions;

namespace Tomlet;

internal static class TomlUtils
{
    public static string EscapeStringValue(string input, TomlSpecVersion specVersion = TomlSpecVersion.Toml1_1)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            switch (c)
            {
                case '\\':
                    sb.Append(@"\\");
                    break;
                case '\n':
                    sb.Append(@"\n");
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
                case < '\u0020' when c != '\t':
                case '\u007f':
                    sb.Append(specVersion >= TomlSpecVersion.Toml1_1 ? $@"\x{(int) c:x2}" : $@"\u{(int) c:x4}");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    public static string AddCorrectQuotes(string key)
    {
        if (key.Contains("'") && key.Contains("\""))
            throw new InvalidTomlKeyException(key);

        if (key.Contains("\""))
            return $"'{key}'";

        return $"\"{key}\"";
    }
}