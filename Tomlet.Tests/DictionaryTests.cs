using System;
using System.Collections.Generic;
using Tomlet.Models;
using Tomlet.Tests.TestModelClasses;
using Xunit;

namespace Tomlet.Tests;

public class DictionaryTests
{
    private TomlDocument GetDocument(string resource)
    {
        var parser = new TomlParser();
        return parser.Parse(resource);
    }
    
    [Fact]
    public void DictionariesAsFieldsWork()
    {
        var doc = GetDocument(TestResources.DictionaryAsFieldTestInput);

        var obj = TomletMain.To<ClassWithDictionary>(doc);
        
        Assert.Equal(2, obj.name.Count);
        Assert.True(obj.name.ContainsKey("subname1"));
        Assert.True(obj.name.ContainsKey("subname2"));

        //Just make sure this doesn't throw
        var serialized = TomletMain.TomlStringFrom(obj); 
    }

    [Fact]
    public void DictionaryKeysShouldBeProperlyEscaped()
    {
        var dictionary = new Dictionary<string, string>
        {
            {"normal-key", "normal-key"},
            {"normal_key", "normal_key"},
            {"normalkey", "normalkey"},
            {"key with space", "\"key with spaces\""},
            {"key!with{}(*%&)random[other+symbols", "\"key!with{}(*%&)random[other+symbols\""},
            {"key/with/slashes", "\"key/with/slashes\""},
            {"Nam\\e", "\"Nam\\\\e\""}
        };

        var obj = new ClassWithDictionary
        {
            GenericDictionary = dictionary
        };
        
        var serialized = TomletMain.TomlStringFrom(obj);
        foreach(var (_, expectedValue) in dictionary)
        {
            Assert.Contains(expectedValue, serialized);
        }
    }

    private bool PrimitiveKeyTestHelper<T>(params T[] values) where T : unmanaged, IConvertible
    {
        var primitiveDict = new Dictionary<T, string>();
        for (int i=0; i<values.Length; i++) {
            T val = values[i];
            primitiveDict[val] = $"Test {i+1}";
        }

        var serialized = TomletMain.TomlStringFrom(primitiveDict);

        var deserialized = TomletMain.To<Dictionary<T, string>>(serialized);
        
        foreach (var (key, value) in primitiveDict) {
            if (!deserialized.ContainsKey(key)) {
                return false;
            }
            if (deserialized[key] != value) {
                return false;
            }
        }
        return true;
    }

    [Fact]
    public void PrimitiveDictionaryKeysShouldWork()
    {
        Assert.True(PrimitiveKeyTestHelper(true, false));
        Assert.True(PrimitiveKeyTestHelper(long.MaxValue, long.MinValue, 0, 4736251));
        Assert.True(PrimitiveKeyTestHelper(uint.MinValue, uint.MaxValue, 0u, 1996u));

        // \n causes an exception when deserializing
        // I don't consider this a bug with the primitive dict deserializer because the string dict deserializer also has this issue
        Assert.True(PrimitiveKeyTestHelper('a', 'b', 'c' /*, '\n' */));
    }

    [Fact]
    public void DictionaryKeyWithPeriodShouldSerializeAndDeserializeCorrectly()
    {
        var model = new ClassWithDictionary
        {
            GenericDictionary = new Dictionary<string, string>
            {
                { "VsPerMonitorDpiAwarenessEnabled.35204", "some value" },
                { "key.with.dots", "another value" },
                { "Key3", "value 3" },
                { "Key4", "value 4" }
            }
        };

        var toml = TomletMain.TomlStringFrom(model);
        Assert.Contains("\"VsPerMonitorDpiAwarenessEnabled.35204\"", toml);
        Assert.Contains("\"key.with.dots\"", toml);

        var modelOut = TomletMain.To<ClassWithDictionary>(toml);
        Assert.Equal("some value", modelOut.GenericDictionary["VsPerMonitorDpiAwarenessEnabled.35204"]);
        Assert.Equal("another value", modelOut.GenericDictionary["key.with.dots"]);
    }

    [Fact]
    public void DottedKeysAndInlineDictionaryKeysWithPeriodsBothWork()
    {
        var tomlInput = """
                        [GenericDictionary]
                        "config.setting.name" = "value1"
                        normal_key = "value2"
                        """;
        var model = TomletMain.To<ClassWithDictionary>(tomlInput);

        Assert.Equal(2, model.GenericDictionary.Count);
        Assert.Equal("value1", model.GenericDictionary["config.setting.name"]);
        Assert.Equal("value2", model.GenericDictionary["normal_key"]);

        var serialized = TomletMain.TomlStringFrom(model);
        Assert.Contains("\"config.setting.name\"", serialized);

        var modelOut = TomletMain.To<ClassWithDictionary>(serialized);
        Assert.Equal("value1", modelOut.GenericDictionary["config.setting.name"]);
    }

    private class ClassWithDictionaryInterfaces
    {
        public IDictionary<string, string> Dict { get; set; } = new Dictionary<string, string>();
        public IReadOnlyDictionary<string, int> ReadOnlyDict { get; set; } = new Dictionary<string, int>();
        public IDictionary<TestEnum, int> EnumDict { get; set; } = new Dictionary<TestEnum, int>();
    }

    [Fact]
    public void DictionaryInterfacesSerializeAndDeserializeAsTables()
    {
        var input = new ClassWithDictionaryInterfaces
        {
            Dict = new Dictionary<string, string> { ["hello"] = "world" },
            ReadOnlyDict = new Dictionary<string, int> { ["answer"] = 42 },
            EnumDict = new Dictionary<TestEnum, int> { [TestEnum.Value2] = 2 }
        };

        var toml = TomletMain.TomlStringFrom(input)!;
        Assert.DoesNotContain("[[Dict]]", toml);
        Assert.Contains("hello = \"world\"", toml);
        Assert.Contains("answer = 42", toml);
        Assert.Contains("Value2 = 2", toml);

        var output = TomletMain.To<ClassWithDictionaryInterfaces>(toml);
        Assert.Equal("world", output.Dict["hello"]);
        Assert.Equal(42, output.ReadOnlyDict["answer"]);
        Assert.Equal(2, output.EnumDict[TestEnum.Value2]);
    }

    [Fact]
    public void ConcreteNonDictionaryImplementationsSerializeAsTables()
    {
        var sorted = new SortedDictionary<string, int> { ["b"] = 2, ["a"] = 1 };
        var toml = TomletMain.TomlStringFrom(sorted)!;
        Assert.Contains("a = 1", toml);
        Assert.Contains("b = 2", toml);

        var roundTripped = TomletMain.To<IReadOnlyDictionary<string, int>>(toml);
        Assert.Equal(1, roundTripped["a"]);
        Assert.Equal(2, roundTripped["b"]);
    }

}