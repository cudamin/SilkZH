using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using GlobalEnums;
using HarmonyLib;
using SSMP.Game.Client;
using SSMP.Ui;
using SSMP.Util;
using UnityEngine;
using UnityEngine.UI;
using Logger = SSMP.Logging.Logger;
using World = global::GameManager;

namespace SSMP.Game;

/// <summary>Join the encounter through the native entrance, then step inside its arena if needed.</summary>
internal static class BossRally {
    private sealed class Encounter {
        public string Flag = "", Scene = "", Gate = "", Key = "", Boss = "";
        public bool Trigger;
        public object Entry = null!;
    }

    private sealed class Trip {
        public Encounter Target = null!;
        public Vector2 Origin;
        public ushort Source;
        public uint Number;
        public byte Rank;
        public bool Confirm;
        public float PromptAt = -1f;
        public float Began;
        public bool Requested;
        public float NextCheck;
    }

    private static ClientManager _client = null!;
    private static readonly Dictionary<string, Encounter> Catalog = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> BossesByScene = new(StringComparer.Ordinal);
    private static PropertyInfo _entry = null!, _flag = null!, _scene = null!;
    private static MethodInfo _area = null!, _bounds = null!;
    private static Trip? _outgoing, _incoming;
    private static Text? _prompt;
    private static int _lastSeconds;
    private static string? _recent;
    private static float _until;

    internal static string? SceneFor(string key) => Catalog.TryGetValue(key, out var item) ? item.Scene : null;
    internal static string? BossFor(string scene, string flag) =>
        Catalog.TryGetValue(RallyRules.Key(flag, scene), out var item) ? item.Boss : null;
    internal static string? BossesIn(string scene) => BossesByScene.TryGetValue(scene, out var boss) ? boss : null;

    internal static void Install(ClientManager client) {
        try {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRule");
            if (assembly == null) return;
            var catalog = assembly.GetType("BossRule.BossCatalog", true);
            var start = assembly.GetType("BossRule.StartGate", true);
            var presence = assembly.GetType("BossRule.Presence", true);
            var type = assembly.GetType("BossRule.BossEntry", true);
            _entry = AccessTools.Property(start, "Entry");
            _flag = AccessTools.Property(type, "Flag");
            _scene = AccessTools.Property(type, "Scene");
            var boss = AccessTools.Property(type, "Boss");
            _area = AccessTools.Method(presence, "AreaColliders");
            _bounds = AccessTools.Method(presence, "ArenaBounds");
            var gate = AccessTools.Property(type, "Gate");
            var area = AccessTools.Property(type, "Area");
            var kind = AccessTools.Property(area.PropertyType, "Kind");
            var folder = Path.GetDirectoryName(assembly.Location);
            var path = Path.Combine(string.IsNullOrEmpty(folder) ? Path.Combine(Paths.PluginPath, "BossRule") : folder, "bosses.json");
            var entries = (IEnumerable)AccessTools.Method(catalog, "Load").Invoke(null, new object[]{ File.ReadAllText(path) });
            foreach (var row in entries) {
                var target = new Encounter {
                    Flag = (string)_flag.GetValue(row), Scene = (string)_scene.GetValue(row), Gate = (string)gate.GetValue(row),
                    Boss = boss != null ? (string?)boss.GetValue(row) ?? "" : "",
                    Trigger = (string)kind.GetValue(area.GetValue(row)) == "trigger", Entry = row
                };
                target.Key = RallyRules.Key(target.Flag, target.Scene);
                if (target.Gate.Length == 0 || target.Scene.Length == 0 || target.Key.Length > 64 ||
                    !Catalog.TryAdd(target.Key, target) || target.Boss.Length == 0) continue;
                BossesByScene[target.Scene] = BossesByScene.TryGetValue(target.Scene, out var existing)
                    ? existing + "|" + target.Boss : target.Boss;
            }
            _client = client;
            // Both FSM and battle starts take exactly one of these two paths, held or immediate.
            // Merely arming a boss when walking into its room does not request a rally.
            var patch = new Harmony("silkbound.ssmp.zh.rally");
            foreach (var method in new[] { "ShutsOnward", "Started" })
                patch.Patch(AccessTools.Method(start, method), prefix: new HarmonyMethod(typeof(BossRally), nameof(Trigger)));
            BossRallyWire.Received += Receive;
            BossRallyWire.Cancelled += Cancel;
            client.DisconnectEvent += Reset;
            MonoBehaviourUtil.Instance.OnLateUpdateEvent += Tick;
            Logger.Info($"ZH boss rally enabled for {Catalog.Count} encounters");
        } catch (Exception ex) {
            Logger.Warn("Cannot install boss rally: " + ex.Message);
        }
    }

    private static void Reset() {
        HidePrompt();
        _incoming = _outgoing = null;
        _recent = null;
    }

    private static void FinishTrip() {
        if (_incoming is not { } trip) return;
        _incoming = null;
        HidePrompt();
        BossRallyWire.Complete(trip.Number);
    }

    private static void Cancel(bool expired) {
        if (_incoming == null) return;
        _incoming = null;
        _recent = null;
        HidePrompt();
        UiManager.InternalChatBox.AddMessage(expired ? "首领集合超时，已停止前往。" : "首领集合已取消。");
    }

    private static bool Recent(string key) => key == _recent && Time.unscaledTime < _until;
    private static void Remember(string key) {
        _recent = key;
        _until = Time.unscaledTime + 12f;
    }

    private static void Trigger(object __instance) {
        try {
            if (!_client.RallyEnabled || _client.Players.Count == 0 || _incoming != null || _outgoing != null ||
                _entry.GetValue(__instance) is not { } row || !HeroController.instance) return;
            var key = RallyRules.Key((string)_flag.GetValue(row), (string)_scene.GetValue(row));
            if (Recent(key) || !Catalog.TryGetValue(key, out var target) || target.Scene != SceneUtil.GetCurrentSceneName()) return;
            _outgoing = new Trip { Target = target, Origin = HeroController.instance.transform.position, Began = Time.unscaledTime };
        } catch (Exception ex) { Logger.Warn("Cannot queue boss rally: " + ex.Message); }
    }

    private static void Receive(uint number, ushort source, string key, float x, float y, byte rank, bool confirm) {
        // The wire has already discarded older numbers. A local trigger for another boss
        // must yield to this trip even if its request is still waiting for a scene ack.
        FinishTrip();
        if (!_client.RallyEnabled || !Catalog.TryGetValue(key, out var target)) {
            BossRallyWire.Complete(number);
            return;
        }
        _outgoing = null;
        Remember(key);
        _incoming = new Trip { Target = target, Source = source, Origin = new Vector2(x, y), Began = Time.unscaledTime,
            Number = number, Rank = rank, Confirm = confirm };
    }

    private static void Tick() {
        if (_outgoing == null && _incoming == null) return;
        try {
            if (!_client.RallyEnabled) { FinishTrip(); Reset(); return; }
            var now = Time.unscaledTime;
            if (_outgoing is { } sent) {
                if (sent.Target.Scene != SceneUtil.GetCurrentSceneName() || now - sent.Began > 12f) { _outgoing = null; return; }
                if (!_client.RoomConfirmed) return;
                _outgoing = null;
                Remember(sent.Target.Key);
                BossRallyWire.Send(sent.Target.Key, sent.Origin.x, sent.Origin.y);
            }
            if (_incoming is not { } trip) return;
            // Poll key-down edges only while visibly offering the choice. Keep the more
            // expensive arena checks throttled even when waiting for keyboard input.
            var visible = trip.Confirm && _prompt && _prompt!.gameObject.activeInHierarchy;
            var accept = visible && Input.GetKeyDown(KeyCode.F6);
            var decline = visible && Input.GetKeyDown(KeyCode.F7);
            if (now < trip.NextCheck && !accept && !decline) return;
            trip.NextCheck = now + .12f;
            var gm = World.SilentInstance;
            var hero = HeroController.instance;
            var target = trip.Target;
            var sender = _client.GetPlayer(trip.Source);
            var valid = sender != null && (target.Flag.Contains(":") || PlayerData.instance == null || !PlayerData.instance.GetBool(target.Flag));
            var ready = gm && hero && hero.gameObject.activeInHierarchy && _client.RoomConfirmed && !UiManager.InternalChatBox.IsOpen &&
                gm.GameState == GameState.PLAYING && !gm.IsInSceneTransition && !gm.isPaused &&
                !SceneUtil.IsNonGameplayScene(gm.sceneName) && !hero.cState.dead && !hero.controlReqlinquished &&
                !hero.cState.transitioning && !hero.cState.hazardRespawning && PlayerTargetRegistry.LocalPlayerTargetable && hero.CanTakeControl();
            var same = gm && gm.sceneName == target.Scene && SceneUtil.GetCurrentSceneName() == target.Scene;
            var sourceHere = same && sender is { IsInLocalScene: true } && sender.PlayerContainer;
            var arenas = ready && same && target.Trigger ? Areas(target) : Array.Empty<Bounds>();
            var inside = ready && same && (target.Trigger ? Contains(arenas, hero!.transform.position) : !trip.Requested);
            var step = RallyRules.Decide(valid, ready, same, trip.Requested, inside, sourceHere, now - trip.Began);
            if (trip.Confirm && step is not (RallyStep.Done or RallyStep.Cancel)) {
                if (!ready) {
                    if (_prompt) _prompt!.gameObject.SetActive(false);
                    if (trip.PromptAt >= 0 && now - trip.PromptAt >= RallyRules.InviteSeconds) FinishTrip();
                    return;
                }
                if (trip.PromptAt < 0) trip.PromptAt = now;
                var age = now - trip.PromptAt;
                ShowPrompt(sender!.Username, age, now - trip.Began);
                switch (RallyRules.Answer(age, accept, decline)) {
                    case RallyAnswer.Pending: return;
                    case RallyAnswer.Stay:
                        UiManager.InternalChatBox.AddMessage("本次不前往首领房。");
                        FinishTrip();
                        return;
                    case RallyAnswer.Travel:
                        trip.Confirm = false;
                        HidePrompt();
                        break;
                }
            }
            switch (step) {
                case RallyStep.Wait: return;
                case RallyStep.Cancel:
                    if (valid) UiManager.InternalChatBox.AddMessage("自动集合超时，请手动前往首领房。");
                    FinishTrip();
                    return;
                case RallyStep.EnterRoom:
                    trip.Requested = true;
                    UiManager.InternalChatBox.AddMessage($"{sender!.Username} 触发了首领战，正在前往首领房。");
                    gm!.BeginSceneTransition(new World.SceneLoadInfo { SceneName = target.Scene, EntryGateName = target.Gate });
                    return;
                case RallyStep.Position:
                    if (target.Trigger && arenas.Length == 0) return;
                    Vector2 peer = sender!.PlayerContainer!.transform.position;
                    if (!TryLand(hero!, peer, trip.Origin, arenas, trip.Rank, out var point)) {
                        // The entrance itself already counts for room-wide encounters.
                        if (target.Trigger) return;
                        break;
                    }
                    var body = hero!.GetComponent<Rigidbody2D>();
                    if (body) { body.linearVelocity = Vector2.zero; body.position = point; }
                    hero.transform.position = new Vector3(point.x, point.y, hero.transform.position.z);
                    if (GameCameras.instance && GameCameras.instance.cameraController)
                        GameCameras.instance.cameraController.PositionToHeroInstant(true);
                    UiManager.InternalChatBox.AddMessage("已在首领战区域集合。");
                    break;
            }
            Remember(target.Key);
            FinishTrip();
        } catch (Exception ex) {
            FinishTrip();
            Reset();
            Logger.Warn("Boss rally cancelled: " + ex.Message);
        }
    }

    // As with the in-game binding hint, keep both choices in one unobtrusive, outlined
    // caption. It never grabs focus, pauses gameplay, or blocks the pointer.
    private static void ShowPrompt(string name, float age, float elapsed) {
        if (!UiManager.UiGameObject) return;
        if (!_prompt) {
            var obj = new GameObject("Silkbound.RallyHint", typeof(RectTransform));
            obj.transform.SetParent(UiManager.UiGameObject!.transform, false);
            var text = obj.AddComponent<Text>();
            text.font = Ui.Resources.FontManager.UIFontRegular;
            text.fontSize = 25;
            text.alignment = TextAnchor.MiddleCenter;
            text.lineSpacing = 1.18f;
            text.raycastTarget = false;
            text.color = new Color32(253, 248, 233, 255);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(880f, 98f);
            rect.anchoredPosition = new Vector2(0f, 149f);
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = new Color32(8, 8, 14, 245);
            outline.effectDistance = new Vector2(1.6f, -1.6f);
            _prompt = text;
            _lastSeconds = -1;
        }
        var seconds = Mathf.CeilToInt(Mathf.Min(RallyRules.InviteSeconds - age, RallyRules.Timeout - elapsed));
        _prompt!.gameObject.SetActive(true);
        if (seconds == _lastSeconds) return;
        _lastSeconds = seconds;
        _prompt.text = $"{name} 邀你前往首领房　{seconds} 秒\n<size=22><color=#EBD6A7>F6</color> 前往　　 <color=#EBD6A7>F7</color> 留下</size>";
    }

    private static void HidePrompt() {
        if (_prompt) UnityEngine.Object.Destroy(_prompt!.gameObject);
        _prompt = null;
    }

    private static Bounds[] Areas(Encounter target) =>
        ((List<Collider2D>)_area.Invoke(null, new[] { target.Entry })).Where(c => c)
            .Select(c => (Bounds)_bounds.Invoke(null, new object[] { c })).ToArray();

    private static bool Contains(Bounds[] areas, Vector2 point) => areas.Any(b =>
        point.x > b.min.x && point.x < b.max.x && point.y > b.min.y && point.y < b.max.y);

    // Only positions verified against this player's own scenery can become a destination.
    // Use the current player first, then their starting point and nearby arena floor.
    internal static bool TryLand(HeroController hero, Vector2 peer, Vector2 start, Bounds[] areas, byte rank, out Vector2 point) {
        point = default;
        if (!hero.TryGetComponent<Collider2D>(out var box) || !box.enabled) return false;
        var bounds = box.bounds;
        return FindRankedFloor(bounds, hero.transform.position, peer, start, areas, rank, out point);
    }

    internal static bool FindFloor(Bounds body, Vector2 hero, Vector2 peer, Vector2 start, Bounds[] areas, out Vector2 point) =>
        FindRankedFloor(body, hero, peer, start, areas, 0, out point);

    internal static bool FindRankedFloor(Bounds body, Vector2 hero, Vector2 peer, Vector2 start, Bounds[] areas, byte rank, out Vector2 point) {
        point = default;
        var terrain = LayerMask.GetMask("Terrain");
        if (terrain == 0 || body.size.x <= 0f || body.size.y <= 0f) return false;
        var centers = new List<Vector2> { peer };
        if ((peer - start).sqrMagnitude < 144f) centers.Add(start);
        foreach (var area in areas) centers.Add(area.center);
        var offset = (Vector2)body.center - hero;
        foreach (var origin in centers) {
            foreach (var dx in RallyRules.Offsets(rank)) {
                var top = origin + offset + new Vector2(dx, .8f);
                var floor = Physics2D.Raycast(top, Vector2.down, 12f, terrain);
                if (!floor.collider || floor.collider.isTrigger || floor.normal.y < .6f) continue;
                var center = floor.point + Vector2.up * (body.extents.y + .07f);
                var destination = center - offset;
                if (areas.Length > 0 && !Contains(areas, destination)) continue;
                var size = (Vector2)body.size * .96f;
                if (Physics2D.OverlapBox(center, size, 0f, terrain)) continue;
                if (Physics2D.OverlapBoxAll(center, size + Vector2.up * .3f, 0f)
                    .Any(hit => hit.GetComponentInParent<DamageHero>() || hit.GetComponentInParent<TransitionPoint>())) continue;
                point = destination;
                return true;
            }
        }
        return false;
    }
}
