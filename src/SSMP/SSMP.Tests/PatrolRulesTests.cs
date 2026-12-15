using System.Linq;
using SSMP.Game.Client.Entity;
using SSMP.Game.Scaling;
using Xunit;

namespace SSMP.Tests;

public class PatrolRulesTests {
    [Theory]
    [InlineData(1, 1f)]
    [InlineData(2, 1.7f)]
    [InlineData(3, 2.5f)]
    [InlineData(4, 3.3f)]
    public void BossCurveUsesPlayersInsideArena(int participants, float multiplier) =>
        Assert.Equal(multiplier, DynamicScalingRules.BossMultiplier(true, true, 0, participants));

    [Fact]
    public void BossCurveRespectsRoomLimit() {
        float? expected = CoopLimit.Total == 5 ? 4f : null;
        Assert.Equal(expected, DynamicScalingRules.BossMultiplier(true, true, 0, 5));
        Assert.Null(DynamicScalingRules.BossMultiplier(true, true, 0, CoopLimit.Total + 1));
    }

    [Theory]
    [InlineData(false, true, 0, 2)]
    [InlineData(true, false, 0, 2)]
    [InlineData(true, true, 150, 2)]
    [InlineData(true, true, 0, 0)]
    [InlineData(true, true, 0, -1)]
    public void LeavesExistingBossRuleInControl(bool enabled, bool sceneHost, int fixedPercent, int participants) =>
        Assert.Null(DynamicScalingRules.BossMultiplier(enabled, sceneHost, fixedPercent, participants));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(9, 14)]
    [InlineData(20, 30)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void HealthScalesOnceAndRoundsUp(int hp, int expected) => Assert.Equal(expected, PatrolRules.Health(hp));

    [Theory]
    [InlineData("1.5", 14)]
    [InlineData("2", 18)]
    [InlineData("2.0", 18)]
    [InlineData("150", 14)]
    [InlineData("200", 18)]
    public void CommandAdjustsHealth(string value, int expected) =>
        Assert.Equal(expected, PatrolRules.Health(9, PatrolRules.ParseMultiplier(value)!.Value));

    [Fact]
    public void RejectOtherMultipliersAndClampLargeValues() {
        Assert.Null(PatrolRules.ParseMultiplier("0"));
        Assert.Null(PatrolRules.ParseMultiplier("-1"));
        Assert.Null(PatrolRules.ParseMultiplier("1.8"));
        Assert.Equal(int.MaxValue, PatrolRules.Health(int.MaxValue, true));
        Assert.Equal(0, PatrolRules.Health(0, true));
    }

    [Fact]
    public void SelectionDoesNotDependOnDiscoveryOrder() {
        ushort[] ids = { 60598, 25730, 16504, 11641, 62727, 18973, 33615, 59919 };
        var chosen = PatrolRules.Select(ids);
        Assert.Equal(chosen, PatrolRules.Select(ids.Reverse().Concat(ids)));
        Assert.Equal(4, chosen.Length);
        Assert.Empty(ids.Intersect(chosen.Select(PatrolRules.Partner)));
        Assert.Equal(chosen.Length, chosen.Select(PatrolRules.Partner).Distinct().Count());
        Assert.Empty(PatrolRules.Select([]));
        Assert.Single(PatrolRules.Select([7]));
        Assert.Equal(8, PatrolRules.Select(Enumerable.Range(1, 90).Select(i => (ushort)i)).Length);
    }

    [Fact]
    public void OrdinaryEnemiesOnly() {
        Assert.True(PatrolRules.Ordinary(EntityType.Mossgrub));
        Assert.True(PatrolRules.Ordinary(EntityType.SkullScuttler));
        foreach (var type in new[] { EntityType.Unlisted, EntityType.MossMother, EntityType.Moorwing, EntityType.SkullTyrant,
            EntityType.SavageBeastfly, EntityType.GrandMotherSilk, EntityType.Lace, EntityType.Trobbio,
            EntityType.LostLace, EntityType.ShellwoodHive, EntityType.MossBoneCocoon, EntityType.GrassBall })
            Assert.False(PatrolRules.Ordinary(type));
    }

    [Fact]
    public void OnlyAuthoredNamesPass() {
        const string prefab = "MossBone Fly";
        Assert.True(PatrolRules.StandardName(prefab, prefab));
        Assert.True(PatrolRules.StandardName(prefab + " (12)", prefab));
        foreach (var extension in new[] { "(Clone)", " (2) [ZH-723]", " (a)", " ()", " Boss", " Spawner" })
            Assert.False(PatrolRules.StandardName(prefab + extension, prefab));
        foreach (var name in new[] { "Wave 02", "Boss Scene", "Arena", "Battle Gate", "Test_QUEST", "Cutscene" })
            Assert.True(PatrolRules.Scripted(name));
        Assert.False(PatrolRules.Scripted("Tut_02"));
    }
}
