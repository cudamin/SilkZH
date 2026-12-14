using System;
using System.Runtime.CompilerServices;
using GlobalSettings;

namespace SSMP.Game.Client.Economy;

/// <summary>
/// (Silkbound 0.3.24, shared economy) A synced enemy's kill as every game runs it: its drop id (picked by the scene host's
/// game, sent with the death) and the killer's money perks. The death runs with Unity's random seeded from the id, so
/// Die's random shard multiplier is the same everywhere, and with the killer's perks answering for the thief's charm and
/// the bone necklace (BossRule's SharedCoins), so the extras are the killer's in every game. The coins come later, when
/// the corpse lands: SharedCoins finds the id there by the enemy's HealthManager.
/// </summary>
internal static class KillDrops {
    /// <summary>Whether the wallet is shared (full synchronisation): coins are matched only then.</summary>
    public static bool WalletShared;

    /// <summary>The killer's perks (<see cref="CoinPlan.Perks"/>) while a synced death runs; null otherwise.</summary>
    public static byte? Perks { get; private set; }

    private static readonly ConditionalWeakTable<HealthManager, StrongBox<int>> Ids = new();

    /// <summary>The drop id of the enemy's last synced death, if it had one.</summary>
    public static bool TryGet(HealthManager manager, out int dropId) {
        dropId = 0;
        if (!Ids.TryGetValue(manager, out var box)) return false;
        dropId = box.Value;
        return true;
    }

    /// <summary>This player's money perks (read outside a death: during one the killer's answer).</summary>
    public static byte OwnPerks() => CoinPlan.Perks(
        Gameplay.ThiefCharmTool is { } thief && thief.IsEquipped,
        Gameplay.BoneNecklaceTool is { } necklace && necklace.IsEquipped);

    /// <summary>Runs a death with its id kept, Unity's random seeded from it and the killer's perks.</summary>
    public static void Run(HealthManager manager, int dropId, byte perks, Action die) {
        Ids.AddOrUpdate(manager, new StrongBox<int>(dropId));
        var state = UnityEngine.Random.state;
        var before = Perks;
        UnityEngine.Random.InitState(CoinPlan.Seed(CoinPlan.KillSource(dropId)));
        Perks = perks;
        try {
            die();
        } finally {
            Perks = before;
            UnityEngine.Random.state = state;
        }
    }
}
