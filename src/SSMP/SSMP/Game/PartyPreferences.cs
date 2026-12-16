using SSMP.Game.Settings;
using UnityEngine;

namespace SSMP.Game;

internal static class PartyPreferences {
    private static ModSettings? _settings;
    internal static void Load(ModSettings settings) => _settings = settings;
    internal static byte Fade => _settings?.PartyFade ?? 0;
    internal static byte Effects => _settings?.PartyEffects ?? 0;
    internal static bool BossHide => _settings?.PartyBossHide ?? true;

    // The results panel uses these tints alongside each player's name.
    private static readonly Color32[] Inks = {
        new(246, 216, 152, 255), new(157, 219, 244, 255), new(156, 228, 193, 255),
        new(210, 183, 240, 255), new(248, 165, 158, 255)
    };
    internal static Color Colour(ushort id) => Inks[id % Inks.Length];
}
