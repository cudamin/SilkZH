using System;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, optimization) Unity-free: whether this player's map icon may show, from the server's settings and the
/// compass. MapManager looks up the map position, a walk over the map's scene names each frame, only when it may.
/// </summary>
internal static class MapIconRule {
    /// <summary>Always shown, or shown only with the compass and the compass equipped (asked only then).</summary>
    public static bool MayShow(bool alwaysShow, bool onlyWithCompass, Func<bool> compassEquipped) =>
        alwaysShow || onlyWithCompass && compassEquipped();

    // Normalised radius on a north-up radar. Keep distant players at the rim and move
    // near-overlapping ones clear of the gold centre mark.
    public static (float X, float Y) RadarPoint(ushort id, float dx, float dy) {
        const float range = 35f;
        const float centre = .23f;
        if (!float.IsFinite(dx) || !float.IsFinite(dy)) return default;
        var distance = (float) System.Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (distance < .5f) {
            var angle = (id % 5) * 2 * System.Math.PI / 5;
            return ((float) System.Math.Cos(angle) * centre, (float) System.Math.Sin(angle) * centre);
        }
        var scale = System.Math.Clamp(distance / range, centre, 1f) / distance;
        return (dx * scale, dy * scale);
    }

    public static string Label(ushort id, string name, bool compact) =>
        $"#{id} {(compact && name.Length > 7 ? name.Substring(0, 6) + "…" : name)}";
}
