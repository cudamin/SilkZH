using System;
using System.Collections;
using HarmonyLib;
using SSMP.Game.Client;
using SSMP.Game.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Ladders;

// Only extend local, self-resetting steps and the identified timed crossings.
// Preserve all native activation, occupancy checks, side effects and reset logic.
internal static class LadderKeeper {
    private static ClientManager? _client;

    internal static void Install(ClientManager client) {
        if (_client != null) return;
        _client = client;
        var patcher = new Harmony("silkbound.ssmp.zh.ladders");
        if (AccessTools.DeclaredField(typeof(TrapBridge), "insideTracker")?.FieldType == typeof(TrackTriggerObjects))
            Patch(patcher, typeof(TrapBridge), "OpenBehaviour", nameof(OnOpening));
        Patch(patcher, typeof(DropPlatform), "Flip", nameof(AfterLanding));
    }

    private static void Patch(Harmony patcher, Type type, string target, string postfix) {
        try {
            var method = AccessTools.DeclaredMethod(type, target, Type.EmptyTypes);
            if (method == null || method.ReturnType != typeof(IEnumerator) || method.IsStatic) {
                Logger.Warn($"Cannot extend temporary steps: incompatible {type.Name}.{target}");
                return;
            }
            patcher.Patch(method, postfix: new HarmonyMethod(typeof(LadderKeeper), postfix));
        } catch (Exception ex) {
            Logger.Warn($"Cannot extend {type.Name}.{target}: {ex.Message}");
        }
    }

    private static void OnOpening(TrapBridge __instance, TrackTriggerObjects ___insideTracker, ref IEnumerator __result) {
        if (__result == null || !___insideTracker || !InCompany(__instance) ||
            __instance is not (TrapBridgeExtend or TrapBridgeFlip)) return;
        var go = __instance.gameObject;
        if (!LadderRules.TimedPassage(go.scene.name, go.name, __instance is TrapBridgeExtend,
                go.GetComponent<PersistentBoolItem>() != null)) return;
        __result = LadderRules.HoldPassage(__result, () => ___insideTracker && !___insideTracker.IsInside,
            () => InCompany(__instance), static () => Time.timeAsDouble);
    }

    private static void AfterLanding(DropPlatform __instance, ref IEnumerator __result) {
        if (__result == null || !InCompany(__instance)) return;
        __result = LadderRules.Extend<WaitForSeconds>(__result, () => InCompany(__instance),
            static () => Time.timeAsDouble);
    }

    // Runs on Unity's coroutine thread. Nothing is retained per room or per platform.
    private static bool InCompany(MonoBehaviour step) {
        if (_client is not { InParty: true, ServerSettings: ServerSettings { KeepLadders: true } } client ||
            !step || !step.isActiveAndEnabled || step.gameObject.scene != SceneManager.GetActiveScene() ||
            !client.RoomConfirmed) return false;

        foreach (var peer in client.Players) {
            if (peer.IsInLocalScene) return true;
        }
        return false;
    }
}
