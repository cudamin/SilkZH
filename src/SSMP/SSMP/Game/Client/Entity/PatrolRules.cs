using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity;

// Only ordinary room enemies with one body. The registry also covers machinery,
// summoned parts, story actors and bosses, so unknown types are deliberately opt-in.
internal static class PatrolRules {
    internal static bool Ordinary(EntityType type) => type is
        EntityType.Mossgrub or EntityType.MassiveMossgrub or EntityType.Mossmir or EntityType.Aknid or
        EntityType.SkullScuttler or EntityType.Skullwing or EntityType.SkullBrute or EntityType.Kilik or
        EntityType.Beastfly or EntityType.Caranid or EntityType.ViciousCaranid or EntityType.HardboneHopper or
        EntityType.HardboneElder or EntityType.Tarmite or EntityType.Mawling or EntityType.Hoker or
        EntityType.Flintbeetle or EntityType.Gromling or EntityType.Grom or EntityType.PilgrimGroveller or
        EntityType.PilgrimPouncer or EntityType.PilgrimHornfly or EntityType.PilgrimHulk or EntityType.WingedPilgrim or
        EntityType.PilgrimHiker or EntityType.OvergrownPilgrim or EntityType.SmeltShoveller or EntityType.Lavalug or
        EntityType.FlintstoneFlyer or EntityType.FlintflameFlyer or EntityType.SmokerockSifter or EntityType.Cragglite or
        EntityType.Fertid or EntityType.FlappingFertid or EntityType.Skarrlid or EntityType.Skarrwing or
        EntityType.SkarrScout or EntityType.SkarrStalker or EntityType.SpearSkarr or EntityType.Skarrgard or
        EntityType.Mite or EntityType.DregCatcher or EntityType.SilkSnipper or EntityType.ThreadRaker or
        EntityType.Wisp or EntityType.Craw or EntityType.Tallcraw or EntityType.Squatcraw or
        EntityType.Muckmaggot or EntityType.Slubberlug or EntityType.Muckroach or EntityType.Bloatroach or
        EntityType.Miremite or EntityType.SwampSquit or EntityType.SpitSquit or EntityType.Stilkin or
        EntityType.PondSkipper or EntityType.WoodWasp or EntityType.Splinterhorn or EntityType.Phacia or
        EntityType.Pollenica or EntityType.Gahlia or EntityType.Furm or EntityType.WingedFurm or
        EntityType.Pharlid or EntityType.PharlidDiver or EntityType.Squirrm or EntityType.CoralFurm or
        EntityType.Driznit or EntityType.Driznarga or EntityType.Pokenabbin or EntityType.Conchfly or
        EntityType.Crustcrawler or EntityType.Kai or EntityType.SpinebeakKai or EntityType.SteelspineKai or
        EntityType.Yuma or EntityType.Karaka or EntityType.Kakri or EntityType.Drapefly or EntityType.Drapemite or
        EntityType.Underworker or EntityType.Underscrub or EntityType.Undersweep or EntityType.Underpoke or
        EntityType.ChoirPouncer or EntityType.ChoirHornhead or EntityType.ChoirFlyer or EntityType.DregHusk or
        EntityType.Dregwheel or EntityType.CogworkUnderfly or EntityType.CogworkCrawler or EntityType.Cogworker or
        EntityType.Penitent or EntityType.PunyPenitent or EntityType.Freshfly or EntityType.Scabfly or
        EntityType.Guardfly or EntityType.Wardenfly or EntityType.LeafGlider or EntityType.LeafRoller or
        EntityType.ShadowCreeper or EntityType.ShadowCharger or EntityType.Gloomsac;

    internal static bool? ParseMultiplier(string value) => value switch {
        "1.5" or "1.50" or "150" => false,
        "2" or "2.0" or "200" => true,
        _ => null
    };

    internal static int Health(int hp, bool twice = false) => hp <= 0 ? hp :
        (int)System.Math.Min(int.MaxValue, twice ? 2L * hp : (3L * hp + 1) / 2);

    // Standard names are either the prefab name or a scene instance such as "MossBone Fly (2)".
    internal static bool StandardName(string name, string prefab) {
        if (name == prefab) return true;
        if (name.Length <= prefab.Length + 3 || !name.StartsWith(prefab + " (", StringComparison.Ordinal) || name[^1] != ')') return false;
        for (int i = prefab.Length + 2; i < name.Length - 1; i++) if (name[i] < '0' || name[i] > '9') return false;
        return true;
    }

    private static readonly string[] Exclusions = { "boss", "arena", "battle", "wave", "trial", "colosseum", "gauntlet", "quest", "cutscene", "memory", "summon", "spawner", "cage", "ambush", "random", "cinematic", "dream_", "tutorial_lock" };
    internal static bool Scripted(string name) => Exclusions.Any(term => name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);

    // A one-to-one mapping: insertion order and a player's frame timing cannot change the id.
    internal static ushort Partner(ushort id) => (ushort)(id ^ 0xA751);
    internal static ushort[] Select(IEnumerable<ushort> eligible) {
        var ids = eligible.Distinct().OrderBy(id => id).ToArray();
        return ids.Take(System.Math.Min(8, (ids.Length + 1) / 2)).ToArray();
    }
}
