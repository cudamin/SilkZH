using System;
using System.Collections.Generic;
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

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0f, 2f)]
    [InlineData(40f, -50f)]
    [InlineData(-26f, 0f)]
    public void Crowded_radar_numbers_clear_each_other_and_the_centre(float dx, float dy) {
        var placed = new List<(float X, float Y)>();
        foreach (ushort id in new ushort[] { 1, 6, 11, 16 }) {
            var p = MapIconRule.PlaceRadar(id, dx, dy, placed);
            Assert.InRange(p.X * p.X + p.Y * p.Y, 18 * 18, 66.01f * 66.01f);
            for (var j = 0; j < placed.Count - 1; j++) {
                var q = placed[j];
                Assert.True((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) >= 21 * 21);
            }
        }
        placed.Clear();
        Assert.Equal((0f, -33f), MapIconRule.PlaceRadar(2, 0f, -17.5f, placed));
    }

    [Fact]
    public void A_nearby_peer_due_north_stays_directly_above_the_centre() {
        var point = MapIconRule.PlaceRadar(1, 0, 2, new());
        Assert.Equal(0f, point.X, 4);
        Assert.True(point.Y >= 18f);
    }

    [Fact]
    public void Moving_across_the_hero_at_touching_distance_switches_sides() {
        var left = MapIconRule.PlaceRadar(2, -.25f, 0, new());
        var right = MapIconRule.PlaceRadar(2, .25f, 0, new());
        Assert.True(left.X < 0 && right.X > 0, $"Left {left}, right {right}");
    }

    [Fact]
    public void Nearby_teammates_in_one_direction_stay_on_that_side_of_the_radar() {
        var placed = new List<(float X, float Y)>();
        for (var degrees = 0; degrees < 360; degrees++) {
            placed.Clear();
            var dx = MathF.Cos(degrees * MathF.PI / 180);
            var dy = MathF.Sin(degrees * MathF.PI / 180);
            for (ushort id = 1; id <= 4; id++) {
                var p = MapIconRule.PlaceRadar(id, dx * id, dy * id, placed);
                Assert.True(p.X * dx + p.Y * dy > 0, $"Peer #{id} at {degrees}° displayed at {p}");
            }
        }
    }

    [Fact]
    public void Map_labels_created_at_different_zoom_levels_do_not_overlap() {
        var placed = new List<MapIconRule.LabelBox>();
        MapIconRule.PlaceLabel(1, 0, 0, 870 * .018f, 56 * .018f, 36 * .018f, placed);
        MapIconRule.PlaceLabel(2, 8, .8f, 870 * .004f, 56 * .004f, 36 * .004f, placed);
        Assert.False(placed[0].Overlaps(placed[1]));
    }

    [Theory]
    [InlineData(0f, 0f, .0075f)]
    [InlineData(28f, -46f, .018f)]
    [InlineData(128f, 12f, .004f)]
    public void Full_length_map_labels_avoid_neighbours_even_when_IDs_share_a_quadrant(float dx, float dy, float zoom) {
        var placed = new List<MapIconRule.LabelBox>();
        for (ushort id = 1; id < 17; id += 4) {
            var n = placed.Count;
            MapIconRule.PlaceLabel(id, n * dx * zoom, n * dy * zoom, (870 - n * 130) * zoom, 56 * zoom, 36 * zoom, placed);
            for (var j = 0; j < n; j++) Assert.False(placed[n].Overlaps(placed[j]));
        }
    }

    [Fact]
    public void Dynamic_fade_restores_opacity_gradually_and_preserves_legacy_or_solid_options() {
        Assert.Equal(.24f, PartyVisuals.BodyAlpha(0, 0, 0, 1, 2));
        Assert.Equal(.65f, PartyVisuals.BodyAlpha(0, 1, 0, 1, 2), 4);
        Assert.Equal(.65f, PartyVisuals.BodyAlpha(0, 0, -2, 1, 2), 4);
        Assert.Equal(1f, PartyVisuals.BodyAlpha(0, 3, 0, 1, 2));
        Assert.Equal(1f, PartyVisuals.BodyAlpha(0, float.NaN, 0, 1, 2));
        Assert.Equal(1f, PartyVisuals.BodyAlpha(0, 0, 0, 0, 2));
        var last = 0f;
        for (var i = 0; i < 300; i++) {
            var dx = i / 100f;
            var alpha = PartyVisuals.BodyAlpha(0, dx, 0, 1, 2);
            Assert.InRange(alpha, last, 1f);
            Assert.Equal(OverlapFade.Target(dx, 0, 1, 2), PartyVisuals.BodyAlpha(1, dx, 0, 1, 2));
            Assert.Equal(1f, PartyVisuals.BodyAlpha(2, dx, 0, 1, 2));
            last = alpha;
        }
    }

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(1, false, false)]
    [InlineData(2, true, true)]
    [InlineData(255, false, false)]
    public void Primary_visuals_stay_visible_in_all_effect_modes(byte mode, bool hideParticles, bool hideTrails) {
        Assert.False(PartyVisuals.HideDecoration(mode, false, false));
        Assert.Equal(hideParticles, PartyVisuals.HideDecoration(mode, true, false));
        Assert.Equal(hideTrails, PartyVisuals.HideDecoration(mode, false, true));
    }
}
