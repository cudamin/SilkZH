using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TMProOld;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Ui;

// Optional companion. Only substitute display literals in these exact methods, leaving
// the companion assembly, network tags and dialogue keys unchanged on disk.
internal static class BossTextZh {
    internal static void Install() {
        var boss = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRule");
        if (boss == null) return;
        var patch = new Harmony("silkbound.ssmp.zh.text");
        var count = 0;
        foreach (var key in new[] {
            "WaitRule.Message", "RebindLook.Show", "RebindLook.HintFor", "DialogueShare.FoundLine",
            "DialogueShare.QuestLine", "DialogueShare.CarrierLine", "DialogueShare.CarriedBy",
            "Marks.Received", "SharedReports.AnnounceComplete"
        }) {
            try {
                var parts = key.Split('.');
                var target = AccessTools.Method(boss.GetType("BossRule." + parts[0]), parts[1]);
                if (target == null) continue;
                patch.Patch(target, transpiler: new HarmonyMethod(typeof(BossTextZh), nameof(Translate)),
                    postfix: key == "RebindLook.HintFor" ? new HarmonyMethod(typeof(BossTextZh), nameof(FontForHint)) : null);
                count++;
            } catch (Exception e) {
                Logger.Warn($"Skipped translation for {key}: {e.Message}");
            }
        }
        Logger.Info($"Silkbound ZH BossRule labels: {count}/9");
    }

    private static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions, MethodBase original) {
        foreach (var code in instructions) {
            if (code.opcode == OpCodes.Ldstr && code.operand is string s) {
                code.operand = (original.Name, s) switch {
                    ("Message", "Waiting for {0} ({1} of {2} in the arena)") => "正在等待 {0}（已到场 {1}/{2} 人）",
                    ("Message", ", ") => "、",
                    ("Show", "Hold Jump to let go") => "长按跳跃键放弃救援",
                    ("HintFor", "Bind to free ") => "使用缚丝救起 ",
                    ("HintFor", "Bind to free") => "使用缚丝救起队友",
                    ("FoundLine", "{0} found {1} ({2} {3}/{4})") => "{0} 找到了{1}（{2} {3}/{4}）",
                    ("QuestLine", "took") => "接受了心愿",
                    ("QuestLine", "finished") => "完成了心愿",
                    ("CarrierLine", " carries the delivery for ") => " 正在运送货物，目的地为 ",
                    ("CarriedBy", "\n\nCarried by ") => "\n\n运送人：",
                    ("CarriedBy", ".") => "。",
                    ("Received", "F9 {0}: collecting {1} player reports") => "F9 {0}：正在收集 {1} 名玩家的报告",
                    ("AnnounceComplete", "F9 {0}: all {1} reports saved in marks/{2}/shared") => "F9 {0}：已将全部 {1} 份报告保存到 marks/{2}/shared",
                    _ => s
                };
            }
            yield return code;
        }
    }

    private static void FontForHint(Transform __0) {
        var hint = __0.Find("Rebind Hint");
        if (hint && hint.GetComponent<TextMeshPro>() is { } mesh) Resources.FontManager.RenderWorldLabel(mesh);
    }
}
