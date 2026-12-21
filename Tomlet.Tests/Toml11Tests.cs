using System;
using System.Collections.Generic;
using Tomlet.Exceptions;
using Tomlet.Models;
using Xunit;

namespace Tomlet.Tests;

public class Toml11Tests
{
    private static TomlDocument Parse11(string input) =>
        new TomlParser(new TomlParserOptions { SpecVersion = TomlSpecVersion.Toml1_1 }).Parse(input);

    private static TomlDocument Parse10(string input) =>
        new TomlParser(new TomlParserOptions { SpecVersion = TomlSpecVersion.Toml1_0 }).Parse(input);

    [Fact]
    public void EscAndHexEscapesWorkInToml11()
    {
        var input = """"
                    esc = "\e[31mred\e[0m"
                    hex = "\x48\x65\x6c\x6c\x6f \xE9 \x00 \x7f"
                    ml = """
                    \e\x41\xF8"""
                    lit = '\e\x41'
                    """";
        var doc = Parse11(input);

        Assert.Equal("\u001b[31mred\u001b[0m", doc.GetString("esc"));
        Assert.Equal("Hello \u00e9 \u0000 \u007f", doc.GetString("hex"));
        Assert.Equal("\u001bA\u00f8", doc.GetString("ml"));
        Assert.Equal(@"\e\x41", doc.GetString("lit"));
    }

    [Theory]
    [InlineData("a = \"\\e\"")]
    [InlineData("a = \"\\x41\"")]
    [InlineData("a = \"\"\"\\e\"\"\"")]
    [InlineData("a = \"\"\"\\x41\"\"\"")]
    public void EscAndHexEscapesThrowInToml10(string input) =>
        Assert.Throws<InvalidTomlEscapeException>(() => Parse10(input));

    [Theory]
    [InlineData("a = \"\\x\"")]
    [InlineData("a = \"\\x1\"")]
    [InlineData("a = \"\\xGG\"")]
    [InlineData("a = \"\"\"\\xZZ\"\"\"")]
    public void MalformedHexEscapesThrowInToml11(string input) =>
        Assert.Throws<InvalidTomlEscapeException>(() => Parse11(input));

    [Fact]
    public void MultilineCommentedTrailingCommaInlineTablesWorkInToml11()
    {
        var input = """
                    tbl = { # comment
                        # leading comment
                        a = 1, # inline comment
                        b = {
                            nested = "ok",
                        },
                    }
                    empty = {
                        # just a comment
                    }
                    """;
        var doc = Parse11(input);

        Assert.Equal(1, doc.GetSubTable("tbl").GetInteger("a"));
        Assert.Equal("ok", doc.GetSubTable("tbl").GetSubTable("b").GetString("nested"));
        Assert.Empty(doc.GetSubTable("empty").Entries);
    }

    [Theory]
    [InlineData("a = { , }")]
    [InlineData("a = { x = 1,, y = 2 }")]
    [InlineData("a = {\n x = 1\n y = 2\n}")]
    public void InvalidInlineTablesStillThrowInToml11(string input) =>
        Assert.ThrowsAny<TomlException>(() => Parse11(input));

    [Fact]
    public void OptionalSecondsWorkInToml11AndThrowInToml10()
    {
        var input = """
                    t = 13:37
                    odt1 = 1979-05-27 07:32Z
                    odt2 = 1979-05-27 07:32-07:00
                    ldt = 1979-05-27T07:32
                    """;
        var doc = Parse11(input);

        Assert.Equal(new TimeSpan(13, 37, 0), Assert.IsType<TomlLocalTime>(doc.GetValue("t")).Value);
        Assert.Equal(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.Zero), Assert.IsType<TomlOffsetDateTime>(doc.GetValue("odt1")).Value);
        Assert.Equal(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.FromHours(-7)), Assert.IsType<TomlOffsetDateTime>(doc.GetValue("odt2")).Value);
        Assert.Equal(new DateTime(1979, 5, 27, 7, 32, 0), Assert.IsType<TomlLocalDateTime>(doc.GetValue("ldt")).Value);

        Assert.Throws<InvalidTomlDateTimeException>(() => Parse10("t = 13:37"));
        Assert.Throws<InvalidTomlDateTimeException>(() => Parse10("odt = 1979-05-27 07:32Z"));
        Assert.Throws<InvalidTomlDateTimeException>(() => Parse10("ldt = 1979-05-27T07:32"));
    }

    [Fact]
    public void SerializationEmitsVersionAppropriateEscapesAndRoundTrips()
    {
        var data = new Dictionary<string, string>
        {
            ["esc"] = "\u001b[32mgreen",
            ["ctrl"] = "a\u0000b\u007fc",
            ["backslash_ctrl"] = "\\\u001b"
        };

        var opts11 = new TomlSerializerOptions { SpecVersion = TomlSpecVersion.Toml1_1 };
        var opts10 = new TomlSerializerOptions { SpecVersion = TomlSpecVersion.Toml1_0 };

        var toml11 = TomletMain.TomlStringFrom(data, opts11)!;
        var toml10 = TomletMain.TomlStringFrom(data, opts10)!;

        Assert.Contains(@"\e[32mgreen", toml11);
        Assert.Contains(@"\x00", toml11);
        Assert.Contains(@"\x7f", toml11);
        Assert.Contains(@"\\\e", toml11);

        Assert.Contains(@"\u001b[32mgreen", toml10);
        Assert.Contains(@"\u0000", toml10);
        Assert.Contains(@"\u007f", toml10);
        Assert.Contains(@"\\\u001b", toml10);

        Assert.Equal(data, TomletMain.To<Dictionary<string, string>>(toml11, opts11));
        Assert.Equal(data, TomletMain.To<Dictionary<string, string>>(toml10, opts10));
        Assert.Equal(data, TomletMain.To<Dictionary<string, string>>(toml10, opts11));
        Assert.Throws<InvalidTomlEscapeException>(() => TomletMain.To<Dictionary<string, string>>(toml11, opts10));
    }
}
