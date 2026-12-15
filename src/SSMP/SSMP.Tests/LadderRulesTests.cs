using System.Collections;
using SSMP.Game.Ladders;
using Xunit;

namespace SSMP.Tests;

public sealed class LadderRulesTests {
    private sealed class Delay { }

    [Theory]
    [InlineData("Dock_02", "Innerworks Trap Bridge Large Long", true, false, true)]
    [InlineData("Library_07", "innerworks_trap_bridge", false, false, true)]
    [InlineData("Song_04", "innerworks_trap_bridge", false, false, true)]
    [InlineData("Under_13", "Innerworks Trap Bridge Large", true, true, false)]
    [InlineData("Library_04", "attic_ladder", false, true, false)]
    [InlineData("Dock_02", "Innerworks Trap Bridge Large Long", true, true, false)]
    [InlineData("Dock_02", "Innerworks Trap Bridge Large Long", false, false, false)]
    [InlineData("Song_04", "innerworks_trap_bridge (1)", false, false, false)]
    [InlineData("Song_05", "innerworks_trap_bridge", false, false, false)]
    public void Restricts_bridges_to_known_nonpersistent_crossings(string scene, string name, bool extending,
        bool saved, bool expected) => Assert.Equal(expected, LadderRules.TimedPassage(scene, name, extending, saved));

    [Fact]
    public void Passage_waits_only_once_after_occupancy_ends_and_keeps_its_normal_close() {
        var native = new object?[] { new Delay(), "open", null, null, null, "close" };
        double time = 0;
        var empty = false;
        var crossing = LadderRules.HoldPassage(native.GetEnumerator(), () => empty, () => true, () => time);
        for (var i = 0; i < 3; ++i) {
            Assert.True(crossing.MoveNext());
            Assert.Same(native[i], crossing.Current);
        }
        empty = true;
        foreach (var t in new[] { 2.0, 4.99, 5.0, 5.01 }) {
            time = t;
            Assert.True(crossing.MoveNext());
            Assert.Null(crossing.Current);
        }
        Assert.True(crossing.MoveNext());
        Assert.Equal("close", crossing.Current);
        Assert.False(crossing.MoveNext());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Reentry_or_disconnection_interrupts_the_extra_time(bool emptyAfter, bool partyAfter) {
        bool empty = true, party = true;
        var native = new object?[] { null, "resume native check" };
        var crossing = LadderRules.HoldPassage(native.GetEnumerator(), () => empty, () => party, () => 0);
        Assert.True(crossing.MoveNext());
        Assert.Null(crossing.Current);
        empty = emptyAfter;
        party = partyAfter;
        Assert.True(crossing.MoveNext());
        if (emptyAfter) { // disconnect retains the original yield, reentry resumes immediately
            Assert.Null(crossing.Current);
            Assert.True(crossing.MoveNext());
        }
        Assert.Equal("resume native check", crossing.Current);
        Assert.False(crossing.MoveNext());
    }

    [Fact]
    public void OneFrameReentryResetsNativeTimerBeforeHeroLeavesAgain() {
        var empty = true;
        var reset = false;
        IEnumerator Opening() {
            yield return null;
            reset = !empty;
            yield return null;
            yield return "close";
        }
        var passage = LadderRules.HoldPassage(Opening(), () => empty, () => true, () => 0);
        Assert.True(passage.MoveNext()); // extra hold begins
        empty = false;
        Assert.True(passage.MoveNext()); // one occupied frame
        empty = true;
        Assert.True(passage.MoveNext());
        Assert.True(reset);
        Assert.Equal("close", passage.Current);
    }

    [Fact]
    public void Extends_only_the_first_delay_and_preserves_the_native_reset() {
        var landing = new Delay();
        var recovery = new Delay();
        var dropped = false;
        var restored = false;
        IEnumerator Native() {
            yield return landing;
            dropped = true;
            yield return "fall";
            yield return recovery;
            yield return "rise";
            restored = true;
        }

        double time = 0;
        var steps = LadderRules.Extend<Delay>(Native(), () => true, () => time);
        Assert.True(steps.MoveNext());
        Assert.Same(landing, steps.Current);
        time = .7;
        Assert.True(steps.MoveNext());
        Assert.Null(steps.Current);
        time = 2.99;
        Assert.True(steps.MoveNext());
        Assert.Null(steps.Current);
        Assert.False(dropped);
        time = 3;
        Assert.True(steps.MoveNext());
        Assert.True(dropped);
        Assert.Equal("fall", steps.Current);
        Assert.True(steps.MoveNext());
        Assert.Same(recovery, steps.Current);
        Assert.True(steps.MoveNext());
        Assert.Equal("rise", steps.Current);
        Assert.False(steps.MoveNext());
        Assert.True(restored);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Losing_eligibility_before_or_during_the_hold_resumes_the_step(bool initiallyTogether) {
        var together = initiallyTogether;
        var source = new object[] { new Delay(), "fall", new Delay(), "rise" };
        var steps = LadderRules.Extend<Delay>(source.GetEnumerator(), () => together, () => 0);
        Assert.True(steps.MoveNext());
        if (initiallyTogether) {
            Assert.True(steps.MoveNext());
            Assert.Null(steps.Current);
        }
        together = false;
        Assert.True(steps.MoveNext());
        Assert.Equal("fall", steps.Current);
        together = true;
        Assert.True(steps.MoveNext());
        Assert.Same(source[2], steps.Current);
        Assert.True(steps.MoveNext());
        Assert.Equal("rise", steps.Current);
        Assert.False(steps.MoveNext());
    }

    [Fact]
    public void Unknown_first_yield_does_not_extend_a_later_timer() {
        var source = new object[] { "different animation", new Delay(), "end" };
        var steps = LadderRules.Extend<Delay>(source.GetEnumerator(), () => true, () => 0);
        foreach (var item in source) {
            Assert.True(steps.MoveNext());
            Assert.Same(item, steps.Current);
        }
        Assert.False(steps.MoveNext());
    }
}
