using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region SetFsmBool

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmBool action) {
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == action.Fsm.GameObject) {
            return false;
        }

        var setValue = action.setValue.Value;
        data.Packet.Write(setValue);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmBool action) {
        var setValue = data.Packet.ReadBool();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmBool = fsm.FsmVariables.FindFsmBool(action.variableName.Value);

        fsmBool?.Value = setValue;
    }

    #endregion

    #region SetFsmInt

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmInt action) {
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == action.Fsm.GameObject) {
            return false;
        }

        var setValue = action.setValue.Value;
        data.Packet.Write(setValue);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmInt action) {
        var setValue = data.Packet.ReadInt();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmInt = fsm.FsmVariables.GetFsmInt(action.variableName.Value);

        fsmInt?.Value = setValue;
    }

    #endregion

    #region SetFsmFloat

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmFloat action) {
        // TODO: if action.setValue can be a reference, make sure to network it
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != action.Fsm.GameObject;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmFloat action) {
        if (action.setValue == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmFloat = fsm.FsmVariables.GetFsmFloat(action.variableName.Value);

        fsmFloat?.Value = action.setValue.Value;
    }

    #endregion

    #region SetFsmString

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmString action) {
        // TODO: if action.setValue can be a reference, make sure to network it
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != action.Fsm.GameObject;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmString action) {
        if (action.setValue == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmString = fsm.FsmVariables.GetFsmString(action.variableName.Value);
        if (fsmString == null) {
            return;
        }

        fsmString.Value = action.setValue.Value;
    }

    #endregion

    #region SendEventByName

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByName action) {
        if (action.eventTarget.gameObject.GameObject.Value == action.Fsm.GameObject.gameObject) return false;
        WritePickedTarget(data, action.eventTarget);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByName action) {
        ReadPickedTarget(data, action.eventTarget);
        if (action.delay.Value < 1.0 / 1000.0) {
            SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
        } else {
            // We need to delay the event sending ourselves, because the FSM that we are executing in is not enabled
            // The usual implementation of SendEventByName will thus not work
            MonoBehaviourUtil.Instance.StartCoroutine(DelayEvent());

            IEnumerator DelayEvent() {
                yield return new WaitForSeconds(action.delay.Value);

                SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
            }
        }
    }

    /// <summary>
    /// Send a copied FSM event. The copy is made before its original's start-up has run, so an FSM variable that
    /// start-up fills with a scene object (the Dock Guard Slasher's "Boss Scene", where it sends LAVA START and its
    /// calls for minions and the Thrower) is empty on the copy: such a target is taken from the original's FSM, so the
    /// other players' arena moves on with the scene host's.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static void SendCopiedEvent(HutongGames.PlayMaker.Fsm fsm, FsmEventTarget eventTarget, string eventName) {
        if (eventTarget.target is FsmEventTarget.EventTarget.GameObject or FsmEventTarget.EventTarget.GameObjectFSM &&
            eventTarget.gameObject != null) {
            TargetOf(fsm, eventTarget.gameObject);
        }

        fsm.Event(eventTarget, eventName);
    }

    /// <summary>
    /// (Silkbound 0.3.27) The room object an event goes to when its FSM picked it into a variable first (Grand Mother
    /// Silk's FindClosest of a spike floor, her GetRandomChild of a strand pattern, a random hand): a copy never runs
    /// the pick, so its variable held nothing or the start-up's object, and the other players' spikes never rose. The
    /// scene host's pick goes with the event by its place in the room (<see cref="ScenePath"/>); "" for none, an enemy
    /// (which follows its own scene host) or an object outside the room.
    /// </summary>
    private static void WritePickedTarget(EntityNetworkData data, FsmEventTarget eventTarget) {
        var picked = eventTarget.target is FsmEventTarget.EventTarget.GameObject or FsmEventTarget.EventTarget.GameObjectFSM &&
                     eventTarget.gameObject is { OwnerOption: OwnerDefaultOption.SpecifyGameObject, GameObject.UseVariable: true }
            ? eventTarget.gameObject.GameObject.Value
            : null;
        data.Packet.Write(picked != null && !IsObjectInRegistry(picked) ? PathOf(picked) : "");
    }

    /// <summary>The scene host's pick, read with the event, put in the copy's variable (see WritePickedTarget).</summary>
    private static void ReadPickedTarget(EntityNetworkData data, FsmEventTarget eventTarget) {
        var path = data.Packet.ReadString();
        if (path != "" && FindByPath(path) is { } found) eventTarget.gameObject.GameObject.Value = found;
    }

    /// <summary>A room object's place in its scene (<see cref="ScenePath"/>), or "" for one outside a room.</summary>
    private static string PathOf(GameObject gameObject) {
        var scene = gameObject.scene;
        if (!scene.IsValid() || scene.name == "DontDestroyOnLoad") return "";
        var steps = new List<(string, int)>();
        for (var t = gameObject.transform; t != null; t = t.parent) {
            var siblings = t.parent != null
                ? Enumerable.Range(0, t.parent.childCount).Select(t.parent.GetChild)
                : scene.GetRootGameObjects().Select(g => g.transform);
            steps.Add((t.name, ScenePath.NthOf(siblings, t, s => s.name)));
        }

        steps.Reverse();
        return ScenePath.Join(scene.name, steps);
    }

    /// <summary>The object at a path in this game's loaded scene of that name, or null.</summary>
    private static GameObject? FindByPath(string path) {
        if (ScenePath.Split(path) is not { } split) return null;
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(split.Scene);
        if (!scene.IsValid() || !scene.isLoaded) return null;
        Transform? at = null;
        foreach (var (name, nth) in split.Steps) {
            var nodes = at != null
                ? Enumerable.Range(0, at.childCount).Select(at.GetChild)
                : scene.GetRootGameObjects().Select(g => g.transform);
            at = ScenePath.Pick(nodes, name, nth, t => t.name);
            if (at == null) return null;
        }

        return at != null ? at.gameObject : null;
    }

    /// <summary>
    /// The object a copy's action aims at. A variable that is empty on the copy is filled from the original's FSM
    /// first (the copy is made before the original's start-up fills such variables with scene objects).
    /// </summary>
    private static GameObject? TargetOf(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault target) =>
        target.OwnerOption == OwnerDefaultOption.UseOwner ? fsm.GameObject : TargetOf(fsm, target.GameObject);

    /// <summary>The object a copy's object variable holds, filled from the original's FSM as above.</summary>
    private static GameObject? TargetOf(HutongGames.PlayMaker.Fsm fsm, FsmGameObject? variable) {
        if (variable is { UseVariable: true, Value: null } &&
            Entity.OriginalOf(fsm.GameObject) is { } original &&
            original.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == fsm.Name) is { } originalFsm &&
            originalFsm.FsmVariables.FindFsmGameObject(variable.Name)?.Value is { } found) {
            variable.Value = found;
        }

        return variable?.Value;
    }

    #endregion

    #region SendEventByNameOnExit

    /// <summary>
    /// (coop) Builds network data from the FSM action, on its state's first update in the scene host's game (it has no
    /// OnEnter): the pick of its target, as SendEventByName's.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByNameOnExit action) {
        if (action.eventTarget.gameObject.GameObject.Value == action.Fsm.GameObject.gameObject) return false;
        WritePickedTarget(data, action.eventTarget);
        return true;
    }

    /// <summary>
    /// (coop) Applies network data to the FSM action: its event sent when the scene host's FSM leaves the state, as the
    /// game's own OnExit sends it. A copy's FSM is off, so the send was lost: the Cogwork Dancers' second roar made its
    /// Roar Wave Emitter Extra in the other games and its ROAR WAVE END never came, so its rays stayed on all fight.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByNameOnExit action) {
        ReadPickedTarget(data, action.eventTarget);
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value)
        }.Register();
    }

    #endregion

    #region SendEventByNameV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByNameV2 action) {
        if (action.eventTarget.gameObject.GameObject.Value == action.Fsm.GameObject.gameObject) return false;
        WritePickedTarget(data, action.eventTarget);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByNameV2 action) {
        ReadPickedTarget(data, action.eventTarget);
        if (action.delay.Value < 1.0 / 1000.0) {
            SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
        } else {
            // We need to delay the event sending ourselves, because the FSM that we are executing in is not enabled
            // The usual implementation of SendEventByNameV2 will thus not work
            MonoBehaviourUtil.Instance.StartCoroutine(DelayEvent());

            IEnumerator DelayEvent() {
                yield return new WaitForSeconds(action.delay.Value);

                SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
            }
        }
    }

    #endregion

    #region SendHealthManagerDeathEvent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendHealthManagerDeathEvent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendHealthManagerDeathEvent action) {
        var gameObject = action.target.OwnerOption == OwnerDefaultOption.UseOwner
            ? action.Owner
            : action.target.GameObject.Value;

        if (gameObject == null) {
            return;
        }

        var healthManager = gameObject.GetComponent<HealthManager>();
        if (healthManager == null) {
            return;
        }

        healthManager.SendDeathEvent();
    }

    #endregion
}
