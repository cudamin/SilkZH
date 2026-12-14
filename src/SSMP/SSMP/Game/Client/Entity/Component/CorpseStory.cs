using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound 0.3.27) A copy's corpse that is a boss's whole death (Tormented Trobbio's; since DLC day any copy's own corpse) plays
/// that death in every game, but its story only in the scene host's, where the fight was won: its talk, its quest's end
/// and the pause it switches off for them. Run whole in the friend's game, Trobbio's corpse took the friend's hero for his
/// defeat talk and then waited for a quest end that comes in the scene host's game only, and the friend never got control
/// back. So the friend's corpse goes into no story state (one that runs a talk, ends a quest or switches pausing off).
/// </summary>
internal static class CorpseStory {
    /// <summary>
    /// After a copy's corpse came out (any copy's, since DLC day: Entity keeps every copy's own corpse): its FSMs' ways
    /// into a story state taken away, and its drops switched off (a pickup or currency it would make: the scene host's
    /// corpse makes those, shared from there), the rest of its death left to play.
    /// </summary>
    public static void Cut(GameObject corpse) {
        foreach (var fsm in corpse.GetComponentsInChildren<PlayMakerFSM>(true)) {
            foreach (var action in fsm.Fsm.States.SelectMany(s => s.Actions).Where(a => a.Enabled && Drops(a))) {
                action.Enabled = false;
                Logger.Info($"(coop) {corpse.name}/{fsm.FsmName}: its drop ({action.GetType().Name}) is the scene host's");
            }
            var story = fsm.Fsm.States.Where(IsStory).Select(s => s.Name).ToHashSet();
            if (story.Count == 0) continue;
            foreach (var state in fsm.Fsm.States) {
                state.Transitions = state.Transitions.Where(t => !story.Contains(t.ToState)).ToArray();
            }

            fsm.Fsm.GlobalTransitions = fsm.Fsm.GlobalTransitions.Where(t => !story.Contains(t.ToState)).ToArray();
            Logger.Info($"(coop) {corpse.name}/{fsm.FsmName}: its story ({string.Join(", ", story)}) is the scene host's");
        }
    }

    /// <summary>An action that makes a pickup or currency: one of its objects (a prefab) is one.</summary>
    private static bool Drops(FsmStateAction action) => action.GetType()
        .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
        .Select(f => f.GetValue(action) switch { FsmGameObject g => g.Value, GameObject g => g, _ => null })
        .Any(g => g && (g!.GetComponent<CollectableItemPickup>() || g.GetComponentInChildren<CurrencyObjectBase>(true)));

    private static bool IsStory(FsmState state) => state.Actions.Any(a =>
        a.GetType().Name is "RunDialogue" or "EndQuest" ||
        a.GetType().Name == "SetPlayerDataBool" && a.GetType().GetField("boolName")?.GetValue(a) is FsmString {
            Value: "disablePause"
        });
}
