using System;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (Sea of Sorrow) Unity refuses a parent change under an object while it is being deactivated ("Cannot set the parent
/// of the GameObject 'Start Pos Marker' while activating or deactivating the parent GameObject 'Bay Pirate Cannon'"):
/// the mod hides a room's original enemy before its FSM has started, the disable event starts it, and its Init's
/// SetParent (GamePatcher.OnSetParentEnter) is queued here and run once the object is hidden. Only the mod's own
/// hiding defers: the game's own deactivations run as before.
/// </summary>
internal static class DeferredParentResets {
    private static readonly DeferredParentResetQueue Queue = new();

    /// <summary>Whether the mod is hiding an object right now (GamePatcher's SetParent hook queues then).</summary>
    public static bool IsDeferring => Queue.IsDeferring;

    /// <summary>Sets an entity object's activity; a deactivation's parent changes run after it.</summary>
    public static void SetActive(GameObject gameObject, bool active) {
        if (active) {
            gameObject.SetActive(true);
            return;
        }

        using (Queue.DeferOnDisable()) {
            gameObject.SetActive(false);
        }

        Queue.Flush(ex => Logger.Warn($"Deferred parent reset failed: {ex.Message}"));
    }

    /// <summary>Queues a parent change that runs after the hiding, if canRun still holds then.</summary>
    public static void Enqueue(Func<bool> canRun, System.Action run) => Queue.Enqueue(canRun, run);

    /// <summary>Clears all queued callbacks on hook deregistration.</summary>
    public static void Clear() => Queue.Clear();
}
