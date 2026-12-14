using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using SSMP.Game;
using SSMP.Game.Server;
using SSMP.Game.Settings;
using SSMP.Networking.Client;
using SSMP.Networking.Matchmaking;
using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;
using SSMP.Ui.GameMenu;
using Steamworks;
using SSMP.Networking.Transport.Common;
using SSMP.Networking.Transport.HolePunch;
using SSMP.Ui.Util;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable ObjectCreationAsStatement

namespace SSMP.Ui;

/// <summary>
/// Manages the multiplayer connection interface with tabbed navigation for Matchmaking, Steam, and Direct IP connections.
/// </summary>
internal class ConnectInterface {
    #region Layout Constants

    /// <summary>
    /// Horizontal indentation for text labels relative to the panel edge.
    /// </summary>
    private const float TextIndentWidth = 5f;

    /// <summary>
    /// Default width for content elements like input fields and buttons.
    /// </summary>
    private const float ContentWidth = 360f;

    /// <summary>
    /// Standard height for input fields and buttons.
    /// </summary>
    private const float UniformHeight = 50f;

    /// <summary>
    /// Initial X position for the UI panel (centered at 1920x1080).
    /// </summary>
    private const float InitialX = 960f;

    /// <summary>
    /// Initial Y position for the UI panel.
    /// </summary>
    private const float InitialY = 850f;

    // Header dimensions

    /// <summary>
    /// Width of the "MULTIPLAYER" header text.
    /// </summary>
    private const float HeaderWidth = 400f;

    /// <summary>
    /// Height of the "MULTIPLAYER" header text.
    /// </summary>
    private const float HeaderHeight = 40f;

    /// <summary>
    /// Spacing between the header and the glowing notch.
    /// </summary>
    private const float HeaderToNotchSpacing = 45f;

    /// <summary>
    /// Spacing between the glowing notch and the main panel.
    /// </summary>
    private const float NotchToPanelSpacing = 35f;

    // Panel and element spacing

    /// <summary>
    /// Padding at the top of the background panel.
    /// </summary>
    private const float PanelPaddingTop = 35f;

    /// <summary>
    /// Standard height for text labels.
    /// </summary>
    private const float LabelHeight = 20f;

    /// <summary>
    /// Spacing between a label and its associated input field.
    /// </summary>
    private const float LabelToInputSpacing = 38f;

    /// <summary>
    /// Spacing between consecutive input fields.
    /// </summary>
    private const float InputSpacing = 30f;

    // Tab configuration

    /// <summary>
    /// Width of each tab button.
    /// </summary>
    private const float TabButtonWidth = 150f;

    /// <summary>
    /// Vertical spacing reserved for the tab row.
    /// </summary>
    private const float TabSpacing = 60f;

    // Content-specific spacing

    /// <summary>
    /// Height allocated for description text blocks.
    /// </summary>
    private const float DescriptionHeight = 40f;

    /// <summary>
    /// Spacing for the "JOIN SESSION" header.
    /// </summary>
    private const float JoinHeaderSpacing = 45f;

    /// <summary>
    /// Spacing for the join session description text.
    /// </summary>
    private const float JoinDescSpacing = 55f;

    /// <summary>
    /// Spacing for the Lobby ID label.
    /// </summary>
    private const float LobbyIdLabelSpacing = 42f;

    /// <summary>
    /// Spacing for simple text messages in the Steam tab.
    /// </summary>
    private const float SteamTextSpacing = 40f;

    /// <summary>
    /// Spacing between buttons in the Steam tab.
    /// </summary>
    private const float SteamButtonSpacing = 10f;

    /// <summary>
    /// Spacing for the Server Address label.
    /// </summary>
    private const float ServerAddressLabelSpacing = 44f;

    /// <summary>
    /// Spacing between Server Address input and the next element.
    /// </summary>
    private const float ServerAddressInputSpacing = 12f;

    /// <summary>
    /// Spacing for the Port label.
    /// </summary>
    private const float PortLabelSpacing = 38f;

    /// <summary>
    /// Y-offset for the feedback/error text relative to the content area.
    /// </summary>
    private const float FeedbackTextOffset = 310f;

    /// <summary>
    /// Height of the bottom feedback area so longer matchmaking messages can wrap cleanly.
    /// </summary>
    private const float FeedbackTextHeight = 72f;

    #endregion

    #region UI Text Constants

    /// <summary>
    /// Text displayed on buttons while a connection is being attempted.
    /// </summary>
    private const string ConnectingText = "正在连接……";

    /// <summary>
    /// Main title text for the multiplayer interface.
    /// </summary>
    private const string HeaderText = "多人游戏";

    /// <summary>
    /// Label text for the player identification section.
    /// </summary>
    private const string IdentityLabelText = "用户名";

    /// <summary>
    /// Placeholder text for the username input field.
    /// </summary>
    private const string UsernamePlaceholder = "可用中文、字母和数字";

    // Tab names

    /// <summary>
    /// Label for the Matchmaking tab.
    /// </summary>
    private const string MatchmakingTabText = "房间匹配";

    /// <summary>
    /// Label for the Steam tab.
    /// </summary>
    private const string SteamTabText = "Steam";

    /// <summary>
    /// Label for the Direct IP tab.
    /// </summary>
    private const string DirectIpTabText = "IP 直连";

    // Matchmaking tab

    /// <summary>
    /// Header text for the Matchmaking tab.
    /// </summary>
    private const string JoinSessionText = "加入房间";

    /// <summary>
    /// Description/instructions for the Matchmaking tab.
    /// </summary>
    private const string JoinSessionDescText = "输入邀请码即可加入房间";

    /// <summary>
    /// Label for the Lobby ID input field.
    /// </summary>
    private const string LobbyIdLabelText = "邀请码";

    /// <summary>
    /// Placeholder text for the Lobby ID input.
    /// </summary>
    private const string LobbyIdPlaceholder = "例如 8x92-AC44";

    /// <summary>
    /// Text for the Connect button in the Matchmaking tab.
    /// </summary>
    private const string LobbyConnectButtonText = "连接";

    /// <summary>
    /// Text for the Host Lobby button in the Matchmaking tab.
    /// </summary>
    private const string HostLobbyButtonText = "创建房间";

    // Steam tab

    /// <summary>
    /// Status text when connected to Steam.
    /// </summary>
    private const string SteamConnectedText = "已连接到 Steam 创意工坊";

    /// <summary>
    /// Text for the Create Lobby button.
    /// </summary>
    private const string CreateLobbyButtonText = "创建房间";

    /// <summary>
    /// Text for the Browse Lobbies button.
    /// </summary>
    private const string BrowseLobbyButtonText = "浏览公开房间";

    /// <summary>
    /// Text for the Join Friend button.
    /// </summary>
    private const string JoinFriendButtonText = "加入好友的游戏";

    // Direct IP tab

    /// <summary>
    /// Label for the Server Address input.
    /// </summary>
    private const string ServerAddressLabelText = "服务器地址";

    /// <summary>
    /// Placeholder for the Server Address input.
    /// </summary>
    private const string ServerAddressPlaceholder = "127.0.0.1";

    /// <summary>
    /// Label for the Port input.
    /// </summary>
    private const string PortLabelText = "端口";

    /// <summary>
    /// Placeholder for the Port input.
    /// </summary>
    private const string PortPlaceholder = "26960";

    /// <summary>
    /// Text for the Connect button in Direct IP tab. Public for access by helpers if needed.
    /// </summary>
    public const string DirectConnectButtonText = "连接";

    /// <summary>
    /// Text for the Host button in Direct IP tab.
    /// </summary>
    private const string HostButtonText = "创建房间";

    #endregion

    #region Error & Status Messages

    /// <summary>
    /// Error message when address input is missing.
    /// </summary>
    private const string ErrorEnterAddress = "连接失败：\n请输入服务器地址";

    /// <summary>
    /// Error message when port input is invalid or missing.
    /// </summary>
    private const string ErrorEnterValidPort = "连接失败：\n请输入有效端口";

    /// <summary>
    /// Error message when hosting port is invalid.
    /// </summary>
    private const string ErrorEnterValidPortHost = "创建房间失败：\n请输入有效端口";

    /// <summary>
    /// Status message for successful connection.
    /// </summary>
    private const string MsgConnected = "连接成功";

    /// <summary>
    /// Error message for addon mismatch.
    /// </summary>
    private const string ErrorInvalidAddons = "连接失败：\n插件与房主不匹配";

    /// <summary>
    /// Error message for internal exceptions (Socket/IO).
    /// </summary>
    private const string ErrorInternal = "连接失败：\n发生内部错误";

    /// <summary>
    /// Error message for connection timeout.
    /// </summary>
    private const string ErrorTimeout = "连接失败：\n连接超时";

    /// <summary>
    /// Fallback error message for unknown failures.
    /// </summary>
    private const string ErrorUnknown = "连接失败：\n原因未知";

    /// <summary>
    /// Warning shown when matchmaking HTTP traffic and UDP discovery use different network paths.
    /// </summary>
    private const string ErrorSplitTunnelDetected =
        "连接失败：网络分流导致匹配失败，请让匹配服务（MMS）与游戏走同一条线路。";

    /// <summary>
    /// Large blocking message shown when the client must update before using matchmaking.
    /// </summary>
    private const string MatchmakingUpdateRequiredText =
        "请将 Silkbound 更新至最新版后再使用匹配服务。";

    /// <summary>
    /// Temporary message shown while the client verifies matchmaking compatibility.
    /// </summary>
    private const string MatchmakingCheckingText = "正在检查匹配服务的兼容性……";

    /// <summary>
    /// Blocking message shown when MMS cannot be reached, so matchmaking stays unavailable.
    /// </summary>
    private const string MatchmakingUnavailableText = "暂时无法连接到匹配服务器。";

    private const string ErrorLobbyJoin = "无法加入房间，房间可能不存在或已离线。";
    private const string ErrorLobbyList = "获取房间列表失败，请检查匹配服务（MMS）是否可用。";
    private const string ErrorLobbyCreate = "创建房间失败，请检查匹配服务（MMS）是否可用。";
    private const string FetchingLobbies = "正在获取房间列表……";
    private const string SteamUnavailable = "Steam 大厅不可用。跨平台联机请让房主选“邀请码”或“IP 直连”。";
    private bool _creatingSteamLobby;

    #endregion

    #region Fields

    /// <summary>
    /// Persistent mod settings for storing connection preferences.
    /// </summary>
    private readonly ModSettings _modSettings;

    // Core UI components
    /// <summary>
    /// Input field for the username.
    /// </summary>
    private readonly IInputComponent _usernameInput;

    /// <summary>
    /// Text component used to display status messages and errors.
    /// </summary>
    private readonly ITextComponent _feedbackText;

    /// <summary>
    /// Main background panel of the interface.
    /// </summary>
    private readonly GameObject _backgroundPanel;

    /// <summary>
    /// Decorative glowing notch at the top of the interface.
    /// </summary>
    private readonly GameObject _glowingNotch;

    /// <summary>
    /// Component group containing the background elements.
    /// </summary>
    private readonly ComponentGroup _backgroundGroup;

    // Tab system
    /// <summary>
    /// Tab button for the Matchmaking section.
    /// </summary>
    private readonly TabButtonComponent _matchmakingTab;

    /// <summary>
    /// Tab button for the Steam section (nullable if Steam is not active).
    /// </summary>
    private readonly TabButtonComponent? _steamTab;

    /// <summary>
    /// Tab button for the Direct IP section.
    /// </summary>
    private readonly TabButtonComponent _directIpTab;

    // Tab content groups
    /// <summary>
    /// Component group holding Matchmaking tab content.
    /// </summary>
    private readonly ComponentGroup _matchmakingGroup;

    /// <summary>
    /// Component group holding Steam tab content.
    /// </summary>
    private readonly ComponentGroup? _steamGroup;

    /// <summary>
    /// Component group holding Direct IP tab content.
    /// </summary>
    private readonly ComponentGroup _directIpGroup;

    // Matchmaking tab components
    /// <summary>
    /// Input field for entering a Lobby ID.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private readonly IInputComponent _lobbyIdInput;

    /// <summary>
    /// Button to connect to a lobby via ID.
    /// </summary>
    private readonly IButtonComponent _lobbyConnectButton;

    /// <summary>
    /// Scrollable panel for browsing public lobbies.
    /// </summary>
    private readonly LobbyBrowserPanel _lobbyBrowserPanel;

    /// <summary>
    /// Configuration panel for hosting a matchmaking lobby.
    /// </summary>
    private readonly LobbyConfigPanel _lobbyConfigPanel;

    /// <summary>(coop) The waiting room: the host waits here after picking a save, early joiners until the start.</summary>
    public WaitingRoomPanel WaitingRoom { get; }

    /// <summary>(coop) The host pressed Start in the waiting room.</summary>
    public event Action? WaitingRoomStartPressed;

    /// <summary>(coop) Leave was pressed in the waiting room.</summary>
    public event Action? WaitingRoomLeavePressed;

    // Steam tab components
    /// <summary>
    /// Button to create a new Steam lobby.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private IButtonComponent? _createLobbyButton;

    /// <summary>
    /// Button to open the lobby browser.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private IButtonComponent? _browseLobbyButton;

    /// <summary>
    /// Scrollable panel for browsing public lobbies on Steam tab.
    /// </summary>
    private readonly LobbyBrowserPanel? _steamLobbyBrowserPanel;

    /// <summary>
    /// Configuration panel for hosting a Steam lobby.
    /// </summary>
    private readonly LobbyConfigPanel? _steamLobbyConfigPanel;

    /// <summary>
    /// Button to join a friend via invite.
    /// </summary>
    // ReSharper disable once NotAccessedField.Local
    private IButtonComponent? _joinFriendButton;

    /// <summary>
    /// Steam lobby ID for a newly created hosted Steam lobby that still needs post-start finalization.
    /// </summary>
    private string? _pendingHostedSteamLobbyId;

    /// <summary>
    /// Whether the pending hosted Steam lobby should be registered with MMS after the host is ready.
    /// </summary>
    private bool _pendingHostedSteamLobbyIsPublic;

    // Direct IP tab components
    /// <summary>
    /// Input field for the server IP address.
    /// </summary>
    private readonly IInputComponent _addressInput;

    /// <summary>
    /// Input field for the server port.
    /// </summary>
    private readonly IInputComponent _portInput;

    /// <summary>
    /// Button to connect via Direct IP.
    /// </summary>
    private readonly IButtonComponent _directConnectButton;

    /// <summary>
    /// Button to start hosting a server.
    /// </summary>
    private readonly IButtonComponent _serverButton;

    /// <summary>
    /// Coroutine handle for hiding feedback text after a delay.
    /// </summary>
    private Coroutine? _feedbackHideCoroutine;

    /// <summary>
    /// Whether the current bottom feedback message is being driven by matchmaking status UI.
    /// </summary>
    private bool _isMatchmakingFeedbackActive;

    /// <summary>
    /// Whether MMS has reported that this client is too old for matchmaking.
    /// </summary>
    private bool _isMatchmakingVersionBlocked;

    /// <summary>
    /// Whether the UI is currently verifying matchmaking compatibility with MMS.
    /// </summary>
    private bool _isCheckingMatchmakingVersion;

    /// <summary>
    /// Whether MMS has been reached successfully and the matchmaking version check passed.
    /// </summary>
    private bool _isMatchmakingReady;

    /// <summary>
    /// Tracks the currently selected tab so async UI refreshes preserve the active view.
    /// </summary>
    private Tab _activeTab = Tab.Matchmaking;

    /// <summary>
    /// If non-null, indicates the Lobby ID we should retry connecting to once if a hole punch times out.
    /// </summary>
    private string? _pendingHolePunchRetryLobbyId;

    /// <summary>
    /// Whether a matchmaking lobby join is already in progress.
    /// </summary>
    private bool _isLobbyJoinInProgress;

    /// <summary>
    /// Public accessor for the MMS client.
    /// Used by server manager to pass to HolePunch transport for lobby cleanup.
    /// </summary>
    public MmsClient MmsClient { get; }

    #endregion

    #region Events

    /// <summary>
    /// Fired when the user attempts to connect to a server.
    /// Parameters: address, port, username, transportType, fallbackAddress
    /// </summary>
    public event Action<string, int, string, TransportType, string?>? ConnectButtonPressed;

    /// <summary>
    /// Fired when the user attempts to start hosting a server.
    /// Parameters: address, port, username, transportType, fallbackAddress
    /// </summary>
    public event Action<string, int, string, TransportType, string?>? StartHostButtonPressed;

    #endregion

    #region Tab Enum

    /// <summary>
    /// Available tabs in the connection interface.
    /// </summary>
    private enum Tab {
        Matchmaking,
        Steam,
        DirectIp
    }

    #endregion

    #region Initialization

    /// <summary>
    /// Initializes the multiplayer connection interface with all tabs and UI elements.
    /// </summary>
    /// <param name="modSettings">Persistent mod settings for storing connection preferences.</param>
    /// <param name="connectGroup">Parent component group for the interface.</param>
    public ConnectInterface(ModSettings modSettings, ComponentGroup connectGroup) {
        _modSettings = modSettings;
        MmsClient = new MmsClient(modSettings.MmsSettings.MmsUrl, modSettings.MmsSettings.UdpDiscoveryPort);

        SubscribeToSteamEvents();

        var currentY = InitialY;

        _backgroundGroup = new ComponentGroup(parent: connectGroup);

        // Build UI from top to bottom
        CreateHeader(connectGroup, ref currentY);
        _glowingNotch = CreateNotch(ref currentY);
        _backgroundPanel = CreateBackgroundPanel(ref currentY);

        _usernameInput = CreateUsernameSection(ref currentY);
        var tabElements = CreateTabButtons(ref currentY);
        _matchmakingTab = tabElements.matchmaking;
        _steamTab = tabElements.steam;
        _directIpTab = tabElements.directIp;

        // Create tab-specific content
        var matchmakingComponents = CreateMatchmakingTab(currentY);
        _matchmakingGroup = matchmakingComponents.group;
        _lobbyIdInput = matchmakingComponents.lobbyIdInput;
        _lobbyConnectButton = matchmakingComponents.connectButton;

        // Create lobby browser panel
        _lobbyBrowserPanel = new LobbyBrowserPanel(
            _backgroundGroup,
            new Vector2(InitialX, currentY),
            new Vector2(ContentWidth, 280f)
        );
        _lobbyBrowserPanel.SetOnLobbySelected(lobby => {
                _lobbyIdInput.SetInput(lobby.LobbyCode);
                _lobbyBrowserPanel.Hide();
                _matchmakingGroup.SetActive(true);
                ShowFeedback(Color.green, $"已选房间：{lobby.LobbyCode}");
            }
        );
        _lobbyBrowserPanel.SetOnBack(() => {
                _lobbyBrowserPanel.Hide();
                _matchmakingGroup.SetActive(true);
            }
        );
        _lobbyBrowserPanel.SetOnRefresh(() => { MonoBehaviourUtil.Instance.StartCoroutine(FetchLobbiesCoroutine()); });

        var steamComponents = CreateSteamTab(currentY);
        _steamGroup = steamComponents.group;
        _createLobbyButton = steamComponents.createButton;
        _browseLobbyButton = steamComponents.browseButton;
        _joinFriendButton = steamComponents.joinButton;

        // Create Steam lobby browser panel (same layout as matchmaking)
        if (_steamGroup != null) {
            _steamLobbyBrowserPanel = new LobbyBrowserPanel(
                _backgroundGroup,
                new Vector2(InitialX, currentY),
                new Vector2(ContentWidth, 280f)
            );
            _steamLobbyBrowserPanel.SetOnLobbySelected(lobby => {
                    _steamLobbyBrowserPanel.Hide();
                    _steamGroup.SetActive(true);

                    // Steam lobbies join via Steam ID (ConnectionData)
                    if (lobby.LobbyType == PublicLobbyType.Steam) {
                        JoinSteamLobbyFromBrowser(lobby.ConnectionData);
                    } else {
                        ShowFeedback(Color.red, "Steam 房间无效");
                    }
                }
            );
            _steamLobbyBrowserPanel.SetOnBack(() => {
                    _steamLobbyBrowserPanel.Hide();
                    _steamGroup.SetActive(true);
                }
            );
            _steamLobbyBrowserPanel.SetOnRefresh(() => {
                    MonoBehaviourUtil.Instance.StartCoroutine(FetchSteamLobbiesCoroutine());
                }
            );

            // Create Steam lobby config panel
            _steamLobbyConfigPanel = new LobbyConfigPanel(
                _backgroundGroup,
                new Vector2(InitialX, currentY),
                new Vector2(ContentWidth, 280f),
                PublicLobbyType.Steam
            );
            _steamLobbyConfigPanel.SetOnCreate(visibility => {
                    _steamLobbyConfigPanel.Hide();
                    _steamGroup?.SetActive(true);
                    CreateSteamLobbyWithConfig(visibility);
                }
            );
            _steamLobbyConfigPanel.SetOnCancel(() => {
                    _steamLobbyConfigPanel.Hide();
                    _steamGroup?.SetActive(true);
                }
            );
        }

        // Create matchmaking lobby config panel
        _lobbyConfigPanel = new LobbyConfigPanel(
            _backgroundGroup,
            new Vector2(InitialX, currentY),
            new Vector2(ContentWidth, 280f)
        );
        _lobbyConfigPanel.SetOnCreate(visibility => {
                _lobbyConfigPanel.Hide();
                _matchmakingGroup.SetActive(true);
                CreateMatchmakingLobbyWithConfig(visibility);
            }
        );
        _lobbyConfigPanel.SetOnCancel(() => {
                _lobbyConfigPanel.Hide();
                _matchmakingGroup.SetActive(true);
            }
        );

        // (coop) the waiting room, where the lobby panels show
        WaitingRoom = new WaitingRoomPanel(_backgroundGroup, new Vector2(InitialX, currentY), new Vector2(ContentWidth, 280f));
        WaitingRoom.SetOnStart(() => WaitingRoomStartPressed?.Invoke());
        WaitingRoom.SetOnLeave(() => WaitingRoomLeavePressed?.Invoke());

        var directIpComponents = CreateDirectIpTab(currentY);
        _directIpGroup = directIpComponents.group;
        _addressInput = directIpComponents.addressInput;
        _portInput = directIpComponents.portInput;
        _directConnectButton = directIpComponents.connectButton;
        _serverButton = directIpComponents.hostButton;

        currentY -= FeedbackTextOffset;

        _feedbackText = CreateFeedbackText(currentY);

        FinalizeLayout();

        BeginMatchmakingVersionCheck();
        SwitchTab(Tab.Matchmaking);
    }

    /// <summary>
    /// Subscribes to Steam lobby-related events if Steam is available.
    /// </summary>
    private void SubscribeToSteamEvents() {
        SteamManager.LobbyListReceivedEvent += OnLobbyListReceived;
        SteamManager.LobbyJoinedEvent += OnLobbyJoined;
        SteamManager.JoinFailed += reason => {
            ResetConnectionButtons();
            ShowFeedback(Color.red, reason);
        };
    }

    /// <summary>
    /// Creates the main header text at the top of the interface.
    /// </summary>
    private void CreateHeader(ComponentGroup parent, ref float currentY) {
        new TextComponent(
            parent,
            new Vector2(InitialX, currentY),
            new Vector2(HeaderWidth, HeaderHeight),
            HeaderText,
            fontSize: 32,
            alignment: TextAnchor.MiddleCenter
        );

        currentY -= HeaderToNotchSpacing;
    }

    /// <summary>
    /// Creates the glowing decorative notch below the header.
    /// </summary>
    private GameObject CreateNotch(ref float currentY) {
        var notch = ConnectInterfaceHelpers.CreateGlowingNotch(InitialX, currentY);
        return notch;
    }

    /// <summary>
    /// Creates the main background panel with resolution-aware height scaling.
    /// </summary>
    private GameObject CreateBackgroundPanel(ref float currentY) {
        return ConnectInterfaceHelpers.CreateBackgroundPanel(
            InitialX,
            currentY - NotchToPanelSpacing
        );
    }

    /// <summary>
    /// Creates the username input section at the top of the panel.
    /// </summary>
    private IInputComponent CreateUsernameSection(ref float currentY) {
        currentY -= (NotchToPanelSpacing + PanelPaddingTop);

        new TextComponent(
            _backgroundGroup,
            new Vector2(InitialX + TextIndentWidth, currentY),
            new Vector2(ContentWidth, LabelHeight),
            IdentityLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );

        // (Silkbound) the dress colour, on the label's row at its right: each press the next colour, kept in the settings
        // and sent with the next join
        const float dressWidth = 150f;
        var dressButton = new ButtonComponent(
            _backgroundGroup,
            new Vector2(InitialX + ContentWidth / 2f - dressWidth / 2f, currentY),
            // a text taller than its button is not drawn at all: 18 fits the 26 the row has above the name input
            new Vector2(dressWidth, 26f),
            DressText(),
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            18
        );
        dressButton.SetOnPress(() => {
            _modSettings.DressColor = Game.Client.Skin.DressColors.Next(_modSettings.DressColor);
            _modSettings.Save();
            dressButton.SetText(DressText());
        });

        currentY -= LabelToInputSpacing;

        var usernameInput = new InputComponent(
            _backgroundGroup,
            new Vector2(InitialX, currentY),
            new Vector2(ContentWidth, UniformHeight),
            _modSettings.Username,
            UsernamePlaceholder,
            characterLimit: UsernameRules.MaxLength,
            onValidateInput: (_, _, addedChar) => MenuChoices.NameChar(addedChar) ? addedChar : '\0'
        );

        currentY -= (UniformHeight + InputSpacing);

        return usernameInput;
    }

    /// <summary>(Silkbound) The dress button's text: the colour picked.</summary>
    private string DressText() => "皮肤：" + MenuChoices.DressColor(Game.Client.Skin.DressColors.Name(_modSettings.DressColor));

    /// <summary>
    /// Creates the tab navigation buttons (Matchmaking, Steam, Direct IP).
    /// </summary>
    private (TabButtonComponent matchmaking, TabButtonComponent? steam, TabButtonComponent directIp)
        CreateTabButtons(ref float currentY) {
        var matchmaking = ConnectInterfaceHelpers.CreateTabButton(
            _backgroundGroup,
            InitialX - TabButtonWidth,
            currentY,
            TabButtonWidth,
            MatchmakingTabText,
            () => SwitchTab(Tab.Matchmaking)
        );

        TabButtonComponent? steam = null;
        if (SteamManager.IsInitialized) {
            steam = ConnectInterfaceHelpers.CreateTabButton(
                _backgroundGroup,
                InitialX,
                currentY,
                TabButtonWidth,
                SteamTabText,
                () => SwitchTab(Tab.Steam)
            );
        }

        // Position DirectIp tab next to Steam, or in center if Steam not available
        var directIpX = SteamManager.IsInitialized ? InitialX + TabButtonWidth : InitialX;
        var directIp = ConnectInterfaceHelpers.CreateTabButton(
            _backgroundGroup,
            directIpX,
            currentY,
            TabButtonWidth,
            DirectIpTabText,
            () => SwitchTab(Tab.DirectIp)
        );

        currentY -= TabSpacing;

        return (matchmaking, steam, directIp);
    }

    #endregion

    #region Tab Content Creation

    /// <summary>
    /// Creates the Matchmaking tab content with lobby ID input and connect/host buttons.
    /// </summary>
    private (ComponentGroup group, IInputComponent lobbyIdInput, IButtonComponent connectButton, IButtonComponent
        hostButton)
        CreateMatchmakingTab(float startY) {
        var group = new ComponentGroup(parent: _backgroundGroup);
        var y = startY;

        // Header
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, LabelHeight),
            JoinSessionText,
            fontSize: 18,
            alignment: TextAnchor.MiddleCenter
        );
        y -= JoinHeaderSpacing;

        // Description
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, DescriptionHeight),
            JoinSessionDescText,
            UiManager.SubTextFontSize,
            alignment: TextAnchor.MiddleCenter
        );
        y -= JoinDescSpacing;

        // Lobby ID label
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            LobbyIdLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= LobbyIdLabelSpacing;

        // Lobby ID input
        var lobbyIdInput = new InputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            "",
            LobbyIdPlaceholder,
            characterLimit: 12
        );
        y -= (UniformHeight + 20f);

        // Two buttons side-by-side (same layout as Direct IP tab)
        var buttonGap = 10f;
        var buttonWidth = (ContentWidth - buttonGap) / 2f;
        var buttonOffset = ((buttonWidth + buttonGap) / 2f);

        // Connect button (left)
        var connectButton = new ButtonComponent(
            group,
            new Vector2(InitialX - buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            LobbyConnectButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        connectButton.SetOnPress(OnLobbyConnectButtonPressed);

        // Host Lobby button (right)
        var hostButton = new ButtonComponent(
            group,
            new Vector2(InitialX + buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            HostLobbyButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        hostButton.SetOnPress(OnHostLobbyButtonPressed);

        y -= (UniformHeight + 15f);

        // Browse Lobbies button (full width)
        var browseButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            BrowseLobbyButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        browseButton.SetOnPress(OnBrowseMatchmakingLobbiesPressed);

        return (group, lobbyIdInput, connectButton, hostButton);
    }

    /// <summary>
    /// Creates the Steam tab content with lobby management buttons.
    /// </summary>
    private (ComponentGroup? group, IButtonComponent? createButton, IButtonComponent? browseButton,
        IButtonComponent? joinButton) CreateSteamTab(float startY) {
        if (!SteamManager.IsInitialized) {
            return (null, null, null, null);
        }

        var group = new ComponentGroup(activeSelf: false, parent: _backgroundGroup);
        var y = startY;

        // Status text
        new TextComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, LabelHeight),
            SteamConnectedText,
            UiManager.SubTextFontSize,
            alignment: TextAnchor.MiddleCenter
        );
        y -= SteamTextSpacing;

        // Create lobby button
        var createButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            CreateLobbyButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        createButton.SetOnPress(OnCreateLobbyButtonPressed);
        y -= (UniformHeight + SteamButtonSpacing);

        // Browse lobbies button
        var browseButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            BrowseLobbyButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        browseButton.SetOnPress(OnBrowseLobbyButtonPressed);
        y -= (UniformHeight + SteamButtonSpacing);

        // Join friend button
        var joinButton = new ButtonComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            JoinFriendButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        joinButton.SetOnPress(OnJoinFriendButtonPressed);

        return (group, createButton, browseButton, joinButton);
    }

    /// <summary>
    /// Creates the Direct IP tab content with address/port inputs and connect/host buttons.
    /// </summary>
    private (ComponentGroup group, IInputComponent addressInput, IInputComponent portInput,
        IButtonComponent connectButton, IButtonComponent hostButton)
        CreateDirectIpTab(float startY) {
        var group = new ComponentGroup(activeSelf: false, parent: _backgroundGroup);
        var y = startY;

        // Server address section
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            ServerAddressLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= ServerAddressLabelSpacing;

        var addressInput = new IpInputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            _modSettings.ConnectAddress,
            ServerAddressPlaceholder
        );
        y -= (UniformHeight + ServerAddressInputSpacing);

        // Port section
        new TextComponent(
            group,
            new Vector2(InitialX + TextIndentWidth, y),
            new Vector2(ContentWidth, LabelHeight),
            PortLabelText,
            UiManager.NormalFontSize,
            alignment: TextAnchor.MiddleLeft
        );
        y -= PortLabelSpacing;

        var joinPort = _modSettings.ConnectPort;
        var portInput = new PortInputComponent(
            group,
            new Vector2(InitialX, y),
            new Vector2(ContentWidth, UniformHeight),
            joinPort == -1 ? "" : joinPort.ToString(),
            PortPlaceholder
        );
        y -= (UniformHeight + 20f);

        // Direct IP button values
        var buttonGap = 10f;
        var buttonWidth = (ContentWidth - buttonGap) / 2f;
        var buttonOffset = ((buttonWidth + buttonGap) / 2f);

        // Connect button (left)
        var connectButton = new ButtonComponent(
            group,
            new Vector2(InitialX - buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            DirectConnectButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        connectButton.SetOnPress(OnDirectConnectButtonPressed);

        // Host button (right)
        var hostButton = new ButtonComponent(
            group,
            new Vector2(InitialX + buttonOffset, y),
            new Vector2(buttonWidth, UniformHeight),
            HostButtonText,
            Resources.TextureManager.ButtonBg,
            Resources.FontManager.UIFontRegular,
            UiManager.NormalFontSize
        );
        hostButton.SetOnPress(OnStartButtonPressed);

        return (group, addressInput, portInput, connectButton, hostButton);
    }

    /// <summary>
    /// Creates the feedback text component that displays connection status and errors.
    /// </summary>
    private ITextComponent CreateFeedbackText(float contentY) {
        var feedback = new TextComponent(
            _backgroundGroup,
            new Vector2(InitialX, contentY),
            new Vector2(ContentWidth, FeedbackTextHeight),
            new Vector2(0.5f, 1f),
            "",
            UiManager.SubTextFontSize,
            alignment: TextAnchor.UpperCenter,
            wrap: true
        );

        feedback.SetActive(false);

        return feedback;
    }

    /// <summary>
    /// Finalizes the UI layout by reparenting components and positioning tabs correctly.
    /// </summary>
    private void FinalizeLayout() {
        ConnectInterfaceHelpers.ReparentComponentGroup(_backgroundGroup, _backgroundPanel);
        ConnectInterfaceHelpers.PositionTabButtonsFixed(
            _backgroundPanel,
            _matchmakingTab,
            _steamTab,
            _directIpTab
        );

        LogFinalPositions();
    }

    /// <summary>
    /// Logs the final Unity RectTransform positions after reparenting for debugging.
    /// </summary>
    private void LogFinalPositions() {
        if (_portInput is Component.Component portComp &&
            _directConnectButton is Component.Component connectComp &&
            _serverButton is Component.Component hostComp) {
            var portRect = portComp.GameObject.GetComponent<RectTransform>();
            var connectRect = connectComp.GameObject.GetComponent<RectTransform>();
            var hostRect = hostComp.GameObject.GetComponent<RectTransform>();

            Logger.Info($"[ConnectInterface] Final Unity positions:");
            Logger.Info($"  Port: pos={portRect.anchoredPosition}, size={portRect.sizeDelta}");
            Logger.Info($"  Connect: pos={connectRect.anchoredPosition}, size={connectRect.sizeDelta}");
            Logger.Info($"  Host: pos={hostRect.anchoredPosition}, size={hostRect.sizeDelta}");
        }
    }

    #endregion

    #region Tab Management

    /// <summary>
    /// Switches the active tab and updates button states and content visibility.
    /// </summary>
    /// <param name="tab">The tab to activate.</param>
    private void SwitchTab(Tab tab) {
        _activeTab = tab;
        // (coop) the waiting room covers the tabs: a later switch (the matchmaking check's) waits for it to close
        if (WaitingRoom.IsShown) return;

        // Hide lobby browsers and config panels if visible
        _lobbyBrowserPanel.Hide();
        _steamLobbyBrowserPanel?.Hide();
        _lobbyConfigPanel.Hide();
        _steamLobbyConfigPanel?.Hide();
        // Update tab button visual states
        _matchmakingTab.SetTabActive(tab == Tab.Matchmaking);
        _steamTab?.SetTabActive(tab == Tab.Steam);
        _directIpTab.SetTabActive(tab == Tab.DirectIp);

        // Show only the active tab's content
        _matchmakingGroup.SetActive(
            tab == Tab.Matchmaking &&
            _isMatchmakingReady &&
            !_isMatchmakingVersionBlocked &&
            !_isCheckingMatchmakingVersion
        );
        _steamGroup?.SetActive(tab == Tab.Steam);
        _directIpGroup.SetActive(tab == Tab.DirectIp);
        RefreshMatchmakingStatusFeedback();
    }

    /// <summary>
    /// (coop) Shows the waiting room in place of the tabs and their content (Start for the host only).
    /// </summary>
    public void ShowWaitingRoom(bool isHost) {
        _lobbyBrowserPanel.Hide();
        _steamLobbyBrowserPanel?.Hide();
        _lobbyConfigPanel.Hide();
        _steamLobbyConfigPanel?.Hide();
        _matchmakingTab.SetActive(false);
        _steamTab?.SetActive(false);
        _directIpTab.SetActive(false);
        _matchmakingGroup.SetActive(false);
        _steamGroup?.SetActive(false);
        _directIpGroup.SetActive(false);
        WaitingRoom.Show(isHost);
    }

    /// <summary>
    /// (coop) Hides the waiting room and shows the tabs again, on the one that was active.
    /// </summary>
    public void HideWaitingRoom() {
        if (!WaitingRoom.IsShown) return;
        WaitingRoom.Hide();
        _matchmakingTab.SetActive(true);
        _steamTab?.SetActive(true);
        _directIpTab.SetActive(true);
        SwitchTab(_activeTab);
    }

    /// <summary>
    /// Shows or hides the entire multiplayer menu interface.
    /// </summary>
    /// <param name="active">True to show the menu, false to hide it.</param>
    public void SetMenuActive(bool active) {
        _backgroundPanel.SetActive(active);
        _glowingNotch.SetActive(active);

        if (active && !_isMatchmakingVersionBlocked && !_isCheckingMatchmakingVersion) {
            BeginMatchmakingVersionCheck();
        }
    }

    #endregion

    #region Game-style menu (Silkbound)

    // The game-style multiplayer menu (Ui/GameMenu) drives the same paths as this panel's buttons. ponytail: this
    // panel's inputs stay the one store of the name, code, address and port for both menus (it is always built: it
    // is also the fallback); split them out if the panel is ever removed.

    /// <summary>Every message this panel's feedback line shows (the game-style menu shows it on its own line).</summary>
    internal event Action<string>? FeedbackShown;

    /// <summary>Raised when <see cref="MatchmakingUsable"/> or <see cref="Connecting"/> changes.</summary>
    internal event Action? StateChanged;

    internal string Name {
        get => _usernameInput.GetInput();
        set => _usernameInput.SetInput(value);
    }

    internal string Address {
        get => _addressInput.GetInput();
        set => _addressInput.SetInput(value);
    }

    internal string Port {
        get => _portInput.GetInput();
        set => _portInput.SetInput(value);
    }

    /// <summary>The invite code to join with (without the spaces a paste brings).</summary>
    internal string Code {
        set => _lobbyIdInput.SetInput(MenuChoices.CleanCode(value));
    }

    /// <summary>The invite code of the lobby hosted or joined; null once disconnected.</summary>
    internal string? InviteCode { get; private set; }

    /// <summary>How this player hosts (set by <see cref="Host"/>); null once disconnected.</summary>
    internal HostVia? HostedVia { get; private set; }

    /// <summary>The port an IP host listens on.</summary>
    internal int HostedPort { get; private set; }

    /// <summary>Invite codes can be used: the matchmaking server answered and needs no update.</summary>
    internal bool MatchmakingUsable =>
        _isMatchmakingReady && !_isMatchmakingVersionBlocked && !_isCheckingMatchmakingVersion;

    /// <summary>Why invite codes can't be used now (the panel's matchmaking status line), or null when they can.</summary>
    internal string? MatchmakingStatus =>
        _isCheckingMatchmakingVersion ? MatchmakingCheckingText :
        _isMatchmakingVersionBlocked ? MatchmakingUpdateRequiredText :
        !_isMatchmakingReady ? MatchmakingUnavailableText : null;

    /// <summary>A join is under way (a second press is refused).</summary>
    internal bool Connecting => _isLobbyJoinInProgress || _isDirectConnecting;

    private bool _isDirectConnecting;

    /// <summary>
    /// (Silkbound) The host backed out of the save slots: what Host made before them goes (the invite code's lobby on
    /// the matchmaking server and its bound socket, a Steam lobby). No server started, so nothing else closed them:
    /// the next Host was refused while the lobby lived ("Failed to create lobby") and the socket kept port 26960.
    /// </summary>
    internal void CancelHost() {
        MmsClient.CloseLobby();
        CleanupHolePunchSocket(HolePunchEncryptedTransportServer.PreBoundSocket);
        HolePunchEncryptedTransportServer.PreBoundSocket = null;
        if (_pendingHostedSteamLobbyId != null) {
            SteamManager.LeaveLobby();
            _pendingHostedSteamLobbyId = null;
            _pendingHostedSteamLobbyIsPublic = false;
        }

        InviteCode = null;
        HostedVia = null;
    }

    /// <summary>Hosts as the panel's paths do: an invite-code lobby, a Steam lobby, or on a port.</summary>
    internal void Host(HostVia via, LobbyVisibility visibility) {
        if (!ValidateUsername(out var username)) return;
        RememberName(username);
        HostedVia = via;
        switch (via) {
            case HostVia.InviteCode:
                if (_isMatchmakingVersionBlocked) return;
                CreateMatchmakingLobbyWithConfig(visibility);
                break;
            case HostVia.Steam:
                if (!SteamManager.IsInitialized) {
                    ShowFeedback(Color.red, SteamUnavailable);
                    return;
                }

                CreateSteamLobbyWithConfig(visibility);
                break;
            default:
                if (TryParsePort(_portInput.GetInput(), out var port)) HostedPort = port;
                OnStartButtonPressed();
                break;
        }
    }

    internal void JoinWithCode() {
        if (ValidateUsername(out var username)) RememberName(username);
        OnLobbyConnectButtonPressed();
    }

    internal void JoinByIp() {
        if (Connecting) {
            ShowFeedback(Color.yellow, "正在连接，请稍候……");
            return;
        }

        OnDirectConnectButtonPressed();
    }

    internal void JoinSteamFriend() => OnJoinFriendButtonPressed();

    internal void CheckMatchmaking() => BeginMatchmakingVersionCheck();

    /// <summary>The public lobbies: the matchmaking ones, and the Steam ones when Steam is up (null when none could be fetched).</summary>
    internal void FetchPublicLobbies(Action<List<PublicLobbyInfo>?> done) =>
        MonoBehaviourUtil.Instance.StartCoroutine(FetchPublicLobbiesCoroutine(done));

    private IEnumerator FetchPublicLobbiesCoroutine(Action<List<PublicLobbyInfo>?> done) {
        ShowFeedback(Color.yellow, FetchingLobbies);
        var all = new List<PublicLobbyInfo>();
        var failed = 0;
        var kinds = SteamManager.IsInitialized
            ? new[] { PublicLobbyType.Matchmaking, PublicLobbyType.Steam }
            : new[] { PublicLobbyType.Matchmaking };
        foreach (var kind in kinds) {
            var task = MmsClient.GetPublicLobbiesAsync(kind);
            yield return new WaitUntil(() => task.IsCompleted);
            if (task.IsCompletedSuccessfully && task.Result != null) {
                all.AddRange(task.Result);
                continue;
            }

            failed++;
            if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
                ActivateMatchmakingVersionBlock();
                done(all);
                yield break;
            }
        }

        if (failed == kinds.Length) {
            ShowFeedback(Color.red, ErrorLobbyList);
            done(null);
            yield break;
        }

        if (all.Count > 0) ShowFeedback(Color.green, $"找到 {all.Count} 个房间");
        done(all);
    }

    internal void JoinPublicLobby(PublicLobbyInfo lobby) {
        if (lobby.LobbyType == PublicLobbyType.Steam) {
            JoinSteamLobbyFromBrowser(lobby.ConnectionData);
            return;
        }

        Code = lobby.LobbyCode;
        JoinWithCode();
    }

    private void RememberName(string username) {
        if (_modSettings.Username == username) return;
        _modSettings.Username = username;
        _modSettings.Save();
    }

    #endregion

    #region Button Callbacks - Matchmaking Tab

    /// <summary>
    /// Handles the Matchmaking tab's "Connect to Lobby" button press.
    /// Looks up lobby via MMS and connects to the host.
    /// </summary>
    private void OnLobbyConnectButtonPressed() {
        if (_isMatchmakingVersionBlocked) {
            return;
        }

        if (_isLobbyJoinInProgress) {
            ShowFeedback(Color.yellow, "正在连接，请稍候……");
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        var lobbyId = _lobbyIdInput.GetInput();
        if (string.IsNullOrWhiteSpace(lobbyId)) {
            ShowFeedback(Color.red, "请输入邀请码");
            return;
        }

        // Arm the one-time retry for a hole-punch failure
        _pendingHolePunchRetryLobbyId = lobbyId;
        InviteCode = lobbyId;

        SetLobbyJoinInProgress();
        ShowFeedback(Color.yellow, ConnectingText);
        MonoBehaviourUtil.Instance.StartCoroutine(JoinLobbyCoroutine(lobbyId, username));
    }

    /// <summary>
    /// Coroutine to join a lobby, handling both Matchmaking and Steam types.
    /// </summary>
    private IEnumerator JoinLobbyCoroutine(string lobbyId, string username) {
        ShowFeedback(Color.yellow, "正在加入房间……");

        // Create hole-punch socket for non-Steam lobbies
        var holePunchSocket = CreateHolePunchSocket(_modSettings.MmsSettings.LocalBindIp);
        var clientPort = GetSocketPort(holePunchSocket);

        // Join lobby and get connection info
        var task = MmsClient.JoinLobbyAsync(lobbyId, clientPort);
        yield return new WaitUntil(() => task.IsCompleted);

        if (!task.IsCompletedSuccessfully) {
            CleanupHolePunchSocket(holePunchSocket);
            ResetConnectionButtons();
            Logger.Error(
                $"ConnectInterface: JoinLobbyAsync failed: {task.Exception?.GetBaseException().Message ?? "cancelled"}"
            );
            ShowFeedback(Color.red, ErrorLobbyJoin);
            yield break;
        }

        var lobbyInfo = task.Result;
        if (lobbyInfo == null) {
            CleanupHolePunchSocket(holePunchSocket);
            ResetConnectionButtons();

            if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
                ActivateMatchmakingVersionBlock();
                yield break;
            }

            ShowFeedback(Color.red, ErrorLobbyJoin);
            yield break;
        }

        var connectionData = lobbyInfo.ConnectionData;
        var lobbyType = lobbyInfo.LobbyType;
        var lanConnectionData = lobbyInfo.LanConnectionData;
        var joinId = lobbyInfo.JoinId;

        // Handle connection based on lobby type
        if (lobbyType == PublicLobbyType.Steam) {
            CleanupHolePunchSocket(holePunchSocket);
            ConnectToSteamLobby(connectionData);
        } else {
            if (string.IsNullOrEmpty(joinId)) {
                CleanupHolePunchSocket(holePunchSocket);
                ResetConnectionButtons();
                ShowFeedback(Color.red, ErrorLobbyJoin);
                yield break;
            }

            var joinTask = MmsClient.CoordinateMatchmakingJoinAsync(
                joinId,
                (data, endpoint) => { holePunchSocket.SendTo(data, endpoint); }
            );

            yield return new WaitUntil(() => joinTask.IsCompleted);

            if (!joinTask.IsCompletedSuccessfully) {
                CleanupHolePunchSocket(holePunchSocket);
                ResetConnectionButtons();
                Logger.Error(
                    $"ConnectInterface: CoordinateMatchmakingJoinAsync failed: {joinTask.Exception?.GetBaseException().Message ?? "cancelled"}"
                );
                ShowFeedback(Color.red, ErrorLobbyJoin);
                yield break;
            }

            var joinStart = joinTask.Result;
            if (joinStart == null) {
                CleanupHolePunchSocket(holePunchSocket);
                ResetConnectionButtons();

                if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
                    ActivateMatchmakingVersionBlock();
                    yield break;
                }

                if (MmsClient.LastJoinFailureReason == "client_path_mismatch") {
                    ShowFeedback(Color.red, ErrorSplitTunnelDetected);
                    yield break;
                }

                ShowFeedback(Color.red, ErrorLobbyJoin);
                yield break;
            }

            ConnectToMatchmakingLobby(
                $"{joinStart.HostIp}:{joinStart.HostPort}",
                lanConnectionData,
                _modSettings.MmsSettings.PreferLanFastPath,
                username,
                holePunchSocket
            );
        }
    }

    /// <summary>
    /// Handles the Matchmaking tab's "Host Lobby" button press.
    /// Shows the lobby configuration panel.
    /// </summary>
    private void OnHostLobbyButtonPressed() {
        if (_isMatchmakingVersionBlocked) {
            return;
        }

        if (!ValidateUsername(out _)) {
            return;
        }

        // Show config panel with default name
        _matchmakingGroup.SetActive(false);
        _lobbyConfigPanel.Show();
    }

    /// <summary>
    /// Creates a matchmaking lobby with the specified configuration.
    /// Called from the config panel's Create callback.
    /// </summary>
    private void CreateMatchmakingLobbyWithConfig(LobbyVisibility visibility) {
        if (!ValidateUsername(out var username)) {
            return;
        }

        ShowFeedback(Color.yellow, "正在创建房间……");
        Logger.Info($"Host lobby requested: ({visibility}) - HolePunch transport");

        MonoBehaviourUtil.Instance.StartCoroutine(
            CreateLobbyWithConfigCoroutine(visibility, PublicLobbyType.Matchmaking, username)
        );
    }

    /// <summary>
    /// Creates a Steam lobby with the specified configuration.
    /// Called from the Steam config panel's Create callback.
    /// </summary>
    private void CreateSteamLobbyWithConfig(LobbyVisibility visibility) {
        if (_creatingSteamLobby) return;
        if (!ValidateUsername(out var username)) {
            return;
        }

        ShowFeedback(Color.yellow, "正在创建 Steam 房间……");
        Logger.Info($"Steam lobby requested: ({visibility})");

        // Convert visibility to Steam lobby type
        var steamLobbyType = visibility switch {
            LobbyVisibility.Public => ELobbyType.k_ELobbyTypePublic,
            LobbyVisibility.FriendsOnly => ELobbyType.k_ELobbyTypeFriendsOnly,
            LobbyVisibility.Private => ELobbyType.k_ELobbyTypePrivate,
            _ => ELobbyType.k_ELobbyTypeFriendsOnly
        };

        // Capture visibility for callback closure
        var isPublic = visibility == LobbyVisibility.Public;

        _creatingSteamLobby = true;
        SteamManager.LobbyCreatedEvent += OnLobbyCreatedCallback;
        SteamManager.CreateFailed += OnCreationFailed;

        // Steam and the server both count the host toward CoopLimit.Total.
        SteamManager.CreateLobby(username, lobbyType: steamLobbyType);
        return;

        void FinishRequest() {
            _creatingSteamLobby = false;
            SteamManager.LobbyCreatedEvent -= OnLobbyCreatedCallback;
            SteamManager.CreateFailed -= OnCreationFailed;
        }

        void OnCreationFailed() {
            FinishRequest();
            ResetConnectionButtons();
            ShowFeedback(Color.red, "创建 Steam 房间失败。请确认 Steam 在线，或改用邀请码。");
        }

        void OnLobbyCreatedCallback(CSteamID steamLobbyId, string _) {
            FinishRequest();

            _pendingHostedSteamLobbyId = steamLobbyId.m_SteamID.ToString();
            _pendingHostedSteamLobbyIsPublic = isPublic;

            ShowFeedback(Color.yellow, "Steam 房间已创建，正在启动主机……");
            StartHostButtonPressed?.Invoke("0.0.0.0", 0, username, TransportType.Steam, null);
        }
    }

    /// <summary>
    /// Finalizes a hosted Steam lobby after the local host has fully connected.
    /// Public lobbies are registered with MMS only after the Steam P2P server is actually live.
    /// </summary>
    private IEnumerator FinalizeHostedSteamLobbyCoroutine(string steamLobbyId, bool isPublic) {
        if (isPublic) {
            var task = MmsClient.RegisterSteamLobbyAsync(
                steamLobbyId,
                isPublic: true,
                gameVersion: Application.version
            );

            yield return new WaitUntil(() => task.IsCompleted);

            if (!task.IsCompletedSuccessfully || task.Result == null) {
                ShowFeedback(Color.yellow, "Steam 房间已创建，但未能加入公开房间列表。");
            } else {
                ShowFeedback(Color.green, "Steam 房间已创建");
            }
        } else {
            ShowFeedback(Color.green, "Steam 房间已创建");
        }

        SteamManager.SetLobbyReady(true);
    }


    /// <summary>
    /// Coroutine for async lobby creation with config.
    /// </summary>
    private IEnumerator CreateLobbyWithConfigCoroutine(
        LobbyVisibility visibility,
        PublicLobbyType lobbyType,
        string username
    ) {
        var isPublic = visibility == LobbyVisibility.Public;

        // Create socket first to get actual port
        var holePunchSocket = CreateHolePunchSocket(_modSettings.MmsSettings.LocalBindIp);
        var actualPort = GetSocketPort(holePunchSocket);

        var task = MmsClient.CreateLobbyAsync(
            hostPort: actualPort,
            isPublic: isPublic,
            gameVersion: Application.version,
            lobbyType: lobbyType,
            hostIpOverride: _modSettings.MmsSettings.HostIpOverride,
            hostLanIpOverride: _modSettings.MmsSettings.HostLanIpOverride
        );

        yield return new WaitUntil(() => task.IsCompleted);

        if (!task.IsCompletedSuccessfully) {
            CleanupHolePunchSocket(holePunchSocket);
            Logger.Error(
                $"ConnectInterface: CreateLobbyAsync failed: {task.Exception?.GetBaseException().Message ?? "cancelled"}"
            );
            ShowFeedback(Color.red, ErrorLobbyCreate);
            yield break;
        }

        var (lobbyId, lobbyName, _) = task.Result;
        InviteCode = lobbyId;
        if (lobbyId == null || lobbyName == null) {
            if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
                CleanupHolePunchSocket(holePunchSocket);
                ActivateMatchmakingVersionBlock();
                yield break;
            }

            ShowFeedback(Color.red, ErrorLobbyCreate);
            CleanupHolePunchSocket(holePunchSocket);
            yield break;
        }

        // (Silkbound) no code in the chat or the message line: a chat line faded before the code was usable (the server
        // starts once a save is picked) and showed it on stream; the waiting room and the pause menu show it, hidden
        // until the player shows it
        ShowFeedback(Color.green, visibility == LobbyVisibility.Private ? "私密房间已创建" : "公开房间已创建");

        // Pass the pre-bound socket to the transport layer before hosting
        HolePunchEncryptedTransportServer.PreBoundSocket = holePunchSocket;

        StartHostButtonPressed?.Invoke("0.0.0.0", actualPort, username, TransportType.HolePunch, null);
    }

    /// <summary>
    /// Handles the Matchmaking tab's "Browse Lobbies" button press.
    /// Fetches and displays public lobbies from the MMS.
    /// </summary>
    private void OnBrowseMatchmakingLobbiesPressed() {
        if (_isMatchmakingVersionBlocked) {
            return;
        }

        // Hide matchmaking content and show lobby browser
        _matchmakingGroup.SetActive(false);
        _lobbyBrowserPanel.Show();

        ShowFeedback(Color.yellow, FetchingLobbies);
        MonoBehaviourUtil.Instance.StartCoroutine(FetchLobbiesCoroutine());
    }

    /// <summary>
    /// Coroutine for async lobby fetching (Matchmaking tab).
    /// </summary>
    private IEnumerator FetchLobbiesCoroutine() {
        var task = MmsClient.GetPublicLobbiesAsync(PublicLobbyType.Matchmaking);

        // Wait for async operation without blocking main thread
        yield return new WaitUntil(() => task.IsCompleted);

        var lobbies = task.Result;
        if (lobbies == null) {
            if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
                _lobbyBrowserPanel.Hide();
                ActivateMatchmakingVersionBlock();
                yield break;
            }

            ShowFeedback(Color.red, ErrorLobbyList);
            yield break;
        }

        // Update panel with lobbies and show
        _lobbyBrowserPanel.SetLobbies(lobbies);
        _lobbyBrowserPanel.Show();

        if (lobbies.Count == 0) {
            ShowFeedback(Color.yellow, "暂无公开房间");
        } else {
            ShowFeedback(Color.green, $"找到 {lobbies.Count} 个房间");
        }

        Logger.Info($"ConnectInterface: Displaying {lobbies.Count} public lobbies");
    }

    #endregion

    #region Button Callbacks - Steam Tab

    /// <summary>
    /// Handles the Steam tab's "Create Lobby" button press.
    /// Shows the Steam lobby configuration panel.
    /// </summary>
    private void OnCreateLobbyButtonPressed() {
        if (!SteamManager.IsInitialized) {
            ShowFeedback(Color.red, SteamUnavailable);
            Logger.Warn("Cannot create Steam lobby: Steam is not initialized");
            return;
        }

        if (!ValidateUsername(out _)) {
            return;
        }

        if (_steamLobbyConfigPanel == null || _steamGroup == null) return;

        // Show config panel with default name
        _steamGroup.SetActive(false);
        _steamLobbyConfigPanel.Show();
    }

    /// <summary>
    /// Handles the Steam tab's "Browse Public Lobbies" button press.
    /// Requests a list of available public Steam lobbies from MMS.
    /// </summary>
    private void OnBrowseLobbyButtonPressed() {
        if (!SteamManager.IsInitialized) {
            ShowFeedback(Color.red, SteamUnavailable);
            return;
        }

        if (_steamLobbyBrowserPanel == null || _steamGroup == null) return;

        // Hide Steam content and show lobby browser
        _steamGroup.SetActive(false);
        _steamLobbyBrowserPanel.Show();

        ShowFeedback(Color.yellow, FetchingLobbies);
        MonoBehaviourUtil.Instance.StartCoroutine(FetchSteamLobbiesCoroutine());
    }

    /// <summary>
    /// Coroutine for async Steam lobby fetching from MMS.
    /// </summary>
    private IEnumerator FetchSteamLobbiesCoroutine() {
        var task = MmsClient.GetPublicLobbiesAsync(PublicLobbyType.Steam); // Filter by steam type

        yield return new WaitUntil(() => task.IsCompleted);

        var lobbies = task.Result;
        if (lobbies == null) {
            ShowFeedback(Color.red, ErrorLobbyList);
            yield break;
        }

        _steamLobbyBrowserPanel?.SetLobbies(lobbies);

        ShowFeedback(
            lobbies.Count == 0 ? Color.yellow : Color.green,
            lobbies.Count == 0
                ? "暂无公开房间"
                : $"找到 {lobbies.Count} 个房间"
        );

        Logger.Info($"ConnectInterface: Displaying {lobbies.Count} public lobbies (Steam tab)");
    }

    /// <summary>
    /// Joins a Steam lobby from the browser using the Steam lobby ID.
    /// Uses Steam's native join flow, not MMS invite codes.
    /// </summary>
    /// <param name="steamLobbyIdString">The Steam lobby ID as a string.</param>
    private void JoinSteamLobbyFromBrowser(string steamLobbyIdString) {
        if (!SteamManager.IsInitialized) {
            ShowFeedback(Color.red, SteamUnavailable);
            return;
        }

        if (!ulong.TryParse(steamLobbyIdString, out var steamLobbyId)) {
            ShowFeedback(Color.red, "Steam 房间 ID 无效");
            return;
        }

        ShowFeedback(Color.yellow, "正在加入 Steam 房间……");
        SteamManager.JoinLobby(new CSteamID(steamLobbyId));
    }

    /// <summary>
    /// Handles the Steam tab's "Join Friend" button press.
    /// Opens the Steam Friends overlay to allow joining via friend invite.
    /// </summary>
    private void OnJoinFriendButtonPressed() {
        if (!SteamManager.IsInitialized) {
            ShowFeedback(Color.red, SteamUnavailable);
            return;
        }

        SteamFriends.ActivateGameOverlay("Friends");
        ShowFeedback(Color.yellow, "已打开 Steam 好友列表。右键点击好友，选择“加入游戏”。");
    }

    #endregion

    #region Button Callbacks - Direct IP Tab

    /// <summary>
    /// Handles the Direct IP tab's "Connect" button press.
    /// Validates inputs and initiates a direct IP connection to a server.
    /// </summary>
    private void OnDirectConnectButtonPressed() {
        var address = _addressInput.GetInput();
        if (string.IsNullOrEmpty(address)) {
            ShowFeedback(Color.red, ErrorEnterAddress);
            return;
        }

        if (!TryParsePort(_portInput.GetInput(), out var port)) {
            ShowFeedback(Color.red, ErrorEnterValidPort);
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        SaveConnectionSettings(address, port, username);

        _directConnectButton.SetText(ConnectingText);
        _directConnectButton.SetInteractable(false);
        _isDirectConnecting = true;
        StateChanged?.Invoke();

        Logger.Debug($"Connecting to {address}:{port} as {username}");
        ConnectButtonPressed?.Invoke(address, port, username, TransportType.Udp, null);
    }

    /// <summary>
    /// Handles the Direct IP tab's "Host" button press.
    /// Validates inputs and starts hosting a server on the specified port.
    /// </summary>
    private void OnStartButtonPressed() {
        if (!TryParsePort(_portInput.GetInput(), out var port)) {
            ShowFeedback(Color.red, ErrorEnterValidPortHost);
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        SaveConnectionSettings(null, port, username);

        StartHostButtonPressed?.Invoke("", port, username, TransportType.Udp, null);
    }

    #endregion

    #region Steam Event Callbacks

    /// <summary>
    /// Called when the list of available Steam lobbies is received.
    /// Auto-joins the first lobby if any are found.
    /// </summary>
    /// <param name="lobbyIds">Array of Steam lobby IDs found in the search.</param>
    private void OnLobbyListReceived(CSteamID[] lobbyIds) {
        if (lobbyIds.Length == 0) {
            ShowFeedback(Color.yellow, "未找到房间");
            return;
        }

        Logger.Info($"Found {lobbyIds.Length} lobbies. Auto-joining first one.");
        ShowFeedback(Color.yellow, $"找到 {lobbyIds.Length} 个房间，正在加入第一个房间……");

        SteamManager.JoinLobby(lobbyIds[0]);
    }

    /// <summary>
    /// Called when successfully joined a Steam lobby.
    /// Initiates connection to the lobby host via Steam P2P.
    /// </summary>
    /// <param name="lobbyId">The Steam ID of the joined lobby.</param>
    private void OnLobbyJoined(CSteamID lobbyId) {
        Logger.Info($"Joined lobby: {lobbyId}");
        ShowFeedback(Color.green, "已加入房间，正在连接房主……");

        var hostId = SteamManager.GetLobbyOwner(lobbyId);

        if (!ValidateUsername(out var username)) {
            SteamManager.LeaveLobby();
            return;
        }

        RememberName(username);
        // Connect using Steam ID as address with Steam transport
        ConnectButtonPressed?.Invoke(hostId.ToString(), 0, username, TransportType.Steam, null);
    }

    /// <summary>
    /// Handles connection to a Steam lobby.
    /// </summary>
    private void ConnectToSteamLobby(string connectionData) {
        if (!SteamManager.IsInitialized) {
            ResetConnectionButtons();
            ShowFeedback(Color.red, SteamUnavailable);
            return;
        }

        if (!ulong.TryParse(connectionData, out var steamLobbyId)) {
            ShowFeedback(Color.red, "Steam 房间 ID 无效");
            Logger.Warn($"ConnectInterface: MMS returned invalid Steam lobby ID '{connectionData}'");
            return;
        }

        ShowFeedback(Color.yellow, "正在加入 Steam 房间……");
        SteamManager.JoinLobby(new CSteamID(steamLobbyId));
    }

    #endregion

    #region Connection Event Callbacks

    /// <summary>
    /// Called when the client successfully establishes a connection to the server.
    /// Resets UI state and displays success message.
    /// </summary>
    public void OnSuccessfulConnect() {
        if (SteamManager.IsHostingLobby && _pendingHostedSteamLobbyId != null) {
            var steamLobbyId = _pendingHostedSteamLobbyId;
            var isPublic = _pendingHostedSteamLobbyIsPublic;

            _pendingHostedSteamLobbyId = null;
            _pendingHostedSteamLobbyIsPublic = false;

            MonoBehaviourUtil.Instance.StartCoroutine(FinalizeHostedSteamLobbyCoroutine(steamLobbyId, isPublic));
        }

        ShowFeedback(Color.green, MsgConnected);
        ResetConnectionButtons();
    }

    /// <summary>
    /// Called when the client disconnects from the server.
    /// Resets the connection UI to allow reconnection.
    /// </summary>
    public void OnClientDisconnect() {
        InviteCode = null;
        HostedVia = null;
        HostedPort = 0;
        HideWaitingRoom();
        ResetConnectionButtons();
    }

    /// <summary>
    /// Called when a connection attempt fails.
    /// Displays an appropriate error message based on the failure reason.
    /// </summary>
    /// <param name="result">Details about why the connection failed.</param>
    /// <param name="fallbackAddress">Optional fallback address (IP:Port) to attempt on failure.</param>
    public void OnFailedConnect(ConnectionFailedResult result, string? fallbackAddress = null) {
        // If we have a fallback connection to try, we do so now. (coop) Only when the LAN address didn't connect: a host
        // that answered with a refusal (other addons: another game or Silkbound version; a message) refuses the public
        // one too, and the retry hid its reason behind "LAN failed"
        if (result.Reason is not (ConnectionFailedReason.InvalidAddons or ConnectionFailedReason.Other) &&
            !string.IsNullOrEmpty(fallbackAddress) &&
            TryParseConnectionData(fallbackAddress, out var address, out var port)) {
            ShowFeedback(Color.yellow, "局域网连接失败，正在尝试公网连接……");
            Logger.Info($"ConnectInterface: LAN connection failed, retrying Public at {address}:{port}");

            // Trigger the fallback connection using the current username input
            var username = _usernameInput.GetInput();
            ConnectButtonPressed?.Invoke(address, port, username, TransportType.HolePunch, null);
            return;
        }

        // If this was a timeout and we have a pending retry, consume it and re-run the full connect flow.
        if (_pendingHolePunchRetryLobbyId != null && result.Reason == ConnectionFailedReason.TimedOut) {
            var lobbyIdToRetry = _pendingHolePunchRetryLobbyId;
            _pendingHolePunchRetryLobbyId = null;

            if (ValidateUsername(out var username)) {
                Logger.Info(
                    $"ConnectInterface: Connection timed out. Retrying full join flow for lobby {lobbyIdToRetry} once."
                );
                SetLobbyJoinInProgress();
                ShowFeedback(Color.yellow, "连接超时，正在重试……");
                MonoBehaviourUtil.Instance.StartCoroutine(JoinLobbyCoroutine(lobbyIdToRetry, username));
                return;
            }
        }

        ResetConnectionButtons();
        _pendingHolePunchRetryLobbyId = null;
        InviteCode = null;

        var message = GetFailureMessage(result);
        ShowFeedback(Color.red, message);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Validates the username input field.
    /// </summary>
    /// <param name="username">Output parameter containing the validated username.</param>
    /// <returns>True if username is valid, false otherwise.</returns>
    private bool ValidateUsername(out string username) {
        // co-op: an empty box takes the Steam name, so a friend who accepts an invite before typing a name still
        // connects; the box shows it, and the LAN fallback, which rereads the box, uses it too
        if (_usernameInput.GetInput().Length == 0 && SteamManager.IsInitialized) {
            _usernameInput.SetInput(UsernameRules.Choose("", SteamFriends.GetPersonaName()));
        }

        username = _usernameInput.GetInput();
        if (username.Length == 0) {
            ShowFeedback(Color.red, "连接失败：\n请输入用户名（可用中文、字母和数字）");
            return false;
        }

        if (username.Length > ServerManager.MaxUsernameLength) {
            ShowFeedback(Color.red, $"连接失败：\n用户名不能超过 {ServerManager.MaxUsernameLength} 个字符");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Attempts to parse a port number string into a valid integer port.
    /// </summary>
    /// <param name="portString">The string to parse.</param>
    /// <param name="port">Output parameter containing the parsed port number.</param>
    /// <returns>True if parsing succeeded and port is valid (non-zero), false otherwise.</returns>
    private static bool TryParsePort(string portString, out int port) {
        return int.TryParse(portString, out port) && port != 0;
    }

    /// <summary>
    /// Saves connection settings (address if non-null, port, username) to persistent storage.
    /// </summary>
    private void SaveConnectionSettings(string? address, int port, string username) {
        if (address != null) {
            _modSettings.ConnectAddress = address;
        }

        _modSettings.ConnectPort = port;
        _modSettings.Username = username;
        _modSettings.Save();
    }

    /// <summary>
    /// Displays a feedback message to the user with the specified color.
    /// Automatically hides the message after a delay.
    /// </summary>
    /// <param name="color">The color of the feedback text.</param>
    /// <param name="message">The message to display.</param>
    private void ShowFeedback(Color color, string message) {
        FeedbackShown?.Invoke(message);
        _isMatchmakingFeedbackActive = false;
        _feedbackHideCoroutine = ConnectInterfaceHelpers.SetFeedbackText(
            _feedbackText,
            color,
            message,
            _feedbackHideCoroutine
        );
    }

    /// <summary>
    /// Activates the persistent matchmaking version block UI.
    /// </summary>
    private void ActivateMatchmakingVersionBlock() {
        _isCheckingMatchmakingVersion = false;
        _isMatchmakingReady = false;
        _isMatchmakingVersionBlocked = true;
        _lobbyBrowserPanel.Hide();
        _lobbyConfigPanel.Hide();
        SwitchTab(Tab.Matchmaking);
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Starts an immediate matchmaking compatibility probe so the UI can block before showing actions.
    /// </summary>
    private void BeginMatchmakingVersionCheck() {
        if (_isCheckingMatchmakingVersion || _isMatchmakingVersionBlocked) {
            return;
        }

        _isMatchmakingReady = false;
        _isCheckingMatchmakingVersion = true;
        SwitchTab(_activeTab);
        StateChanged?.Invoke();
        MonoBehaviourUtil.Instance.StartCoroutine(CheckMatchmakingVersionCoroutine());
    }

    /// <summary>
    /// Contacts MMS first and only enables matchmaking when the server is both reachable and compatible.
    /// </summary>
    private IEnumerator CheckMatchmakingVersionCoroutine() {
        var task = MmsClient.ProbeMatchmakingCompatibilityAsync();
        yield return new WaitUntil(() => task.IsCompleted);

        if (MmsClient.LastMatchmakingError == MatchmakingError.UpdateRequired) {
            ActivateMatchmakingVersionBlock();
            yield break;
        }

        _isCheckingMatchmakingVersion = false;
        _isMatchmakingReady = task.Result == true;
        SwitchTab(_activeTab);
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Keeps matchmaking status messages aligned with the standard bottom feedback area.
    /// </summary>
    private void RefreshMatchmakingStatusFeedback() {
        if (_activeTab != Tab.Matchmaking) {
            if (_isMatchmakingFeedbackActive) {
                _feedbackText.SetActive(false);
                _isMatchmakingFeedbackActive = false;
            }

            return;
        }

        if (_isCheckingMatchmakingVersion) {
            SetMatchmakingStatusFeedback(MatchmakingCheckingText, Color.yellow);
            return;
        }

        if (_isMatchmakingVersionBlocked) {
            SetMatchmakingStatusFeedback(MatchmakingUpdateRequiredText, Color.red);
            return;
        }

        if (!_isMatchmakingReady) {
            SetMatchmakingStatusFeedback(MatchmakingUnavailableText, Color.red);
            return;
        }

        if (_isMatchmakingFeedbackActive) {
            _feedbackText.SetActive(false);
            _isMatchmakingFeedbackActive = false;
        }
    }

    /// <summary>
    /// Displays matchmaking-owned status feedback without clobbering feedback from other tabs.
    /// </summary>
    private void SetMatchmakingStatusFeedback(string message, Color color) {
        if (_feedbackHideCoroutine != null) {
            MonoBehaviourUtil.Instance.StopCoroutine(_feedbackHideCoroutine);
            _feedbackHideCoroutine = null;
        }

        _isMatchmakingFeedbackActive = true;
        FeedbackShown?.Invoke(message);
        _feedbackText.SetText(message);
        _feedbackText.SetColor(color);
        _feedbackText.SetActive(true);
    }

    /// <summary>
    /// Resets the connection buttons to their default state after a connection attempt.
    /// </summary>
    private void ResetConnectionButtons() {
        _isLobbyJoinInProgress = false;
        _isDirectConnecting = false;
        StateChanged?.Invoke();
        ConnectInterfaceHelpers.ResetConnectButtons(_directConnectButton, _lobbyConnectButton);
    }

    /// <summary>
    /// Marks the matchmaking lobby join path as busy and disables duplicate join presses.
    /// </summary>
    private void SetLobbyJoinInProgress() {
        _isLobbyJoinInProgress = true;
        StateChanged?.Invoke();
        _lobbyConnectButton.SetText(ConnectingText);
        _lobbyConnectButton.SetInteractable(false);
    }

    /// <summary>
    /// Converts a connection failure result into a user-friendly error message.
    /// </summary>
    /// <param name="result">The connection failure details.</param>
    /// <returns>A formatted error message string.</returns>
    private static string GetFailureMessage(ConnectionFailedResult result) {
        return result.Reason switch {
            ConnectionFailedReason.InvalidAddons => InvalidAddonsMessage((ConnectionInvalidAddonsResult) result),
            ConnectionFailedReason.SocketException or
                ConnectionFailedReason.IOException => ErrorInternal,
            ConnectionFailedReason.TimedOut => ErrorTimeout,
            ConnectionFailedReason.Other =>
                $"连接失败：\n{((ConnectionFailedMessageResult) result).Message}",
            _ => ErrorUnknown
        };
    }

    /// <summary>
    /// (coop) What to update when the host's networked addons differ: its game version (BossRule's "Silksong" addon: two
    /// games on different updates) or its Silkbound version (BossRule's own), both of which every player must share.
    /// </summary>
    private static string InvalidAddonsMessage(ConnectionInvalidAddonsResult result) {
        string? Host(string name) => result.AddonData.Find(a => a.Identifier == name)?.Version;
        var game = Host("Silksong");
        if (game != null && game != GameVersion.Key) {
            return GameVersion.Release(game) != GameVersion.Release(GameVersion.Key)
                ? $"连接失败：《丝之歌》版本不一致（房主 {GameVersion.Release(game)}，你 {Application.version}）。请更新游戏。"
                : $"连接失败：《丝之歌》补丁不一致（房主 {GameVersion.Release(game)}，你 {Application.version}）。";
        }

        var mod = Host("BossRule");
        var own = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("bossrule", out var plugin)
            ? plugin.Metadata.Version.ToString()
            : null;
        if (mod != null && mod != own) {
            return $"连接失败：Silkbound 版本不一致（房主 {mod}，你 {own ?? "未安装"}）。";
        }

        if (Host(PartyEdition.Key) != PartyEdition.Revision)
            return "连接失败：请和房主一起安装相同的简中增强版，确保小怪同步。";

        return ErrorInvalidAddons;
    }

    /// <summary>
    /// Creates and configures a UDP socket for hole-punching.
    /// </summary>
    private static Socket CreateHolePunchSocket(string? bindIpAddress) {
        var socket = new Socket(
            AddressFamily.InterNetwork,
            SocketType.Dgram,
            ProtocolType.Udp
        );

        var bindAddress = NetworkingUtil.ResolveBindAddress(bindIpAddress);

        try {
            socket.Bind(new IPEndPoint(bindAddress, 26960));
        } catch (SocketException) {
            socket.Bind(new IPEndPoint(bindAddress, 0));
        }

        return socket;
    }

    /// <summary>
    /// Gets the local port from a bound socket.
    /// </summary>
    private static int GetSocketPort(Socket socket) {
        return ((IPEndPoint) socket.LocalEndPoint!).Port;
    }

    /// <summary>
    /// Handles connection to a matchmaking lobby with LAN/public fallback.
    /// </summary>
    private void ConnectToMatchmakingLobby(
        string connectionData,
        string? lanConnectionData,
        bool preferLanFastPath,
        string username,
        Socket? holePunchSocket
    ) {
        var connectionInfo = DetermineConnectionInfo(connectionData, lanConnectionData, preferLanFastPath);

        if (connectionInfo == null) {
            ShowFeedback(Color.red, "连接信息无效");
            CleanupHolePunchSocket(holePunchSocket);
            return;
        }

        ShowFeedback(Color.green, connectionInfo.Value.FeedbackMessage);

        // Pass the pre-bound socket to the transport layer before connecting
        HolePunchEncryptedTransport.HolePunchSocket = holePunchSocket;

        ConnectButtonPressed?.Invoke(
            connectionInfo.Value.PrimaryIp,
            connectionInfo.Value.PrimaryPort,
            username,
            TransportType.HolePunch,
            connectionInfo.Value.FallbackAddress
        );
    }

    /// <summary>
    /// Determines the optimal connection strategy (LAN first, then public).
    /// </summary>
    private static ConnectionInfo? DetermineConnectionInfo(
        string publicConnectionData,
        string? lanConnectionData,
        bool preferLanFastPath
    ) {
        // Public connection is required in all cases
        if (!TryParseConnectionData(publicConnectionData, out var publicIp, out var publicPort))
            return null;

        // Prefer LAN if available, using public as the fallback relay
        if (!preferLanFastPath || string.IsNullOrEmpty(lanConnectionData) ||
            !TryParseConnectionData(lanConnectionData, out var lanIp, out var lanPort)) {
            return new ConnectionInfo(publicIp, publicPort, null, $"正在连接 {publicIp}:{publicPort}……");
        }

        // If the LAN endpoint resolves to one of this machine's own IPv4 addresses,
        // the client and host are running on the same device. In that case, prefer
        // loopback instead of connecting back through the LAN adapter, since some
        // network setups handle that path inconsistently.
        // The public endpoint is still kept as the fallback if the local attempt fails.
        return NetworkingUtil.IsLocalInterfaceIpv4(lanIp)
            ? new ConnectionInfo("127.0.0.1", lanPort, $"{publicIp}:{publicPort}", $"正在连接本机 127.0.0.1:{lanPort}……")
            : new ConnectionInfo(lanIp, lanPort, $"{publicIp}:{publicPort}", $"正在连接局域网主机 {lanIp}:{lanPort}……");
    }

    /// <summary>
    /// Parses connection data in format "IP:Port".
    /// </summary>
    private static bool TryParseConnectionData(string connectionData, out string ip, out int port) {
        ip = string.Empty;
        port = 0;

        var parts = connectionData.Split(':');
        if (parts.Length != 2)
            return false;

        ip = parts[0];
        return int.TryParse(parts[1], out port);
    }

    /// <summary>
    /// Safely disposes the hole-punch socket.
    /// </summary>
    private static void CleanupHolePunchSocket(Socket? socket) {
        if (socket == null) {
            return;
        }

        socket.Dispose();
        HolePunchEncryptedTransport.HolePunchSocket = null;
    }

    #endregion
}
