using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

public class TargetedActionsTests {
    // A Gloomfly's dash (ChaseObjectWisp) and its passed-the-target check aimed at the scene host's hero while its
    // approach (DistanceFly) aimed at the nearest player: next to the friend, it dashed across the room at the host.
    [Theory]
    [InlineData("ChaseObjectWisp")]
    [InlineData("CheckPassedTarget")]
    // a Song Pilgrim Maestro woken by the friend chased the host across Hang_02 (DistanceFlyHorizontal)
    [InlineData("DistanceFlyHorizontal")]
    [InlineData("DistanceWalk")]
    [InlineData("FaceObjectV3")]
    public void Chase_actions_aim_at_the_enemy_s_player(string type) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "action-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray().Where(e => e.GetProperty("type").GetString() == type));
        Assert.True(entry.TryGetProperty("targeted_fsm", out var targeted) && targeted.GetBoolean());
    }
}
