using SSMP.Game.Server;
using Xunit;

namespace SSMP.Tests;

public class EntityRunnersTests {
    [Theory]
    [InlineData((ushort) 1, null, (ushort) 1, (ushort) 2, true, true)] // the scene host hands to the friend
    [InlineData((ushort) 2, null, (ushort) 1, (ushort) 3, true, false)] // only the current runner may ask
    [InlineData((ushort) 1, null, (ushort) 1, (ushort) 2, false, false)] // the new runner must be in the room
    [InlineData((ushort) 2, (ushort) 2, (ushort) 1, EntityRunners.SceneHost, false, true)] // the friend hands back
    [InlineData((ushort) 1, (ushort) 2, (ushort) 1, EntityRunners.SceneHost, false, false)] // the host can't take it by asking
    public void Accepts_only_the_current_runner(ushort sender, ushort? runner, ushort sceneHost, ushort requested,
        bool inScene, bool accepted) =>
        Assert.Equal(accepted, EntityRunners.Accepts(sender, runner, sceneHost, requested, inScene));

    [Theory]
    [InlineData((ushort) 2, null, 0u, (ushort) 1, true)] // never handed: relayed as before
    [InlineData((ushort) 2, null, 3u, (ushort) 1, false)] // handed back: the friend's late packet is dropped
    [InlineData((ushort) 1, (ushort) 2, 3u, (ushort) 1, false)] // handed to the friend: the host's late packet is dropped
    [InlineData((ushort) 2, (ushort) 2, 3u, (ushort) 1, true)]
    public void Relays_only_from_the_runner_once_handed(ushort sender, ushort? runner, uint epoch, ushort sceneHost,
        bool relays) =>
        Assert.Equal(relays, EntityRunners.RelaysFrom(sender, runner, epoch, sceneHost));

    [Theory]
    [InlineData((ushort) 1, null, EntityRunners.HostRuns)]
    [InlineData((ushort) 2, (ushort) 2, EntityRunners.YouRun)]
    [InlineData((ushort) 1, (ushort) 2, EntityRunners.OtherRuns)]
    public void Tells_each_game_who_runs_it(ushort recipient, ushort? runner, byte kind) =>
        Assert.Equal(kind, EntityRunners.KindFor(recipient, runner));

    // the runner who becomes scene host (the host left) keeps it: a reset would make it follow, then take it back
    [Theory]
    [InlineData((ushort) 2, (ushort) 2, true)]
    [InlineData((ushort) 1, (ushort) 2, false)]
    [InlineData((ushort) 3, null, false)]
    public void Resets_only_when_the_runner_leaves(ushort leaver, ushort? runner, bool resets) =>
        Assert.Equal(resets, EntityRunners.ResetsOnLeave(leaver, runner));
}
