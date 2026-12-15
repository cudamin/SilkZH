using System;
using static System.MathF;
using SysMath = System.Math;

namespace SSMP.Game.Client.Skin;

// The vanilla double jump feather burst is a single white three-frame particle
// sheet. WingDesign keeps its silhouette and motion, and paints each of the five
// party outfits into that sheet so the burst belongs to the same mask and cloak.
internal static class WingDesign {
    public const int SourceWidth = 38;
    public const int SourceHeight = 114;
    public const int Frames = 3;
    public const int Scale = 3;
    public const int Width = SourceWidth * Scale;
    public const int Height = SourceHeight * Scale;
    public const int FrameSize = SourceWidth * Scale;

    private const int SourceFrameSize = SourceHeight / Frames;

    private readonly struct Ink {
        public readonly float R, G, B;
        public Ink(float r, float g, float b) { R = r; G = g; B = b; }
    }

    private static readonly (float At, int Hex)[] Frost = [
        (0f, 0x0f1c33), (.22f, 0x1f3a5c), (.45f, 0x346a99), (.68f, 0x5ba4d6), (.86f, 0x9fe6fb), (1f, 0xf2fdff)
    ];
    private static readonly (float At, int Hex)[] Seal = [
        (0f, 0x3d1020), (.25f, 0x711a30), (.5f, 0xa51b3c), (.72f, 0xc42f50), (.9f, 0xe04f6b), (1f, 0xffd9a8)
    ];
    private static readonly (float At, int Hex)[] Ivy = [
        (0f, 0x0e2b29), (.24f, 0x154941), (.46f, 0x236453), (.66f, 0x388268), (.82f, 0x6bb677), (.94f, 0xb5e39c), (1f, 0xe8f7b4)
    ];
    private static readonly (float At, int Hex)[] Flame = [
        (0f, 0x351127), (.16f, 0x5c1b2c), (.34f, 0x8a242b), (.52f, 0xb83a26), (.68f, 0xcc5831), (.82f, 0xf07f38), (.93f, 0xffd57a), (1f, 0xfff6dc)
    ];
    private static readonly (float At, int Hex)[] Moon = [
        (0f, 0x16122c), (.24f, 0x292047), (.46f, 0x44356e), (.66f, 0x584480), (.82f, 0x7f66ae), (.93f, 0xb8a6ef), (1f, 0xf2eaff)
    ];

    // Paints the three stacked feather frames for an outfit. Returns null for an
    // unknown outfit or a sheet that is not the vanilla 38x114 feather burst.
    public static byte[]? Render(byte[] source, int width, int height, byte id) {
        if (source == null || !PartyOutfits.Contains(id) || width != SourceWidth || height != SourceHeight ||
            source.Length != width * height * 4) return null;

        Span<float> centersX = stackalloc float[Frames];
        Span<float> centersY = stackalloc float[Frames];
        Span<float> spans = stackalloc float[Frames];
        MeasureSource(source, centersX, centersY, spans);

        var output = new byte[Width * Height * 4];
        var alpha = new byte[FrameSize * FrameSize];
        var distance = new int[FrameSize * FrameSize];

        for (var frame = 0; frame < Frames; frame++) {
            for (var y = 0; y < FrameSize; y++) {
                for (var x = 0; x < FrameSize; x++) {
                    var a = SampleAlpha(source, width, frame, (x + .5f) / Scale, (y + .5f) / Scale);
                    alpha[y * FrameSize + x] = (byte)(Clamp(a, 0f, 255f) + .5f);
                }
            }

            BuildDistance(alpha, distance);

            for (var y = 0; y < FrameSize; y++) {
                for (var x = 0; x < FrameSize; x++) {
                    var local = y * FrameSize + x;
                    var a = alpha[local];
                    var offset = ((frame * FrameSize + y) * Width + x) * 4;
                    output[offset + 3] = a;
                    if (a < 2) continue;

                    var fx = (x + .5f) / Scale;
                    var fy = (y + .5f) / Scale;
                    var u = (fx + .5f - centersX[frame]) / spans[frame];
                    var v = (fy + .5f - centersY[frame]) / spans[frame];
                    var color = Shade(id, frame, u, v, distance[local] / 3.2f);
                    output[offset] = Byte(color.R);
                    output[offset + 1] = Byte(color.G);
                    output[offset + 2] = Byte(color.B);
                }
            }
        }

        return output;
    }

    private static void MeasureSource(byte[] source, Span<float> centersX, Span<float> centersY, Span<float> spans) {
        for (var frame = 0; frame < Frames; frame++) {
            float total = 0, sumX = 0, sumY = 0;
            int minX = SourceWidth, maxX = -1, minY = SourceFrameSize, maxY = -1;
            for (var y = 0; y < SourceFrameSize; y++) {
                for (var x = 0; x < SourceWidth; x++) {
                    int a = source[((frame * SourceFrameSize + y) * SourceWidth + x) * 4 + 3];
                    if (a <= 8) continue;
                    total += a;
                    sumX += a * x;
                    sumY += a * y;
                    minX = SysMath.Min(minX, x);
                    maxX = SysMath.Max(maxX, x);
                    minY = SysMath.Min(minY, y);
                    maxY = SysMath.Max(maxY, y);
                }
            }
            if (total <= 0) {
                centersX[frame] = SourceWidth * .5f;
                centersY[frame] = SourceFrameSize * .5f;
                spans[frame] = SourceWidth * .45f;
                continue;
            }
            centersX[frame] = sumX / total;
            centersY[frame] = sumY / total;
            spans[frame] = SysMath.Max(maxX - minX + 1, maxY - minY + 1) * .5f;
        }
    }

    private static float SampleAlpha(byte[] source, int width, int frame, float fx, float fy) {
        fx = Clamp(fx, 0f, SourceFrameSize - 1);
        fy = Clamp(fy, 0f, SourceFrameSize - 1);
        var x0 = (int)Floor(fx);
        var y0 = (int)Floor(fy);
        var x1 = SysMath.Min(SourceFrameSize - 1, x0 + 1);
        var y1 = SysMath.Min(SourceFrameSize - 1, y0 + 1);
        var tx = fx - x0;
        var ty = fy - y0;
        int row0 = (frame * SourceFrameSize + y0) * width;
        int row1 = (frame * SourceFrameSize + y1) * width;
        float a00 = source[(row0 + x0) * 4 + 3];
        float a10 = source[(row0 + x1) * 4 + 3];
        float a01 = source[(row1 + x0) * 4 + 3];
        float a11 = source[(row1 + x1) * 4 + 3];
        return a00 * (1 - tx) * (1 - ty) + a10 * tx * (1 - ty) + a01 * (1 - tx) * ty + a11 * tx * ty;
    }

    // Two-pass chamfer distance (3/4 weights) to a transparent pixel, giving
    // every silhouette a consistent inset line independent of the frame shape.
    private static void BuildDistance(byte[] alpha, int[] distance) {
        const int infinity = 1_000_000;
        for (var i = 0; i < distance.Length; i++) distance[i] = alpha[i] < 110 ? 0 : infinity;
        for (var y = 0; y < FrameSize; y++) {
            for (var x = 0; x < FrameSize; x++) {
                var i = y * FrameSize + x;
                var value = distance[i];
                if (x > 0) value = SysMath.Min(value, distance[i - 1] + 4);
                if (y > 0) {
                    value = SysMath.Min(value, distance[i - FrameSize] + 4);
                    if (x > 0) value = SysMath.Min(value, distance[i - FrameSize - 1] + 6);
                    if (x < FrameSize - 1) value = SysMath.Min(value, distance[i - FrameSize + 1] + 6);
                }
                distance[i] = value;
            }
        }
        for (var y = FrameSize - 1; y >= 0; y--) {
            for (var x = FrameSize - 1; x >= 0; x--) {
                var i = y * FrameSize + x;
                var value = distance[i];
                if (x < FrameSize - 1) value = SysMath.Min(value, distance[i + 1] + 4);
                if (y < FrameSize - 1) {
                    value = SysMath.Min(value, distance[i + FrameSize] + 4);
                    if (x < FrameSize - 1) value = SysMath.Min(value, distance[i + FrameSize + 1] + 6);
                    if (x > 0) value = SysMath.Min(value, distance[i + FrameSize - 1] + 6);
                }
                distance[i] = value;
            }
        }
    }

    private static Ink Shade(byte id, int frame, float u, float v, float d) {
        var angle = frame * 2.094f + .6f;
        var du = Cos(angle);
        var dv = Sin(angle);
        var p = .5f + .44f * (u * du + v * dv);
        var barb = Sin((u * .55f - v * .83f) * 21f + 1.4f * Sin(u * 2.6f + frame * 1.3f)) * .5f + .5f;
        var radius = Sqrt(u * u + v * v);
        var q = -u * dv + v * du;

        switch (id) {
            case 248: { // Frost Crown: faceted ice panels, a crown lozenge and rime sparkles
                var direction = Atan2(v, u) + .35f * frame;
                var w = (direction + PI) / (2f * PI) * 6f;
                var index = ((int)Floor(w) % 3 + 3) % 3;
                var fw = Frac(w);
                var edge = Min(fw, 1 - fw);
                float tone = index == 0 ? .44f : index == 1 ? .72f : .28f;
                var t = ClampF(tone * (.55f + .5f * p) + .18f * (1 - p) + .05f * barb, 0f, 1f);
                var col = Pick(Frost, t);
                var line = (1 - Smooth(.035f, .09f, edge)) * Smooth(.12f, .32f, radius);
                col = Mix(col, Hex(0xe8fdff), line * .55f);
                var plane = .5f + .5f * Sin(direction * 3f + .8f);
                col = Mix(col, Hex(0x1d3352), (1 - plane) * .18f * Smooth(.1f, .6f, radius));
                var dia = Abs(u) + Abs(v);
                if (dia < .38f) {
                    if (dia < .08f) col = Hex(0xeffeff);
                    else if (dia < .20f) col = Mix(Hex(0x4aa9df), Hex(0x9fe8ff), (dia - .08f) / .12f);
                    else if (dia < .26f) col = Hex(0x182e4c);
                    else if (dia < .33f) col = Hex(0x7ad7f6);
                    else col = Hex(0x162b47);
                }
                col = Sparkle(col, u, v, -.46f, -.28f, .15f, 0xf7feff);
                col = Sparkle(col, u, v, .42f, .36f, .12f, 0xf7feff);
                col = Sparkle(col, u, v, .32f, -.46f, .10f, 0xf7feff);
                if (Frac(Sin((u * 13.1f + v * 7.3f + frame) * 12.9898f) * 43758.5453f) > .93f && radius < .9f)
                    col = Mix(col, Hex(0xf2fdff), .75f);
                if (d < 3.4f) col = Mix(Hex(0x12233f), col, Smooth(0f, 3.4f, d) * .25f);
                else if (d >= 5f && d < 7.4f) col = Mix(col, Hex(0x9be6fb), .45f);
                return col;
            }
            case 249: { // Vermilion Seal: lacquered crimson, gold bindings and a round seal
                var t = ClampF(p * .88f + .10f * barb + .04f, 0f, 1f);
                var col = Pick(Seal, t);
                if (barb > .5f) col = Mix(col, Hex(0xe14f6c), (barb - .5f) * .10f);
                var sweep = v + .35f * u - .10f * Sin(u * 2.4f + frame);
                if (u > .05f) {
                    for (var i = 0; i < 2; i++) {
                        var mark = Abs(sweep - (i == 0 ? .30f : .48f));
                        if (mark < .035f) col = Hex(0xf0667d);
                        else if (mark < .075f) col = Mix(col, Hex(0x5c1328), .65f);
                    }
                }
                var r = Sqrt(u * u + v * v);
                if (r < .42f) {
                    if (r >= .34f) col = r < .39f ? Hex(0xffdb84) : Hex(0xb88434);
                    else if (r >= .26f) col = Hex(0x231d31);
                    else if (r >= .12f) col = Hex(0xa51b3c);
                    else if (r >= .06f) col = Hex(0xffdb84);
                    else col = Hex(0xfff0c8);
                } else {
                    for (var k = 0; k < 4; k++) {
                        var a = frame * .5f + k * PI / 2f;
                        var dx = u - Cos(a) * .52f;
                        var dy = v - Sin(a) * .52f;
                        if (dx * dx + dy * dy < .032f) col = Hex(0xffdb84);
                    }
                }
                if (d < 3.2f) col = Mix(Hex(0x231d31), col, Smooth(0f, 3.2f, d) * .25f);
                else if (d >= 5.2f && d < 7.6f) col = Mix(col, Hex(0xffdb84), d < 6.8f ? .84f : .5f);
                else if (d >= 7.6f && d < 9.2f) col = Mix(col, Hex(0x5a1428), .35f);
                if (Frac(Sin((u * 11.7f - v * 9.1f + frame) * 12.9898f) * 43758.5453f) > .955f && d > 12f)
                    col = Hex(0xffe6a6);
                return col;
            }
            case 250: { // Jade Ivy: translucent leaf, curved midrib, herringbone veins and dew
                var t = ClampF(p * .9f + .08f * barb + .02f, 0f, 1f);
                var col = Pick(Ivy, t);
                var along = u * du + v * dv;
                var bend = .10f * Sin(along * 2.6f + frame * 1.4f);
                var mid = q - bend;
                if (mid > 0) col = Mix(col, Hex(0x0e2b29), Smooth(.05f, .14f, mid) * .12f);
                var s = Abs(mid);
                var side = mid >= 0 ? 1f : -1f;
                var pos = along + side * s * .78f + .18f * frame;
                var vc = pos * 2.5f;
                var vd = Abs(vc - Round(vc));
                if (s > .10f && s < .95f && vd < .07f && Abs(mid) > .10f) {
                    var vein = (1 - Smooth(.045f, .07f, vd)) * Smooth(.08f, .16f, s) * (1 - Smooth(.85f, .98f, s));
                    col = Mix(col, Hex(0xc9eaa2), vein * .78f);
                }
                if (Abs(along) < .88f && s < .055f) col = Mix(col, Hex(0xe4f6ae), 1 - Smooth(.025f, .055f, s));
                else if (s < .095f && along < .86f) col = Mix(col, Hex(0x0f322f), .35f);
                col = Dew(col, u, v, -.38f, -.32f);
                col = Dew(col, u, v, .36f, .28f);
                if (d < 3f) col = Mix(Hex(0x10332f), col, Smooth(0f, 3f, d) * .2f);
                else if (d >= 4.6f && d < 6.4f) col = Mix(col, Hex(0xa8d885), .55f);
                return col;
            }
            case 251: { // Flowing Flame: wine-to-gold kiln bands, a licking tongue and embers
                var wave = .12f * Sin(q * 4.4f + p * 3.4f + frame * 1.7f) + .045f * Sin(q * 8.5f - p * 5f + frame);
                var t = ClampF(.46f + .48f * p + wave * .72f, 0f, 1f);
                var col = Pick(Flame, t);
                ReadOnlySpan<float> bands = [.30f, .46f, .62f, .78f, .90f];
                foreach (var threshold in bands) {
                    var dt = (t - threshold) * 34f;
                    if (dt >= 0f && dt < 1f) col = Mix(col, Hex(0xffe9a2), .42f * (1 - dt));
                    else if (dt > -1f && dt < 0f) col = Mix(col, Hex(0x4a1428), .25f * (1 + dt));
                }
                var tongue = .07f * Sin(p * 4.3f + frame * 1.7f) + .025f * Sin(p * 8.5f + frame);
                var halfWidth = .07f * (1 - .55f * Smooth(.15f, .92f, p)) * (.75f + .25f * Smooth(-.7f, .1f, p));
                var dd = Abs(q - tongue);
                if (dd < halfWidth && p > -.55f) {
                    var weight = (1 - Smooth(halfWidth * .35f, halfWidth, dd)) * Smooth(-.55f, -.05f, p);
                    col = Mix(col, Hex(0xffd06a), weight * .62f);
                    if (dd < halfWidth * .42f && p > .12f) col = Mix(col, Hex(0xfff3ce), weight * .55f);
                }
                var sideTongue = .30f + .09f * Sin(p * 3.2f + frame * 1.1f + .8f);
                var sideWidth = .045f * (1 - Smooth(.35f, 1f, p));
                if (p > .12f && Abs(q - sideTongue) < sideWidth) {
                    var weight = (1 - Smooth(sideWidth * .4f, sideWidth, Abs(q - sideTongue))) * Smooth(.12f, .35f, p);
                    col = Mix(col, Hex(0xffbe55), weight * .55f);
                }
                if (d < 3.2f) col = Mix(Hex(0x351127), col, Smooth(0f, 3.2f, d) * .2f);
                else if (d >= 5f && d < 7f) col = Mix(col, Hex(0xff953c), .35f);
                col = Ember(col, u, v, -.45f, .30f, .055f);
                col = Ember(col, u, v, .44f, -.32f, .05f);
                col = Ember(col, u, v, .36f, .42f, .04f);
                if (Frac(Sin((u * 12.3f - v * 8.7f + frame) * 12.9898f) * 43758.5453f) > .955f && d > 11f)
                    col = Mix(col, Hex(0xffec9c), .7f);
                return col;
            }
            case 252: { // Star Moon: dusk violet, gold crescent, four-point stars and stardust
                var swirl = .07f * Sin((u * du + v * dv) * 3.6f + Atan2(v, u) * 1.5f + frame * 1.2f);
                var t = ClampF(.50f + .44f * (u * du + v * dv) + swirl + .03f * barb, 0f, 1f);
                var col = Pick(Moon, t);
                var ribbon = 1 - Smooth(0f, .28f, Abs((u * dv - v * du) - .14f * Sin((u * du + v * dv) * 4f + frame)));
                col = Mix(col, Hex(0x8f7bd0), ribbon * .16f);
                var r1 = Sqrt((u - .06f) * (u - .06f) + (v - .02f) * (v - .02f));
                var r2 = Sqrt((u - .21f) * (u - .21f) + (v + .055f) * (v + .055f));
                if (r1 < .36f && r2 > .285f) {
                    if (r1 < .31f) col = Hex(0xffdb84);
                    else if (r2 < .33f) col = Hex(0xd9a64f);
                    else col = Hex(0xffe8a6);
                    if (r2 < .305f && r1 > .26f) col = Hex(0xfff0be);
                } else if (r1 < .50f) {
                    col = Mix(col, Hex(0xffdb84), (1 - Smooth(.36f, .50f, r1)) * .15f);
                }
                ReadOnlySpan<float> stars = [-.48f, -.34f, .16f, .46f, .38f, .14f, .42f, -.38f, .115f, -.36f, .42f, .10f, .18f, -.58f, .085f];
                for (var i = 0; i < 5; i++) {
                    var ox = .10f * Sin(frame * 1.7f + i * 2.1f);
                    var oy = .10f * Cos(frame * 1.3f + i * 1.7f);
                    var dx = Abs(u - (stars[i * 3] + ox));
                    var dy = Abs(v - (stars[i * 3 + 1] + oy));
                    var size = stars[i * 3 + 2];
                    var ink = i == 2 ? 0xffdb84 : i is 1 or 4 ? 0xdaceff : 0xfff6ff;
                    if (Sqrt(dx) + Sqrt(dy) < Sqrt(size) || dx * dx + dy * dy < size * size * .0625f) col = Hex(ink);
                }
                for (var k = 0; k < 9; k++) {
                    var h = frame * .7f + k * 1.9f;
                    var sx = .62f * Sin(h * 2.3f + frame);
                    var sy = .58f * Cos(h * 1.7f + frame * 2f);
                    var r = Sqrt((u - sx) * (u - sx) + (v - sy) * (v - sy));
                    if (r < .05f) col = Hex(0xfff6ff);
                    else if (r < .08f) col = Mix(col, Hex(0xdaceff), .5f);
                }
                if (d < 3f) col = Mix(Hex(0x1a1535), col, Smooth(0f, 3f, d) * .25f);
                else if (d >= 4.6f && d < 6.6f) col = Mix(col, Hex(0xc9b8f5), .5f);
                return col;
            }
            default: return new Ink(255f, 255f, 255f);
        }
    }

    private static Ink Pick((float At, int Hex)[] palette, float t) {
        t = ClampF(t, 0f, 1f);
        for (var i = 0; i < palette.Length - 1; i++) {
            var low = palette[i];
            var high = palette[i + 1];
            if (t > high.At) continue;
            var u = high.At == low.At ? 0f : (t - low.At) / (high.At - low.At);
            return Mix(Hex(low.Hex), Hex(high.Hex), u);
        }
        return Hex(palette[palette.Length - 1].Hex);
    }

    private static Ink Hex(int value) => new((value >> 16) & 255, (value >> 8) & 255, value & 255);

    private static Ink Mix(Ink a, Ink b, float t) {
        t = ClampF(t, 0f, 1f);
        return new Ink(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    private static Ink Sparkle(Ink col, float u, float v, float x, float y, float size, int color) {
        var dx = Abs(u - x);
        var dy = Abs(v - y);
        return Sqrt(dx) + Sqrt(dy) < Sqrt(size) ? Hex(color) : col;
    }

    private static Ink Dew(Ink col, float u, float v, float x, float y) {
        var dx = u - x;
        var dy = v - y;
        var r = Sqrt(dx * dx + dy * dy);
        if (r < .075f) return Hex(0xefffe7);
        return r < .11f ? Mix(col, Hex(0x123a35), .5f) : col;
    }

    private static Ink Ember(Ink col, float u, float v, float x, float y, float size) {
        var dx = u - x;
        var dy = v - y;
        var r = Sqrt(dx * dx + dy * dy);
        if (r < size) return Hex(0xffe58c);
        return r < size * 1.6f ? Mix(col, Hex(0xff953c), .6f) : col;
    }

    private static float Smooth(float a, float b, float x) {
        var t = ClampF((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Frac(float value) => value - Floor(value);

    private static float ClampF(float value, float low, float high) => value < low ? low : value > high ? high : value;

    private static float Clamp(float value, float low, float high) => value < low ? low : value > high ? high : value;

    private static byte Byte(float value) => (byte)(Clamp(value, 0f, 255f) + .5f);
}
