using System;
using System.Collections;

namespace SSMP.Game.Ladders;

internal static class LadderRules {
    // The stock landing delay is 0.7 game seconds. Give a party about three seconds in total.
    internal const double ExtraSeconds = 2.3;

    // Under_13 also has a TrapBridgeExtend, but its lever unlock is saved. Opt in by
    // scene and object as well as component, never by a partial match on an object's name.
    internal static bool TimedPassage(string scene, string name, bool extending, bool persistent) =>
        !persistent && (extending
            ? scene == "Dock_02" && name == "Innerworks Trap Bridge Large Long"
            : (scene == "Library_07" || scene == "Song_04") && name == "innerworks_trap_bridge");

    // OpenBehaviour yields timed delays and animation coroutines before/after opening.
    // Only its insideTracker countdown yields null. Pause once when the passage clears,
    // handing control back immediately if the hero re-enters so the native timer resets.
    internal static IEnumerator HoldPassage(IEnumerator opening, Func<bool> empty, Func<bool> inCompany,
        Func<double> clock) {
        using var cleanup = opening as IDisposable;
        var extended = false;
        while (opening.MoveNext()) {
            var current = opening.Current;
            if (!extended && current == null && empty() && inCompany()) {
                extended = true;
                var until = clock() + 3;
                while (clock() < until && empty() && inCompany()) yield return null;
                // The hold already yielded the native null. On reentry the original
                // occupancy check must see this frame, even if the next one is empty.
                if (!empty()) continue;
            }
            yield return current;
        }
    }

    // Preserve the original landing feedback, drop, animation, recovery wait and reset. Only
    // pause between the first timed yield and its continuation. Never restart the grace period.
    internal static IEnumerator Extend<TDelay>(IEnumerator flip, Func<bool> inCompany, Func<double> clock) {
        using var cleanup = flip as IDisposable;
        if (!flip.MoveNext()) yield break;
        var landing = flip.Current;
        yield return landing;

        if (landing is TDelay) {
            var until = clock() + ExtraSeconds;
            while (clock() < until && inCompany()) yield return null;
        }

        while (flip.MoveNext()) yield return flip.Current;
    }
}
