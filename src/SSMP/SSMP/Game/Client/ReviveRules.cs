namespace SSMP.Game.Client;

/// <summary>
/// (coop) Choices around BossRule's Rebind rescue that need no Unity: how far a Bind frees a downed friend, how the
/// reach glow scales with it, whether a down goes onto the ground below an airborne hero, and when a Freed message
/// restores this game's own hero.
/// </summary>
internal static class ReviveRules {
    /// <summary>BossRule 0.3.40's built-in Bind-to-cocoon radius, used by its baked glow sprite.</summary>
    public const float VanillaReach = 2.5f;

    /// <summary>The wider Bind-to-cocoon radius. Standing next to a cocoon on uneven boss-arena ground should suffice.</summary>
    public const float Reach = 4.5f;

    /// <summary>The farthest a cocoon may drop to reach the floor under an airborne down (boss arenas are far shorter).</summary>
    public const float MaxGroundDrop = 50f;

    /// <summary>Whether a Bind started this far from a downed friend's Hornet frees them.</summary>
    public static bool AtCocoon(float dx, float dy) => dx * dx + dy * dy <= Reach * Reach;

    /// <summary>Scale of BossRule's reach glow sprite relative to the radius its sprite was baked for.</summary>
    public static float GlowScale => Reach / VanillaReach;

    /// <summary>
    /// Whether a down takes the floor below the hero instead of staying where the lethal hit landed. Hazard downs
    /// keep BossRule's own safe-ground lookup; grounded downs are already on a floor.
    /// </summary>
    public static bool GroundsDown(bool hazardHit, bool onGround) => !hazardHit && !onGround;

    /// <summary>Whether a floor found below the hero is close enough to become the down and cocoon position.</summary>
    public static bool UsableGroundDrop(float drop, float limit) => drop > 0.01f && drop <= limit;

    /// <summary>
    /// Whether an incoming Rebind message frees this game's own downed hero and therefore restores its held state.
    /// </summary>
    public static bool RestoresOnFreed(bool yours, byte kind, byte freedKind, bool down) => yours && kind == freedKind && down;
}
