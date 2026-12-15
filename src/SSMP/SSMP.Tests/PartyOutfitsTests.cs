using System.Collections.Generic;
using System.Linq;
using SSMP.Game;
using SSMP.Game.Client.Skin;
using Xunit;

namespace SSMP.Tests;

public class PartyOutfitsTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Paint_follows_the_mask_without_covering_ink_or_changing_alpha(bool tilted) {
        const int size = 160;
        var original = new byte[size * size * 4];
        int At(int x,int y) => ((y+12)*size + 70 + x + (tilted ? y/4 : 0))*4;
        void Pixel(int i, byte r, byte g, byte b, byte a) {
            original[i]=r; original[i+1]=g; original[i+2]=b; original[i+3]=a;
        }
        for (int y=0;y<108;y++) {
            for (int x=-22;x<=22;x++) {
                if (y>42 && (System.Math.Abs(x)<11 || System.Math.Abs(x)>18)) continue;
                int hx=System.Math.Abs(x)-11;
                if (hx*hx+(y-15)*(y-15)<35) Pixel(At(x,y),8,5,16,255);
                else Pixel(At(x,y),255,255,255,210);
            }
        }
        Pixel(At(0,-6),121,64,75,255);
        for (int x=-30;x<30;x++) Pixel(At(x,119),235,223,216,255);
        var layouts=new HashSet<string>();
        var cloth=new HashSet<int>();
        foreach (byte id in new byte[]{248,249,250,251,252}) {
            var rgba=(byte[])original.Clone();
            Assert.True(MaskDesign.Paint(rgba,size,size,id));
            int Rgb(int offset) => (rgba[offset]<<16) | (rgba[offset+1]<<8) | rgba[offset+2];
            Assert.Equal(0x080510,Rgb(At(11,15)));
            Assert.Equal(0xebdfd8,Rgb(At(-20,119)));
            Assert.Equal(0,Rgb(At(0,90)));
            Assert.True(cloth.Add(Rgb(At(0,-6))));
            Assert.Equal(original.Where((_,i)=>i%4==3),rgba.Where((_,i)=>i%4==3));
            // Compare pattern boundaries independent of each palette.
            Assert.True(layouts.Add(string.Join(",",Enumerable.Range(0,100)
                .Where(y=>Rgb(At(14,y))!=Rgb(At(14,y+1))))));
        }
        var copy=(byte[])original.Clone();
        Assert.False(MaskDesign.Paint(copy,size,size,0));
        Assert.Equal(original,copy);
    }

    [Fact]
    public void Every_combination_of_occupied_outfits_leaves_only_free_choices() {
        var all = Enumerable.Range(248, 5).Select(i => (byte) i).ToArray();
        Assert.Equal(5, all.Select(DressColors.Hue).OfType<float>().Distinct().Count());
        for (var mask = 0; mask < 32; mask++) {
            var used = all.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            var available = all.Except(used).ToArray();
            var results = Enumerable.Range(0, 5).Select(run => PartyOutfits.Allocate(used, null, (ulong) run));
            if (available.Length == 0) Assert.All(results, id => Assert.Null(id));
            else Assert.Equal(available, results.Select(id => id!.Value).Distinct().OrderBy(id => id));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Host_and_guests_each_get_one_outfit_and_leaving_releases_only_their_own(bool hostFirst) {
        var roster = new Dictionary<string, byte>();
        void Join(string key) {
            Assert.True(CoopLimit.CanJoin(roster.Keys, "房主", key));
            var others = roster.Where(p => p.Key != key).Select(p => p.Value);
            byte? previous = roster.TryGetValue(key, out var old) ? old : null;
            var assigned = PartyOutfits.Allocate(others, previous, 13);
            Assert.NotNull(assigned);
            Assert.True(PartyOutfits.Contains(assigned.Value));
            roster[key] = assigned.Value;
            Assert.Equal(roster.Count, roster.Values.Distinct().Count());
        }
        if (hostFirst) Join("房主");
        for (var i = 1; i < CoopLimit.Total; i++) Join($"队员{i}");
        Assert.False(CoopLimit.CanJoin(roster.Keys, "房主", "额外玩家"));
        if (!hostFirst) Join("房主");
        var original = roster.ToArray();
        foreach (var player in original) Join(player.Key);
        Assert.Equal(original, roster.ToArray());
        Assert.False(CoopLimit.CanJoin(roster.Keys, "房主", "额外玩家"));
        var released = roster["队员1"];
        roster.Remove("队员1");
        Join("新玩家");
        Assert.Equal(released, roster["新玩家"]);
        foreach (var pair in original.Where(p => p.Key != "队员1")) Assert.Equal(pair.Value, roster[pair.Key]);
    }

    [Fact]
    public void A_replacement_keeps_its_outfit_even_when_an_earlier_one_is_free() {
        Assert.Equal((byte) 252, PartyOutfits.Allocate([249], 252, 0));
        Assert.Equal((byte) 248, PartyOutfits.Allocate([249], 249, 0));
        Assert.Equal((byte) 248, PartyOutfits.Allocate([], 0, 0));
        Assert.Null(PartyOutfits.Allocate([248,249,250,251,252], 253, ulong.MaxValue));
    }
}
