using System;
using System.Diagnostics;
using System.Linq;
using SSMP.Api.Client;
using SSMP.Api.Server;
using SSMP.Game.Settings;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Util;

namespace SSMP.Game;

// Each end resolves the encounter locally. Only the server assigns the source,
// round number, landing rank and confirmation policy, after the addon version check.
internal static class BossRallyWire {
    private enum Message : byte { Rally, Finish }

    private class Request : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Flag = "";
        public float X;
        public float Y;
        // Last invitation observed on a request, host-assigned round on a notice.
        public uint Number;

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
            packet.Write(Number);
        }

        public virtual void ReadData(IPacket packet) {
            Flag = packet.ReadString();
            X = packet.ReadFloat();
            Y = packet.ReadFloat();
            Number = packet.ReadUInt();
        }
    }

    private sealed class Notice : Request {
        public ushort Source;
        public byte Rank;
        public bool Confirm;
        public override void WriteData(IPacket packet) {
            base.WriteData(packet);
            packet.Write(Source);
            packet.Write(Rank);
            packet.Write(Confirm);
        }
        public override void ReadData(IPacket packet) {
            base.ReadData(packet);
            Source = packet.ReadUShort();
            Rank = packet.ReadByte();
            Confirm = packet.ReadBool();
        }
    }

    // Client -> host: finished or declined. Host -> client: cancelled or timed out.
    // A client can only remove its own ID from the pending set for this exact round.
    private sealed class Finish : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public uint Number;
        public bool Expired;
        public void WriteData(IPacket packet) { packet.Write(Number); packet.Write(Expired); }
        public void ReadData(IPacket packet) { Number = packet.ReadUInt(); Expired = packet.ReadBool(); }
    }

    private static Action<Request>? _send;
    private static Action<uint>? _finish;
    internal static event Action<uint, ushort, string, float, float, byte, bool>? Received;
    internal static event Action<bool>? Cancelled;

    internal static void Complete(uint number) => _finish?.Invoke(number);

    internal static void Send(string flag, float x, float y) {
        var request = new Request { Flag = flag, X = x, Y = y };
        if (request.ValidScene() != null) _send?.Invoke(request);
    }

    internal static void RegisterClient(ClientAddon addon, IClientApi api) {
        var net = api.NetClient;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, id => id == Message.Rally
            ? new PacketDataCollection<Notice>() : new PacketDataCollection<Finish>());
        var inbox = new RallyInbox();
        api.ClientManager.DisconnectEvent += inbox.Reset;
        // SSMP unpacks collections and dispatches client addon handlers via
        // ClientPacketHandlerRegistryDispatcher on Unity's main thread.
        receiver.RegisterPacketHandler<Notice>(Message.Rally, data => {
            if (!net.IsConnected || !addon.Id.HasValue || !inbox.Open(data.Number)) return;
            if (data.ValidScene() == null || data.Rank >= CoopLimit.Total - 1 ||
                !api.ClientManager.TryGetPlayer(data.Source, out _) || Received == null) {
                Cancelled?.Invoke(false);
                Complete(data.Number);
                return;
            }
            Received.Invoke(data.Number, data.Source, data.Flag, data.X, data.Y, data.Rank, data.Confirm);
        });
        receiver.RegisterPacketHandler<Finish>(Message.Finish, data => {
            if (net.IsConnected && addon.Id.HasValue && inbox.Close(data.Number)) Cancelled?.Invoke(data.Expired);
        });
        _send = request => {
            if (!net.IsConnected || !addon.Id.HasValue) return;
            request.Number = inbox.Newest;
            try {
                sender.SendSingleData(Message.Rally, request);
            } catch (InvalidOperationException) when (!net.IsConnected || !addon.Id.HasValue) {
                // Connection closed between the check and enqueue.
            }
        };
        _finish = number => {
            if (!net.IsConnected || !addon.Id.HasValue) return;
            try {
                sender.SendCollectionData(Message.Finish, new Finish { Number = number });
            } catch (InvalidOperationException) when (!net.IsConnected || !addon.Id.HasValue) { }
        };
    }

    internal static void RegisterServer(ServerAddon addon, IServerApi api) {
        var net = api.NetServer;
        var manager = api.ServerManager;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, id => id == Message.Rally
            ? new Request() : new PacketDataCollection<Finish>());
        var host = new RallyHost();
        var clock = Stopwatch.StartNew();

        // Never enqueue a network packet under the board lock. A cancellation can race
        // the send loop, so recipients remember its number even if it arrives first.
        void Cancel(RallyHost.Round? round, bool expired = false) {
            if (round == null || !net.IsStarted) return;
            var finish = new Finish { Number = round.Number, Expired = expired };
            foreach (var id in round.Pending) {
                try { sender.SendCollectionData(Message.Finish, finish, id); }
                catch (InvalidOperationException) { if (!net.IsStarted) break; }
            }
        }

        void Leave(ushort id, bool disconnected) {
            RallyHost.Round? cancelled;
            lock (host) cancelled = host.Leave(id, disconnected);
            Cancel(cancelled);
        }

        void CheckTimeout() {
            if (!net.IsStarted) return;
            RallyHost.Round? expired;
            lock (host) expired = host.Expire(clock.Elapsed.TotalSeconds);
            Cancel(expired, true);
        }

        manager.PlayerLeaveSceneEvent += player => Leave(player.Id, false);
        manager.PlayerDisconnectEvent += player => Leave(player.Id, true);
        manager.ServerShutdownEvent += () => { lock (host) host.Reset(); };
        if (manager.ServerSettings is ServerSettings rules) rules.ChangeEvent += name => {
            if (name is not (nameof(ServerSettings.RallyAtBoss) or nameof(ServerSettings.BossWaitRule) or
                nameof(ServerSettings.ConfirmRally))) return;
            RallyHost.Round? cancelled;
            lock (host) cancelled = host.Cancel();
            Cancel(cancelled);
        };
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += CheckTimeout;

        receiver.RegisterPacketHandler<Finish>(Message.Finish, (id, data) => {
            lock (host) host.Finish(data.Number, id);
        });

        receiver.RegisterPacketHandler<Request>(Message.Rally, (source, data) => {
            if (data.ValidScene() is not { } scene) return;
            RallyHost.Round? round, expired;
            bool conflict, confirm;
            lock (host) {
                if (!net.IsStarted || manager.ServerSettings is not ServerSettings { RallyAtBoss: true } settings ||
                    !manager.TryGetPlayer(source, out var player) || player.CurrentScene != scene) return;
                var now = clock.Elapsed.TotalSeconds;
                expired = host.Expire(now);
                conflict = host.Current is { } current && current.Key != data.Flag;
                confirm = settings.ConfirmRally && !settings.BossWaitRule;
                round = host.Start(source, data.Flag, now, manager.Players.Select(p => p.Id), data.Number);
            }
            Cancel(expired, true);
            if (conflict) manager.SendMessage(source, "队伍正在另一处集合，本次不会召集队友。");
            if (round == null) return;
            for (var i = 0; i < round.Recipients.Length; i++) {
                var recipient = round.Recipients[i];
                var notice = new Notice { Source = source, Flag = data.Flag, X = data.X, Y = data.Y,
                    Number = round.Number, Rank = (byte)i, Confirm = confirm };
                try {
                    sender.SendCollectionData(Message.Rally, notice, recipient);
                } catch (InvalidOperationException) {
                    lock (host) {
                        if (host.Current == round) host.Leave(recipient, true);
                    }
                    if (!net.IsStarted) break;
                }
            }
        });
    }
}
