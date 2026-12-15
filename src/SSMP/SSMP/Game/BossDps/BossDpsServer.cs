using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SSMP.Api.Server;
using SSMP.Util;

namespace SSMP.Game;

// BossRule's server tracker is the fight authority. Its start and outcome events are queued
// here, then network sends happen on the main thread after our lock is released.
internal sealed class BossDpsServer {
    private static BossDpsServer? _current;

    private readonly IServerManager _manager;
    private readonly Action<ushort, BossDpsWire.Begin> _sendBegin;
    private readonly Action<ushort, BossDpsWire.Finish> _sendFinish;
    private readonly Action<ushort, BossDpsWire.Result> _sendResult;
    private readonly object _gate = new();
    private readonly BossDpsBoard _board = new(Stopwatch.Frequency);

    internal BossDpsServer(
        IServerManager manager,
        Action<ushort, BossDpsWire.Begin> sendBegin,
        Action<ushort, BossDpsWire.Finish> sendFinish,
        Action<ushort, BossDpsWire.Result> sendResult
    ) {
        _manager = manager;
        _sendBegin = sendBegin;
        _sendFinish = sendFinish;
        _sendResult = sendResult;
        _current = this;
        manager.ServerShutdownEvent += Clear;
        manager.PlayerEnterSceneEvent += Enter;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
    }

    internal static void NotifyStart(string scene, string flag, IEnumerable<ushort> fighters) {
        var current = _current;
        if (current == null) return;
        lock (current._gate) {
            var at = Stopwatch.GetTimestamp();
            var ids = new HashSet<ushort>(fighters);
            var participants = current._manager.Players.Where(p => ids.Contains(p.Id) || p.CurrentScene == scene);
            current._board.Start(scene, flag, participants.Select(Participant), at);
        }
    }

    internal static void NotifyOutcome(string scene, byte kind) {
        var current = _current;
        if (current == null) return;
        lock (current._gate) current._board.End(scene, kind, Stopwatch.GetTimestamp());
    }

    // The server already uses this identity for reconnects. It never goes on the DPS wire.
    private static BossDpsBoard.Peer Participant(IServerPlayer player) =>
        new(player.Id, player.Username, player.AuthKey, player);

    private bool Connected(BossDpsBoard.Peer peer) => ReferenceEquals(peer.Connection, _manager.GetPlayer(peer.Id));

    private void Enter(IServerPlayer player) {
        // Joining and reconnecting both enter a scene after the initial handshake.
        lock (_gate) {
            if (ReferenceEquals(player, _manager.GetPlayer(player.Id)))
                _board.Enter(player.CurrentScene, Participant(player));
        }
    }

    internal void Receive(ushort source, BossDpsWire.Report report) {
        lock (_gate) {
            if (!_manager.TryGetPlayer(source, out var player)) return;
            _board.Receive(Participant(player), report.Scene, report.Round, report.Damage, report.Hits,
                report.Final, Stopwatch.GetTimestamp());
        }
    }

    private void Tick() {
        if (_current != this) return;
        BossDpsBoard.Changes? changes;
        lock (_gate) changes = _board.Drain(Stopwatch.GetTimestamp());
        if (changes == null) return;

        foreach (var (fight, peer) in changes.Begins) {
            if (Connected(peer)) _sendBegin(peer.Id, new BossDpsWire.Begin {
                Scene = fight.Scene, Flag = fight.Flag, Round = fight.Round
            });
        }

        foreach (var fight in changes.Finishes) {
            var data = new BossDpsWire.Finish {
                Scene = fight.Scene, Round = fight.Round, Kind = fight.Kind, Duration = (float)fight.Duration
            };
            foreach (var fighter in fight.Fighters.Values) {
                if (Connected(fighter.Peer)) _sendFinish(fighter.Peer.Id, data);
            }
            lock (_gate) _board.FinishSent(fight, Stopwatch.GetTimestamp());
        }

        foreach (var (fight, entries) in changes.Results) {
            var data = new BossDpsWire.Result {
                Scene = fight.Scene, Flag = fight.Flag, Round = fight.Round, Kind = fight.Kind,
                Duration = (float)fight.Duration
            };
            foreach (var entry in entries) {
                data.Entries.Add(new BossDpsWire.ResultEntry {
                    Id = entry.Id, Name = entry.Name, Damage = entry.Damage, Hits = entry.Hits
                });
            }

            foreach (var fighter in fight.Fighters.Values) {
                if (Connected(fighter.Peer)) _sendResult(fighter.Peer.Id, data);
            }
        }
    }

    private void Clear() {
        lock (_gate) _board.Clear();
    }
}
