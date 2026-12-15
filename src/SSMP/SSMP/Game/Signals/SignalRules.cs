using System.Collections.Generic;

namespace SSMP.Game;

// Keep the original wire IDs for peers that still send signals.
internal enum SignalKind : byte { Cancel, Gather, Ready, Follow, Mark, Help, Wait, Danger }

internal static class SignalRules {
    internal const double Cooldown = 2;

    internal static bool Valid(SignalKind kind, string scene, float x, float y) =>
        kind is >= SignalKind.Gather and <= SignalKind.Danger && scene is { Length: > 0 and <= 128 } &&
        x is >= -4096 and <= 4096 && y is >= -4096 and <= 4096;
}

// Used on the server. Separate sender clocks and sequence numbers keep a delayed
// retry from displacing a newer request, even after the rate limit expires.
internal sealed class SignalRate {
    private readonly Dictionary<ushort, (double Time, uint Number)> _last = new();

    internal bool Accept(ushort source, uint number, double now) {
        if (number == 0 || _last.TryGetValue(source, out var last) &&
            (number <= last.Number || now - last.Time < SignalRules.Cooldown)) return false;
        _last[source] = (now, number);
        return true;
    }

    internal void Leave(ushort id) => _last.Remove(id);
    internal void Clear() => _last.Clear();
}
