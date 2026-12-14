using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class ScenePathTests {
    private sealed class Node {
        public string Name = "";
    }

    // Grand Mother Silk's spike attack picks a floor (FindClosest into $Spike Plat) and sends it ATTACK: the host's pick
    // goes with the event by its place in the room, as the copy's variable was never filled
    [Fact]
    public void A_path_comes_back_as_its_scene_and_steps() {
        var path = ScenePath.Join("Cradle_03", new[] { ("Boss Scene", 0), ("Spike Floors", 0), ("Spike Floor 2", 0) });
        var split = ScenePath.Split(path)!.Value;
        Assert.Equal("Cradle_03", split.Scene);
        Assert.Equal(new[] { ("Boss Scene", 0), ("Spike Floors", 0), ("Spike Floor 2", 0) }, split.Steps);
    }

    [Fact]
    public void Siblings_of_one_name_are_told_apart_by_their_order() {
        var a = new Node { Name = "thread" };
        var other = new Node { Name = "Pt Antic" };
        var b = new Node { Name = "thread" };
        var siblings = new List<Node> { a, other, b };
        Assert.Equal(0, ScenePath.NthOf(siblings, a, n => n.Name));
        Assert.Equal(1, ScenePath.NthOf(siblings, b, n => n.Name));
        Assert.Same(b, ScenePath.Pick(siblings, "thread", 1, n => n.Name));
        Assert.Null(ScenePath.Pick(siblings, "thread", 2, n => n.Name));
    }

    [Fact]
    public void A_name_may_hold_any_character() {
        var path = ScenePath.Join("Room", new[] { ("Odd/Name #1", 3) });
        Assert.Equal(("Odd/Name #1", 3), ScenePath.Split(path)!.Value.Steps.Single());
        Assert.Null(ScenePath.Split("no steps"));
    }
}
