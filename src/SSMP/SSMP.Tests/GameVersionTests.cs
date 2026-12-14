using SSMP.Game;
using Xunit;

// (Sea of Sorrow day) Steam 1.1.33339 and Game Pass 1.1.33242 share a save layout: they join; a save change doesn't.
public class GameVersionTests {
    private class Save { public bool a; private int b; }
    private class SaveHotfix { public bool a; private int b; }
    private class SaveChanged { public bool a; private float b; }

    [Fact]
    public void HotfixJoinsSaveChangeOrNewReleaseDoesNot() {
        var key = GameVersion.Make("1.1.33339", typeof(Save));
        Assert.Equal(key, GameVersion.Make("1.1.33242", typeof(SaveHotfix)));
        Assert.NotEqual(key, GameVersion.Make("1.1.33242", typeof(SaveChanged)));
        Assert.NotEqual(key, GameVersion.Make("1.0.30000", typeof(Save)));
        Assert.Equal("1.1", GameVersion.Release(key));
    }
}
