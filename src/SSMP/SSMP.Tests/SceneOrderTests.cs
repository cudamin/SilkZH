using SSMP.Networking.Packet.Update;
using Xunit;

namespace SSMP.Tests;

public class SceneOrderTests {
    [Fact]
    public void A_delayed_leave_only_applies_to_peers_who_did_not_come_back() {
        var order = new SceneOrder();
        Assert.True(order.TakePeer(1, order.Number(11)));
        order.Number(12);
        Assert.False(order.TakePeer(1, order.Number(10)));
        Assert.True(order.TakePeer(2, order.Number(10)));
        Assert.True(order.TakePeer(1, order.Number(13)));
    }

    [Fact]
    public void A_room_snapshot_supersedes_old_changes_but_respects_a_newer_departure() {
        var order = new SceneOrder();
        Assert.True(order.TakePeer(1, order.Number(23)));
        var snapshot = order.Number(22);
        Assert.True(order.TakeRoom(snapshot));
        Assert.True(order.PeerChangedSince(1, snapshot));
        Assert.False(order.PeerChangedSince(2, snapshot));
        Assert.False(order.TakePeer(2, order.Number(21)));
        Assert.False(order.TakeRoom(order.Number(20)));
    }

    [Fact]
    public void A_room_can_be_left_after_many_ticks_without_a_scene_change() {
        var order = new SceneOrder();
        Assert.True(order.TakeRoom(order.Number(1)));
        order.Number(30000);
        order.Number(60000);
        Assert.True(order.TakeRoom(order.Number(65535)));
        Assert.True(order.TakeRoom(order.Number(0)));
        Assert.False(order.TakeRoom(order.Number(65535)));
        Assert.False(order.TakeRoom(order.Number(0)));
        Assert.True(order.TakeRoom(order.Number(1)));
    }
}
