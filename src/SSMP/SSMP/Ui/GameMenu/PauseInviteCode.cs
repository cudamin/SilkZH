using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MonoMod.RuntimeDetour;
using SSMP.Util;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Ui.GameMenu;

/// <summary>
/// (Silkbound) The invite code on the game's pause menu, for a host by invite code: a copy of the pause menu's Options
/// button between Options and Quit to Menu, reading "Invite code: Hidden" (or the code once shown); pressing it copies
/// the code. It is an entry of the pause menu's own MenuButtonList with a condition, so the game shows, hides and
/// links it with the other buttons. Made again when the game's pause menu was made again (back at the title).
/// </summary>
internal static class PauseInviteCode {
    private const float RowStep = 115f;   // the pause buttons' spacing (75 high, 40 apart)

    private static GameObject? _button;
    private static Text? _text;
    private static FixVerticalAlign? _align;
    private static RectTransform? _controls;
    private static float _controlsHeight;
    private static bool _taller;
    private static Func<string?> _label = () => null;
    private static Func<string?> _code = () => null;
    private static Hook? _submitHook;

    /// <summary>The row's text now, or null when it is not shown (not hosting by invite code).</summary>
    public static Func<string?> Label { set => _label = value; }

    /// <summary>The code a press copies.</summary>
    public static Func<string?> Code { set => _code = value; }

    /// <summary>Makes the row on the game's pause menu if it isn't there (the menu was made again).</summary>
    public static void Ensure() {
        if (_button) return;
        try {
            Make();
        } catch (Exception e) {
            // a game piece that moved: no row, never a broken pause menu
            Logger.Error($"The invite code row could not be added to the pause menu:\n{e}");
            _button = null;
        }
    }

    private static void Make() {
        var screen = UIManager.instance ? UIManager.instance.pauseMenuScreen : null;
        if (screen == null) return;
        var controls = screen.transform.Find("Container/Controls");
        var options = controls?.Find("OptionsButton");
        var exit = controls?.Find("ExitButton");
        var list = screen.GetComponent<MenuButtonList>();
        if (controls == null || options == null || exit == null || list == null) {
            Logger.Info("Pause menu pieces not found: no invite code row");
            return;
        }

        var button = Object.Instantiate(options.gameObject, controls);
        Resources.FontManager.ApplyUiFont(button);
        button.name = "InviteCodeButton";
        button.transform.SetSiblingIndex(exit.GetSiblingIndex());
        var text = button.GetComponentInChildren<Text>(true);
        foreach (var localize in button.GetComponentsInChildren<AutoLocalizeTextUI>(true)) Object.DestroyImmediate(localize);
        var condition = button.AddComponent<HostCodeCondition>();

        AddEntry(list, button.GetComponent<Selectable>(), condition, exit.GetComponent<Selectable>());

        _button = button;
        _text = text;
        _align = text ? text.GetComponent<FixVerticalAlign>() : null;
        _controls = (RectTransform) controls;
        _controlsHeight = _controls.sizeDelta.y;
        _taller = false;
        _submitHook ??= new Hook(
            typeof(PauseMenuButton).GetMethod(nameof(PauseMenuButton.OnSubmit))!,
            OnSubmit
        );
        Logger.Info("Invite code row added to the pause menu");
    }

    /// <summary>The pause menu's MenuButtonList gets an entry for the row, before Quit to Menu's.</summary>
    private static void AddEntry(MenuButtonList list, Selectable button, MenuButtonListCondition condition, Selectable before) {
        var entriesField = AccessTools.Field(typeof(MenuButtonList), "entries");
        var entryType = typeof(MenuButtonList).GetNestedType("Entry", BindingFlags.NonPublic)!;
        var entry = Activator.CreateInstance(entryType, true);
        AccessTools.Field(entryType, "selectable").SetValue(entry, button);
        AccessTools.Field(entryType, "condition").SetValue(entry, condition);

        var entries = ((Array) entriesField.GetValue(list)).Cast<object>().ToList();
        var at = entries.FindIndex(e => (Selectable) AccessTools.Field(entryType, "selectable").GetValue(e) == before);
        entries.Insert(at < 0 ? entries.Count : at, entry);
        var array = Array.CreateInstance(entryType, entries.Count);
        for (var i = 0; i < entries.Count; i++) array.SetValue(entries[i], i);
        entriesField.SetValue(list, array);
    }

    /// <summary>The row shown or not (the game asks as the pause menu opens): its text, and room for it.</summary>
    private static void Refresh(bool shown) {
        if (_label() is { } label) SetText(label);
        if (_controls == null || shown == _taller) return;
        _taller = shown;
        _controls.sizeDelta = new Vector2(_controls.sizeDelta.x, _controlsHeight + (shown ? RowStep : 0f));
    }

    private static void OnSubmit(Action<PauseMenuButton, BaseEventData> orig, PauseMenuButton self, BaseEventData data) {
        if (!_button || self.gameObject != _button) {
            orig(self, data);
            return;
        }

        if (!self.interactable || _code() is not { } code) return;
        GUIUtility.systemCopyBuffer = code;
        if (self.flashEffect) {
            self.flashEffect.ResetTrigger("Flash");
            self.flashEffect.SetTrigger("Flash");
        }

        self.PlaySubmitSound();
        MonoBehaviourUtil.Instance.StartCoroutine(ShowCopied());
    }

    private static IEnumerator ShowCopied() {
        SetText("邀请码：已复制");
        yield return new WaitForSecondsRealtime(1.5f);
        Refresh(_taller);
    }

    /// <summary>The row's text, lowered as the game lowers its buttons' (FixVerticalAlign adds a last line).</summary>
    private static void SetText(string text) {
        if (_text == null) return;
        _text.text = text;
        if (_align) _align!.AlignAuto();
    }

    /// <summary>The game's condition for the row: hosting by invite code.</summary>
    private class HostCodeCondition : MenuButtonListCondition {
        public override bool IsFulfilled() => _label() != null;

        public override void OnActiveStateSet(bool isActive) => Refresh(isActive);
    }
}
