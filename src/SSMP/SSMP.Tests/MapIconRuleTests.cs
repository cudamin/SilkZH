using System;
using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class MapIconRuleTests {
    [Fact]
    public void With_the_default_settings_and_no_compass_no_icon_may_show() {
        // (optimization) in a game whose icon can't show, the map position was still looked up every frame: 116 MB in
        // 15 minutes of the host's game, 169 of the friend's (mini PC job 28)
        Assert.False(MapIconRule.MayShow(alwaysShow: false, onlyWithCompass: true, () => false));
        Assert.True(MapIconRule.MayShow(alwaysShow: false, onlyWithCompass: true, () => true));
    }

    [Fact]
    public void It_agrees_with_the_old_rule_in_every_case() {
        foreach (var always in new[] { false, true })
        foreach (var only in new[] { false, true })
        foreach (var compass in new[] { false, true }) {
            var old = always || (only && compass);
            Assert.Equal(old, MapIconRule.MayShow(always, only, () => compass));
        }
    }

    [Fact]
    public void The_compass_is_asked_only_when_its_answer_counts() {
        var asked = 0;
        Func<bool> compass = () => { asked++; return true; };
        MapIconRule.MayShow(alwaysShow: true, onlyWithCompass: true, compass);
        MapIconRule.MayShow(alwaysShow: false, onlyWithCompass: false, compass);
        Assert.Equal(0, asked);
        MapIconRule.MayShow(alwaysShow: false, onlyWithCompass: true, compass);
        Assert.Equal(1, asked);
    }

    [Theory]
    [InlineData(0f, 17.5f, 0f, .5f)]
    [InlineData(-17.5f, 0f, -.5f, 0f)]
    [InlineData(30f, -40f, .6f, -.8f)]
    [InlineData(0f, -500f, 0f, -1f)]
    [InlineData(float.NaN, 5f, 0f, 0f)]
    public void Radar_is_north_up_and_keeps_distant_peers_on_the_rim(float dx, float dy, float x, float y) {
        var point = MapIconRule.RadarPoint(3, dx, dy);
        Assert.Equal(x, point.X, 4);
        Assert.Equal(y, point.Y, 4);
    }

    [Fact]
    public void Players_at_the_same_point_keep_the_centre_clear() {
        var point = MapIconRule.RadarPoint(1, 0, 0);
        Assert.NotEqual(point, MapIconRule.RadarPoint(2, 0, 0));
        Assert.True(point.X * point.X + point.Y * point.Y > 0.04f);
    }

    [Fact]
    public void Map_shows_full_names_and_radar_shortens_only_long_names() {
        const string name = "甲乙丙丁戊己庚辛壬癸";
        Assert.Equal("#3 小黄蜂", MapIconRule.Label(3, "小黄蜂", true));
        Assert.Equal("#4 甲乙丙丁戊己…", MapIconRule.Label(4, name, true));
        Assert.Equal("#4 " + name, MapIconRule.Label(4, name, false));
    }
}
