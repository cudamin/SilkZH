using System.Linq;
using SSMP.Game.Settings;
using Xunit;

namespace SSMP.Tests;

public class PartyRulesTests {
    [Fact]
    public void DefaultRulesAreSpecificToTheBuild() {
        var host = new ServerSettings();
        Assert.Equal(CoopLimit.Total == 5 ? AssemblyMode.Free : AssemblyMode.RallyAndWait, PartyRules.Assembly(host));
        Assert.Equal(CoopLimit.Total == 5 ? 2 : 1, host.RebindsPerFight);
        Assert.True(host.KeepLadders);
        Assert.False(host.DynamicDifficulty);
        Assert.False(host.ConfirmRally);
    }

    [Fact]
    public void FivePlayerProfilePreservesOldSettingsAndStartsOnB() {
        var previous = new ServerSettings {
            ItemSharing = false, AlwaysShowMapIcons = false, BossWaitRule = true, DoubleMobHealth = true,
            BossHealthFixed = 215, RebindsPerFight = 1, RebindEnabled = false, BossHealthPerPlayer = 78,
            RallyAtBoss = true, RebindWindowSeconds = 15, DynamicDifficulty = true
        };
        var snapshot = previous.GetCopy();
        var profile = PartyRules.FirstFivePlayerRoom(previous);
        Assert.Equal(snapshot, previous);
        Assert.Equal(PlayStyle.Explore, PartyRules.Match(profile));
        Assert.False(profile.ItemSharing);
        Assert.Equal(15, profile.RebindWindowSeconds);
        Assert.True(profile.RebindEnabled && profile.AlwaysShowMapIcons);
        Assert.False(profile.BossWaitRule || profile.RallyAtBoss || profile.DoubleMobHealth || profile.DynamicDifficulty);
        Assert.Equal(2, profile.RebindsPerFight);
        Assert.Equal(50, profile.BossHealthPerPlayer);
        Assert.Equal(0, profile.BossHealthFixed);
    }

    [Theory]
    [InlineData(0, 50, 2, false)]
    [InlineData(1, 75, 2, false)]
    [InlineData(2, 100, 1, true)]
    [InlineData(3, 38, 3, false)]
    public void PresetsReflectChangesFromTheHost(int index, byte percent, byte rescues, bool twice) {
        var host = new ServerSettings { KeepLadders = false, IsPvpEnabled = true };
        PartyRules.Apply(host, (PlayStyle)index);
        Assert.Equal((PlayStyle)index, PartyRules.Match(host));
        Assert.Equal((percent, rescues, twice), (host.BossHealthPerPlayer, host.RebindsPerFight, host.DoubleMobHealth));
        Assert.False(host.KeepLadders);
        Assert.True(host.IsPvpEnabled);
        host.BossHealthPerPlayer++;
        Assert.Null(PartyRules.Match(host));
    }

    [Fact]
    public void InviteNeverWaitsForAPlayerWhoDeclined() {
        var host = new ServerSettings();
        foreach (var mode in System.Enum.GetValues<AssemblyMode>()) {
            PartyRules.SetAssembly(host, mode);
            Assert.Equal(mode, PartyRules.Assembly(host));
            Assert.Equal(mode == AssemblyMode.Invite, host.ConfirmRally);
            Assert.False(host.ConfirmRally && (host.BossWaitRule || !host.RallyAtBoss));
        }
    }

    [Fact]
    public void SettingsWireAppendsOnlySupportedFields() {
        var properties = typeof(ServerSettings).GetProperties();
        Assert.All(properties, p => Assert.True(p.CanRead && p.CanWrite &&
            (p.PropertyType == typeof(bool) || p.PropertyType == typeof(byte))));
        Assert.Equal(new[] { "RallyAtBoss", "ConfirmRally", "DynamicDifficulty", "KeepLadders" },
            properties.TakeLast(4).Select(p => p.Name));
    }
}
