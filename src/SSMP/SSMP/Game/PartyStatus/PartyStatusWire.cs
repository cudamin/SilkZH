using System;
using System.Collections.Generic;
using System.Diagnostics;
using SSMP.Api.Client;
using SSMP.Api.Server;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace SSMP.Game;

// This addon has its own negotiated ID. No additions to PlayerUpdate, PlayerConnect or save data.
internal static class PartyStatusWire {
    private enum Message : byte { Status }

    // Full snapshots replace one another. A short repeat after a change and a slow heartbeat
    // recover dropped packets without holding up gameplay or replaying obsolete HUD events.
    private class Report : IPacketData {
        public bool IsReliable => false;
        public bool DropReliableDataIfNewerExists => true;
        internal uint Value;
        internal ushort Sequence;
        public virtual void WriteData(IPacket packet) {
            packet.Write(Value);
            packet.Write(Sequence);
        }
        public virtual void ReadData(IPacket packet) {
            Value = packet.ReadUInt();
            Sequence = packet.ReadUShort();
        }
    }

    private sealed class Notice : Report {
        internal ushort Source;
        public override void WriteData(IPacket packet) {
            base.WriteData(packet);
            packet.Write(Source);
        }
        public override void ReadData(IPacket packet) {
            base.ReadData(packet);
            Source = packet.ReadUShort();
        }
    }

    internal static void RegisterClient(ClientAddon addon, IClientApi api) {
        var net = api.NetClient;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new PacketDataCollection<Notice>());
        var client = new PartyStatusClient(api.ClientManager, (value, sequence) => {
            if (!net.IsConnected || !addon.Id.HasValue) return;
            try {
                sender.SendSingleData(Message.Status, new Report { Value = value, Sequence = sequence });
            } catch (InvalidOperationException) when (!net.IsConnected || !addon.Id.HasValue) {
                // Disconnect won the race with the network queue.
            }
        });
        // The client dispatcher unwraps notices on the Unity main thread.
        receiver.RegisterPacketHandler<Notice>(Message.Status, notice => {
            if (net.IsConnected && addon.Id.HasValue)
                client.Receive(notice.Source, notice.Value, notice.Sequence);
        });
    }

    internal static void RegisterServer(ServerAddon addon, IServerApi api) {
        var net = api.NetServer;
        var manager = api.ServerManager;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new Report());
        var accepted = new Dictionary<ushort, (long At, ushort Sequence)>();
        ushort broadcast = 0;
        manager.PlayerDisconnectEvent += player => { lock (accepted) accepted.Remove(player.Id); };
        manager.ServerShutdownEvent += () => { lock (accepted) accepted.Clear(); };
        receiver.RegisterPacketHandler<Report>(Message.Status, (source, report) => {
            if (!net.IsStarted || !addon.Id.HasValue || !PartyStatusRules.Valid(report.Value)) return;
            ushort serial;
            lock (accepted) {
                if (!manager.TryGetPlayer(source, out _)) return;
                var now = Stopwatch.GetTimestamp();
                if (accepted.TryGetValue(source, out var prior) &&
                    (now - prior.At < Stopwatch.Frequency / PartyStatusRules.ReportsPerSecond ||
                     !PartyStatusRules.Newer(report.Sequence, prior.Sequence))) return;
                accepted[source] = (now, report.Sequence);
                // Client counters restart at rejoin. A server serial keeps a previous occupant's
                // last delayed notice from outranking the replacement's first health update.
                serial = unchecked(++broadcast);
            }

            // The host supplies the source. A collection preserves updates from several players
            // arriving during the same network tick. No position or scene name is broadcast here.
            var notice = new Notice { Source = source, Sequence = serial, Value = report.Value };
            foreach (var peer in manager.Players) {
                if (peer.Id == source) continue;
                try {
                    sender.SendCollectionData(Message.Status, notice, peer.Id);
                } catch (InvalidOperationException) {
                    if (!net.IsStarted || !addon.Id.HasValue) break;
                    // A peer can leave between the roster snapshot and enqueue.
                }
            }
        });
    }
}
