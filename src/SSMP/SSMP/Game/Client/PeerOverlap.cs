using System.Collections.Generic;
using UnityEngine;

namespace SSMP.Game.Client;

// Fade only the remote sprite, leaving shared materials and player names unchanged.
[DefaultExecutionOrder(-10)]
internal sealed class PeerOverlap : MonoBehaviour {
    private tk2dSprite _sprite = null!;
    private Collider2D _peer = null!;
    private Collider2D? _local;
    private OverlapFade _fade;
    private Transform? _attacks, _skills;
    private readonly List<Renderer> _renderers = new();
    private readonly List<Renderer> _hidden = new();
    private float _nextEffectScan;
    private byte _effectMode;

    private void Awake() {
        _sprite = GetComponent<tk2dSprite>();
        _peer = GetComponent<Collider2D>();
        _attacks = transform.Find("Attacks");
        _skills = transform.Find("Special Attacks");
    }

    private void LateUpdate() {
        var hero = HeroController.instance;
        if (!hero || hero.gameObject == gameObject || !hero.gameObject.activeInHierarchy || hero.cState.dead || hero.cState.transitioning) {
            Restore();
            return;
        }
        if (!_local || _local!.gameObject != hero.gameObject) _local = hero.GetComponent<Collider2D>();
        if (_local) {
            Apply(_local!.bounds, Time.unscaledDeltaTime);
            UpdateDecorations(PartyPreferences.Effects);
        }
        else Restore();
    }

    internal void Apply(Bounds local, float seconds) {
        if (!_sprite || !_peer) return;
        var peer = _peer.bounds;
        var offset = peer.center - local.center;
        var range = local.extents + peer.extents;
        var target = local.size.x > 0 && peer.size.x > 0
            ? PartyVisuals.BodyAlpha(PartyPreferences.Fade, offset.x, offset.y, range.x, range.y) : 1f;
        Tint(target, seconds);
    }

    // Only presentation layers of attached remote copies. Never stop the effect, touch
    // its collider, change a material, or suppress the primary animation or PvP warnings.
    private void UpdateDecorations(byte mode) {
        if (mode == 1 && _hidden.Count == 0) {
            _effectMode = mode;
            return;
        }
        var now = Time.unscaledTime;
        var scan = mode != _effectMode || now >= _nextEffectScan;
        if (!scan && _hidden.Count == 0) return;
        // A detached, recycled or newly harmful effect must become visible immediately,
        // even between the less frequent searches for newly spawned decoration.
        var attacks = SafeRoot(_attacks, mode);
        var skills = SafeRoot(_skills, mode);
        for (var i = _hidden.Count - 1; i >= 0; i--) {
            var renderer = _hidden[i];
            if (renderer && renderer.gameObject.activeInHierarchy && ShouldHide(renderer, mode) &&
                ((attacks && renderer.transform.IsChildOf(attacks)) || (skills && renderer.transform.IsChildOf(skills)))) continue;
            if (renderer) renderer.forceRenderingOff = false;
            _hidden.RemoveAt(i);
        }
        if (!scan) return;
        _nextEffectScan = now + .08f;
        _effectMode = mode;
        if (attacks) HideDecorations(attacks!, mode);
        if (skills) HideDecorations(skills!, mode);
    }

    private Transform? SafeRoot(Transform? root, byte mode) =>
        mode is 0 or 2 && root && root!.parent == transform && root.childCount != 0 &&
        !root.GetComponentInChildren<DamageHero>(true) ? root : null;

    private static bool ShouldHide(Renderer renderer, byte mode) =>
        PartyVisuals.HideDecoration(mode, renderer is ParticleSystemRenderer, renderer is TrailRenderer);

    private void HideDecorations(Transform root, byte mode) {
        root.GetComponentsInChildren(false, _renderers);
        foreach (var renderer in _renderers) {
            if (!renderer || renderer.forceRenderingOff || !ShouldHide(renderer, mode)) continue;
            renderer.forceRenderingOff = true;
            if (!_hidden.Contains(renderer)) _hidden.Add(renderer);
        }
        _renderers.Clear();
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
        foreach (var renderer in _hidden) if (renderer) renderer.forceRenderingOff = false;
        _hidden.Clear();
        _nextEffectScan = 0f;
    }

    // A container is returned to the player pool on disconnect or a scene change.
    private void OnDisable() {
        Restore();
        _local = null;
    }
}
