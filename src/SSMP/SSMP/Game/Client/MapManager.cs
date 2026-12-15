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
    /// Whether we should display the map icons. True if the map is opened, false otherwise.
    /// </summary>
    private bool _displayingIcons;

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
        _displayingIcons = false;
        UpdateMapIconsActive();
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
        if (_displayingIcons && gm.gameMap && gm.gameMap.gameObject.activeInHierarchy && Time.unscaledTime >= _nextMapDraw) {
            _nextMapDraw = Time.unscaledTime + .1f;
            UpdateMapIconsActive();
        }
        if (gm.GameState != GameState.PLAYING || gm.isPaused || hero.cState.dead || hero.cState.transitioning ||
            hero.cState.hazardRespawning || hero.controlReqlinquished) {
            _guide.Hide();
            return;
        }
        _guide.Update(hero, _serverSettings.DisplayNames, IconsAllowed, _players);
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
        // Map projection walks scene names. Use 5 Hz while exploring, leaving the
        // same-scene hero and radar independent of this cross-room stream.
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
    /// <param name="target">Optional same-scene teammate, otherwise the local hero.</param>
    /// <returns>True if the map position could be found; false otherwise.</returns>
    private bool TryGetMapPosition(out Vector2 mapPosition, Transform? target = null) {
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

        gameMap.GetSceneInfo(
            sceneName, 
            mapZone, 
            out var currentScene, 
            out var currentSceneObj, 
            out var currentScenePos
        );

        var heroPos = (Vector2) (target != null ? target : hc.transform).position;
        mapPosition = gameMap.GetMapPosition(
            heroPos, 
            currentScene, 
            currentSceneObj, 
            currentScenePos,
            gameMap.currentSceneSize
        );
        return float.IsFinite(mapPosition.x) && float.IsFinite(mapPosition.y);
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
            if (mapEntry.GameObject) mapEntry.GameObject.SetActive(false);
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
        mapEntry.HasPosition = float.IsFinite(position.X) && float.IsFinite(position.Y);
        if (mapEntry.HasPosition) mapEntry.Position = position;
    }

    /// <summary>
    /// Callback method on the GameMap#CloseQuickMap method.
    /// </summary>
    /// <param name="gameMap">The GameMap instance.</param>
    private void OnCloseQuickMap(GameMap gameMap) {
    
        // We have closed the map, so we can disable the icons
        _displayingIcons = false;
        UpdateMapIconsActive();
    }

    /// <summary>
    /// Callback method on the GameMap#PositionCompass method.
    /// </summary>
    /// <param name="gameMap">The GameMap instance.</param>
    private void OnPositionCompass(GameMap gameMap) {
        // Otherwise, we have opened the map
        _displayingIcons = true;
        UpdateMapIconsActive();
    }

    /// <summary>
    /// Update all existing map icons based on whether they should be active according to server settings.
    /// </summary>
    private void UpdateMapIconsActive() {
        var map = GetGameMap();
        if (!_displayingIcons || !IconsAllowed || map == null) {
            foreach (var entry in _mapEntries.Values) {
                if (entry.GameObject) entry.GameObject.SetActive(false);
            }
            return;
        }
        _guide.BeginMapLayout();
        foreach (var player in _players.Values) {
            if (!_mapEntries.TryGetValue(player.Id, out var entry)) {
                if (!player.IsInLocalScene) continue;
                _mapEntries[player.Id] = entry = new PlayerMapEntry();
            }
            Vector2 position;
            if (entry.HasMapIcon && entry.HasPosition) {
                position = new Vector2(entry.Position.X, entry.Position.Y);
            } else if (!player.IsInLocalScene || !player.PlayerContainer ||
                       !TryGetMapPosition(out position, player.PlayerContainer!.transform)) {
                if (entry.GameObject) entry.GameObject.SetActive(false);
                continue;
            }
            if (entry.GameObject && entry.GameObject.transform.parent != map.transform) {
                Object.Destroy(entry.GameObject);
                entry.GameObject = null;
                entry.Label = null;
            }
            if (!entry.GameObject) CreatePlayerIcon(player, entry, map);
            if (!entry.GameObject) continue;
            var marker = entry.GameObject!.transform;
            marker.localPosition = new Vector3(position.x, position.y, marker.localPosition.z);
            entry.GameObject.SetActive(true);
            if (entry.Label) _guide.PlaceMapLabel(player.Id, entry.Label!);
        }
    }

    /// <summary>
    /// Create a map icon for a player and store it in the mapping.
    /// </summary>
    private static void CreatePlayerIcon(ClientPlayerData player, PlayerMapEntry mapEntry, GameMap gameMap) {
        var compassIconPrefab = gameMap.compassIcon;
        if (compassIconPrefab == null) {
            return;
        }

        // Create a new player icon relative to the game map
        var mapIcon = Object.Instantiate(
            compassIconPrefab,
            gameMap.gameObject.transform
        );
        mapIcon.name = $"Silkbound.Peer.{player.Id}";

        // Remove the bob effect when walking with the map
        Object.Destroy(mapIcon.LocateMyFSM("Mapwalk Bob"));

        mapEntry.GameObject = mapIcon;
        mapEntry.Label = PartyGuide.CreateMapLabel(mapIcon.transform, player.Id, player.Username);
    }

    /// <summary>
    /// Remove a map entry for a player. For example, if they disconnect from the server.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    public void RemoveEntryForPlayer(ushort id) {
        _replay.Left(id);
        _guide.Remove(id);
        if (_mapEntries.TryGetValue(id, out var mapEntry)) {
            if (mapEntry.GameObject != null) {
                Object.Destroy(mapEntry.GameObject);
            }

            _mapEntries.Remove(id);
        }
    }

    /// <summary>
    /// Remove all map icons.
    /// </summary>
    public void RemoveAllIcons() {
        // Destroy all existing map icons
        foreach (var mapEntry in _mapEntries.Values) {
            if (mapEntry.GameObject != null) {
                Object.Destroy(mapEntry.GameObject);
                mapEntry.GameObject = null;
            }
            mapEntry.Label = null;
        }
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
        _displayingIcons = false;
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

        /// <summary>
        /// The game object corresponding to the map icon.
        /// </summary>
        public GameObject? GameObject { get; set; }
        public UnityEngine.UI.Text? Label { get; set; }
    }
}
