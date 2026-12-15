using System;
using System.Collections.Generic;
using SSMP.Api.Client;
using SSMP.Api.Server;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace SSMP.Game;

// Dedicated add-on channel for end-of-fight DPS settlement. Every message is reliable:
// a lost final report or result would silently corrupt the summary.
internal static class BossDpsWire {
    internal enum Message : byte { Begin = 1, Report = 2, Finish = 3, Result = 4 }

    internal sealed class Begin : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Scene = "";
        public string Flag = "";
        public uint Round;

        public void WriteData(IPacket packet) {
            packet.Write(Scene);
            packet.Write(Flag);
            packet.Write(Round);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString();
            Flag = packet.ReadString();
            Round = packet.ReadUInt();
        }
    }

    internal sealed class Report : IQueuedAddonData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Scene = "";
        public uint Round;
        public long Damage;
        public uint Hits;
        public bool Final;

        public bool TryMerge(IQueuedAddonData newer) {
            if (newer is not Report next || next.Round != Round || next.Scene != Scene) return false;
            Damage = System.Math.Max(Damage, next.Damage);
            Hits = System.Math.Max(Hits, next.Hits);
            Final |= next.Final;
            return true;
        }

        public void WriteData(IPacket packet) {
            packet.Write(Scene);
            packet.Write(Round);
            packet.Write(Damage);
            packet.Write(Hits);
            packet.Write(Final);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString();
            Round = packet.ReadUInt();
            Damage = packet.ReadLong();
            Hits = packet.ReadUInt();
            Final = packet.ReadBool();
        }
    }

    internal sealed class Finish : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Scene = "";
        public uint Round;
        public byte Kind;
        public float Duration;

        public void WriteData(IPacket packet) {
            packet.Write(Scene);
            packet.Write(Round);
            packet.Write(Kind);
            packet.Write(Duration);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString();
            Round = packet.ReadUInt();
            Kind = packet.ReadByte();
            Duration = packet.ReadFloat();
        }
    }

    internal sealed class ResultEntry {
        internal ushort Id;
        internal string Name = "";
        internal long Damage;
        internal uint Hits;

        internal void Write(IPacket packet) {
            packet.Write(Id);
            packet.Write(Name);
            packet.Write(Damage);
            packet.Write(Hits);
        }

        internal void Read(IPacket packet) {
            Id = packet.ReadUShort();
            Name = packet.ReadString();
            Damage = packet.ReadLong();
            Hits = packet.ReadUInt();
        }
    }

    internal sealed class Result : IPacketData {
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public string Scene = "";
        public string Flag = "";
        public uint Round;
        public byte Kind;
        public float Duration;
        public List<ResultEntry> Entries = new();
        internal bool Invalid;

        public void WriteData(IPacket packet) {
            packet.Write(Scene);
            packet.Write(Flag);
            packet.Write(Round);
            packet.Write(Kind);
            packet.Write(Duration);
            packet.Write((byte)System.Math.Min(byte.MaxValue, Entries.Count));
            for (var i = 0; i < Entries.Count && i < byte.MaxValue; i++) Entries[i].Write(packet);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString();
            Flag = packet.ReadString();
            Round = packet.ReadUInt();
            Kind = packet.ReadByte();
            Duration = packet.ReadFloat();
            var count = packet.ReadByte();
            Entries.Clear();
            if (count > CoopLimit.Total) {
                Invalid = true;
                return;
            }
            for (var i = 0; i < count; i++) {
                var entry = new ResultEntry();
                entry.Read(packet);
                Entries.Add(entry);
            }
        }
    }

    private static bool ValidResult(Result result) {
        if (result.Invalid || !BossDpsRules.ValidScene(result.Scene) || result.Flag.Length > 128 || !BossDpsRules.ValidRound(result.Round) ||
            !BossDpsRules.ValidKind(result.Kind) || !BossDpsRules.ValidSeconds(result.Duration) ||
            result.Entries.Count > CoopLimit.Total) return false;
        foreach (var entry in result.Entries) {
            if (entry.Name.Length > 64 || !BossDpsRules.ValidDamage(entry.Damage) || !BossDpsRules.ValidHits(entry.Hits))
                return false;
        }

        return true;
    }

    internal static void RegisterClient(ClientAddon addon, IClientApi api) {
        var net = api.NetClient;
        var sender = net.GetNetworkSender<Message>(addon);
        // The server sends Begin, Finish and Result as collections: several fights can
        // start or settle in the same network tick. SSMP unpacks each element to a handler.
        var receiver = net.GetNetworkReceiver<Message>(addon, id => id switch {
            Message.Begin => new PacketDataCollection<Begin>(),
            Message.Finish => new PacketDataCollection<Finish>(),
            Message.Result => new PacketDataCollection<Result>(),
            _ => new Report()
        });
        var client = new BossDpsClient(api.ClientManager, (scene, round, damage, hits, final) => {
            if (!net.IsConnected || !addon.Id.HasValue) return;
            try {
                sender.SendSingleData(Message.Report, new Report {
                    Scene = scene, Round = round, Damage = damage, Hits = hits, Final = final
                });
            } catch (InvalidOperationException) when (!net.IsConnected || !addon.Id.HasValue) {
                // Disconnect won the race with the network queue.
            }
        });
        receiver.RegisterPacketHandler<Begin>(Message.Begin, data => {
            if (!net.IsConnected || !addon.Id.HasValue || !BossDpsRules.ValidScene(data.Scene) ||
                data.Flag.Length > 128 || !BossDpsRules.ValidRound(data.Round)) return;
            client.ReceiveBegin(data.Scene, data.Flag, data.Round);
        });
        receiver.RegisterPacketHandler<Finish>(Message.Finish, data => {
            if (!net.IsConnected || !addon.Id.HasValue || !BossDpsRules.ValidScene(data.Scene) ||
                !BossDpsRules.ValidRound(data.Round) || !BossDpsRules.ValidKind(data.Kind) ||
                !BossDpsRules.ValidSeconds(data.Duration)) return;
            client.ReceiveFinish(data.Scene, data.Round, data.Kind, data.Duration);
        });
        receiver.RegisterPacketHandler<Result>(Message.Result, data => {
            if (!net.IsConnected || !addon.Id.HasValue || !ValidResult(data)) return;
            client.ReceiveResult(data.Scene, data.Round, data.Kind, data.Duration, data.Entries);
        });
    }

    internal static void RegisterServer(ServerAddon addon, IServerApi api) {
        var net = api.NetServer;
        var sender = net.GetNetworkSender<Message>(addon);
        var receiver = net.GetNetworkReceiver<Message>(addon, _ => new Report());
        void Send<T>(Message message, T data, ushort peer) where T : IPacketData, new() {
            if (!net.IsStarted || !addon.Id.HasValue) return;
            try {
                sender.SendCollectionData(message, data, peer);
            } catch (InvalidOperationException) {
                // The peer may leave between the roster snapshot and enqueue.
            }
        }

        var server = new BossDpsServer(
            api.ServerManager,
            (peer, data) => Send(Message.Begin, data, peer),
            (peer, data) => Send(Message.Finish, data, peer),
            (peer, data) => Send(Message.Result, data, peer)
        );
        receiver.RegisterPacketHandler<Report>(Message.Report, (source, report) => server.Receive(source, report));
    }
}
