using System;

namespace SSMP.Game.Client;

/// <summary>Local presentation rules, independent of the remote player's gameplay state.</summary>
internal static class PartyVisuals {
    internal static float BodyAlpha(byte mode, float x, float y, float width, float height) {
        if (mode == 2) return 1f;
        if (mode != 0) return OverlapFade.Target(x, y, width, height);
        if (!(width > 0 && height > 0) || !float.IsFinite(width) || !float.IsFinite(height)) return 1f;

        // Distances are relative to the combined collider extents, so that 1 is the
        // edge of a touching pair. Keep the existing tint multiplier at full overlap.
        var distance = MathF.Max(MathF.Abs(x) / width, MathF.Abs(y) / height);
        if (!float.IsFinite(distance) || distance >= 2.75f) return 1f;
        if (distance <= 1f) return .24f + .41f * Smooth(distance);
        return .65f + .35f * Smooth((distance - 1f) / 1.75f);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    internal static bool HideDecoration(byte mode, bool particle, bool trail) => mode switch {
        0 => particle,
        2 => particle || trail,
        _ => false
    };
}
