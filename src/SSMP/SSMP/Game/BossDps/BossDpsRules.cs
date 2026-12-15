using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SSMP.Game;

// Unity-free DPS rules shared by the client, server and unit tests.
internal sealed class BossDpsEntry {
    internal ushort Id;
    internal string Name = "";
    internal long Damage;
    internal uint Hits;
}

internal static class BossDpsRules {
    internal const byte Won = 1;
    internal const byte Wiped = 2;
    internal const double MinDuration = 0.1;
    internal const double MaxDuration = 3600;
    internal const long MaxDamage = 100_000_000;
    internal const uint MaxHits = 1_000_000;
    internal const float ReportInterval = 0.5f;
    internal const float SettleSeconds = 0.75f;
    internal const float PanelSeconds = 12f;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal static bool ValidKind(byte kind) => kind is Won or Wiped;
    internal static bool ValidScene(string? scene) => scene is { Length: > 0 and <= 128 };
    internal static bool ValidRound(uint round) => round != 0;
    internal static bool ValidDamage(long damage) => damage is >= 0 and <= MaxDamage;
    internal static bool ValidHits(uint hits) => hits <= MaxHits;
    internal static bool ValidReport(string? scene, uint round, long damage, uint hits) =>
        ValidScene(scene) && ValidRound(round) && ValidDamage(damage) && ValidHits(hits);
    internal static bool ValidSeconds(double seconds) =>
        !double.IsNaN(seconds) && seconds >= 0 && seconds <= MaxDuration;

    private static string Clean(string value) => value.Replace("(Clone)", "").Trim();

    private static string CleanPath(string path) =>
        string.Join("/", path.Split('/').Select(Clean).Where(part => part.Length > 0));

    // BossRule lists several bodies as "A|B" and allows a path instead of a bare object name.
    internal static bool IsBoss(string? spec, string objectName, string path) {
        if (string.IsNullOrEmpty(spec)) return false;
        var name = Clean(objectName);
        var full = CleanPath(path);
        foreach (var raw in spec!.Split('|')) {
            var token = raw.Trim();
            if (token.Length == 0) continue;
            if (token.Contains('/')) {
                var wanted = CleanPath(token);
                if (full == wanted || full.EndsWith("/" + wanted, StringComparison.Ordinal)) return true;
            } else if (name == Clean(token)) {
                return true;
            }
        }

        return false;
    }

    internal static double Dps(long damage, double seconds) =>
        damage <= 0 ? 0 : damage / System.Math.Max(seconds, MinDuration);

    internal static long Total(IEnumerable<BossDpsEntry> entries) {
        long total = 0;
        foreach (var entry in entries) total += System.Math.Max(0, entry.Damage);
        return total;
    }

    internal static List<BossDpsEntry> Rank(IEnumerable<BossDpsEntry> entries) =>
        entries.OrderByDescending(entry => entry.Damage).ThenBy(entry => entry.Id).ToList();

    internal static string Outcome(byte kind) => kind == Won ? "首领战胜利" : "首领战失败（团灭）";

    internal static string Duration(double seconds) {
        if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
        if (seconds < 59.95) return seconds.ToString("0.0", Inv) + " 秒";
        var whole = (int)System.Math.Round(seconds);
        return $"{whole / 60} 分 {whole % 60} 秒";
    }

    internal static string Detail(double seconds, long total) =>
        $"用时 {Duration(seconds)}　全队伤害 {total}　团队 DPS {Dps(total, seconds).ToString("0.0", Inv)}";

    internal static string EntryLine(int rank, BossDpsEntry entry, double seconds, long total) {
        var share = total <= 0 ? 0 : entry.Damage * 100.0 / total;
        return $"#{rank} {entry.Name}　伤害 {entry.Damage}　DPS {Dps(entry.Damage, seconds).ToString("0.0", Inv)}　占比 {share.ToString("0.0", Inv)}%";
    }

    internal static List<string> ChatLines(byte kind, double seconds, IEnumerable<BossDpsEntry> entries) {
        var ranked = Rank(entries);
        var total = Total(ranked);
        var lines = new List<string> { $"{Outcome(kind)}！{Detail(seconds, total)}" };
        if (ranked.Count == 0) {
            lines.Add("没有可结算的伤害记录。");
            return lines;
        }

        for (var i = 0; i < ranked.Count; i++) lines.Add(EntryLine(i + 1, ranked[i], seconds, total));
        return lines;
    }
}
