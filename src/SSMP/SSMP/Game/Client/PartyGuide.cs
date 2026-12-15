using SSMP.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace SSMP.Game.Client;

/// <summary>Local-only UI. The arrow is projected from the actual hero, never copied to a player prefab.</summary>
internal sealed class PartyGuide {
    private RectTransform _root = null!;
    private RectTransform _arrow = null!;

    internal void Update(HeroController hero, bool showNames) {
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
    }

    private void EnsureRoot() {
        if (!_root) {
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

    internal void Hide() {
        if (_root) _root.gameObject.SetActive(false);
    }

    internal void Clear() {
        Hide();
        if (_root) Object.Destroy(_root.gameObject);
        _root = _arrow = null!;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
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
