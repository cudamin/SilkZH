using System;
using System.Linq;
using HarmonyLib;
using SSMP.Api.Client;
using SSMP.Game.Settings;
using SSMP.Logging;

namespace SSMP.Game.Scaling;

// BossRule scales health and phase thresholds together at the start of a fight.
// Change that single input, leaving SSMP's existing entity synchronization intact.
internal static class DynamicScaling {
    private static IClientManager? _client;
    private static bool _installed;

    internal static void Setup(IClientManager client) {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        if (_installed) return;
        try {
            var boss = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(assembly => assembly.GetName().Name == "BossRule");
            var type = boss?.GetType("BossRule.BossScaling", throwOnError: false);
            var method = type == null ? null : AccessTools.Method(type, "Multiplier",
                new[] { typeof(int), typeof(int), typeof(int) });
            if (method == null || !method.IsStatic || method.ReturnType != typeof(float)) {
                Logger.Warn("Dynamic scaling: no compatible BossRule multiplier; keeping default boss health.");
                return;
            }

            new Harmony("silkbound.ssmp.zh.dynamic-scaling").Patch(
                method,
                prefix: new HarmonyMethod(typeof(DynamicScaling), nameof(ScaleBossMultiplier))
            );
            _installed = true;
            Logger.Info("ZH optional boss scaling installed");
        } catch (Exception ex) {
            Logger.Warn("Cannot install dynamic participant scaling: " + ex.Message);
        }
    }

    // StartGate.Started supplies the scene host's count of players inside the
    // arena (__0), not the lobby roster. __2 is the requested fixed percentage.
    private static bool ScaleBossMultiplier(int __0, int __2, ref float __result) {
        if (_client is not { ServerSettings: ServerSettings settings } client ||
            DynamicScalingRules.BossMultiplier(settings.DynamicDifficulty, client.IsSceneHost, __2, __0)
                is not { } multiplier) return true;
        __result = multiplier;
        return false;
    }
}
