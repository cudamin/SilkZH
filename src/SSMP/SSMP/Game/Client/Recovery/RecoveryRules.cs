using System.Collections.Generic;

namespace SSMP.Game.Client.Recovery;

// A reliable roster retry is dispatched after this tick's ordinary scene entries.
// Keep at most one room's worth of entries for five seconds, keyed by connection ID.
internal sealed class PendingEntries<T> where T : class {
    private readonly List<(ushort Id, T Data, float Until)> _entries = new();

    internal void Hold(ushort id, T data, float now) {
        Discard(id);
        if (_entries.Count >= CoopLimit.Total) _entries.RemoveAt(0);
        _entries.Add((id, data, now + 5f));
    }

    internal T? Take(ushort id, float now) {
        Expire(now);
        return Discard(id);
    }

    internal T? Peek(ushort id, float now) {
        Expire(now);
        foreach (var entry in _entries) {
            if (entry.Id == id) return entry.Data;
        }
        return null;
    }

    internal T? Discard(ushort id) {
        for (var i = 0; i < _entries.Count; i++) {
            var entry = _entries[i];
            if (entry.Id != id) continue;
            _entries.RemoveAt(i);
            return entry.Data;
        }
        return null;
    }

    internal void Expire(float now) {
        while (_entries.Count > 0 && now >= _entries[0].Until) _entries.RemoveAt(0);
    }

    internal void Clear() => _entries.Clear();
}

// PlayerUpdate is unreliable. Repeat the last stop/turn once so a single dropped packet
// cannot leave a stationary teammate at the wrong spot. There is no idle heartbeat.
internal sealed class PoseSync {
    private bool _known, _right;
    private float _x, _y;
    private long _lastMove, _repeatPosition, _repeatFacing;

    internal void Reset() => _known = false;

    internal (bool Position, bool Facing) Sample(long now, float x, float y, bool right, int sendIntervalMs) {
        if (!float.IsFinite(x) || !float.IsFinite(y)) return default;
        // Millisecond timestamps are truncated. Allow 16 ms frames for the normal 17 ms tick.
        var dx = x - _x;
        var dy = y - _y;
        var moved = !_known || (dx * dx + dy * dy >= 1e-10f && now - _lastMove >= System.Math.Max(16, sendIntervalMs - 1));
        var turned = !_known || right != _right;
        var position = moved || now >= _repeatPosition;
        var facing = turned || now >= _repeatFacing;

        if (position) {
            _x = x;
            _y = y;
            _lastMove = now;
            _repeatPosition = moved ? now + 350 : long.MaxValue;
        }
        if (facing) {
            _right = right;
            _repeatFacing = turned ? now + 350 : long.MaxValue;
        }
        _known = true;
        return (position, facing);
    }
}

// ServerInfo has no map snapshot. Coalesce simultaneous joins and send a second copy
// after the new player's map hooks have had time to initialise, even if nobody moves.
internal sealed class MapReplay {
    private sealed class Pending(ushort id, float now) {
        public readonly ushort Id = id;
        public float First = now + .5f;
        public float FollowUp = now + 3f;
        public bool Ready;
    }

    private readonly List<Pending> _joining = new();

    internal void Joined(ushort id, float now) {
        Left(id);
        _joining.Add(new Pending(id, now));
    }

    // An initial save transfer can outlast both timers. Reply once to that peer's first
    // announcement, never to every map packet (which would cause a feedback loop).
    internal void Ready(ushort id, float now) {
        foreach (var peer in _joining) {
            if (peer.Id != id || peer.Ready) continue;
            peer.Ready = true;
            if (float.IsNegativeInfinity(peer.FollowUp)) peer.First = now;
            break;
        }
    }

    internal void Left(ushort id) => _joining.RemoveAll(peer => peer.Id == id);

    internal bool Due(float now) {
        // A broadcast reaches all present peers. Recompute the shared deadlines from
        // those still here, so a departed player cannot fire or defer either one.
        var first = float.PositiveInfinity;
        var last = float.NegativeInfinity;
        foreach (var peer in _joining) {
            first = System.Math.Min(first, peer.First);
            last = System.Math.Max(last, peer.FollowUp);
        }
        var followUp = !float.IsNegativeInfinity(last) && now >= last;
        if (now < first && !followUp) return false;

        for (var i = _joining.Count - 1; i >= 0; i--) {
            var peer = _joining[i];
            peer.First = float.PositiveInfinity;
            if (followUp) peer.FollowUp = float.NegativeInfinity;
            if (peer.Ready && float.IsNegativeInfinity(peer.FollowUp)) _joining.RemoveAt(i);
        }
        return true;
    }

    internal void Reset() => _joining.Clear();
}

internal enum LinkNotice { None, Slow, Recovered }

// A zero RTT means no estimate yet. Require three consecutive samples on the same side
// of the hysteresis band and avoid counting a loading screen as more samples.
internal sealed class LatencyWatch {
    private float _next;
    private int _count;
    private bool _slow;

    internal LinkNotice Sample(float now, int rtt) {
        if (now < _next) return LinkNotice.None;
        if (now > _next + 1f) _count = 0;
        _next = now + 1f;
        if (rtt <= 0 || (_slow ? rtt > 150 : rtt < 250)) {
            _count = 0;
            return LinkNotice.None;
        }
        if (++_count < 3) return LinkNotice.None;
        _count = 0;
        _slow = !_slow;
        return _slow ? LinkNotice.Slow : LinkNotice.Recovered;
    }

    internal void Reset() {
        _next = 0;
        _count = 0;
        _slow = false;
    }
}
