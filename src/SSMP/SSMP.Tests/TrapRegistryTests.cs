using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class TrapRegistryTests {
    // These are the native body names/parents/FSMs in Tut_03 and all three Shellwood hive rooms.
    [Theory]
    [InlineData("MossBoneCocoon", "MossBone Cocoon", null, "Control")]
    [InlineData("ShellwoodHive", "Control", "Shellwood Hive", "DAMAGE EFFECTS")]
    // Abyss_02/02b/05/13: the cocoons that pre-create their Gloomflies, as a hive does its wasps
    [InlineData("GloomflyCocoon", "Gloomfly Cocoon", null, "Control")]
    // Hang_02 and the Song Knight's rooms: the three minions a Song Pilgrim Maestro creates in its start-up
    [InlineData("SongAutomatonTiny", "Song Automaton Tiny", null, "Control")]
    // Sea of Sorrow spawners and nested hammock enemies
    [InlineData("BayPirateHulk", "Bay Pirate Hulk", null, "harpoon_evade")]
    [InlineData("BayGullSmallSummoner", "Bay Gull Small Summoner", null, "Control")]  // under Boss Scene, beside the gull
    [InlineData("BayPirateHookFly", "Bay Pirate Hook Fly Variant", null, "Wind Control")]
    [InlineData("BayPirateCannon", "Bay Pirate Cannon", null, "Wind Control")]
    [InlineData("BayPirateHookshot", "Bay Pirate Hookshot", null, "harpoon_evade")]
    public void Native_trap_bodies_have_scoped_registry_entries(string type, string body, string? parent, string fsm) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entries = json.RootElement.EnumerateArray().Where(e => e.GetProperty("type").GetString() == type).ToArray();
        var entry = Assert.Single(entries, e => e.GetProperty("base_object_name").GetString() == body);
        Assert.True(Enum.TryParse<EntityType>(type, out _));
        Assert.Equal(body, entry.GetProperty("base_object_name").GetString());
        Assert.Equal(parent, entry.GetProperty("parent_name").GetString());
        var fsms = entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Contains("Control", fsms);
        Assert.Contains(fsm, fsms);
    }

    [Fact]
    public void Trap_types_are_appended_after_existing_wire_ids() {
        Assert.Equal((int)EntityType.GrassBall + 1, (int)Enum.Parse<EntityType>("MossBoneCocoon"));
        Assert.Equal((int)EntityType.GrassBall + 2, (int)Enum.Parse<EntityType>("ShellwoodHive"));
        Assert.Equal((int)EntityType.GrandMotherSilkFinger + 1, (int)Enum.Parse<EntityType>("GloomflyCocoon"));
        Assert.Equal((int)EntityType.GrandMotherSilkFinger + 2, (int)Enum.Parse<EntityType>("SongAutomatonTiny"));
        Assert.True((int)Enum.Parse<EntityType>("BayPirateHulk") > (int)EntityType.Unlisted);
        Assert.True((int)Enum.Parse<EntityType>("BayJellyTinyRecycle") > (int)EntityType.BayPirateHulk);
        Assert.True((int)Enum.Parse<EntityType>("BayGullSmallSummoner") > (int)EntityType.BayJellyTinyRecycle);
        Assert.True((int)Enum.Parse<EntityType>("BayGullSmallSummon") > (int)EntityType.BayGullSmallSummoner);
        Assert.True((int)Enum.Parse<EntityType>("BayPirateHookFly") > (int)EntityType.BayGullSmallSummon);
        Assert.True((int)Enum.Parse<EntityType>("BayPirateCannon") > (int)EntityType.BayPirateHookFly);
        Assert.True((int)Enum.Parse<EntityType>("BayPirateHookshot") > (int)EntityType.BayPirateCannon);
    }

    // A registry entry whose type is not in EntityType is dropped at load ("unmapped type"): Song Automaton Tiny's sat
    // unused until 0.3.31. New entries (DLC day) need their enum value too. Known dropped: no room of the 536 scanned
    // has an Aspid Hatchling, and Shakra's (Mapper Spar NPC) fight follows through BossRule's FightRule instead.
    [Fact]
    public void Every_registry_type_is_an_entity_type() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var unmapped = json.RootElement.EnumerateArray().Select(e => e.GetProperty("type").GetString()!)
            .Where(t => !Enum.TryParse<EntityType>(t, out _)).Distinct().OrderBy(t => t, StringComparer.Ordinal);
        Assert.Equal(new[] { "AspidHatchling", "MapperSparNPC" }, unmapped);
    }
}
