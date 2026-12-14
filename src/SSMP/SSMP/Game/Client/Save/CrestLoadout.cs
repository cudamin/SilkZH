using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace SSMP.Game.Client.Save;

// A guest's own tool choices. Slot ownership travels separately in ToolEquips/ExtraToolEquips.
internal static class CrestLoadout {
    public const string Field = "SilkboundGuestCrestLoadout";

    public static string Read(PlayerData pd) {
        var equipped = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, crest) in pd.ToolEquips.Enumerate()) {
            if (crest.Slots == null) continue;
            for (int i = 0; i < crest.Slots.Count; i++) {
                var tool = crest.Slots[i].EquippedTool;
                if (!string.IsNullOrEmpty(tool)) equipped[Slot(name, i)] = tool;
            }
        }
        foreach (var (id, slot) in pd.ExtraToolEquips.Enumerate()) {
            if (!string.IsNullOrEmpty(slot.EquippedTool)) equipped["extra/" + id] = slot.EquippedTool;
        }
        return JsonConvert.SerializeObject(equipped);
    }

    public static void Apply(PlayerData pd, string saved) {
        var equipped = JsonConvert.DeserializeObject<Dictionary<string, string>>(saved)
            ?? throw new JsonSerializationException("Missing crest loadout");
        // The snapshot is complete. An absent tool means this player deliberately left the slot empty.
        // A crest it names may have no slot data in this game yet (never equipped here: a fresh game rejoining has
        // none): its slots are made as the game's own SetEquippedTools makes them.
        var slotsOf = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in equipped.Keys.Where(k => k.StartsWith("crest/", StringComparison.Ordinal))) {
            var cut = key.LastIndexOf('/');
            if (cut <= 6 || !int.TryParse(key.Substring(cut + 1), out var i)) continue;
            var crestName = key.Substring(6, cut - 6);
            slotsOf[crestName] = System.Math.Max(slotsOf.TryGetValue(crestName, out var n) ? n : 0, i + 1);
        }
        foreach (var (name, crest) in pd.ToolEquips.Enumerate().ToArray()) {
            if (crest.Slots != null) slotsOf[name] = System.Math.Max(slotsOf.TryGetValue(name, out var n) ? n : 0, crest.Slots.Count);
        }
        foreach (var (name, count) in slotsOf) {
            var crest = pd.ToolEquips.GetData(name);
            crest.Slots ??= new List<ToolCrestsData.SlotData>(count);
            for (int i = 0; i < count; i++) {
                equipped.TryGetValue(Slot(name, i), out var tool);
                if (i < crest.Slots.Count) {
                    var slot = crest.Slots[i];
                    slot.EquippedTool = tool;
                    crest.Slots[i] = slot;
                } else {
                    crest.Slots.Add(new ToolCrestsData.SlotData { EquippedTool = tool });
                }
            }
            pd.ToolEquips.SetData(name, crest);
        }
        foreach (var entry in pd.ExtraToolEquips.Enumerate().ToArray()) {
            var slot = entry.Value;
            equipped.TryGetValue("extra/" + entry.Key, out var tool);
            slot.EquippedTool = tool;
            pd.ExtraToolEquips.SetData(entry.Key, slot);
        }
        ToolItemManager.IncrementVersion();
    }

    private static string Slot(string crest, int index) =>
        "crest/" + crest + "/" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
