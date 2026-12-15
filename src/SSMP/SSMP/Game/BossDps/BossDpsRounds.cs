using System.Collections.Generic;

namespace SSMP.Game;

// One connection's contributions. Only the latest round in a scene can take hits,
// but a retry must not discard the previous round while its final report is pending.
internal sealed class BossDpsRounds {
    internal enum Presentation { Ignore, Chat, Panel }

    internal sealed class Fight(string scene, uint round) {
        internal readonly string Scene = scene;
        internal readonly uint Round = round;
        internal string? Boss;
        internal bool Visited, Finished;
        internal long Damage, SentDamage;
        internal uint Hits, SentHits;
        internal float NextReportAt;

        internal void Credit(int damage) {
            Damage = System.Math.Min(BossDpsRules.MaxDamage, Damage + damage);
            Hits = System.Math.Min(BossDpsRules.MaxHits, Hits + 1);
        }
    }

    private readonly Dictionary<(string, uint), Fight> _pending = new();
    private readonly Dictionary<string, uint> _latest = new();
    // An entrant can land a hit before the first Begin reaches this connection.
    // Keep only confirmed boss hits from this visit and recheck the exact body on Begin.
    private const float FirstHitSeconds = 1f;
    private readonly Queue<(string Name, string Path, int Damage, float At)> _early = new();
    private string _earlyScene = "";

    internal void Clear() {
        _pending.Clear();
        _latest.Clear();
        _early.Clear();
        _earlyScene = "";
    }

    private Fight? FindOrStart(string scene, uint round) {
        if (_pending.TryGetValue((scene, round), out var fight)) return fight;
        if (_latest.TryGetValue(scene, out var previous) && round <= previous) return null;
        _latest[scene] = round;
        return _pending[(scene, round)] = new Fight(scene, round);
    }

    // Older hosts broadcast to the whole room. A notification alone cannot prove
    // participation. Remember visits so leaving before Finish still sends the final.
    internal Fight? Current(string scene, float now = 0f) {
        if (_early.Count > 0 && _earlyScene != scene) _early.Clear();
        while (_early.Count > 0 && now - _early.Peek().At > FirstHitSeconds) _early.Dequeue();
        if (!_latest.TryGetValue(scene, out var round) || !_pending.TryGetValue((scene, round), out var fight) ||
            fight.Finished || fight.Boss == null) return null;
        fight.Visited = true;
        return fight;
    }

    internal void Hit(string scene, string possibleBosses, string name, string path, int before, int after,
        PartyActivity activity, float now) {
        if (before <= 0 || after >= before ||
            activity is PartyActivity.Down or PartyActivity.Respawning or PartyActivity.Watching or PartyActivity.Loading) return;
        var fight = Current(scene, now);
        var damage = before - System.Math.Max(0, after);
        if (fight != null) {
            if (BossDpsRules.IsBoss(fight.Boss, name, path)) fight.Credit(damage);
        } else if (!_latest.ContainsKey(scene) && _early.Count < 32 && BossDpsRules.IsBoss(possibleBosses, name, path)) {
            _earlyScene = scene;
            _early.Enqueue((name, path, damage, now));
        }
    }

    // Begin and Finish can overtake each other. Whichever arrives second returns
    // the one final report we owe. A null Boss means Begin has not arrived yet.
    internal Fight? Begin(string scene, uint round, string boss, bool here, float now = 0f) {
        var fight = FindOrStart(scene, round);
        if (fight == null || fight.Boss != null) return null;
        fight.Boss = boss;
        fight.Visited |= here;
        if (_earlyScene == scene) {
            foreach (var hit in _early) {
                if (here && now - hit.At <= FirstHitSeconds && BossDpsRules.IsBoss(boss, hit.Name, hit.Path))
                    fight.Credit(hit.Damage);
            }
            _early.Clear();
        }
        return fight.Finished && fight.Visited ? fight : null;
    }

    internal Fight? Finish(string scene, uint round, bool here) {
        var fight = FindOrStart(scene, round);
        if (fight == null || fight.Finished) return null;
        fight.Finished = true;
        fight.Visited |= here;
        return fight.Boss != null && fight.Visited ? fight : null;
    }

    internal Presentation Result(string scene, uint round, bool here) {
        var fight = FindOrStart(scene, round);
        if (fight == null) return Presentation.Ignore;
        _pending.Remove((scene, round));
        if (_earlyScene == scene) _early.Clear();
        if (!here && !fight.Visited) return Presentation.Ignore;
        return here && _latest[scene] == round ? Presentation.Panel : Presentation.Chat;
    }
}
