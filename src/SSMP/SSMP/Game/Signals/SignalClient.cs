using System;
using System.Collections.Generic;
using GlobalEnums;
using SSMP.Api.Client;
using SSMP.Game.Client;
using SSMP.Hooks;
using SSMP.Ui;
using SSMP.Util;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SSMP.Game;

internal sealed class SignalClient {
    private readonly IClientManager _client;
    private readonly Action<SignalKind, uint, string> _send;
    private readonly SignalGesture _gesture = new();
    private readonly SignalDisplay _display = new();
    private readonly Dictionary<ushort, uint> _latest = new();
    private bool _connected, _mapOpen, _pad, _enabled;
    private uint _number;
    private float _readyAt;

    internal SignalClient(IClientManager client, Action<SignalKind, uint, string> send) {
        _client = client;
        _send = send;
        client.ConnectEvent += Connect;
        client.DisconnectEvent += Disconnect;
    }

    private void Connect() {
        if (_connected) Disconnect();
        _connected = true;
        _enabled = PartyPreferences.Signals;
        _client.PlayerDisconnectEvent += Leave;
        EventHooks.GameMapPositionCompassAndCorpse += MapOpened;
        EventHooks.GameMapCloseQuickMap += MapClosed;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
    }

    private void Disconnect() {
        _connected = _mapOpen = false;
        _client.PlayerDisconnectEvent -= Leave;
        EventHooks.GameMapPositionCompassAndCorpse -= MapOpened;
        EventHooks.GameMapCloseQuickMap -= MapClosed;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= Tick;
        _gesture.Cancel();
        _latest.Clear();
        _display.Clear();
        _number = 0;
        _readyAt = 0f;
    }

    private void MapOpened(GameMap _) => _mapOpen = true;
    private void MapClosed(GameMap _) => _mapOpen = false;

    private void Leave(IClientPlayer? peer) {
        if (peer == null) return;
        _latest.Remove(peer.Id);
        _display.Remove(peer.Id);
    }

    internal void Receive(ushort id, bool own, SignalKind kind, uint number, string scene, float x, float y) {
        if (!_connected || !PartyPreferences.Signals || !UiManager.UiGameObject ||
            _latest.TryGetValue(id, out var latest) && number <= latest) return;
        var peer = _client.GetPlayer(id);
        if (own ? peer != null || number != _number : peer == null) return;
        _latest[id] = number;
        _display.Add(id, peer, kind, scene, new Vector2(x, y), Time.unscaledTime);
    }

    private bool CanSignal(global::GameManager gm, HeroController hero) {
        if (!Application.isFocused || !UiManager.UiGameObject || !gm || !hero || !hero.gameObject.activeInHierarchy ||
            gm.GameState != GameState.PLAYING || gm.isPaused || gm.IsInSceneTransition ||
            !UIManager.instance || UIManager.instance.uiState != UIState.PLAYING ||
            UiManager.InternalChatBox is { IsOpen: true } || hero.cState.transitioning || hero.controlReqlinquished ||
            hero.cState.dead || hero.cState.hazardRespawning || SceneUtil.IsNonGameplayScene(gm.sceneName) ||
            _client is ClientManager { InParty: false } or ClientManager { RoomConfirmed: false }) return false;
        if (_mapOpen && gm.gameMap && gm.gameMap.gameObject.activeInHierarchy) return false;
        var actions = InputHandler.Instance?.inputActions;
        if (actions == null || actions.Pause.IsPressed || actions.QuickMap.IsPressed || actions.OpenInventory.IsPressed) return false;
        var inventory = gm.inventoryFSM;
        if (inventory && inventory.Active && inventory.ActiveStateName is not ("Closed" or "Can Open Inventory?")) return false;
        var focus = EventSystem.current?.currentSelectedGameObject;
        return !focus || !focus.TryGetComponent<InputField>(out var field) || !field.isFocused;
    }

    private void Tick() {
        if (_enabled != PartyPreferences.Signals) {
            _enabled = PartyPreferences.Signals;
            if (!_enabled) {
                _gesture.Cancel();
                _display.Clear();
            }
        }
        if (!_enabled) return;
        var key = Input.GetKeyDown(KeyCode.G);
        var pad = InControl.InputManager.ActiveDevice;
        var stickPressed = pad != null && pad.RightStickButton.WasPressed;
        if (!key && !stickPressed && !_gesture.Held && !_display.Active) return;
        var gm = global::GameManager.SilentInstance;
        var hero = HeroController.instance;
        if (!CanSignal(gm, hero)) {
            _gesture.Cancel();
            _display.Hide();
            return;
        }

        var now = Time.unscaledTime;
        if (!_gesture.Held && (key || stickPressed)) {
            _pad = !key;
            if (now < _readyAt) {
                _display.Cooldown(now, _readyAt);
                _display.Draw(now, gm.sceneName, hero);
                return;
            }
        }
        if (_gesture.Held || key || stickPressed) {
            SignalKind? selection = null;
            if (_pad) {
                if (pad == null) { _gesture.Cancel(); _display.Hide(); return; }
                var stick = pad.RightStick;
                if (stick.X * stick.X + stick.Y * stick.Y >= .36f)
                    selection = SignalRules.Sector(stick.X, stick.Y, _gesture.Choice);
            } else {
                for (var i = 0; i < 8; i++) {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) selection = (SignalKind)((i + 1) % 8);
                }
            }
            var down = _pad ? pad!.RightStickButton.IsPressed : Input.GetKey(KeyCode.G);
            var kind = _gesture.Step(now, key || stickPressed, down, selection, stick: _pad);
            _display.Wheel(_gesture.ShowWheel(now), _gesture.Choice, _pad);
            if (kind != SignalKind.Cancel && SignalRules.Valid(kind, gm.sceneName, 0, 0)) {
                _readyAt = now + (float)SignalRules.Cooldown;
                _send(kind, ++_number, gm.sceneName);
            }
        }
        _display.Draw(now, gm.sceneName, hero);
    }
}
