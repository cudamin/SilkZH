using System;
using System.Collections.Generic;
using SSMP.Api.Client;
using SSMP.Ui;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game;

// Each game counts only its own hero's landed hits on the boss body and reports them to
// the server, which owns the round and broadcasts the settlement.
internal sealed class BossDpsClient {
    private static BossDpsClient? _current;
    private readonly Action<string, uint, long, uint, bool> _send;
    private readonly BossDpsPanel _panel = new();
    private readonly BossDpsRounds _rounds = new();
    private readonly BossFightState _fights = new();
    private bool _connected;
    private float _panelUntil;
    private string _panelScene = "";

    internal BossDpsClient(IClientManager client, Action<string, uint, long, uint, bool> send) {
        _current = this;
        _send = send;
        client.ConnectEvent += Connect;
        client.DisconnectEvent += Disconnect;
    }

    private void Connect() {
        if (_connected) Disconnect();
        _connected = true;
        _fights.Clear();
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
    }

    private void Disconnect() {
        if (!_connected) return;
        _connected = false;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= Tick;
        _rounds.Clear();
        _fights.Clear();
        _panel.Clear();
        _panelUntil = 0f;
        _panelScene = "";
    }

    // True while this client belongs to a live round in the given scene. Presentation
    // code compares it with the local scene before hiding remote figures.
    internal static bool FightActiveIn(string scene) => _current != null && _current._fights.Active(scene);

    internal void ReceiveBegin(string scene, string flag, uint round) {
        if (!_connected) return;
        _fights.Begin(scene, round);
        var here = SceneUtil.GetCurrentSceneName() == scene;
        var final = _rounds.Begin(scene, round, BossRally.BossFor(scene, flag) ?? "", here, Time.unscaledTime);
        if (final != null) Send(final, true);
        if (here && _panelUntil > 0f && _rounds.Current(scene)?.Round == round) HidePanel();
    }

    internal void ReceiveFinish(string scene, uint round, byte kind, double duration) {
        if (!_connected) return;
        _fights.Finish(scene, round);
        var final = _rounds.Finish(scene, round, SceneUtil.GetCurrentSceneName() == scene);
        if (final != null) Send(final, true);
    }

    internal void ReceiveResult(string scene, uint round, byte kind, double duration,
        IReadOnlyList<BossDpsWire.ResultEntry> entries) {
        if (!_connected) return;
        var show = _rounds.Result(scene, round, SceneUtil.GetCurrentSceneName() == scene);
        if (show == BossDpsRounds.Presentation.Ignore) return;
        var list = new List<BossDpsEntry>(entries.Count);
        foreach (var entry in entries) {
            list.Add(new BossDpsEntry { Id = entry.Id, Name = entry.Name, Damage = entry.Damage, Hits = entry.Hits });
        }

        if (UiManager.InternalChatBox != null) {
            foreach (var line in BossDpsRules.ChatLines(kind, duration, list)) UiManager.InternalChatBox.AddMessage(line);
        }

        if (show != BossDpsRounds.Presentation.Panel) return;
        _panel.Show(kind, duration, list);
        _panelUntil = Time.unscaledTime + BossDpsRules.PanelSeconds;
        _panelScene = scene;
    }

    internal static void NoteLocalHit(HealthManager taker, int before, int after) => _current?.NoteHit(taker, before, after);

    private void NoteHit(HealthManager taker, int before, int after) {
        if (!_connected || before <= 0 || after >= before) return;
        var scene = SceneUtil.GetCurrentSceneName();
        if (BossRally.BossesIn(scene) is not { } bosses) return;
        var hero = HeroController.instance;
        var gm = global::GameManager.SilentInstance;
        if (hero == null || gm == null) return;
        _rounds.Hit(scene, bosses, taker.name, PathOf(taker.gameObject), before, after,
            PartyStatusClient.Activity(gm, hero), Time.unscaledTime);
    }

    private static string PathOf(GameObject gameObject) {
        var path = gameObject.name;
        for (var transform = gameObject.transform.parent; transform != null; transform = transform.parent) {
            path = transform.name + "/" + path;
        }

        return path;
    }

    private void Send(BossDpsRounds.Fight fight, bool final) {
        _send(fight.Scene, fight.Round, fight.Damage, fight.Hits, final);
        fight.SentDamage = fight.Damage;
        fight.SentHits = fight.Hits;
    }

    private void HidePanel() {
        _panel.Hide();
        _panelUntil = 0f;
        _panelScene = "";
    }

    private void Tick() {
        if (!_connected) return;
        var now = Time.unscaledTime;
        var scene = SceneUtil.GetCurrentSceneName();
        if (_panelUntil > 0f && (now >= _panelUntil || scene != _panelScene)) HidePanel();

        var fight = _rounds.Current(scene, now);
        if (fight == null || now < fight.NextReportAt) return;
        if (fight.Damage == fight.SentDamage && fight.Hits == fight.SentHits) return;
        Send(fight, false);
        fight.NextReportAt = now + BossDpsRules.ReportInterval;
    }
}
