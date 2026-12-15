using System.Collections.Generic;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking.Packet.Update;

/// <summary>
/// Specialization of the update packet for client to server communication.
/// </summary>
internal class ServerUpdatePacket : UpdatePacket<ServerUpdatePacketId> {
    protected override void FilterSceneChanges(Dictionary<ServerUpdatePacketId, IPacketData> data, SceneOrder order, long number) {
        if ((data.ContainsKey(ServerUpdatePacketId.PlayerEnterScene) || data.ContainsKey(ServerUpdatePacketId.PlayerLeaveScene)) &&
            !order.TakeRoom(number)) {
            data.Remove(ServerUpdatePacketId.PlayerEnterScene);
            data.Remove(ServerUpdatePacketId.PlayerLeaveScene);
        }
    }

    // A reload can leave and re-enter the same room in one tick. A pending leave
    // would otherwise run after the enter and clear the server's new room.
    public void SetSceneEntry(ServerPlayerEnterScene entry) {
        if (NormalPacketData.TryGetValue(ServerUpdatePacketId.PlayerLeaveScene, out var data) &&
            ((ServerPlayerLeaveScene) data).SceneName == entry.NewSceneName) {
            NormalPacketData.Remove(ServerUpdatePacketId.PlayerLeaveScene);
        }
        SetSendingPacketData(ServerUpdatePacketId.PlayerEnterScene, entry);
    }

    /// <inheritdoc />
    protected override IPacketData InstantiatePacketDataFromId(ServerUpdatePacketId packetId) {
        switch (packetId) {
            case ServerUpdatePacketId.Slice:
                return new SliceData();
            case ServerUpdatePacketId.SliceAck:
                return new SliceAckData();
            case ServerUpdatePacketId.PlayerUpdate:
                return new PlayerUpdate();
            case ServerUpdatePacketId.PlayerMapUpdate:
                return new PlayerMapUpdate();
            case ServerUpdatePacketId.EntitySpawn:
                return new PacketDataCollection<EntitySpawn>();
            case ServerUpdatePacketId.EntityUpdate:
                return new PacketDataCollection<EntityUpdate>();
            case ServerUpdatePacketId.ReliableEntityUpdate:
                return new PacketDataCollection<ReliableEntityUpdate>();
            case ServerUpdatePacketId.PlayerEnterScene:
                return new ServerPlayerEnterScene();
            case ServerUpdatePacketId.PlayerLeaveScene:
                return new ServerPlayerLeaveScene();
            case ServerUpdatePacketId.ChatMessage:
                return new ChatMessage();
            case ServerUpdatePacketId.SaveUpdate:
                return new PacketDataCollection<SaveUpdate>();
            case ServerUpdatePacketId.ServerSettings:
                return new ServerSettingsUpdate();
            case ServerUpdatePacketId.PlayerSetting:
                return new ServerPlayerSettingUpdate();
            default:
                return new EmptyData();
        }
    }
}
