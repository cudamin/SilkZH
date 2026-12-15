using System.Collections.Generic;
using SSMP.Api.Client;
using SSMP.Ui;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SSMP.Game;

// A compass beside each short invitation leaves the playfield free of floating labels.
// Reuse the game's outlined hint typography, with colour reserved for the player and needle.
internal sealed class SignalDisplay {
    private static readonly Color32 Ivory = new(248, 242, 226, 255);
    private static readonly Color32 Gold = new(249, 215, 148, 255);
    private readonly List<Line> _lines = new(CoopLimit.Total);
    private readonly Text[] _options = new Text[8];
    private RectTransform _root = null!, _wheel = null!;
    private Text _action = null!, _cooldown = null!;
    private float _coolUntil;
    private SignalKind? _highlight;

    internal bool Active => _lines.Count > 0 || _coolUntil > 0;

    private void EnsureRoot() {
        if (_root) return;
        _lines.Clear();
        _root = Rect(UiManager.UiGameObject!.transform, "Silkbound.Signals", 0, 0);
        _root.anchorMin = Vector2.zero;
        _root.anchorMax = Vector2.one;
        _root.gameObject.SetActive(false);
    }

    internal void Add(ushort id, IClientPlayer? peer, SignalKind kind, string scene, Vector2 point, float now) {
        EnsureRoot();
        Remove(id);
        _lines.Add(new Line(_root, id, peer, kind, scene, point, now + SignalRules.Lifetime));
    }

    internal void Remove(ushort id) {
        for (var i = _lines.Count - 1; i >= 0; i--) {
            if (_lines[i].Id != id) continue;
            _lines[i].Destroy();
            _lines.RemoveAt(i);
        }
    }

    internal void Hide() {
        if (_wheel) _wheel.gameObject.SetActive(false);
        if (_root && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
    }

    internal void Clear() {
        Hide();
        if (_root) Object.Destroy(_root.gameObject);
        _root = _wheel = null!;
        _action = _cooldown = null!;
        _highlight = null;
        System.Array.Clear(_options, 0, _options.Length);
        _coolUntil = 0;
        _lines.Clear();
    }

    internal void Wheel(bool show, SignalKind selected, bool pad) {
        if (!show) {
            if (_wheel) _wheel.gameObject.SetActive(false);
            return;
        }
        EnsureRoot();
        if (!_wheel) {
            _wheel = Rect(_root, "Compass", 456, 320);
            _wheel.anchorMin = _wheel.anchorMax = new Vector2(.72f, .5f);
            _highlight = null;
            var dial = Rect(_wheel, "Threads", 214, 150).gameObject.AddComponent<SignalThreads>();
            dial.raycastTarget = false;
            _action = Label(_wheel, "Hint", 192, 18);
            for (var i = 0; i < _options.Length; i++) {
                var option = _options[i] = Label(_wheel, "Choice", 126, 20);
                var angle = (i - 1) * Mathf.PI / 4f;
                option.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(angle) * 158f, Mathf.Cos(angle) * 112f);
            }
        }
        if (!_wheel.gameObject.activeSelf || _highlight == null) {
            _wheel.gameObject.SetActive(true);
            _action.text = pad ? "推右摇杆　松开发送" : "按数字　松开 G 发送";
            for (var i = 0; i < _options.Length; i++) {
                var caption = SignalRules.Caption((SignalKind)i);
                _options[i].text = pad ? caption : $"{(i == 0 ? 8 : i)}  {caption}";
            }
            _highlight = null;
        }
        if (_highlight == selected) return;
        _highlight = selected;
        for (var i = 0; i < _options.Length; i++) {
            var active = (SignalKind)i == selected;
            _options[i].color = active ? Gold : Ivory;
            _options[i].fontSize = active ? 23 : 20;
        }
    }

    internal void Cooldown(float now, float until) {
        EnsureRoot();
        if (!_cooldown) {
            _cooldown = Label(_root, "Rest", 234, 18);
            _cooldown.rectTransform.anchorMin = _cooldown.rectTransform.anchorMax = new Vector2(.5f, 1f);
            _cooldown.rectTransform.anchoredPosition = new Vector2(0, -33);
        }
        _cooldown.text = $"稍候 {Mathf.CeilToInt(until - now)} 秒再发信号";
        _coolUntil = Mathf.Min(until, now + .8f);
    }

    internal void Draw(float now, string scene, HeroController hero) {
        if (!_root) return;
        if (_coolUntil <= now) _coolUntil = 0;
        if (_cooldown) _cooldown.gameObject.SetActive(_coolUntil > 0);
        for (var i = _lines.Count - 1; i >= 0; i--) {
            var line = _lines[i];
            if (now >= line.End) { Remove(line.Id); continue; }
            line.Draw(_lines.Count - i - 1, now, scene, hero.transform.position);
        }
        _root.gameObject.SetActive(Active || _wheel && _wheel.gameObject.activeSelf);
    }

    private sealed class Line {
        internal readonly ushort Id;
        internal readonly float End;
        private readonly IClientPlayer? _peer;
        private readonly SignalKind _kind;
        private readonly string _scene;
        private readonly Vector2 _point;
        private readonly Text _label;
        private readonly RectTransform _needle;
        private readonly CanvasGroup _fade;
        private readonly string _caption;
        private bool? _local;

        internal Line(Transform root, ushort id, IClientPlayer? peer, SignalKind kind, string scene, Vector2 point, float end) {
            (Id, _peer, _kind, _scene, _point, End) = (id, peer, kind, scene, point, end);
            var name = peer?.Username ?? "我";
            if (name.Length > 6) name = name.Substring(0, 6) + "…";
            _caption = $"#{id} {name}　{SignalRules.Caption(kind)}";
            _label = Label(root, "Call", 476, 20);
            _label.color = PartyPreferences.Colour(id);
            _label.rectTransform.anchorMin = _label.rectTransform.anchorMax = new Vector2(.5f, 1f);
            _fade = _label.gameObject.AddComponent<CanvasGroup>();
            _fade.interactable = _fade.blocksRaycasts = false;
            _needle = Rect(_label.transform, "Bearing", 30, 22);
            var tip = _needle.gameObject.AddComponent<SignalNeedle>();
            tip.color = _label.color;
            tip.raycastTarget = false;
        }

        internal void Draw(int index, float now, string scene, Vector2 origin) {
            _fade.alpha = Mathf.Clamp01((End - now) * 2f);
            _label.rectTransform.anchoredPosition = new Vector2(0, -65f - index * 29f);
            var tracking = SignalRules.TracksPlayer(_kind);
            var target = _peer?.PlayerContainer;
            var local = tracking ? _peer == null || _peer.IsInLocalScene && target && target.activeInHierarchy : _scene == scene;
            if (_local != local) {
                _local = local;
                _label.text = local ? _caption : _caption + "　异地";
                _needle.anchoredPosition = new Vector2(-_label.preferredWidth * .5f - 22, 0);
            }
            var point = _point;
            if (tracking) point = target ? (Vector2)target.transform.position : origin;
            var delta = point - origin;
            var show = local && float.IsFinite(delta.sqrMagnitude) && delta.sqrMagnitude > .64f;
            _needle.gameObject.SetActive(show);
            if (show) _needle.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        internal void Destroy() { if (_label) Object.Destroy(_label.gameObject); }
    }

    private static RectTransform Rect(Transform parent, string name, float width, float height) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static Text Label(Transform parent, string name, float width, int size) {
        var rect = Rect(parent, name, width, 34);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = Ui.Resources.FontManager.UIFontRegular;
        text.fontSize = size;
        text.color = Ivory;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(10, 9, 19, 241);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }
}

// Eight tapered strokes leave openings at the eight compass points.
internal sealed class SignalThreads : Graphic {
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        var ink = new Color32(237, 224, 192, 200);
        for (var i = 0; i < 8; i++) {
            for (var j = 0; j <= 12; j++) {
                var angle = (i + .08f + .07f * j) * Mathf.PI / 4;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                var position = new Vector2(direction.x * 106f, direction.y * 73f);
                var width = .22f + .68f * Mathf.Sin(j * Mathf.PI / 12);
                var k = mesh.currentVertCount;
                mesh.AddVert(position - direction * width, ink, Vector2.zero);
                mesh.AddVert(position + direction * width, ink, Vector2.zero);
                if (j == 0) continue;
                mesh.AddTriangle(k - 2, k - 1, k);
                mesh.AddTriangle(k, k - 1, k + 1);
            }
        }
    }
}

// Narrow, two-tone compass leaf, drawn locally without font-dependent arrow glyphs.
internal sealed class SignalNeedle : Graphic {
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        Leaf(mesh, 14, 6, new Color32(14, 12, 21, 235));
        Leaf(mesh, 11, 4, color);
    }

    private static void Leaf(VertexHelper mesh, float length, float width, Color c) {
        var i = mesh.currentVertCount;
        mesh.AddVert(new Vector3(length, 0), c, Vector2.zero);
        mesh.AddVert(new Vector3(-3, -width), c, Vector2.zero);
        mesh.AddVert(new Vector3(-length, 0), c, Vector2.zero);
        mesh.AddVert(new Vector3(-3, width), c, Vector2.zero);
        mesh.AddVert(Vector3.zero, c, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 4);
        mesh.AddTriangle(i, i + 4, i + 3);
        mesh.AddTriangle(i + 1, i + 2, i + 4);
    }
}
