using System.Collections.Generic;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

public class FirstJoinSaveTests {
    // (Silkbound 0.3.24) a save hosted before the shared economy kept each joiner's own shell shards; that old copy hid
    // the group's shared value from them (the joiner saw 0 of the group's 3, 2026-11-24)
    [Fact]
    public void A_shared_value_wins_over_a_players_old_copy() {
        var global = new Dictionary<ushort, byte[]> { [5] = [3, 0, 0, 0] };
        var player = new Dictionary<ushort, byte[]> { [5] = [0, 0, 0, 0], [6] = [1] };
        var joined = FirstJoinSave.Joined(global, player);
        Assert.Equal(new byte[] { 3, 0, 0, 0 }, joined[5]);
        Assert.Equal(new byte[] { 1 }, joined[6]);
    }

    [Fact]
    public void First_join_copies_the_hosts_values_and_applies_the_resets() {
        // 1: hasDash (true), 2: geo (263 as a little-endian int)
        var host = new Dictionary<ushort, byte[]> { [1] = [1], [2] = [7, 1, 0, 0] };
        var resets = new Dictionary<ushort, byte[]> { [2] = [0, 0, 0, 0], [9] = [0, 0, 0, 0] };

        var friend = FirstJoinSave.FromHost(host, resets);

        Assert.Equal(new byte[] { 1 }, friend[1]);
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, friend[2]);
        Assert.False(friend.ContainsKey(9));
    }

    [Fact]
    public void The_host_keeps_its_own_values() {
        var host = new Dictionary<ushort, byte[]> { [2] = [7, 1, 0, 0] };

        FirstJoinSave.FromHost(host, new Dictionary<ushort, byte[]> { [2] = [0, 0, 0, 0] });

        Assert.Equal(new byte[] { 7, 1, 0, 0 }, host[2]);
    }
}
