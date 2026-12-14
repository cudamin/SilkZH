using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class RegisterEventRulesTests {
    // Grand Mother Silk's first spike floors and her background breaking (user's screenshot: the boulders, host only)
    [Fact]
    public void A_bosss_stage_event_reaches_the_room_in_every_game() {
        Assert.True(RegisterEventRules.Replays("SPIKE INTRO"));
        Assert.True(RegisterEventRules.Replays("SILK STAGGERED"));
        Assert.False(RegisterEventRules.ToEveryListener("SPIKE INTRO"));
    }

    [Fact]
    public void Hero_parry_and_summon_events_stay_the_scene_hosts() {
        Assert.False(RegisterEventRules.Replays("HERO DAMAGED"));
        Assert.False(RegisterEventRules.Replays("PARRY PROMPT"));
        Assert.False(RegisterEventRules.Replays("SUMMON"));
        Assert.False(RegisterEventRules.Replays(""));
    }

    [Fact]
    public void The_proven_events_go_to_every_listener_as_before() {
        Assert.True(RegisterEventRules.Replays("THUMP"));
        Assert.True(RegisterEventRules.ToEveryListener("SPINNER MID DEATH"));
    }

    [Fact]
    public void Sea_of_sorrow_stage_and_submersible_events_reach_room_listeners() {
        foreach (var name in new[] { "GULL SMASH START", "GULL SMASH END", "SUBS DEPART" }) {
            Assert.True(RegisterEventRules.Replays(name));
            Assert.False(RegisterEventRules.ToEveryListener(name));
        }
    }
}
