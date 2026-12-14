using System;
using System.IO;
using System.Text.Json;
using SSMP.Game.Client.Save;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

// (Silkbound 0.3.24, shared economy) one wallet for the group, sent as changes; each player's own build; the death
// cocoon is the group's: any player can break it
public class SharedEconomyRulesTests {
    private static JsonElement Value(string name) {
        var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        return json.RootElement.GetProperty("playerData").GetProperty(name);
    }

    private static string Kind(string name) => Value(name).GetProperty("Kind").GetString()!;

    private static bool Additive(string name) => Value(name).GetProperty("Additive").GetBoolean();

    [Theory]
    [InlineData("geo")]
    [InlineData("ShellShards")]
    public void The_wallet_is_shared_and_sent_as_changes(string name) {
        Assert.Equal("Shared", Kind(name));
        Assert.True(Additive(name));
    }

    [Fact]
    public void Builds_stay_own() => Assert.Equal("Personal", Kind("CurrentCrestID"));

    // (DLC day, the user's call: everything shared) crests and their bought slots are the group's like every item; a
    // build stays its player's, as only the unlock flags travel (IsUnlocked, Slot.N), never a slot's tool (EquippedTool)
    [Fact]
    public void Crest_unlocks_are_shared_and_builds_stay_own() {
        Assert.Equal("Item", Kind("ToolEquips"));
        Assert.Equal("Item", Kind("ExtraToolEquips"));
        var spec = SSMP.Game.Client.Save.Complex.ComplexFieldSpecs.All["ToolEquips"];
        Assert.True(spec.Rule("IsUnlocked", out _));
        Assert.True(spec.Rule("Slot.2", out _));
        Assert.False(spec.Rule("EquippedTool", out _));
    }

    [Fact]
    public void The_cocoon_is_shared() {
        Assert.Equal("Shared", Kind("HeroCorpseMoneyPool"));
        Assert.True(Additive("HeroCorpseMoneyPool"));
        Assert.Equal("Shared", Kind("HeroCorpseScene"));
        Assert.Equal("Shared", Kind("HeroCorpseType"));
        Assert.Equal("Shared", Kind("HeroCorpseMarkerGuid"));
        // where it lies in a room without a corpse marker, and the map's corpse icon
        Assert.Equal("Shared", Kind("HeroDeathScenePos"));
        Assert.Equal("Shared", Kind("HeroDeathSceneSize"));
    }

    // with one wallet the rosary sets (rosaries kept as items) are the group's like any item
    [Fact]
    public void Rosary_sets_are_shared_items() => Assert.Empty(DeliveryCarrier.OwnNames([]));

    // a refused second claim still puts a price or reward back (the lock): unchanged by the wallet being shared
    [Fact]
    public void A_price_or_reward_is_still_put_back_when_refused() => Assert.True(ActionClaims.PutsBack(true, "geo"));
}
