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
        Assert.Equal("3/8 +2", Masks(value));
        Assert.Equal("8/8", Masks(Pack(15, 8, -1, PartyActivity.Ready)));
        Assert.Equal("0/8", Masks(Pack(1, 8, 0, PartyActivity.Down)));
        Assert.Equal("0/8", Masks(Pack(-2, 8, 0, PartyActivity.Respawning)));
    }

    [Fact]
    public void LoadingDoesNotExposeAnOldSaveAndUnknownValuesAreRejected() {
        Assert.Equal(Loading, Pack(4, 8, 1, PartyActivity.Loading));
        Assert.Equal(Loading, Pack(0, 0, 0, PartyActivity.Ready));
        Assert.True(Valid(Loading));
        Assert.Equal("—", Masks(Loading));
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
    public void SimultaneousUpdatesExpireIndependentlyAndARejoinStartsClean() {
        var party = new PartySnapshots();
        var ready = Pack(7, 8, 0, PartyActivity.Ready);
        var fallen = Pack(0, 8, 0, PartyActivity.Down);
        for (ushort i = 1; i < CoopLimit.Total; i++) party.Receive(i, ready, i, 0);
        party.Receive(1, fallen, 30, 3);
        party.Receive(2, Loading, 31, 3);
        party.Receive(2, fallen, 29, 4);
        Assert.Equal(fallen, party.Current(1, 7));
        Assert.Equal(Loading, party.Current(2, 7));
        Assert.Equal(0u, party.Current(3, 7));
        party.Forget(1);
        Assert.Equal(0u, party.Current(1, 7));
        party.Receive(1, ready, 32, 7);
        party.Receive(1, fallen, 30, 8);
        party.Receive(1, 0xffffffff, 35, 9);
        Assert.Equal(ready, party.Current(1, 9));
        party.Clear();
        for (ushort i = 1; i < CoopLimit.Total; i++) Assert.Equal(0u, party.Current(i, 9));
    }

    [Fact]
    public void ReusedSeatRejectsLastOccupantsDelayedDownBeforeFirstNewHeartbeat() {
        var party = new PartySnapshots();
        var down = Pack(0, 8, 0, PartyActivity.Down);
        var healthy = Pack(6, 6, 0, PartyActivity.Ready);
        party.Receive(2, down, 65535, 10f);
        party.Forget(2);
        party.Receive(2, down, 65534, 10.2f);
        Assert.Equal(0u, party.Current(2, 10.2f));
        party.Receive(2, healthy, 0, 10.3f);
        Assert.Equal(healthy, party.Current(2, 10.3f));
        party.Clear();
        party.Receive(2, healthy, 65534, 11f);
        Assert.Equal(healthy, party.Current(2, 11f));
    }

    [Fact]
    public void ALongAbsenceCanSpanHalfTheSharedSequenceSpace() {
        var party = new PartySnapshots();
        var ready = Pack(6, 6, 0, PartyActivity.Ready);
        party.Receive(2, Loading, 20, 0);
        party.Receive(2, ready, 19, 10);
        Assert.Equal(0u, party.Current(2, 10));
        // The host numbers all peers' messages together. 33,000 other updates can pass
        // during a long local stall, even at ten updates per second across the party.
        party.Receive(2, ready, 33021, 3600);
        Assert.Equal(ready, party.Current(2, 3600));
        party.Receive(2, Loading, 33020, 3601);
        Assert.Equal(ready, party.Current(2, 3601));
    }

    [Fact]
    public void FullPartyIgnoresLateCopiesAcrossTwoSerialWraps() {
        var party = new PartySnapshots();
        var healthy = Pack(6, 6, 0, PartyActivity.Ready);
        for (var i = 0; i < 131080; i++) {
            var id = (ushort)(i % (CoopLimit.Total - 1));
            var now = i / 20f;
            party.Receive(id, healthy, unchecked((ushort)i), now);
            party.Receive(id, Loading, unchecked((ushort)(i - 1)), now + .01f);
            Assert.Equal(healthy, party.Current(id, now + .02f));
        }
    }

    [Fact]
    public void OnlyACocoonInOurSceneCanShowARescueHint() {
        Assert.Equal("同房", Caption(PartyActivity.Ready, true, false, false, false));
        Assert.Equal("异地", Caption(PartyActivity.Ready, false, false, false, false));
        Assert.Equal("同步中", Caption(null, true, false, false, false));
        Assert.Equal("异地倒地", Caption(PartyActivity.Down, false, true, true, true));
        Assert.Equal("观战", Caption(PartyActivity.Watching, true, false, true, false));
        Assert.Equal("重生中", Caption(PartyActivity.Respawning, true, false, true, false));
        Assert.Equal("倒地", Caption(PartyActivity.Down, true, false, true, false));
        Assert.Equal("待救援", Caption(null, true, true, false, false));
        Assert.Equal("缚丝救援", Caption(null, true, true, true, false));
        Assert.Equal("缚丝中", Caption(PartyActivity.Down, true, true, true, true));
    }

    [Fact]
    public void OnlyAutoCompactsAndHoldsDuringAttackGaps() {
        Assert.True(Compact(0, true, 100, 0));
        Assert.True(Compact(0, false, 102.9f, 100));
        Assert.False(Compact(0, false, 103, 100));
        Assert.False(Compact(1, true, 100, 99));
        Assert.False(Compact(2, true, 100, 99));
        Assert.Equal("小骑士2", Name("小骑士2"));
        Assert.Equal("织梦者小骑士…", Name("织梦者小骑士团队中最长的昵称"));
    }
}
