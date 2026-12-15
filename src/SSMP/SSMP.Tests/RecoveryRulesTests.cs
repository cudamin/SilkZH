using SSMP.Game.Client.Recovery;
using Xunit;

namespace SSMP.Tests;

public class RecoveryRulesTests {
    [Fact]
    public void RetryAfterStationaryEnterConsumesLatestPoseOnlyOnce() {
        var pending = new PendingEntries<string>();
        pending.Hold(3, "old", 1);
        pending.Hold(3, "stationary", 2);
        Assert.Null(pending.Take(4, 2));
        Assert.Equal("stationary", pending.Take(3, 2));
        Assert.Null(pending.Take(3, 2));
    }

    [Fact]
    public void WaitingRosterKeepsMovementWithoutRenewingExpiredEntries() {
        var pending = new PendingEntries<int[]>();
        pending.Hold(1, [0, 1], 0);
        pending.Peek(1, 1)![0] = 9;
        pending.Peek(1, 2)![1] = 0;
        Assert.Equal(new[] { 9, 0 }, pending.Take(1, 3));
        pending.Hold(1, [2, 1], 4);
        Assert.NotNull(pending.Peek(1, 8));
        Assert.Null(pending.Peek(1, 9));
    }

    [Fact]
    public void DisconnectBeforeRosterRetryOnlyBlocksMatchingDepartedPeer() {
        var departures = new PendingEntries<string>();
        departures.Hold(3, "离开", 1);
        Assert.Equal("离开", departures.Peek(3, 1));
        Assert.NotEqual("替换", departures.Peek(3, 2));
        Assert.Null(departures.Peek(4, 2));
        Assert.Null(departures.Peek(3, 6));
    }

    [Fact]
    public void DelayedRosterCannotReviveDepartedOrExpiredSceneEntries() {
        var pending = new PendingEntries<string>();
        pending.Hold(1, "left", 0);
        pending.Hold(2, "expired", 0);
        pending.Hold(3, "previous room", 3);
        pending.Discard(1);
        Assert.Null(pending.Take(1, 3));
        Assert.Null(pending.Take(2, 6));
        pending.Clear();
        Assert.Null(pending.Take(3, 6));
    }

    [Fact]
    public void RejoinResendsStationaryPoseThenGoesIdle() {
        var pose = new PoseSync();
        Assert.Equal((true, true), pose.Sample(0, 0, 0, false, 17));
        Assert.Equal((false, false), pose.Sample(349, 0, 0, false, 17));
        Assert.Equal((true, true), pose.Sample(350, 0, 0, false, 17));
        Assert.Equal((false, false), pose.Sample(60000, 0, 0, false, 17));
        pose.Reset();
        Assert.Equal((true, true), pose.Sample(60001, 0, 0, false, 17));
    }

    [Fact]
    public void CongestionLimitsMovementButDoesNotDelayTurns() {
        var pose = new PoseSync();
        pose.Sample(0, 1, 1, true, 50);
        Assert.Equal((false, true), pose.Sample(16, 2, 1, false, 50));
        Assert.Equal((false, false), pose.Sample(32, 3, 1, false, 50));
        Assert.Equal((true, false), pose.Sample(50, 4, 1, false, 50));
        Assert.Equal((true, true), pose.Sample(66, 5, 1, true, 17));
        Assert.Equal((false, false), pose.Sample(400, 5, 1, true, 17));
        Assert.Equal((true, true), pose.Sample(416, 5, 1, true, 17));
    }

    [Fact]
    public void LongRunStillReplaysTurnOnceWithoutResendingEveryStep() {
        var pose = new PoseSync();
        pose.Sample(0, 0, 0, true, 17);
        Assert.Equal((false, false), pose.Sample(50, 1e-6f, 0, true, 17));
        Assert.Equal((true, false), pose.Sample(300, 2, 0, true, 17));
        Assert.Equal((true, true), pose.Sample(350, 3, 0, true, 17));
        Assert.Equal((true, false), pose.Sample(400, 4, 0, true, 17));
        Assert.Equal((true, false), pose.Sample(750, 4, 0, true, 17));
        Assert.Equal((false, false), pose.Sample(1100, 4, 0, true, 17));
    }

    [Fact]
    public void InvalidCoordinatesCannotReplaceLastPose() {
        var pose = new PoseSync();
        Assert.Equal((false, false), pose.Sample(0, float.NaN, 1, true, 17));
        Assert.Equal((true, true), pose.Sample(1, 2, 1, true, 17));
        Assert.Equal((false, false), pose.Sample(20, 3, float.PositiveInfinity, false, 17));
        Assert.Equal((false, false), pose.Sample(21, 2, 1, true, 17));
    }

    [Fact]
    public void BurstOfJoinsKeepsEarliestReplayAndLatestFollowUp() {
        var replay = new MapReplay();
        Assert.False(replay.Due(0));
        replay.Joined(1, 1f);
        replay.Joined(2, 1.25f);
        Assert.False(replay.Due(1.49f));
        Assert.True(replay.Due(1.5f));
        Assert.False(replay.Due(4f));
        Assert.True(replay.Due(4.25f));
        Assert.False(replay.Due(60f));
    }

    [Fact]
    public void DelayedMapReplaysOnceAndDisconnectClearsPendingReplay() {
        var replay = new MapReplay();
        replay.Joined(1, 1f);
        Assert.True(replay.Due(15f));
        Assert.False(replay.Due(16f));
        replay.Joined(2, 17f);
        replay.Reset();
        replay.Ready(2, 24f);
        Assert.False(replay.Due(25f));
    }

    [Fact]
    public void SlowPeerGetsOneFinalReplayAfterItsMapIsReady() {
        var replay = new MapReplay();
        replay.Joined(1, 0);
        replay.Joined(2, 0);
        replay.Joined(3, 0);
        replay.Ready(3, .2f);
        Assert.False(replay.Due(.2f));
        Assert.True(replay.Due(4));
        replay.Ready(1, 10);
        Assert.True(replay.Due(10));
        replay.Ready(1, 12);
        replay.Left(2);
        replay.Ready(2, 12);
        replay.Ready(3, 12);
        Assert.False(replay.Due(12));
    }

    [Fact]
    public void LeavingCancelsOutstandingMapReplaysIncludingReadyReply() {
        var replay = new MapReplay();
        replay.Joined(1, 0);
        replay.Left(1);
        Assert.False(replay.Due(.5f));
        Assert.False(replay.Due(3));

        replay.Joined(1, 4);
        Assert.True(replay.Due(7));
        replay.Ready(1, 8);
        replay.Left(1);
        Assert.False(replay.Due(8));
    }

    [Fact]
    public void LeavingDoesNotMoveAnotherPeersMapDeadlines() {
        var replay = new MapReplay();
        replay.Joined(1, 0);
        replay.Joined(2, .4f);
        replay.Ready(1, .45f);
        replay.Left(2);
        Assert.True(replay.Due(.5f));
        Assert.True(replay.Due(3));
        Assert.False(replay.Due(3.4f));
    }

    [Fact]
    public void OnlySustainedLatencyAndRecoveryProduceNotices() {
        var watch = new LatencyWatch();
        Assert.Equal(LinkNotice.None, watch.Sample(0, 290));
        Assert.Equal(LinkNotice.None, watch.Sample(.1f, 290));
        Assert.Equal(LinkNotice.None, watch.Sample(1, 290));
        Assert.Equal(LinkNotice.None, watch.Sample(2, 249));
        Assert.Equal(LinkNotice.None, watch.Sample(3, 250));
        Assert.Equal(LinkNotice.None, watch.Sample(4, 268));
        Assert.Equal(LinkNotice.Slow, watch.Sample(5, 300));
        Assert.Equal(LinkNotice.None, watch.Sample(6, 400));
        Assert.Equal(LinkNotice.None, watch.Sample(7, 149));
        Assert.Equal(LinkNotice.None, watch.Sample(8, 0));
        Assert.Equal(LinkNotice.None, watch.Sample(9, 180));
        Assert.Equal(LinkNotice.None, watch.Sample(10, 150));
        Assert.Equal(LinkNotice.None, watch.Sample(11, 120));
        Assert.Equal(LinkNotice.Recovered, watch.Sample(12, 130));
        Assert.Equal(LinkNotice.None, watch.Sample(13, 120));
    }

    [Fact]
    public void LoadAndReconnectDoNotCarryStaleLatencySamples() {
        var watch = new LatencyWatch();
        watch.Sample(1, 270);
        watch.Sample(2, 270);
        Assert.Equal(LinkNotice.None, watch.Sample(40, 270));
        watch.Sample(41, 270);
        watch.Reset();
        Assert.Equal(LinkNotice.None, watch.Sample(42, 270));
        Assert.Equal(LinkNotice.None, watch.Sample(43, 270));
        Assert.Equal(LinkNotice.Slow, watch.Sample(44, 270));
    }
}
