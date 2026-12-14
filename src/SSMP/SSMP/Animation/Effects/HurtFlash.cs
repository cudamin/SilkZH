using SSMP.Internals;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (Silkbound) Another player took a hit (their hero's Recoil, which the game plays only on damage): their copy here
/// flashes red, so a partner's hit shows (2026-11-24 report: only the recoil pose showed it).
/// </summary>
internal class HurtFlash : AnimationEffect {
    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (playerObject.GetComponent<SpriteFlash>() is { } flash) {
            flash.Flash(new Color(1f, 0.15f, 0.15f), 0.9f, 0.01f, 0.2f, 0.35f);
        }
    }
}
