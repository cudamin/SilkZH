using System;
using System.Collections.Generic;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, optimization) Unity-free: whether this player's map icon may show, from the server's settings and the
/// compass. MapManager looks up the map position, a walk over the map's scene names each frame, only when it may.
/// </summary>
internal static class MapIconRule {
    /// <summary>Always shown, or shown only with the compass and the compass equipped (asked only then).</summary>
    public static bool MayShow(bool alwaysShow, bool onlyWithCompass, Func<bool> compassEquipped) =>
        alwaysShow || onlyWithCompass && compassEquipped();

    // The native map uses this exact pair when it cannot locate a room. The origin is valid.
    internal static bool ValidPosition(float x, float y) =>
        float.IsFinite(x) && float.IsFinite(y) && (x != -1000f || y != -1000f);

    internal readonly struct LabelBox(float left, float bottom, float width, float height) {
        internal readonly float Left = left, Bottom = bottom, Right = left + width, Top = bottom + height;

        internal bool Overlaps(LabelBox other) => Left < other.Right && Right > other.Left &&
            Bottom < other.Top && Top > other.Bottom;
    }

    // The caller reserves all head icons before placing names. Both use map world units.
    internal static float PlaceLabel(float centerX, float minBottom, float width, float height,
        float gap, List<LabelBox> placed) {
        var left = centerX - width * .5f;
        var box = new LabelBox(left, minBottom, width, height);
        gap = MathF.Max(0f, gap);
        // Each upward step clears at least one obstacle permanently, even with mixed zoom levels.
        for (var pass = 0; pass < placed.Count; pass++) {
            var bottom = box.Bottom;
            foreach (var other in placed) {
                if (box.Overlaps(other)) bottom = MathF.Max(bottom, other.Top + gap);
            }
            if (bottom == box.Bottom) break;
            box = new LabelBox(left, bottom, width, height);
        }
        placed.Add(box);
        return box.Bottom;
    }
}
