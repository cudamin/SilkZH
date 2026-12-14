using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class WaitingRoomTests {
    // the host's own client: its game's start is held by the host's flow (UiManager), not decided on connect
    [Fact]
    public void The_hosts_own_client_is_left_to_the_host_flow() {
        Assert.Equal(ConnectStep.OwnHost, WaitingRoom.OnConnect(true, true, false));
        Assert.Equal(ConnectStep.OwnHost, WaitingRoom.OnConnect(true, true, true));
    }

    // each player on their own save: unchanged, the joiner picks a save
    [Fact]
    public void Without_full_synchronisation_a_joiner_picks_a_save_as_before() {
        Assert.Equal(ConnectStep.PickSave, WaitingRoom.OnConnect(false, false, false));
        Assert.Equal(ConnectStep.PickSave, WaitingRoom.OnConnect(false, false, true));
    }

    [Fact]
    public void Before_the_start_a_joiner_waits() =>
        Assert.Equal(ConnectStep.Wait, WaitingRoom.OnConnect(false, true, false));

    // a late join, or a reconnect after a drop mid-session, never waits for a start that already came
    [Fact]
    public void After_the_start_a_joiner_enters_at_once() =>
        Assert.Equal(ConnectStep.EnterNow, WaitingRoom.OnConnect(false, true, true));

    // a player dropped by the server while waiting is on the menu already: no return to it, whose save would write
    // whatever save is in memory into whatever slot the menu last loaded (the Game Pass copy's real saves)
    [Fact]
    public void A_player_dropped_in_the_waiting_room_does_not_return_to_the_menu() {
        Assert.False(WaitingRoom.ReturnsToMenuOnDrop(waiting: true));
        Assert.True(WaitingRoom.ReturnsToMenuOnDrop(waiting: false));
    }

    // the console server has no host to press Start: its game is on from launch
    [Fact]
    public void A_server_not_hosted_from_the_game_starts_started() {
        Assert.True(WaitingRoom.StartedAtLaunch(false));
        Assert.False(WaitingRoom.StartedAtLaunch(true));
    }
}
