using System.Collections.Generic;
using SSMP.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace SSMP.Game;

// Short-lived end-of-fight summary using the same canvas, CJK font and outline as the
// native HUD. It never takes focus or blocks input.
internal sealed class BossDpsPanel {
    private static readonly Color32 Ivory = new(247, 242, 225, 255);
    private static readonly Color32 Muted = new(207, 206, 206, 232);
    private static readonly Color32 Gold = new(235, 214, 167, 255);
    private static readonly Color32 Coral = new(255, 153, 147, 255);
    private RectTransform? _root;
    private Text? _title, _body;

    internal void Show(byte kind, double seconds, IReadOnlyList<BossDpsEntry> entries) {
        if (!UiManager.UiGameObject) return;
        Ensure();
        var ranked = BossDpsRules.Rank(entries);
        var total = BossDpsRules.Total(ranked);
        _title!.text = BossDpsRules.Outcome(kind);
        _title.color = kind == BossDpsRules.Won ? Ivory : Coral;
        var body = new System.Text.StringBuilder();
        body.Append("<color=#CFCECE>").Append(BossDpsRules.Detail(seconds, total)).Append("</color>");
        if (ranked.Count == 0) {
            body.Append('\n').Append("没有可结算的伤害记录。");
        } else {
            for (var i = 0; i < ranked.Count; i++) {
                var entry = ranked[i];
                var tint = ColorUtility.ToHtmlStringRGB(PartyPreferences.Colour(entry.Id));
                var share = total <= 0 ? 0 : entry.Damage * 100.0 / total;
                body.Append('\n').Append($"#{i + 1} <color=#{tint}>{entry.Name}</color>")
                    .Append($"　伤害 {entry.Damage}　DPS {BossDpsRules.Dps(entry.Damage, seconds).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}")
                    .Append($"　占比 {share.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}%");
            }
        }

        _body!.text = body.ToString();
        var lines = Mathf.Max(1, ranked.Count) + 1;
        var height = 132f + lines * 31f;
        _root!.sizeDelta = new Vector2(900f, height);
        _body.rectTransform.sizeDelta = new Vector2(848f, lines * 31f + 8f);
        if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
    }

    internal void Hide() {
        if (_root && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
    }

    internal void Clear() {
        if (_root) Object.Destroy(_root.gameObject);
        _root = null;
        _title = _body = null;
    }

    private void Ensure() {
        if (_root) return;
        var root = (RectTransform)new GameObject("Silkbound.BossDps", typeof(RectTransform)).transform;
        root.gameObject.layer = UiManager.UiGameObject!.layer;
        root.SetParent(UiManager.UiGameObject.transform, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = new Vector2(0f, 70f);
        root.sizeDelta = new Vector2(900f, 230f);
        var background = root.gameObject.AddComponent<Image>();
        background.color = new Color32(12, 11, 20, 214);
        background.raycastTarget = false;
        var edge = root.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color32(235, 214, 167, 90);
        edge.effectDistance = new Vector2(1.5f, -1.5f);
        _root = root;

        _title = Label(root, "Title", 30, TextAnchor.MiddleCenter);
        _title.rectTransform.anchorMin = _title.rectTransform.anchorMax = new Vector2(.5f, 1f);
        _title.rectTransform.pivot = new Vector2(.5f, 1f);
        _title.rectTransform.anchoredPosition = new Vector2(0f, -22f);
        _title.rectTransform.sizeDelta = new Vector2(850f, 44f);

        _body = Label(root, "Body", 21, TextAnchor.UpperLeft);
        _body.lineSpacing = 1.22f;
        _body.supportRichText = true;
        _body.rectTransform.anchorMin = _body.rectTransform.anchorMax = new Vector2(.5f, 1f);
        _body.rectTransform.pivot = new Vector2(.5f, 1f);
        _body.rectTransform.anchoredPosition = new Vector2(0f, -76f);
        _body.rectTransform.sizeDelta = new Vector2(848f, 124f);
        _body.color = Ivory;
        root.gameObject.SetActive(false);
    }

    private static Text Label(Transform parent, string name, int size, TextAnchor alignment) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = SSMP.Ui.Resources.FontManager.UIFontRegular;
        text.fontSize = size;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(11, 10, 22, 230);
        outline.effectDistance = new Vector2(1.3f, -1.3f);
        return text;
    }
}
