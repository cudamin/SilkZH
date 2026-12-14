namespace SSMP.Game.Client;

/// <summary>
/// (coop) What a client does once connected: the host's own client is left to the host's flow (its game's start is
/// held until the host presses Start), a joiner without full synchronisation picks a save as before, and a joiner with
/// it enters at once once the game has started, else waits in the waiting room.
/// </summary>
internal enum ConnectStep {
    /// <summary>The host's own client: the host's flow (UiManager) holds its game's start.</summary>
    OwnHost,

    /// <summary>No full synchronisation: the player picks a save of their own, as before.</summary>
    PickSave,

    /// <summary>The game has started: enter the save at once (a late join, or a reconnect).</summary>
    EnterNow,

    /// <summary>The game has not started: wait in the waiting room until the host starts it.</summary>
    Wait
}

/// <summary>
/// (coop) The waiting room's rules: the host waits on the multiplayer menu until they press Start, then every connected
/// game enters the save together; a player connecting later enters at once. Unity-free.
/// </summary>
internal static class WaitingRoom {
    /// <summary>What a client does on connecting.</summary>
    /// <param name="ownHost">Whether this is the hosting game's own client (its auto-connect).</param>
    /// <param name="fullSynchronisation">Whether the server shares one save (full synchronisation).</param>
    /// <param name="gameStarted">Whether the host has started the game (ServerInfo).</param>
    public static ConnectStep OnConnect(bool ownHost, bool fullSynchronisation, bool gameStarted) =>
        ownHost ? ConnectStep.OwnHost
        : !fullSynchronisation ? ConnectStep.PickSave
        : gameStarted ? ConnectStep.EnterNow
        : ConnectStep.Wait;

    /// <summary>
    /// Whether a server's game counts as started when the server starts: only a server hosted from inside the game
    /// waits for its host's Start; the console server has no host to press it.
    /// </summary>
    public static bool StartedAtLaunch(bool hostedFromGame) => !hostedFromGame;

    /// <summary>
    /// Whether a player the server dropped (kicked, shut down, timed out) is sent back to the main menu: not while
    /// waiting, as the game is on the menu already, and the game's return to it saves whatever save is in memory into
    /// whatever slot the menu last loaded.
    /// </summary>
    public static bool ReturnsToMenuOnDrop(bool waiting) => !waiting;

    /// <summary>
    /// Whether a player without a save of their own starts a new game, not a copy of the host's: on the host's new game
    /// before its start, so every player plays the opening together. After the start a late joiner gets the host's save.
    /// </summary>
    public static bool StartsNewGame(bool hostNewGame, bool gameStarted) => hostNewGame && !gameStarted;
}
