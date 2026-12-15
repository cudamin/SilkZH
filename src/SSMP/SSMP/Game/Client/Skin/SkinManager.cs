using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using SSMP.Hooks;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Skin;

/// <summary>
/// Class that manages skins for player objects.
/// </summary>
internal class SkinManager {
    private readonly Harmony _wings = new("silkbound.ssmp.zh.wings");

    /// <summary>
    /// Dictionary mapping skin IDs to PlayerSkin objects that store all relevant textures.
    /// </summary>
    private Dictionary<byte, PlayerSkin> _playerSkins;

    /// <summary>
    /// The fallback skin to use.
    /// </summary>
    private PlayerSkin? _defaultPlayerSkin;

    public SkinManager() {
        _playerSkins = new Dictionary<byte, PlayerSkin>();
    }

    /// <summary>
    /// Initialize the skin manager by loading all the skins.
    /// </summary>
    public void Initialize() {
        new SkinLoader().LoadAllSkins(ref _playerSkins);
    }

    /// <summary>
    /// Register hooks for skin-related operations.
    /// </summary>
    public void RegisterHooks() {
        // Only when the local player object is created can we retrieve the default materials from it,
        // so we register this on HeroController Start
        CustomHooks.HeroControllerStartAction += HeroControllerOnStart;
        try {
            _wings.Patch(AccessTools.Method(typeof(HeroController), "DoDoubleJump"),
                transpiler: new HarmonyMethod(typeof(SkinManager), nameof(PaintFeatherBurst)));
        } catch (Exception e) {
            Logger.Warn($"Could not register double jump outfits: {e.Message}");
        }
    }

    /// <summary>
    /// Deregister hooks for skin-related operations.
    /// </summary>
    public void DeregisterHooks() {
        CustomHooks.HeroControllerStartAction -= HeroControllerOnStart;
        _wings.UnpatchSelf();
    }

    // The local jump discards the pool result. Paint that exact instance before
    // the pop, leaving the separate Brolly Spike spawn and all other pools alone.
    private static IEnumerable<CodeInstruction> PaintFeatherBurst(IEnumerable<CodeInstruction> instructions) {
        var prefab = AccessTools.Field(typeof(HeroController), nameof(HeroController.doubleJumpEffectPrefab));
        var spawn = ((Func<GameObject, Transform, Vector3, GameObject>)ObjectPoolExtensions.Spawn).Method;
        bool feathers = false, hooked = false;
        foreach (var code in instructions) {
            yield return code;
            if (Equals(code.operand, prefab)) feathers = true;
            if (!feathers || !Equals(code.operand, spawn) || hooked) continue;
            hooked = true;
            yield return new CodeInstruction(OpCodes.Dup);
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SkinManager), nameof(PaintLocalWings)));
        }
        if (!hooked) Logger.Warn("Double jump feather spawn not found, keeping the original effect");
    }

    private static void PaintLocalWings(GameObject effect, Component hero) => WingPaint.Assign(effect, hero.gameObject);

    /// <summary>
    /// Callback method for when the HeroController is started so we can store the default skin and initialize sprites.
    /// </summary>
    private void HeroControllerOnStart() {
        // If we haven't saved the default skin already
        if (_defaultPlayerSkin == null) {
            Logger.Debug("Storing default player skin");
            StoreDefaultPlayerSkin(HeroController.instance);
        }

        InitializeSpritesOnLocalPlayer(HeroController.instance.gameObject);
        // (Silkbound) the skin the server gave this player before its hero was out (the waiting room's dress colour)
        if (LocalSkinId != 0) UpdatePlayerSkin(HeroController.instance.gameObject, LocalSkinId);
    }

    /// <summary>(Silkbound) The local player's skin id as the server last gave it, applied again to a new hero.</summary>
    public byte LocalSkinId { get; private set; }

    /// <summary>
    /// This method loads the Sprint animation on the local player to ensure that whenever the animation
    /// library is copied for skin purposes, it doesn't lack the instantiations of that animation.
    ///
    /// Note: when expanding the skin system to more sprites, update this method as well.
    /// </summary>
    /// <param name="gameObject">The GameObject of the local player.</param>
    private void InitializeSpritesOnLocalPlayer(GameObject gameObject) {
        var spriteAnimator = gameObject.GetComponent<tk2dSpriteAnimator>();
        if (spriteAnimator == null) {
            Logger.Warn("Tried to initialize sprites on local player, but SpriteAnimator is null");
            return;
        }

        var firstSpriteFrame = spriteAnimator.GetClipByName("Sprint").frames[0];
        spriteAnimator.SetSprite(firstSpriteFrame.spriteCollection, firstSpriteFrame.spriteId);

        Logger.Debug("Initialized sprites on local player");
    }

    /// <summary>
    /// Update the player skin on the given player object with the given skin ID. An ID of 0 or an ID
    /// that doesn't have a valid skin loaded, will result in the default skin being loaded.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player to update.</param>
    /// <param name="skinId">The ID of the skin to apply.</param>
    public void UpdatePlayerSkin(GameObject playerObject, byte skinId) {
        if (playerObject == null) {
            return;
        }

        // Party costumes are drawn on the player's own animated mesh. Do not change the
        // shared tk2d library or hue-shift the enamel on top of its painted colours.
        if (FacePaint.Assign(playerObject, skinId)) return;
        var playerSkin = _defaultPlayerSkin;
        var dressHue = DressColors.Hue(skinId);

        if (skinId != 0 && dressHue == null) {
            if (!_playerSkins.TryGetValue(skinId, out playerSkin)) {
                Logger.Warn($"Tried to update skin with ID: {skinId}, but there was no such skin loaded");

                playerSkin = _defaultPlayerSkin;
            }
        }

        if (playerSkin == null) {
            return;
        }

        // SetTextureInMaterialBlock(playerObject, playerSkin.KnightTexture);
        var spriteAnimator = playerObject.GetComponent<tk2dSpriteAnimator>();
        if (spriteAnimator == null) {
            Logger.Warn("Tried to update player skin, but SpriteAnimator is null");
            return;
        }

        if (playerSkin.HasHornetTexture) {
            spriteAnimator
                .GetClipByName("Idle")
                .frames[0]
                .spriteCollection
                .spriteDefinitions[0]
                .material
                .mainTexture = playerSkin.HornetTexture;
        }

        if (playerSkin.HasSprintTexture) {
            spriteAnimator
                .GetClipByName("Sprint")
                .frames[0]
                .spriteCollection
                .spriteDefinitions[0]
                .material
                .mainTexture = playerSkin.SprintTexture;
        }

        SetDressHue(spriteAnimator, dressHue);
    }

    /// <summary>
    /// (Silkbound) The dress colour on every material the hero's sprites draw with (a remote player's are its own copies,
    /// PlayerManager.MakeUniqueSpriteAnimator): the hero shader's hue shift, or none for the game's own red.
    /// </summary>
    private static void SetDressHue(tk2dSpriteAnimator spriteAnimator, float? hue) {
        var materials = new HashSet<Material>();
        foreach (var clip in spriteAnimator.Library.clips) {
            if (clip?.frames == null) continue;
            foreach (var frame in clip.frames) {
                if (frame?.spriteCollection is not { } collection) continue;
                // the drawn ones are the instances when the collection makes them (needMaterialInstance)
                foreach (var material in (collection.materials ?? []).Concat(collection.materialInsts ?? [])) {
                    if (material != null) materials.Add(material);
                }
            }
        }

        foreach (var material in materials) {
            if (hue is { } shift) {
                material.EnableKeyword("CAN_HUESHIFT");
                material.SetFloat(HueShiftId, shift);
            } else {
                material.DisableKeyword("CAN_HUESHIFT");
            }
        }
    }

    private static readonly int HueShiftId = Shader.PropertyToID("_HueShift");

    /// <summary>
    /// Updates the local player skin to the skin with the given ID.
    /// </summary>
    /// <param name="skinId">The ID of the skin to apply.</param>
    public void UpdateLocalPlayerSkin(byte skinId) {
        LocalSkinId = skinId;
        var heroController = HeroController.instance;
        // Admission normally precedes hero creation in the waiting room.
        if (heroController == null) return;

        var localPlayerObject = heroController.gameObject;
        if (localPlayerObject == null) {
            Logger.Warn("Tried to update local player skin, but HeroController object is null");
            return;
        }

        if (_defaultPlayerSkin == null && skinId != 0) StoreDefaultPlayerSkin(heroController);
        UpdatePlayerSkin(localPlayerObject, skinId);
    }

    /// <summary>
    /// Reset the local player skin to the default skin.
    /// </summary>
    public void ResetLocalPlayerSkin() {
        UpdateLocalPlayerSkin(0);
    }

    /// <summary>
    /// Store the default player skin from the given hero controller.
    /// </summary>
    /// <param name="heroController">The HeroController instance.</param>
    private void StoreDefaultPlayerSkin(HeroController heroController) {
        var localPlayerObject = heroController.gameObject;
        var spriteAnimator = localPlayerObject.GetComponent<tk2dSpriteAnimator>();

        if (spriteAnimator == null) {
            return;
        }

        // Get the hornet and sprint texture from the sprite definitions of the respective animation clips
        // in the sprite animator of the local HeroController object
        var hornetTexture = spriteAnimator
            .GetClipByName("Idle")?
            .frames[0]?
            .spriteCollection
            .spriteDefinitions[0]?
            .material
            .mainTexture as Texture2D;
        var sprintTexture = spriteAnimator
            .GetClipByName("Sprint")?
            .frames[0]?
            .spriteCollection
            .spriteDefinitions[0]?
            .material
            .mainTexture as Texture2D;

        if (hornetTexture == null) {
            Logger.Warn("Tried to store default player skin, but hornet texture was null");
            return;
        }

        if (sprintTexture == null) {
            Logger.Warn("Tried to store default player skin, but sprint texture was null");
            return;
        }

        _defaultPlayerSkin = new PlayerSkin();
        _defaultPlayerSkin.SetHornetTexture(hornetTexture);
        _defaultPlayerSkin.SetSprintTexture(sprintTexture);
    }
}
