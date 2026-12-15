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

    private const float RadarRadius = 66f;

    // Normalised radius on a north-up radar. Keep distant players at the rim and move
    // near-overlapping ones clear of the gold centre mark.
    public static (float X, float Y) RadarPoint(ushort id, float dx, float dy) {
        const float range = 35f;
        const float centre = 19f / RadarRadius;
        if (!float.IsFinite(dx) || !float.IsFinite(dy)) return default;
        var distance = System.Math.Sqrt((double)dx * dx + (double)dy * dy);
        if (distance == 0) {
            var angle = (id % 5) * 2 * System.Math.PI / 5;
            return ((float) System.Math.Cos(angle) * centre, (float) System.Math.Sin(angle) * centre);
        }
        var scale = System.Math.Clamp(distance / range, centre, 1f) / distance;
        return ((float)(dx * scale), (float)(dy * scale));
    }

    // The outer band has room for 18 numbers at 22px spacing. Keep an unblocked
    // bearing exact. If it is already occupied, pick the nearest open position.
    private static readonly (float X, float Y)[] Seats = CreateSeats();

    private static (float X, float Y)[] CreateSeats() {
        var seats = new (float, float)[36];
        var index = 0;
        for (var ring = 1; ring <= 3; ring++) {
            var n = ring * 6;
            for (var i = 0; i < n; i++) {
                var angle = 2 * MathF.PI * i / n;
                seats[index++] = (ring * 22 * MathF.Cos(angle), ring * 22 * MathF.Sin(angle));
            }
        }
        return seats;
    }

    internal static (float X, float Y) PlaceRadar(ushort id, float dx, float dy, List<(float X, float Y)> placed) {
        var (x, y) = RadarPoint(id, dx, dy);
        var point = (X: x * RadarRadius, Y: y * RadarRadius);
        var best = point;
        if (DistanceSquared(point, default) < 18f * 18f || !Available(point, placed)) {
            var score = float.PositiveInfinity;
            foreach (var seat in Seats) {
                // A free seat behind the player would tell them to walk the wrong way.
                if (point != default && point.X * seat.X + point.Y * seat.Y <= 0f) continue;
                var d = DistanceSquared(point, seat);
                if (d >= score || !Available(seat, placed)) continue;
                best = seat;
                score = d;
            }
        }
        placed.Add(best);
        return best;
    }

    private static bool Available((float X, float Y) point, List<(float X, float Y)> placed) {
        foreach (var other in placed) if (DistanceSquared(other, point) < 21f * 21f) return false;
        return true;
    }

    private static float DistanceSquared((float X, float Y) a, (float X, float Y) b) =>
        (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    internal readonly struct LabelBox(float left, float bottom, float width, float height) {
        internal readonly float Left = left, Bottom = bottom, Right = left + width, Top = bottom + height;

        internal bool Overlaps(LabelBox other) => Left < other.Right && Right > other.Left &&
            Bottom < other.Top && Top > other.Bottom;
    }

    // Label widths come from the actual Chinese font. Work in map world units so
    // different icon scales, map zoom and sparse/reused IDs don't produce overlaps.
    internal static (bool Left, float Rise) PlaceLabel(ushort id, float x, float y, float width, float height,
        float gap, List<LabelBox> placed) {
        // A label created before a zoom change can be taller than the current line.
        // Keep the first four choices close to the marker, then step past a full line.
        var rowStep = 1.1f;
        if (height > 0f) {
            foreach (var previous in placed)
                rowStep = MathF.Max(rowStep, (previous.Top - previous.Bottom) / height + .1f);
        }
        for (var row = 0; ; row++) {
            for (var quadrant = 0; quadrant < 4; quadrant++) {
                var left = ((id ^ quadrant) & 1) == 0;
                var rise = ((id ^ quadrant) & 2) == 0 ? 1f : -1f;
                var offset = rise * (.8f + row * rowStep);
                var box = new LabelBox(left ? x - gap - width : x + gap, y + (offset - .5f) * height, width, height);
                var blocked = false;
                foreach (var previous in placed) if (box.Overlaps(previous)) { blocked = true; break; }
                if (blocked && row < placed.Count) continue;
                placed.Add(box);
                return (left, offset);
            }
        }
    }

    public static string Label(ushort id, string name, bool compact) =>
        $"#{id} {(compact && name.Length > 7 ? name.Substring(0, 6) + "…" : name)}";
}
