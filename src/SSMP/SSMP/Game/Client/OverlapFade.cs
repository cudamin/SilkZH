using System;

namespace SSMP.Game.Client;

/// <summary>Per-figure alpha multiplier. Preserve any independent tint or fade applied by the game.</summary>
internal struct OverlapFade {
    private float _original, _applied, _amount;

    internal static float Target(float x, float y, float width, float height) {
        if (width <= 0f || height <= 0f) return 1f;
        var distance = MathF.Max(MathF.Abs(x) / width, MathF.Abs(y) / height);
        if (!float.IsFinite(distance) || distance >= 1f) return 1f;
        var t = MathF.Max(0f, (distance - .28f) / .72f);
        return .24f + .76f * t * t * (3f - 2f * t);
    }

    internal float Step(float current, float target, float seconds) {
        var goal = 1f - target;
        if (_amount == 0f || MathF.Abs(current - _applied) > .0001f) _original = current;
        _amount = goal > _amount ? MathF.Min(goal, _amount + seconds * 10f) : MathF.Max(goal, _amount - seconds * 6f);
        return _applied = _original * (1f - _amount);
    }
}
