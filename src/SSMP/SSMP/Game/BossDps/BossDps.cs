using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using SSMP.Logging;

namespace SSMP.Game;

// BossRule stays untouched on disk. Its server fight tracker already decides when a fight
// starts and ends, so those two events drive our DPS rounds without a second authority.
internal static class BossDps {
    private static bool _installed;

    internal static void Install() {
        if (_installed) return;
        try {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRule");
            if (assembly == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var tracker = assembly.GetType("BossRule.FightTracker", false);
            var start = tracker?.GetMethod("Start", flags);
            var end = tracker?.GetMethod("End", flags);
            if (start == null || end == null || tracker?.GetProperty("Active") == null ||
                tracker.GetProperty("Scene") == null || end.ReturnType.GetProperty("Kind") == null) {
                Logger.Warn("Boss DPS: no compatible BossRule fight tracker; settlement disabled.");
                return;
            }

            var harmony = new Harmony("silkbound.ssmp.zh.boss-dps");
            // Start and End run inside the same FightRooms lock. Left can suppress the
            // later broadcast when the last fighter departs with no spectators.
            harmony.Patch(end, postfix: new HarmonyMethod(typeof(BossDps), nameof(OnOutcome)));
            harmony.Patch(start, postfix: new HarmonyMethod(typeof(BossDps), nameof(OnFightStart)));
            _installed = true;
            Logger.Info("ZH boss DPS settlement installed");
        } catch (Exception ex) {
            Logger.Warn("Cannot install boss DPS settlement: " + ex.Message);
        }
    }

    private static void OnFightStart(object __instance, string scene, string flag, IEnumerable<ushort> fighters, bool __result) {
        if (!__result) return;
        try {
            // An empty roster returns success but leaves the tracker inactive.
            if (__instance.GetType().GetProperty("Active")?.GetValue(__instance) is not true) return;
            BossDpsServer.NotifyStart(scene, flag, fighters);
        } catch (Exception ex) {
            Logger.Warn("Boss DPS start hook: " + ex.Message);
        }
    }

    private static void OnOutcome(object __instance, object __result) {
        try {
            if (__instance.GetType().GetProperty("Scene")?.GetValue(__instance) is not string scene) return;
            var kind = __result?.GetType().GetProperty("Kind")?.GetValue(__result);
            if (kind == null) return;
            var value = Convert.ToInt32(kind);
            if (value is not (BossDpsRules.Won or BossDpsRules.Wiped)) return;
            BossDpsServer.NotifyOutcome(scene, (byte)value);
        } catch (Exception ex) {
            Logger.Warn("Boss DPS outcome hook: " + ex.Message);
        }
    }
}
