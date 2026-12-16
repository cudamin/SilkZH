using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class ReviveRulesTests {
    [Fact]
    public void Rescue_reach_covers_teammates_beyond_the_old_radius() {
        Assert.True(ReviveRules.AtCocoon(4f, 0f));
        Assert.True(ReviveRules.AtCocoon(0f, -4.2f));
        Assert.True(ReviveRules.AtCocoon(3f, 3f));
        Assert.False(ReviveRules.AtCocoon(4.6f, 0f));
        Assert.False(ReviveRules.AtCocoon(3.3f, 3.3f));
    }

    [Fact]
    public void Reach_glow_is_scaled_to_the_wider_rescue_radius() {
        Assert.True(ReviveRules.Reach > ReviveRules.VanillaReach);
        Assert.Equal(ReviveRules.Reach / ReviveRules.VanillaReach, ReviveRules.GlowScale, 5);
        Assert.Equal(1.8f, ReviveRules.GlowScale, 5);
        Assert.Equal(ReviveRules.Reach, ReviveRules.VanillaReach * ReviveRules.GlowScale, 5);
    }

    [Fact]
    public void Airborne_non_hazard_down_moves_to_the_floor_below() {
        Assert.True(ReviveRules.GroundsDown(false, false));
        Assert.False(ReviveRules.GroundsDown(false, true));
        Assert.False(ReviveRules.GroundsDown(true, false));
        Assert.False(ReviveRules.GroundsDown(true, true));
    }

    [Fact]
    public void Floor_below_is_used_only_when_it_is_near_enough() {
        Assert.True(ReviveRules.UsableGroundDrop(0.5f, ReviveRules.MaxGroundDrop));
        Assert.True(ReviveRules.UsableGroundDrop(12f, ReviveRules.MaxGroundDrop));
        Assert.False(ReviveRules.UsableGroundDrop(0f, ReviveRules.MaxGroundDrop));
        Assert.False(ReviveRules.UsableGroundDrop(-1f, ReviveRules.MaxGroundDrop));
        Assert.False(ReviveRules.UsableGroundDrop(60f, ReviveRules.MaxGroundDrop));
    }

    [Fact]
    public void Own_freed_message_restores_a_downed_hero_only() {
        const byte freed = 6;
        Assert.True(ReviveRules.RestoresOnFreed(true, freed, freed, true));
        Assert.False(ReviveRules.RestoresOnFreed(false, freed, freed, true));
        Assert.False(ReviveRules.RestoresOnFreed(true, 7, freed, true));
        Assert.False(ReviveRules.RestoresOnFreed(true, freed, freed, false));
    }
}
