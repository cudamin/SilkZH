using System;
using System.Diagnostics;
using SSMP.Api.Client;
using SSMP.Api.Server;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Util;

namespace SSMP.Game;

internal static class SignalWire {
    private enum Message : byte { Signal }

    // The request names the room so that a delayed message cannot mark the next
    // room. The server supplies the source and point from the accepted player state.
    private class Request : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public SignalKind Kind;
        public uint Number;
        public string Scene = "";

        public virtual void WriteData(IPacket packet) {
            packet.Write((byte)Kind);
            packet.Write(Number);
            packet.Write(Scene);
        }

        public virtual void ReadData(IPacket packet) {
            Kind = (SignalKind)packet.ReadByte();
            Number = packet.ReadUInt();
            Scene = packet.ReadString();
        }
    }

    private sealed class Notice : Request {
        public ushort Source;
        public bool Own;
        public float X, Y;

        public override void WriteData(IPacket packet) {
            base.WriteData(packet);
            packet.Write(Source);
            packet.Write(Own);
            packet.Write(X);
            packet.Write(Y);
        }

        public override void ReadData(IPacket packet) {
            base.ReadData(packet);
            Source = packet.ReadUShort();
            Own = packet.ReadBool();
            X = packet.ReadFloat();
            Y = packet.ReadFloat();
        }
    }

    internal static void RegisterClient(ClientAddon addon, IClientApi api) {
        // Older peers can still exchange signals through this host. Decode their notices
        // to preserve the packet layout without binding any local controls or showing a wheel.
        var receiver = api.NetClient.GetNetworkReceiver<Message>(addon, _ => new PacketDataCollection<Notice>());
        receiver.RegisterPacketHandler<Notice>(Message.Signal, static _ => { });
    }

    internal static void RegisterServer(ServerAddon addon, IServerApi api) {
        var net = api.NetServer;
        var manager = api.ServerManager;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new Request());
        var rate = new SignalRate();
        manager.PlayerDisconnectEvent += player => { lock (rate) rate.Leave(player.Id); };
        manager.ServerShutdownEvent += () => { lock (rate) rate.Clear(); };
        receiver.RegisterPacketHandler<Request>(Message.Signal, (id, request) => {
            if (!net.IsStarted || !addon.Id.HasValue || !manager.TryGetPlayer(id, out var player) ||
                player.Position is not { } point || player.CurrentScene != request.Scene ||
                !SignalRules.Valid(request.Kind, request.Scene, point.X, point.Y) ||
                SceneUtil.IsNonGameplayScene(request.Scene)) return;
            lock (rate) {
                if (!rate.Accept(id, request.Number, (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency)) return;
            }
            foreach (var peer in manager.Players) {
                var notice = new Notice {
                    Kind = request.Kind, Number = request.Number, Scene = request.Scene,
                    Source = id, Own = id == peer.Id, X = point.X, Y = point.Y
                };
                try {
                    // Several players may signal in one tick. Never replace a peer's notice.
                    sender.SendCollectionData(Message.Signal, notice, peer.Id);
                } catch (InvalidOperationException) {
                    if (!net.IsStarted || !addon.Id.HasValue) break;
                    // This recipient left after the player snapshot.
                }
            }
        });
    }
}
