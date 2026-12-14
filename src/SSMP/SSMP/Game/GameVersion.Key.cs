namespace SSMP.Game;

// GameVersion's game half (GameVersion.cs is Unity-free: SSMP.Tests compiles it)
public static partial class GameVersion {
    private static string? _key;

    /// <summary>This game's key.</summary>
    public static string Key => _key ??= Make(UnityEngine.Application.version, typeof(PlayerData));
}
