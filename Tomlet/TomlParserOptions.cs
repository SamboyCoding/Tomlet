namespace Tomlet;

public class TomlParserOptions
{
    public static TomlParserOptions Default => new();

    public TomlSpecVersion SpecVersion { get; set; } = TomlSpecVersion.Toml1_1;
}
