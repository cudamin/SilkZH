using SSMP.Game.Client;
using Xunit;

public class OverlapFadeTests {
    [Theory]
    [InlineData(0, 0, .24f)]
    [InlineData(-.64f, 0, .62f)]
    [InlineData(0, 1.28f, .62f)]
    [InlineData(1, .5f, 1f)]
    [InlineData(.1f, -2, 1f)]
    [InlineData(1.5f, 0, 1f)]
    public void BodyProximity(float dx, float dy, float target) =>
        Assert.Equal(target, OverlapFade.Target(dx, dy, 1, 2), 4);

    [Fact]
    public void TransparentPeersDoNotCompoundOrBrightenAndCanBeReused() {
        var fade = new OverlapFade();
        var alpha = fade.Step(.5f, .24f, .01f);
        Assert.InRange(alpha, .4f, .49f);
        for (var i = 0; i < 120; i++) alpha = fade.Step(alpha, .24f, .016f);
        Assert.Equal(.12f, alpha, 4);
        Assert.Equal(.5f, fade.Step(alpha, 1, 1));
        Assert.Equal(.24f, fade.Step(1, .24f, 1), 4);
    }

    [Fact]
    public void NativeTransparencyChangesAreRespected() {
        var fade = new OverlapFade();
        fade.Step(1, .24f, 1);
        Assert.Equal(0f, fade.Step(0, .24f, 1));
        Assert.Equal(0f, fade.Step(0, 1f, 1));
        Assert.Equal(1f, OverlapFade.Target(0, 0, 0, 0));
    }
}
