using System.Linq;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound 0.3.27) An enemy's interaction prompts ("Speak", a challenge) on or off as in the scene host's game. Its
/// FSM switches them (ActivateInteractible: Seth's "Speak" goes off when he wakes or his challenge is accepted), and a
/// copy's FSM does not run, so the other players kept "Speak" over Seth all fight. The state is sent, not the action:
/// a late entrant, a fight resumed or any other way to that state shows the same. Its parts pair by index (the copy
/// is a clone).
/// </summary>
internal class InteractablesComponent : EntityComponent {
    private readonly InteractableBase[] _host;
    private readonly InteractableBase[] _client;
    private byte[]? _last;

    public InteractablesComponent(NetClient netClient, ushort entityId, HostClientPair<GameObject> gameObject)
        : base(netClient, entityId, gameObject) {
        _host = gameObject.Host.GetComponentsInChildren<InteractableBase>(true);
        _client = gameObject.Client.GetComponentsInChildren<InteractableBase>(true);
    }

    /// <summary>Whether an enemy has prompts to follow.</summary>
    public static bool Wanted(GameObject host) => host.GetComponentInChildren<InteractableBase>(true) != null;

    public override void OnUpdate() {
        if (IsControlled || GameObject.Host == null || _host.Length == 0) return;
        var on = PartBits.Pack(_host.Select(i => i != null && !i.IsDisabled).ToArray());
        if (!ChildActivation.NeedsUpdate(_last, on)) return;
        _last = on;
        var data = new EntityNetworkData { Type = EntityComponentType.Interactables };
        data.Packet.Write((byte) on.Length);
        foreach (var part in on) data.Packet.Write(part);
        SendData(data);
    }

    protected override void InitializeHost() {
        _last = null;
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) return;
        var on = new byte[data.Packet.ReadByte()];
        for (var i = 0; i < on.Length; i++) on[i] = data.Packet.ReadByte();
        for (var i = 0; i < _host.Length && PartBits.Carried(i) && i / 8 < on.Length; i++) {
            var active = PartBits.IsOn(on, i);
            Set(_host[i], active);
            if (i < _client.Length) Set(_client[i], active);
        }
    }

    private static void Set(InteractableBase? interactable, bool on) {
        if (interactable == null || interactable.IsDisabled == !on) return;
        if (on) interactable.Activate();
        else interactable.Deactivate(false);
    }

    public override void Destroy() {
    }
}
