using System;
using System.Collections.Generic;

namespace SSMP.Game;

// Tracks scenes with a live BossRule round from the Begin/Finish notifications sent to
// this client. Round numbers only move forward: a late Begin for an older round must
// not reactivate a scene, a late Begin for a finished round must not either, and an
// old Finish must not end a newer round in the same scene.
internal sealed class BossFightState {
    private const int FinishedLimit = 64;

    private readonly Dictionary<string, uint> _latest = new(StringComparer.Ordinal);
    private readonly Dictionary<string, uint> _active = new(StringComparer.Ordinal);
    private readonly HashSet<(string Scene, uint Round)> _finished = new();
    private readonly Queue<(string Scene, uint Round)> _order = new();

    internal void Begin(string scene, uint round) {
        if (!BossDpsRules.ValidScene(scene) || !BossDpsRules.ValidRound(round)) return;
        if (_latest.TryGetValue(scene, out var latest) && round < latest) return;
        if (_finished.Contains((scene, round))) return;
        _latest[scene] = round;
        _active[scene] = round;
    }

    internal void Finish(string scene, uint round) {
        if (!BossDpsRules.ValidScene(scene) || !BossDpsRules.ValidRound(round)) return;
        if (!_latest.TryGetValue(scene, out var latest) || round > latest) _latest[scene] = round;
        if (_active.TryGetValue(scene, out var active) && active == round) _active.Remove(scene);
        if (!_finished.Add((scene, round))) return;
        _order.Enqueue((scene, round));
        if (_order.Count > FinishedLimit) _finished.Remove(_order.Dequeue());
    }

    internal bool Active(string scene) => BossDpsRules.ValidScene(scene) && _active.ContainsKey(scene);

    internal void Clear() {
        _latest.Clear();
        _active.Clear();
        _finished.Clear();
        _order.Clear();
    }
}
