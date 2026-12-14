using System;
using System.Collections.Generic;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Game.Client.Entity;

/// <summary>Extra scene entities use SSMP's normal runner, copy, takeover and death handling.</summary>
internal sealed class RoomPatrol {
    public bool DoubleHealth { get; set; }
    private readonly List<GameObject> _extras = new();
    private readonly Dictionary<HealthManager, int> _boosted = new();

    // Inspect originals while they are still visible. Entity's constructor will deactivate them,
    // and takes its initial health snapshot, so both health and placement are decided here.
    internal List<(ushort Source, GameObject Original, GameObject Extra)> Prepare(string scene, List<GameObject> originals) {
        var created = new List<(ushort Source, GameObject Original, GameObject Extra)>();
        if (PatrolRules.Scripted(scene)) return created;
        var eligible = new Dictionary<ushort, (GameObject Source, Collider2D Body, bool Grounded)>();
        var terrain = LayerMask.GetMask("Terrain");
        foreach (var obj in originals) {
            try { Inspect(obj); }
            catch (Exception e) { Logger.Warn($"Skipped patrol candidate in {scene}: {e.Message}"); }
        }

        // Choose stable identities before any physics queries. A blocked spot keeps the same
        // slot on every peer. Only InitializeHost publishes whether it is active and where.
        foreach (var id in PatrolRules.Select(eligible.Keys)) {
            var (source, body, grounded) = eligible[id];
            GameObject? extra = null;
            try {
                var placed = TryPlace(body.bounds, grounded, terrain, id, out var dx);
                var pos = source.transform.position + new Vector3(dx, 0f, 0f);
                extra = Object.Instantiate(source, pos, source.transform.rotation, source.transform.parent);
                extra.name = source.name + " [ZH-" + id + "]";
                extra.GetComponent<HealthManager>().hp = source.GetComponent<HealthManager>().hp;
                if (!placed) extra.SetActive(false);
                _extras.Add(extra);
                created.Add((id, source, extra));
            } catch (Exception e) {
                Remove(extra);
                Logger.Warn($"Skipped patrol partner of {id} in {scene}: {e.Message}");
            }
        }
        return created;

        void Inspect(GameObject obj) {
            if (!obj || !obj.activeInHierarchy || !obj.TryGetComponent<HealthManager>(out var hp) ||
                hp.hp <= 0 || hp.hasSpecialDeath || hp.GetIsDead() || hp.SendDamageTo || _boosted.ContainsKey(hp) ||
                !obj.TryGetComponent<Collider2D>(out var body) || !obj.GetComponent<EnemyDeathEffects>() ||
                !EntityRegistry.TryGetEntry(obj, out var entry) || !PatrolRules.Ordinary(entry.Type) ||
                entry.ParentName != null || entry.Children is { Count: > 0 } ||
                !PatrolRules.StandardName(obj.name, entry.BaseObjectName) || InEvent(obj.transform.parent) ||
                obj.GetComponentsInChildren<HealthManager>(true).Length != 1) return;

            var original = hp.hp;
            hp.hp = PatrolRules.Health(original, DoubleHealth);
            _boosted.Add(hp, original);

            // A shared save key or a spawner on a clone could complete the original's event.
            if (!body.enabled || obj.GetComponentInChildren<PersistentBoolItem>(true) ||
                obj.GetComponentInChildren<PersistentIntItem>(true) || obj.GetComponentInChildren<EnemySpawner>(true) ||
                obj.GetComponentInChildren<FlockFlyer>(true) || obj.GetComponentInChildren<PreInstantiateGameObject>(true) ||
                !obj.TryGetComponent<Rigidbody2D>(out var rb) || terrain == 0) return;
            var id = EntityProcessor.GetStableSceneId(obj);
            eligible.TryAdd(id, (obj, body, rb.gravityScale != 0 || obj.GetComponent<Crawler>() || obj.GetComponent<Walker>()));
        }
    }

    private static bool InEvent(Transform? parent) {
        for (var t = parent; t != null; t = t.parent) {
            if (PatrolRules.Scripted(t.name) || t.GetComponent<HealthManager>() || t.GetComponent<EnemySpawner>() ||
                t.GetComponent<ActivateRandomChild>() || t.GetComponent<PersistentBoolItem>() || t.GetComponent<PersistentIntItem>()) return true;
        }
        return false;
    }

    // Exclude pits, blocked routes and damaging level geometry.
    private static bool TryPlace(Bounds bounds, bool grounded, int terrain, ushort id, out float dx) {
        dx = 0;
        if (bounds.size.x <= 0 || bounds.size.y <= 0) return false;
        Vector2 origin = bounds.center;
        var step = Mathf.Max(1.65f, bounds.size.x + 0.4f);
        var size = new Vector2(bounds.size.x * 0.95f, bounds.size.y * 0.85f);
        for (int i = 0; i < 2; i++) {
            dx = ((id + i) % 2 == 0 ? 1 : -1) * step;
            var target = origin + Vector2.right * dx;
            if (Physics2D.Linecast(origin, target, terrain).collider || Physics2D.OverlapBox(target, size, 0f, terrain)) continue;
            if (grounded && !Physics2D.Raycast(target, Vector2.down, bounds.extents.y + 0.9f, terrain).collider) continue;
            if (!Hazard(target, size)) return true;
        }
        dx = 0;
        return false;
    }

    private static bool Hazard(Vector2 target, Vector2 size) {
        foreach (var hit in Physics2D.OverlapBoxAll(target + Vector2.down * .25f, size + Vector2.up * .8f, 0f)) {
            if (hit.GetComponentInParent<DamageHero>() && !hit.GetComponentInParent<HealthManager>()) return true;
        }
        return false;
    }

    internal void Register(List<(ushort Source, GameObject Original, GameObject Extra)> created, Dictionary<ushort, Entity> entities, string scene) {
        int count = 0;
        foreach (var (source, original, extra) in created) {
            var id = PatrolRules.Partner(source);
            if (extra && entities.TryGetValue(source, out var parent) && parent.Object.Host == original &&
                !entities.ContainsKey(id) && id != ushort.MaxValue) {
                try {
                    var placed = extra.activeSelf;
                    var processor = new EntityProcessor { GameObject = extra, SpawnedId = id, UseStableSceneId = true }.Process();
                    if (processor.Success) {
                        _extras.Add(entities[id].Object.Client);
                        if (placed) count++;
                        continue;
                    }
                } catch (Exception e) {
                    Logger.Warn($"Cannot register patrol slot {id} in {scene}: {e.Message}");
                }
            }
            Remove(extra);
        }
        if (_boosted.Count > 0) Logger.Info($"ZH patrol {scene}: {_boosted.Count} stronger, {count} reinforcements");
    }

    private static void Remove(GameObject? obj) {
        if (obj == null) return;
        obj.SetActive(false);
        Object.Destroy(obj);
    }

    internal void Clear() {
        foreach (var obj in _extras) Remove(obj);
        _extras.Clear();
        foreach (var pair in _boosted) {
            if (pair.Key && pair.Key.hp > pair.Value) pair.Key.hp = pair.Value;
        }
        _boosted.Clear();
    }
}
