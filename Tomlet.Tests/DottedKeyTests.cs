using Tomlet.Models;
using Xunit;

namespace Tomlet.Tests
{
    public class DottedKeyTests
    {
        private TomlDocument GetDocument(string resource)
        {
            var parser = new TomlParser();
            return parser.Parse(resource);
        }

        [Fact]
        public void DottedKeysCreateTables()
        {
            var document = GetDocument(TestResources.SimpleDottedKeyTestInput);
            
            Assert.Equal(2, document.Entries.Count);
            
            Assert.Equal("Orange", document.GetString("name"));
            Assert.NotNull(document.GetSubTable("physical"));
            Assert.Equal(2, document.GetSubTable("physical").Entries.Count);
            
            Assert.Equal("orange", document.GetSubTable("physical").GetString("color"));
            Assert.Equal("round", document.GetSubTable("physical").GetString("shape"));
        }

        [Fact]
        public void DottedKeysCanHaveQuotedSubkeys()
        {
            var document = GetDocument(TestResources.DottedKeysCanHaveQuotedSubkeysTestInput);

            Assert.Single(document.Entries);
            
            Assert.NotNull(document.GetSubTable("site"));
            Assert.False(document.GetSubTable("site").GetBoolean("youtube.com"));
            
            Assert.NotNull(document.GetSubTable("site").GetSubTable("google.com"));
            
            Assert.True(document.GetSubTable("site").GetSubTable("google.com").GetBoolean("allowed"));
            Assert.Equal("Google", document.GetSubTable("site").GetSubTable("google.com").GetString("name"));
        }

        [Fact]
        public void WhitespaceInDottedKeysIsIgnored()
        {
            var document = GetDocument(TestResources.DottedKeyWhitespaceTestInput);

            Assert.Single(document.Entries);
            
            Assert.NotNull(document.GetSubTable("fruit"));
            
            Assert.Equal("banana", document.GetSubTable("fruit").GetString("name"));
            Assert.Equal("yellow", document.GetSubTable("fruit").GetString("color"));
            Assert.Equal("banana", document.GetSubTable("fruit").GetString("flavor"));
        }

        [Fact]
        public void DottedKeysStartingWithQuotedSegmentsWork()
        {
            var input = """
                        "name".'last' = "Dent"
                        ''.x = "empty.x"
                        x."" = "x.empty"
                        inline = { "a"."b" = 1, 'c' . "d" = 2 }
                        """;
            var document = GetDocument(input);

            Assert.Equal("Dent", document.GetSubTable("name").GetString("last"));
            Assert.Equal("empty.x", document.GetSubTable("").GetString("x"));
            Assert.Equal("x.empty", document.GetSubTable("x").GetString(""));
            Assert.Equal(1, document.GetSubTable("inline").GetSubTable("a").GetInteger("b"));
            Assert.Equal(2, document.GetSubTable("inline").GetSubTable("c").GetInteger("d"));
        }

        [Theory]
        [InlineData("\"example.com\".port", 1)]
        [InlineData("'example.com'.port", 1)]
        [InlineData("site.\"b.c\".port", 2)]
        [InlineData("\"site\" . 'b.c' . \"port\"", 2)]
        public void DottedKeysWithQuotedSegmentsCanBeLookedUp(string key, long expected)
        {
            var document = GetDocument("\"example.com\".port = 1\nsite.\"b.c\".port = 2");

            Assert.True(document.ContainsKey(key));
            Assert.Equal(expected, Assert.IsType<TomlLong>(document.GetValue(key)).Value);
            Assert.True(document.TryGetValue(key, out var value));
            Assert.Equal(expected, Assert.IsType<TomlLong>(value).Value);
        }
    }
}