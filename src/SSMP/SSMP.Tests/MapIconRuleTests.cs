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
    [InlineData(0f, 0f, true)]
    [InlineData(-1000f, 0f, true)]
    [InlineData(0f, -1000f, true)]
    [InlineData(-1000f, -1000f, false)]
    [InlineData(float.NaN, 3f, false)]
    [InlineData(3f, float.NaN, false)]
    [InlineData(float.NegativeInfinity, 3f, false)]
    [InlineData(3f, float.PositiveInfinity, false)]
    public void Only_finite_positions_other_than_the_native_missing_room_marker_are_valid(float x, float y, bool valid) {
        Assert.Equal(valid, MapIconRule.ValidPosition(x, y));
    }

    [Theory]
    [InlineData(.004f)]
    [InlineData(.0075f)]
    [InlineData(.018f)]
    public void Four_full_length_names_stack_above_one_point_and_keep_their_centres(float zoom) {
        var placed = new List<MapIconRule.LabelBox>();
        const float center = -2f;
        var width = (20 * 36 + 12) * zoom;
        var height = 56 * zoom;
        var gap = 8 * zoom;
        for (var i = 0; i < 4; i++) {
            var bottom = MapIconRule.PlaceLabel(center, 1f, width, height, gap, placed);
            Assert.Equal(1f + i * (height + gap), bottom, 4);
            Assert.Equal(bottom, placed[i].Bottom);
            Assert.Equal(center, (placed[i].Left + placed[i].Right) * .5f, 4);
            Assert.Equal(width, placed[i].Right - placed[i].Left, 4);
            for (var j = 0; j < i; j++) Assert.False(placed[i].Overlaps(placed[j]));
        }
    }

    [Fact]
    public void Long_name_rechecks_neighbouring_heads_and_labels_after_each_rise() {
        var placed = new List<MapIconRule.LabelBox> {
            new(-1, 5, 2, 2),    // Upper head, visited before the lower obstacles
            new(-5, 3, 10, 1),   // Existing name
            new(8, 0, 1, 2),     // Head under the right end of the new name
            new(11, 0, 1, 20)    // Outside its horizontal range
        };
        var bottom = MapIconRule.PlaceLabel(0, 1, 20, 1, 1, placed);
        Assert.Equal(8f, bottom);
        Assert.Equal(5, placed.Count);
        for (var i = 0; i < 4; i++) Assert.False(placed[^1].Overlaps(placed[i]));
    }

    [Fact]
    public void Mixed_zoom_uses_actual_world_bounds_for_both_names() {
        var placed = new List<MapIconRule.LabelBox>();
        MapIconRule.PlaceLabel(0, 0, 732 * .018f, 56 * .018f, .1f, placed);
        var bottom = MapIconRule.PlaceLabel(7f, .8f, 732 * .004f, 56 * .004f, .02f, placed);
        Assert.Equal(placed[0].Top + .02f, bottom);
        Assert.False(placed[0].Overlaps(placed[1]));
    }

    [Fact]
    public void Touching_bounds_need_no_extra_row_and_zero_gap_still_clears_a_head() {
        var placed = new List<MapIconRule.LabelBox> { new(-1, -1, 2, 2) };
        Assert.Equal(0f, MapIconRule.PlaceLabel(2, 0, 2, 1, .5f, placed));
        Assert.Equal(1f, MapIconRule.PlaceLabel(0, 0, 2, 1, 0, placed));
        Assert.False(placed[0].Overlaps(placed[2]));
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
