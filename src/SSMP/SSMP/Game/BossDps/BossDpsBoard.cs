using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game;

// Apply BossRule and roster callbacks in order under the server lock. Only outgoing
// notifications wait for the main thread. A finished round can coexist with a retry.
internal sealed class BossDpsBoard(long frequency) {
    internal sealed class Peer(ushort id, string name, string identity, object connection) {
        internal readonly ushort Id = id;
        internal readonly string Name = name;
        internal readonly object Identity = string.IsNullOrEmpty(identity) ? connection : identity;
        internal readonly object Connection = connection;
    }

    internal sealed class Fighter(Peer peer) {
        internal Peer Peer = peer;
        internal long BaseDamage, Damage;
        internal uint BaseHits, Hits;
        internal bool Final;
    }

    internal sealed class Fight {
        internal string Scene = "";
        internal string Flag = "";
        internal uint Round;
        internal long StartedAt;
        internal byte Kind;
        internal double Duration;
        internal long? Deadline;
        internal readonly Dictionary<object, Fighter> Fighters = new();
    }

    internal sealed class Changes {
        internal readonly List<(Fight Fight, Peer Peer)> Begins = new();
        internal readonly List<Fight> Finishes = new();
        internal readonly List<(Fight Fight, BossDpsEntry[] Entries)> Results = new();
    }

    private readonly Dictionary<string, Fight> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Scene, uint Round), Fight> _rounds = new();
    private Changes? _pending;
    private uint _round;

    internal void Start(string scene, string flag, IEnumerable<Peer> fighters, long at) {
        if (!BossDpsRules.ValidScene(scene) || flag.Length > 128 || _active.ContainsKey(scene)) return;
        var fight = new Fight { Scene = scene, Flag = flag, Round = ++_round, StartedAt = at };
        _active.Add(scene, fight);
        _rounds.Add((scene, fight.Round), fight);
        foreach (var peer in fighters) Enter(scene, peer);
    }

    internal void Enter(string scene, Peer peer) {
        if (!_active.TryGetValue(scene, out var fight)) return;
        if (!fight.Fighters.TryGetValue(peer.Identity, out var fighter)) {
            fight.Fighters.Add(peer.Identity, new Fighter(peer));
        } else if (!ReferenceEquals(fighter.Peer.Connection, peer.Connection)) {
            // A new connection starts at zero. Re-entering on the same connection only resyncs.
            fighter.BaseDamage = fighter.Damage;
            fighter.BaseHits = fighter.Hits;
            fighter.Peer = peer;
        }
        (_pending ??= new Changes()).Begins.Add((fight, peer));
    }

    internal void End(string scene, byte kind, long at) {
        if (!BossDpsRules.ValidKind(kind) || !_active.Remove(scene, out var fight)) return;
        fight.Kind = kind;
        fight.Duration = System.Math.Min(BossDpsRules.MaxDuration,
            System.Math.Max(0, at - fight.StartedAt) / (double)frequency);
        (_pending ??= new Changes()).Finishes.Add(fight);
    }

    internal void FinishSent(Fight fight, long now) {
        fight.Deadline ??= now + (long)(BossDpsRules.SettleSeconds * frequency);
    }

    internal bool Receive(Peer source, string scene, uint round, long damage, uint hits, bool final, long now) {
        if (!BossDpsRules.ValidReport(scene, round, damage, hits) ||
            !_rounds.TryGetValue((scene, round), out var fight) || now >= fight.Deadline ||
            !fight.Fighters.TryGetValue(source.Identity, out var fighter) ||
            !ReferenceEquals(source.Connection, fighter.Peer.Connection)) return false;
        var total = System.Math.Min(BossDpsRules.MaxDamage, fighter.BaseDamage + damage);
        if (total < fighter.Damage) return false;
        fighter.Damage = total;
        fighter.Hits = System.Math.Max(fighter.Hits, System.Math.Min(BossDpsRules.MaxHits, fighter.BaseHits + hits));
        if (final && fight.Kind != 0) fighter.Final = true;
        return true;
    }

    internal Changes? Drain(long now) {
        var changes = _pending;
        _pending = null;
        foreach (var fight in _rounds.Values) {
            if (fight.Deadline is not { } deadline ||
                (now < deadline && !fight.Fighters.Values.All(fighter => fighter.Final))) continue;
            var entries = fight.Fighters.Values.Select(f => new BossDpsEntry {
                Id = f.Peer.Id, Name = f.Peer.Name, Damage = f.Damage, Hits = f.Hits
            });
            // The existing result format accepts at most one full room of entries.
            var ranked = BossDpsRules.Rank(entries).Take(CoopLimit.Total).ToArray();
            (changes ??= new Changes()).Results.Add((fight, ranked));
        }
        if (changes != null) {
            foreach (var (fight, _) in changes.Results) _rounds.Remove((fight.Scene, fight.Round));
        }
        return changes;
    }

    internal void Clear() {
        _active.Clear();
        _rounds.Clear();
        _pending = null;
    }
}
