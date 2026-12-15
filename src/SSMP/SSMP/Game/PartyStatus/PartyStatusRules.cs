using System.Collections.Generic;

namespace SSMP.Game;

// The high byte is a wire value. This is display data only, never a source of healing or revival.
internal enum PartyActivity : byte {
    Ready = 0, Loading = 1, Paused = 2, Busy = 3, Down = 4, Respawning = 5, Watching = 6, Binding = 7
}

internal static class PartyStatusRules {
    internal const float Heartbeat = 2f;
    internal const float StaleAfter = 6f;
    internal const int ReportsPerSecond = 20;
    // Only after this long can the host have issued half the 16-bit space to other peers.
    internal const float SerialHorizon = 32768f / (ReportsPerSecond * CoopLimit.Total);
    internal const uint Loading = (uint)PartyActivity.Loading << 24;

    // The ordinary masks and temporary blue masks have different lifetimes and caps.
    internal static uint Pack(int health, int maximum, int blue, PartyActivity activity) {
        if (activity == PartyActivity.Loading || maximum <= 0) return Loading;
        var cap = System.Math.Min(maximum, byte.MaxValue);
        var current = activity is PartyActivity.Down or PartyActivity.Respawning ? 0 : System.Math.Clamp(health, 0, cap);
        return (uint)current | (uint)cap << 8 | (uint)System.Math.Clamp(blue, 0, byte.MaxValue) << 16 | (uint)activity << 24;
    }

    internal static byte Health(uint value) => (byte)value;
    internal static byte Maximum(uint value) => (byte)(value >> 8);
    internal static byte Blue(uint value) => (byte)(value >> 16);
    internal static PartyActivity Activity(uint value) => (PartyActivity)(value >> 24);

    internal static bool Valid(uint value) => value == Loading ||
        (Activity(value) is not PartyActivity.Loading and <= PartyActivity.Binding &&
         Maximum(value) != 0 && Health(value) <= Maximum(value) &&
         (Activity(value) is not (PartyActivity.Down or PartyActivity.Respawning) || Health(value) == 0));

    // Snapshots can overtake one another, and the counter can wrap on a long session.
    internal static bool Newer(ushort incoming, ushort previous) => unchecked((ushort)(incoming - previous)) is > 0 and < 32768;

    internal static bool Compact(byte mode, bool fighting, float now, float lastAttack) =>
        mode == 0 && (fighting || now - lastAttack < 3f);

    internal static string Name(string name) => name.Length <= 7 ? name : name.Substring(0, 6) + "…";

    internal static string Masks(uint value) => Maximum(value) == 0 ? "—" : Blue(value) == 0
        ? $"{Health(value)}/{Maximum(value)}" : $"{Health(value)}/{Maximum(value)} +{Blue(value)}";

    // Only a confirmed cocoon in our own scene can give a Bind prompt. In particular, neither
    // zero health nor being untargetable proves that someone can be rescued.
    internal static string Caption(PartyActivity? activity, bool here, bool downHere, bool inReach, bool binding) {
        if (here && downHere) return !inReach ? "待救援" : binding ? "缚丝中" : "缚丝救援";
        return activity switch {
            null => "同步中",
            PartyActivity.Loading => "换房中",
            PartyActivity.Paused => "暂停",
            PartyActivity.Busy => "忙碌",
            PartyActivity.Down => here ? "倒地" : "异地倒地",
            PartyActivity.Respawning => "重生中",
            PartyActivity.Watching => "观战",
            PartyActivity.Binding => "缚丝中",
            _ => here ? "同房" : "异地"
        };
    }
}

// A delayed heartbeat for a room we left cannot replace a newer transition, even after timeout.
internal sealed class PartySnapshots {
    private readonly Dictionary<ushort, (uint Value, ushort Sequence, float At)> _reports = new();
    private readonly Queue<(ushort Id, ushort Sequence, float At)> _departures = new();

    internal void Receive(ushort id, uint value, ushort sequence, float now) {
        if (!PartyStatusRules.Valid(value)) return;
        if (_reports.TryGetValue(id, out var old)) {
            if (now - old.At < PartyStatusRules.SerialHorizon && !PartyStatusRules.Newer(sequence, old.Sequence)) return;
        } else {
            // Discard a retransmitted pre-departure snapshot before a reused ID's first heartbeat.
            // Only retain serials for the last party, never its names, masks or activity.
            foreach (var left in _departures) {
                if (left.Id == id && now - left.At <= PartyStatusRules.StaleAfter &&
                    !PartyStatusRules.Newer(sequence, left.Sequence)) return;
            }
        }
        _reports[id] = (value, sequence, now);
    }

    internal uint Current(ushort id, float now) =>
        _reports.TryGetValue(id, out var report) && now - report.At <= PartyStatusRules.StaleAfter ? report.Value : 0;

    internal void Forget(ushort id) {
        if (!_reports.Remove(id, out var old)) return;
        if (_departures.Count == CoopLimit.Total) _departures.Dequeue();
        _departures.Enqueue((id, old.Sequence, old.At));
    }

    internal void Clear() {
        _reports.Clear();
        _departures.Clear();
    }
}
