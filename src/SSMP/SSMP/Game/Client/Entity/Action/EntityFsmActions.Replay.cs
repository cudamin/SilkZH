using System;
using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (Silkbound 0.3.27) Actions that only change how the enemy and its own parts look (an Animator's state, a part's tween
/// or turn, its children switched on, its particles stopped), replayed on the copy as the scene host's FSM runs them: the
/// copy's own action entered when the host's state is, then updated each frame until it finishes or the host's FSM
/// leaves the state. A copy's FSMs are off, and an action type with no replay of its own never happened in the other
/// games, so a boss's moving parts stood still or stayed hidden there (the scan of every room's enemies listed them).
/// One that would act on this game's own hero, or on another enemy, is left out.
/// </summary>
internal static partial class EntityFsmActions {
    /// <summary>The most frames a replay runs, should the host's leaving of its state never arrive.</summary>
    private const int ReplayFramesCap = 60 * 60;

    /// <summary>Not inlined: a check's twin switches the replays off with a patch.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool ReplaysLooks() => true;

    /// <param name="exits">Whether the copy's action also exits as the host's state does (a repeating sprite flash ends
    /// in its OnExit: without it the copy flashed on for good), also when it finished on entering.</param>
    private static void Replay(FsmStateAction action, bool exits = false) {
        if (!ReplaysLooks() || action.Fsm == null || ActsBeyondOwner(action)) return;
        try {
            action.Finished = false;
            action.OnEnter();
        } catch (Exception e) {
            Logger.Debug($"(coop) a copy's {action.GetType().Name} did not replay: {e.GetBaseException().Message}");
            return;
        }

        // one done on entering still waits for the host's leaving when it undoes something then (a sprite colour put
        // back, particles stopped): those finish in OnEnter, and their exit was lost
        if (action.Finished && !exits) return;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = action.Finished ? null! : MonoBehaviourUtil.Instance.StartCoroutine(Run()),
            ExitAction = exits ? Exit : null
        }.Register();
        return;

        void Exit() {
            try {
                action.OnExit();
            } catch (Exception e) {
                Logger.Debug($"(coop) a copy's {action.GetType().Name} did not exit: {e.GetBaseException().Message}");
            }
        }

        IEnumerator Run() {
            for (var frame = 0; frame < ReplayFramesCap && !action.Finished; frame++) {
                yield return null;
                if (action.Fsm?.GameObject == null) yield break;
                try {
                    // each action does its work in the one of these its settings choose (late, fixed or each frame)
                    action.OnUpdate();
                    action.OnLateUpdate();
                    action.OnFixedUpdate();
                } catch (Exception e) {
                    Logger.Debug($"(coop) a copy's {action.GetType().Name} replay stopped: {e.GetBaseException().Message}");
                    yield break;
                }
            }
        }
    }

    /// <summary>
    /// Whether the action names an object outside the copy's own: this game's hero (its player's, never the host's to
    /// move) or another enemy (which follows its own scene host).
    /// </summary>
    private static bool ActsBeyondOwner(FsmStateAction action) {
        var owner = action.Fsm.GameObject;
        var hero = HeroController.SilentInstance ? HeroController.SilentInstance.gameObject : null;
        foreach (var field in action.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)) {
            GameObject? target = field.GetValue(action) switch {
                FsmOwnerDefault ownerDefault => action.Fsm.GetOwnerDefaultTarget(ownerDefault),
                FsmGameObject fsmGameObject => fsmGameObject.Value,
                GameObject gameObject => gameObject,
                _ => null
            };
            if (target == null) continue;
            if (hero != null && (target == hero || target.transform.IsChildOf(hero.transform))) return true;
            if (owner != null && target != owner && !target.transform.IsChildOf(owner.transform) && IsObjectInRegistry(target)) return true;
        }

        return false;
    }

    #region Look-only actions replayed (Replay)

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimatorPlay action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimatorPlay action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimatePositionTo action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimatePositionTo action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateRotationTo action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateRotationTo action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateScaleTo action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateScaleTo action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, ActivateAllChildrenV2 action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ActivateAllChildrenV2 action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopParticleEmittersInChildrenV2 action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopParticleEmittersInChildrenV2 action) => Replay(action);

    // (0.3.31) colours, flashes and lighting an enemy's FSM puts on itself (the room scan: DoSpriteFlash 537,
    // SetMaterialColor 245, SetSpriteRendererColor 183, CharacterAmbientLightLerp 110, EaseSpriteColor 55 in the rooms'
    // enemies): the friend's copy kept its plain look, an attack's warning flash or glow included

    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoSpriteFlash action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoSpriteFlash action) => Replay(action, exits: true);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetSpriteRendererColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetSpriteRendererColor action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, EaseSpriteColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EaseSpriteColor action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetMaterialColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetMaterialColor action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, CharacterAmbientLightLerp action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, CharacterAmbientLightLerp action) => Replay(action);

    // the colour variables those sets read: eased (EaseColor 182), set (SetColorValue 96) or read off the material
    // (GetMaterialColor 105) in the same FSM, Abyss_08's first. Unreplayed, the copy's set painted the variable's
    // start-up value through the whole fade.

    private static bool GetNetworkDataFromAction(EntityNetworkData data, EaseColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EaseColor action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetColorValue action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetColorValue action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetMaterialColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetMaterialColor action) => Replay(action);

    // (Silkbound) more of the room scan's looks on the enemy itself: text colour (SetTextMeshProColor 210), sprite size
    // (Tk2dSpriteSetScale 93), an animator group's state (AnimatorGroupPlay 10), the children's clips
    // (Tk2dPlayAnimationChildren 5), draw order (SetRendererSortingLayer 4)

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetTextMeshProColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetTextMeshProColor action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteSetScale action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dSpriteSetScale action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimatorGroupPlay action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimatorGroupPlay action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimationChildren action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dPlayAnimationChildren action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetRendererSortingLayer action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetRendererSortingLayer action) => Replay(action);

    // (DLC prep, the room scan's leftovers) how the enemy's own hits and death look: its hit effects (the Coral rooms'
    // enemies change theirs mid-fight) and where they come from, its death effects, its corpse (none, or where). A copy
    // the friend hit or killed showed the starting ones: the wrong sparks, or a corpse the host's game never left
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetEnemyHitEffectsProfile action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetEnemyHitEffectsProfile action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetEnemyDeathEffectsProfile action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetEnemyDeathEffectsProfile action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetHitEffectOrigin action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetHitEffectOrigin action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoNotSpawnCorpse action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoNotSpawnCorpse action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCorpseSpawnPoint action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetCorpseSpawnPoint action) => Replay(action);

    // its sprite's colour (put back on leaving when it says so), its animation stopped (the copy kept looping the last
    // clip), its particles played (stopped on leaving when it says so) or stopped on leaving. A ParticleSystemPlay that
    // destroys its object once the particles end is not replayed: the copy's object is the host's to take away
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetSpriteColor action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetSpriteColor action) => Replay(action, exits: true);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, Tk2dStopAnimation action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, Tk2dStopAnimation action) => Replay(action);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, ParticleSystemPlay action) => !action.destroyOnFinish.Value;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ParticleSystemPlay action) => Replay(action, exits: true);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopParticleEmitterOnExit action) => true;
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopParticleEmitterOnExit action) => Replay(action, exits: true);

    private static bool CanReplayExternal(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault targetField) {
        var target = TargetOf(fsm, targetField);
        return target != null && target != fsm.GameObject && !IsObjectInRegistry(target);
    }

    private static bool WriteAnimatedFloat(EntityNetworkData data, FsmStateAction action, FsmOwnerDefault targetField,
        FsmFloat targetValue) {
        if (!CanReplayExternal(action.Fsm, targetField)) {
            return false;
        }

        data.Packet.Write(targetValue.IsNone ? 0f : targetValue.Value);
        return true;
    }

    private static void ReplayAnimatedFloat(EntityNetworkData data, FsmStateAction action, FsmOwnerDefault targetField,
        FsmFloat targetValue) {
        var value = data.Packet.ReadFloat();
        if (!CanReplayExternal(action.Fsm, targetField)) {
            return;
        }

        if (targetValue.UseVariable) {
            targetValue.Value = value;
        }

        Replay(action, exits: true);
    }

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateRotationToV2 action) =>
        WriteAnimatedFloat(data, action, action.gameObject, action.toValue);
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateRotationToV2 action) =>
        ReplayAnimatedFloat(data, action, action.gameObject, action.toValue);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateXPositionTo action) =>
        WriteAnimatedFloat(data, action, action.GameObject, action.ToValue);
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateXPositionTo action) =>
        ReplayAnimatedFloat(data, action, action.GameObject, action.ToValue);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateYPositionTo action) =>
        WriteAnimatedFloat(data, action, action.GameObject, action.ToValue);
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateYPositionTo action) =>
        ReplayAnimatedFloat(data, action, action.GameObject, action.ToValue);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateZPositionTo action) =>
        WriteAnimatedFloat(data, action, action.GameObject, action.ToValue);
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateZPositionTo action) =>
        ReplayAnimatedFloat(data, action, action.GameObject, action.ToValue);

    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimatePositionBy action) {
        if (!CanReplayExternal(action.Fsm, action.gameObject)) {
            return false;
        }

        WriteVec3(data, action.shiftBy.IsNone ? Vector3.zero : action.shiftBy.Value);
        return true;
    }

    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimatePositionBy action) {
        var shift = ReadVec3(data);
        if (!CanReplayExternal(action.Fsm, action.gameObject)) {
            return;
        }

        if (action.shiftBy.UseVariable) {
            action.shiftBy.Value = shift;
        }

        Replay(action, exits: true);
    }

    #endregion
}
