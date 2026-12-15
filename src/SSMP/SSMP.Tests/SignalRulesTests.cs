using SSMP.Game;
using Xunit;

namespace SSMP.Tests;

public class SignalRulesTests {
    [Fact]
    public void ShortTapMarksOnceAndHoldWithNoChoiceCancels() {
        var press = new SignalGesture();
        Assert.Equal(SignalKind.Cancel, press.Step(0f, true, true, null));
        Assert.False(press.ShowWheel(.1f));
        Assert.Equal(SignalKind.Mark, press.Step(.1f, false, false, null));
        Assert.Equal(SignalKind.Cancel, press.Step(.12f, false, false, null));
        press.Step(1f, true, true, null);
        Assert.True(press.ShowWheel(1f + SignalRules.Hold));
        Assert.Equal(SignalKind.Cancel, press.Step(2f, false, false, null));
    }

    [Fact]
    public void ReleasingStickOverAnAdjacentSectorDoesNotUndoDisplayedCancel() {
        var press = new SignalGesture();
        press.Step(1f, true, true, null, stick: true);
        press.Step(1.3f, false, true, SignalRules.Sector(-1, 1, press.Choice), stick: true);
        Assert.True(press.ShowWheel(1.3f));
        Assert.Equal(SignalKind.Cancel, press.Choice);
        var sprangBack = SignalRules.Sector(-.2f, .65f, press.Choice);
        Assert.Equal(SignalKind.Cancel, press.Step(1.35f, false, false, sprangBack, stick: true));
        Assert.False(press.Held);
    }

    [Fact]
    public void LongHoldAtCentreDoesNotPickAnUnseenDirectionOnRelease() {
        var press = new SignalGesture();
        press.Step(4f, true, true, null, stick: true);
        press.Step(4.5f, false, true, null, stick: true);
        Assert.True(press.ShowWheel(4.5f));
        Assert.Equal(SignalKind.Cancel, press.Choice);
        Assert.Equal(SignalKind.Cancel, press.Step(4.55f, false, false,
            SignalRules.Sector(.8f, 0f, press.Choice), stick: true));
    }

    [Fact]
    public void KeyboardNumberPressedInTheGReleaseFrameIsStillAnExplicitChoice() {
        var press = new SignalGesture();
        press.Step(5f, true, true, null);
        press.Step(5.5f, false, true, null);
        Assert.True(press.ShowWheel(5.5f));
        Assert.Equal(SignalKind.Help, press.Step(5.6f, false, false, SignalKind.Help));
    }

    [Fact]
    public void AShortRightStickClickMarksEvenWhenTheStickWasAlreadyTilted() {
        var press = new SignalGesture();
        var tilted = SignalRules.Sector(0, 1, SignalKind.Cancel);
        press.Step(10f, true, true, tilted, stick: true);
        Assert.Equal(SignalKind.Mark, press.Step(10.12f, false, false, tilted, stick: true));
    }

    [Fact]
    public void StickCommitsEveryVisibleSectorAndCancellingNeedsAFreshPress() {
        var press = new SignalGesture();
        for (var i = 0; i < 8; i++) {
            var expected = (SignalKind)i;
            press.Step(20f, true, true, SignalKind.Help, stick: true);
            Assert.False(press.ShowWheel(20.1f));
            press.Step(20.25f, false, true, expected, stick: true);
            Assert.Equal(expected, press.Choice);
            press.Step(20.3f, false, true, null, stick: true);
            Assert.Equal(expected, press.Step(20.35f, false, false, SignalKind.Cancel, stick: true));
            Assert.False(press.ShowWheel(20.4f));
        }
        press.Step(21f, true, true, null, stick: true);
        press.Step(21.4f, false, true, SignalKind.Wait, stick: true);
        press.Cancel();
        Assert.Equal(SignalKind.Cancel, press.Step(21.6f, false, false, SignalKind.Wait, stick: true));
    }

    [Fact]
    public void KeyChoicePersistsUntilReleaseButMenuAndExplicitCancelClearIt() {
        var press = new SignalGesture();
        press.Step(0f, true, true, SignalKind.Gather);
        Assert.True(press.ShowWheel(.02f));
        Assert.Equal(SignalKind.Gather, press.Step(.1f, false, false, null));
        press.Step(2f, true, true, SignalKind.Follow);
        press.Step(2.1f, false, true, SignalKind.Cancel);
        Assert.Equal(SignalKind.Cancel, press.Step(2.15f, false, false, null));
        press.Step(3f, true, true, SignalKind.Danger);
        press.Cancel();
        press.Step(3.4f, false, true, SignalKind.Help);
        Assert.False(press.Held);
        Assert.Equal(SignalKind.Cancel, press.Step(4f, false, false, null));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(1, 0, 3)]
    [InlineData(1, -1, 4)]
    [InlineData(0, -1, 5)]
    [InlineData(-1, -1, 6)]
    [InlineData(-1, 0, 7)]
    [InlineData(-1, 1, 0)]
    public void RightStickMatchesClockwiseKeyboardLayout(float x, float y, byte expected) {
        var choice = SignalRules.Sector(x, y, SignalKind.Cancel);
        Assert.Equal((SignalKind)expected, choice);
        Assert.Equal(choice, SignalRules.Sector(.2f, .2f, choice));
        Assert.Equal(choice, SignalRules.Sector(float.NaN, 1f, choice));
    }

    [Fact]
    public void RejectInvalidMessagesAndKeepStaticPointsSeparateFromMovingTargets() {
        Assert.False(SignalRules.Valid(SignalKind.Cancel, "Room", 0, 0));
        Assert.False(SignalRules.Valid((SignalKind)8, "Room", 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "", 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, new string('x', 129), 0, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "Room", float.NaN, 0));
        Assert.False(SignalRules.Valid(SignalKind.Mark, "Room", 0, float.NegativeInfinity));
        for (byte i = 1; i <= 7; i++) {
            var kind = (SignalKind)i;
            Assert.True(SignalRules.Valid(kind, "Room", -16, 128));
            Assert.NotEqual("取消", SignalRules.Caption(kind));
            Assert.Equal(kind is SignalKind.Follow or SignalKind.Help, SignalRules.TracksPlayer(kind));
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
