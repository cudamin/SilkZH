namespace SSMP.Game.Client.Skin;

/// <summary>
/// (Silkbound) The dress colours a player can pick (ModSettings.DressColor, on the connect screen). Each travels as a
/// skin id from <see cref="FirstSkinId"/> on, which SSMP's server keeps per player and sends to every game; each game
/// shifts the hue of that player's hero by it (the hero shader's own CAN_HUESHIFT, as the game's poison tint does), which
/// turns the red dress and leaves the white mask and the grey needle as they are. Kept free of Unity types.
/// </summary>
internal static class DressColors {
    /// <summary>The colours by index, with their hue shift (a fraction of the colour wheel); 0 is the game's own red.</summary>
    public static readonly (string Name, float Hue)[] All = [
        // (seen live: 0.3 drew lime, 0.6 sky blue)
        ("Red", 0f), ("Orange", 0.08f), ("Gold", 0.15f), ("Green", 0.36f), ("Teal", 0.5f), ("Blue", 0.65f),
        ("Purple", 0.78f), ("Pink", 0.9f),
        // Keep all indices stable for existing preferences and network IDs.
        ("Frostwing", 0.56f), ("Rosewing", 0.95f), ("Ivy", 0.43f), ("Ember", 0.055f), ("Moonrise", 0.71f)
    ];

    /// <summary>The skin id of colour index 1 is FirstSkinId + 1: far above the ids of skins loaded from a folder.</summary>
    public const byte FirstSkinId = 240;

    /// <summary>The skin id a colour travels as; 0 (the game's own skin) for red or an index out of range.</summary>
    public static byte SkinId(int index) => index > 0 && index < All.Length ? (byte) (FirstSkinId + index) : (byte) 0;

    /// <summary>The hue shift of a skin id that is a dress colour, else null.</summary>
    public static float? Hue(byte skinId) =>
        skinId > FirstSkinId && skinId - FirstSkinId < All.Length ? All[skinId - FirstSkinId].Hue : null;

    /// <summary>The colour after this one, round to red.</summary>
    public static int Next(int index) => (index + 1) % All.Length;

    /// <summary>The name of a colour index (red when out of range).</summary>
    public static string Name(int index) => index > 0 && index < All.Length ? All[index].Name : All[0].Name;
}
