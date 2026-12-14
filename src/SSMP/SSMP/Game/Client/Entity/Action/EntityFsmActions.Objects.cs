using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using Logger = SSMP.Logging.Logger;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region CreateEmptyObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CreateEmptyObject action) {
        var original = action.gameObject.Value;
        if (original != null && EntityRegistry.TryGetEntry(original, out var minion) &&
            EntitySpawnRules.Builds(minion.Type, original.name)) {
            return false;
        }

        var spawn = TargetOf(action.Fsm, action.spawnPoint);
        Vector3 position;
        Vector3 eulerAngles;
        if (spawn != null) {
            position = spawn.transform.position;
            if (!action.position.IsNone) {
                position += action.position.Value;
            }

            eulerAngles = action.rotation.IsNone ? spawn.transform.eulerAngles : action.rotation.Value;
        } else {
            position = action.position.IsNone ? Vector3.zero : action.position.Value;
            eulerAngles = action.rotation.IsNone ? Vector3.zero : action.rotation.Value;
        }

        WriteVec3(data, position);
        WriteVec3(data, eulerAngles);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, CreateEmptyObject action) {
        var position = ReadVec3(data);
        var eulerAngles = ReadVec3(data);
        var original = action.gameObject.Value;
        if (original != null && EntityRegistry.TryGetEntry(original, out var minion) &&
            EntitySpawnRules.Builds(minion.Type, original.name)) {
            return;
        }

        var created = original != null ? Object.Instantiate(original) : new GameObject("EmptyObjectFromNull");
        if (created == null) {
            return;
        }

        created.transform.position = position;
        created.transform.eulerAngles = eulerAngles;
        if (action.storeObject != null && !action.storeObject.IsNone) {
            action.storeObject.Value = created;
        }
    }

    #endregion

    #region CreateObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CreateObject action) =>
        GetCreateObjectData(data, action, action.storeObject, action.gameObject, action.spawnPoint, action.position, action.rotation);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, CreateObject action) =>
        ApplyCreateObjectData(data, action.gameObject, action.spawnPoint, action.position, action.rotation, action.storeObject);

    /// <summary>Builds network data from <see cref="CreateObjectV2"/>.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CreateObjectV2 action) =>
        GetCreateObjectData(data, action, action.storeObject, action.gameObject, action.spawnPoint, action.position, action.rotation);

    /// <summary>Applies network data to <see cref="CreateObjectV2"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, CreateObjectV2 action) =>
        ApplyCreateObjectData(data, action.gameObject, action.spawnPoint, action.position, action.rotation, action.storeObject);

    private static bool GetCreateObjectData(
        EntityNetworkData data,
        HutongGames.PlayMaker.FsmStateAction action,
        HutongGames.PlayMaker.FsmGameObject storeObject,
        HutongGames.PlayMaker.FsmGameObject gameObject,
        HutongGames.PlayMaker.FsmGameObject spawnPoint,
        HutongGames.PlayMaker.FsmVector3 positionVar,
        HutongGames.PlayMaker.FsmVector3 rotationVar
    ) {
        // We first check whether this action results in the spawning of an entity that is managed by the
        // system. Because if so, it would already be handled by an EntitySpawn packet instead, and this will only
        // duplicate the spawning and leave it uncontrolled. So we don't send the data at all
        if (EntitySpawnEvent.Invoke(
                new EntitySpawnDetails {
                    Type = EntitySpawnType.FsmAction,
                    Action = action,
                    GameObject = storeObject.Value
                }
            )) {
            return false;
        }

        var original = gameObject.Value;
        if (original == null) {
            return false;
        }

        ResolveSpawnTransform(spawnPoint, positionVar, rotationVar, out var position, out var euler);

        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        data.Packet.Write(euler.x);
        data.Packet.Write(euler.y);
        data.Packet.Write(euler.z);

        return true;
    }

    private static void ApplyCreateObjectData(
        EntityNetworkData? data,
        HutongGames.PlayMaker.FsmGameObject gameObject,
        HutongGames.PlayMaker.FsmGameObject spawnPoint,
        HutongGames.PlayMaker.FsmVector3 positionVar,
        HutongGames.PlayMaker.FsmVector3 rotationVar,
        HutongGames.PlayMaker.FsmGameObject storeObject
    ) {
        Vector3 position;
        Vector3 euler;

        if (data == null) {
            ResolveSpawnTransform(spawnPoint, positionVar, rotationVar, out position, out euler);
        } else {
            position = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );
            euler = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );
        }

        var original = gameObject.Value;
        if (original == null) {
            return;
        }

        // (coop) a copy's start-up made its own minion of a kind the scene host shares as an entity spawn (a Maestro's
        // Tinies, a cocoon's Gloomflies, a hive's wasps): it ran free in every game beside the host's
        if (data == null && EntityRegistry.TryGetEntry(original, out var minion) &&
            EntitySpawnRules.Builds(minion.Type, original.name)) {
            return;
        }

        var spawnedObject = Object.Instantiate(original, position, Quaternion.Euler(euler));
        storeObject.Value = spawnedObject;
    }

    private static void ResolveSpawnTransform(
        HutongGames.PlayMaker.FsmGameObject spawnPoint,
        HutongGames.PlayMaker.FsmVector3 positionVar,
        HutongGames.PlayMaker.FsmVector3 rotationVar,
        out Vector3 position,
        out Vector3 euler
    ) {
        position = Vector3.zero;
        euler = Vector3.zero;

        if (spawnPoint.Value != null) {
            position = spawnPoint.Value.transform.position;
            if (!positionVar.IsNone) {
                position += positionVar.Value;
            }

            euler = !rotationVar.IsNone ? rotationVar.Value : spawnPoint.Value.transform.eulerAngles;
        } else {
            if (!positionVar.IsNone) {
                position = positionVar.Value;
            }

            if (!rotationVar.IsNone) {
                euler = rotationVar.Value;
            }
        }
    }

    #endregion

    #region FireAtTarget

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FireAtTarget action) {
        var target = action.target;

        var position = target.Value.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FireAtTarget action) {
        var posX = data.Packet.ReadFloat();
        var posY = data.Packet.ReadFloat();

        var selfGameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (selfGameObject == null) {
            return;
        }

        var selfPosition = selfGameObject.transform.position;

        var rigidBody = selfGameObject.GetComponent<Rigidbody2D>();
        if (rigidBody == null) {
            return;
        }

        var num = Mathf.Atan2(
            posY + action.position.Value.y - selfPosition.y,
            posX + action.position.Value.x - selfPosition.x
        ) * 57.295776f;

        if (!action.spread.IsNone) {
            num += Random.Range(-action.spread.Value, action.spread.Value);
        }

        rigidBody.velocity = new Vector2(
            action.speed.Value * Mathf.Cos(num * ((float) System.Math.PI / 180f)),
            action.speed.Value * Mathf.Sin(num * ((float) System.Math.PI / 180f))
        );
    }

    #endregion

    #region SetGameObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetGameObject action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetGameObject action) {
        action.variable.Value = action.gameObject.Value;
    }

    #endregion

    #region GetOwner

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetOwner action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetOwner action) {
        action.storeGameObject.Value = action.Owner;
    }

    #endregion

    #region GetHero

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetHero action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetHero action) {
        var heroController = HeroController.instance;
        action.storeResult.Value = heroController == null ? null : heroController.gameObject;
    }

    #endregion

    #region BoolTestToGameObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, BoolTestToGameObject action) {
        // The test often reads a value the copy does not have (whether the enemy is black-threaded, for one), so the
        // outcome is sent; enemies choose their projectile this way, and the copy's spawn needs it
        data.Packet.Write(action.Test.Value == action.ExpectedValue.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, BoolTestToGameObject action) {
        action.StoreResult.Value = data.Packet.ReadBool() ? action.TrueGameObject.Value : action.FalseGameObject.Value;
    }

    #endregion

    #region GetChild

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetChild action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetChild action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);

        var result = GetChild.DoGetChildByName(gameObject, action.childName.value, action.withTag.value);
        action.storeResult.Value = result;
    }

    #endregion

    #region FindChild

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FindChild action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FindChild action) {
        if (action.Fsm == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var transform = gameObject.transform.Find(action.childName.Value);
        action.storeResult.Value = transform == null ? null : transform.gameObject;
    }

    #endregion

    #region FindNamedChild

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FindNamedChild action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action: as the action, the child named as its variable.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FindNamedChild action) {
        if (action.Fsm == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var transform = gameObject.transform.Find(action.storeResult.Name);
        action.storeResult.Value = transform == null ? null : transform.gameObject;
    }

    #endregion

    #region FindGameObject

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FindGameObject action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FindGameObject action) {
        if (action.withTag.Value == "Untagged") {
            action.store.Value = GameObject.Find(action.objectName.Value);
            return;
        }

        if (string.IsNullOrEmpty(action.objectName.Value)) {
            action.store.Value = GameObject.FindGameObjectWithTag(action.withTag.Value);
            return;
        }

        foreach (var gameObject in GameObject.FindGameObjectsWithTag(action.withTag.Value)) {
            if (gameObject.name == action.objectName.Value) {
                action.store.Value = gameObject;
                return;
            }
        }

        action.store.Value = null;
    }

    #endregion

    #region SetProperty

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetProperty action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetProperty action) {
        action.targetProperty.SetValue();
    }

    #endregion

    #region SetParent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetParent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetParent action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var parent = action.parent.Value;
        // An independent Wasp follows world coordinates; the native hive's hidden pool must not hide its copy.
        if (parent != null && Entity.OriginalOf(gameObject) is { } original &&
            EntityRegistry.TryGetEntry(original, out var entry) && EntityParenting.KeepsWaspDetached(entry.Type)) {
            return;
        }
        gameObject.transform.parent = parent != null ? parent.transform : null;

        if (action.resetLocalPosition.Value) {
            gameObject.transform.localPosition = Vector3.zero;
        }

        if (action.resetLocalRotation.Value) {
            gameObject.transform.localRotation = Quaternion.identity;
        }

        if (parent == null) {
            var fsms = gameObject.GetComponents<PlayMakerFSM>();
            foreach (var fsm in fsms) {
                if (fsm.Fsm.Name.Equals("destroy_if_gameobject_null")) {
                    Object.Destroy(fsm);

                    //Logger.Debug($"De-parented object contained \"{fsm.Fsm.Name}\" FSM, removing it");
                }
            }
        }
    }

    #endregion

    #region FindAlertRange

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FindAlertRange action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FindAlertRange action) {
        var fsmOwner = action.Fsm.GameObject;
        var target = action.target.GetSafe(action);

        // FindAlertRange stores a live component reference in an FSM object variable. Do not allow
        // a reference from another enemy (or a detached pooled object) to survive initialization or
        // network replay. The vanilla action is expected to search within the current FSM hierarchy.
        if (fsmOwner == null || target == null ||
            (target != fsmOwner && !target.transform.IsChildOf(fsmOwner.transform))) {
            action.storeResult.Value = null;
            return;
        }

        var resolvedRange = AlertRange.Find(target, action.childName);
        if (resolvedRange != null &&
            resolvedRange.gameObject != fsmOwner &&
            !resolvedRange.transform.IsChildOf(fsmOwner.transform)) {
            Logger.Warn(
                $"Rejected cross-instance FindAlertRange result '{resolvedRange.name}' " +
                $"for FSM '{action.Fsm.Name}' on '{fsmOwner.name}'."
            );
            resolvedRange = null;
        }

        action.storeResult.Value = resolvedRange;
    }

    #endregion

    #region GetParent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetParent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetParent action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            action.storeResult.Value = null;
            return;
        }

        var parent = Entity.ParentOf(gameObject.transform);
        if (parent == null) {
            action.storeResult.Value = null;
            return;
        }

        action.storeResult.Value = parent.gameObject;
    }

    #endregion

    #region GetGrandparent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetGrandparent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetGrandparent action) {
        action.storeResult.Value = GrandparentOf(action.Fsm.GetOwnerDefaultTarget(action.gameObject));
    }

    #endregion

    #region GetGrandParent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetGrandParent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetGrandParent action) {
        action.storeResult.Value = GrandparentOf(action.Fsm.GetOwnerDefaultTarget(action.gameObject));
    }

    #endregion

    /// <summary>
    /// The parent of the given game object's parent, as <see cref="Entity.ParentOf"/> finds parents; null if none.
    /// </summary>
    private static GameObject? GrandparentOf(GameObject? gameObject) {
        var parent = gameObject == null ? null : Entity.ParentOf(gameObject.transform);
        var grandparent = parent == null ? null : Entity.ParentOf(parent);
        return grandparent == null ? null : grandparent.gameObject;
    }

    #region GetPosition

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, GetPosition action) {
        //Logger.Debug($"Getting network data for GetPosition: {action.Fsm.GameObject.name}, {action.Fsm.Name}");

        return action.Fsm.GameObject.name.StartsWith("Colosseum Manager") && action.Fsm.Name.Equals("Battle Control");
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, GetPosition action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var vector3 = action.space == Space.World ? gameObject.transform.position : gameObject.transform.localPosition;
        action.vector.Value = vector3;
        action.x.Value = vector3.x;
        action.y.Value = vector3.y;
        action.z.Value = vector3.z;
    }

    #endregion

    #region PreSpawnGameObjects

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PreSpawnGameObjects action) {
        {
            var spawnedEntity = false;

            var arr = action.storeArray.Values;
            foreach (var t in arr) {
                var spawnedGo = (GameObject) t;

                if (EntitySpawnEvent.Invoke(
                        new EntitySpawnDetails {
                            Type = EntitySpawnType.FsmAction,
                            Action = action,
                            GameObject = spawnedGo
                        }
                    )) {
                    //Logger.Debug("Tried getting PreSpawnGameObjects network data, but spawned objects contains
                    // entity");
                    spawnedEntity = true;
                }
            }

            if (spawnedEntity) {
                return false;
            }
        }

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PreSpawnGameObjects action) {
        if (action.prefab.Value == null) {
            return;
        }

        if (action.storeArray.IsNone) {
            return;
        }

        if (action.spawnAmount.Value <= 0 || action.spawnAmountMultiplier.Value <= 0) {
            return;
        }

        var length = action.spawnAmount.Value * action.spawnAmountMultiplier.Value;
        action.storeArray.Resize(length);

        for (var i = 0; i < length; i++) {
            var go = Object.Instantiate(action.prefab.Value);
            go.SetActive(false);
            action.storeArray.Values[i] = go;
        }
    }

    #endregion
}
