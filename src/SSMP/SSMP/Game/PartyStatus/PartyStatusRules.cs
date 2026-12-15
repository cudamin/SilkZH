namespace SSMP.Game;

// The high byte is a wire value. This is display data only, never a source of healing or revival.
internal enum PartyActivity : byte {
    Ready = 0, Loading = 1, Paused = 2, Busy = 3, Down = 4, Respawning = 5, Watching = 6, Binding = 7
}

internal static class PartyStatusRules {
    internal const float Heartbeat = 2f;
    internal const int ReportsPerSecond = 20;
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
    internal static PartyActivity Activity(uint value) => (PartyActivity)(value >> 24);

    internal static bool Valid(uint value) => value == Loading ||
        (Activity(value) is not PartyActivity.Loading and <= PartyActivity.Binding &&
         Maximum(value) != 0 && Health(value) <= Maximum(value) &&
         (Activity(value) is not (PartyActivity.Down or PartyActivity.Respawning) || Health(value) == 0));

    // Snapshots can overtake one another, and the counter can wrap on a long session.
    internal static bool Newer(ushort incoming, ushort previous) => unchecked((ushort)(incoming - previous)) is > 0 and < 32768;
}
