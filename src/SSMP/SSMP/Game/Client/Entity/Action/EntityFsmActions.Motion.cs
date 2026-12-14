using System;
using System.Collections;
using System.Runtime.CompilerServices;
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
    #region SetScale

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == action.Fsm.GameObject) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            return false;
        }

        var scale = action.vector.IsNone ? gameObject.transform.localScale : action.vector.Value;
        if (!action.x.IsNone) {
            scale.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            scale.y = action.y.Value;
        }

        if (!action.z.IsNone) {
            scale.z = action.z.Value;
        }

        data.Packet.Write(scale.x);
        data.Packet.Write(scale.y);
        data.Packet.Write(scale.z);

        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action. (coop) One that sets the scale every frame is set again each frame its
    /// variables have moved on the copy (the scene host's FSM floats reach it: an eased Sickle Scale), until the state
    /// ends (ScaleFollow).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        Vector3? sent = data == null
            ? null
            : new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );
        if (gameObject == null) {
            return;
        }

        var scale = sent ?? Read();

        gameObject.transform.localScale = scale;

        if (!action.everyFrame || !ScaleFollow.Follows()) {
            return;
        }

        var last = Read();
        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        return;

        // only when moved, so a variable no replay moves never writes over the scale the scene host sent
        void Follow() {
            if (gameObject == null) {
                // its object gone mid-state (a death, the room left): the state's end may never come here
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
                return;
            }

            var now = Read();
            if (!ScaleFollow.Changed(last.x, now.x) && !ScaleFollow.Changed(last.y, now.y) &&
                !ScaleFollow.Changed(last.z, now.z)) {
                return;
            }

            last = now;
            gameObject.transform.localScale = now;
        }

        // As the action does it
        Vector3 Read() {
            var read = action.vector.IsNone ? gameObject.transform.localScale : action.vector.Value;

            if (!action.x.IsNone) {
                read.x = action.x.Value;
            }

            if (!action.y.IsNone) {
                read.y = action.y.Value;
            }

            if (!action.z.IsNone) {
                read.z = action.z.Value;
            }

            return read;
        }
    }

    #endregion

    #region SetVelocity2d

#pragma warning disable CS0618 // Type or member is obsolete

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetVelocity2d action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetVelocity2d network data, but entity is in registry");
            return false;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return false;
        }

        var vector = action.vector.IsNone ? rigidbody.velocity : action.vector.Value;
        if (!action.x.IsNone) {
            vector.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            vector.y = action.y.Value;
        }

        data.Packet.Write(vector.x);
        data.Packet.Write(vector.y);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetVelocity2d action) {
        var vector = new Vector2(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        rigidbody.velocity = vector;
    }

    #endregion

    #region SetPosition

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPosition action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        Vector3 vector3;
        if (!action.vector.IsNone) {
            vector3 = action.vector.Value;
        } else {
            vector3 = action.space == Space.World ? gameObject.transform.position : gameObject.transform.localPosition;
        }

        if (!action.x.IsNone) {
            vector3.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            vector3.y = action.y.Value;
        }

        if (!action.z.IsNone) {
            vector3.z = action.z.Value;
        }

        data.Packet.Write(vector3.x);
        data.Packet.Write(vector3.y);
        data.Packet.Write(vector3.z);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPosition action) {
        Vector3 vector3;

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);

        if (data == null) {
            if (gameObject == null) {
                return;
            }

            if (!action.vector.IsNone) {
                vector3 = action.vector.Value;
            } else {
                vector3 = action.space == Space.World
                    ? gameObject.transform.position
                    : gameObject.transform.localPosition;
            }

            if (!action.x.IsNone) {
                vector3.x = action.x.Value;
            }

            if (!action.y.IsNone) {
                vector3.y = action.y.Value;
            }

            if (!action.z.IsNone) {
                vector3.z = action.z.Value;
            }
        } else {
            vector3 = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );

            if (gameObject == null) {
                return;
            }
        }

        if (action.space == Space.World) {
            gameObject.transform.position = vector3;
        } else {
            gameObject.transform.localPosition = vector3;
        }
    }

    #endregion

    #region SetPositionToObject

    /// <summary>Builds network data from the FSM action: where the object ended up (the game has run it already).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionToObject action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        var position = gameObject.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the object goes where the scene host's went, or without data (a start-up
    /// state) to its target as the action puts it. One that follows its target every frame follows the copy's target
    /// until the state ends.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPositionToObject action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (data == null) {
            Follow();
        } else {
            var position = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
            if (gameObject != null) {
                gameObject.transform.position = position;
            }
        }

        if (!action.everyFrame || gameObject == null) {
            return;
        }

        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        // As the action does it
        void Follow() {
            if (gameObject == null || action.targetObject.IsNone || action.targetObject.Value == null) {
                return;
            }

            var position = action.targetObject.Value.transform.position;
            if (!action.xOffset.IsNone) {
                position.x += action.xOffset.Value;
            }

            if (!action.yOffset.IsNone) {
                position.y += action.yOffset.Value;
            }

            if (!action.zOffset.IsNone) {
                position.z += action.zOffset.Value;
            }

            if (action.overrideZ != null && !action.overrideZ.IsNone) {
                position.z = action.overrideZ.Value;
            }

            gameObject.transform.position = position;
        }
    }

    #endregion

    #region SetPositionToObject2D

    /// <summary>
    /// Builds network data from the FSM action: where the object ended up (the game has run it already). Not for an
    /// enemy, whose place SSMP sends anyway.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionToObject2D action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null || IsObjectInRegistry(gameObject)) {
            return false;
        }

        var position = gameObject.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the object goes where the scene host's went (keeping its own z), or
    /// without data (a start-up state) to its target as the action puts it. The Dock Guard Slasher puts the room's
    /// Projectile in his hand before he throws it; uncopied, the friend's game threw it from wherever it had stopped, up
    /// to 24 units off. One that follows its target every frame follows the copy's target until the state ends.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPositionToObject2D action) {
        var gameObject = TargetOf(action.Fsm, action.gameObject);
        if (data == null) {
            Follow();
        } else {
            var x = data.Packet.ReadFloat();
            var y = data.Packet.ReadFloat();
            if (gameObject != null) {
                gameObject.transform.position = new Vector3(x, y, gameObject.transform.position.z);
            }
        }

        if (!action.everyFrame || gameObject == null) {
            return;
        }

        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        // As the action does it
        void Follow() {
            if (gameObject == null || action.targetObject.IsNone || action.targetObject.Value == null) {
                return;
            }

            var target = action.targetObject.Value.transform.position;
            gameObject.transform.position = new Vector3(
                target.x + (action.xOffset.IsNone ? 0f : action.xOffset.Value),
                target.y + (action.yOffset.IsNone ? 0f : action.yOffset.Value),
                gameObject.transform.position.z
            );
        }
    }

    #endregion

    #region MatchScaleSign

    /// <summary>
    /// Builds network data from the FSM action: the scale its target ended up with. Not for the FSM's own object or an
    /// enemy, whose facing SSMP sends anyway.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MatchScaleSign action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        var scale = target.transform.localScale;
        data.Packet.Write(scale.x);
        data.Packet.Write(scale.y);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the target faces as the scene host's (the Slasher's Projectile flies the
    /// way it faces), or without data (a start-up state) matches its object's facing as the action does.
    /// shortcut: an EveryFrame match is applied once, at the state's start; follow it each frame if a boss needs that.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, MatchScaleSign action) {
        var target = TargetOf(action.Fsm, action.Target);
        Vector3 scale;
        if (data != null) {
            scale = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), 0f);
        } else if (target != null && action.MatchTo.Value != null) {
            var own = target.transform.lossyScale;
            var to = action.MatchTo.Value.transform.lossyScale;
            scale = target.transform.localScale;
            if (own.x * to.x < 0f) scale.x = -scale.x;
            if (own.y * to.y < 0f) scale.y = -scale.y;
        } else {
            return;
        }

        if (target != null) {
            target.transform.localScale = new Vector3(scale.x, scale.y, target.transform.localScale.z);
        }
    }

    #endregion

    #region SetRotation

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetRotation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetPosition network data, but entity is in registry");
            return false;
        }

        Vector3 vector3;
        if (action.quaternion.IsNone) {
            if (action.vector.IsNone) {
                vector3 = action.space == Space.Self
                    ? gameObject.transform.localEulerAngles
                    : gameObject.transform.eulerAngles;
            } else {
                vector3 = action.vector.Value;
            }
        } else {
            vector3 = action.quaternion.Value.eulerAngles;
        }

        if (!action.xAngle.IsNone) {
            vector3.x = action.xAngle.Value;
        }

        if (!action.yAngle.IsNone) {
            vector3.y = action.yAngle.Value;
        }

        if (!action.zAngle.IsNone) {
            vector3.z = action.zAngle.Value;
        }

        data.Packet.Write(vector3.x);
        data.Packet.Write(vector3.y);
        data.Packet.Write(vector3.z);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetRotation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);

        Vector3 euler;
        if (data == null) {
            // Host path: read current state from the FSM action.
            if (gameObject == null) return;

            if (!action.quaternion.IsNone) {
                euler = action.quaternion.Value.eulerAngles;
            } else if (!action.vector.IsNone) {
                euler = action.vector.Value;
            } else {
                euler = action.space == Space.Self
                    ? gameObject.transform.localEulerAngles
                    : gameObject.transform.eulerAngles;
            }

            if (!action.xAngle.IsNone) euler.x = action.xAngle.Value;
            if (!action.yAngle.IsNone) euler.y = action.yAngle.Value;
            if (!action.zAngle.IsNone) euler.z = action.zAngle.Value;
        } else {
            // Client path: always consume packet bytes to keep the stream in sync,
            // even if the target object is gone.
            euler = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );

            if (gameObject == null) return;
        }

        if (action.space == Space.Self) {
            gameObject.transform.localEulerAngles = euler;
        } else {
            gameObject.transform.eulerAngles = euler;
        }
    }

    #endregion

    #region SetBoxCollider2DSizeVector

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetBoxCollider2DSizeVector action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetBoxCollider2DSizeVector action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject1);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<BoxCollider2D>();
        if (collider == null) {
            return;
        }

        if (!action.size.IsNone) {
            collider.size = action.size.Value;
        }

        if (!action.offset.IsNone) {
            collider.offset = action.offset.Value;
        }
    }

    #endregion

    #region SetVelocityAsAngle

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetVelocityAsAngle action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetVelocityAsAngle network data, but entity is in registry");
            return false;
        }

        data.Packet.Write(action.speed.Value);
        data.Packet.Write(action.angle.Value);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetVelocityAsAngle action) {
        var speed = data.Packet.ReadFloat();
        var angle = data.Packet.ReadFloat();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        var x = speed * Mathf.Cos(angle * ((float) System.Math.PI / 180f));
        var y = speed * Mathf.Sin(angle * ((float) System.Math.PI / 180f));

        rigidbody.velocity = new Vector2(x, y);
    }

    #endregion

    #region iTweenMoveBy

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, iTweenMoveBy action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, iTweenMoveBy action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var id = action.itweenID;

        var args = new Hashtable {
            { "amount", action.vector.IsNone ? Vector3.zero : action.vector.Value }, {
                action.speed.IsNone ? "time" : "speed",
                (float) (action.speed.IsNone
                    ? (action.time.IsNone ? 1.0 : action.time.Value)
                    : (double) action.speed.Value)
            },
            { "delay", (float) (action.delay.IsNone ? 0.0 : (double) action.delay.Value) },
            { "easetype", action.easeType },
            { "looptype", action.loopType },
            { "oncomplete", "iTweenOnComplete" },
            { "oncompleteparams", id },
            { "onstart", "iTweenOnStart" },
            { "onstartparams", id },
            { "ignoretimescale", !action.realTime.IsNone && action.realTime.Value },
            { "space", action.space },
            { "name", action.id.IsNone ? "" : (object) action.id.Value }, {
                "axis",
                action.axis == iTweenFsmAction.AxisRestriction.none
                    ? ""
                    : Enum.GetName(typeof(iTweenFsmAction.AxisRestriction), action.axis) ?? ""
            }
        };

        if (!action.orientToPath.IsNone) {
            args.Add("orienttopath", action.orientToPath.Value);
        }

        if (!action.lookAtObject.IsNone) {
            args.Add(
                "looktarget",
                action.lookAtVector.IsNone
                    ? action.lookAtObject.Value.transform.position
                    : action.lookAtObject.Value.transform.position + action.lookAtVector.Value
            );
        } else if (!action.lookAtVector.IsNone) {
            args.Add("looktarget", action.lookAtVector.Value);
        }

        if (!action.lookAtObject.IsNone || !action.lookAtVector.IsNone) {
            args.Add("looktime", (float) (action.lookTime.IsNone ? 0.0 : (double) action.lookTime.Value));
        }

        action.itweenType = "move";

        iTween.MoveBy(gameObject, args);
    }

    #endregion

    #region ScaleTo

    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScaleTo action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) return false;
        data.Packet.Write(action.target.Value.x);
        data.Packet.Write(action.target.Value.y);
        data.Packet.Write(action.target.Value.z);
        data.Packet.Write(action.duration.Value);
        data.Packet.Write(action.delay.Value);
        data.Packet.Write((byte) action.curve);
        return true;
    }

    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, ScaleTo action) {
        var end = data == null ? action.target.Value
            : new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var duration = data?.Packet.ReadFloat() ?? action.duration.Value;
        var delay = data?.Packet.ReadFloat() ?? action.delay.Value;
        var curve = data == null ? (int) action.curve : data.Packet.ReadByte();
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || !ScaleTween.ReplaysScaleTo()) return;
        var start = target.transform.localScale;
        var elapsed = 0f;
        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();
        Follow();
        return;

        // The disabled copy's FSM never runs ScaleTo.OnUpdate; stop its replay with the source state.
        void Follow() {
            if (target == null) {
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
                return;
            }
            elapsed += Time.deltaTime;
            target.transform.localScale = Vector3.Lerp(start, end, ScaleTween.Progress(elapsed, delay, duration, curve));
            if (elapsed >= delay + duration) MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
        }
    }

    #endregion

    #region iTweenScaleTo

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, iTweenScaleTo action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            return false;
        }

        return action.loopType == iTween.LoopType.none;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, iTweenScaleTo action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var vector = action.vectorScale.IsNone ? Vector3.zero : action.vectorScale.Value;

        if (!action.transformScale.IsNone && action.transformScale.Value) {
            vector = action.transformScale.Value.transform.localScale + vector;
        }

        var id = action.itweenID;

        iTween.ScaleTo(
            gameObject, iTween.Hash(
                "scale",
                vector,
                "name",
                action.id.IsNone ? "" : action.id.Value,
                action.speed.IsNone ? "time" : "speed",
                (float) (action.speed.IsNone
                    ? action.time.IsNone ? 1.0 : action.time.Value
                    : (double) action.speed.Value),
                "delay",
                (float) (action.delay.IsNone ? 0.0 : (double) action.delay.Value),
                "easetype",
                action.easeType,
                "looptype",
                action.loopType,
                "oncomplete",
                "iTweenOnComplete",
                "oncompleteparams",
                id,
                "onstart",
                "iTweenOnStart",
                "onstartparams",
                id,
                "ignoretimescale",
                (action.realTime.IsNone ? 0 : action.realTime.Value ? 1 : 0) > 0
            )
        );
    }

    #endregion

    #region SetGravity2dScale

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetGravity2dScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetGravity2dScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidBody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidBody == null) {
            return;
        }

        rigidBody.gravityScale = action.gravityScale.Value;
    }

    #endregion

    #region SetCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetCollider network data, but entity is in registry");
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        // (coop) every collider of the object, as the game's own, and put back when the scene host leaves the state if the
        // action says so (resetOnExit): a boss's slash box switched on for its attack stayed on in the other games (an
        // unseen blade hit them after it), and a body box switched off for a move left the copy unhittable
        var active = data == null ? action.active.Value : data.Packet.ReadBool();
        SetColliders(gameObject.GetComponents<Collider2D>(), active);
        if (action.resetOnExit) {
            new ActionInState {
                Fsm = action.Fsm, StateName = action.State.Name,
                ExitAction = () => { if (gameObject != null) SetColliders(gameObject.GetComponents<Collider2D>(), !active); }
            }.Register();
        }
    }

    private static void SetColliders(Collider2D[] colliders, bool enabled) {
        foreach (var collider in colliders) collider.enabled = enabled;
    }

    #endregion

    #region SetCircleCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCircleCollider action) {
        if (action.gameObject == null) {
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetCircleCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<CircleCollider2D>();
        if (collider != null) {
            collider.enabled = data == null ? action.active.Value : data.Packet.ReadBool();
        }
    }

    #endregion

    #region SetPolygonCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPolygonCollider action) {
        if (action.gameObject == null) {
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPolygonCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<PolygonCollider2D>();
        var active = data == null ? action.active.Value : data.Packet.ReadBool();
        if (collider == null) return;

        collider.enabled = active;
        // (coop) put back when the scene host leaves the state, as the game's own (see SetCollider's)
        if (action.resetOnExit) {
            new ActionInState {
                Fsm = action.Fsm, StateName = action.State.Name,
                ExitAction = () => { if (collider != null) collider.enabled = !active; }
            }.Register();
        }
    }

    #endregion

    #region MoveLiftChain

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MoveLiftChain action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, MoveLiftChain action) {
        var go = action.target.GetSafe(action);
        if (go == null) {
            return;
        }

        var liftChain = go.GetComponent<LiftChain>();
        if (liftChain == null) {
            return;
        }

        action.Apply(liftChain);
    }

    #endregion

    #region StopLiftChain

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopLiftChain action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopLiftChain action) {
        var go = action.target.GetSafe(action);
        if (go == null) {
            return;
        }

        var liftChain = go.GetComponent<LiftChain>();
        if (liftChain == null) {
            return;
        }

        action.Apply(liftChain);
    }

    #endregion

    #region SetPositionToObject2DV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionToObject2DV2 action) {
        var gameObject = TargetOf(action.Fsm, action.gameObject);
        if (gameObject == null || gameObject == action.Fsm.GameObject || IsObjectInRegistry(gameObject)) {
            return false;
        }

        var active = action.active.IsNone || action.active.Value;
        if (!active && !action.everyFrame) {
            return false;
        }

        var target = TargetOf(action.Fsm, action.targetObject);
        var xOff = action.xOffset.IsNone ? 0f : action.xOffset.Value;
        var yOff = action.yOffset.IsNone ? 0f : action.yOffset.Value;
        var fallback = target != null
            ? new Vector2(target.transform.position.x + xOff, target.transform.position.y + yOff)
            : (Vector2) gameObject.transform.position;
        data.Packet.Write(active);
        data.Packet.Write(xOff);
        data.Packet.Write(yOff);
        WriteVec2(data, fallback);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetPositionToObject2DV2 action) {
        var active = data.Packet.ReadBool();
        var xOff = data.Packet.ReadFloat();
        var yOff = data.Packet.ReadFloat();
        var fallback = ReadVec2(data);
        if (!active) {
            return;
        }

        var gameObject = TargetOf(action.Fsm, action.gameObject);
        if (gameObject == null || gameObject == action.Fsm.GameObject || IsObjectInRegistry(gameObject)) {
            return;
        }

        Apply();
        if (!action.everyFrame) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();

        void Apply() {
            var target = TargetOf(action.Fsm, action.targetObject);
            var pos = target != null
                ? new Vector2(target.transform.position.x + xOff, target.transform.position.y + yOff)
                : fallback;
            gameObject.transform.position = new Vector3(pos.x, pos.y, gameObject.transform.position.z);
        }

        IEnumerator Repeat() {
            while (gameObject != null) {
                Apply();
                yield return null;
            }
        }
    }

    #endregion

    #region MatchScaleSignV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MatchScaleSignV2 action) {
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        return TargetOf(action.Fsm, action.MatchTo) != null;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, MatchScaleSignV2 action) {
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target) ||
            TargetOf(action.Fsm, action.MatchTo) == null) {
            return;
        }

        action.OnEnter();
        if (!action.EveryFrame) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat()),
            ExitAction = () => {
                if (action.Fsm != null) {
                    action.Finish();
                }
            }
        }.Register();

        IEnumerator Repeat() {
            while (action.Fsm != null && target != null) {
                action.OnUpdate();
                yield return null;
            }
        }
    }

    #endregion

    #region SetPosition2d

    private static bool GetPosition2dData(EntityNetworkData data, HutongGames.PlayMaker.Fsm fsm,
        HutongGames.PlayMaker.FsmOwnerDefault targetField, HutongGames.PlayMaker.FsmVector2 vector,
        HutongGames.PlayMaker.FsmFloat x, HutongGames.PlayMaker.FsmFloat y, Space space) {
        var go = TargetOf(fsm, targetField);
        if (go == null || go == fsm.GameObject || IsObjectInRegistry(go)) {
            return false;
        }

        var tf = go.transform;
        var pos = !vector.IsNone ? vector.Value : (Vector2) (space == Space.World ? tf.position : tf.localPosition);
        if (!x.IsNone) pos.x = x.Value;
        if (!y.IsNone) pos.y = y.Value;
        WriteVec2(data, pos);
        data.Packet.Write((int) space);
        return true;
    }

    private static void ApplyPosition2dData(EntityNetworkData data, HutongGames.PlayMaker.Fsm fsm,
        HutongGames.PlayMaker.FsmOwnerDefault targetField, string stateName, bool everyFrame) {
        var pos = ReadVec2(data);
        var space = (Space) data.Packet.ReadInt();
        var go = TargetOf(fsm, targetField);
        if (go == null || go == fsm.GameObject || IsObjectInRegistry(go)) {
            return;
        }

        Apply();
        if (!everyFrame) {
            return;
        }

        new ActionInState {
            Fsm = fsm,
            StateName = stateName,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();

        void Apply() {
            var tf = go.transform;
            if (space == Space.World) {
                tf.position = new Vector3(pos.x, pos.y, tf.position.z);
            } else {
                tf.localPosition = new Vector3(pos.x, pos.y, tf.localPosition.z);
            }
        }

        IEnumerator Repeat() {
            while (go != null) {
                Apply();
                yield return null;
            }
        }
    }

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPosition2d action) =>
        GetPosition2dData(data, action.Fsm, action.gameObject, action.vector, action.x, action.y, action.space);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetPosition2d action) =>
        ApplyPosition2dData(data, action.Fsm, action.gameObject, action.State.Name, action.everyFrame);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPosition2D action) =>
        GetPosition2dData(data, action.Fsm, action.GameObject, action.Vector, action.X, action.Y, action.Space);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetPosition2D action) =>
        ApplyPosition2dData(data, action.Fsm, action.GameObject, action.State.Name, action.EveryFrame);

    #endregion

    #region SetPositionDelay

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionDelay action) {
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return false;
        }

        var tf = go.transform;
        var pos = !action.vector.IsNone ? action.vector.Value : (action.space == Space.World ? tf.position : tf.localPosition);
        if (!action.x.IsNone) pos.x = action.x.Value;
        if (!action.y.IsNone) pos.y = action.y.Value;
        if (!action.z.IsNone) pos.z = action.z.Value;
        WriteVec3(data, pos);
        data.Packet.Write((int) action.space);
        data.Packet.Write(action.delay.IsNone ? 0f : action.delay.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetPositionDelay action) {
        var pos = ReadVec3(data);
        var space = (Space) data.Packet.ReadInt();
        var delay = data.Packet.ReadFloat();
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return;
        }

        if (delay <= 0f) {
            Apply();
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelayApply())
        }.Register();

        void Apply() {
            if (go == null) return;
            if (space == Space.World) go.transform.position = pos;
            else go.transform.localPosition = pos;
        }

        IEnumerator DelayApply() {
            yield return new WaitForSeconds(delay);
            Apply();
        }
    }

    #endregion

    #region TranslateRandom

    /// <summary>Builds network data from the FSM action: OnEnter already rolled the random translation on host.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, TranslateRandom action) {
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return false;
        }

        WriteVec3(data, go.transform.position);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, TranslateRandom action) {
        var pos = ReadVec3(data);
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return;
        }

        go.transform.position = pos;
    }

    #endregion

    #region ClampPosition

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ClampPosition action) {
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return false;
        }

        WriteOptFloat(data, action.minX);
        WriteOptFloat(data, action.maxX);
        WriteOptFloat(data, action.minY);
        WriteOptFloat(data, action.maxY);
        WriteOptFloat(data, action.minZ);
        WriteOptFloat(data, action.maxZ);
        data.Packet.Write((int) action.space);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ClampPosition action) {
        var minX = ReadOptFloat(data);
        var maxX = ReadOptFloat(data);
        var minY = ReadOptFloat(data);
        var maxY = ReadOptFloat(data);
        var minZ = ReadOptFloat(data);
        var maxZ = ReadOptFloat(data);
        var space = (Space) data.Packet.ReadInt();
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return;
        }

        Apply();
        if (!action.everyFrame) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();

        void Apply() {
            var tf = go.transform;
            var v = space == Space.World ? tf.position : tf.localPosition;
            if (minX.HasValue) v.x = Mathf.Max(minX.Value, v.x);
            if (maxX.HasValue) v.x = Mathf.Min(maxX.Value, v.x);
            if (minY.HasValue) v.y = Mathf.Max(minY.Value, v.y);
            if (maxY.HasValue) v.y = Mathf.Min(maxY.Value, v.y);
            if (minZ.HasValue) v.z = Mathf.Max(minZ.Value, v.z);
            if (maxZ.HasValue) v.z = Mathf.Min(maxZ.Value, v.z);
            if (space == Space.World) tf.position = v;
            else tf.localPosition = v;
        }

        IEnumerator Repeat() {
            while (go != null) {
                Apply();
                yield return null;
            }
        }
    }

    private static void WriteOptFloat(EntityNetworkData data, HutongGames.PlayMaker.FsmFloat f) {
        data.Packet.Write(!f.IsNone);
        if (!f.IsNone) {
            data.Packet.Write(f.Value);
        }
    }

    private static float? ReadOptFloat(EntityNetworkData data) =>
        data.Packet.ReadBool() ? data.Packet.ReadFloat() : null;

    #endregion

    #region RandomlyFlipScale

    /// <summary>Builds network data from the FSM action: OnEnter already rolled the flip on host.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, HutongGames.PlayMaker.Actions.RandomlyFlipScale action) {
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return false;
        }

        data.Packet.Write(go.transform.localScale.x);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, HutongGames.PlayMaker.Actions.RandomlyFlipScale action) {
        var hostX = data.Packet.ReadFloat();
        var go = TargetOf(action.Fsm, action.gameObject);
        if (go == null || go == action.Fsm.GameObject || IsObjectInRegistry(go)) {
            return;
        }

        var s = go.transform.localScale;
        go.transform.localScale = new Vector3(hostX, s.y, s.z);
    }

    #endregion

    #region SetScaleTemp

    /// <summary>Builds network data from the FSM action: OnEnter already computed the target scale on host.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetScaleTemp action) {
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        WriteVec3(data, target.transform.localScale);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetScaleTemp action) {
        var scale = ReadVec3(data);
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return;
        }

        var initialScale = target.transform.localScale;
        target.transform.localScale = scale;
        RecycleResetHandler.Add(target, () => {
            if (target != null) {
                target.transform.localScale = initialScale;
            }
        });
    }

    #endregion

    #region FollowTargetPosition

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FollowTargetPosition action) {
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        WriteVec2(data, action.FollowPos.IsNone ? (Vector2) target.transform.position : action.FollowPos.Value);
        data.Packet.Write(action.LerpFactor.IsNone ? 0f : action.LerpFactor.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FollowTargetPosition action) {
        var followPos = ReadVec2(data);
        var lerpFactor = data.Packet.ReadFloat();
        var target = TargetOf(action.Fsm, action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Follow())
        }.Register();

        IEnumerator Follow() {
            while (target != null) {
                var pos = Vector2.Lerp(target.transform.position, followPos, lerpFactor);
                target.transform.position = new Vector3(pos.x, pos.y, target.transform.position.z);
                yield return null;
            }
        }
    }

    #endregion

    #region SetIsKinematic2d

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetIsKinematic2d action) =>
        !CopiesStayKinematic(action.Fsm.GetOwnerDefaultTarget(action.gameObject));

    /// <summary>
    /// The other players' copy of an enemy is moved by SSMP and stays kinematic, so a switch on the enemy itself is
    /// not copied: a copied switch to dynamic gave the Dock Guard Slasher's copy gravity, and on the friend's screen it
    /// fell through the floor between SSMP's updates (half the samples more than 3 units off, up to 67 below).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool CopiesStayKinematic(GameObject? gameObject) => gameObject != null && IsObjectInRegistry(gameObject);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetIsKinematic2d action) {
        var go = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (go == null) {
            return;
        }

        var rigidbody = go.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        rigidbody.isKinematic = action.isKinematic.Value;
    }

    #endregion
}
