using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Skin;
using TeamCherry.NestedFadeGroup;
using UnityEngine;
using UnityEngine.UI;

namespace SSMP.Game.Client;

/// <summary>One native compass clone. Its caption moves independently of the map coordinate.</summary>
internal sealed class PeerMapIcon {
    internal readonly GameObject Root;
    private readonly Renderer? _head;
    private readonly RectTransform _caption;
    private readonly RectTransform _canvas;
    private const int FontSize = 40;

    internal PeerMapIcon(Transform parent, GameObject compass, ClientPlayerData player) {
        Root = Object.Instantiate(compass, parent);
        Root.name = $"Silkbound.Peer.{player.Id}";
        var bob = Root.LocateMyFSM("Mapwalk Bob");
        if (bob) {
            bob.enabled = false;
            Object.Destroy(bob);
        }

        _head = Root.GetComponentInChildren<Renderer>(true);
        var ink = MaskDesign.Cloth(player.SkinId);
        var cloth = new Color32((byte)(ink >> 16), (byte)(ink >> 8), (byte)ink, 255);
        var tint = Color.Lerp(Color.white, cloth, .42f);
        if (_head is SpriteRenderer sprite) {
            tint.a = sprite.color.a;
            sprite.color = tint;
        } else if (_head && _head!.TryGetComponent<tk2dBaseSprite>(out var drawing)) {
            tint.a = drawing.color.a;
            drawing.color = tint;
        }

        _canvas = Child("Silkbound.MapLabel", Root.transform);
        var canvas = _canvas.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        // The inventory fades the scene map out before hiding it. Fade names on the same curve.
        _canvas.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        _canvas.gameObject.AddComponent<NestedFadeGroupCanvasGroup>();
        if (_head) {
            canvas.sortingLayerID = _head!.sortingLayerID;
            canvas.sortingOrder = _head.sortingOrder + 1;
        }
        _caption = Child("Player", _canvas);
        var text = _caption.gameObject.AddComponent<Text>();
        text.font = NameFont(player.Username);
        text.fontSize = FontSize;
        tint.a = 1f;
        text.color = Color.Lerp(new Color32(255, 252, 243, 255), tint, .32f);
        text.supportRichText = text.raycastTarget = false;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = player.Username;
        var outline = _caption.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(12, 10, 17, 235);
        outline.effectDistance = new Vector2(2f, -2f);
        _caption.sizeDelta = _canvas.sizeDelta = new Vector2(text.preferredWidth + 10f, FontSize + 8f);
    }

    private static Font NameFont(string username) {
        var ui = UIManager.instance;
        var options = ui ? ui.gameOptionsMenuScreen : null;
        if (options) {
            foreach (var row in options.GetComponentsInChildren<Text>(true)) {
                var font = row.font;
                if (font && font.dynamic && font.HasCharacter('中') && username.All(font.HasCharacter)) return font;
            }
        }
        return SSMP.Ui.Resources.FontManager.UIFontRegular;
    }

    private static RectTransform Child(string name, Transform parent) {
        var child = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }

    internal static void ReserveHead(Renderer? head, List<MapIconRule.LabelBox> placed) {
        if (!head) return;
        var bounds = head!.bounds;
        placed.Add(new MapIconRule.LabelBox(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y));
    }

    internal void Show(Vector2 position, List<MapIconRule.LabelBox> placed) {
        var marker = Root.transform;
        marker.localPosition = new Vector3(position.x, position.y, marker.localPosition.z);
        Root.SetActive(true);
        ReserveHead(_head, placed);
    }

    internal void PlaceName(List<MapIconRule.LabelBox> placed) {
        var marker = Root.transform;
        var bounds = _head ? _head!.bounds : new Bounds(marker.position, Vector3.one * .6f);
        var scale = marker.lossyScale;
        if (Mathf.Abs(scale.x) < .001f || Mathf.Abs(scale.y) < .001f) return;
        // The same instance is reused as the map changes zoom. Measure after the map has moved.
        var unit = Mathf.Max(.001f, bounds.size.y * .42f / FontSize);
        _canvas.localScale = new Vector3(unit / scale.x, unit / scale.y, 1f);
        var size = _caption.sizeDelta * unit;
        var gap = 2f * unit;
        var bottom = MapIconRule.PlaceLabel(bounds.center.x, bounds.max.y + gap, size.x, size.y, gap, placed);
        _canvas.position = new Vector3(bounds.center.x, bottom + size.y * .5f, marker.position.z);
    }

    internal void Destroy() {
        if (!Root) return;
        Root.SetActive(false);
        Object.Destroy(Root);
    }
}
