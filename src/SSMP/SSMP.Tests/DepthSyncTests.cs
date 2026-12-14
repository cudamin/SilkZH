using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class DepthSyncTests {
    [Fact]
    public void Sends_the_first_depth_a_move_back_and_a_refresh_but_not_a_still_one() {
        Assert.True(DepthSync.Due(0.007f, float.NaN, 10f, 0f));      // never sent
        Assert.True(DepthSync.Due(5.753f, 0.007f, 10f, 9.9f));       // went back
        Assert.False(DepthSync.Due(0.0071f, 0.007f, 10f, 9.9f));     // still
        Assert.True(DepthSync.Due(0.007f, 0.007f, 11f, 9.9f));       // a second on: again, for a lost one
    }
}
