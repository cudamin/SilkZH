using System.Linq;
using TMProOld;
using UnityEngine;
using UnityEngine.UI;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Ui.Resources;

/// <summary>
/// The font manager that stores fonts that are used in-game.
/// </summary>
internal static class FontManager {
    /// <summary>
    /// The font used for UI.
    /// </summary>
    public static Font UIFontRegular = null!;

    /// <summary>
    /// The font used for usernames above player objects.
    /// </summary>
    public static TMP_FontAsset InGameNameFont = null!;

    /// <summary>
    /// Load the fonts by trying to find them in the game through Unity.
    /// </summary>
    public static void LoadFonts() {
        Logger.Info("Loading fonts...");

        foreach (var font in UnityEngine.Resources.FindObjectsOfTypeAll<Font>()) {
            // Logger.Info($"Font: {font.name}");
            
            switch (font.name) {
                case "Perpetua":
                    UIFontRegular = font;
                    break;
            }
        }

        foreach (var textMeshProFont in UnityEngine.Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) {
            // Logger.Info($"TMP_FontAsset: {textMeshProFont.name}");
            
            switch (textMeshProFont.name) {
                case "TrajanPro-Bold SDF":
                    InGameNameFont = textMeshProFont;
                    break;
            }
        }

        // InputField checks Font.HasCharacter before accepting a committed IME character.
        // Prefer a dynamic CJK face for the mod, without changing any base-game font.
        try {
            var font = Font.CreateDynamicFontFromOSFont(new[] {
                "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun", "Noto Sans CJK SC", "Arial"
            }, 32);
            if (font && font.HasCharacter('中')) {
                UIFontRegular = font;
                font.hideFlags = HideFlags.DontUnloadUnusedAsset;
            } else {
                var local = UnityEngine.Resources.FindObjectsOfTypeAll<Font>()
                    .FirstOrDefault(f => f && f.dynamic && f.HasCharacter('中') && f.HasCharacter('A'));
                if (local) UIFontRegular = local!;
            }
        } catch (System.Exception e) {
            Logger.Warn($"Cannot select a CJK font: {e.Message}");
        }
        if (UIFontRegular) Logger.Info($"Silkbound ZH UI font: {UIFontRegular.name}, CJK={UIFontRegular.HasCharacter('中')}");
        if (UIFontRegular == null) {
            Logger.Error("UI font regular is missing!");
        }

        if (InGameNameFont == null) {
            Logger.Error("In-game name font is missing!");
        }
    }

    public static void ApplyUiFont(GameObject root) {
        if (!UIFontRegular) return;
        foreach (var text in root.GetComponentsInChildren<Text>(true)) {
            if (!text.font || !text.font.HasCharacter('中') || text.GetComponent<InputField>()) text.font = UIFontRegular;
        }
    }

    // TMProOld uses static atlases. A player can pick a name that isn't in any of them.
    // Render just those labels on a world-space canvas under the same transform, so they
    // keep the original name's facing, visibility and position. Reuse it on a recycled player.
    public static void RenderWorldLabel(TextMeshPro mesh) {
        const string child = "Silkbound.ZH";
        var canvas = mesh.transform.Find(child);
        if (mesh.font && mesh.text.All(c => c == ' ' || mesh.font.characterDictionary.ContainsKey(c))) {
            if (canvas) canvas.gameObject.SetActive(false);
            mesh.enabled = true;
            return;
        }
        if (!UIFontRegular) return;
        if (!canvas) {
            var go = new GameObject(child, typeof(RectTransform), typeof(Canvas));
            canvas = go.transform;
            canvas.SetParent(mesh.transform, false);
            var layer = go.GetComponent<Canvas>();
            layer.renderMode = RenderMode.WorldSpace;
            layer.sortingOrder = 100;
            ((RectTransform)canvas).sizeDelta = new Vector2(1600f, 110f);
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            label.transform.SetParent(canvas, false);
            var text = label.GetComponent<Text>();
            text.rectTransform.sizeDelta = new Vector2(1600f, 110f);
            text.font = UIFontRegular;
            text.fontSize = 64;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = text.raycastTarget = false;
            var outline = label.GetComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(3, -3);
        }
        canvas.gameObject.SetActive(true);
        canvas.localScale = Vector3.one * Mathf.Min(0.033f, 0.40f / Mathf.Max(1, mesh.text.Length));
        var target = canvas.GetComponentInChildren<Text>(true);
        target.text = mesh.text;
        target.color = mesh.color;
        mesh.enabled = false;
    }
}
