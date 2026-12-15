using System;
using System.Collections.Generic;
using System.Reflection;
using GlobalEnums;
using SSMP.Api.Client;
using SSMP.Game.Client;
using SSMP.Hooks;
using SSMP.Ui;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game;

// Adopt the existing cocoon and fight rules, including spectators and the actual Bind reach.
// Missing companion methods disable their hints. Never infer a cocoon from an empty mask bar.
internal static class PartyRescue {
    internal static readonly Func<bool>? IsDown = Find<Func<bool>>("Rebind", "get_IsDown");
    internal static readonly Func<ushort, bool>? IsDowned = Find<Func<ushort, bool>>("Rebind", "IsDowned");
    internal static readonly Func<float, float, bool>? AtCocoon = Find<Func<float, float, bool>>("RebindRule", "AtCocoon");
    internal static readonly Func<string, bool>? FightOnIn = Find<Func<string, bool>>("Spectate", "FightOnIn");

    private static T? Find<T>(string type, string name) where T : Delegate {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        try {
            var assembly = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "BossRule");
            var method = assembly?.GetType($"BossRule.{type}")?.GetMethod(name, flags);
            if (method != null) return Delegate.CreateDelegate(typeof(T), method, false) as T;
        } catch (Exception e) {
            SSMP.Logging.Logger.Warn($"Cannot read {type}.{name} for party HUD: {e.Message}");
        }
        return null;
    }
}

internal sealed class PartyStatusClient {
    private readonly IClientManager _client;
    private readonly Action<uint, ushort> _send;
    private readonly PartyStatusPanel _panel = new();
    private readonly List<IClientPlayer> _party = new(CoopLimit.Total - 1);
    private readonly PartySnapshots _reports = new();
    private bool _connected, _mapOpen;
    private float _sampleAt, _sendAt, _lastAttack;
    private uint _last;
    private ushort _sequence;

    internal PartyStatusClient(IClientManager client, Action<uint, ushort> send) {
        _client = client;
        _send = send;
        client.ConnectEvent += Connect;
        client.DisconnectEvent += Disconnect;
    }

    private void Connect() {
        if (_connected) Disconnect();
        _connected = true;
        _lastAttack = float.NegativeInfinity;
        _last = _sequence = 0;
        _client.PlayerConnectEvent += RosterChanged;
        _client.PlayerDisconnectEvent += RosterChanged;
        EventHooks.GameMapPositionCompassAndCorpse += OpenMap;
        EventHooks.GameMapCloseQuickMap += CloseMap;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
        RosterChanged(null);
    }

    private void Disconnect() {
        _connected = _mapOpen = false;
        _client.PlayerConnectEvent -= RosterChanged;
        _client.PlayerDisconnectEvent -= RosterChanged;
        EventHooks.GameMapPositionCompassAndCorpse -= OpenMap;
        EventHooks.GameMapCloseQuickMap -= CloseMap;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= Tick;
        _party.Clear();
        _reports.Clear();
        _panel.Clear();
    }

    private void OpenMap(GameMap _) { _mapOpen = true; _panel.Hide(); }
    private void CloseMap(GameMap _) => _mapOpen = false;

    private void RosterChanged(IClientPlayer? changed) {
        if (changed != null) _reports.Forget(changed.Id);
        _party.Clear();
        foreach (var player in _client.Players) _party.Add(player);
        _party.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        _panel.Clear();
        _sendAt = _sampleAt = 0f;
    }

    internal void Receive(ushort id, uint value, ushort sequence) {
        if (!_connected || !_client.TryGetPlayer(id, out _)) return;
        _reports.Receive(id, value, sequence, Time.unscaledTime);
    }

    private static PartyActivity Activity(global::GameManager gm, HeroController hero) {
        if (PartyRescue.IsDown?.Invoke() == true) return PartyActivity.Down;
        if (hero.cState.dead || hero.cState.hazardRespawning) return PartyActivity.Respawning;
        if (!PlayerTargetRegistry.LocalPlayerTargetable) return PartyActivity.Watching;
        if (gm.isPaused) return PartyActivity.Paused;
        if (hero.cState.isBinding) return PartyActivity.Binding;
        if (gm.GameState != GameState.PLAYING || hero.controlReqlinquished) return PartyActivity.Busy;
        return PartyActivity.Ready;
    }

    private void Tick() {
        var now = Time.unscaledTime;
        if (_party.Count == 0 || now < _sampleAt) return;
        _sampleAt = now + .1f;
        var gm = global::GameManager.SilentInstance;
        var hero = HeroController.instance;
        var pd = PlayerData.instance;
        var loading = !gm || !hero || pd == null || gm.IsInSceneTransition || hero.cState.transitioning ||
            SceneUtil.IsNonGameplayScene(gm.sceneName) || _client is ClientManager { InParty: false };
        var local = loading ? PartyActivity.Loading : Activity(gm!, hero!);
        var value = loading ? PartyStatusRules.Loading : PartyStatusRules.Pack(pd!.health, pd.CurrentMaxHealth, pd.healthBlue, local);
        if (value != _last || now >= _sendAt) {
            _send(value, unchecked(++_sequence));
            _sendAt = now + (value != _last ? .32f : PartyStatusRules.Heartbeat);
            _last = value;
        }

        // Hiding the panel only affects this screen. Other players still receive our status.
        var mode = PartyPreferences.Panel;
        if (loading) _mapOpen = false;
        if (mode == 2 || loading || !UiManager.UiGameObject || !hero!.gameObject.activeInHierarchy ||
            gm!.GameState != GameState.PLAYING || gm.isPaused || UiManager.InternalChatBox is { IsOpen: true } ||
            !UIManager.instance || UIManager.instance.uiState != UIState.PLAYING ||
            (_mapOpen && gm.gameMap && gm.gameMap.gameObject.activeInHierarchy) ||
            local is PartyActivity.Busy or PartyActivity.Respawning) {
            _panel.Hide();
            return;
        }

        if (hero.cState.attacking || hero.cState.casting) _lastAttack = now;
        var compact = PartyStatusRules.Compact(mode, PartyRescue.FightOnIn?.Invoke(gm.sceneName) == true, now, _lastAttack);
        var canAssist = local is PartyActivity.Ready or PartyActivity.Binding;
        for (var i = 0; i < _party.Count; i++) {
            var peer = _party[i];
            var snapshot = _reports.Current(peer.Id, now);
            var here = peer.IsInLocalScene;
            var down = here && PartyRescue.IsDowned?.Invoke(peer.Id) == true;
            // Use the same transform and unscaled offsets as BossRule.FriendAtCocoon.
            var target = down && canAssist ? peer.PlayerObject : null;
            Vector2 delta = target ? target.transform.position - hero.transform.position : Vector3.zero;
            var reachable = target && PartyRescue.AtCocoon?.Invoke(delta.x, delta.y) == true;
            PartyActivity? state = snapshot != 0 ? PartyStatusRules.Activity(snapshot) : null;
            var caption = PartyStatusRules.Caption(state, here, down, reachable, local == PartyActivity.Binding);
            _panel.Show(i, peer, snapshot, caption, compact, down || state == PartyActivity.Down,
                reachable ? Vector2.zero : delta);
        }
    }
}
