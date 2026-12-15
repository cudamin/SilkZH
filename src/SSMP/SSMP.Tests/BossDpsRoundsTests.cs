using SSMP.Game;
using Xunit;
using static SSMP.Game.BossDpsRounds.Presentation;

namespace SSMP.Tests;

public class BossDpsRoundsTests {
    private readonly BossDpsRounds _rounds = new();

    private void Hit(int damage, string scene = "A") =>
        _rounds.Hit(scene, "boss", "boss", "boss", damage, 0, PartyActivity.Ready, 0);

    [Fact]
    public void FirstHitCanBeatTheHostsBeginButCannotCarryToARetry() {
        _rounds.Hit("A", "boss|other", "boss", "boss", 70, 10, PartyActivity.Ready, 1);
        _rounds.Hit("A", "boss|other", "add", "add", 90, 10, PartyActivity.Ready, 1);
        _rounds.Hit("A", "boss|other", "boss", "boss", 70, 10, PartyActivity.Down, 1);
        Assert.Null(_rounds.Current("A"));
        _rounds.Hit("A", "boss|other", "other", "other", 70, 10, PartyActivity.Ready, 1);
        _rounds.Begin("A", 1, "boss", true, 1.2f);
        _rounds.Begin("A", 1, "boss", true, 1.2f);
        Assert.Equal(60, _rounds.Finish("A", 1, true)!.Damage);
        _rounds.Hit("A", "boss|other", "boss", "boss", 70, 10, PartyActivity.Ready, 1.4f);
        _rounds.Begin("A", 2, "boss", true, 1.5f);
        Assert.Equal(0, _rounds.Finish("A", 2, true)!.Damage);
    }

    [Fact]
    public void FirstHitCannotCarryAcrossScenesConnectionsOrLongDelays() {
        void HitBeforeBegin() => _rounds.Hit("A", "boss|other", "boss", "boss", 70, 10, PartyActivity.Ready, 1);
        HitBeforeBegin();
        _rounds.Current("B");
        _rounds.Begin("A", 1, "boss", true, 1.1f);
        Assert.Equal(0, _rounds.Finish("A", 1, true)!.Damage);
        _rounds.Clear();
        HitBeforeBegin();
        _rounds.Clear();
        _rounds.Begin("A", 1, "boss", true, 1.1f);
        Assert.Equal(0, _rounds.Finish("A", 1, true)!.Damage);
        _rounds.Clear();
        HitBeforeBegin();
        _rounds.Begin("A", 1, "boss", true, 100);
        Assert.Equal(0, _rounds.Finish("A", 1, true)!.Damage);
    }

    [Fact]
    public void DuplicateBeginPreservesDamageButReconnectStartsANewContribution() {
        _rounds.Begin("A", 1, "boss", true);
        Hit(40);
        _rounds.Begin("A", 1, "boss", true);
        Hit(60);
        Assert.Equal(100, _rounds.Current("A")!.Damage);
        _rounds.Clear();
        Assert.Null(_rounds.Current("A"));
        _rounds.Begin("A", 1, "boss", true);
        Hit(60);
        Assert.Equal(60, _rounds.Finish("A", 1, true)!.Damage);
        Assert.Null(_rounds.Finish("A", 1, true));
        _rounds.Begin("A", 1, "boss", true);
        Assert.Null(_rounds.Current("A"));
    }

    [Fact]
    public void PreviousFinishAndResultDoNotReplaceOrCoverARetry() {
        _rounds.Begin("A", 1, "boss", true);
        Hit(70);
        _rounds.Begin("A", 2, "boss", true);
        Hit(20);
        Assert.Equal(70, _rounds.Finish("A", 1, true)!.Damage);
        Assert.Equal(Chat, _rounds.Result("A", 1, true));
        Assert.Equal(Ignore, _rounds.Result("A", 1, true));
        _rounds.Begin("A", 1, "boss", true);
        Hit(10);
        Assert.Equal(30, _rounds.Finish("A", 2, true)!.Damage);
        Assert.Equal(Panel, _rounds.Result("A", 2, true));
        Assert.Equal(Ignore, _rounds.Result("A", 2, true));
        Assert.Null(_rounds.Current("A"));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 25)]
    [InlineData(true, 25)]
    public void EachVisitedSceneOwesOneFinalEvenAfterLeaving(bool reverse, int second) {
        _rounds.Begin("A", 1, "boss", true);
        Hit(70);
        _rounds.Begin("B", 2, "boss", true);
        Hit(second, "B");
        if (reverse) Assert.Equal(second, _rounds.Finish("B", 2, true)!.Damage);
        Assert.Equal(70, _rounds.Finish("A", 1, false)!.Damage);
        if (!reverse) Assert.Equal(second, _rounds.Finish("B", 2, true)!.Damage);
        Assert.Equal(Chat, _rounds.Result("A", 1, false));
        Assert.Equal(Panel, _rounds.Result("B", 2, true));
    }

    [Fact]
    public void OldBroadcastOnlyCountsAfterEnteringTheArena() {
        _rounds.Begin("B", 1, "boss", false);
        Assert.Null(_rounds.Finish("B", 1, false));
        Assert.Equal(Ignore, _rounds.Result("B", 1, false));
        _rounds.Begin("B", 2, "boss", false);
        Hit(60, "B");
        Assert.Equal(60, _rounds.Finish("B", 2, false)!.Damage);
    }

    [Fact]
    public void ReorderedNotificationsNeverReopenAClosedRound() {
        Assert.Null(_rounds.Finish("A", 1, true));
        Assert.Equal(0, _rounds.Begin("A", 1, "boss", true)!.Damage);
        Assert.Null(_rounds.Finish("A", 1, true));
        Assert.Null(_rounds.Current("A"));
        Assert.Equal(Panel, _rounds.Result("A", 1, true));
        Assert.Equal(Panel, _rounds.Result("A", 2, true));
        Assert.Null(_rounds.Begin("A", 2, "boss", true));
        Assert.Null(_rounds.Finish("A", 2, true));
        Assert.Null(_rounds.Current("A"));
    }

    [Fact]
    public void OnlyActualBossHpLostWhileFightingCounts() {
        _rounds.Begin("A", 1, "boss", true);
        var fight = _rounds.Current("A")!;
        _rounds.Hit("A", "boss", "boss", "boss", 70, 60, PartyActivity.Ready, 0);
        _rounds.Hit("A", "boss", "add", "add", 60, 50, PartyActivity.Ready, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, 80, PartyActivity.Ready, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, 60, PartyActivity.Ready, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, 30, PartyActivity.Down, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, 30, PartyActivity.Watching, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, 30, PartyActivity.Respawning, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 60, -90, PartyActivity.Ready, 0);
        _rounds.Hit("A", "boss", "boss", "boss", 0, -10, PartyActivity.Ready, 0);
        Assert.Equal(70, fight.Damage);
        Assert.Equal(2u, fight.Hits);
    }
}
