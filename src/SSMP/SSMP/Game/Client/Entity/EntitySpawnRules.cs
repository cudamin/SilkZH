using System;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace SSMP.Game.Client.Entity;

internal static class EntitySpawnRules {
    internal static string? PrefabName(EntityType type) => type switch {
        EntityType.GrassBall => "Grass Ball",
        EntityType.WoodWasp when SpawnsHiveWasps() => "Shellwood Wasp",
        EntityType.Gloomsac => "Gloomfly",
        EntityType.SongAutomatonTiny => "Song Automaton Tiny",
        EntityType.Lampbearer => "Lightbearer",
        EntityType.BayJellyTinyRecycle => "Bay Jelly Tiny Recycle Variant",
        EntityType.BayGullSmallSummon => "Bay Gull Small Summon Variant",
        _ => null
    };

    /// <summary>
    /// Spawned entities that come from an enemy's <c>PersonalObjectPool</c> or shared global enemy pool should be
    /// instantiated directly on followers rather than consuming from the pooler's own stock.
    /// </summary>
    internal static bool UsesPoollessInstantiate(EntityType type) => type is
        EntityType.WoodWasp or
        EntityType.Gloomsac or
        EntityType.SongAutomatonTiny or
        EntityType.Lampbearer or
        EntityType.BayJellyTinyRecycle or
        EntityType.BayGullSmallSummon;

    /// <summary>
    /// Whether an object of this name is the prefab the other games build for the type. A projectile whose name holds
    /// its enemy's ("Lightbearer Globe Projectile") matches the enemy's registry entry, but sharing it as a spawn made
    /// the other games build a whole Lightbearer.
    /// </summary>
    internal static bool Builds(EntityType type, string objectName) =>
        PrefabName(type) is { } prefab &&
        string.Equals(Regex.Replace(objectName, @"( \(\d+\))?(\(Clone\))*$", ""), prefab, StringComparison.OrdinalIgnoreCase);

    internal static bool WaitsForSceneRole(EntityType type, bool roleKnown) =>
        !roleKnown && (type == EntityType.WoodWasp && SpawnsHiveWasps() ||
                       type is EntityType.Gloomsac or EntityType.SongAutomatonTiny or EntityType.Lampbearer);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsHiveWasps() => true;
}
