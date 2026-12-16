using SSMP.Game;
using Xunit;

public class BossFightStateTests {
    private readonly BossFightState _state = new();

    [Fact]
    public void Begin_activates_only_its_own_scene_and_matching_finish_restores() {
        _state.Begin("Boss_A", 7);
        Assert.True(_state.Active("Boss_A"));
        Assert.False(_state.Active("Boss_B"));
        _state.Finish("Boss_A", 7);
        Assert.False(_state.Active("Boss_A"));
    }

    [Fact]
    public void Old_finish_or_replayed_begin_cannot_override_the_round() {
        _state.Begin("Boss_A", 12);
        _state.Finish("Boss_A", 11);
        Assert.True(_state.Active("Boss_A"));
        _state.Finish("Boss_A", 12);
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 12);
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 13);
        Assert.True(_state.Active("Boss_A"));
    }

    [Fact]
    public void Finish_arriving_first_suppresses_the_late_begin() {
        _state.Finish("Boss_B", 3);
        _state.Begin("Boss_B", 3);
        Assert.False(_state.Active("Boss_B"));
        _state.Begin("Boss_B", 4);
        Assert.True(_state.Active("Boss_B"));
    }

    [Fact]
    public void Late_begin_for_an_older_round_cannot_replace_the_active_round() {
        _state.Begin("Boss_A", 9);
        _state.Begin("Boss_A", 8);
        _state.Finish("Boss_A", 8);
        Assert.True(_state.Active("Boss_A"));
        _state.Finish("Boss_A", 9);
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 8);
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 10);
        Assert.True(_state.Active("Boss_A"));
    }

    [Fact]
    public void Clear_invalid_values_and_finished_history_stay_bounded() {
        _state.Begin("", 1);
        _state.Begin("Boss_A", 0);
        Assert.False(_state.Active(""));
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 1);
        _state.Clear();
        Assert.False(_state.Active("Boss_A"));
        for (uint round = 1; round <= 80; round++) {
            _state.Begin("Boss_A", round);
            _state.Finish("Boss_A", round);
        }
        Assert.False(_state.Active("Boss_A"));
        _state.Begin("Boss_A", 81);
        Assert.True(_state.Active("Boss_A"));
    }
}
