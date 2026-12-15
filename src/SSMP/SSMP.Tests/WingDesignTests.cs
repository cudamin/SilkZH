using System;
using System.Collections.Generic;
using SSMP.Game.Client.Skin;
using Xunit;

namespace SSMP.Tests;

public class WingDesignTests {
    private static byte[] Sheet() {
        const int w = WingDesign.SourceWidth, h = WingDesign.SourceHeight;
        var rgba = new byte[w * h * 4];
        for (var frame = 0; frame < 3; frame++) {
            var cx = 19f + (frame - 1);
            const float cy = 18f;
            for (var y = 0; y < 38; y++) {
                for (var x = 0; x < w; x++) {
                    var dx = (x - cx) / 15f;
                    var dy = (y - cy) / 12.5f;
                    var sx = (x - (cx + 9f)) / 6f;
                    var sy = (y - (cy - 5f)) / 4f;
                    var shape = Math.Min(dx * dx + dy * dy, sx * sx + sy * sy);
                    var alpha = Math.Clamp((1f - shape) * 8f, 0f, 1f);
                    var offset = ((frame * 38 + y) * w + x) * 4;
                    rgba[offset] = rgba[offset + 1] = rgba[offset + 2] = 255;
                    rgba[offset + 3] = (byte)(alpha * 255f + .5f);
                }
            }
        }
        return rgba;
    }

    [Fact]
    public void Render_rejects_vanilla_unknown_or_misshapen_sheets() {
        var sheet = Sheet();
        foreach (var id in new byte[] { 0, 1, 247, 253, 255 }) Assert.Null(WingDesign.Render(sheet, 38, 114, id));
        Assert.Null(WingDesign.Render(sheet, 37, 114, 248));
        Assert.Null(WingDesign.Render(sheet, 38, 113, 248));
        Assert.Null(WingDesign.Render(sheet[..^4], 38, 114, 248));
    }

    [Fact]
    public void Render_preserves_the_source_silhouette_and_frame_order() {
        const int w = WingDesign.SourceWidth, h = WingDesign.SourceHeight;
        var source = new byte[w * h * 4];
        for (var y = 8; y <= 13; y++) {
            for (var x = 10; x <= 19; x++) {
                source[(y * w + x) * 4 + 3] = 255;
            }
        }
        var painted = WingDesign.Render(source, w, h, 252);
        Assert.NotNull(painted);
        Assert.Equal(WingDesign.Width * WingDesign.Height * 4, painted!.Length);
        Assert.Equal(w * WingDesign.Scale, WingDesign.Width);
        Assert.Equal(h * WingDesign.Scale, WingDesign.Height);

        var opaquePerFrame = new int[3];
        var sumX = 0;
        var sumY = 0;
        var total = 0;
        for (var frame = 0; frame < 3; frame++) {
            for (var y = 0; y < WingDesign.FrameSize; y++) {
                for (var x = 0; x < WingDesign.FrameSize; x++) {
                    var alpha = painted[((frame * WingDesign.FrameSize + y) * WingDesign.Width + x) * 4 + 3];
                    if (alpha == 255) {
                        opaquePerFrame[frame]++;
                        if (frame == 0) {
                            total++;
                            sumX += x;
                            sumY += y;
                        }
                    } else if (alpha > 0 && frame != 0) {
                        Assert.Fail("Empty source frames must stay empty");
                    }
                }
            }
        }
        Assert.True(opaquePerFrame[0] > 300);
        Assert.Equal(0, opaquePerFrame[1]);
        Assert.Equal(0, opaquePerFrame[2]);
        // Pixel centers keep the rectangle centered inside its own 38px frame.
        Assert.InRange(sumX / (float)total / WingDesign.Scale, 14.2f, 15.2f);
        Assert.InRange(sumY / (float)total / WingDesign.Scale, 10.2f, 11.2f);
    }

    [Fact]
    public void Every_outfit_paints_distinct_feathers_on_the_shared_vanilla_silhouette() {
        var source = Sheet();
        var hashes = new HashSet<ulong>();
        byte[]? silhouette = null;
        foreach (var id in new byte[] { 248, 249, 250, 251, 252 }) {
            var painted = WingDesign.Render(source, 38, 114, id);
            Assert.NotNull(painted);
            var pixels = painted!.Length / 4;
            Assert.Equal(WingDesign.Width * WingDesign.Height, pixels);
            var alpha = new byte[pixels];
            var colored = 0;
            var frameInk = new int[3];
            ulong hash = 1469598103934665603UL;
            for (var p = 0; p < pixels; p++) {
                var r = painted[p * 4];
                var g = painted[p * 4 + 1];
                var b = painted[p * 4 + 2];
                alpha[p] = painted[p * 4 + 3];
                if (alpha[p] > 0) {
                    frameInk[p / (WingDesign.FrameSize * WingDesign.FrameSize)]++;
                    if (alpha[p] > 40 && (r != 255 || g != 255 || b != 255)) colored++;
                    hash = (hash ^ r) * 1099511628211UL;
                    hash = (hash ^ g) * 1099511628211UL;
                    hash = (hash ^ b) * 1099511628211UL;
                }
            }
            if (silhouette == null) silhouette = alpha;
            else Assert.Equal(silhouette, alpha);
            Assert.True(colored > 6000);
            Assert.All(frameInk, ink => Assert.True(ink > 500));
            Assert.True(hashes.Add(hash), $"Outfit {id} reused another outfit's wing sheet");
        }
        Assert.Equal(5, hashes.Count);
    }

    [Fact]
    public void Each_wing_uses_its_mask_and_cloak_palette() {
        var source = Sheet();
        var stats = new Dictionary<byte, Counts>();
        foreach (var id in new byte[] { 248, 249, 250, 251, 252 }) {
            var painted = WingDesign.Render(source, 38, 114, id)!;
            var c = new Counts();
            for (var i = 0; i < painted.Length; i += 4) {
                if (painted[i + 3] < 200) continue;
                int r = painted[i], g = painted[i + 1], b = painted[i + 2];
                if (b > r + 25 && g > r + 10 && b >= 120) c.Ice++;
                if (b > r + 10 && b < 120) c.Navy++;
                if (r > 120 && r > g * 1.7f && b > g * 1.05f) c.Crimson++;
                if (r > 190 && g > 150 && b < 160 && r > b * 1.2f) c.Gold++;
                if (r < 60 && g < 45 && b < 65) c.Ink++;
                if (g > r * 1.15f && g > b * 1.1f) c.Jade++;
                if (g > 190 && r > 140 && b < 190) c.PaleLeaf++;
                if (r > 120 && r > g * 1.5f && g > b * 1.05f) c.Flame++;
                if (r < 110 && g < 60 && b < 80 && r > g) c.Plum++;
                if (b > r + 15 && r > g + 5 && b > 80) c.Violet++;
                if (r > 220 && g > 175 && b < 150) c.GoldMoon++;
                if (r > 230 && g > 230 && b > 230) c.Ivory++;
            }
            stats[id] = c;
        }

        // 霜冠: faceted icy blue with a navy outline and white rime.
        Assert.True(stats[248].Ice > 1000 && stats[248].Navy > 300 && stats[248].Ivory > 100);
        // 绯印: crimson lacquer with gold bindings and ink seal rings.
        Assert.True(stats[249].Crimson > 1000 && stats[249].Gold > 500 && stats[249].Ink > 200);
        // 青藤: jade leaf body with pale veins.
        Assert.True(stats[250].Jade > 1000 && stats[250].PaleLeaf > 500);
        // 流焰: flame orange-red body with plum shadow and golden tongues.
        Assert.True(stats[251].Flame > 1000 && stats[251].Gold > 500 && stats[251].Plum > 200);
        // 星月: violet dusk, gold crescent and ivory star points.
        Assert.True(stats[252].Violet > 1000 && stats[252].GoldMoon > 300 && stats[252].Ivory > 100);

        // Each motif is exclusive to its own outfit rather than a shared recolour.
        foreach (var id in new byte[] { 249, 250, 251, 252 }) Assert.Equal(0, stats[id].Ice);
        foreach (var id in new byte[] { 248, 250, 251, 252 }) Assert.Equal(0, stats[id].Crimson);
        foreach (var id in new byte[] { 248, 249, 251, 252 }) Assert.Equal(0, stats[id].Jade);
        Assert.True(stats[248].Flame == 0 && stats[249].Flame < stats[251].Flame / 5 && stats[250].Flame == 0 && stats[252].Flame == 0);
        foreach (var id in new byte[] { 248, 249, 250, 251 }) Assert.Equal(0, stats[id].Violet);
    }

    private sealed class Counts {
        public int Ice, Navy, Crimson, Gold, Ink, Jade, PaleLeaf, Flame, Plum, Violet, GoldMoon, Ivory;
    }
}
