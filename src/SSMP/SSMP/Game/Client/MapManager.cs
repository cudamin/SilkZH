using System.Collections.Generic;
using GlobalEnums;
using GlobalSettings;
using SSMP.Api.Client;
using SSMP.Game.Client.Recovery;
using SSMP.Game.Settings;
using SSMP.Hooks;
using SSMP.Networking.Client;
using SSMP.Util;
using UnityEngine;
using Math_Vector2 = SSMP.Math.Vector2;
using Vector2 = UnityEngine.Vector2;

namespace SSMP.Game.Client;

/// <summary>
/// A class that manages player locations on the in-game map.
/// </summary>
internal class MapManager : IMapManager {
    /// <summary>
    /// The net client instance.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The current server settings.
    /// </summary>
    private readonly ServerSettings _serverSettings;

    /// <summary>
    /// Dictionary containing map icon objects per player ID.
    /// </summary>
    private readonly Dictionary<ushort, PlayerMapEntry> _mapEntries;

    /// <summary>
    /// The last sent map position.
    /// </summary>
    private Vector2 _lastPosition;

    /// <summary>
    /// The value of the last sent whether the map icon was active. If true, we have sent to the server
    /// that we have a map icon active. Otherwise, we have sent to the server that we don't have a map
    /// icon active.
    /// </summary>
    private bool _lastSentMapIcon;

    /// <summary>
    /// The native map which opened, shared by the quick and world views.
    /// </summary>
    private GameMap? _openMap;
    private readonly List<MapIconRule.LabelBox> _mapLayout = new(9);

    private readonly Dictionary<ushort, ClientPlayerData> _players;
    private readonly PartyGuide _guide = new();
    private readonly MapReplay _replay = new();
    private float _repeatPositionAt = float.PositiveInfinity;
    private float _nextBroadcast;
    private float _nextMapDraw;
    private bool IconsAllowed => _serverSettings.AlwaysShowMapIcons || _serverSettings.OnlyBroadcastMapIconWithCompass;

    public MapManager(NetClient netClient, ServerSettings serverSettings, Dictionary<ushort, ClientPlayerData> players) {
        _netClient = netClient;
        _serverSettings = serverSettings;
        _players = players;

        _mapEntries = new Dictionary<ushort, PlayerMapEntry>();
    }

    /// <summary>
    /// Initialize the map manager.
    /// </summary>
    public void Initialize() {
        // Register the disconnect event so we can remove map icons
        _netClient.DisconnectEvent += OnDisconnect;
    }

    /// <summary>
    /// Register the hooks needed for map related operations.
    /// </summary>
    public void RegisterHooks() {
        // Register a hero controller update callback, so we can update the map icon position
        EventHooks.HeroControllerUpdate += HeroControllerOnUpdate;

        // Register when the player closes their map, so we can hide the icons
        EventHooks.GameMapCloseQuickMap += OnCloseQuickMap;

        // Register when the player opens their map, which is when the compass position is calculated
        EventHooks.GameMapPositionCompassAndCorpse += OnPositionCompass;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += OnLateUpdate;
    }

    /// <summary>
    /// Deregister the hooks needed for map related operations.
    /// </summary>
    public void DeregisterHooks() {
        EventHooks.HeroControllerUpdate -= HeroControllerOnUpdate;

        EventHooks.GameMapCloseQuickMap -= OnCloseQuickMap;

        EventHooks.GameMapPositionCompassAndCorpse -= OnPositionCompass;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= OnLateUpdate;
        OnDisconnect();
    }

    // ServerInfo contains names but no snapshot of map icons. Re-announce to a new peer
    // after their connection has settled, including when we are standing still.
    public void OnPeerJoined(ushort id) => _replay.Joined(id, Time.unscaledTime);

    public void OnSceneChanged() {
        _guide.Hide();
        HideMapIcons();
        _nextBroadcast = _nextMapDraw = 0f;
        _repeatPositionAt = 0f;
    }

    private void OnLateUpdate() {
        var gm = global::GameManager.instance;
        var hero = HeroController.instance;
        if (!_netClient.IsConnected || !gm || gm.IsInSceneTransition || !hero || !hero.gameObject.activeInHierarchy) {
            _guide.Hide();
            return;
        }
        if (_openMap && _openMap!.gameObject.activeInHierarchy && Time.unscaledTime >= _nextMapDraw) {
            _nextMapDraw = Time.unscaledTime + .1f;
            UpdateMapIconsActive();
        }
        if (gm.GameState != GameState.PLAYING || gm.isPaused || hero.cState.dead || hero.cState.transitioning ||
            hero.cState.hazardRespawning || hero.controlReqlinquished) {
            _guide.Hide();
            return;
        }
        _guide.Update(hero, _serverSettings.DisplayNames);
    }

    /// <summary>
    /// Callback method for the HeroController#Update method.
    /// </summary>
    private void HeroControllerOnUpdate(HeroController heroController) {
        // If we are not connect, we don't have to send anything
        if (!_netClient.IsConnected || heroController != HeroController.instance || Time.unscaledTime < _nextBroadcast ||
            !global::GameManager.instance || global::GameManager.instance.IsInSceneTransition) {
            return;
        }
        // Map projection walks scene names. Send at most five positions per second.
        var now = Time.unscaledTime;
        _nextBroadcast = now + .2f;
    
        // Whether we have a map icon active: a map position, and the settings let it show (OnlyBroadcastMapIconWithCompass:
        // only with the compass tool equipped). Avoid walking the map's scene names when the icon cannot show.
        var mayShow = MapIconRule.MayShow(_serverSettings.AlwaysShowMapIcons,
            _serverSettings.OnlyBroadcastMapIconWithCompass,
            static () => Gameplay.CompassTool && Gameplay.CompassTool.IsEquipped);
        var newPosition = Vector2.zero;
        var hasMapIcon = LooksUpShownIconsOnly()
            ? mayShow && TryGetMapPosition(out newPosition)
            : TryGetMapPosition(out newPosition) && mayShow;
    
        var announce = hasMapIcon && (_replay.Due(now) || !_lastSentMapIcon);
        if (hasMapIcon != _lastSentMapIcon || announce) {
            _lastSentMapIcon = hasMapIcon;
    
            _netClient.UpdateManager.UpdatePlayerMapIcon(hasMapIcon);
    
            // If we don't have a map icon anymore, we reset the last position so that
            // if we have an icon again, we will immediately also send a map position update
            if (!hasMapIcon) {
                _lastPosition = Vector2.zero;
            }
        }
    
        if (!hasMapIcon) {
            return;
        }
    
        // The final position is unreliable even though visibility is reliable.
        var changed = newPosition != _lastPosition;
        if (announce || changed || now >= _repeatPositionAt) {
            var vec2 = new Math_Vector2(newPosition.x, newPosition.y);

            _netClient.UpdateManager.UpdatePlayerMapPosition(vec2);
            _repeatPositionAt = changed || announce ? now + .5f : float.PositiveInfinity;
    
            // Update the last position, since it changed
            _lastPosition = newPosition;
        }
    }

    /// <summary>(coop) Whether the map position is looked up only when this player's icon may show (optimization, mini
    /// PC job 28). Not inlined: the twin skips it, and every frame looks it up again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool LooksUpShownIconsOnly() => true;

    /// <summary>
    /// Try to get the current map position of the local player.
    /// </summary>
    /// <param name="mapPosition">A Vector2 representing the map position or the zero vector if the map position could
    /// not be found.</param>
    /// <returns>True if the map position could be found; false otherwise.</returns>
    private bool TryGetMapPosition(out Vector2 mapPosition) {
        // Set the default value for the map position
        mapPosition = Vector2.zero;

        var hc = HeroController.instance;
        if (hc == null) {
            return false;
        }

        var gm = global::GameManager.instance;
        if (gm == null) {
            return false;
        }

        var gameMap = GetGameMap();
        if (gameMap == null) {
            return false;
        }

        string sceneName;
        MapZone mapZone;
        if (!string.IsNullOrEmpty(gameMap.overriddenSceneName)) {
            sceneName = gameMap.overriddenSceneName;
            mapZone = gameMap.overriddenSceneRegion;
        } else if (MazeController.NewestInstance && !MazeController.NewestInstance.IsCapScene) {
            sceneName = "DustMazeCompassMarker";
            mapZone = gameMap.currentSceneMapZone;
        } else {
            sceneName = gm.sceneName;
            mapZone = gameMap.currentSceneMapZone;
        }

        // Mirror the native compass mapping for scenes that share another room's map.
        var mappedName = gameMap.gm ? gameMap.GetSceneName(sceneName) : sceneName;
        if (mappedName != sceneName) {
            sceneName = mappedName;
            mapZone = gameMap.GetMapZoneFromSceneName(mappedName);
        }
        gameMap.GetSceneInfo(
            sceneName, 
            mapZone, 
            out var currentScene, 
            out var currentSceneObj, 
            out var currentScenePos
        );

        var heroPos = (Vector2)hc.transform.position;
        mapPosition = gameMap.GetMapPosition(
            heroPos, 
            currentScene, 
            currentSceneObj, 
            currentScenePos,
            gameMap.currentSceneSize
        );
        return MapIconRule.ValidPosition(mapPosition.x, mapPosition.y);
    }

    /// <summary>
    /// Update whether the given player has an active map icon.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="hasMapIcon">Whether the player has an active map icon.</param>
    public void UpdatePlayerHasIcon(ushort id, bool hasMapIcon) {
        if (hasMapIcon) _replay.Ready(id, Time.unscaledTime);
        // If there does not exist an entry for this ID yet, we create it
        if (!_mapEntries.TryGetValue(id, out var mapEntry)) {
            _mapEntries[id] = mapEntry = new PlayerMapEntry();
        }

        mapEntry.HasMapIcon = hasMapIcon;
        if (!hasMapIcon) {
            mapEntry.HasPosition = false;
            mapEntry.Hide();
        }
    }

    /// <summary>
    /// Update the map icon of a given player with the given position.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="position">The new position on the map.</param>
    public void UpdatePlayerIcon(ushort id, Math_Vector2 position) {
        // If there does not exist an entry for this id yet, we create it
        if (!_mapEntries.TryGetValue(id, out var mapEntry)) {
            _mapEntries[id] = mapEntry = new PlayerMapEntry();
        }

        // Always store the position in case we later get an active map icon without position
        mapEntry.HasPosition = MapIconRule.ValidPosition(position.X, position.Y);
        if (mapEntry.HasPosition) mapEntry.Position = position;
        else mapEntry.Hide();
    }

    private void OnCloseQuickMap(GameMap gameMap) {
        if (_openMap == gameMap) HideMapIcons();
    }

    private void HideMapIcons() {
        _openMap = null;
        foreach (var entry in _mapEntries.Values) entry.Hide();
    }

    private void OnPositionCompass(GameMap gameMap) {
        _openMap = gameMap;
        UpdateMapIconsActive();
    }

    private void UpdateMapIconsActive() {
        if (!_openMap || !_openMap!.compassIcon || !IconsAllowed) {
            foreach (var entry in _mapEntries.Values) entry.Hide();
            return;
        }
        DrawMapIcons(_openMap.transform, _openMap.compassIcon);
    }

    private void DrawMapIcons(Transform mapRoot, GameObject compassIcon) {
        _mapLayout.Clear();
        if (compassIcon.activeSelf) {
            PeerMapIcon.ReserveHead(compassIcon.GetComponentInChildren<Renderer>(true), _mapLayout);
        }
        foreach (var player in _players.Values) {
            if (!_mapEntries.TryGetValue(player.Id, out var entry)) continue;
            if (!entry.HasMapIcon || !TryGetPeerPosition(player, entry, out var position)) {
                entry.Hide();
                continue;
            }
            if (entry.Icon == null || !entry.Icon.Root || entry.Icon.Root.transform.parent != mapRoot) {
                entry.Icon?.Destroy();
                entry.Icon = new PeerMapIcon(mapRoot, compassIcon, player);
            }
            entry.Icon.Show(position, _mapLayout);
        }
        // Reserve all heads, including the native local compass, before fitting any caption.
        foreach (var entry in _mapEntries.Values) {
            var icon = entry.Icon;
            if (icon != null && icon.Root && icon.Root.activeSelf) icon.PlaceName(_mapLayout);
        }
    }

    private bool TryGetPeerPosition(ClientPlayerData player, PlayerMapEntry entry, out Vector2 position) {
        // The sender grants visibility first, including when the host requires an equipped compass.
        if (_openMap && player.IsInLocalScene && player.PlayerContainer && player.PlayerContainer!.activeInHierarchy) {
            // Both open paths have resolved the current room already. Use the same projection as the local compass.
            var map = _openMap!;
            position = map.GetMapPosition(player.PlayerContainer.transform.position, map.currentScene,
                map.currentSceneObj, map.currentScenePos, map.currentSceneSize);
            return MapIconRule.ValidPosition(position.x, position.y);
        }
        position = new Vector2(entry.Position.X, entry.Position.Y);
        return entry.HasPosition;
    }

    public void RemoveEntryForPlayer(ushort id) {
        _replay.Left(id);
        if (_mapEntries.Remove(id, out var entry)) entry.Icon?.Destroy();
    }

    public void RemoveAllIcons() {
        foreach (var entry in _mapEntries.Values) {
            entry.Icon?.Destroy();
            entry.Icon = null;
        }
        _mapLayout.Clear();
    }

    /// <summary>
    /// Callback method for when the local user disconnects.
    /// </summary>
    private void OnDisconnect() {
        _guide.Clear();
        RemoveAllIcons();

        _mapEntries.Clear();

        // Reset variables to their initial values
        _lastPosition = Vector3.zero;
        _lastSentMapIcon = false;
        _openMap = null;
        _nextMapDraw = _nextBroadcast = 0f;
        _repeatPositionAt = float.PositiveInfinity;
        _replay.Reset();
    }

    /// <summary>
    /// Get a valid instance of the GameMap class.
    /// </summary>
    /// <returns>An instance of GameMap.</returns>
    private GameMap? GetGameMap() {
        var gameManager = global::GameManager.instance;
        if (gameManager == null) {
            return null;
        }

        var gameMap = gameManager.gameMap;
        if (gameMap == null) {
            return null;
        }

        return gameMap;
    }

    /// <inheritdoc />
    public bool TryGetEntry(ushort id, out IPlayerMapEntry? playerMapEntry) {
        var found = _mapEntries.TryGetValue(id, out var entry);
        playerMapEntry = entry;

        return found;
    }

    /// <summary>
    /// An entry for an icon of a player.
    /// </summary>
    private class PlayerMapEntry : IPlayerMapEntry {
        /// <inheritdoc />
        public bool HasMapIcon { get; set; }

        public bool HasPosition { get; set; }

        /// <inheritdoc />
        public Math_Vector2 Position { get; set; } = Math_Vector2.Zero;

        public PeerMapIcon? Icon { get; set; }

        internal void Hide() {
            if (Icon != null && Icon.Root) Icon.Root.SetActive(false);
        }
    }
}
