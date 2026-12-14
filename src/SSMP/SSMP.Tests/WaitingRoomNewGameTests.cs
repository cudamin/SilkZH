using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class WaitingRoomNewGameTests {
    // the host starts a new game from the waiting room: every waiting game starts one too (all play the opening)
    [Fact]
    public void Before_the_start_a_new_game_starts_for_everyone() =>
        Assert.True(WaitingRoom.StartsNewGame(hostNewGame: true, gameStarted: false));

    // a late joiner on a new game gets the host's save (the opening is over)
    [Fact]
    public void After_the_start_a_new_game_is_not_started_again() =>
        Assert.False(WaitingRoom.StartsNewGame(hostNewGame: true, gameStarted: true));

    [Fact]
    public void A_continued_save_never_starts_a_new_game() {
        Assert.False(WaitingRoom.StartsNewGame(hostNewGame: false, gameStarted: false));
        Assert.False(WaitingRoom.StartsNewGame(hostNewGame: false, gameStarted: true));
    }
}
