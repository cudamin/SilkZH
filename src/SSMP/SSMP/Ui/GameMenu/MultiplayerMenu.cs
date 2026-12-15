using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game;
using SSMP.Game.Server;
using SSMP.Game.Settings;
using SSMP.Networking.Matchmaking.Protocol;
using SSMP.Ui.Component;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Ui.GameMenu;

/// <summary>
/// (Silkbound) The multiplayer menu in the game's own style: Multiplayer, Host a Game, Join a Game, Public Games, Join
/// by IP and the Waiting Room, made of <see cref="GameScreen"/>s. It drives the same connection paths as SSMP's own
/// panel (<see cref="ConnectInterface"/>), which stays built as its store of values and as the fallback.
/// </summary>
internal sealed class MultiplayerMenu {
    private readonly ConnectInterface _connect;
    private readonly ModSettings _settings;
    private readonly Action _toTitle;

    private readonly GameScreen _main;
    private readonly GameScreen _host;
    private readonly GameScreen _join;
    private readonly GameScreen _public;
    private readonly GameScreen _byIp;
    private readonly GameScreen _room;
    private readonly GameScreen _view;
    private readonly GameScreen _rules;
    private readonly PartyOptions _options;
    private readonly List<GameScreen> _screens;

    private readonly GameObject _name;
    private readonly GameObject _hostConnection;
    private readonly GameObject _hostLobby;
    private readonly GameObject _hostPort;
    private readonly GameObject _hostButton;
    private readonly GameObject _joinCode;
    private readonly GameObject _joinButton;
    private readonly GameObject _joinBrowse;
    private readonly GameObject _byIpAddress;
    private readonly GameObject _byIpPort;
    private readonly GameObject _roomCode;
    private readonly GameObject _roomShow;
    private readonly GameObject _roomPlayers;
    private readonly GameObject _roomStatus;
    private readonly GameObject _roomStart;
    private readonly GameObject _roomLeave;
    private readonly List<GameObject> _lobbyRows = [];

    private readonly HostVia[] _connections;
    private HostVia _via;
    private int _lobby;

    /// <summary>The screen to come back to (not the waiting room, which shows whenever it is up).</summary>
    private GameScreen? _last;

    /// <summary>Whether the waiting room was the host's (where Leave goes back to).</summary>
    private bool _roomWasHost;

    /// <summary>This player pressed Leave (the waiting room closing then says nothing).</summary>
    private bool _leaving;

    /// <summary>The message line shows the matchmaking status (cleared when the status goes).</summary>
    private bool _statusShown;

    /// <summary>The screen shown, or being shown.</summary>
    public GameScreen? Current { get; private set; }

    public bool Shown => Current is { Shown: true };

    /// <summary>False once the game destroyed the screens' objects: the menu is made again.</summary>
    public bool Alive => _screens.All(s => s.Alive);

    /// <summary>The menu, or null (with a log line) when a game piece it is made of is missing.</summary>
    public static MultiplayerMenu? Create(ConnectInterface connect, ModSettings settings, Action toTitle) {
        var screens = new[] { "Multiplayer", "Host a Game", "Join a Game", "Public Games", "Join by IP", "Waiting Room", "Party View", "Room Rules" }
            .Select(GameScreen.Create).ToList();
        if (screens.Any(s => s == null)) {
            foreach (var screen in screens) screen?.Destroy();
            return null;
        }

        return new MultiplayerMenu(connect, settings, toTitle, screens!);
    }

    private MultiplayerMenu(ConnectInterface connect, ModSettings settings, Action toTitle, List<GameScreen> screens) {
        _connect = connect;
        _settings = settings;
        _toTitle = toTitle;
        _screens = screens;
        (_view, _rules) = (screens[6], screens[7]);
        (_main, _host, _join, _public, _byIp, _room) = (screens[0], screens[1], screens[2], screens[3], screens[4], screens[5]);
        var steam = SteamManager.IsInitialized;
        // the panel showed 26960 as its port box's placeholder; here it is the value, ready to use
        if (connect.Port.Length == 0) connect.Port = "26960";

        // Multiplayer
        _name = _main.AddText("Name", connect.Name, ServerManager.MaxUsernameLength, MenuChoices.NameChar, v => connect.Name = v);
        _main.AddNote("Dress");
        _main.AddButton("Host a Game", () => Go(_host));
        _main.AddButton("Join a Game", () => Go(_join));
        var viewButton = _main.AddButton("Party View", () => Go(_view));
        _main.SetBack(() => MonoBehaviourUtil.Instance.StartCoroutine(ToTitle()));

        // Host a Game
        _connections = MenuChoices.Connections(steam);
        _via = _connections[0];
        _hostConnection = _host.AddChoice("Connection", _connections.Select(MenuChoices.Name).ToArray(), 0, i => {
            _via = _connections[i];
            RefreshHost(resetLobby: true);
        });
        _hostLobby = _host.AddChoice("Lobby", LobbyNames(_via), MenuChoices.DefaultLobby(_via), i => _lobby = i);
        _lobby = MenuChoices.DefaultLobby(_via);
        _hostPort = _host.AddText("Port", connect.Port, 5, MenuChoices.PortChar, v => connect.Port = v);
        var rulesButton = _host.AddButton("Room Rules", () => Go(_rules));
        _options = new PartyOptions(settings, _view, _rules);
        _view.SetBack(() => MonoBehaviourUtil.Instance.StartCoroutine(GoRoutine(_main, viewButton)));
        _rules.SetBack(() => MonoBehaviourUtil.Instance.StartCoroutine(GoRoutine(_host, rulesButton)));
        _hostButton = _host.AddButton("Host", () => WithName(() => {
            var lobbies = MenuChoices.Lobbies(_via);
            connect.Host(_via, lobbies.Length > 0 ? lobbies[Mathf.Clamp(_lobby, 0, lobbies.Length - 1)] : LobbyVisibility.Private);
        }));
        _host.SetBack(() => Go(_main));

        // Join a Game
        _joinCode = _join.AddText("Invite code", "", 32, c => !char.IsWhiteSpace(c), v => connect.Code = v);
        _joinButton = _join.AddButton("Join", () => WithName(connect.JoinWithCode));
        _joinBrowse = _join.AddButton("Browse public games", () => Go(_public));
        var joinSteam = _join.AddButton("Join a Steam friend", connect.JoinSteamFriend);
        _join.SetVisible(joinSteam, steam);
        _join.AddButton("Join by IP", () => Go(_byIp));
        _join.SetBack(() => Go(_main));

        // Public Games
        _public.AddButton("Refresh", RefreshPublic);
        _public.SetBack(() => Go(_join));

        // Join by IP
        _byIpAddress = _byIp.AddText(
            "Address", connect.Address, 255, c => !char.IsWhiteSpace(c), v => connect.Address = v, hidden: true
        );
        _byIpPort = _byIp.AddText("Port", connect.Port, 5, MenuChoices.PortChar, v => connect.Port = v);
        _byIp.AddButton("Join", () => WithName(connect.JoinByIp));
        _byIp.SetBack(() => Go(_join));

        // Waiting Room
        _roomCode = _room.AddValue("Invite code", "", CopyCode);
        // (Silkbound) the code reads "Hidden" until shown (streams); the choice is remembered
        _roomShow = _room.AddChoice("Show code", ["关", "开"], settings.ShowInviteCode ? 1 : 0, i => {
            settings.ShowInviteCode = i == 1;
            settings.Save();
            RefreshRoom();
        });
        _roomPlayers = _room.AddPlayerList();
        _roomStatus = _room.AddNote(MenuChoices.StatusLine(true));
        _roomStart = _room.AddButton("Start", () => connect.WaitingRoom.PressStart());
        _roomLeave = _room.AddButton("Leave", () => {
            _leaving = true;
            connect.WaitingRoom.PressLeave();
        });
        // a stray Back must not end the lobby: it only selects Leave
        _room.SetBack(() => _room.Select(_roomLeave));
        _room.HideBackButton();

        RefreshHost(resetLobby: false);
        connect.FeedbackShown += OnFeedback;
        connect.StateChanged += OnStateChanged;
        connect.WaitingRoom.Changed += OnWaitingRoomChanged;
    }

    /// <summary>Shows the screen to return to: the waiting room while it is up, else the last one, else Multiplayer.</summary>
    public IEnumerator Open() {
        _connect.CheckMatchmaking();
        yield return GoRoutine(_connect.WaitingRoom.IsShown ? _room : _last ?? _main);
    }

    /// <summary>The waiting room (the connection logic shows it; this follows on the screens).</summary>
    public IEnumerator ShowWaitingRoom() => GoRoutine(_room);

    /// <summary>Back from the waiting room: Host a Game for a host, Join a Game for a friend.</summary>
    public IEnumerator LeaveWaitingRoom() => GoRoutine(_roomWasHost ? _host : _join);

    /// <summary>The screen shown faded out (going to the game's save slots).</summary>
    public IEnumerator Hide() {
        if (Current is { Shown: true }) yield return Current.Hide();
    }

    /// <summary>Hidden at once (entering the game).</summary>
    public void HideAll() {
        Current?.HideInstant();
    }

    /// <summary>Its screens removed and its handlers off the connection logic (a menu the game's scene change destroyed).</summary>
    public void Destroy() {
        _connect.FeedbackShown -= OnFeedback;
        _connect.StateChanged -= OnStateChanged;
        _connect.WaitingRoom.Changed -= OnWaitingRoomChanged;
        foreach (var screen in _screens) screen.Destroy();
    }

    private void Go(GameScreen target) => MonoBehaviourUtil.Instance.StartCoroutine(GoRoutine(target));

    private IEnumerator GoRoutine(GameScreen target, GameObject? select = null, string? message = null) {
        if (Current != null && Current != target && Current.Shown) yield return Current.Hide();
        Current = target;
        if (target != _room) _last = target;
        Refresh(target);
        if (!target.Shown) yield return target.Show();
        if (select) target.Select(select!);
        target.SetMessage(message ?? "");
        _statusShown = false;
        if (message == null) ShowStatus(target);
    }

    private IEnumerator ToTitle() {
        if (Current != null && Current.Shown) yield return Current.Hide();
        Current = null;
        _last = null;
        _toTitle();
    }

    /// <summary>
    /// Runs a host or join; with no name (and none from Steam) the message stays and the selection goes to the Name
    /// row on Multiplayer.
    /// </summary>
    private void WithName(Action action) {
        action();
        if (_connect.Name.Length > 0) return;
        MonoBehaviourUtil.Instance.StartCoroutine(GoRoutine(_main, _name, "请先输入用户名（可用中文、字母和数字）"));
    }

    /// <summary>A screen's values as the store holds them now (two screens share the port).</summary>
    private void Refresh(GameScreen target) {
        if (target == _rules) _options.Refresh();
        if (target == _main) _main.SetValue(_name, _connect.Name);
        if (target == _host) {
            _host.SetValue(_hostPort, _connect.Port);
            RefreshHost(resetLobby: false);
        }

        if (target == _join) RefreshJoin();
        if (target == _byIp) {
            _byIp.SetValue(_byIpAddress, _connect.Address);
            _byIp.SetValue(_byIpPort, _connect.Port);
        }

        if (target == _public) RefreshPublic();
        if (target == _room) RefreshRoom();
    }

    private void RefreshHost(bool resetLobby) {
        var lobbies = MenuChoices.Lobbies(_via);
        _host.SetVisible(_hostLobby, lobbies.Length > 0);
        if (resetLobby && lobbies.Length > 0) {
            _lobby = MenuChoices.DefaultLobby(_via);
            _host.SetChoices(_hostLobby, LobbyNames(_via), _lobby);
        }

        _host.SetVisible(_hostPort, _via == HostVia.Ip);
        _host.SetInteractable(_hostButton, _via != HostVia.InviteCode || _connect.MatchmakingUsable);
        if (Current == _host) ShowStatus(_host);
    }

    private void RefreshJoin() {
        _join.SetInteractable(_joinButton, _connect.MatchmakingUsable);
        _join.SetInteractable(_joinBrowse, _connect.MatchmakingUsable);
    }

    /// <summary>What a screen says about invite codes while they can't be used (checking, update required, offline).</summary>
    private string? StatusFor(GameScreen screen) {
        if (screen == _view) return "仅影响自己的画面。自动模式会在战斗时精简队伍信息。";
        if (screen == _rules) return _options.Summary();
        if (screen == _main) return SteamManager.IsInitialized
            ? "Steam 已连接。与其他平台的好友联机，请使用邀请码或 IP 直连。"
            : "与 Steam 好友跨平台联机，请使用邀请码或 IP 直连。";
        if (screen == _host && _via == HostVia.Steam) return "此房间仅限 Steam 玩家。跨平台请改用邀请码或 IP 直连。";
        return screen == _join || screen == _host && _via == HostVia.InviteCode ? _connect.MatchmakingStatus : null;
    }

    private void RefreshPublic() {
        foreach (var row in _lobbyRows) _public.Remove(row);
        _lobbyRows.Clear();
        _connect.FetchPublicLobbies(lobbies => {
            if (lobbies == null) return; // the fetch's own message says why
            foreach (var lobby in lobbies) {
                _lobbyRows.Add(_public.AddButton(MenuChoices.LobbyRow(lobby), () => WithName(() => _connect.JoinPublicLobby(lobby))));
            }

            if (lobbies.Count == 0 && Current == _public) _public.SetMessage("暂无公开房间");
        });
    }

    private void RefreshRoom() {
        var room = _connect.WaitingRoom;
        var code = MenuChoices.WaitingRoomCode(_connect.InviteCode, _connect.HostedVia, _connect.HostedPort, _settings.ShowInviteCode);
        _room.SetVisible(_roomCode, code != null);
        _room.SetVisible(_roomShow, !string.IsNullOrEmpty(_connect.InviteCode));
        if (code is { } c) {
            _room.SetLabel(_roomCode, c.Label);
            _room.SetValue(_roomCode, c.Value);
        }

        _room.SetPlayerList(_roomPlayers, room.Players);
        _room.SetLabel(
            _roomPlayers,
            room.IsHost
                ? $"Players ({room.Players.Count}/{SSMP.CoopLimit.Total})"
                : $"Players ({room.Players.Count})"
        );
        _room.SetLabel(_roomStatus, room.StatusLine);
        _room.SetVisible(_roomStart, room.IsHost);
    }

    private void OnWaitingRoomChanged() {
        var room = _connect.WaitingRoom;
        if (room.IsShown) {
            _roomWasHost = room.IsHost;
            if (Current == _room) RefreshRoom();
            else if (Shown) Go(_room);
        } else if (Current == _room && Shown) {
            // left by its Leave row, or the connection ended (the host left, a drop): then it says so
            var message = _leaving ? "" : "与房主的连接已断开";
            _leaving = false;
            MonoBehaviourUtil.Instance.StartCoroutine(GoRoutine(_roomWasHost ? _host : _join, message: message));
        }
    }

    private void OnFeedback(string text) {
        if (Current == null) return;
        // the matchmaking status only where invite codes are used, and gone when it is
        if (text == _connect.MatchmakingStatus) {
            ShowStatus(Current);
            return;
        }

        Current.SetMessage(text);
        _statusShown = false;
    }

    private void OnStateChanged() {
        RefreshHost(resetLobby: false);
        RefreshJoin();
        if (Current != null) ShowStatus(Current);
    }

    /// <summary>The matchmaking status on a screen that uses invite codes, or cleared when it was shown and is gone.</summary>
    private void ShowStatus(GameScreen screen) {
        if (StatusFor(screen) is { } status) {
            screen.SetMessage(status);
            _statusShown = true;
        } else if (_statusShown) {
            screen.SetMessage("");
            _statusShown = false;
        }
    }

    private void CopyCode() {
        // the real code, shown or not (an IP host's port, a Steam host's line as before)
        var code = MenuChoices.WaitingRoomCode(_connect.InviteCode, _connect.HostedVia, _connect.HostedPort, shown: true);
        if (code == null) return;
        GUIUtility.systemCopyBuffer = code.Value.Value;
        _room.SetMessage("已复制");
    }

    private static string[] LobbyNames(HostVia via) => MenuChoices.Lobbies(via).Select(MenuChoices.Name).ToArray();
}
