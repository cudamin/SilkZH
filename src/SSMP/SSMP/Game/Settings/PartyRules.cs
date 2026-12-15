namespace SSMP.Game.Settings;

internal enum PlayStyle { Explore, Together, Challenge, Relaxed }
internal enum AssemblyMode { Free, Invite, RallyAndWait, RallyOnly, WaitOnly }

// The menu and /set share the same policy. Never persist a preset index that can
// go stale when a host changes a single value in chat.
internal static class PartyRules {
    internal static ServerSettings FirstFivePlayerRoom(ServerSettings? previous) {
        var copy = previous?.GetCopy() ?? new ServerSettings();
        Apply(copy, PlayStyle.Together);
        return copy;
    }

    internal static void Apply(ServerSettings rules, PlayStyle style) {
        rules.BossHealthFixed = 0;
        rules.BossHealthPerPlayer = style switch {
            PlayStyle.Challenge => 100, PlayStyle.Together => 75, PlayStyle.Relaxed => 38, _ => 50
        };
        rules.DoubleMobHealth = style == PlayStyle.Challenge;
        rules.DynamicDifficulty = false;
        rules.AlwaysShowMapIcons = true;
        rules.RebindEnabled = true;
        rules.RebindsPerFight = style switch { PlayStyle.Challenge => 1, PlayStyle.Relaxed => 3, _ => 2 };
        SetAssembly(rules, style == PlayStyle.Explore ? AssemblyMode.Free : AssemblyMode.RallyAndWait);
    }

    internal static PlayStyle? Match(ServerSettings rules) {
        if (!rules.AlwaysShowMapIcons || !rules.RebindEnabled || rules.DynamicDifficulty || rules.BossHealthFixed != 0)
            return null;
        return (Assembly(rules), rules.DoubleMobHealth, rules.BossHealthPerPlayer, rules.RebindsPerFight) switch {
            (AssemblyMode.Free, false, 50, 2) => PlayStyle.Explore,
            (AssemblyMode.RallyAndWait, false, 75, 2) => PlayStyle.Together,
            (AssemblyMode.RallyAndWait, true, 100, 1) => PlayStyle.Challenge,
            (AssemblyMode.RallyAndWait, false, 38, 3) => PlayStyle.Relaxed,
            _ => null
        };
    }

    internal static string BossHealth(ServerSettings rules) => rules.BossHealthFixed > 0
        ? $"首领生命固定为 {rules.BossHealthFixed}%"
        : rules.DynamicDifficulty ? "首领生命随开战时的参战人数变化"
        : $"首领每多一人增加 {rules.BossHealthPerPlayer}% 生命";

    internal static AssemblyMode Assembly(ServerSettings rules) =>
        (rules.RallyAtBoss, rules.BossWaitRule, rules.ConfirmRally) switch {
            (false, false, _) => AssemblyMode.Free,
            (false, true, _) => AssemblyMode.WaitOnly,
            (true, true, _) => AssemblyMode.RallyAndWait,
            (true, false, true) => AssemblyMode.Invite,
            _ => AssemblyMode.RallyOnly
        };

    internal static void SetAssembly(ServerSettings rules, AssemblyMode mode) {
        rules.BossWaitRule = mode is AssemblyMode.RallyAndWait or AssemblyMode.WaitOnly;
        rules.RallyAtBoss = mode is not (AssemblyMode.WaitOnly or AssemblyMode.Free);
        rules.ConfirmRally = mode == AssemblyMode.Invite;
    }
}
