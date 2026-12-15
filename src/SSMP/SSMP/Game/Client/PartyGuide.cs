using System.Collections.Generic;
using SSMP.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace SSMP.Game.Client;

/// <summary>Local-only UI. The arrow is projected from the actual hero, never copied to a player prefab.</summary>
internal sealed class PartyGuide {
    private RectTransform _root = null!;
    private RectTransform _arrow = null!;
    private RectTransform _radar = null!;
    private readonly Dictionary<ushort, (Text Dot, Text Name)> _peers = new();
    private readonly List<(float X, float Y)> _dots = new(4);
    private readonly List<MapIconRule.LabelBox> _mapLabels = new(4);

    internal void Update(HeroController hero, bool showNames, bool radarAllowed,
        Dictionary<ushort, ClientPlayerData> players) {
        var cameras = GameCameras.instance;
        var camera = cameras ? cameras.mainCamera : null;
        if (!camera || !UiManager.UiGameObject) {
            Hide();
            return;
        }

        var origin = hero.transform.position;
        var point = camera.WorldToScreenPoint(origin + Vector3.up * (showNames ? 1.95f : 1.42f));
        if (point.z > 0f && point.x >= 0f && point.x <= Screen.width && point.y >= 0f && point.y <= Screen.height) {
            ShowArrow(point);
        } else if (_arrow) _arrow.gameObject.SetActive(false);

        var count = 0;
        _dots.Clear();
        if (radarAllowed) {
            foreach (var player in players.Values) {
                if (!InScene(player)) continue;
                ShowRadar(player.Id, player.Username, player.PlayerContainer!.transform.position - origin);
                count++;
            }
        }
        if (!_radar) return;
        if (count == 0) {
            _radar.gameObject.SetActive(false);
            return;
        }

        var line = 0;
        foreach (var pair in _peers) {
            var visible = players.TryGetValue(pair.Key, out var data) && InScene(data);
            var (dot, name) = pair.Value;
            dot.gameObject.SetActive(visible);
            name.gameObject.SetActive(visible);
            if (visible) name.rectTransform.anchoredPosition = new Vector2(-180f, (count - 1 - 2 * line++) * 13f);
        }
    }

    private static bool InScene(ClientPlayerData player) => player.IsInLocalScene &&
        player.PlayerContainer != null && player.PlayerContainer.activeInHierarchy;

    private void EnsureRoot() {
        if (!_root) {
            _peers.Clear();
            _root = Rect("Silkbound.Guide", UiManager.UiGameObject!.transform, Vector2.zero);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
        }
        _root.gameObject.SetActive(true);
    }

    internal void ShowArrow(Vector2 screenPosition) {
        EnsureRoot();
        if (!_arrow) {
            _arrow = Rect("Self Arrow", _root, new Vector2(42f, 34f));
            _arrow.pivot = new Vector2(.5f, 0f);
            _arrow.gameObject.AddComponent<HeroPointer>().raycastTarget = false;
        }
        _arrow.gameObject.SetActive(true);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screenPosition, null, out var local);
        local.y = Mathf.Min(_root.rect.yMax - 36f, local.y + 4f + 2f * Mathf.Sin(Time.unscaledTime * 4f));
        _arrow.anchoredPosition = local;
    }

    internal void ShowRadar(ushort id, string username, Vector2 delta) {
        EnsureRoot();
        if (!_radar) {
            _radar = Rect("Party Radar", _root, new Vector2(164, 164));
            _radar.anchorMin = _radar.anchorMax = Vector2.one;
            _radar.anchoredPosition = new Vector2(-114f, -110f);
            _radar.gameObject.AddComponent<PartyDial>().raycastTarget = false;
        }
        _radar.gameObject.SetActive(true);
        if (!_peers.TryGetValue(id, out var pair)) {
            var colour = PartyPreferences.Colour(id);
            var dot = Label(_radar, $"Peer {id}", id.ToString(), colour, new Vector2(36f, 26f), 17);
            var name = Label(_radar, $"Name {id}", MapIconRule.Label(id, username, true), colour, new Vector2(180f, 28f), 18);
            name.alignment = TextAnchor.MiddleRight;
            name.rectTransform.anchoredPosition = new Vector2(-180f, 40f - 26f * _peers.Count);
            pair = (dot, name);
            _peers.Add(id, pair);
        }
        var (x, y) = MapIconRule.PlaceRadar(id, delta.x, delta.y, _dots);
        pair.Dot.rectTransform.anchoredPosition = new Vector2(x, y);
    }

    internal void Remove(ushort id) {
        if (!_peers.TryGetValue(id, out var pair)) return;
        if (pair.Dot) Object.Destroy(pair.Dot.gameObject);
        if (pair.Name) Object.Destroy(pair.Name.gameObject);
        _peers.Remove(id);
    }

    internal void Hide() {
        if (_root) _root.gameObject.SetActive(false);
    }

    internal void Clear() {
        Hide();
        if (_root) Object.Destroy(_root.gameObject);
        _root = _radar = _arrow = null!;
        _peers.Clear();
        _dots.Clear();
        _mapLabels.Clear();
    }

    // The map's compass icons live in map space, not screen space. Their labels follow
    // panning and zoom and are destroyed with the icon. Keep the native icon at its true location.
    internal static Text CreateMapLabel(Transform parent, ushort id, string username) {
        var canvas = Rect("Silkbound.MapLabel", parent, new Vector2(600, 52));
        var layer = canvas.gameObject.AddComponent<Canvas>();
        layer.renderMode = RenderMode.WorldSpace;
        layer.sortingOrder = 101;
        var scale = parent.lossyScale;
        canvas.localScale = new Vector3(0.0075f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            0.0075f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        var label = Label(canvas, "Player", MapIconRule.Label(id, username, false), PartyPreferences.Colour(id),
            new Vector2(920, 56), 36);
        // Measure the full nickname once, including the numeric prefix and outline.
        label.rectTransform.sizeDelta = new Vector2(Mathf.Max(56f, label.preferredWidth + 12f), 56f);
        return label;
    }

    internal void BeginMapLayout() => _mapLabels.Clear();

    internal void PlaceMapLabel(ushort id, Text label) {
        var rect = label.rectTransform;
        var anchor = rect.parent;
        var scale = anchor.lossyScale;
        var origin = anchor.position;
        var (left, rise) = MapIconRule.PlaceLabel(id, origin.x, origin.y,
            rect.sizeDelta.x * Mathf.Abs(scale.x), rect.sizeDelta.y * Mathf.Abs(scale.y),
            36f * Mathf.Abs(scale.x), _mapLabels);
        if (scale.x < 0) left = !left;
        label.alignment = left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        rect.pivot = new Vector2(left ? 1 : 0, .5f);
        rect.anchoredPosition = new Vector2(left ? -36 : 36, rise * rect.sizeDelta.y * Mathf.Sign(scale.y));
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        // Map and gameplay cameras can have different culling masks.
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private static Text Label(Transform parent, string key, string caption, Color tint, Vector2 size, int fontSize) {
        var rect = Rect(key, parent, size);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = SSMP.Ui.Resources.FontManager.UIFontRegular;
        text.fontSize = fontSize;
        text.color = tint;
        text.text = caption;
        text.raycastTarget = text.supportRichText = false;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(6, 9, 18, 243);
        outline.effectDistance = new Vector2(1.5f, -1.5f) * (fontSize / 18f);
        return text;
    }
}

// Procedural geometry keeps the HUD crisp at all scales without textures or font symbols.
internal sealed class HeroPointer : Graphic {
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        Draw(mesh, 0, 18, 16, 28, new Color32(23, 20, 30, 250));
        Draw(mesh, 4, 15, 18, 25, new Color32(240, 196, 102, 255));
        Draw(mesh, 10, 10, 19, 23, new Color32(255, 248, 204, 255));
    }

    private static void Draw(VertexHelper mesh, float tip, float width, float notch, float top, Color32 c) {
        var start = mesh.currentVertCount;
        mesh.AddVert(new Vector3(0, tip), c, Vector2.zero);
        mesh.AddVert(new Vector3(-width, top), c, Vector2.zero);
        mesh.AddVert(new Vector3(0, notch), c, Vector2.zero);
        mesh.AddVert(new Vector3(width, top), c, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}

internal sealed class PartyDial : Graphic {
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        var ink = new Color32(16, 19, 31, 157);
        var gold = new Color32(255, 224, 141, 255);
        var ivory = new Color32(239, 231, 208, 211);
        Ring(mesh, 0f, 80f, 80, ink);
        Ring(mesh, 77f, 78f, 80, new Color32(224, 223, 211, 93));
        Ring(mesh, 80f, 81.5f, 80, ivory);
        Ring(mesh, 39f, 40f, 48, new Color32(232, 240, 251, 52));
        // Tapered ivory compass needles with an ink inset, in the map's own palette.
        for (var i = 0; i < 4; i++) {
            var axis = new Vector2(Mathf.Cos(i * Mathf.PI / 2), Mathf.Sin(i * Mathf.PI / 2));
            Needle(mesh, axis, 8, 3.5f, ivory);
            Needle(mesh, axis, 4, 1.5f, new Color32(30, 33, 43, 255));
        }
        Ring(mesh, 0f, 7f, 4, ink);
        Ring(mesh, 0f, 5f, 4, gold);
    }

    private static void Needle(VertexHelper mesh, Vector2 axis, float length, float width, Color32 tint) {
        var centre = axis * 80f;
        var side = new Vector2(-axis.y, axis.x) * width;
        var index = mesh.currentVertCount;
        mesh.AddVert(centre + axis * length, tint, Vector2.zero);
        mesh.AddVert(centre - side, tint, Vector2.zero);
        mesh.AddVert(centre - axis * length, tint, Vector2.zero);
        mesh.AddVert(centre + side, tint, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }

    private static void Ring(VertexHelper mesh, float inner, float outer, int segments, Color32 tint) {
        var step = 2f * Mathf.PI / segments;
        for (var i = 0; i < segments; i++) {
            var first = i * step;
            var last = first + step;
            var a = new Vector3(Mathf.Cos(first), Mathf.Sin(first));
            var b = new Vector3(Mathf.Cos(last), Mathf.Sin(last));
            var start = mesh.currentVertCount;
            mesh.AddVert(inner * a, tint, Vector2.zero);
            mesh.AddVert(inner * b, tint, Vector2.zero);
            mesh.AddVert(outer * b, tint, Vector2.zero);
            mesh.AddVert(outer * a, tint, Vector2.zero);
            if (inner > 0f) mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
