using SSMP.Game.Client.Economy;
using Xunit;

namespace SSMP.Tests;

// (Silkbound 0.3.24, shared economy) a death puts the shared wallet into the group's cocoon, as the game alone puts the
// player's; a second death before the cocoon is broken keeps the first's money in it
public class CocoonRuleTests {
    [Fact]
    public void A_death_moves_the_wallet_into_the_cocoon() =>
        Assert.Equal((120, 0), CocoonRule.PoolAfterDeath(oldPool: 0, wallet: 120, deadPurse: false, keepShare: 0.5f));

    [Fact]
    public void The_dead_purse_keeps_its_share() =>
        Assert.Equal((90, 30), CocoonRule.PoolAfterDeath(oldPool: 0, wallet: 120, deadPurse: true, keepShare: 0.25f));

    [Fact]
    public void A_second_death_keeps_the_first_cocoons_money() =>
        Assert.Equal((170, 0), CocoonRule.PoolAfterDeath(oldPool: 120, wallet: 50, deadPurse: false, keepShare: 0.5f));

    // another player broke the cocoon: a player who died into it gets what breaking their own gives (9 silk, the spool
    // mended where the game mends it); one who did not die gets nothing. (The user, 2026-11-24: "one doesn't have silk".)
    [Fact]
    public void A_dead_player_gets_their_silk_back_from_another_players_break() {
        Assert.Equal((true, false), CocoonRule.OwnRestore(diedSinceBreak: true, spoolBroken: true, silkMax: 9));
        Assert.Equal((true, true), CocoonRule.OwnRestore(diedSinceBreak: true, spoolBroken: true, silkMax: 12));
    }

    // after a reconnect the death is not remembered, but a broken spool (with more than the base 9 silk) is a death's
    [Fact]
    public void A_broken_spool_counts_as_a_death_after_a_reconnect() =>
        Assert.Equal((true, true), CocoonRule.OwnRestore(diedSinceBreak: false, spoolBroken: true, silkMax: 12));

    [Fact]
    public void A_player_who_did_not_die_gets_nothing() {
        Assert.Equal((false, false), CocoonRule.OwnRestore(diedSinceBreak: false, spoolBroken: false, silkMax: 12));
        // with the base 9 silk the game never mends the flag: it says nothing about a death
        Assert.Equal((false, false), CocoonRule.OwnRestore(diedSinceBreak: false, spoolBroken: true, silkMax: 9));
    }

    // the game's own step: an unchanged pool and wallet mean its death block did not run (a non-lethal death)
    [Fact]
    public void Only_a_step_that_moved_the_money_was_a_death() {
        Assert.True(CocoonRule.DeathRan(poolBefore: 120, poolAfter: 0, walletBefore: 0, walletAfter: 0));
        Assert.True(CocoonRule.DeathRan(poolBefore: 0, poolAfter: 50, walletBefore: 50, walletAfter: 0));
        Assert.False(CocoonRule.DeathRan(poolBefore: 0, poolAfter: 0, walletBefore: 0, walletAfter: 0));
        Assert.False(CocoonRule.DeathRan(poolBefore: 70, poolAfter: 70, walletBefore: 40, walletAfter: 40));
    }
}
