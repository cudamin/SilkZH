using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TakeoverStatesTests {
    // Coral_02's Pilgrim BellThrower at the takeover (probe_room_cycles, 2026-11-14): its Patrol's walk refused
    [Fact]
    public void Unitys_refused_coroutine_line_is_a_refusal() => Assert.True(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' couldn't be started because the the game object 'Pilgrim BellThrower' is inactive!"));

    [Fact]
    public void Another_error_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "NullReferenceException: Object reference not set to an instance of an object"));

    // a line that only names a coroutine is not Unity's refusal
    [Fact]
    public void A_coroutine_line_that_was_not_refused_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' started"));

    // (Silkbound, 2026-11-24 play) Room_Forge's Dock Flyer, mid-attack when the host left: the takeover replayed its
    // Dormant (renderer off) and it flew on invisible in both games, still hitting
    [Theory]
    [InlineData("Dormant")]
    [InlineData("Opened")]
    public void A_takeover_replays_no_resting_state(string state) => Assert.False(TakeoverStates.ReplaysAtTakeover(state));

    [Theory]
    [InlineData("Init")]
    [InlineData("Initialise")]
    [InlineData("Init Pause")]
    [InlineData("Deparents")]
    public void A_takeover_still_replays_the_start_up(string state) => Assert.True(TakeoverStates.ReplaysAtTakeover(state));

    // (Silkbound, 2026-11-24 play: "a lot of other enemies too") a start-up that hides an enemy until it emerges hid one
    // already out when the host left
    [Theory]
    [InlineData("SetMeshRenderer")]
    [InlineData("SetSpriteRenderer")]
    [InlineData("Tk2dSpriteSetColor")]
    [InlineData("Tk2dSpriteTweenColor")]
    [InlineData("FadeNestedFadeGroup")]
    public void A_takeover_does_not_replay_how_the_enemy_looks(string action) =>
        Assert.False(TakeoverStates.ReplaysActionAtTakeover(action));

    [Theory]
    [InlineData("FindChild")]
    [InlineData("GetOwner")]
    [InlineData("SetGravity2dScale")]
    public void A_takeover_still_replays_the_set_up(string action) => Assert.True(TakeoverStates.ReplaysActionAtTakeover(action));
}
