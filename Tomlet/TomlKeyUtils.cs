using System;

namespace Tomlet;

internal static class TomlKeyUtils
{
    internal static void GetTopLevelAndSubKeys(string key, out string ourKeyName, out string restOfKey)
    {
        key = key.Trim();

        if (key.Length > 0 && (key[0] == '"' || key[0] == '\''))
        {
            var quote = key[0];
            var closingQuoteIndex = -1;
            for (var i = 1; i < key.Length; i++)
            {
                if (quote == '"' && key[i] == '\\')
                {
                    i++;
                    continue;
                }

                if (key[i] == quote)
                {
                    closingQuoteIndex = i;
                    break;
                }
            }

            if (closingQuoteIndex == -1 || closingQuoteIndex == key.Length - 1)
            {
                ourKeyName = key;
                restOfKey = "";
                return;
            }

            var dotIndex = key.IndexOf('.', closingQuoteIndex + 1);
            if (dotIndex == -1)
            {
                ourKeyName = key;
                restOfKey = "";
                return;
            }

            ourKeyName = key.Substring(0, closingQuoteIndex + 1);
            restOfKey = key.Substring(dotIndex + 1).Trim();
            return;
        }

        var plainDotIndex = key.IndexOf('.');
        if (plainDotIndex == -1)
        {
            ourKeyName = key;
            restOfKey = "";
            return;
        }

        ourKeyName = key.Substring(0, plainDotIndex).Trim();
        restOfKey = key.Substring(plainDotIndex + 1).Trim();
    }
}