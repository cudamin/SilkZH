using SSMP.Game;
using Xunit;

namespace SSMP.Tests;

public class SignalRulesTests {
    [Fact]
    public void HostStillValidatesLegacySignalMessages() {
        Assert.False(SignalRules.Valid(SignalKind.Cancel, "Room", 0, 0));
        Assert.False(SignalRules.Valid((SignalKind)8, "Room", 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "", 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, new string('x', 129), 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "Room", float.NaN, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "Room", 0, float.NegativeInfinity));
        SignalKind[] signals = [SignalKind.Gather, SignalKind.Ready, SignalKind.Follow, SignalKind.Mark,
            SignalKind.Help, SignalKind.Wait, SignalKind.Danger];
        for (var i = 0; i < signals.Length; i++) {
            Assert.Equal(i + 1, (int)signals[i]);
            Assert.True(SignalRules.Valid(signals[i], "Room", -16, 128));
        }
    }

    [Fact]
    public void EverySeatCanSignalTogetherAndDisconnectOnlyResetsItsOwnLimit() {
        var rate = new SignalRate();
        for (ushort id = 0; id < CoopLimit.Total; id++) {
            Assert.False(rate.Accept(id, 0, 10));
            Assert.True(rate.Accept(id, 1, 10));
            Assert.False(rate.Accept(id, 2, 10 + SignalRules.Cooldown - .01));
            Assert.True(rate.Accept(id, 2, 10 + SignalRules.Cooldown));
            Assert.False(rate.Accept(id, 1, 20));
            Assert.False(rate.Accept(id, 2, 21));
        }
        rate.Leave(1);
        Assert.True(rate.Accept(1, 1, 22));
        Assert.False(rate.Accept(0, 1, 22));
        rate.Clear();
        Assert.True(rate.Accept(0, 1, 23));
    }
}
