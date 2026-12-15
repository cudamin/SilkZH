using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GlobalEnums;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using TeamCherry.Localization;

// ReSharper disable NotAccessedField.Local

namespace SSMP.Hooks;

/// <summary>
/// Static class that exposes simple to subscribe to events by using MonoDetour for the underlying hooking
/// functionality.
/// </summary>
public static class EventHooks {
    /// <summary>
    /// The binding flags for obtaining certain types for hooking.
    /// </summary>
    private const BindingFlags BindingFlags = System.Reflection.BindingFlags.Public |
                                              System.Reflection.BindingFlags.NonPublic |
                                              System.Reflection.BindingFlags.Instance;

    /// <summary>
    /// Hook for UIManager.Awake.
    /// </summary>
    private static Hook? _uiManagerAwakeHook;

    /// <summary>
    /// Hook for UIManager.SetState.
    /// </summary>
    private static Hook? _uiManagerSetStateHook;

    /// <summary>
    /// Hook for UIManager.UIGoToMainMenu.
    /// </summary>
    private static Hook? _uiManagerUIGoToMainMenuHook;

    /// <summary>
    /// Hook for UIManager.ReturnToMainMenu.
    /// </summary>
    private static Hook? _uiManagerReturnToMainMenuHook;

    /// <summary>
    /// Hook for Language.Has.
    /// </summary>
    private static Hook? _languageHasHook;

    /// <summary>
    /// Hook for Language.Get.
    /// </summary>
    private static Hook? _languageGetHook;

    /// <summary>
    /// Hook for GameManager.StartNewGame.
    /// </summary>
    private static Hook? _gameManagerStartNewGameHook;

    /// <summary>
    /// Hook for GameManager.ContinueGame.
    /// </summary>
    private static Hook? _gameManagerContinueGameHook;

    /// <summary>
    /// Hook for GameManager.QuitGame.
    /// </summary>
    private static Hook? _gameManagerQuitGameHook;

    /// <summary>(coop) Hook for GameManager.RunStartNewGame: a new game's load, which the waiting room holds.</summary>
    private static Hook? _gameManagerRunStartNewGameHook;

    /// <summary>
    /// Hook for GameManager.SaveGame.
    /// </summary>
    private static Hook? _gameManagerSaveGameHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.Play.
    /// </summary>
    private static Hook? _spriteAnimatorPlayHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.WarpClipToLocalTime.
    /// </summary>
    private static Hook? _spriteAnimatorWarpClipToLocalTimeHook;

    /// <summary>
    /// Hook for tk2dSpriteAnimator.ProcessEvents.
    /// </summary>
    private static Hook? _spriteAnimatorProcessEventsHook;

    /// <summary>
    /// Hook for HeroController.Update.
    /// </summary>
    private static Hook? _heroControllerUpdateHook;

    /// <summary>
    /// Hook for HeroController.Die
    /// </summary>
    private static Hook? _heroControllerDieHook;

    /// <summary>
    /// Hook for HeroControllerUseLavaBell
    /// </summary>
    private static Hook? _heroControllerUseLavaBellHook;

    /// <summary>
    /// (coop) Hook for HeroAudioController.PlaySound, for the hero's run start.
    /// </summary>
    private static Hook? _heroAudioPlaySoundHook;

    /// <summary>
    /// (coop) Hook for HeroAudioController.PlayFootstep, for the hero's footsteps.
    /// </summary>
    private static Hook? _heroAudioPlayFootstepHook;
    private static Hook? _heartGetUpHook;
    private static Hook? _itemGetReactionHook;

    /// <summary>
    /// (coop) This game's hero reacted to an item it got (CollectableItemHeroReaction; ItemGetReaction): the effect info.
    /// </summary>
    public static event Action<byte[]>? ItemGetReacted;

    private static readonly FieldInfo? PlayedRunStart =
        typeof(HeroAudioController).GetField("playedRunStart", System.Reflection.BindingFlags.Instance |
                                                               System.Reflection.BindingFlags.NonPublic);

    private static readonly FieldInfo? PlayedWalkStart =
        typeof(HeroAudioController).GetField("playedWalkStart", System.Reflection.BindingFlags.Instance |
                                                                System.Reflection.BindingFlags.NonPublic);

    /// <summary>
    /// Hook for GameMap.PositionCompassAndCorpse.
    /// </summary>
    private static Hook? _gameMapPositionCompassAndCorpseHook;
    private static Hook? _gameMapTryOpenQuickMapHook;
    private delegate bool OpenQuickMap(GameMap self, out string displayName);

    /// <summary>
    /// Hook for GameMap.CloseQuickMap.
    /// </summary>
    private static Hook? _gameMapCloseQuickMapHook;

    /// <summary>
    /// Hook for ToolItemManager.SetEquippedCrest.
    /// </summary>
    private static Hook? _toolItemManagerSetEquippedCrestHook;

    /// <summary>
    /// Hook for <see cref="CameraLockArea"/>.<see cref="CameraLockArea.Awake"/>.
    /// </summary>
    private static Hook? _cameraLockAreaAwakeHook;

    /// <summary>
    /// Hooks for InteractableBase.AddInside.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> InteractableBaseAddInsideHooks = new();

    /// <summary>
    /// Hooks for InteractableBase.LocalAddInside.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> InteractableBaseLocalAddInsideHooks = new();

    /// <summary>
    /// Hooks for TransitionPoint.OnTriggerEnter2D.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> TransitionPointOnTriggerEnter2DHooks = new();

    /// <summary>
    /// Hooks for TransitionPoint.OnTriggerStay2D.
    /// </summary>
    private static readonly Dictionary<Action<ILContext>, ILHook> TransitionPointOnTriggerStay2DHooks = new();

    /// <summary>
    /// Event that is called after UIManager.SetState is called.
    /// </summary>
    public static event Action<UIManager, UIState>? UIManagerSetState;

    /// <summary>
    /// Event that is called after UIManager.UIGoToMainMenu is called.
    /// </summary>
    public static event Action? UIManagerUIGoToMainMenu;

    /// <summary>
    /// (Silkbound) Asked before UIManager.UIGoToMainMenu runs; true takes the call instead (the game's Back/Esc/B on
    /// the host's profile screen goes back to the multiplayer menu, not the title).
    /// </summary>
    public static Func<bool>? TakeGoToMainMenu;

    /// <summary>
    /// Event that is called after UIManager.ReturnToMainMenu is called.
    /// </summary>
    public static event Action? UIManagerReturnToMainMenu;

    /// <summary>
    /// Event that is called when Language.Has is called. Can be used to modify the return value of the call.
    /// </summary>
    public static event Func<string, string, bool?>? LanguageHas;

    /// <summary>
    /// Event that is called when Language.Get is called. Can be used to modify the return value of the call.
    /// </summary>
    public static event Func<string, string, string?>? LanguageGet;

    /// <summary>
    /// Event that is called when GameManager.StartNewGame is called.
    /// </summary>
    public static event Action? GameManagerStartNewGame;

    /// <summary>
    /// Event that is called when GameManager.ContinueGame is called.
    /// </summary>
    public static event Action? GameManagerContinueGame;

    /// <summary>
    /// (coop) Takes a save's start (GameManager.ContinueGame, or a new game's load RunStartNewGame, as a call to run
    /// later) and whether it is a new game's, and returns true to hold it: the original is then not run now. The waiting
    /// room holds the host's start until the host presses Start.
    /// </summary>
    public static Func<Action, bool, bool>? HoldGameStart;

    /// <summary>
    /// Event that is called before GameManager.QuitGame is called.
    /// </summary>
    public static event Action? GameManagerQuitGame;

    /// <summary>
    /// Event that is called when GameManager.SaveGame is called.
    /// </summary>
    public static event Action<int>? GameManagerSaveGame;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.Play is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float>? SpriteAnimatorPlay;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.WarpClipToLocalTime is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float>? SpriteAnimatorWarpClipToLocalTime;

    /// <summary>
    /// Event that is called when tk2dSpriteAnimator.ProcessEvents is called.
    /// </summary>
    public static event Action<tk2dSpriteAnimator, int, int, int>? SpriteAnimatorProcessEvents;

    /// <summary>
    /// Event that is called when HeroController.Update is called.
    /// </summary>
    public static event Action<HeroController>? HeroControllerUpdate;

    /// <summary>
    /// Event that executes when HeroController.Die is called
    /// The first parameter is nonLethal, the second is frostDeath.
    /// </summary>
    public static event Action<bool, bool>? HeroControllerDie;

    /// <summary>
    /// Event that is called when HeroController.UseLavaBell is called.
    /// </summary>
    public static event Action? UseLavaBell;

    /// <summary>
    /// (coop) Event that is called when this game's hero plays her run start (<see cref="Game.Client.HeroSteps"/>).
    /// </summary>
    public static event Action? HeroRunStart;

    /// <summary>
    /// (coop) Event that is called when this game's hero plays a footstep (HeroAudioController.OnPlayFootstep fired).
    /// </summary>
    public static event Action? HeroFootstep;

    /// <summary>
    /// (coop) This game's Silk Heart played one of its hero's get-up clip tables (HeartGetUp): the effect info of the
    /// play (its state and action).
    /// </summary>
    public static event Action<byte[]>? HeartGetUpPlayed;

    /// <summary>
    /// The world map positioned its compass or the quick map opened successfully.
    /// </summary>
    public static event Action<GameMap>? GameMapPositionCompassAndCorpse;

    /// <summary>
    /// Event that is called when GameMap.CloseQuickMap is called.
    /// </summary>
    public static event Action<GameMap>? GameMapCloseQuickMap;

    /// <summary>
    /// Event that is called when ToolItemManager.SetEquippedCrest is called.
    /// </summary>
    public static event Action<Action<string>, string>? ToolItemManagerSetEquippedCrest;

    /// <summary>
    /// Event that is called when <see cref="CameraLockArea"/>.<see cref="CameraLockArea.Awake"/> is called.
    /// </summary>
    public static event Action<CameraLockArea>? CameraLockAreaAwake;

    /// <summary>
    /// Event that is called when the IL for InteractableBase.AddInside is generated.
    /// </summary>
    public static event Action<ILContext>? InteractableBaseAddInsideIL {
        add => AddIlHookEvent(
            value,
            typeof(InteractableBase).GetMethod(nameof(InteractableBase.AddInside), BindingFlags),
            InteractableBaseAddInsideHooks
        );
        remove => RemoveIlHookEvent(value, InteractableBaseAddInsideHooks);
    }

    /// <summary>
    /// Event that is called when the IL for InteractableBase.LocalAddInside is generated.
    /// </summary>
    public static event Action<ILContext>? InteractableBaseLocalAddInsideIL {
        add => AddIlHookEvent(
            value,
            typeof(InteractableBase).GetMethod(nameof(InteractableBase.LocalAddInside), BindingFlags),
            InteractableBaseLocalAddInsideHooks
        );
        remove => RemoveIlHookEvent(value, InteractableBaseLocalAddInsideHooks);
    }

    /// <summary>
    /// Event that is called when the IL for TransitionPoint.OnTriggerEnter2D is generated.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    public static event Action<ILContext>? TransitionPointOnTriggerEnter2DIL {
        add => AddIlHookEvent(
            value,
            typeof(TransitionPoint).GetMethod(nameof(TransitionPoint.OnTriggerEnter2D), BindingFlags),
            TransitionPointOnTriggerEnter2DHooks
        );
        remove => RemoveIlHookEvent(value, TransitionPointOnTriggerEnter2DHooks);
    }

    /// <summary>
    /// Event that is called when the IL for TransitionPoint.OnTriggerStay2D is generated.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    public static event Action<ILContext>? TransitionPointOnTriggerStay2DIL {
        add => AddIlHookEvent(
            value,
            typeof(TransitionPoint).GetMethod(nameof(TransitionPoint.OnTriggerStay2D), BindingFlags),
            TransitionPointOnTriggerStay2DHooks
        );
        remove => RemoveIlHookEvent(value, TransitionPointOnTriggerStay2DHooks);
    }

    /// <summary>
    /// Initializes all the hooks. 
    /// </summary>
    internal static void Initialize() {
        _uiManagerAwakeHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.Awake), BindingFlags),
            OnUIManagerAwake
        );

        _uiManagerSetStateHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.SetState)),
            OnUIManagerSetState
        );
        _uiManagerUIGoToMainMenuHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.UIGoToMainMenu)),
            OnUIManagerUIGoToMainMenu
        );
        _uiManagerReturnToMainMenuHook = new Hook(
            typeof(UIManager).GetMethod(nameof(UIManager.ReturnToMainMenu)),
            OnUIManagerReturnToMainMenu
        );

        _gameManagerStartNewGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.StartNewGame)),
            OnGameManagerStartNewGame
        );
        _gameManagerContinueGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.ContinueGame)),
            OnGameManagerContinueGame
        );
        _gameManagerQuitGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.QuitGame)),
            OnGameManagerQuitGame
        );
        _gameManagerRunStartNewGameHook = new Hook(
            typeof(GameManager).GetMethod(nameof(GameManager.RunStartNewGame)),
            OnGameManagerRunStartNewGame
        );
        _gameManagerSaveGameHook = new Hook(
            typeof(GameManager).GetMethod(
                nameof(GameManager.SaveGame),
                BindingFlags,
                null,
                [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)],
                null
            ),
            OnGameManagerSaveGame
        );

        _spriteAnimatorPlayHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.Play),
                [typeof(tk2dSpriteAnimationClip), typeof(float), typeof(float)]
            ),
            OnSpriteAnimatorPlay
        );
        _spriteAnimatorWarpClipToLocalTimeHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.WarpClipToLocalTime),
                BindingFlags
            ),
            OnSpriteAnimatorWarpClipToLocalTime
        );
        _spriteAnimatorProcessEventsHook = new Hook(
            typeof(tk2dSpriteAnimator).GetMethod(
                nameof(tk2dSpriteAnimator.ProcessEvents),
                BindingFlags
            ),
            OnSpriteAnimatorProcessEvents
        );

        _heroControllerUpdateHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.Update), BindingFlags),
            OnHeroControllerUpdate
        );

        _heroControllerDieHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.Die), BindingFlags),
            OnHeroControllerDie
        );

        _heroControllerUseLavaBellHook = new Hook(
            typeof(HeroController).GetMethod(nameof(HeroController.UseLavaBell), BindingFlags),
            OnUseLavaBell
        );

        _heroAudioPlaySoundHook = new Hook(
            typeof(HeroAudioController).GetMethod(nameof(HeroAudioController.PlaySound), BindingFlags),
            OnHeroAudioPlaySound
        );
        _itemGetReactionHook = new Hook(
            typeof(CollectableItemHeroReaction).GetMethod("InternalDoReaction", BindingFlags),
            OnItemGetReaction
        );
        _heartGetUpHook = new Hook(
            typeof(HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable).GetMethod(
                nameof(HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable.OnEnter), BindingFlags),
            OnPlayRandomAudioClipTable
        );
        _heroAudioPlayFootstepHook = new Hook(
            typeof(HeroAudioController).GetMethod(nameof(HeroAudioController.PlayFootstep), BindingFlags),
            OnHeroAudioPlayFootstep
        );

        _gameMapPositionCompassAndCorpseHook = new Hook(
            typeof(GameMap).GetMethod(nameof(GameMap.PositionCompassAndCorpse)),
            OnGameMapPositionCompassAndCorpse
        );
        _gameMapTryOpenQuickMapHook = new Hook(
            typeof(GameMap).GetMethod(nameof(GameMap.TryOpenQuickMap)),
            OnGameMapTryOpenQuickMap
        );
        _gameMapCloseQuickMapHook = new Hook(
            typeof(GameMap).GetMethod(nameof(GameMap.CloseQuickMap)),
            OnGameMapCloseQuickMap
        );

        _toolItemManagerSetEquippedCrestHook = new Hook(
            typeof(ToolItemManager).GetMethod(nameof(ToolItemManager.SetEquippedCrest)),
            OnToolItemManagerSetEquippedCrest
        );

        _cameraLockAreaAwakeHook = new Hook(
            typeof(CameraLockArea).GetMethod(nameof(CameraLockArea.Awake), BindingFlags),
            OnCameraLockAreaAwake
        );
    }

    /// <summary>
    /// Add a subscriber to an IL Hook event with the given value for the event subscription and the given dictionary
    /// that backs the subscriptions.
    /// </summary>
    /// <param name="value">The action to invoke for modifying the IL.</param>
    /// <param name="methodBase">The method base to IL hook.</param>
    /// <param name="backingDict">The dictionary containing subscriptions for this event.</param>
    private static void AddIlHookEvent(
        Action<ILContext>? value,
        MethodBase? methodBase,
        Dictionary<Action<ILContext>, ILHook> backingDict
    ) {
        if (value == null || methodBase == null) {
            return;
        }

        if (backingDict.TryGetValue(value, out var hook)) {
            hook.Dispose();
        }

        backingDict[value] = new ILHook(
            methodBase,
            value.Invoke
        );
    }

    /// <summary>
    /// Remove a subscriber from an IL Hook event with the given value for the event subscription and the given
    /// dictionary that backs the subscriptions.
    /// </summary>
    /// <param name="value">The action that was used for modifying the IL.</param>
    /// <param name="backingDict">The dictionary containing subscriptions for this event.</param>
    private static void RemoveIlHookEvent(
        Action<ILContext>? value,
        Dictionary<Action<ILContext>, ILHook> backingDict
    ) {
        if (value == null) {
            return;
        }

        if (backingDict.TryGetValue(value, out var hook)) {
            hook.Dispose();
            backingDict.Remove(value);
        }
    }

    private static void OnUIManagerAwake(Action<UIManager> orig, UIManager self) {
        orig(self);

        _languageHasHook = new Hook(
            typeof(Language).GetMethod("Has", [typeof(string), typeof(string)]),
            OnLanguageHas
        );
        _languageGetHook = new Hook(
            typeof(Language).GetMethod("Get", [typeof(string), typeof(string)]),
            OnLanguageGet
        );
    }

    private static void OnUIManagerSetState(Action<UIManager, UIState> orig, UIManager self, UIState state) {
        orig(self, state);

        UIManagerSetState?.Invoke(self, state);
    }

    private static void OnUIManagerUIGoToMainMenu(Action<UIManager> orig, UIManager self) {
        if (TakeGoToMainMenu?.Invoke() == true) return;
        orig(self);

        UIManagerUIGoToMainMenu?.Invoke();
    }

    private static IEnumerator OnUIManagerReturnToMainMenu(Func<UIManager, IEnumerator> orig, UIManager self) {
        UIManagerReturnToMainMenu?.Invoke();

        return orig(self);
    }

    private static bool OnLanguageHas(Func<string, string, bool> orig, string key, string sheet) {
        var result = LanguageHas?.Invoke(key, sheet);
        return result ?? orig(key, sheet);
    }

    private static string OnLanguageGet(Func<string, string, string> orig, string key, string sheet) {
        var result = LanguageGet?.Invoke(key, sheet);
        return result ?? orig(key, sheet);
    }

    private static void OnGameManagerStartNewGame(
        Action<GameManager, bool, bool> orig,
        GameManager self,
        bool permaDeathMode,
        bool bossRushMode
    ) {
        // (coop) runs whole: it makes the new game's PlayerData before its load starts, and the waiting room holds only
        // that load (OnGameManagerRunStartNewGame); held here whole, the server was built from whatever save the menu
        // had loaded last
        orig(self, permaDeathMode, bossRushMode);

        GameManagerStartNewGame?.Invoke();
    }

    /// <summary>
    /// (coop) A new game's load: held by the waiting room (<see cref="HoldGameStart"/>) as a coroutine to start later.
    /// </summary>
    private static IEnumerator OnGameManagerRunStartNewGame(Func<GameManager, IEnumerator> orig, GameManager self) {
        if (HoldGameStart?.Invoke(() => self.StartCoroutine(orig(self)), true) == true) {
            return Nothing();
        }

        return orig(self);

        static IEnumerator Nothing() {
            yield break;
        }
    }

    private static void OnGameManagerContinueGame(Action<GameManager> orig, GameManager self) {
        if (HoldGameStart?.Invoke(() => orig(self), false) != true) {
            orig(self);
        }

        GameManagerContinueGame?.Invoke();
    }

    private static IEnumerator OnGameManagerQuitGame(Func<GameManager, IEnumerator> orig, GameManager self) {
        GameManagerQuitGame?.Invoke();

        return orig(self);
    }

    private static void OnGameManagerSaveGame(
        Action<GameManager, int, Action<bool>, bool, AutoSaveName> orig,
        GameManager self,
        int saveSlot,
        Action<bool> ogCallback,
        bool withAutoSave,
        AutoSaveName autoSaveName
    ) {
        orig(self, saveSlot, ogCallback, withAutoSave, autoSaveName);

        try {
            GameManagerSaveGame?.Invoke(saveSlot);
        } catch (Exception e) {
            Logging.Logger.Error($"Exception thrown in GameManagerSaveGame event:\n{e}");
        }
    }

    private static void OnSpriteAnimatorPlay(
        Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float> orig,
        tk2dSpriteAnimator self,
        tk2dSpriteAnimationClip clip,
        float clipStartTime,
        float overrideFps
    ) {
        orig(self, clip, clipStartTime, overrideFps);

        SpriteAnimatorPlay?.Invoke(self, clip, clipStartTime, overrideFps);
    }

    private static void OnSpriteAnimatorWarpClipToLocalTime(
        Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float> orig,
        tk2dSpriteAnimator self,
        tk2dSpriteAnimationClip clip,
        float time
    ) {
        orig(self, clip, time);

        SpriteAnimatorWarpClipToLocalTime?.Invoke(self, clip, time);
    }

    private static void OnSpriteAnimatorProcessEvents(
        Action<tk2dSpriteAnimator, int, int, int> orig,
        tk2dSpriteAnimator self,
        int start,
        int last,
        int direction
    ) {
        orig(self, start, last, direction);

        SpriteAnimatorProcessEvents?.Invoke(self, start, last, direction);
    }

    private static void OnHeroControllerUpdate(Action<HeroController> orig, HeroController self) {
        orig(self);

        HeroControllerUpdate?.Invoke(self);
    }

    private static IEnumerator OnHeroControllerDie(
        Func<HeroController, bool, int, IEnumerator> orig,
        HeroController self,
        bool nonLethal,
        int deathType  // HeroController.DeathTypes (private enum): 0 Normal, 1 Frost, 2 Salt
    ) {
        // ponytail: a Salt death (Sea of Sorrow) plays the normal death for others; send the type when its look is known
        HeroControllerDie?.Invoke(nonLethal, deathType == 1);

        return orig(self, nonLethal, deathType);
    }

    private static void OnUseLavaBell(Action<HeroController> orig, HeroController self) {
        orig(self);

        UseLavaBell?.Invoke();
    }

    private static void OnHeroAudioPlaySound(
        Action<HeroAudioController, GlobalEnums.HeroSounds, bool> orig,
        HeroAudioController self,
        GlobalEnums.HeroSounds soundEffect,
        bool playVibration
    ) {
        var start = soundEffect == GlobalEnums.HeroSounds.FOOTSTEPS_WALK ? PlayedWalkStart : PlayedRunStart;
        var footsteps = soundEffect is GlobalEnums.HeroSounds.FOOTSTEPS_RUN or GlobalEnums.HeroSounds.FOOTSTEPS_WALK;
        var before = footsteps && start?.GetValue(self) is true;

        orig(self, soundEffect, playVibration);

        if (!footsteps || HeroRunStart == null) return;
        var hero = self.GetComponent<HeroController>();
        if (Game.Client.HeroSteps.RunStarted(true, before, start?.GetValue(self) is true,
                hero != null && hero.cState.transitioning)) {
            HeroRunStart.Invoke();
        }
    }

    private static void OnItemGetReaction(
        Action<CollectableItemHeroReaction, UnityEngine.Vector2?, bool> orig, CollectableItemHeroReaction self, UnityEngine.Vector2? effectOffset,
        bool smallEffect
    ) {
        orig(self, effectOffset, smallEffect);
        var offset = effectOffset ?? UnityEngine.Vector2.zero;
        if (Game.Client.ItemGetReaction.Info(smallEffect, offset.x, offset.y) is { } info) ItemGetReacted?.Invoke(info);
    }

    private static void OnPlayRandomAudioClipTable(
        Action<HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable> orig,
        HutongGames.PlayMaker.Actions.PlayRandomAudioClipTable self
    ) {
        orig(self);
        if (HeartGetUpPlayed == null || self.Fsm == null || self.State == null) return;
        if (!Game.Client.HeartGetUp.Sends(self.Fsm.GameObject != null ? self.Fsm.GameObject.name : null, self.Fsm.Name)) {
            return;
        }

        var info = Game.Client.HeartGetUp.Info(System.Array.IndexOf(self.Fsm.States, self.State),
            System.Array.IndexOf(self.State.Actions, self));
        if (info != null) HeartGetUpPlayed.Invoke(info);
    }

    private static void OnHeroAudioPlayFootstep(Action<HeroAudioController> orig, HeroAudioController self) {
        if (HeroFootstep == null) {
            orig(self);
            return;
        }

        // the game fires OnPlayFootstep only when the footstep plays (CanPlayFootsteps, not blocked)
        var played = false;
        void Mark() => played = true;
        self.OnPlayFootstep += Mark;
        try {
            orig(self);
        } finally {
            self.OnPlayFootstep -= Mark;
        }

        if (played) HeroFootstep.Invoke();
    }

    private static void OnGameMapPositionCompassAndCorpse(Action<GameMap> orig, GameMap self) {
        orig(self);

        GameMapPositionCompassAndCorpse?.Invoke(self);
    }

    // Quick maps call PositionCompassAndCorpseNoUpdate directly, bypassing the world map hook.
    private static bool OnGameMapTryOpenQuickMap(OpenQuickMap orig, GameMap self, out string displayName) {
        var opened = orig(self, out displayName);
        if (opened) GameMapPositionCompassAndCorpse?.Invoke(self);
        return opened;
    }

    private static void OnGameMapCloseQuickMap(Action<GameMap> orig, GameMap self) {
        orig(self);

        GameMapCloseQuickMap?.Invoke(self);
    }

    private static void OnToolItemManagerSetEquippedCrest(Action<string> orig, string crestId) {
        if (ToolItemManagerSetEquippedCrest == null) {
            orig(crestId);
            return;
        }

        ToolItemManagerSetEquippedCrest.Invoke(orig, crestId);
    }

    private static void OnCameraLockAreaAwake(Action<CameraLockArea> orig, CameraLockArea self) {
        orig(self);

        CameraLockAreaAwake?.Invoke(self);
    }
}
