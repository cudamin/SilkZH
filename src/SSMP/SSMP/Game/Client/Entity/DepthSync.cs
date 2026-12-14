namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop) When the game that runs an entity sends its depth (z): when it moved back or forward, and once a second
/// besides, as the update is unreliable and a lost one would leave the copies at the old depth while it stands still.
/// </summary>
internal static class DepthSync {
    /// <summary>The smallest change of depth sent at once.</summary>
    private const float Step = 0.0005f;

    /// <summary>The longest a sent depth goes without being sent again.</summary>
    private const float RefreshS = 1f;

    /// <param name="depth">Its depth now.</param>
    /// <param name="sent">The depth last sent; NaN when none was.</param>
    /// <param name="now">The time now.</param>
    /// <param name="sentAt">When it was last sent.</param>
    public static bool Due(float depth, float sent, float now, float sentAt) =>
        float.IsNaN(sent) || System.Math.Abs(depth - sent) >= Step || now - sentAt >= RefreshS;
}
