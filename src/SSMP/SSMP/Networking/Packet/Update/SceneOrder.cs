using System.Collections.Generic;

namespace SSMP.Networking.Packet.Update;

// One receive stream per connection. A room snapshot supersedes older peer events,
// but a peer can have moved again while that snapshot was in flight.
internal sealed class SceneOrder {
    private readonly Dictionary<ushort, long> _peers = new();
    private long _latest;
    private long _room = long.MinValue;

    // Follow every packet, even during a long stay in one room, so a 16-bit wrap
    // between two scene changes cannot make the second change look older.
    public long Number(ushort sequence) {
        var number = _latest + unchecked((short) (sequence - _latest));
        if (number > _latest) _latest = number;
        return number;
    }

    public bool TakeRoom(long number) {
        if (number <= _room) return false;
        _room = number;
        return true;
    }

    public bool PeerChangedSince(ushort id, long number) => _peers.TryGetValue(id, out var last) && last >= number;

    public bool TakePeer(ushort id, long number) {
        if (number <= _room || PeerChangedSince(id, number)) return false;
        _peers[id] = number;
        return true;
    }
}
