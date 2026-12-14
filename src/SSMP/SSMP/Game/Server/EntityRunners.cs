namespace SSMP.Game.Server;

/// <summary>
/// (Silkbound) Who runs an enemy: the scene host by default, or a player its game was handed to (a grab enemy goes to
/// the player it picks, so the game's own grab takes them: docs/superpowers/specs/2026-12-04-grab-handover-design.md).
/// The server decides; a runner of null means the scene host.
/// </summary>
internal static class EntityRunners {
    /// <summary>A request for "the scene host" (a hand-back).</summary>
    public const ushort SceneHost = ushort.MaxValue;

    /// <summary>What a game is told: the scene host runs it, this game does, or another player's.</summary>
    public const byte HostRuns = 0, YouRun = 1, OtherRuns = 2;

    /// <summary>
    /// A request is taken only from the game that runs the entity now: for a player in the room (not the runner
    /// already), or for the scene host when a player runs it.
    /// </summary>
    public static bool Accepts(ushort sender, ushort? runner, ushort sceneHost, ushort requested, bool requestedInScene) =>
        sender == (runner ?? sceneHost) &&
        (requested == SceneHost ? runner != null : requestedInScene && requested != (runner ?? sceneHost));

    /// <summary>
    /// Whether an update that only the runner may send (position, look, state) is passed on: as before for an entity
    /// never handed (epoch 0), else only from its runner, so a late packet of the one before is dropped.
    /// </summary>
    public static bool RelaysFrom(ushort sender, ushort? runner, uint epoch, ushort sceneHost) =>
        epoch == 0 || sender == (runner ?? sceneHost);

    /// <summary>What the recipient's game is told about who runs the entity.</summary>
    public static byte KindFor(ushort recipient, ushort? runner) =>
        runner == null ? HostRuns : runner == recipient ? YouRun : OtherRuns;

    /// <summary>
    /// Whether the entity goes back to "the scene host" when a player leaves the room: only when its runner left. A
    /// runner who becomes the scene host keeps it (a reset would make its game follow it, then take it back).
    /// </summary>
    public static bool ResetsOnLeave(ushort leaver, ushort? runner) => runner == leaver;
}
