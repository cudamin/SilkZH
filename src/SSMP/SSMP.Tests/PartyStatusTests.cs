using SSMP.Game;
using Xunit;
using static SSMP.Game.PartyStatusRules;

namespace SSMP.Tests;

public class PartyStatusTests {
    [Fact]
    public void MasksKeepTheirWireSlotsAndBlueMasksAreSeparate() {
        var value = Pack(3, 8, 2, PartyActivity.Paused);
        Assert.Equal(0x02020803u, value);
        Assert.True(Valid(value));
        Assert.Equal(PartyActivity.Paused, Activity(value));
        Assert.Equal(0x00000808u, Pack(15, 8, -1, PartyActivity.Ready));
        Assert.Equal(0x04000800u, Pack(1, 8, 0, PartyActivity.Down));
        Assert.Equal(0x05000800u, Pack(-2, 8, 0, PartyActivity.Respawning));
    }

    [Fact]
    public void LoadingDoesNotExposeAnOldSaveAndUnknownValuesAreRejected() {
        Assert.Equal(Loading, Pack(4, 8, 1, PartyActivity.Loading));
        Assert.Equal(Loading, Pack(0, 0, 0, PartyActivity.Ready));
        Assert.True(Valid(Loading));
        Assert.False(Valid(0));
        Assert.False(Valid(0x01000804));
        Assert.False(Valid(0xff000804));
        Assert.False(Valid(0x00000809));
        Assert.False(Valid(0x04000801));
    }

    [Fact]
    public void OutOfOrderAndDuplicateSnapshotsCannotRollHealthBackAcrossWrap() {
        Assert.False(Newer(500, 500));
        Assert.False(Newer(499, 500));
        Assert.True(Newer(501, 500));
        Assert.True(Newer(0, 65535));
        Assert.False(Newer(65535, 0));
        Assert.False(Newer(32768, 0));
    }

    [Fact]
    public void EveryLegacyActivityRetainsItsWireId() {
        PartyActivity[] states = [PartyActivity.Ready, PartyActivity.Loading, PartyActivity.Paused, PartyActivity.Busy,
            PartyActivity.Down, PartyActivity.Respawning, PartyActivity.Watching, PartyActivity.Binding];
        for (var i = 0; i < states.Length; i++) {
            var value = Pack(3, 8, 2, states[i]);
            Assert.True(Valid(value));
            Assert.Equal((uint)i, value >> 24);
        }
    }
}
