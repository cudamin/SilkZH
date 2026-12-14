using System;
using System.Collections.Generic;
using System.Diagnostics;
using SSMP.Api.Client;
using SSMP.Api.Server;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace SSMP.Game;

// One reliable addon message. Each end resolves the encounter locally, so the
// wire contains neither a scene name nor a client-selected player identity.
internal static class BossRallyWire {
    private enum Message : byte { Rally }

    private class Request : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Flag = "";
        public float X;
        public float Y;

        public string? ValidScene() {
            // Positive range tests also exclude NaN and both infinities.
            if (Flag is not { Length: > 0 and <= 64 } ||
                X is not (>= -4096f and <= 4096f) || Y is not (>= -4096f and <= 4096f)) return null;
            var scene = BossRally.SceneFor(Flag);
            return string.IsNullOrEmpty(scene) ? null : scene;
        }

        public virtual void WriteData(IPacket packet) {
            packet.Write(Flag);
            packet.Write(X);
            packet.Write(Y);
        }

        public virtual void ReadData(IPacket packet) {
            Flag = packet.ReadString();
            X = packet.ReadFloat();
            Y = packet.ReadFloat();
        }
    }

    private sealed class Notice : Request {
        public ushort Source;
        public override void WriteData(IPacket packet) {
            base.WriteData(packet);
            packet.Write(Source);
        }
        public override void ReadData(IPacket packet) {
            base.ReadData(packet);
            Source = packet.ReadUShort();
        }
    }

    private static Action<Request>? _send;
    internal static event Action<ushort, string, float, float>? Received;

    internal static void Send(string flag, float x, float y) {
        var request = new Request { Flag = flag, X = x, Y = y };
        if (request.ValidScene() != null) _send?.Invoke(request);
    }

    internal static void RegisterClient(ClientAddon addon, IClientApi api) {
        var net = api.NetClient;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new PacketDataCollection<Notice>());
        // SSMP unpacks collections and dispatches client addon handlers via
        // ClientPacketHandlerRegistryDispatcher on Unity's main thread.
        receiver.RegisterPacketHandler<Notice>(Message.Rally, data => {
            if (!net.IsConnected || !addon.Id.HasValue || data.ValidScene() == null ||
                !api.ClientManager.TryGetPlayer(data.Source, out _)) return;
            Received?.Invoke(data.Source, data.Flag, data.X, data.Y);
        });
        _send = request => {
            if (!net.IsConnected || !addon.Id.HasValue) return;
            try {
                sender.SendSingleData(Message.Rally, request);
            } catch (InvalidOperationException) when (!net.IsConnected || !addon.Id.HasValue) {
                // Connection closed between the check and enqueue.
            }
        };
    }

    internal static void RegisterServer(ServerAddon addon, IServerApi api) {
        var net = api.NetServer;
        var manager = api.ServerManager;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new Request());
        var byPlayer = new Dictionary<ushort, long>();
        var byBoss = new Dictionary<string, long>(StringComparer.Ordinal);
        manager.PlayerDisconnectEvent += player => { lock (byPlayer) byPlayer.Remove(player.Id); };
        manager.ServerShutdownEvent += () => {
            lock (byPlayer) {
                byPlayer.Clear();
                byBoss.Clear();
            }
        };

        receiver.RegisterPacketHandler<Request>(Message.Rally, (source, data) => {
            if (!net.IsStarted || manager.ServerSettings is not Settings.ServerSettings { RallyAtBoss: true } ||
                data.ValidScene() is not { } scene ||
                !manager.TryGetPlayer(source, out var player) || player.CurrentScene != scene) return;

            // Suppress duplicate trips of the same trigger by different party members.
            lock (byPlayer) {
                var now = Stopwatch.GetTimestamp();
                if (byPlayer.TryGetValue(source, out var last) && now - last < 5 * Stopwatch.Frequency) return;
                if (byBoss.TryGetValue(data.Flag, out last) && now - last < 10 * Stopwatch.Frequency) return;
                byPlayer[source] = byBoss[data.Flag] = now;
            }

            var notice = new Notice { Source = source, Flag = data.Flag, X = data.X, Y = data.Y };
            foreach (var other in manager.Players) {
                if (other.Id == source) continue;
                try {
                    // Preserve distinct encounters reported in a single update tick.
                    sender.SendCollectionData(Message.Rally, notice, other.Id);
                } catch (InvalidOperationException) {
                    // This recipient may have disconnected after the player snapshot.
                    if (!net.IsStarted) break;
                }
            }
        });
    }
}
