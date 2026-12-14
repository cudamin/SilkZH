using System.Collections.Generic;
using System.Linq;

namespace SSMP;

/// <summary>The host's build determines the size of the room, including the host.</summary>
public static class CoopLimit {
    /// <summary>Maximum number of players in one game.</summary>
#if SILK_FIVE
    public const int Total = 5;
#else
    public const int Total = 4;
#endif

    // Include waiting players and accepted connections still receiving their save. A rejoining
    // player keeps their seat. Only an in-game host needs a seat before their own client arrives.
    internal static bool CanJoin(IReadOnlyCollection<string> occupants, string? host, string joining) {
        var used = occupants.Count;
        if (occupants.Contains(joining)) used--;
        if (host != null && joining != host && !occupants.Contains(host)) used++;
        return used < Total;
    }
}
