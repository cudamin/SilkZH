using System.Collections.Generic;

namespace SSMP.Game;

// Values 1–7 are both wire IDs and keyboard shortcuts. Cancel stays local.
internal enum SignalKind : byte { Cancel, Gather, Ready, Follow, Mark, Help, Wait, Danger }

internal static class SignalRules {
    internal const double Cooldown = 2;
    internal const float Lifetime = 8f;
    internal const float Hold = .25f;

    internal static bool Valid(SignalKind kind, string scene, float x, float y) =>
        kind is >= SignalKind.Gather and <= SignalKind.Danger && scene is { Length: > 0 and <= 128 } &&
        x is >= -4096 and <= 4096 && y is >= -4096 and <= 4096;

    internal static string Caption(SignalKind kind) => kind switch {
        SignalKind.Gather => "来集合", SignalKind.Ready => "准备好了", SignalKind.Follow => "跟我来",
        SignalKind.Mark => "看这里", SignalKind.Help => "帮帮我", SignalKind.Wait => "等一下",
        SignalKind.Danger => "当心", _ => "取消"
    };

    // Clockwise from twelve o'clock. Returning to centre keeps the last choice so
    // that releasing the stick and its button in successive frames still works.
    internal static SignalKind Sector(float x, float y, SignalKind previous) {
        if (!float.IsFinite(x) || !float.IsFinite(y) || x * x + y * y < .36f) return previous;
        var angle = System.Math.Atan2(x, y) * 4 / System.Math.PI;
        return (SignalKind)(((int)System.Math.Floor(angle + .5) + 9) % 8);
    }

    internal static bool TracksPlayer(SignalKind kind) => kind is SignalKind.Follow or SignalKind.Help;
}

internal sealed class SignalGesture {
    private float _start;
    private bool _selected;
    internal bool Held { get; private set; }
    internal SignalKind Choice { get; private set; }
    internal bool ShowWheel(float now) => Held && (_selected || now - _start >= SignalRules.Hold);
    internal void Cancel() {
        Held = false;
        _selected = false;
        Choice = SignalKind.Cancel;
    }

    // Require a fresh press after closing a menu, switching scene or regaining focus.
    internal SignalKind Step(float now, bool pressed, bool down, SignalKind? selection, bool stick = false) {
        if (pressed && !Held) {
            _start = now;
            Held = true;
        }
        if (!Held) return SignalKind.Cancel;
        // A tilted stick is also used for looking around. Only sample it while the wheel is
        // open and R3 is held. On release, commit the last visible choice before spring-back.
        // A number key is a deliberate selection even on the frame that G is released.
        if (selection.HasValue && (!stick || down && ShowWheel(now))) {
            _selected = true;
            Choice = selection.Value;
        }
        if (down) return SignalKind.Cancel;
        var result = ShowWheel(now) ? Choice : SignalKind.Mark;
        Cancel();
        return result;
    }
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
