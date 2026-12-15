using System.Linq;
using SSMP.Game;
using Xunit;

namespace SSMP.Tests;

public class RallyRulesTests {
    [Fact]
    public void EnterOnceAndWaitForSource() {
        Assert.Equal(RallyStep.EnterRoom, RallyRules.Decide(true, true, false, false, false, false, 0));
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, true, false, true, false, false, 1));
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, true, true, true, false, false, 2));
        Assert.Equal(RallyStep.Position, RallyRules.Decide(true, true, true, true, false, true, 3));
    }
    [Fact]
    public void RemainInsideOrStepThroughClosedGate() {
        Assert.Equal(RallyStep.Done, RallyRules.Decide(true, true, true, false, true, true, 0));
        Assert.Equal(RallyStep.Position, RallyRules.Decide(true, true, true, false, false, true, 0));
    }
    [Fact]
    public void NeverInterruptUnsafeStatesOrReplayStaleSummons() {
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, false, false, false, false, true, 2));
        Assert.Equal(RallyStep.Cancel, RallyRules.Decide(true, false, false, false, false, true, 46));
        Assert.Equal(RallyStep.Cancel, RallyRules.Decide(false, true, false, false, false, true, 1));
    }
    [Fact]
    public void DuplicateFlagsUseSeparateEntrances() => Assert.NotEqual(
        RallyRules.Key("defeatedVampireGnatBoss", "Greymoor_05"), RallyRules.Key("defeatedVampireGnatBoss", "Greymoor_08"));

    [Fact]
    public void FirstTriggerWinsUntilEveryoneSettlesOrDisconnects() {
        var host = new RallyHost();
        ushort[] players = { 9, 3, 15, 0 };
        var first = host.Start(3, "A", 0, players, 0)!;
        Assert.Equal(new ushort[] { 0, 9, 15 }, first.Recipients);
        Assert.Null(host.Start(9, "B", 0, players, 0));
        Assert.Null(host.Start(15, "A", 0, players, 0));
        host.Finish(first.Number, 9);
        host.Finish(first.Number, 9);
        host.Finish(first.Number, 3);
        host.Finish(first.Number, 12);
        host.Leave(15, false); // recipient changing rooms
        Assert.Same(first, host.Current);
        Assert.Equal(2, first.Pending.Count);
        host.Leave(15, true);
        host.Finish(first.Number, 0);
        Assert.Null(host.Current);
        Assert.Null(host.Start(9, "B", 1, players, 0)); // delayed competing request
        Assert.Null(host.Start(9, "B", 1, players, first.Number + 1));
        var second = host.Start(9, "B", 1, players, first.Number)!;
        Assert.True(second.Number > first.Number);
        host.Finish(first.Number, 3);
        Assert.Contains((ushort)3, second.Pending);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceLeavingRoomOrSessionReleasesTripImmediately(bool disconnect) {
        var host = new RallyHost();
        ushort[] players = { 2, 4, 0 };
        var first = host.Start(0, "A", 1, players, 0)!;
        host.Finish(first.Number, 4);
        var cancelled = host.Leave(0, disconnect);
        Assert.Same(first, cancelled);
        Assert.Equal((ushort)2, Assert.Single(cancelled!.Pending));
        Assert.Null(host.Current);
        Assert.NotNull(host.Start(4, "A", 2, players, first.Number));
    }

    [Fact]
    public void HostAndClientAgreeOnDeadlineAndRoomReset() {
        var host = new RallyHost();
        ushort[] players = { 0, 1 };
        Assert.Null(host.Start(0, "A", 0, new ushort[] { 0 }, 0));
        var trip = host.Start(0, "A", 4, players, 0)!;
        Assert.Null(host.Expire(48.999));
        Assert.Same(trip, host.Expire(49));
        Assert.Equal(RallyStep.Cancel, RallyRules.Decide(true, true, false, false, false, false, 45));
        var next = host.Start(0, "A", 49, players, 0)!;
        host.Finish(next.Number, 1);
        Assert.Null(host.Start(1, "A", 50, players, next.Number)); // repeated encounter
        Assert.Null(host.Start(0, "B", 50, players, 0)); // same sender
        host.Reset();
        Assert.NotNull(host.Start(0, "A", 50, players, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationRejectsLateCompetingTriggerButAllowsFreshInvitation(bool timeout) {
        var host = new RallyHost();
        ushort[] players = { 0, 1, 2 };
        var first = host.Start(0, "A", 0, players, 0)!;
        var now = timeout ? RallyRules.Timeout : 1;
        var cancelled = timeout ? host.Expire(now) : host.Leave(0, false);
        Assert.Same(first, cancelled);
        // Player 1 sent this before seeing A. Its request arrived after A was cancelled.
        Assert.Null(host.Start(1, "B", now, players, 0));
        Assert.NotNull(host.Start(1, "B", now, players, first.Number));
    }

    [Fact]
    public void ReconnectedIdCanInviteAndLateReplyCannotCloseTheNewRound() {
        var host = new RallyHost();
        ushort[] players = { 0, 1, 2 };
        var first = host.Start(0, "A", 0, players, 0)!;
        host.Cancel();
        host.Leave(1, true);
        var second = host.Start(1, "B", 1, players, 0)!;
        host.Finish(second.Number, 0);
        host.Finish(first.Number, 2);
        Assert.Same(second, host.Current);
        host.Finish(second.Number, 2);
        Assert.Null(host.Current);
    }

    [Fact]
    public void OutOfOrderCancellationCannotReopenOrOverrideANewerTrip() {
        var inbox = new RallyInbox();
        Assert.False(inbox.Open(0));
        Assert.True(inbox.Close(2));
        Assert.False(inbox.Open(2));
        Assert.False(inbox.Open(1));
        Assert.True(inbox.Open(3));
        Assert.False(inbox.Close(2));
        Assert.False(inbox.Open(3));
        Assert.True(inbox.Close(3));
        Assert.False(inbox.Open(3));
        inbox.Reset();
        Assert.True(inbox.Open(1));
    }

    [Fact]
    public void InvitationsRequireExplicitConsentBeforeDeadline() {
        Assert.Equal(RallyAnswer.Pending, RallyRules.Answer(0, false, false));
        Assert.Equal(RallyAnswer.Travel, RallyRules.Answer(14.99f, true, false));
        Assert.Equal(RallyAnswer.Stay, RallyRules.Answer(2, false, true));
        Assert.Equal(RallyAnswer.Stay, RallyRules.Answer(2, true, true));
        Assert.Equal(RallyAnswer.Stay, RallyRules.Answer(15, true, false));
        Assert.Equal(RallyAnswer.Stay, RallyRules.Answer(15, false, false));
    }

    [Fact]
    public void SparsePlayerIdsGetSeparateFirstChoicesAndSafeFallbackOrder() {
        var host = new RallyHost();
        var ids = Enumerable.Range(0, CoopLimit.Total).Select(i => (ushort)(i * 12)).Reverse().ToArray();
        var round = host.Start(12, "A", 1, ids, 0)!;
        var orders = round.Recipients.Select((_, i) => RallyRules.Offsets((byte)i).ToArray()).ToArray();
        Assert.Equal(CoopLimit.Total - 1, orders.Select(order => order.First()).Distinct().Count());
        Assert.All(orders, order => {
            Assert.Equal(0f, order.Last());
            Assert.Equal(orders[0].OrderBy(x => x), order.Distinct().OrderBy(x => x));
        });
    }
}
