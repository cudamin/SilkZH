using System;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Skin;

// Paints the feather burst spawned for a player's double jump with the same
// palette and emblem language as the player's party outfit. The vanilla prefab,
// particle motion and glow are untouched; only the particle sheet is swapped.
[DisallowMultipleComponent]
internal sealed class WingPaint : MonoBehaviour {
    private const string WingChildName = "debris_particle_fling";
    private FacePaint? _wearer;
    private ParticleSystemRenderer? _renderer;
    private Material? _sourceMaterial;
    private Material? _material;
    private Texture2D? _painted;

    /// <summary>
    /// Applies the outfit's wing paint to a spawned double jump effect, or clears
    /// it for the default outfit (0) so the original feather sheet returns.
    /// </summary>
    public static void Assign(GameObject? effect, GameObject player) {
        if (effect == null) return;
        var wearer = player.GetComponent<FacePaint>();
        if (effect.TryGetComponent<WingPaint>(out var paint)) {
            if (wearer && paint._wearer == wearer && paint._renderer && paint._material &&
                paint._renderer.sharedMaterial == paint._material) return;
            paint.Clear();
        }
        if (!wearer || !PartyOutfits.Contains(wearer.OutfitId)) return;

        var wing = effect.FindGameObjectInChildren(WingChildName);
        if (!wing || !wing.TryGetComponent<ParticleSystemRenderer>(out var renderer)) return;
        var material = renderer.sharedMaterial;
        if (!material || material.mainTexture is not Texture2D source || source.name != "down_particle" ||
            source.width != WingDesign.SourceWidth || source.height != WingDesign.SourceHeight) return;
        if (!paint) paint = effect.AddComponent<WingPaint>();
        paint.Apply(wearer, renderer, material, source);
    }

    private void Apply(FacePaint wearer, ParticleSystemRenderer renderer, Material material, Texture2D source) {
        try {
            var bytes = WingDesign.Render(ReadSource(source), source.width, source.height, wearer.OutfitId);
            if (bytes == null) return;
            _renderer = renderer;
            _sourceMaterial = material;
            _wearer = wearer;
            wearer.OutfitCleared += Clear;
            _painted = new Texture2D(WingDesign.Width, WingDesign.Height, TextureFormat.RGBA32, false) {
                name = "双跳羽翼·" + PartyOutfits.Name(wearer.OutfitId),
                wrapMode = TextureWrapMode.Clamp,
                filterMode = source.filterMode
            };
            _painted.LoadRawTextureData(bytes);
            _painted.Apply(false, true);
            _material = new Material(material) { mainTexture = _painted };
            renderer.sharedMaterial = _material;
        } catch (Exception ex) {
            Clear();
            Logger.Warn("Could not paint the double jump wings: " + ex.Message);
        }
    }

    // Sample the unreadable vanilla texture once through a temporary render target.
    private static byte[] ReadSource(Texture2D source) {
        var prior = RenderTexture.active;
        var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        var frame = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        try {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
            return frame.GetRawTextureData();
        } finally {
            RenderTexture.active = prior;
            RenderTexture.ReleaseTemporary(target);
            Destroy(frame);
        }
    }

    private void Clear() {
        if (_wearer != null) _wearer.OutfitCleared -= Clear;
        _wearer = null;
        if (_renderer != null && _material != null && _renderer.sharedMaterial == _material) {
            _renderer.sharedMaterial = _sourceMaterial;
        }
        _renderer = null;
        _sourceMaterial = null;
        if (_material != null) {
            Destroy(_material);
            _material = null;
        }
        if (_painted != null) {
            Destroy(_painted);
            _painted = null;
        }
    }

    private void OnDestroy() => Clear();
}
