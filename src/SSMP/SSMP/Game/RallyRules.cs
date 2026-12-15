using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game;

internal enum RallyStep { Wait, Cancel, EnterRoom, Position, Done }
internal enum RallyAnswer { Pending, Travel, Stay }

internal static class RallyRules {
    internal const int Timeout = 45;
    internal const int InviteSeconds = 15;

    // Rotate the first choice by the recipient's rank, not its potentially sparse player ID.
    // Keep the source's own point as the last resort on a narrow ledge.
    private static readonly float[] Sides = { 1.1f, -1.1f, 2.35f, -2.35f, 3.6f, -3.6f };
    internal static IEnumerable<float> Offsets(byte rank) {
        for (var i = 0; i < Sides.Length; i++) yield return Sides[(rank + i) % Sides.Length];
        yield return 0f;
    }

    internal static RallyAnswer Answer(float age, bool accept, bool decline) =>
        decline || age >= InviteSeconds ? RallyAnswer.Stay : accept ? RallyAnswer.Travel : RallyAnswer.Pending;

    // The same boss may appear in more than one scene, and a room may have multiple bosses.
    internal static string Key(string flag, string scene) => flag + "@" + scene;

    internal static RallyStep Decide(bool valid, bool ready, bool sameRoom, bool loadingRequested,
        bool inArena, bool sourceHere, float age) {
        if (!valid || age >= Timeout) return RallyStep.Cancel;
        if (!ready) return RallyStep.Wait;
        if (!sameRoom) return loadingRequested ? RallyStep.Wait : RallyStep.EnterRoom;
        if (inArena) return RallyStep.Done;
        return sourceHere ? RallyStep.Position : RallyStep.Wait;
    }
}

// The host serializes access to this board. No game objects, callbacks or clocks live here.
internal sealed class RallyHost {
    internal sealed class Round {
        internal readonly uint Number;
        internal readonly ushort Source;
        internal readonly string Key;
        internal readonly double Deadline;
        internal readonly ushort[] Recipients;
        internal readonly HashSet<ushort> Pending;

        internal Round(uint number, ushort source, string key, double now, ushort[] recipients) {
            Number = number;
            Source = source;
            Key = key;
            Deadline = now + RallyRules.Timeout;
            Recipients = recipients;
            Pending = new HashSet<ushort>(recipients);
        }
    }

    private uint _serial;
    private readonly Dictionary<ushort, double> _byPlayer = new();
    private readonly Dictionary<string, double> _byBoss = new(StringComparer.Ordinal);
    private readonly Dictionary<ushort, uint> _lastClosed = new();
    internal Round? Current { get; private set; }

    // Expire first so the caller can notify outstanding recipients before issuing a new trip.
    internal Round? Start(ushort source, string key, double now, IEnumerable<ushort> players, uint seen) {
        // A competing trigger sent before this player saw the winning invitation can arrive
        // after their decline, arrival or cancellation. Never let it pull everyone back.
        if (seen > _serial || _lastClosed.TryGetValue(source, out var closed) && seen < closed) return null;
        if (Current != null || _byPlayer.TryGetValue(source, out var last) && now - last < 5 ||
            _byBoss.TryGetValue(key, out last) && now - last < 10) return null;
        var peers = players.Where(id => id != source).Distinct().OrderBy(id => id).ToArray();
        if (peers.Length == 0) return null;
        _byPlayer[source] = _byBoss[key] = now;
        return Current = new Round(++_serial, source, key, now, peers);
    }

    internal void Finish(uint number, ushort player) {
        if (Current is not { } round || round.Number != number || !round.Pending.Remove(player)) return;
        _lastClosed[player] = number;
        if (round.Pending.Count == 0) Current = null;
    }

    internal Round? Cancel() {
        var round = Current;
        if (round == null) return null;
        Current = null;
        // Pending peers receive the reliable cancellation instead of sending a reply.
        foreach (var id in round.Pending) _lastClosed[id] = round.Number;
        _byPlayer.Remove(round.Source);
        _byBoss.Remove(round.Key);
        return round;
    }

    internal Round? Expire(double now) => Current is { } round && now >= round.Deadline ? Cancel() : null;

    internal Round? Leave(ushort id, bool disconnected) {
        if (disconnected) {
            _byPlayer.Remove(id);
            _lastClosed.Remove(id);
        }
        if (Current is not { } round) return null;
        if (round.Source == id) return Cancel();
        // Other players must be able to change rooms on the way to the arena.
        if (disconnected && round.Pending.Remove(id) && round.Pending.Count == 0) Current = null;
        return null;
    }

    internal void Reset() {
        Current = null;
        _byPlayer.Clear();
        _byBoss.Clear();
        _lastClosed.Clear();
    }
}

// Reliable addon messages can arrive out of order, including a cancellation before its invitation.
internal sealed class RallyInbox {
    internal uint Newest { get; private set; }
    internal bool Open(uint number) {
        if (number <= Newest) return false;
        Newest = number;
        return true;
    }

    internal bool Close(uint number) {
        if (number == 0 || number < Newest) return false;
        Newest = number;
        return true;
    }

    internal void Reset() => Newest = 0;
}
