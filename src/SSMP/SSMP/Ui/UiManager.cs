using System;
using System.Collections;
using System.Collections.Generic;
using GlobalEnums;
using SSMP.Api.Client;
using SSMP.Game.Settings;
using SSMP.Hooks;
using SSMP.Networking.Client;
using SSMP.Networking.Transport.Common;
using SSMP.Ui.Chat;
using SSMP.Ui.GameMenu;
using SSMP.Util;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Ui;

/// <inheritdoc />
internal class UiManager : IUiManager {
    #region Constants
    
    /// <summary>
    /// The font size for normal text elements (24 pixels).
    /// Used for general UI labels and buttons.
    /// </summary>
    public const int NormalFontSize = 24;

    /// <summary>
    /// The font size for chat messages (22 pixels).
    /// Slightly smaller for better chat readability.
    /// </summary>
    public const int ChatFontSize = 22;

    /// <summary>
    /// The font size for subtitle and secondary text (22 pixels).
    /// </summary>
    public const int SubTextFontSize = 22;
    
    /// <summary>
    /// The localhost IP address used for self-connecting.
    /// When hosting, the host automatically connects to their own server using this address.
    /// </summary>
    private const string LocalhostAddress = "127.0.0.1";
    
    /// <summary>
    /// Button name for the multiplayer menu button in the main menu.
    /// </summary>
    private const string MultiplayerButtonName = "StartMultiplayerButton";
    
    /// <summary>
    /// Localization key for the multiplayer button text.
    /// </summary>
    private const string MultiplayerButtonKey = "StartMultiplayerBtn";
    
    /// <summary>
    /// Localization sheet name for main menu text.
    /// </summary>
    private const string MainMenuSheet = "MainMenu";
    
    /// <summary>
    /// Name of the back button in save profile menu.
    /// </summary>
    private const string BackButtonName = "BackButton";

    /// <summary>
    /// Corner Main Menu donation button object name and URL.
    /// </summary>
    private const string SupportButtonName = "SupportKofiButton";

    private const string SupportKofiUrl = "https://ko-fi.com/dahshan228";


    #endregion

    #region Singleton Accessors

    /// <summary>
    /// Shorthand accessor for the GameManager singleton instance.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static GameManager GM => GameManager.instance;

    /// <summary>
    /// Shorthand accessor for the UIManager singleton instance.
    /// Hollow Knight's built-in UI manager for menu navigation.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static UIManager UM => UIManager.instance;

    /// <summary>
    /// Shorthand accessor for the InputHandler singleton instance.
    /// Handles keyboard/controller input for Hollow Knight.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static InputHandler IH => InputHandler.Instance;

    #endregion

    #region Static Fields

    /// <summary>
    /// Root GameObject containing all multiplayer UI elements.
    /// Persists across scene changes (DontDestroyOnLoad).
    /// </summary>
    internal static GameObject? UiGameObject;

    /// <summary>
    /// The chat box component for in-game text communication.
    /// Visible during gameplay for sending and receiving messages.
    /// </summary>
    internal static ChatBox InternalChatBox = null!;

    /// <summary>
    /// Event raised when text is submitted in the chat box.
    /// Subscribers process the message for network transmission.
    /// </summary>
    internal static event Action<string>? ChatInputEvent;

    #endregion

    #region Events

    /// <summary>
    /// Event raised when the user requests to start hosting a server from the UI.
    /// Parameters: address, port, username, transport type, fallback address.
    /// </summary>
    public event Action<string, int, string, TransportType, string?>? RequestServerStartHostEvent;

    /// <summary>
    /// Event raised when the user requests to stop hosting the current server.
    /// </summary>
    public event Action? RequestServerStopHostEvent;

    /// <summary>
    /// (coop) The host pressed Start in the waiting room: the server starts the game (ModServerManager).
    /// </summary>
    public event Action? RequestGameStartEvent;

    /// <summary>
    /// (coop) The host's picked save's start (ContinueGame or StartNewGame), held until the host starts the game.
    /// </summary>
    private Action? _heldGameStart;

    /// <summary>(coop) Whether this game holds its host's start (it hosts and waits in the waiting room).</summary>
    public bool HasHeldGame => _heldGameStart != null;

    /// <summary>(coop) Whether the held start is a new game's (the host picked an empty slot).</summary>
    private bool _heldNewGame;

    /// <summary>(coop) Whether this game holds its host's start and that start is a new game's.</summary>
    public bool HeldNewGame => HasHeldGame && _heldNewGame;

    /// <summary>
    /// Event raised when the user requests to connect to a server from the UI.
    /// Parameters: address, port, username, transport type, is auto-connect (localhost), fallback address.
    /// </summary>
    public event Action<string, int, string, TransportType, bool, string?>? RequestClientConnectEvent;

    /// <summary>
    /// Event raised when the user requests to disconnect from the current server.
    /// </summary>
    public event Action? RequestClientDisconnectEvent;

    /// <inheritdoc />
    public event Action? MultiplayerButtonPressed;

    #endregion

    #region Fields

    /// <summary>
    /// Mod settings instance containing user preferences.
    /// Used to load saved connection details and display settings.
    /// </summary>
    private readonly ModSettings _modSettings;

    /// <summary>
    /// Network client instance for checking connection state.
    /// Used to determine if UI should show connected/disconnected state.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The connection interface UI component.
    /// Provides host/join controls and connection status display.
    /// </summary>
    private ConnectInterface _connectInterface = null!;

    /// <summary>
    /// (Silkbound) The multiplayer menu in the game's own style, made on the first Start Multiplayer (and again if the
    /// game destroyed it); null while SSMP's own panel is used instead (a game piece it is made of is missing).
    /// </summary>
    private MultiplayerMenu? _menu;

    /// <summary>(Silkbound) The game-style menu could not be made: SSMP's own panel is used from then on.</summary>
    private bool _menuUnavailable;

    /// <summary>(Silkbound) Whether a multiplayer menu is up: the game-style one or SSMP's own panel.</summary>
    internal bool MultiplayerMenuShown => _connectGroup.IsActive() || _menu is { Shown: true };

    /// <summary>
    /// Unity EventSystem for handling UI input and navigation.
    /// Required for button clicks and keyboard navigation.
    /// </summary>
    private EventSystem _eventSystem = null!;
    
    /// <summary>
    /// Component group controlling visibility of connection UI elements.
    /// Shown in main menu, hidden during gameplay.
    /// </summary>
    private ComponentGroup _connectGroup = null!;

    /// <summary>
    /// Component group for in-game UI elements (chat, ping).
    /// Shown during gameplay, hidden in menus and non-gameplay scenes.
    /// </summary>
    private ComponentGroup? _inGameGroup;
    
    /// <summary>
    /// The ping display interface showing network latency.
    /// Only visible when connected to a server.
    /// </summary>
    private PingInterface _pingInterface = null!;

    /// <summary>
    /// Original event triggers for the save selection screen's back button.
    /// Stored when overridden to return to multiplayer menu instead of main menu.
    /// Restored when exiting save selection.
    /// </summary>
    private List<EventTrigger.Entry> _originalBackTriggers = null!;

    /// <summary>
    /// Callback action executed when save slot selection finishes.
    /// Boolean parameter: true if save was selected, false if back button was pressed.
    /// </summary>
    private Action<bool>? _saveSlotSelectedAction;

    /// <summary>
    /// Whether the save slot selection menu is currently active/opening.
    /// Prevents re-entrancy and duplicate hook registration.
    /// </summary>
    private bool _isSlotSelectionActive;

    /// <summary>
    /// The head of the multiplayer menu hook chain.
    /// Starts as the bare transition; each registered hook wraps it.
    /// </summary>
    private Action _multiplayerMenuChain;

    #endregion

    #region Properties

    /// <summary>
    /// Public accessor for the connect interface.
    /// Used by server manager to access MmsClient for HolePunch lobby cleanup.
    /// </summary>
    public ConnectInterface ConnectInterface => _connectInterface;

    /// <summary>
    /// Gets the chat box interface for sending and receiving messages.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown if UiManager not initialized yet</exception>
    public IChatBox ChatBox {
        get {
            if (InternalChatBox == null) {
                throw new InvalidOperationException("UiManager is not initialized yet, cannot obtain chat box");
            }

            return InternalChatBox;
        }
    }

    #endregion

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UiManager"/> class.
    /// </summary>
    /// <param name="modSettings">Mod settings for loading user preferences</param>
    /// <param name="netClient">Network client for checking connection state</param>
    public UiManager(ModSettings modSettings, NetClient netClient) {
        _modSettings = modSettings;
        _netClient = netClient;
        _multiplayerMenuChain = () => UM.StartCoroutine(GoToMultiplayerMenu());
    }

    /// <inheritdoc />
    public void RegisterMultiplayerMenuHook(Action<Action> hook) {
        var previous = _multiplayerMenuChain;
        _multiplayerMenuChain = () => hook(previous);
    }

    #endregion

    #region Initialization

    /// <summary>
    /// Initializes the UI manager by creating all UI components and registering event hooks.
    /// Should be called once during mod startup.
    /// </summary>
    /// <remarks>
    /// Initialization process:
    /// 1. Registers hooks for UI state changes (paused, scene changes)
    /// 2. Registers language hooks for multiplayer button text
    /// 3. Sets up event hooks for menu navigation
    /// 4. Creates all UI components (connection menu, chat, ping)
    /// 5. Registers input checking for hotkeys
    /// </remarks>
    public void Initialize() {
        RegisterEventHooks();
        SetupUi();
        
        MonoBehaviourUtil.Instance.OnUpdateEvent += CheckKeyBinds;
        
        // Hook to make sure that after game completion cutscenes we do not head to the main menu, but stay hosting/
        // connected to the server. Otherwise, if the host would go to the main menu, every other player would be
        // disconnected
        // On.CutsceneHelper.DoSceneLoad += (orig, self) => {
        //     if (!_netClient.IsConnected) {
        //         orig(self);
        //         return;
        //     }
        //
        //     var sceneName = self.gameObject.scene.name;
        //     
        //     Logger.Debug($"DoSceneLoad of CutsceneHelper for next scene type: {self.nextSceneType}, scene name: {sceneName}");
        //
        //     var toMainMenu = self.nextSceneType.Equals(CutsceneHelper.NextScene.MainMenu) 
        //                      || self.nextSceneType.Equals(CutsceneHelper.NextScene.MainMenuNoSave);
        //     if (self.nextSceneType.Equals(CutsceneHelper.NextScene.PermaDeathUnlock)) {
        //         toMainMenu |= GM.GetStatusRecordInt("RecPermadeathMode") != 0;
        //     }
        //
        //     if (toMainMenu) {
        //         if (PlayerData.instance.GetInt("permadeathMode") != 0) {
        //             // We are running Steel Soul mode, so we disconnect and go to main menu instead of reloading to
        //             // the last save point
        //             Logger.Debug("  NextSceneType is main menu, disconnecting because of Steel Soul");
        //             
        //             RequestClientDisconnectEvent?.Invoke();
        //             RequestServerStopHostEvent?.Invoke();
        //             
        //             orig(self);
        //             return;
        //         }
        //         
        //         Logger.Debug("  NextSceneType is main menu, transitioning to last save point instead");
        //         
        //         GameManager.instance.ContinueGame();
        //         return;
        //     }
        //
        //     orig(self);
        // };
        
    }

    /// <summary>
    /// Registers all event hooks for UI state management and menu integration.
    /// </summary>
    private void RegisterEventHooks() {
        RegisterUiStateHooks();
        RegisterLanguageHooks();
        RegisterMenuHooks();
    }

    /// <summary>
    /// Registers hooks for UI state changes (pause, scene changes).
    /// </summary>
    private void RegisterUiStateHooks() {
        EventHooks.UIManagerSetState += OnUiStateChanged;
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnSceneChanged;
    }

    /// <summary>
    /// Registers language system hooks for multiplayer button text.
    /// </summary>
    private void RegisterLanguageHooks() {
        EventHooks.LanguageHas += OnLanguageHas;
        EventHooks.LanguageGet += OnLanguageGet;
    }

    /// <summary>
    /// Registers menu navigation hooks.
    /// </summary>
    private void RegisterMenuHooks() {
        EventHooks.UIManagerUIGoToMainMenu += TryAddMultiplayerScreen;
        EventHooks.UIManagerReturnToMainMenu += OnReturnToMainMenu;
        // (Silkbound) Esc/B on the profile screen opened for hosting: as its Back button (else the title, with the
        // slot hooks still set, so the next Start Game would host)
        EventHooks.TakeGoToMainMenu = () => {
            if (!_isSlotSelectionActive || UM.menuState != MainMenuState.SAVE_PROFILES) return false;
            OnSaveMenuBackPressed();
            return true;
        };
    }

    #endregion

    #region Event Handlers

    /// <summary>
    /// Handles UI state changes to show/hide in-game UI elements.
    /// </summary>
    private void OnUiStateChanged(object _, UIState state) {
        var shouldShow = state != UIState.PAUSED && !SceneUtil.IsNonGameplayScene(SceneUtil.GetCurrentSceneName());
        _inGameGroup?.SetActive(shouldShow);
    }

    /// <summary>
    /// Handles scene changes to manage UI visibility and event system state.
    /// </summary>
    private void OnSceneChanged(UnityEngine.SceneManagement.Scene oldScene, UnityEngine.SceneManagement.Scene newScene) {
        var isNonGameplayScene = SceneUtil.IsNonGameplayScene(newScene.name);

        if (_eventSystem != null) {
            _eventSystem.enabled = !isNonGameplayScene;
        }

        _inGameGroup?.SetActive(!isNonGameplayScene);
        // (Silkbound) the game makes its pause menu again with the title: the code row on it again
        PauseInviteCode.Ensure();
    }

    /// <summary>
    /// Handles language system queries for custom text keys.
    /// </summary>
    private bool? OnLanguageHas(string key, string sheet) =>
        IsMultiplayerButtonKey(key, sheet) ? true : null;

    /// <summary>
    /// Provides localized text for custom UI elements.
    /// </summary>
    private string? OnLanguageGet(string key, string sheet) =>
        IsMultiplayerButtonKey(key, sheet) ? "多人游戏" : null;

    /// <summary>
    /// Checks if the provided key and sheet match the multiplayer button localization.
    /// </summary>
    private static bool IsMultiplayerButtonKey(string key, string sheet) =>
        key == MultiplayerButtonKey && sheet == MainMenuSheet;

    /// <summary>
    /// Handles return to main menu by disconnecting from server.
    /// </summary>
    private void OnReturnToMainMenu() {
        RequestClientDisconnectEvent?.Invoke();
        RequestServerStopHostEvent?.Invoke();
    }

    #endregion

    #region UI Setup

    /// <summary>
    /// Sets up all UI components including canvas, event system, and multiplayer interfaces.
    /// Creates the UI hierarchy and initializes all interface components.
    /// </summary>
    private void SetupUi() {
        Resources.FontManager.LoadFonts();
        
        CreateRootCanvas();
        CreateEventSystem();
        CreateUiComponents();
        RegisterInterfaceCallbacks();
        PauseInviteCode.Label = () =>
            MenuChoices.PauseCode(_connectInterface.HostedVia, _connectInterface.InviteCode, _modSettings.ShowInviteCode);
        PauseInviteCode.Code = () => _connectInterface.InviteCode;

        TryAddMultiplayerScreen();
    }

    /// <summary>
    /// Creates the root canvas for all multiplayer UI.
    /// </summary>
    private void CreateRootCanvas() {
        UiGameObject = new GameObject("SSMP_UI");

        var canvas = UiGameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var canvasScaler = UiGameObject.AddComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasScaler.matchWidthOrHeight = 1f;
        canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        
        UiGameObject.AddComponent<GraphicRaycaster>();
        Object.DontDestroyOnLoad(UiGameObject);
    }

    /// <summary>
    /// Creates the Unity EventSystem for handling UI input.
    /// </summary>
    private void CreateEventSystem() {
        var eventSystemObj = new GameObject("SSMP_EventSystem");

        _eventSystem = eventSystemObj.AddComponent<EventSystem>();
        _eventSystem.sendNavigationEvents = true;
        _eventSystem.pixelDragThreshold = 10;

        eventSystemObj.AddComponent<StandaloneInputModule>();
        Object.DontDestroyOnLoad(eventSystemObj);
    }

    /// <summary>
    /// Creates all UI component groups and interfaces.
    /// </summary>
    private void CreateUiComponents() {
        var uiGroup = new ComponentGroup();

        CreateConnectionInterface(uiGroup);
        CreateInGameInterface(uiGroup);
    }

    /// <summary>
    /// Creates the connection interface for the multiplayer menu.
    /// </summary>
    private void CreateConnectionInterface(ComponentGroup parent) {
        _connectGroup = new ComponentGroup(false, parent);
        _connectInterface = new ConnectInterface(_modSettings, _connectGroup);
    }

    /// <summary>
    /// Creates the in-game interface (chat and ping display).
    /// </summary>
    private void CreateInGameInterface(ComponentGroup parent) {
        _inGameGroup = new ComponentGroup(parent: parent);

        var infoBoxGroup = new ComponentGroup();
        InternalChatBox = new ChatBox(infoBoxGroup, _modSettings);
        InternalChatBox.ChatInputEvent += input => ChatInputEvent?.Invoke(input);

        var pingGroup = new ComponentGroup(parent: _inGameGroup);
        _pingInterface = new PingInterface(pingGroup, _modSettings, _netClient);
    }

    /// <summary>
    /// Registers callbacks for interface button events.
    /// </summary>
    private void RegisterInterfaceCallbacks() {
        _connectInterface.StartHostButtonPressed += OnStartHostRequested;
        _connectInterface.ConnectButtonPressed += OnConnectRequested;
        _connectInterface.WaitingRoomStartPressed += () => RequestGameStartEvent?.Invoke();
        _connectInterface.WaitingRoomLeavePressed += OnWaitingRoomLeave;
    }

    /// <summary>
    /// Handles host button press by opening save selection.
    /// </summary>
    private void OnStartHostRequested(
        string address,
        int port,
        string username,
        TransportType transportType,
        string? fallbackAddress
    ) {
        // (coop) the picked save's start is held: the host waits in the waiting room until Start
        EventHooks.HoldGameStart = (start, newGame) => {
            _heldGameStart = start;
            _heldNewGame = newGame;
            return true;
        };
        OpenSaveSlotSelection(saveSelected => {
            EventHooks.HoldGameStart = null;
            if (!saveSelected) {
                _heldGameStart = null;
                _connectInterface.CancelHost();
                return;
            }

            RequestServerStartHostEvent?.Invoke(address, port, username, transportType, fallbackAddress);
            RequestClientConnectEvent?.Invoke(LocalhostAddress, port, username, transportType, true, null);

            // (coop) no game loads now: back to the multiplayer menu, in the waiting room
            _isSlotSelectionActive = false;
            RestoreSaveMenuBackButton();
            UM.StartCoroutine(GoToWaitingRoom());
        });
    }

    /// <summary>(coop) From the save menu to the multiplayer menu, in the waiting room as its host.</summary>
    private IEnumerator GoToWaitingRoom() {
        // (Silkbound) the waiting room first, so the menu opens on it (not on the screen before, then the room)
        if (HasHeldGame) _connectInterface.ShowWaitingRoom(isHost: true);
        yield return GoToMultiplayerMenu();
    }

    /// <summary>
    /// (coop) Leave in the waiting room: the host stops its server (its players are disconnected back to the connect
    /// screen) and drops its held start; a joiner disconnects.
    /// </summary>
    private void OnWaitingRoomLeave() {
        var hosting = HasHeldGame;
        _heldGameStart = null;
        RequestClientDisconnectEvent?.Invoke();
        if (hosting) RequestServerStopHostEvent?.Invoke();
        HideWaitingRoom();
    }

    /// <summary>
    /// (coop) Shows the waiting room on the multiplayer menu (Start for the host only), bringing the menu up first when
    /// it is down (a connect from a Steam invite accepted on the main menu).
    /// </summary>
    public void ShowWaitingRoom(bool isHost) {
        _connectInterface.ShowWaitingRoom(isHost);
        // the game-style menu follows the waiting room itself once it is up
        if (!MultiplayerMenuShown) UM.StartCoroutine(GoToMultiplayerMenu());
    }

    /// <summary>(coop) Hides the waiting room.</summary>
    public void HideWaitingRoom() => _connectInterface.HideWaitingRoom();

    /// <summary>(coop) The names the waiting room shows.</summary>
    public void SetWaitingRoomPlayers(IReadOnlyList<string> names, byte outfit) =>
        _connectInterface.WaitingRoom.SetRoster(names, outfit);

    /// <summary>
    /// (coop) The host's game enters its picked save, as <see cref="EnterGameFromMultiplayerMenu"/> does for a joiner:
    /// the held start runs now.
    /// </summary>
    public void EnterHeldGame() {
        var start = _heldGameStart;
        _heldGameStart = null;
        if (start == null) return;

        IH.StopUIInput();
        HideMultiplayerMenu();
        PlayMenuTransitionAudio();
        start();
    }

    /// <summary>
    /// Handles connect button press.
    /// </summary>
    private void OnConnectRequested(
        string address,
        int port,
        string username,
        TransportType transportType,
        string? fallbackAddress
    ) =>
        RequestClientConnectEvent?.Invoke(address, port, username, transportType, false, fallbackAddress);

    #endregion

    #region Public Methods

    /// <summary>
    /// Enters the game from the multiplayer menu with current PlayerData.
    /// Assumes PlayerData is already populated with save file data.
    /// </summary>
    /// <param name="newGame">True to start a new game, false to continue existing save</param>
    public void EnterGameFromMultiplayerMenu(bool newGame) {
        IH.StopUIInput();
        HideMultiplayerMenu();
        PlayMenuTransitionAudio();

        Logger.Debug($"Entering game from MP menu for {(newGame ? "new" : "continued")} game");
        
        if (newGame) {
            GM.StartCoroutine(GM.RunStartNewGame());
        } else {
            GM.ContinueGame();
        }
    }

    /// <summary>
    /// Plays audio for menu transition to game.
    /// </summary>
    private void PlayMenuTransitionAudio() {
        UM.uiAudioPlayer.PlayStartGame();
        MenuStyles.Instance?.StopAudio();
    }

    /// <summary>
    /// Returns to the main menu from in-game.
    /// Used when player disconnects from the current server.
    /// </summary>
    /// <param name="save">Whether to save the game before returning to menu</param>
    public void ReturnToMainMenuFromGame(bool save = true) =>
        GM.StartCoroutine(GM.ReturnToMainMenu(save));

    /// <summary>
    /// Callback invoked when client successfully connects to a server.
    /// Updates UI to show connected state and enables ping display.
    /// </summary>
    public void OnSuccessfulConnect() {
        _connectInterface.OnSuccessfulConnect();
        _pingInterface.SetEnabled(true);
    }

    /// <summary>
    /// Callback invoked when client fails to connect to a server.
    /// Updates UI to show error message based on failure reason.
    /// </summary>
    /// <param name="result">The reason for connection failure</param>
    /// <param name="fallbackAddress">Optional fallback address (IP:Port) to attempt on failure.</param>
    public void OnFailedConnect(ConnectionFailedResult result, string? fallbackAddress = null) =>
        _connectInterface.OnFailedConnect(result, fallbackAddress);

    /// <summary>
    /// Callback invoked when client disconnects from the server.
    /// Updates UI to show disconnected state and disables ping display.
    /// </summary>
    public void OnClientDisconnect() {
        _heldGameStart = null;
        _connectInterface.OnClientDisconnect();
        _pingInterface.SetEnabled(false);
        _isSlotSelectionActive = false;
    }

    #endregion

    #region Save Slot Selection

    /// <summary>
    /// Opens the save slot selection screen from the multiplayer menu.
    /// Used when hosting to select which save file to load.
    /// </summary>
    /// <param name="callback">
    /// Action executed when save selection finishes.
    /// Boolean parameter: true if save selected, false if back pressed.
    /// </param>
    public void OpenSaveSlotSelection(Action<bool>? callback = null) {
        if (_isSlotSelectionActive) {
            Logger.Info("Save slot selection already active, ignoring request");
            return;
        }

        _isSlotSelectionActive = true;
        _saveSlotSelectedAction = CreateSaveSlotCallback(callback);
        
        // Ensure we don't have duplicate hooks
        UnregisterSaveSlotHooks();
        RegisterSaveSlotHooks();
        
        UM.StartCoroutine(GoToSaveMenu());
    }

    /// <summary>
    /// Creates a wrapped callback that cleans up event hooks.
    /// </summary>
    private Action<bool> CreateSaveSlotCallback(Action<bool>? callback) {
        return saveSelected => {
            callback?.Invoke(saveSelected);
            UnregisterSaveSlotHooks();
            // Note: _isSlotSelectionActive is NOT reset here because if save is selected, 
            // the game loads and we don't want to allow reopening the menu.
            // It will be reset if Back is pressed.
            if (!saveSelected) {
                _isSlotSelectionActive = false;
            }
        };
    }

    /// <summary>
    /// Registers event hooks for save slot selection.
    /// </summary>
    private void RegisterSaveSlotHooks() {
        EventHooks.GameManagerStartNewGame += OnSaveSlotSelected;
        EventHooks.GameManagerContinueGame += OnSaveSlotSelected;
    }

    /// <summary>
    /// Removes save slot event hooks.
    /// </summary>
    private void UnregisterSaveSlotHooks() {
        EventHooks.GameManagerStartNewGame -= OnSaveSlotSelected;
        EventHooks.GameManagerContinueGame -= OnSaveSlotSelected;
    }

    /// <summary>
    /// Callback for when a save slot is selected (new game or continue).
    /// </summary>
    private void OnSaveSlotSelected() => _saveSlotSelectedAction?.Invoke(true);

    #endregion

    #region Multiplayer Button

    /// <summary>
    /// Attempts to add the "Start Multiplayer" button to the main menu.
    /// Does nothing if button already exists.
    /// </summary>
    private void TryAddMultiplayerScreen() {
        if (!ValidateMainMenuExists()) return;

        var existingButton = FindMultiplayerButton();
        if (existingButton != null) {
            FixMultiplayerButtonNavigation(existingButton);
            TryAddSupportButton();
            return;
        }

        CreateMultiplayerButton();
        TryAddSupportButton();
    }

    /// <summary>
    /// Validates that the main menu exists and is accessible.
    /// </summary>
    private bool ValidateMainMenuExists() {
        if (UM.mainMenuButtons?.gameObject != null) return true;
        
        Logger.Info("Main menu not available yet");
        return false;
    }

    /// <summary>
    /// Finds the existing multiplayer button if it exists.
    /// </summary>
    private GameObject? FindMultiplayerButton() {
        var button = UM.mainMenuButtons.gameObject.FindGameObjectInChildren(MultiplayerButtonName);
        if (button != null) {
            Logger.Info("Multiplayer button already exists");
        }
        return button;
    }

    /// <summary>
    /// Creates the multiplayer button by cloning the start game button.
    /// </summary>
    private void CreateMultiplayerButton() {
        var startGameBtn = UM.mainMenuButtons.startButton?.gameObject;
        if (startGameBtn == null) {
            Logger.Info("Start game button not found");
            return;
        }

        var multiplayerBtn = Object.Instantiate(startGameBtn, startGameBtn.transform.parent);
        ConfigureMultiplayerButton(multiplayerBtn);
        FixMultiplayerButtonNavigation(multiplayerBtn);
        
        UM.StartCoroutine(FixNavigationAfterInput(multiplayerBtn));
    }

    /// <summary>
    /// Configures the multiplayer button properties.
    /// </summary>
    private void ConfigureMultiplayerButton(GameObject button) {
        button.name = MultiplayerButtonName;
        button.transform.SetSiblingIndex(1);

        ConfigureButtonLocalization(button);
        ConfigureButtonTriggers(button);
    }

    /// <summary>
    /// Configures button text via localization system.
    /// </summary>
    private void ConfigureButtonLocalization(GameObject button) {
        var autoLocalize = button.GetComponent<AutoLocalizeTextUI>();
        if (autoLocalize == null) return;

        autoLocalize.textKey = MultiplayerButtonKey;
        autoLocalize.sheetTitle = MainMenuSheet;
        autoLocalize.OnValidate();
        autoLocalize.RefreshTextFromLocalization();
        Resources.FontManager.ApplyUiFont(button);
    }

    /// <summary>
    /// Configures button click event triggers.
    /// </summary>
    private void ConfigureButtonTriggers(GameObject button) {
        var eventTrigger = button.GetComponent<EventTrigger>();
        if (eventTrigger == null) return;

        eventTrigger.triggers.Clear();
        AddButtonTriggers(eventTrigger, OnMultiplayerMenuRequested);
    }

    /// <summary>
    /// Fixes navigation after input system is ready.
    /// </summary>
    private IEnumerator FixNavigationAfterInput(GameObject button) {
        yield return new WaitUntil(() => IH.acceptingInput);
        FixMultiplayerButtonNavigation(button);
    }

    /// <summary>
    /// Fixes keyboard/controller navigation for the multiplayer button.
    /// Ensures proper up/down navigation between menu buttons.
    /// </summary>
    private void FixMultiplayerButtonNavigation(GameObject buttonObject) {
        var multiplayerBtn = buttonObject.GetComponent<MenuButton>();
        if (multiplayerBtn == null) return;

        var startBtn = UM.mainMenuButtons.startButton;
        var optionsBtn = UM.mainMenuButtons.optionsButton;

        SetNavigation(startBtn, selectOnDown: multiplayerBtn);
        SetNavigation(optionsBtn, selectOnUp: multiplayerBtn);
        SetNavigation(multiplayerBtn, selectOnUp: startBtn);
    }

    /// <summary>
    /// (Silkbound) Adds a native "Support on Ko-fi" button directly beneath Quit Game in the Main Menu
    /// so controller, keyboard, and mouse users can all navigate down past Quit Game to reach it.
    /// </summary>
    private void TryAddSupportButton() {
        var buttons = UM.mainMenuButtons;
        if (buttons == null || buttons.startButton == null || buttons.quitButton == null) return;

        var parent = buttons.startButton.transform.parent;
        var existing = parent.gameObject.FindGameObjectInChildren(SupportButtonName);
        if (existing != null) {
            existing.transform.SetSiblingIndex(buttons.quitButton.transform.GetSiblingIndex() + 1);
            LinkSupportNavigation(existing.GetComponent<MenuButton>(), buttons.startButton, buttons.quitButton);
            return;
        }

        var startGameBtn = buttons.startButton.gameObject;
        var supportGo = Object.Instantiate(startGameBtn, parent);
        supportGo.name = SupportButtonName;
        supportGo.transform.SetSiblingIndex(buttons.quitButton.transform.GetSiblingIndex() + 1);

        foreach (var loc in supportGo.GetComponentsInChildren<AutoLocalizeTextUI>(true)) {
            Object.DestroyImmediate(loc);
        }

        var text = supportGo.GetComponentInChildren<Text>(true);
        if (text != null) {
            text.text = "在 Ko-fi 上支持作者";
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = new Color(0.84f, 0.96f, 0.97f, 0.94f);

            var hitGo = new GameObject("HitArea");
            hitGo.transform.SetParent(supportGo.transform, false);
            var hitRt = hitGo.AddComponent<RectTransform>();
            hitRt.anchorMin = new Vector2(0.5f, 0.5f);
            hitRt.anchorMax = new Vector2(0.5f, 0.5f);
            hitRt.pivot = new Vector2(0.5f, 0.5f);
            hitRt.sizeDelta = new Vector2(420f, 52f);
            var hitImg = hitGo.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;
        }

        var eventTrigger = supportGo.GetComponent<EventTrigger>();
        if (eventTrigger != null) {
            // Preserve PointerEnter hover behavior while clearing Submit/PointerClick/Cancel from StartButton
            eventTrigger.triggers.RemoveAll(t =>
                t.eventID is EventTriggerType.Submit or EventTriggerType.PointerClick or EventTriggerType.Cancel);
        }

        var menuBtn = supportGo.GetComponent<MenuButton>();
        if (menuBtn != null) {
            menuBtn.interactable = true;
            menuBtn.buttonType = MenuButton.MenuButtonType.Activate;
            menuBtn.cancelAction = buttons.startButton.cancelAction;
            menuBtn.OnSubmitPressed = new UnityEvent();
            menuBtn.OnSubmitPressed.AddListener(() => {
                Logger.Info("Support on Ko-fi clicked on Main Menu");
                Application.OpenURL(SupportKofiUrl);
                GUIUtility.systemCopyBuffer = SupportKofiUrl;
                if (text != null) UM.StartCoroutine(FlashSupportLabel(text));
            });

            var keeper = supportGo.GetComponent<SupportNavKeeper>() ?? supportGo.AddComponent<SupportNavKeeper>();
            keeper.StartBtn = buttons.startButton;
            keeper.QuitBtn = buttons.quitButton;
            keeper.SupportBtn = menuBtn;
            LinkSupportNavigation(menuBtn, buttons.startButton, buttons.quitButton);
        }
    }

    private static void LinkSupportNavigation(MenuButton? supportBtn, MenuButton? startBtn, MenuButton? quitBtn) {
        if (supportBtn == null || startBtn == null || quitBtn == null) return;

        var quitNav = quitBtn.navigation;
        if (quitNav.selectOnDown != supportBtn) {
            quitNav.selectOnDown = supportBtn;
            quitBtn.navigation = quitNav;
        }

        var startNav = startBtn.navigation;
        if (startNav.selectOnUp != supportBtn) {
            startNav.selectOnUp = supportBtn;
            startBtn.navigation = startNav;
        }

        var supNav = supportBtn.navigation;
        if (supNav.mode != Navigation.Mode.Explicit || supNav.selectOnUp != quitBtn || supNav.selectOnDown != startBtn) {
            supportBtn.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = quitBtn,
                selectOnDown = startBtn
            };
        }
    }

    private static IEnumerator FlashSupportLabel(Text label) {
        label.text = "已在浏览器中打开";
        yield return new WaitForSecondsRealtime(2.5f);
        if (label != null) label.text = "在 Ko-fi 上支持作者";
    }

    /// <summary>
    /// Re-applies Quit Game &lt;-&gt; Support on Ko-fi &lt;-&gt; Start Game navigation after MenuButtonList.SetupActive()
    /// runs (on startup, controller reconnect, or returning from sub-menus).
    /// </summary>
    private sealed class SupportNavKeeper : MonoBehaviour {
        public MenuButton? StartBtn;
        public MenuButton? QuitBtn;
        public MenuButton? SupportBtn;

        private void LateUpdate() => LinkSupportNavigation(SupportBtn, StartBtn, QuitBtn);
    }

    /// <summary>
    /// Helper method to set navigation for a button.
    /// </summary>
    private void SetNavigation(MenuButton button, MenuButton? selectOnUp = null, MenuButton? selectOnDown = null) {
        if (button == null) return;

        var nav = button.navigation;
        if (selectOnUp != null) nav.selectOnUp = selectOnUp;
        if (selectOnDown != null) nav.selectOnDown = selectOnDown;
        button.navigation = nav;
    }

    /// <summary>
    /// Handles the multiplayer menu request by firing the notification event, then invoking the hook chain.
    /// </summary>
    private void OnMultiplayerMenuRequested() {
        MultiplayerButtonPressed?.Invoke();
        _multiplayerMenuChain.Invoke();
    }

    #endregion

    #region Menu Navigation

    /// <summary>
    /// Coroutine to transition from main menu to multiplayer connection menu.
    /// </summary>
    private IEnumerator GoToMultiplayerMenu() {
        IH.StopUIInput();
        yield return FadeOutCurrentMenu();
        IH.StartUIInput();
        if (GameStyleMenu() is { } menu) {
            yield return menu.Open();
        } else {
            ShowMultiplayerMenu();
        }
    }

    /// <summary>
    /// (Silkbound) The game-style multiplayer menu, made when first needed and again when the game destroyed its
    /// objects; null when it can't be made (SSMP's own panel is used, said once in the log).
    /// </summary>
    private MultiplayerMenu? GameStyleMenu() {
        if (_menu is { Alive: false }) {
            _menu.Destroy();
            _menu = null;
        }

        if (_menu != null || _menuUnavailable) return _menu;
        try {
            _menu = MultiplayerMenu.Create(_connectInterface, _modSettings, () => UM.UIGoToMainMenu());
        } catch (Exception e) {
            // a game piece that changed in a way Create's checks don't see: the panel, never no menu at all
            Logger.Error($"The game-style multiplayer menu could not be made, SSMP's own panel is used:\n{e}");
            _menu = null;
        }

        _menuUnavailable = _menu == null;
        return _menu;
    }

    /// <summary>
    /// Fades out the current menu based on state.
    /// </summary>
    private IEnumerator FadeOutCurrentMenu() {
        switch (UM.menuState) {
            case MainMenuState.MAIN_MENU:
                UM.StartCoroutine(UM.FadeOutSprite(UM.gameTitle));
                UM.subtitleFSM.SendEvent("FADE OUT");
                yield return UM.StartCoroutine(UM.FadeOutCanvasGroup(UM.mainMenuScreen));
                break;
            
            case MainMenuState.SAVE_PROFILES:
                yield return UM.StartCoroutine(UM.HideSaveProfileMenu(false));
                break;
        }
    }

    /// <summary>
    /// Shows the multiplayer connection interface.
    /// </summary>
    private void ShowMultiplayerMenu() {
        _connectGroup.SetActive(true);
        _connectInterface.SetMenuActive(true);
    }

    /// <summary>
    /// Hides the multiplayer connection interface.
    /// </summary>
    private void HideMultiplayerMenu() {
        _connectGroup.SetActive(false);
        _connectInterface.SetMenuActive(false);
        _menu?.HideAll();
    }

    /// <summary>
    /// Coroutine to transition from multiplayer menu to save selection screen.
    /// </summary>
    private IEnumerator GoToSaveMenu() {
        // (Silkbound) the game-style screen fades out as the game's own screens do
        if (_menu is { Shown: true }) yield return _menu.Hide();
        HideMultiplayerMenu();
        // (Silkbound) no UM.HideCurrentMenu() here: GoToProfileMenu hides what is up itself, and HideCurrentMenu in the
        // title's or the profiles' state left UIManager.IsFadingMenu on, so the profile slots dropped every Submit and
        // Cancel (a controller or keys could move but not press; only a mouse click got through)

        // Safety check before verifying game UI state
        if (UM != null) {
             yield return UM.GoToProfileMenu();
             OverrideSaveMenuBackButton();
        } else {
             Logger.Error("UIManager instance is null, cannot go to profile menu");
             _isSlotSelectionActive = false;
        }
    }

    /// <summary>
    /// Overrides the save menu back button to return to multiplayer menu.
    /// </summary>
    private void OverrideSaveMenuBackButton() {
        var backButton = FindSaveMenuBackButton();
        if (backButton == null) return;

        var eventTrigger = backButton.GetComponent<EventTrigger>();
        if (eventTrigger == null) return;

        _originalBackTriggers = eventTrigger.triggers;
        eventTrigger.triggers = [];
        
        AddButtonTriggers(eventTrigger, OnSaveMenuBackPressed);
    }

    /// <summary>
    /// Finds the back button in the save profile menu.
    /// </summary>
    private GameObject? FindSaveMenuBackButton() {
        var backButton = UM.saveProfileControls?.gameObject.FindGameObjectInChildren(BackButtonName);
        if (backButton == null) {
            Logger.Info("Save profiles back button not found");
        }
        return backButton;
    }

    /// <summary>
    /// Handles back button press in save menu.
    /// </summary>
    private void OnSaveMenuBackPressed() {
        UnregisterSaveSlotHooks();
        _isSlotSelectionActive = false;
        _saveSlotSelectedAction?.Invoke(false);
        
        UM.StartCoroutine(GoToMultiplayerMenu());
        RestoreSaveMenuBackButton();
    }

    /// <summary>
    /// Restores original back button behavior for save menu.
    /// </summary>
    private void RestoreSaveMenuBackButton() {
        var backButton = FindSaveMenuBackButton();
        var eventTrigger = backButton?.GetComponent<EventTrigger>();
        if (eventTrigger != null) {
            eventTrigger.triggers = _originalBackTriggers;
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Adds click and submit triggers to a button.
    /// </summary>
    private void AddButtonTriggers(EventTrigger eventTrigger, Action action) {
        AddTrigger(eventTrigger, EventTriggerType.Submit, action);
        AddTrigger(eventTrigger, EventTriggerType.PointerClick, action);
    }

    /// <summary>
    /// Adds a single trigger to an EventTrigger component.
    /// </summary>
    private void AddTrigger(EventTrigger eventTrigger, EventTriggerType triggerType, Action action) {
        var entry = new EventTrigger.Entry { eventID = triggerType };
        entry.callback.AddListener(_ => action.Invoke());
        eventTrigger.triggers.Add(entry);
    }

    /// <summary>
    /// Checks for hotkey presses to exit multiplayer menu.
    /// Called every frame by Unity's update system.
    /// </summary>
    private void CheckKeyBinds() {
        // (coop) the waiting room is left through its Leave only: Pause went to the main menu still connected, where a
        // save picked from Start Game played into the shared one
        if (_connectInterface.WaitingRoom.IsShown) return;
        if (_connectGroup.IsActive() && InputHandler.Instance.inputActions.Pause.IsPressed) {
            HandlePauseKey();
        }
    }

    /// <summary>
    /// Handles pause key press to return to main menu.
    /// </summary>
    private void HandlePauseKey() {
        // (Silkbound) no UM.HideCurrentMenu(): in the title's state it only left IsFadingMenu on (see GoToSaveMenu)
        UM.UIGoToMainMenu();
        HideMultiplayerMenu();
    }

    #endregion
}
