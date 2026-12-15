using System;
using System.Buffers;
using static System.MathF;

namespace SSMP.Game.Client.Skin;

// Normalized coordinates on the actual mask. The chin is at 0, the horn tips at 100.
// Everything is clipped to the original ivory. Eyes, ink, the needle and alpha stay intact.
internal static class MaskDesign {
    private const int Ivory = 0xfffcf0, Gold = 0xffdb84, Ink = 0x231d31;

    public static int Cloth(byte id) => id switch {
        248 => 0x508bb4, 249 => 0xc42f50, 250 => 0x388268, 251 => 0xcc5831, 252 => 0x735591, _ => 0x79404b
    };

    public static int Enamel(byte id, float x, float y) {
        var a = Abs(x);
        switch (id) {
            case 248: { // Faceted crown and ice-blue lozenge. Leave the lower face white.
                var edge = y - 29 - .86f * a;
                var gem = a + .54f * Abs(y - 32);
                if (gem < 2.8f) return 0xcaffff;
                if (gem < 5.1f) return 0x4186bb;
                if (gem < 7 || Abs(edge) < 1.6f) return 0x213453;
                if (edge < 0) return 0xf5fdff;
                if (edge < 5) return 0x8ae1fa;
                if (y > 81 - .9f * a) return 0xb5eefe;
                if (y > 76 - .9f * a) return 0x407ca5;
                return edge > 14 ? 0x234466 : 0x345f89;
            }
            case 249: { // Vermilion seal, gold bindings and swept cheek marks.
                var r = x * x + (y - 32) * (y - 32);
                if (r < 7) return Gold;
                if (r < 47) return 0xa51b3c;
                if (r < 72) return Ink;
                if (Abs(y - 30 + .014f * x * x) < 2.4f && a > 8) return 0xcd2548;
                var band = y + .58f * a;
                if (band > 96) return 0x712138;
                if (band > 88 || band is > 64 and < 67) return Ink;
                if (band > 83 || band is > 70 and < 74) return Gold;
                if (band > 68) return 0xa21a3b;
                return Ivory;
            }
            case 250: { // Jade leaf on a green hood with a pale scalloped opening.
                var leaf = 1 - (x + .18f * (y - 34)) * (x + .18f * (y - 34)) / 35 - (y - 34) * (y - 34) / 106;
                if (leaf > 0) return x + .18f * (y - 34) > 0 ? 0x84cf86 : 0xd4ee92;
                if (leaf > -.48f) return 0x173835;
                if (Abs(y - 33) + .9f * Abs(a - 13) < 3.3f) return 0xdff69a;
                var border = y - 24 + .016f * a * a;
                if (border < 0) return 0xefffe7;
                if (border < 2) return 0x112f34;
                if (border < 4 || Abs(y - 80 + a) < 1.6f) return 0x93c873;
                if (y > 44 && a < 11 + .17f * (y - 40)) return 0x47956b;
                return 0x17554d;
            }
            case 251: { // Ochre kiln glaze with three sweeping tongues of flame.
                var fork = Abs(a - 10 + .2f * (y - 33));
                if (y < 25 && y > 11 && a < 4 - .28f * (25 - y)) return 0xa83a22;
                if (y < 18 || y < 24 + .56f * a && a < 17) return 0xfff3ce;
                if (y < 47 - 3.2f * a || y < 56 - 4.5f * fork) return 0xffec9c;
                if (y < 55 - 2.7f * a || y < 64 - 3.9f * fork) return 0xff953c;
                if (y > 85 - .64f * a) return 0x512135;
                return y < 54 ? 0xc13c24 : 0x8a242b;
            }
            case 252: { // Night porcelain, crescent and little four-point stars.
                var d = y - 31;
                if (x*x + d*d < 87 && (x-4)*(x-4) + (d-3)*(d-3) > 62) return Gold;
                if (a + Abs(y - 37) * .6f < 1.9f || Abs(a-14) + Abs(y-49) * .62f < 3.6f) return Ivory;
                if (y < 20 - .013f * x * x) return 0xfff6ff;
                if (y < 23 - .013f * x * x) return 0xb8a6ef;
                if (y > 82) return 0xdaceff;
                if (y > 77 || y is > 70 and < 72) return 0x987ccb;
                return y < 46 ? 0x322853 : 0x584480;
            }
            default: return 0xffffff;
        }
    }

    // RGBA bytes in texture order. Locate a connected white shell, rejecting stray
    // glints. Its major axis follows head tilt, even when tk2d packs a frame sideways.
    public static bool Paint(byte[] rgba, int width, int height, byte id, bool transposed = false) {
        if (!PartyOutfits.Contains(id) || width < 1 || height < 1 || (long)width*height*4 != rgba.Length) return false;
        int size = width*height;
        var seen = ArrayPool<bool>.Shared.Rent(size);
        var pixels = ArrayPool<int>.Shared.Rent(size);
        try {
            return PaintFrame(rgba,width,id,transposed,seen,pixels);
        } finally {
            ArrayPool<bool>.Shared.Return(seen);
            ArrayPool<int>.Shared.Return(pixels);
        }
    }

    private static bool PaintFrame(byte[] rgba, int width, byte id, bool transposed, bool[] seen, int[] pixels) {
        int size = rgba.Length/4, count = 0, first = 0, best = 0;
        var cloth = Cloth(id);
        for (var p=0; p<size; p++) {
            var k=p*4;
            int r=rgba[k], g=rgba[k+1], b=rgba[k+2];
            seen[p]=false;
            if (rgba[k+3] < 40) continue;
            if (r>24 && r*10>g*14 && r*10>b*12 && b>=g*.75f) {
                Tint(rgba, k, cloth, r / 121f);
            } else if (r>62 && g>62 && b>62 && rgba[k+3]>160 && Abs(r-g)<30 && Abs(g-b)<30) seen[p]=true;
        }
        void Include(int p) {
            if (!seen[p]) return;
            seen[p]=false;
            pixels[count++]=p;
        }
        for (var p=0;p<size;p++) {
            if (!seen[p]) continue;
            var start=count;
            Include(p);
            for (var q=start;q<count;q++) {
                var s=pixels[q];
                if (s%width>0) Include(s-1);
                if (s%width<width-1) Include(s+1);
                if (s>=width) Include(s-width);
                if (s<size-width) Include(s+width);
            }
            if (count-start>best) { first=start; best=count-start; }
        }
        if (best < 320) return false;
        double sx=0, sy=0, xx=0, yy=0, xy=0;
        for (var i=first;i<first+best;i++) {
            int x=pixels[i]%width, y=pixels[i]/width;
            sx+=x; sy+=y; xx+=x*x; yy+=y*y; xy+=x*y;
        }
        var angle=(float)(.5*System.Math.Atan2(2*(xy-sx*sy/best),xx-yy-(sx*sx-sy*sy)/best));
        float dx=Cos(angle), dy=Sin(angle), cx=(float)(sx/best), cy=(float)(sy/best);
        float low=0, high=0;
        for (var i=first;i<first+best;i++) {
            var p=pixels[i];
            var along=(p%width-cx)*dx+(p/width-cy)*dy;
            low=Min(low,along); high=Max(high,along);
        }
        if (high-low < 42 || best/(high-low)/(high-low) is < .045f or > .49f) return false;
        if (-low>high) { dx=-dx; dy=-dy; low=-high; }
        // The chin-to-centroid distance is steadier than the tips during smears and foreshortening.
        var scale = 43f / -low;
        for (var i=first;i<first+best;i++) {
            var p=pixels[i];
            float u=p%width-cx, v=p/width-cy;
            var x=(u*dy-v*dx)*scale*(transposed ? -1 : 1);
            var y=(u*dx+v*dy-low)*scale;
            // Subpixel coverage keeps curved emblems and fine bindings smooth at native scale.
            float half = .28f * scale;
            int a=Enamel(id,x-half,y-half), b=Enamel(id,x+half,y-half);
            int c=Enamel(id,x-half,y+half), d=Enamel(id,x+half,y+half);
            int k=p*4;
            float shade=rgba[k]/1020f;
            rgba[k]=(byte)(((a>>16)+(b>>16)+(c>>16)+(d>>16))*shade);
            rgba[k+1]=(byte)((((a>>8)&255)+((b>>8)&255)+((c>>8)&255)+((d>>8)&255))*shade);
            rgba[k+2]=(byte)(((a&255)+(b&255)+(c&255)+(d&255))*shade);
        }
        return true;
    }

    private static void Tint(byte[] rgba, int k, int color, float light) {
        rgba[k]=(byte)Min(255,(color>>16)*light);
        rgba[k+1]=(byte)Min(255,((color>>8)&255)*light);
        rgba[k+2]=(byte)Min(255,(color&255)*light);
    }
}
