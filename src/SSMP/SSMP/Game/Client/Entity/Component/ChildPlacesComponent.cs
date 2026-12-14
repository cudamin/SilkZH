using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) An enemy's parts keep the places within it the scene host's have (ChildPlaces): place, turn and scale, sent
/// when any changed, set on the copy's part at the same path and on the hidden original's. Requested by the entity
/// registry for every direct child (the Rhino, for its Shell), and made for any enemy whose own FSMs move, turn or
/// flip one of its parts (<see cref="MovedParts"/>), for those parts.
/// </summary>
internal class ChildPlacesComponent : EntityComponent {
    private readonly Transform?[] _hostParts;
    private readonly Transform?[] _clientParts;
    private float[]? _lastSent;

    /// <param name="parts">The host object's parts to follow; null: every direct child, paired by name.</param>
    public ChildPlacesComponent(NetClient netClient, ushort entityId, HostClientPair<GameObject> gameObject,
        IReadOnlyList<Transform>? parts = null)
        : base(netClient, entityId, gameObject) {
        if (parts == null) {
            var hostChildren = gameObject.Host.GetChildren().ToArray();
            var clientChildren = gameObject.Client.GetChildren().ToArray();
            var pairs = DamagePairs.Align(hostChildren.Select(child => child.name).ToArray(),
                                          clientChildren.Select(child => child.name).ToArray());
            _hostParts = hostChildren.Select(child => child.transform).ToArray();
            _clientParts = pairs.Select(pair => pair >= 0 ? clientChildren[pair].transform : null).ToArray();
        } else {
            var root = gameObject.Host.transform;
            _hostParts = parts.ToArray();
            _clientParts = parts.Select(part => gameObject.Client.transform.Find(PathWithin(root, part))).ToArray();
        }
    }

    /// <summary>
    /// The parts of an enemy its own FSMs move, turn or flip (an action of such a type naming one of them, not the
    /// enemy itself, set in the scene: a variable filled later is not known here).
    /// </summary>
    public static List<Transform> MovedParts(GameObject root, IEnumerable<PlayMakerFSM> fsms) {
        var parts = new List<Transform>();
        foreach (var fsm in fsms) {
            if (fsm == null) continue;
            foreach (var state in fsm.FsmStates) {
                foreach (var action in state.Actions) {
                    if (action == null || !ChildPlaces.MovesItsTarget(action.GetType().Name)) continue;
                    foreach (var field in action.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)) {
                        var target = field.GetValue(action) switch {
                            FsmOwnerDefault { OwnerOption: OwnerDefaultOption.SpecifyGameObject } named => named.GameObject?.Value,
                            FsmGameObject fsmGameObject => fsmGameObject.Value,
                            _ => null
                        };
                        // another enemy (a child entity) follows its own scene host
                        if (target == null || target == root || EntityRegistry.TryGetEntry(target, out _)) continue;
                        var t = target.transform;
                        if (t.IsChildOf(root.transform) && !parts.Contains(t)) parts.Add(t);
                    }
                }
            }
        }

        return parts;
    }

    private static string PathWithin(Transform root, Transform part) {
        var path = part.name;
        for (var p = part.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    public override void OnUpdate() {
        if (IsControlled || GameObject.Host == null || _hostParts.Length == 0 || !ChildPlaces.Follows()) return;
        var places = new float[_hostParts.Length * ChildPlaces.PerPart];
        for (var i = 0; i < _hostParts.Length; i++) {
            var part = _hostParts[i];
            var o = i * ChildPlaces.PerPart;
            if (part == null) {
                // gone: sent as unknown, the copy's left as it is
                for (var k = 0; k < ChildPlaces.PerPart; k++) places[o + k] = float.NaN;
                continue;
            }

            var at = part.localPosition;
            var scale = part.localScale;
            places[o] = at.x;
            places[o + 1] = at.y;
            places[o + 2] = part.localEulerAngles.z;
            places[o + 3] = scale.x;
            places[o + 4] = scale.y;
        }

        if (!ChildPlaces.Moved(_lastSent, places)) return;
        _lastSent = places;
        var data = new EntityNetworkData { Type = EntityComponentType.ChildPlaces };
        data.Packet.Write((byte) _hostParts.Length);
        foreach (var value in places) data.Packet.Write(value);
        SendData(data);
    }

    protected override void InitializeHost() {
        _lastSent = null;
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var count = data.Packet.ReadByte();
        var places = new float[count * ChildPlaces.PerPart];
        for (var i = 0; i < places.Length; i++) places[i] = data.Packet.ReadFloat();
        if (!IsControlled) return;
        for (var i = 0; i < count && i < _hostParts.Length; i++) {
            Place(_hostParts[i], places, i * ChildPlaces.PerPart);
            Place(_clientParts[i], places, i * ChildPlaces.PerPart);
        }
    }

    private static void Place(Transform? part, float[] places, int o) {
        if (part == null || float.IsNaN(places[o])) return;
        var at = part.localPosition;
        part.localPosition = new Vector3(places[o], places[o + 1], at.z);
        var turn = part.localEulerAngles;
        part.localEulerAngles = new Vector3(turn.x, turn.y, places[o + 2]);
        part.localScale = new Vector3(places[o + 3], places[o + 4], part.localScale.z);
    }

    public override void Destroy() {
    }
}
