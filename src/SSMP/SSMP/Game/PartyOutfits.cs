using System.Collections.Generic;

namespace SSMP.Game;

/// <summary>The five built-in outfits retain their network IDs across art revisions.</summary>
internal static class PartyOutfits {
    public const byte First = 248;
    public const int Count = 5;

    public static bool Contains(byte id) => id >= First && id < First + Count;

    public static string Name(byte id) => id switch {
        248 => "霜冠",
        249 => "绯印",
        250 => "青藤",
        251 => "流焰",
        252 => "星月",
        _ => ""
    };

    // The accepted roster is the only source of ownership. Leave, timeout and server stop
    // already remove entries. Rotate the first choice so even small rooms see all five designs.
    public static byte? Allocate(IEnumerable<byte> otherPlayers, byte? previous, ulong runId) {
        var used = new HashSet<byte>(otherPlayers);
        if (previous is { } old && Contains(old) && !used.Contains(old)) return old;
        var start = (int) (runId % Count);
        for (var i = 0; i < Count; i++) {
            var id = (byte) (First + (start + i) % Count);
            if (!used.Contains(id)) return id;
        }
        return null;
    }
}
