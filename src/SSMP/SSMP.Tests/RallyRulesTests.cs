using SSMP.Game;
using Xunit;

namespace SSMP.Tests;

public class RallyRulesTests {
    [Fact]
    public void EnterOnceAndWaitForSource() {
        Assert.Equal(RallyStep.EnterRoom, RallyRules.Decide(true, true, false, false, false, false, 0));
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, true, false, true, false, false, 1));
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, true, true, true, false, false, 2));
        Assert.Equal(RallyStep.Position, RallyRules.Decide(true, true, true, true, false, true, 3));
    }
    [Fact]
    public void RemainInsideOrStepThroughClosedGate() {
        Assert.Equal(RallyStep.Done, RallyRules.Decide(true, true, true, false, true, true, 0));
        Assert.Equal(RallyStep.Position, RallyRules.Decide(true, true, true, false, false, true, 0));
    }
    [Fact]
    public void NeverInterruptUnsafeStatesOrReplayStaleSummons() {
        Assert.Equal(RallyStep.Wait, RallyRules.Decide(true, false, false, false, false, true, 2));
        Assert.Equal(RallyStep.Cancel, RallyRules.Decide(true, false, false, false, false, true, 46));
        Assert.Equal(RallyStep.Cancel, RallyRules.Decide(false, true, false, false, false, true, 1));
    }
    [Fact]
    public void DuplicateFlagsUseSeparateEntrances() => Assert.NotEqual(
        RallyRules.Key("defeatedVampireGnatBoss", "Greymoor_05"), RallyRules.Key("defeatedVampireGnatBoss", "Greymoor_08"));
}
