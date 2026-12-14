using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// Which register events (SendEventToRegister) an enemy's copy replays, Unity-free so SSMP.Tests compiles it. A boss
/// sets off its arena's stage objects with them (FSMs on room objects that are no SSMP entities, so they run in every
/// game and only got the event in the scene host's). Act 1's were listed one by one (<see cref="Proven"/>, sent to every
/// listener as before); (Silkbound 0.3.27) every other one now reaches the room's own listeners too, as Grand Mother
/// Silk's SPIKE INTRO (her first spike floors) and SILK STAGGERED (her background breaking, the boulders) never did in
/// the other players' games. Events about the local hero (HERO DAMAGED, the parry prompts) or that summon enemies stay
/// the scene host's.
/// </summary>
internal static class RegisterEventRules {
    /// <summary>
    /// The events proven one by one (2026-10-27): the Savage Beastfly's thumps, Moss Mother's trap cocoons, Sister
    /// Splinter's spikes, the Widow's bells, the Bell Beast's falling bells, the Last Judge's gate pilgrims, a camera or
    /// music change, a defeated arena's end.
    /// </summary>
    public static readonly IReadOnlyCollection<string> Proven = new HashSet<string> {
        "THUMP", "CHAPEL MUSIC STOP", "BEAST DEFEATED", "COCOON DESTROY", "SPIKE SPREE", "SPIKE CLEANUP",
        "SPINNER MID DEATH", "KILL PILGRIMS", "FINAL PHASE", "BOSS DEATH", "TENSION STOP", "LEAVE"
    };

    private static readonly string[] Denied = { "HERO", "PARRY", "SUMMON", "SPAWN" };

    /// <summary>Whether a copy replays this register event at all.</summary>
    public static bool Replays(string name) =>
        !string.IsNullOrEmpty(name) &&
        (Proven.Contains(name) || !Denied.Any(d => name.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0));

    /// <summary>Whether it goes to every listener as before (a proven one), not only the room's own stage objects.</summary>
    public static bool ToEveryListener(string name) => Proven.Contains(name);
}
