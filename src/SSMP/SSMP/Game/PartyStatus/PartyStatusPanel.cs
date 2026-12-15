using System.Collections.Generic;
using SSMP.Api.Client;
using SSMP.Ui;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SSMP.Game;

// Use the same canvas, CJK fallback and outline as the map. Leave the native masks above,
// the radar at upper right, and the chat and area titles below this narrow strip.
internal sealed class PartyStatusPanel {
    private static readonly Color32 Ivory = new(247, 242, 225, 247);
    private static readonly Color32 Muted = new(207, 206, 206, 218);
    private static readonly Color32 Coral = new(255, 153, 147, 255);
    private static readonly Vector2 TopLeft = new(0f, 1f);
    private readonly List<Row> _rows = new(CoopLimit.Total - 1);
    private RectTransform _root = null!;
    private Font _numerals = null!;

    internal void Show(int index, IClientPlayer player, uint masks, string caption, bool compact, bool down, Vector2 direction) {
        if (!_root) {
            _rows.Clear();
            _root = Rect("Silkbound.PartyStatus", UiManager.UiGameObject!.transform, 42f, -284f, 360f, 136f);
            if (!_numerals) {
                _numerals = SSMP.Ui.Resources.FontManager.UIFontRegular;
                foreach (var font in Resources.FindObjectsOfTypeAll<Font>()) {
                    if (font && font.name == "Perpetua" && font.dynamic && font.HasCharacter('#') && font.HasCharacter('0')) {
                        _numerals = font;
                        break;
                    }
                }
            }
        }
        if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
        if (index == _rows.Count) _rows.Add(new Row(_root, player, _numerals));
        _rows[index].Update(index, masks, caption, compact, down, direction);
    }

    internal void Hide() {
        if (_root && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
    }

    internal void Clear() {
        Hide();
        if (_root) Object.Destroy(_root.gameObject);
        _root = null!;
        _rows.Clear();
    }

    private sealed class Row {
        private readonly RectTransform _line;
        private readonly Text _name, _masks, _caption;
        private readonly RectTransform _guide;
        private readonly string _short, _full;
        private bool? _compact;
        private uint _previous = uint.MaxValue;

        internal Row(RectTransform root, IClientPlayer player, Font numerals) {
            _line = Rect("Member", root, 0f, 0f, 340f, 30f);
            _name = Label(_line, "Name", 155f, 18);
            _name.color = PartyPreferences.Colour(player.Id);
            _short = $"#{player.Id}";
            _full = $"{_short}  {PartyStatusRules.Name(player.Username)}";
            _masks = Label(_line, "Masks", 94f, 20);
            _masks.font = numerals;
            _caption = Label(_line, "State", 84f, 17);
            _guide = Rect("Rescue", _line, 0f, 0f, 24f, 24f);
            _guide.pivot = new Vector2(.5f, .5f);
            var pointer = _guide.gameObject.AddComponent<RescueNeedle>();
            pointer.raycastTarget = false;
            pointer.color = Coral;
        }

        internal void Update(int index, uint masks, string caption, bool compact, bool down, Vector2 direction) {
            if (_compact != compact) {
                _compact = compact;
                _line.anchoredPosition = new Vector2(0f, -index * (compact ? 27f : 32f));
                _name.text = compact ? _short : _full;
                _name.rectTransform.sizeDelta = new Vector2(compact ? 52f : 165f, 28f);
                var x = compact ? 56f : 171f;
                _masks.rectTransform.anchoredPosition = new Vector2(x, 0f);
                _caption.rectTransform.anchoredPosition = new Vector2(x + 99f, 0f);
                _guide.anchoredPosition = new Vector2(x + 188f, -14f);
            }
            if (_previous != masks) {
                _previous = masks;
                _masks.text = PartyStatusRules.Masks(masks);
            }
            _masks.color = down ? Coral : Ivory;
            _caption.color = down ? Coral : Muted;
            if (_caption.text != caption) _caption.text = caption;
            var pointing = direction.sqrMagnitude > .0001f && float.IsFinite(direction.sqrMagnitude);
            if (_guide.gameObject.activeSelf != pointing) _guide.gameObject.SetActive(pointing);
            if (pointing) _guide.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = TopLeft;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static Text Label(Transform parent, string title, float width, int size) {
        var rect = Rect(title, parent, 0f, 0f, width, 28f);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = SSMP.Ui.Resources.FontManager.UIFontRegular;
        text.fontSize = text.resizeTextMaxSize = size;
        text.resizeTextMinSize = 14;
        text.resizeTextForBestFit = true;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = text.supportRichText = false;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(11, 10, 22, 230);
        outline.effectDistance = new Vector2(1.3f, -1.3f);
        return text;
    }
}

// One split, tapering tip per downed companion. No screen-edge markers over the battle itself.
internal sealed class RescueNeedle : Graphic {
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        Tip(mesh, 12f, -7f, 8f, -1f, new Color32(19, 11, 23, 228));
        Tip(mesh, 10f, -4f, 6f, 2f, color);
    }

    private static void Tip(VertexHelper mesh, float x, float wing, float y, float fold, Color32 tint) {
        var first = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x, 0f), tint, Vector2.zero);
        mesh.AddVert(new Vector3(wing, -y), tint, Vector2.zero);
        mesh.AddVert(new Vector3(fold, 0f), tint, Vector2.zero);
        mesh.AddVert(new Vector3(wing, y), tint, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
