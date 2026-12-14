using SSMP.Game.Client.Economy;
using Xunit;

namespace SSMP.Tests;

// (Silkbound 0.3.24, shared economy) every game spawns the same coins for one money fling: the same seed from the same
// source (a kill's id from the scene host's game, or the flinging object and its count in the room), and the killer's
// money perks travel with the kill
public class CoinPlanTests {
    [Fact]
    public void The_same_fling_gets_the_same_seed_in_every_game() {
        var source = CoinPlan.SourceOf("Bone_04", "Enemies/Rock Roller", 1);
        Assert.Equal("Bone_04:Enemies/Rock Roller#1", source);
        Assert.Equal(CoinPlan.Seed(source), CoinPlan.Seed(CoinPlan.SourceOf("Bone_04", "Enemies/Rock Roller", 1)));
        Assert.NotEqual(CoinPlan.Seed(source), CoinPlan.Seed(CoinPlan.SourceOf("Bone_04", "Enemies/Rock Roller", 2)));
        Assert.Equal("kill:12345", CoinPlan.KillSource(12345));
    }

    // string.GetHashCode differs between runs and runtimes: the seed must not (FNV-1a, computed independently)
    [Fact]
    public void Seeds_do_not_depend_on_the_runtime() {
        Assert.Equal(-90087530, CoinPlan.Seed("Bone_04:Enemies/Rock Roller#1"));
        Assert.Equal(-514625549, CoinPlan.Seed("kill:12345/0"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void The_killers_perks_travel_with_the_kill(bool thief, bool necklace) =>
        Assert.Equal((thief, necklace), CoinPlan.PerksOf(CoinPlan.Perks(thief, necklace)));
}
