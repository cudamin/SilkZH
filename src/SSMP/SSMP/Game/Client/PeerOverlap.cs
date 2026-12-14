using UnityEngine;

namespace SSMP.Game.Client;

// Fade only the remote sprite, leaving shared materials and player names unchanged.
[DefaultExecutionOrder(-10)]
internal sealed class PeerOverlap : MonoBehaviour {
    private tk2dSprite _sprite = null!;
    private Collider2D _peer = null!;
    private Collider2D? _local;
    private OverlapFade _fade;

    private void Awake() {
        _sprite = GetComponent<tk2dSprite>();
        _peer = GetComponent<Collider2D>();
    }

    private void LateUpdate() {
        var hero = HeroController.instance;
        if (!hero || !hero.gameObject.activeInHierarchy || hero.cState.dead || hero.cState.transitioning) {
            Restore();
            return;
        }
        if (!_local || _local!.gameObject != hero.gameObject) _local = hero.GetComponent<Collider2D>();
        if (_local) Apply(_local!.bounds, Time.unscaledDeltaTime);
        else Restore();
    }

    internal void Apply(Bounds local, float seconds) {
        if (!_sprite || !_peer) return;
        var peer = _peer.bounds;
        var offset = peer.center - local.center;
        var range = local.extents + peer.extents;
        var target = local.size.x > 0 && peer.size.x > 0
            ? OverlapFade.Target(offset.x, offset.y, range.x, range.y) : 1f;
        Tint(target, seconds);
    }

    private void Tint(float target, float seconds) {
        var color = _sprite.color;
        var alpha = _fade.Step(color.a, target, seconds);
        if (alpha == color.a) return;
        color.a = alpha;
        _sprite.color = color;
    }

    private void Restore() {
        if (_sprite) Tint(1f, 1f);
        _fade = default;
    }

    // A container is returned to the player pool on disconnect or a scene change.
    private void OnDisable() {
        Restore();
        _local = null;
    }
}
