using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace SSMP.Tests;

public class CoopLimitTests {
#if SILK_FIVE
    private const int Guests = 4;
#else
    private const int Guests = 3;
#endif

    [Fact]
    public void Host_and_guests_fill_the_room_then_a_departure_frees_one_place() {
        Assert.Equal(Guests + 1, CoopLimit.Total);
        var players = new List<string>();
        Assert.True(CoopLimit.CanJoin(players, "host", "host"));
        players.Add("host");
        for (var i = 1; i <= Guests; i++) {
            Assert.True(CoopLimit.CanJoin(players, "host", $"guest{i}"));
            players.Add($"guest{i}");
        }
        Assert.False(CoopLimit.CanJoin(players, "host", "extra"));
        players.Remove("guest1");
        Assert.True(CoopLimit.CanJoin(players, "host", "extra"));
        players.Add("extra");
        Assert.False(CoopLimit.CanJoin(players, "host", "guest1"));
    }

    [Fact]
    public void Guests_cannot_take_the_hosts_place_before_auto_connect_or_during_a_drop() {
        var players = Enumerable.Range(1, Guests).Select(i => $"guest{i}").ToArray();
        Assert.False(CoopLimit.CanJoin(players, "host", "extra"));
        Assert.True(CoopLimit.CanJoin(players, "host", "host"));
        Assert.True(CoopLimit.CanJoin(players, "host", "guest1"));
    }

    [Fact]
    public void A_full_room_only_reuses_the_same_players_place() {
        var players = Enumerable.Range(1, Guests).Select(i => $"guest{i}").Append("host").ToArray();
        Assert.True(CoopLimit.CanJoin(players, "host", "host"));
        Assert.True(CoopLimit.CanJoin(players, "host", "guest1"));
        Assert.False(CoopLimit.CanJoin(players, "host", "Guest1"));
        Assert.False(CoopLimit.CanJoin(players, "host", "other"));
    }

    [Fact]
    public void A_console_server_has_no_automatic_host_client() {
        var players = Enumerable.Range(1, Guests).Select(i => $"guest{i}").ToList();
        Assert.True(CoopLimit.CanJoin(players, null, "last"));
        players.Add("last");
        Assert.False(CoopLimit.CanJoin(players, null, "extra"));
    }
}
