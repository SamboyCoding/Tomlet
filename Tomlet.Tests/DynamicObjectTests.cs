using System;
using System.Collections.Generic;
using Xunit;

namespace Tomlet.Tests;

public class DynamicObjectTests
{
    public class GameState
    {
        public Dictionary<string, dynamic> GameVars = new();
    }

    public class ObjectHolder
    {
        public object Value { get; set; }
    }

    [Fact]
    public void DynamicDictionaryInsideClassSerializesAndDeserializes()
    {
        var state = new GameState();
        state.GameVars["GAME1_BASE_LEVEL1_AVAILABLE"] = true;
        state.GameVars["GAME2_DLC1_LEVEL2_TREASURE_FOUND"] = 3;
        state.GameVars["GAME3_GLOBAL_PLAYER_FERTILITY"] = 0.98;
        state.GameVars["GAME4_PLAYER_NAME"] = "Sam";

        var toml = TomletMain.TomlStringFrom(state)!;
        Assert.Contains("GAME1_BASE_LEVEL1_AVAILABLE = true", toml);
        Assert.Contains("GAME2_DLC1_LEVEL2_TREASURE_FOUND = 3", toml);
        Assert.Contains("GAME3_GLOBAL_PLAYER_FERTILITY = 0.98", toml);
        Assert.Contains("GAME4_PLAYER_NAME = \"Sam\"", toml);

        var roundTripped = TomletMain.To<GameState>(toml);
        Assert.Equal(true, roundTripped.GameVars["GAME1_BASE_LEVEL1_AVAILABLE"]);
        Assert.Equal(3L, roundTripped.GameVars["GAME2_DLC1_LEVEL2_TREASURE_FOUND"]);
        Assert.Equal(0.98, roundTripped.GameVars["GAME3_GLOBAL_PLAYER_FERTILITY"]);
        Assert.Equal("Sam", roundTripped.GameVars["GAME4_PLAYER_NAME"]);
    }

    [Fact]
    public void TopLevelDynamicDictionarySerializesAndDeserializes()
    {
        var gameVars = new Dictionary<string, dynamic>
        {
            ["BOOL_VAR"] = true,
            ["INT_VAR"] = 42,
            ["FLOAT_VAR"] = 0.98,
            ["STR_VAR"] = "hello",
            ["ARR_VAR"] = new[] { 1, 2, 3 },
            ["NESTED"] = new Dictionary<string, object> { ["inner"] = "yes" }
        };

        var toml = TomletMain.TomlStringFrom(gameVars)!;
        var roundTripped = TomletMain.To<Dictionary<string, dynamic>>(toml);

        Assert.Equal(true, roundTripped["BOOL_VAR"]);
        Assert.Equal(42L, roundTripped["INT_VAR"]);
        Assert.Equal(0.98, roundTripped["FLOAT_VAR"]);
        Assert.Equal("hello", roundTripped["STR_VAR"]);
        Assert.Equal(new object[] { 1L, 2L, 3L }, Assert.IsType<object[]>((object)roundTripped["ARR_VAR"]));
        var nested = Assert.IsType<Dictionary<string, object>>((object)roundTripped["NESTED"]);
        Assert.Equal("yes", nested["inner"]);
    }

    [Fact]
    public void PlainObjectPropertySerializesWithoutInfiniteRecursion()
    {
        var holder = new ObjectHolder { Value = new object() };
        var toml = TomletMain.TomlStringFrom(holder)!;
        Assert.Equal("Value = {  }", toml.Trim());
    }
}
