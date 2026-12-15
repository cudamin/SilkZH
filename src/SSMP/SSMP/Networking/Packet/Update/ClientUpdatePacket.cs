using System.Collections.Generic;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking.Packet.Update;

/// <summary>
/// Specialization of the update packet for server to client communication.
/// </summary>
internal class ClientUpdatePacket : UpdatePacket<ClientUpdatePacketId> {
    protected override void FilterSceneChanges(Dictionary<ClientUpdatePacketId, IPacketData> data, SceneOrder order, long number) {
        // Within a send tick a later return cancels its pending leave. Any remaining
        // departure or arrival takes precedence over the initial room roster.
        if (data.TryGetValue(ClientUpdatePacketId.PlayerLeaveScene, out var leaves)) {
            ((RawPacketDataCollection) leaves).DataInstances.RemoveAll(p => !order.TakePeer(((ClientPlayerLeaveScene) p).Id, number));
        }
        if (data.TryGetValue(ClientUpdatePacketId.PlayerEnterScene, out var enters)) {
            ((RawPacketDataCollection) enters).DataInstances.RemoveAll(p => !order.TakePeer(((ClientPlayerEnterScene) p).Id, number));
        }
        if (data.TryGetValue(ClientUpdatePacketId.PlayerAlreadyInScene, out var snapshot)) {
            if (order.TakeRoom(number)) {
                ((ClientPlayerAlreadyInScene) snapshot).PlayerEnterSceneList.RemoveAll(p => order.PeerChangedSince(p.Id, number));
            } else {
                data.Remove(ClientUpdatePacketId.PlayerAlreadyInScene);
            }
        }
    }

    /// <inheritdoc />
    protected override IPacketData InstantiatePacketDataFromId(ClientUpdatePacketId packetId) {
        switch (packetId) {
            case ClientUpdatePacketId.Slice:
                return new SliceData();
            case ClientUpdatePacketId.SliceAck:
                return new SliceAckData();
            case ClientUpdatePacketId.ServerClientDisconnect:
                return new ServerClientDisconnect();
            case ClientUpdatePacketId.PlayerConnect:
                return new PacketDataCollection<PlayerConnect>();
            case ClientUpdatePacketId.PlayerDisconnect:
                return new PacketDataCollection<ClientPlayerDisconnect>();
            case ClientUpdatePacketId.PlayerEnterScene:
                return new PacketDataCollection<ClientPlayerEnterScene>();
            case ClientUpdatePacketId.PlayerAlreadyInScene:
                return new ClientPlayerAlreadyInScene();
            case ClientUpdatePacketId.PlayerLeaveScene:
                return new PacketDataCollection<ClientPlayerLeaveScene>();
            case ClientUpdatePacketId.PlayerUpdate:
                return new PacketDataCollection<PlayerUpdate>();
            case ClientUpdatePacketId.PlayerMapUpdate:
                return new PacketDataCollection<PlayerMapUpdate>();
            case ClientUpdatePacketId.EntitySpawn:
                return new PacketDataCollection<EntitySpawn>();
            case ClientUpdatePacketId.EntityUpdate:
                return new PacketDataCollection<EntityUpdate>();
            case ClientUpdatePacketId.ReliableEntityUpdate:
                return new PacketDataCollection<ReliableEntityUpdate>();
            case ClientUpdatePacketId.SceneHostTransfer:
                return new HostTransfer();
            case ClientUpdatePacketId.PlayerDeath:
                return new PacketDataCollection<GenericClientData>();
            case ClientUpdatePacketId.PlayerSetting:
                return new PacketDataCollection<ClientPlayerSettingUpdate>();
            case ClientUpdatePacketId.ServerSettingsUpdated:
                return new ServerSettingsUpdate();
            case ClientUpdatePacketId.ChatMessage:
                return new PacketDataCollection<ChatMessage>();
            case ClientUpdatePacketId.SaveUpdate:
                return new PacketDataCollection<SaveUpdate>();
            // (coop) reliable: the default EmptyData is not, and a lost start would leave a player waiting
            case ClientUpdatePacketId.GameStart:
                return new ReliableEmptyData();
            default:
                return new EmptyData();
        }
    }
}
