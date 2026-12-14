using UnityEngine;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, Sea of Sorrow day) Keeps the name above a player reading the right way round when they face right (their X
/// scale is -1 then). The game's KeepWorldScalePositive did this until 1.1; on 1.1 it stays on and registered with the
/// update batcher but no longer turns the name back (probe "scales Username" facing right: lossy -0.25, local
/// unchanged; the batcher swallows a failing update), so the name read backwards for both players. Late, after the
/// hero's own turn in the same frame: no frame shows it backwards.
/// </summary>
internal class NameFacing : MonoBehaviour {
    private void LateUpdate() {
        var t = transform;
        if (t.lossyScale.x >= 0f) return;
        var s = t.localScale;
        t.localScale = new Vector3(-s.x, s.y, s.z);
    }
}
