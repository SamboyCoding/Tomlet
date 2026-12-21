using System.Text.RegularExpressions;
using Tomlet.Exceptions;
using Tomlet.Extensions;
using Tomlet.Models;

namespace Tomlet;

internal static class TomlDateTimeUtils
{
    private static readonly Regex DateTimeRegex10 = new(
        @"^(?:(\d{4})-(0[1-9]|1[012])-(0[1-9]|[12]\d|3[01]))?([ Tt])?(?:([01]\d|2[0-3]):([0-5]\d):([0-5]\d|60)(\.\d+)?((?:[Zz])|(?:[+-](?:[01]\d|2[0-3]):[0-5]\d))?)?$",
        RegexOptions.Compiled
    );

    private static readonly Regex DateTimeRegex11 = new(
        @"^(?:(\d{4})-(0[1-9]|1[012])-(0[1-9]|[12]\d|3[01]))?([ Tt])?(?:([01]\d|2[0-3]):([0-5]\d)(?::([0-5]\d|60)(\.\d+)?)?((?:[Zz])|(?:[+-](?:[01]\d|2[0-3]):[0-5]\d))?)?$",
        RegexOptions.Compiled
    );

    internal static TomlValue? ParseDateString(string input, int lineNumber, TomlSpecVersion specVersion = TomlSpecVersion.Toml1_1)
    {
        if (string.IsNullOrEmpty(input))
            return null;

        var regex = specVersion >= TomlSpecVersion.Toml1_1 ? DateTimeRegex11 : DateTimeRegex10;
        var match = regex.Match(input);
        if (!match.Success)
            return null;

        //If year is present, whole date has to be by the regex.
        var hasYear = !match.Groups[1].Value.IsNullOrWhiteSpace();
        var hasSeparator = !string.IsNullOrEmpty(match.Groups[4].Value);
        var hasHour = !match.Groups[5].Value.IsNullOrWhiteSpace();
        var hasTimezone = !match.Groups[9].Value.IsNullOrWhiteSpace();

        if (!hasYear && !hasHour)
            return null;

        if (hasYear && hasHour && !hasSeparator)
            throw new TomlDateTimeMissingSeparatorException(lineNumber);

        if (hasSeparator && (!hasHour || !hasYear))
            throw new TomlDateTimeUnnecessarySeparatorException(lineNumber);

        if (hasTimezone && (!hasHour || !hasYear))
            throw new TimeOffsetOnTomlDateOrTimeException(lineNumber, match.Groups[9].Value);

        if (!hasYear)
            return TomlLocalTime.Parse(input);

        if (!hasHour)
            return TomlLocalDate.Parse(input);

        if (!hasTimezone)
            return TomlLocalDateTime.Parse(input);

        return TomlOffsetDateTime.Parse(input);
    }
}