using System.Collections.Generic;
using System.Linq;
using SSMP.Game;
using Xunit;
using Peer = SSMP.Game.BossDpsBoard.Peer;

namespace SSMP.Tests;

public class BossDpsRulesTests {
    private readonly Peer _one = new(1, "甲", "first", new object());
    private readonly Peer _two = new(2, "乙", "second", new object());

    private static BossDpsBoard.Changes Tick(BossDpsBoard board, long now) {
        var changes = board.Drain(now) ?? new BossDpsBoard.Changes();
        foreach (var fight in changes.Finishes) board.FinishSent(fight, now);
        return changes;
    }

    [Theory]
    [InlineData(1900, 114, 76)]
    [InlineData(500, 30, 20)]
    public void FractionalDurationDrivesBothTeamAndPersonalDps(int ms, int first, int second) {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one, _two], 0);
        var round = Tick(board, 0).Begins.First().Fight.Round;
        board.Receive(_one, "A", round, first, 1, false, 0);
        board.Receive(_two, "A", round, second, 1, false, 0);
        board.End("A", BossDpsRules.Won, ms);
        var end = Tick(board, ms).Finishes.Single();
        Assert.Equal(ms / 1000.0, end.Duration);
        var result = Tick(board, ms + 750).Results.Single();
        var lines = BossDpsRules.ChatLines(end.Kind, result.Fight.Duration, result.Entries);
        Assert.Contains("团队 DPS 100.0", lines[0]);
        Assert.Contains("DPS 60.0　占比 60.0%", lines[1]);
        Assert.Contains("DPS 40.0　占比 40.0%", lines[2]);
    }

    [Fact]
    public void DelayedFinishLeavesAFullWindowForTheLastHit() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one, _two], 0);
        var round = Tick(board, 0).Begins.First().Fight.Round;
        board.Receive(_one, "A", round, 190, 3, false, 0);
        board.End("A", BossDpsRules.Won, 2000);
        var send = Tick(board, 2750);
        Assert.Single(send.Finishes);
        Assert.Empty(send.Results);
        Assert.True(board.Receive(_one, "A", round, 200, 4, true, 2800));
        Assert.False(board.Receive(new Peer(3, "丙", "third", new object()), "A", round, 10, 1, true, 2850));
        Assert.Empty(Tick(board, 3499).Results);
        Assert.False(board.Receive(_two, "A", round, 90, 1, true, 3500));
        var result = Tick(board, 3500).Results.Single();
        Assert.Equal(2, result.Fight.Duration);
        Assert.Equal(200, BossDpsRules.Total(result.Entries));
        Assert.Empty(Tick(board, 3501).Results);
    }

    [Fact]
    public void RejoinCombinesOnlyTheConfirmedDamage() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one], 0);
        var round = Tick(board, 0).Begins.First().Fight.Round;
        Assert.True(board.Receive(_one, "A", round, 40, 2, false, 0));
        var returning = new Peer(2, "甲", "first", new object());
        board.Enter("A", returning);
        Assert.Equal(round, Tick(board, 1000).Begins.Single().Fight.Round);
        Assert.False(board.Receive(_one, "A", round, 70, 3, false, 1100));
        Assert.True(board.Receive(returning, "A", round, 60, 3, false, 1100));
        board.Enter("A", returning);
        board.End("A", BossDpsRules.Won, 2000);
        Tick(board, 2000);
        Assert.True(board.Receive(returning, "A", round, 60, 3, true, 2100));
        Assert.True(board.Receive(returning, "A", round, 60, 3, true, 2101));
        var entry = Assert.Single(Tick(board, 2102).Results.Single().Entries);
        Assert.Equal(100, entry.Damage);
        Assert.Equal(5u, entry.Hits);
        Assert.Equal(2, entry.Id);
        Assert.Empty(Tick(board, 2750).Results);
    }

    [Fact]
    public void AnotherIdentityReusingANameAndIdDoesNotInheritDamage() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one], 0);
        var round = Tick(board, 0).Begins.Single().Fight.Round;
        board.Receive(_one, "A", round, 40, 1, false, 1);
        var newcomer = new Peer(1, "甲", "other", new object());
        board.Enter("B", newcomer);
        Assert.Empty(Tick(board, 100).Begins);
        Assert.False(board.Receive(newcomer, "A", round, 60, 1, false, 150));
        board.Enter("A", newcomer);
        Assert.Same(newcomer, Tick(board, 200).Begins.Single().Peer);
        Assert.True(board.Receive(newcomer, "A", round, 60, 1, false, 500));
        board.End("A", BossDpsRules.Won, 1000);
        board.Enter("A", _two);
        Assert.Empty(Tick(board, 1000).Begins);
        Assert.Equal(new long[] { 60, 40 }, Tick(board, 1750).Results.Single().Entries.Select(e => e.Damage));
    }

    [Fact]
    public void OnlyParticipantsFinalReportsCanCloseTheWindowEarly() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one, _two], 0);
        var round = Tick(board, 0).Begins.First().Fight.Round;
        board.End("A", BossDpsRules.Won, 500);
        board.End("A", BossDpsRules.Wiped, 501);
        var finish = Assert.Single(board.Drain(1250)!.Finishes);
        Assert.Null(board.Drain(2200));
        board.FinishSent(finish, 2200);
        board.Receive(_one, "A", round, 50, 2, true, 2280);
        board.Receive(_two, "A", round, 0, 0, false, 2300);
        Assert.Empty(Tick(board, 2400).Results);
        board.Receive(_two, "A", round, 0, 0, true, 2500);
        var result = Tick(board, 2510).Results.Single();
        Assert.Equal(BossDpsRules.Won, result.Fight.Kind);
        Assert.Equal(100, BossDpsRules.Dps(BossDpsRules.Total(result.Entries), result.Fight.Duration));
    }

    [Fact]
    public void ClearDropsPendingMessagesAndConfirmedScores() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one], 0);
        var round = Tick(board, 0).Begins.Single().Fight.Round;
        board.End("A", BossDpsRules.Wiped, 100);
        board.Start("B", "boss", [_two], 110);
        board.Clear();
        Assert.Null(board.Drain(1000));
        Assert.False(board.Receive(_one, "A", round, 30, 1, true, 1200));
    }

    [Fact]
    public void QuickRetryKeepsThePreviousSettlementSeparate() {
        var board = new BossDpsBoard(1000);
        board.Start("A", "boss", [_one], 0);
        var first = Tick(board, 0).Begins.First().Fight.Round;
        board.End("A", BossDpsRules.Wiped, 4000);
        board.Start("A", "boss", [_one], 4010);
        var changes = Tick(board, 4030);
        var second = changes.Begins.First().Fight.Round;
        Assert.Equal(first, changes.Finishes.Single().Round);
        Assert.True(board.Receive(_one, "A", first, 70, 3, false, 0));
        Assert.True(board.Receive(_one, "A", second, 10, 1, false, 0));
        var previous = Tick(board, 4780).Results.Single();
        Assert.Equal(BossDpsRules.Wiped, previous.Fight.Kind);
        Assert.Equal(70, previous.Entries.Single().Damage);
        Assert.False(board.Receive(_one, "A", first, 80, 4, false, 0));
        Assert.True(board.Receive(_one, "A", second, 20, 2, false, 0));
        board.End("A", BossDpsRules.Won, 5000);
        Assert.Equal(second, Tick(board, 5000).Finishes.Single().Round);
        Assert.Equal(20, Tick(board, 5750).Results.Single().Entries.Single().Damage);
    }

    [Fact]
    public void BossMatchHandlesMultipleBodiesPathsAndClones() {
        Assert.True(BossDpsRules.IsBoss("Dancer A|Dancer B", "Dancer B(Clone)", "Root/Dancer B(Clone)"));
        Assert.True(BossDpsRules.IsBoss("Head", "Head", "Boss Scene/Head"));
        Assert.True(BossDpsRules.IsBoss("Boss Scene/Control/Head", "Head", "Boss Scene/Control/Head(Clone)"));
        Assert.False(BossDpsRules.IsBoss("Dancer A", "Dancer B", "Root/Dancer B"));
        Assert.False(BossDpsRules.IsBoss("Head", "Head Helper", "Boss Scene/Head Helper"));
        Assert.False(BossDpsRules.IsBoss("", "Head", "Head"));
    }

    [Fact]
    public void RankingAndFormattingShowSortedShareAndDps() {
        var entries = new List<BossDpsEntry> {
            new() { Id = 2, Name = "甲", Damage = 300, Hits = 10 },
            new() { Id = 1, Name = "乙", Damage = 100, Hits = 5 },
            new() { Id = 3, Name = "丙", Damage = 0, Hits = 0 }
        };
        var ranked = BossDpsRules.Rank(entries);
        Assert.Equal(new ushort[] { 2, 1, 3 }, new[] { ranked[0].Id, ranked[1].Id, ranked[2].Id });
        Assert.Equal(400, BossDpsRules.Total(entries));
        var lines = BossDpsRules.ChatLines(BossDpsRules.Won, 2.0, entries);
        Assert.Equal("首领战胜利！用时 2.0 秒　全队伤害 400　团队 DPS 200.0", lines[0]);
        Assert.Equal("#1 甲　伤害 300　DPS 150.0　占比 75.0%", lines[1]);
        Assert.Equal("#2 乙　伤害 100　DPS 50.0　占比 25.0%", lines[2]);
        Assert.Equal("#3 丙　伤害 0　DPS 0.0　占比 0.0%", lines[3]);
    }

    [Fact]
    public void WipedAndEmptyResultsAreReadable() {
        Assert.Equal("首领战失败（团灭）", BossDpsRules.Outcome(BossDpsRules.Wiped));
        Assert.Equal("1 分 15 秒", BossDpsRules.Duration(75.4));
        Assert.Equal("0.0 秒", BossDpsRules.Duration(0));
        Assert.Equal(0, BossDpsRules.Dps(0, 0));
        Assert.Equal(1000, BossDpsRules.Dps(100, 0), 3);
        var lines = BossDpsRules.ChatLines(BossDpsRules.Wiped, 3.0, new List<BossDpsEntry>());
        Assert.Equal("首领战失败（团灭）！用时 3.0 秒　全队伤害 0　团队 DPS 0.0", lines[0]);
        Assert.Equal("没有可结算的伤害记录。", lines[1]);
    }

    [Fact]
    public void ValidationRejectsMalformedReportsAndResults() {
        Assert.True(BossDpsRules.ValidReport("Tut_03", 1, 100, 2));
        Assert.False(BossDpsRules.ValidReport("", 1, 100, 2));
        Assert.False(BossDpsRules.ValidReport("Tut_03", 0, 100, 2));
        Assert.False(BossDpsRules.ValidReport("Tut_03", 1, -1, 2));
        Assert.False(BossDpsRules.ValidReport("Tut_03", 1, BossDpsRules.MaxDamage + 1, 2));
        Assert.False(BossDpsRules.ValidReport("Tut_03", 1, 100, BossDpsRules.MaxHits + 1));
        Assert.True(BossDpsRules.ValidKind(BossDpsRules.Won));
        Assert.True(BossDpsRules.ValidKind(BossDpsRules.Wiped));
        Assert.False(BossDpsRules.ValidKind(0));
        Assert.False(BossDpsRules.ValidSeconds(double.NaN));
        Assert.False(BossDpsRules.ValidSeconds(-1));
        Assert.False(BossDpsRules.ValidSeconds(BossDpsRules.MaxDuration + 1));
    }

    [Fact]
    public void BoardAggregatesReportsAndSettlesAfterTheWindow() {
        var board = new BossDpsBoard(1000);
        board.Start("Tut_03", "defeatedMossMother", [_one, _two], 0);
        var changes = Tick(board, 0);
        Assert.Equal(2, changes.Begins.Count);
        var round = changes.Begins[0].Fight.Round;
        Assert.True(board.Receive(_one, "Tut_03", round, 300, 3, false, 0));
        Assert.False(board.Receive(_one, "Tut_03", round + 1, 300, 3, false, 0));
        Assert.True(board.Receive(_two, "Tut_03", round, 100, 1, false, 0));
        Assert.False(board.Receive(_two, "Tut_03", round, 50, 1, false, 0));

        board.End("Tut_03", BossDpsRules.Won, 2000);
        changes = Tick(board, 2000);
        Assert.Single(changes.Finishes);
        Assert.Equal(2.0, changes.Finishes[0].Duration);
        Assert.Empty(changes.Results);

        changes = Tick(board, 2749);
        Assert.Empty(changes.Results);
        changes = Tick(board, 2750);
        Assert.Single(changes.Results);
        var entries = changes.Results[0].Entries;
        Assert.Equal(new[] { "甲", "乙" }, entries.Select(e => e.Name).ToArray());
        Assert.Equal(new long[] { 300, 100 }, entries.Select(e => e.Damage).ToArray());
        Assert.False(board.Receive(_one, "Tut_03", round, 300, 3, false, 0));
    }

    [Fact]
    public void BoardIncludesZeroDamageFightersAndLateReporters() {
        var board = new BossDpsBoard(1000);
        board.Start("Tut_03", "defeatedMossMother", [_one, _two], 0);
        var changes = Tick(board, 0);
        var round = changes.Begins[0].Fight.Round;
        Assert.True(board.Receive(_one, "Tut_03", round, 50, 1, false, 0));
        var late = new Peer(4, "丁", "fourth", new object());
        Assert.False(board.Receive(late, "Tut_03", round, 80, 2, false, 100));
        board.Enter("Tut_03", late);
        Assert.True(board.Receive(late, "Tut_03", round, 80, 2, false, 200));
        board.End("Tut_03", BossDpsRules.Wiped, 1000);
        Assert.Single(Tick(board, 1000).Finishes);
        changes = Tick(board, 2000);
        var entries = changes.Results.Single().Entries;
        Assert.Equal(new[] { "丁", "甲", "乙" }, entries.Select(e => e.Name).ToArray());
        Assert.Equal(new long[] { 80, 50, 0 }, entries.Select(e => e.Damage).ToArray());
        Assert.Equal(BossDpsRules.Wiped, changes.Results[0].Fight.Kind);
    }

    [Fact]
    public void BoardSettlesAnEmptyFightAndStartsANewRound() {
        var board = new BossDpsBoard(1000);
        board.Start("Tut_03", "defeatedMossMother", [_one], 0);
        var changes = Tick(board, 0);
        var first = changes.Begins[0].Fight.Round;
        board.End("Tut_03", BossDpsRules.Won, 500);
        Assert.Single(Tick(board, 500).Finishes);
        changes = Tick(board, 1250);
        Assert.Single(changes.Results);
        Assert.Equal(0, changes.Results[0].Entries.Single().Damage);
        Assert.Equal(1, changes.Results[0].Entries.Single().Id);

        board.Start("Tut_03", "defeatedMossMother", [_one], 2000);
        changes = Tick(board, 2000);
        Assert.Single(changes.Begins);
        Assert.True(changes.Begins[0].Fight.Round > first);
    }
}
