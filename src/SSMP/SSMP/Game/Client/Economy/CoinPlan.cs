namespace SSMP.Game.Client.Economy;

/// <summary>
/// (Silkbound 0.3.24, shared economy) Which coins a money fling makes, the same in every game: each fling has a source,
/// a kill's id from the scene host's game or the flinging object and its count in the room, and Unity's random is seeded
/// from it around the fling (SharedCoins), so every game flings the same coins the same way. Unity-free, so it is tested
/// without the game.
/// </summary>
internal static class CoinPlan {
    /// <summary>A kill's source: its id, picked by the scene host's game and sent with the death.</summary>
    public static string KillSource(int dropId) => $"kill:{dropId}";

    /// <summary>Another fling's source: the flinging object in the room and how many flings it made there so far.</summary>
    public static string SourceOf(string room, string objectPath, int count) => $"{room}:{objectPath}#{count}";

    /// <summary>The seed for a source: FNV-1a over its UTF-8, the same in every game (string.GetHashCode is not).</summary>
    public static int Seed(string source) {
        unchecked {
            var hash = 2166136261u;
            foreach (var b in System.Text.Encoding.UTF8.GetBytes(source)) {
                hash ^= b;
                hash *= 16777619u;
            }

            return (int) hash;
        }
    }

    /// <summary>The killer's money perks as sent with a kill: the thief's charm (more rosaries), the bone necklace (more shards).</summary>
    public static byte Perks(bool thief, bool necklace) => (byte) ((thief ? 1 : 0) | (necklace ? 2 : 0));

    /// <summary>The perks <see cref="Perks"/> sent.</summary>
    public static (bool Thief, bool Necklace) PerksOf(byte perks) => ((perks & 1) != 0, (perks & 2) != 0);
}
