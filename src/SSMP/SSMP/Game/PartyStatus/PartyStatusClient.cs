using System;
using System.Reflection;
using GlobalEnums;
using SSMP.Api.Client;
using SSMP.Game.Client;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game;

// Publish our health for compatible peers that still display the party panel.
internal sealed class PartyStatusClient {
    private static readonly Func<bool>? IsDown = FindIsDown();
    private readonly IClientManager _client;
    private readonly Action<uint, ushort> _send;
    private bool _connected;
    private float _sampleAt, _sendAt;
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
        _last = _sequence = 0;
        _sendAt = _sampleAt = 0f;
        _client.PlayerConnectEvent += PeerJoined;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
    }

    private void Disconnect() {
        _connected = false;
        _client.PlayerConnectEvent -= PeerJoined;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= Tick;
    }

    private void PeerJoined(IClientPlayer _) => _sendAt = _sampleAt = 0f;

    private static Func<bool>? FindIsDown() {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        try {
            var assembly = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "BossRule");
            var method = assembly?.GetType("BossRule.Rebind")?.GetMethod("get_IsDown", flags);
            return method?.CreateDelegate(typeof(Func<bool>)) as Func<bool>;
        } catch (Exception e) {
            SSMP.Logging.Logger.Warn($"Cannot read Rebind.IsDown for party updates: {e.Message}");
            return null;
        }
    }

    internal static PartyActivity Activity(global::GameManager gm, HeroController hero) {
        if (IsDown?.Invoke() == true) return PartyActivity.Down;
        if (hero.cState.dead || hero.cState.hazardRespawning) return PartyActivity.Respawning;
        if (!PlayerTargetRegistry.LocalPlayerTargetable) return PartyActivity.Watching;
        if (gm.isPaused) return PartyActivity.Paused;
        if (hero.cState.isBinding) return PartyActivity.Binding;
        if (gm.GameState != GameState.PLAYING || hero.controlReqlinquished) return PartyActivity.Busy;
        return PartyActivity.Ready;
    }

    private void Tick() {
        var now = Time.unscaledTime;
        if (now < _sampleAt || _client.Players.Count == 0) return;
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
    }
}
