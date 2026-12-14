using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class GrabHandoverTests {
    [Theory]
    [InlineData("CanHeroBeGrabbed", null, null, true)]
    [InlineData("CallMethodProper", "HeroController", "CanBeBarnacleGrabbed", true)]
    [InlineData("CallMethodProper", "HeroController", "TakeChompDamage", true)]
    [InlineData("CallMethodProper", "HeroController", "TakeDamage", false)]
    [InlineData("CallMethodProper", "Walker", "CanBeBarnacleGrabbed", false)]
    [InlineData("ListenForJump", null, null, false)]
    public void Finds_grab_checks(string type, string? behaviour, string? method, bool grab) =>
        Assert.Equal(grab, GrabHandover.IsGrabCheck(type, behaviour, method));

    [Theory]
    [InlineData(0.4f, 99f, false, false)]
    [InlineData(0.5f, 99f, false, true)]
    [InlineData(0.6f, 1.4f, false, false)] // they handed it back 1.4 s ago: no ping-pong
    [InlineData(0.6f, 1.5f, false, true)]
    [InlineData(5f, 99f, true, false)] // the host's hero held: never mid-grab
    public void Hands_over_after_half_a_second_unless_held(float pickedFor, float sinceBack, bool held, bool over) =>
        Assert.Equal(over, GrabHandover.HandsOver(pickedFor, sinceBack, held));

    // a runner that left while its hero was held (died, quit): the game taking it over starts it afresh, as entering
    // its grab state ran that grab on the taker's own hero (the barnacle's Kill Hornet killed the host)
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Starts_over_when_its_runner_was_held(bool grabCapable, bool runnerHeld, bool fresh) =>
        Assert.Equal(fresh, GrabHandover.StartsOver(grabCapable, runnerHeld));

    // a barnacle's death is its FSM's (Death, then an empty Die): its health manager never says dead, its hp is spent
    [Theory]
    [InlineData(false, 35, false)]
    [InlineData(true, 0, true)]
    [InlineData(false, 0, true)]
    [InlineData(false, -964, true)]
    public void Done_when_dead_or_spent(bool dead, int hp, bool done) =>
        Assert.Equal(done, GrabHandover.Done(dead, hp));

    // what the runner says of its hero: a door or warp out also takes control, and is no grab; while leaving or dying
    // the word said before stands, so one who leaves or dies held is still held (null: say nothing new). A spent or
    // hidden enemy holds no one: a Gloomfly struck out of dies by its FSM, and its last word stayed held
    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, false, true)]
    [InlineData(true, true, false, false, null)]
    [InlineData(false, true, false, false, null)]
    [InlineData(true, false, true, false, null)]
    [InlineData(true, false, false, true, false)]
    public void Says_held_only_when_settled(bool controlTaken, bool leaving, bool dead, bool enemyGone, bool? said) =>
        Assert.Equal(said, GrabHandover.HeldWord(controlTaken, leaving, dead, enemyGone));

    [Theory]
    [InlineData(1.9f, false, false)]
    [InlineData(2f, false, true)]
    [InlineData(5f, true, false)] // held: never mid-grab
    public void Hands_back_after_two_seconds_unless_held(float notPickedFor, bool held, bool back) =>
        Assert.Equal(back, GrabHandover.HandsBack(notPickedFor, held));
}
