using System.Text;

namespace Tomlet.Models;

public class TomlDocument : TomlTable
{
    // ReSharper disable once UnusedMember.Global
    public static TomlDocument CreateEmpty() => new();

    public string? TrailingComment { get; set; }

    internal TomlDocument()
    {
        //Non-public ctor.
    }

    internal TomlDocument(TomlTable from)
    {
        foreach (var key in from.Keys)
        {
            PutValue(key, from.GetValue(key));
        }
    }

    private string SerializeDocument(TomlSpecVersion specVersion)
    {
        var sb = new StringBuilder();
        sb.Append(SerializeNonInlineTable(null, false, specVersion));

        if (TrailingComment != null)
        {
            var comment = new TomlCommentData {PrecedingComment = TrailingComment};
            sb.Append('\n');
            sb.Append(comment.FormatPrecedingComment());
        }

        return sb.ToString();
    }

    public override string SerializedValue => SerializeDocument(TomlSpecVersion.Toml1_1);

    public override string SerializeValue(TomlSpecVersion specVersion) => SerializeDocument(specVersion);

    public override string StringValue => $"Toml root document ({Entries.Count} entries)";
}