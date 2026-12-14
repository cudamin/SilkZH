using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// The effects an enemy shows or plays for the players around it: its name card, its roar burst, camera shakes,
/// sounds and voice lines. They send no data: the copy runs them from its own action's settings.
/// </summary>
internal static partial class EntityFsmActions {
    #region DisplayBossTitle

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DisplayBossTitle action) =>
        !string.IsNullOrEmpty(action.bossTitle.Value);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DisplayBossTitle action) => action.OnEnter();

    #endregion

    #region StartRoarEmitter

    /// <summary>
    /// Builds network data from the FSM action: for its rings, or (coop) for its lock alone; nothing when the game's own
    /// roar found no spawn point and did nothing (a Song Golem whose Init had not found its Roar Point: the scene host's
    /// hero stayed free, the copy's roar locked the other's, 0.3.20's roar_lock).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StartRoarEmitter action) =>
        GetStartRoarNetworkData(
            data, action.Fsm, action.spawnPoint, action.noVisualEffect.Value, action.stunHero.Value, action.delay.Value
        );

    /// <summary>Builds network data for <see cref="StartRoarEmitterV2"/> using the shared roar gate.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StartRoarEmitterV2 action) =>
        GetStartRoarNetworkData(
            data, action.Fsm, action.spawnPoint, action.noVisualEffect.Value, action.stunHero.Value, action.delay.Value
        );

    private static bool GetStartRoarNetworkData(
        EntityNetworkData data,
        HutongGames.PlayMaker.Fsm? fsm,
        FsmOwnerDefault spawnPoint,
        bool noVisualEffect,
        bool stunHero,
        float delay
    ) {
        if (fsm?.GetOwnerDefaultTarget(spawnPoint) == null || !RoarLock.Sends(noVisualEffect, stunHero)) {
            return false;
        }

        // (coop) whether the scene host's own hero took the lock, read after the game's own action ran: the copy locks
        // only then, so it follows the game's own conditions (the Crawfather's Roar from his background idle left the
        // scene host's hero free while the copy's locked the other's, 0.3.20's roar_lock)
        data.Packet.Write(RoarLock.HostLocked(stunHero, delay >= 0.001f, HeroInRoarLock()));
        return true;
    }

    /// <summary>(coop) Whether this game's hero is in a roar lock (its Roar and Wound States out of Idle).</summary>
    private static bool HeroInRoarLock() =>
        global::HeroController.SilentInstance is { } hero &&
        PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States") is { } roar &&
        roar.ActiveStateName != "Idle";

    /// <summary>
    /// The ends of the lasting roars the copies started that nothing has ended yet, which a copied StopRoarEmitter runs
    /// (else each would send its END later, when its copy goes, and cut whatever rings are on then).
    /// </summary>
    private static readonly List<System.Action> PendingRoarEnds = new();

    /// <summary>(coop) The roar locks this game's hero took from copies' roars that nothing has ended yet.</summary>
    private static readonly List<System.Action> PendingRoarLocks = new();

    /// <summary>
    /// Applies network data to the FSM action: the roar's rings as the scene host's: a burst, or rings that go on
    /// ("START") until the scene host's state ends (for an action that stops on exit), a copied StopRoarEmitter, or the
    /// copy going (it left the room, or this game took it over), so no other room keeps them. A delayed roar comes only
    /// while the state lasts, as the game's, and none from a copy already gone. (coop) A stunning roar locks the local hero
    /// as the game's own does (ROAR WOUND CANCEL, then its ROAR ENTER), and the lock ends with the roar's own end: the
    /// scene host's state exit (stopOnExit), a copied StopRoarEmitter, or the copy going; if none comes, at
    /// RoarLock.TimeoutS; only the latest lock's end frees the hero. Before, the local hero was not stunned, since that end was not followed: the other player's
    /// Hornet moved through every boss's roar and never struck the intro pose (0.3.20's intro_pose).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StartRoarEmitter action) =>
        ApplyStartRoarNetworkData(
            data,
            action,
            action.spawnPoint,
            action.delay.Value,
            action.stunHero.Value,
            action.roarBurst.Value,
            action.isSmall.Value,
            action.noVisualEffect.Value,
            action.forceThroughBind.Value,
            noRecoil: false,
            action.stopOnExit,
            Lasting(action)
        );

    /// <summary>Applies network data to <see cref="StartRoarEmitterV2"/> using the shared roar helper.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StartRoarEmitterV2 action) =>
        ApplyStartRoarNetworkData(
            data,
            action,
            action.spawnPoint,
            action.delay.Value,
            action.stunHero.Value,
            action.roarBurst.Value,
            action.isSmall.Value,
            action.noVisualEffect.Value,
            action.forceThroughBind.Value,
            action.noRecoil.Value,
            action.stopOnExit,
            !action.roarBurst.Value
        );

    private static void ApplyStartRoarNetworkData(
        EntityNetworkData? data,
        FsmStateAction action,
        FsmOwnerDefault spawnPointTarget,
        float delay,
        bool stunHero,
        bool roarBurst,
        bool isSmall,
        bool noVisualEffect,
        bool forceThroughBind,
        bool noRecoil,
        bool stopOnExit,
        bool isLasting
    ) {
        var hostLocked = data == null || data.Packet.ReadBool();  // read first: written with every roar sent
        var cameras = global::GameManager.instance != null ? global::GameManager.instance.gameCams : null;
        var emitter = cameras != null
            ? cameras.transform.Find(isSmall ? "Roar Wave Emitter Small" : "Roar Wave Emitter")
            : null;
        var spawnPoint = action.Fsm?.GetOwnerDefaultTarget(spawnPointTarget);
        if (emitter == null || spawnPoint == null) {
            return;
        }

        var locks = stunHero && hostLocked && RoarLock.Follows();
        if (locks && global::HeroController.SilentInstance is { } wounded) {
            FSMUtility.SendEventToGameObject(wounded.gameObject, "ROAR WOUND CANCEL");
        }

        if (delay < 0.001f) {
            Roar();
        } else {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelayRoar())
            }.Register();
        }

        IEnumerator DelayRoar() {
            yield return new WaitForSeconds(delay);

            if (emitter != null && spawnPoint != null) {
                Roar();
            }
        }

        void Roar() {
            if (CopyGone(action)) {
                return;
            }

            var position = spawnPoint.transform.position;
            emitter.position = new Vector3(position.x, position.y, 0f);
            if (locks) {
                Lock();
            }

            if (noVisualEffect) {
                return;
            }

            if (!isLasting) {
                FSMUtility.SendEventToGameObject(emitter.gameObject, "BURST");
                return;
            }

            FSMUtility.SendEventToGameObject(emitter.gameObject, "START");
            var ended = false;
            MonoBehaviourUtil.Instance.OnUpdateEvent += Watch;
            PendingRoarEnds.Add(End);
            if (stopOnExit) {
                new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = End }.Register();
            }

            void Watch() {
                if (CopyGone(action)) End();
            }

            void End() {
                if (ended) return;
                ended = true;
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Watch;
                PendingRoarEnds.Remove(End);
                if (emitter != null) FSMUtility.SendEventToGameObject(emitter.gameObject, "END");
            }
        }

        // (coop) The local hero locked as the game's own roar locks it, until the roar's own end or the timeout
        void Lock() {
            if (global::HeroController.SilentInstance is not { } hero) {
                return;
            }

            if (noRecoil) {
                var roarFsm = PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States");
                if (roarFsm != null) {
                    roarFsm.FsmVariables.FindFsmFloat("Push Strength").Value = 0f;
                }
            }

            var sent = RoarLock.EnterEvent(roarBurst, forceThroughBind);
            FSMUtility.SendEventToGameObject(hero.gameObject, sent);
            Logger.Info($"(coop) roar lock: {sent} from {action.Fsm?.GameObjectName} {action.State?.Name}");
            var hold = new RoarLock(Time.unscaledTime);
            PendingRoarLocks.Add(EndByRoar);
            MonoBehaviourUtil.Instance.OnUpdateEvent += WatchLock;
            if (stopOnExit) {
                new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = EndByRoar }.Register();
            }

            void WatchLock() {
                if (CopyGone(action) ? hold.End() : hold.Tick(Time.unscaledTime)) {
                    Exit(CopyGone(action) ? "the copy went" : $"the timeout ({RoarLock.TimeoutS:0} s)");
                }
            }

            void EndByRoar() {
                if (RoarLock.EndsWithRoar() && hold.End()) {
                    Exit("the roar's end");
                }
            }

            void Exit(string how) {
                MonoBehaviourUtil.Instance.OnUpdateEvent -= WatchLock;
                PendingRoarLocks.Remove(EndByRoar);
                Logger.Info($"(coop) roar lock ended by {how}: {action.Fsm?.GameObjectName} {action.State?.Name}" +
                            (hold.Frees ? "" : " (a later roar's lock holds the hero)"));
                if (hold.Frees && global::HeroController.SilentInstance is { } h) {
                    FSMUtility.SendEventToGameObject(h.gameObject, "ROAR EXIT");
                }
            }
        }
    }

    /// <summary>
    /// Whether a roar's rings go on until it ends (the game's "START"), not one burst: the main roars of Act 1's bosses
    /// do (the Bell Beast's, the Widow's screams, the Last Judge's), and the copy's single burst left the other players
    /// one flash where the host saw rings.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool Lasting(StartRoarEmitter action) => !action.roarBurst.Value;

    #endregion

    #region StopRoarEmitter

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopRoarEmitter action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the lasting roars' rings end, as the scene host's did (both emitters, as
    /// the action does, and the copies' roars still waiting for an end; a delayed stop only while the state lasts, as the
    /// game's); (coop) and the local hero's locks from copies' roars end, as the game's ROAR EXIT ends its own.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopRoarEmitter action) {
        if (action.delay.Value < 0.001f) {
            Stop();
        } else {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelayStop())
            }.Register();
        }

        IEnumerator DelayStop() {
            yield return new WaitForSeconds(action.delay.Value);

            Stop();
        }

        void Stop() {
            foreach (var end in PendingRoarEnds.ToArray()) end();
            foreach (var end in PendingRoarLocks.ToArray()) end();

            var cameras = global::GameManager.instance != null ? global::GameManager.instance.gameCams : null;
            if (cameras == null) return;

            foreach (var name in new[] { "Roar Wave Emitter", "Roar Wave Emitter Small" }) {
                if (cameras.transform.Find(name) is { } emitter) FSMUtility.SendEventToGameObject(emitter.gameObject, "END");
            }
        }
    }

    #endregion

    #region DoCameraShake

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShake action) => true;

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShake action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        // As the action itself: no shake for something off this player's screen
        var visible = action.VisibleRenderer.GetSafe(action);
        if (visible != null && visible.GetComponent<Renderer>() is { } renderer && !renderer.isVisible) {
            return;
        }

        // (coop) through ShakeLater, so a looping shake (a Small Rumble) ends when the scene host's state does, as the
        // action's own OnExit ends it: it shook the other players' screens for good (the Watcher at the Edge's dig)
        ShakeLater(action, action.Camera, action.Profile, null, null, action.DoFreeze, true, action.Delay,
            action.cancelOnExit);
    }

    #endregion

    #region DoCameraShakeRepeating

    /// <summary>
    /// The most shakes a repeating shake makes on a copy, should the scene host's leaving of its state never arrive.
    /// </summary>
    private const int RepeatedShakesCap = 100;

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeating action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a shake after its delay and then every repeat delay, as the action does
    /// every frame in the scene host's game, until the host's FSM leaves the state.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeating action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();
        return;

        IEnumerator Repeat() {
            if (action.Delay.Value > 0f) {
                yield return new WaitForSeconds(action.Delay.Value);
            }

            for (var i = 0; i < RepeatedShakesCap; i++) {
                var target = action.Target.GetSafe(action);
                if (!action.MaxCameraDistance.IsNone && target != null) {
                    camera.DoShakeInRange(
                        profile, action.Owner, action.MaxCameraDistance.Value, target.transform.position,
                        action.DoFreeze.Value
                    );
                } else {
                    camera.DoShake(profile, action.Owner, action.DoFreeze.Value);
                }

                if (action.RepeatDelay.Value <= 0f) {
                    yield break;
                }

                yield return new WaitForSeconds(action.RepeatDelay.Value);
            }
        }
    }

    #endregion

    #region DoCameraShakeV2, V3, V4 and RepeatingV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV2 action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the shake as the action makes it. Uncopied, the Savage Beastfly's wall
    /// slam (and every other boss's later-version shake: 775 actions in the room dumps) shook only the scene host's
    /// screen.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV2 action) =>
        ShakeLater(action, action.Camera, action.Profile, action.Target, action.MaxCameraDistance, action.DoFreeze, true,
            action.Delay, action.CancelOnExit);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV3 action) => true;

    /// <summary>Applies network data to the FSM action: as V2, with no shake for something off this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV3 action) {
        var visible = action.VisibleRenderer.GetSafe(action);
        if (visible != null && visible.GetComponent<Renderer>() is { } renderer && !renderer.isVisible) {
            return;
        }

        ShakeLater(action, action.Camera, action.Profile, null, null, action.DoFreeze, action.Vibrate.Value, action.Delay,
            action.cancelOnExit);
    }

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV4 action) => true;

    /// <summary>Applies network data to the FSM action: as V2, with or without vibration.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV4 action) =>
        ShakeLater(action, action.Camera, action.Profile, action.Target, action.MaxCameraDistance, action.DoFreeze,
            action.vibrate.Value, action.Delay, action.CancelOnExit);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeatingV2 action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a shake after its delay and then every repeat delay until the host's FSM
    /// leaves the state, as DoCameraShakeRepeating's copy, with or without vibration.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeatingV2 action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();
        return;

        IEnumerator Repeat() {
            if (action.Delay.Value > 0f) {
                yield return new WaitForSeconds(action.Delay.Value);
            }

            for (var i = 0; i < RepeatedShakesCap; i++) {
                Shake(camera, profile, action, action.Target, action.MaxCameraDistance, action.DoFreeze.Value,
                    action.vibrate.Value);
                if (action.RepeatDelay.Value <= 0f) {
                    yield break;
                }

                yield return new WaitForSeconds(action.RepeatDelay.Value);
            }
        }
    }

    /// <summary>
    /// A copied shake of the later versions: after its delay (none if its state ends first and it cancels on exit),
    /// in range of its target if it has a range, else this player's camera shakes.
    /// </summary>
    private static void ShakeLater(FsmStateAction action, FsmObject cameraField, FsmObject profileField,
        FsmOwnerDefault? target, FsmVector2? range, FsmBool doFreeze, bool vibrate, FsmFloat delay, bool cancelOnExit) {
        if (cameraField.Value is not CameraManagerReference camera || profileField.Value is not CameraShakeProfile profile) {
            return;
        }

        var shook = false;
        Coroutine? routine = null;
        if (delay.Value <= 0f) {
            Shake(camera, profile, action, target, range, doFreeze.Value, vibrate);
            shook = true;
        } else {
            routine = MonoBehaviourUtil.Instance.StartCoroutine(Later());
        }

        // (coop) on the scene host's leaving of the state: a shake still to come never comes, and one that goes on (a
        // looping rumble) ends, as the action's own OnExit cancels it once it shook
        if (cancelOnExit) {
            new ActionInState {
                Fsm = action.Fsm, StateName = action.State.Name, Coroutine = routine!,
                ExitAction = () => { if (shook) camera.CancelShake(profile); }
            }.Register();
        }

        IEnumerator Later() {
            yield return new WaitForSeconds(delay.Value);

            Shake(camera, profile, action, target, range, doFreeze.Value, vibrate);
            shook = true;
        }
    }

    /// <summary>One shake, in range of the action's target as the game's later shakes do it, if it has a range.</summary>
    private static void Shake(CameraManagerReference camera, CameraShakeProfile profile, FsmStateAction action,
        FsmOwnerDefault? target, FsmVector2? range, bool doFreeze, bool vibrate) {
        var aimed = target?.GetSafe(action);
        if (range is { IsNone: false } && aimed != null) {
            camera.DoShakeInRange(profile, action.Owner, range.Value, aimed.transform.position, doFreeze, vibrate);
        } else {
            camera.DoShake(profile, action.Owner, doFreeze, vibrate);
        }
    }

    #endregion

    #region FadeNestedFadeGroup

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroup action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the group fades as the scene host's (the action fades it with the group's
    /// own routine). Uncopied, the Phantom's Final Fog, switched on and faded in over 5 s at her last phase, stayed
    /// see-through for the friend while the host's arena filled with fog (2,561 such fades in the room dumps).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroup action) => action.OnEnter();

    /// <summary>Builds network data from <see cref="FadeNestedFadeGroupV2"/>.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroupV2 action) => true;

    /// <summary>Applies network data to <see cref="FadeNestedFadeGroupV2"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroupV2 action) => action.OnEnter();

    /// <summary>Builds network data from <see cref="FadeNestedFadeGroupV3"/>.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroupV3 action) => true;

    /// <summary>Applies network data to <see cref="FadeNestedFadeGroupV3"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroupV3 action) => action.OnEnter();

    #endregion

    #region CancelCameraShake

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CancelCameraShake action) => true;

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, CancelCameraShake action) => action.OnEnter();

    #endregion

    #region SimulateDeath

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeath action) =>
        true;

    /// <summary>
    /// Applies network data to the FSM action: the copy shows the death's effects (its sound, the camera shake when it
    /// is on screen, its blood), not its corpse or the journal's kill (the scene host's game makes those, and the save
    /// is the host's). A summoned enemy that its boss takes back dies so (the Savage Beastfly's bugs), and the Widow's
    /// and Garmond's staggers: uncopied, the friend heard no death and felt no shake (865 such actions in the room
    /// dumps, with the two below).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeath action) =>
        EmitDeathEffects(data, TargetOf(action.Fsm, action.target));

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data,
        EnemyDeathEffectsRegular.SimulateDeathNoCorpse action) => true;

    /// <summary>Applies network data to the FSM action: as <see cref="EnemyDeathEffectsRegular.SimulateDeath"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data,
        EnemyDeathEffectsRegular.SimulateDeathNoCorpse action) => EmitDeathEffects(data, TargetOf(action.Fsm, action.Target));

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeathV2 action) =>
        true;

    /// <summary>Applies network data to the FSM action: as <see cref="EnemyDeathEffectsRegular.SimulateDeath"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeathV2 action) =>
        EmitDeathEffects(data, TargetOf(action.Fsm, action.Target));

    private static readonly System.Reflection.MethodInfo? EmitEffectsMethod = typeof(EnemyDeathEffects).GetMethod(
        "EmitEffects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    );

    /// <summary>The death effects of a copy, without a corpse (EnemyDeathEffects.EmitEffects).</summary>
    private static void EmitDeathEffects(EntityNetworkData? data, GameObject? target) {
        // a start-up state's action comes with no data (EntityInitializer, for every copy, the scene host's too):
        // skipped, or it would play in every game
        if (data == null) {
            return;
        }

        var effects = target == null ? null : target.GetComponent<EnemyDeathEffectsRegular>();
        if (effects != null) {
            EmitEffectsMethod?.Invoke(effects, [null]);
        }
    }

    #endregion

    #region ScreenFlash

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScreenFlash action) => true;

    /// <summary>Applies network data to the FSM action: the same flash on this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ScreenFlash action) => action.OnEnter();

    #endregion

    #region ScreenFlashTrobbio

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScreenFlashTrobbio action) => true;

    /// <summary>Applies network data to the FSM action: Trobbio's bomb flash on this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ScreenFlashTrobbio action) => action.OnEnter();

    #endregion

    #region PlayRandomAudioClipTable

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTable action) =>
        WritePick(data, action.Table.Value as RandomAudioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's sound from the table (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTable action) =>
        PlayWithPick(data, action.Table.Value as RandomAudioClipTable, action.OnEnter);

    /// <summary>Builds network data from the FSM action: the scene host's pick from the table.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTableV2 action) =>
        WritePick(data, action.Table.Value as RandomAudioClipTable);

    /// <summary>
    /// Applies network data to the FSM action: the scene host's sound from the table, as PlayRandomAudioClipTable.
    /// Uncopied, the friend heard none of Moorwing's flaps from it.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTableV2 action) =>
        PlayWithPick(data, action.Table.Value as RandomAudioClipTable, action.OnEnter);

    #endregion

    #region PlayAudioEvent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEvent action) => true;

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEvent action) =>
        ApplyAudioEventAction(action, stopOnExit: false);

    /// <summary>Builds network data from <see cref="PlayAudioEventV2"/>.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventV2 action) => true;

    /// <summary>Applies network data to <see cref="PlayAudioEventV2"/> and stops on exit if requested.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventV2 action) =>
        ApplyAudioEventAction(action, stopOnExit: action.stopOnExit.Value);

    /// <summary>Builds network data from <see cref="PlayAudioEventDelayed"/>.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventDelayed action) => true;

    /// <summary>Applies network data to <see cref="PlayAudioEventDelayed"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventDelayed action) =>
        ApplyAudioEventAction(action, stopOnExit: false);

    private static void ApplyAudioEventAction(PlayAudioEventBase action, bool stopOnExit) {
        action.OnEnter();
        if (stopOnExit) {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                ExitAction = action.OnExit
            }.Register();
        }
    }

    #endregion

    #region PlayAudioEventRandom

    /// <summary>
    /// Builds network data from the FSM action: Unity's random state just before the scene host's action picked its clip
    /// and pitch (they are picked inside the game's AudioEventRandom, which no other hook sees), or 2 when not known.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandom action) {
        if (!CopiesPick() || _lastEventRandom.Action != action || _lastEventRandom.Frame != Time.frameCount) {
            data.Packet.Write((byte) 2);
            return true;
        }

        data.Packet.Write((byte) 1);
        data.Packet.Write(_lastEventRandom.State);
        _lastEventRandom = default;
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: its spawn picks from the scene host's random state, so the same clip and
    /// pitch (SpawnAudioEventRandom). Each game picked its own, so the friend heard another of the Last Judge's move
    /// sounds than the host at the same moment.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandom action) {
        // a start-up state's action comes with no data (EntityInitializer, for every copy, the scene host's too):
        // skipped, or the sound would play in every game
        if (data == null) {
            return;
        }

        _replayEventRandom = data.Packet.ReadByte() == 1 ? (action, data.Packet.ReadString()) : default;
        try {
            action.OnEnter();
        } finally {
            _replayEventRandom = default;
        }
    }

    #endregion

    #region AudioPlayRandomVoiceFromTable

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTable action) =>
        WritePick(data, action.audioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's voice line (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTable action) =>
        PlayWithPick(data, action.audioClipTable, action.OnEnter);

    #endregion

    #region AudioPlayRandomVoiceFromTableV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTableV2 action) =>
        WritePick(data, action.audioClipTable.Value as RandomAudioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's voice line (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTableV2 action) =>
        PlayWithPick(data, action.audioClipTable.Value as RandomAudioClipTable, action.OnEnter);

    #endregion

    #region SetCorpsePrefab

    private static bool CanSetCorpsePrefab(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault targetField) {
        var target = TargetOf(fsm, targetField);
        if (target == null) {
            return false;
        }

        var owner = fsm.GameObject;
        // Unlike Replay's ActsBeyondOwner, never check corpsePrefab against EntityRegistry (corpse prefab names contain
        // enemy names like "Corpse Bay Pirate Bomber SelfDestruct").
        return owner == null || target == owner || target.transform.IsChildOf(owner.transform) ||
               !IsObjectInRegistry(target);
    }

    private static void ApplyCorpsePrefab(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault targetField,
        FsmGameObject prefabField, bool? recyclable = null) {
        if (!CanSetCorpsePrefab(fsm, targetField)) {
            return;
        }

        var target = TargetOf(fsm, targetField);
        var effects = target != null ? target.GetComponent<EnemyDeathEffects>() : null;
        if (effects == null) {
            return;
        }

        if (recyclable.HasValue) {
            effects.IsCorpseRecyclable = recyclable.Value;
        }

        effects.CorpsePrefab = TargetOf(fsm, prefabField);
    }

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCorpsePrefab action) =>
        CanSetCorpsePrefab(action.Fsm, action.target);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetCorpsePrefab action) =>
        ApplyCorpsePrefab(action.Fsm, action.target, action.corpsePrefab);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCorpsePrefabV2 action) {
        if (!CanSetCorpsePrefab(action.Fsm, action.Target)) {
            return false;
        }

        data.Packet.Write(action.IsCorpseRecyclable.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetCorpsePrefabV2 action) =>
        ApplyCorpsePrefab(action.Fsm, action.Target, action.CorpsePrefab, data.Packet.ReadBool());

    #endregion

    #region DoSurfaceWaterSplash

    /// <summary>Builds network data from the FSM action: SplashSurface is filled by host triggers, so send its path.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoSurfaceWaterSplash action) {
        var splasher = TargetOf(action.Fsm, action.Splasher);
        var surface = TargetOf(action.Fsm, action.SplashSurface);
        var region = surface != null ? surface.GetComponentInParent<SurfaceWaterRegion>() : null;
        if (splasher == null || region == null) {
            return false;
        }

        data.Packet.Write(PathOf(region.gameObject));
        data.Packet.Write(region.gameObject.name);
        data.Packet.Write((int) (DoSurfaceWaterSplash.SplashTypes) (object) action.SplashType.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoSurfaceWaterSplash action) {
        var path = data.Packet.ReadString();
        var name = data.Packet.ReadString();
        var splashType = (DoSurfaceWaterSplash.SplashTypes) data.Packet.ReadInt();
        var splasher = TargetOf(action.Fsm, action.Splasher);
        if (splasher == null) {
            return;
        }

        var region = (!string.IsNullOrEmpty(path) ? FindByPath(path)?.GetComponent<SurfaceWaterRegion>() : null) ??
                     ClosestWaterRegion(splasher.transform.position, name);
        if (region == null) {
            return;
        }

        switch (splashType) {
            case DoSurfaceWaterSplash.SplashTypes.In:
                region.DoSplashIn(splasher.transform, isBigSplash: false, playSound: true);
                break;
            case DoSurfaceWaterSplash.SplashTypes.Out:
                region.DoSplashOut(splasher.transform, Vector2.zero, playSound: true);
                break;
        }
    }

    private static SurfaceWaterRegion? ClosestWaterRegion(Vector3 position, string name) {
        SurfaceWaterRegion? best = null;
        var bestExact = false;
        var bestDistSq = float.PositiveInfinity;
        foreach (var region in Object.FindObjectsByType<SurfaceWaterRegion>(FindObjectsInactive.Include,
                     FindObjectsSortMode.None)) {
            var exact = region.gameObject.name == name;
            var distSq = (region.transform.position - position).sqrMagnitude;
            if (best == null || (exact && !bestExact) || (exact == bestExact && distSq < bestDistSq)) {
                best = region;
                bestExact = exact;
                bestDistSq = distSq;
            }
        }

        return best;
    }

    #endregion

    #region SendEventToRegister

    /// <summary>The game's register of listeners per event (EventRegister._eventRegister), for a stage-only send.</summary>
    private static readonly System.Reflection.FieldInfo? RegisterListeners =
        HarmonyLib.AccessTools.Field(typeof(EventRegister), "_eventRegister");

    /// <summary>Builds network data from the FSM action (<see cref="RegisterEventRules"/>).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventToRegister action) =>
        RegisterEventRules.Replays(action.eventName.Value);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventToRegister action) =>
        SendRegisterEvent(action.eventName.Value);

    /// <summary>Builds network data from the FSM action (<see cref="RegisterEventRules"/>).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterV2 action) =>
        RegisterEventRules.Replays(action.EventName.Value);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterV2 action) =>
        SendRegisterEvent(action.EventName.Value, TargetOf(action.Fsm, action.ExcludeTarget));

    /// <summary>Builds network data from the FSM action (<see cref="RegisterEventRules"/>).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterOnExit action) =>
        RegisterEventRules.Replays(action.EventName.Value);

    /// <summary>Applies network data to the FSM action: sent when the scene host's FSM leaves the state.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterOnExit action) {
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => {
                if (action.Fsm == null || !action.Fsm.GameObject) {
                    return;
                }

                SendRegisterEvent(action.EventName.Value, TargetOf(action.Fsm, action.ExcludeTarget));
            }
        }.Register();
    }

    /// <summary>Builds network data from the FSM action (<see cref="RegisterEventRules"/>).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterDelay action) {
        if (!RegisterEventRules.Replays(action.EventName.Value)) {
            return false;
        }

        data.Packet.Write(action.delay.IsNone ? 0f : action.delay.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventToRegisterDelay action) {
        var delay = data.Packet.ReadFloat();
        var name = action.EventName.Value;
        if (delay <= 0f) {
            SendRegisterEvent(name, TargetOf(action.Fsm, action.ExcludeTarget));
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelaySend())
        }.Register();

        IEnumerator DelaySend() {
            yield return new WaitForSeconds(delay);
            if (action.Fsm == null || !action.Fsm.GameObject) {
                yield break;
            }

            SendRegisterEvent(name, TargetOf(action.Fsm, action.ExcludeTarget));
        }
    }

    /// <summary>
    /// Delivers a proven event to every listener as before; (Silkbound 0.3.27) any other to this game's stage
    /// listeners only: room objects that are no enemy (an enemy follows its own scene host, and a listener may switch
    /// its FSM on) and not this game's hero or anything kept between rooms.
    /// </summary>
    private static void SendRegisterEvent(string name, GameObject? excludeTarget = null) {
        if (RegisterEventRules.ToEveryListener(name)) {
            EventRegister.SendEvent(name, excludeTarget);
            return;
        }

        if (RegisterListeners?.GetValue(null) is not Dictionary<int, List<EventRegister>> all ||
            !all.TryGetValue(EventRegister.GetEventHashCode(name), out var listeners)) return;
        var hero = HeroController.SilentInstance ? HeroController.SilentInstance.transform : null;
        foreach (var listener in new List<EventRegister>(listeners)) {  // a listener may unsubscribe as it receives
            if (listener == null) continue;
            var go = listener.gameObject;
            if (excludeTarget != null && go == excludeTarget) continue;
            if (!go.scene.IsValid() || go.scene.name == "DontDestroyOnLoad") continue;
            if (hero != null && go.transform.IsChildOf(hero)) continue;
            if (InEntity(go.transform)) continue;
            listener.ReceiveEvent();
        }
    }

    /// <summary>Whether an object is an SSMP entity or one of its parts.</summary>
    private static bool InEntity(Transform t) {
        for (; t != null; t = t.parent) {
            if (IsObjectInRegistry(t.gameObject)) return true;
        }

        return false;
    }

    #endregion
}
