using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SSMP.Ui.Component;

/// <summary>
/// (coop) The waiting room on the multiplayer menu: the connected players, a line saying who starts, Start (the host
/// only) and Leave. The host waits here after picking a save; a player who connects before the start waits here too.
/// Built like <see cref="LobbyConfigPanel"/>.
/// </summary>
internal class WaitingRoomPanel : IComponent {
    /// <summary>The root GameObject for this panel.</summary>
    private GameObject GameObject { get; }

    /// <summary>Only the host knows the capacity. The handshake carries the roster, not the host's build.</summary>
    private readonly Text _headerText;

    /// <summary>The players' names, one per line.</summary>
    private readonly Text _playersText;

    /// <summary>The line saying who starts.</summary>
    private readonly Text _lineText;

    /// <summary>The Start button (shown to the host only).</summary>
    private readonly GameObject _startButton;

    /// <summary>The names shown.</summary>
    private readonly List<string> _players = [];

    /// <summary>Callback invoked when Start is pressed.</summary>
    private Action? _onStart;

    /// <summary>Callback invoked when Leave is pressed.</summary>
    private Action? _onLeave;

    /// <summary>Tracks the panel's own active state.</summary>
    private bool _activeSelf;

    /// <summary>Parent component group for visibility management.</summary>
    private readonly ComponentGroup _componentGroup;

    private const float HeaderHeight = 35f;
    private const float PlayersHeight = 110f;
    private const float LineHeight = 30f;
    private const float RowSpacing = 12f;
    private const float ButtonHeight = 45f;
    private const float Padding = 15f;

    /// <summary>Creates the waiting room panel, hidden.</summary>
    /// <param name="parent">Parent component group</param>
    /// <param name="position">Center position</param>
    /// <param name="size">Panel size</param>
    public WaitingRoomPanel(ComponentGroup parent, Vector2 position, Vector2 size) {
        GameObject = new GameObject("WaitingRoomPanel");
        var rect = GameObject.AddComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(position.x / 1920f, position.y / 1080f);
        rect.sizeDelta = size;
        rect.pivot = new Vector2(0.5f, 1f);

        var currentY = 0f;

        var header = LobbyConfigPanel.CreateText(
            "等候室", new Vector2(0f, currentY), size.x, HeaderHeight, 18, new Color(1f, 0.85f, 0.6f, 1f)
        );
        header.transform.SetParent(GameObject.transform, false);
        _headerText = header.GetComponent<Text>();
        currentY -= HeaderHeight + RowSpacing;

        var players = LobbyConfigPanel.CreateText(
            "", new Vector2(0f, currentY), size.x - Padding * 2, PlayersHeight, 16, Color.white, TextAnchor.UpperCenter
        );
        players.name = "WaitingRoomPlayers";
        players.transform.SetParent(GameObject.transform, false);
        _playersText = players.GetComponent<Text>();
        currentY -= PlayersHeight + RowSpacing;

        var line = LobbyConfigPanel.CreateText(
            "", new Vector2(0f, currentY), size.x, LineHeight, 14, new Color(0.8f, 0.8f, 0.8f, 1f)
        );
        line.transform.SetParent(GameObject.transform, false);
        _lineText = line.GetComponent<Text>();
        currentY -= LineHeight + RowSpacing;

        var buttonWidth = (size.x - Padding * 3) / 2f;

        var leaveButton = LobbyConfigPanel.CreateButton(
            "离开",
            new Vector2(-buttonWidth / 2f - Padding / 2f, currentY - ButtonHeight / 2f),
            new Vector2(buttonWidth, ButtonHeight),
            () => _onLeave?.Invoke(),
            new Color(0.4f, 0.4f, 0.4f, 1f)
        );
        leaveButton.name = "WaitingRoomLeave";
        leaveButton.transform.SetParent(GameObject.transform, false);

        _startButton = LobbyConfigPanel.CreateButton(
            "开始",
            new Vector2(buttonWidth / 2f + Padding / 2f, currentY - ButtonHeight / 2f),
            new Vector2(buttonWidth, ButtonHeight),
            () => _onStart?.Invoke(),
            new Color(0.2f, 0.6f, 0.3f, 1f)
        );
        _startButton.name = "WaitingRoomStart";
        _startButton.transform.SetParent(GameObject.transform, false);

        _componentGroup = parent;
        _activeSelf = false;
        parent.AddComponent(this);
        GameObject.transform.SetParent(UiManager.UiGameObject!.transform, false);
        Object.DontDestroyOnLoad(GameObject);
        GameObject.SetActive(false);
    }

    #region Public API

    /// <summary>Whether the panel is shown.</summary>
    public bool IsShown => _activeSelf;

    /// <summary>The names shown, in order.</summary>
    public IReadOnlyList<string> Players => _players;

    /// <summary>(Silkbound) Whether it was shown for the host (Start and the host's line).</summary>
    public bool IsHost { get; private set; }

    private byte _outfit;
    public string StatusLine => GameMenu.MenuChoices.StatusLine(IsHost, _outfit);

    /// <summary>(Silkbound) Raised when it is shown or hidden and when its names change: the game-style menu redraws.</summary>
    public event Action? Changed;

    /// <summary>Sets the callback invoked when Start is pressed.</summary>
    public void SetOnStart(Action callback) => _onStart = callback;

    /// <summary>Sets the callback invoked when Leave is pressed.</summary>
    public void SetOnLeave(Action callback) => _onLeave = callback;

    /// <summary>(Silkbound) Start as its button presses it (the game-style menu's Start row).</summary>
    public void PressStart() => _onStart?.Invoke();

    /// <summary>(Silkbound) Leave as its button presses it (the game-style menu's Leave row).</summary>
    public void PressLeave() => _onLeave?.Invoke();

    /// <summary>Shows the panel: Start and the host's line for the host, the waiting line for the others.</summary>
    public void Show(bool isHost) {
        _startButton.SetActive(isHost);
        IsHost = isHost;
        _lineText.text = StatusLine;
        _activeSelf = true;
        // (Silkbound) drawn only while the panel it sits on is (the game-style menu shows its own waiting room)
        GameObject.SetActive(_componentGroup.IsActive());
        RefreshHeader();
        Changed?.Invoke();
    }

    /// <summary>Hides the panel.</summary>
    public void Hide() {
        GameObject.SetActive(false);
        _activeSelf = false;
        _outfit = 0;
        Changed?.Invoke();
    }

    /// <summary>Shows these names, one per line.</summary>
    public void SetRoster(IReadOnlyList<string> names, byte outfit) {
        _outfit = outfit;
        _lineText.text = StatusLine;
        SetPlayers(names);
    }

    public void SetPlayers(IReadOnlyList<string> names) {
        _players.Clear();
        _players.AddRange(names);
        _playersText.text = string.Join("\n", _players);
        RefreshHeader();
        Changed?.Invoke();
    }

    private void RefreshHeader() => _headerText.text = IsHost
        ? $"等候室（{_players.Count}/{CoopLimit.Total} 人）"
        : $"等候室（{_players.Count} 人）";

    #endregion

    #region IComponent

    public void SetGroupActive(bool groupActive) {
        if (GameObject == null) return;
        GameObject.SetActive(_activeSelf && groupActive);
    }

    public void SetActive(bool active) {
        _activeSelf = active;
        GameObject.SetActive(_activeSelf && _componentGroup.IsActive());
    }

    public Vector2 GetPosition() {
        var position = GameObject.GetComponent<RectTransform>().anchorMin;
        return new Vector2(position.x * 1920f, position.y * 1080f);
    }

    public void SetPosition(Vector2 position) {
        var rect = GameObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(position.x / 1920f, position.y / 1080f);
    }

    public Vector2 GetSize() => GameObject.GetComponent<RectTransform>().sizeDelta;

    #endregion
}
