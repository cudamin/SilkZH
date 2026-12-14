using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Ui.GameMenu;

/// <summary>
/// (Silkbound) A menu screen made of the game's own pieces: a copy of its Game Options screen (title, fleur, the row
/// list, Back) filled with copies of its option rows and of the Extras screen's buttons, shown and hidden by the game's
/// own fades. The game's cursors, sounds and keyboard/controller navigation come with them.
/// </summary>
internal sealed class GameScreen {
    /// <summary>The game-style screen shown last (the probe reads and drives it).</summary>
    public static GameScreen? Active { get; private set; }

    public string Title { get; }

    public bool Shown { get; private set; }

    /// <summary>Whether its game object still exists (a scene change can take the game's menus with it).</summary>
    public bool Alive => _screen;

    private readonly MenuScreen _screen;
    private readonly Transform _content;
    private readonly GameObject _choiceTemplate;
    private readonly GameObject _buttonTemplate;
    private readonly GameObject _flashTemplate;
    private readonly MenuButton _back;
    private readonly Text _message;
    private readonly List<Row> _rows = [];
    private Action? _onBack;

    /// <summary>The frame a text row's editing ended in: a submit in the next frame is that same key, not a new press.</summary>
    private int _editEndFrame = -10;

    private sealed class Row(GameObject root, string label, Selectable? selectable) {
        public readonly GameObject Root = root;
        public string Label = label;
        public readonly Selectable? Selectable = selectable;
        public Text? Value;
        public InputField? Field;
        public MenuOptionHorizontal? Choice;

        public bool IsPlayerList;

        /// <summary>A hidden text row's value (the field shows "Hidden" while it is not edited).</summary>
        public string? Kept;
    }

    /// <summary>What a hidden text row shows instead of its value (an address a stream should not show).</summary>
    private const string HiddenText = "已隐藏";

    /// <summary>
    /// A new screen with this title, beside the game's own, or null (with one log line) when a piece it is copied from
    /// is not where it was (a game update): the caller then uses SSMP's own panel.
    /// </summary>
    public static GameScreen? Create(string title) {
        var ui = UIManager.instance;
        var options = ui ? ui.gameOptionsMenuScreen : null;
        var extras = ui ? ui.extrasMenuScreen : null;
        var choice = Find(options, "Content/CamShakeSetting");
        var button = Find(extras, "Content/Credits");
        var flash = Find(extras, "Content/Credits/CreditsButton/Menu Button Text/FlashEffect");
        var missing =
            !options ? "the Game Options screen" :
            !extras ? "the Extras screen" :
            Find(options, "Title")?.GetComponent<Text>() == null ? "Game Options/Title" :
            Find(options, "Content") == null ? "Game Options/Content" :
            Find(options, "Controls/ApplyButton")?.GetComponent<MenuButton>() == null ? "Game Options/Controls/ApplyButton" :
            Find(options, "Controls/DefaultsButton") == null ? "Game Options/Controls/DefaultsButton" :
            choice?.GetComponentInChildren<MenuOptionHorizontal>(true) == null ? "Game Options/Content/CamShakeSetting" :
            choice.GetComponentsInChildren<Text>(true).All(t => t.name != "Description") ? "CamShakeSetting's Description" :
            button?.GetComponentInChildren<MenuButton>(true) == null ? "Extras/Content/Credits" :
            flash?.GetComponent<Animator>() == null ? "Extras' FlashEffect" :
            null;
        if (missing != null) {
            Logger.Warn($"GameScreen: no {missing} in the game's menus; the multiplayer menu uses SSMP's own panel");
            return null;
        }

        return new GameScreen(title, options!, choice!.gameObject, button!.gameObject, flash!.gameObject);
    }

    private static Transform? Find(UnityEngine.Component? root, string path) => root ? root!.transform.Find(path) : null;

    private GameScreen(string title, MenuScreen template, GameObject choice, GameObject button, GameObject flash) {
        Title = title;
        _choiceTemplate = choice;
        _buttonTemplate = button;
        _flashTemplate = flash;

        // a copy while the template is inactive, so none of the copied parts wakes before it is cleared
        var go = Object.Instantiate(template.gameObject, template.transform.parent);
        go.name = "Silkbound " + title;
        go.SetActive(false);
        _screen = go.GetComponent<MenuScreen>();
        if (go.GetComponent("GameMenuOptions") is { } options) Object.DestroyImmediate(options);
        if (go.GetComponent<MenuButtonList>() is { } list) Object.DestroyImmediate(list);

        var titleText = go.transform.Find("Title").GetComponent<Text>();
        StripLocalisation(titleText.gameObject);
        titleText.text = MenuChoices.DisplayLabel(title);

        _content = go.transform.Find("Content");
        foreach (var child in _content.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);

        // the message line where the Reset Defaults button was, between the rows and Back
        var defaults = (RectTransform) go.transform.Find("Controls/DefaultsButton");
        var description = choice.GetComponentsInChildren<Text>(true).First(t => t.name == "Description");
        _message = Object.Instantiate(description.gameObject, defaults.parent).GetComponent<Text>();
        _message.name = "Message";
        Resources.FontManager.ApplyUiFont(_message.gameObject);
        foreach (var part in _message.GetComponents<UnityEngine.Component>().Where(c => c is Animator or MonoBehaviour && c is not Text)) {
            Object.DestroyImmediate(part);
        }

        var messageRect = _message.rectTransform;
        messageRect.anchorMin = messageRect.anchorMax = defaults.anchorMin;
        messageRect.pivot = new Vector2(0.5f, 0.5f);
        messageRect.anchoredPosition = defaults.anchoredPosition;
        messageRect.sizeDelta = new Vector2(1600f, 110f);
        _message.alignment = TextAnchor.MiddleCenter;
        _message.horizontalOverflow = HorizontalWrapMode.Wrap;
        _message.text = "";
        _message.gameObject.SetActive(true);
        Object.DestroyImmediate(defaults.gameObject);

        _back = go.transform.Find("Controls/ApplyButton").GetComponent<MenuButton>();
        StripLocalisation(_back.gameObject);
        _back.GetComponentInChildren<Text>(true).text = MenuChoices.DisplayLabel("Back");
        MakeButton(_back, () => _onBack?.Invoke());
        _screen.backButton = _back;
    }

    public GameObject AddButton(string label, Action onSubmit) {
        var root = NewRow(_buttonTemplate, label);
        var button = root.GetComponentInChildren<MenuButton>(true);
        StripLocalisation(root);
        button.GetComponentInChildren<Text>(true).text = MenuChoices.DisplayLabel(label);
        MakeButton(button, onSubmit);
        return Add(new Row(root, label, button));
    }

    public GameObject AddChoice(string label, string[] options, int index, Action<int> onChange) {
        var root = NewRow(_choiceTemplate, label);
        var choice = root.GetComponentInChildren<MenuOptionHorizontal>(true);
        // the copy must never change the setting its template changes (camera shake)
        foreach (var setting in root.GetComponentsInChildren<MenuSetting>(true)) Object.DestroyImmediate(setting);
        choice.menuSetting = null;
        choice.refreshListOnChange = null;
        choice.applyButton = null;
        choice.localizeText = false;
        StripLocalisation(root);
        SetLabel(root, label, true);
        choice.SetOptionList(options);
        choice.SetOptionTo(Mathf.Clamp(index, 0, options.Length - 1));
        MakeCancel(choice);
        var watch = root.AddComponent<ChoiceWatch>();
        watch.Choice = choice;
        watch.Last = choice.selectedOptionIndex;
        watch.OnChange = onChange;
        return Add(new Row(root, label, choice) { Choice = choice, Value = choice.optionText });
    }

    /// <summary>A row with a label and a value that is pressed like a button (the waiting room's code: copied).</summary>
    public GameObject AddValue(string label, string value, Action onSubmit) {
        var (root, button, valueText) = ValueButtonRow(label);
        valueText.text = value;
        MakeButton(button, onSubmit);
        return Add(new Row(root, label, button) { Value = valueText });
    }

    /// <param name="hidden">
    /// The value is shown as "Hidden" except while it is edited, as SSMP's own address box does (a stream should not
    /// show the host's address).
    /// </param>
    public GameObject AddText(
        string label, string value, int limit, Func<char, bool> allowed, Action<string> onChange, bool hidden = false
    ) {
        var (root, button, valueText) = ValueButtonRow(label);

        // the value is a text field drawn in the value's font; the game lowers a value with an extra line
        // (FixVerticalAlign), which a single-line field can't have, so it is moved down the same (measured: about a
        // sixth of the font size)
        Object.DestroyImmediate(valueText.GetComponent<FixVerticalAlign>());
        valueText.rectTransform.anchoredPosition += new Vector2(0f, -0.165f * valueText.fontSize);
        var field = valueText.gameObject.AddComponent<InputField>();
        valueText.font = Resources.FontManager.UIFontRegular;
        valueText.supportRichText = false;
        field.textComponent = valueText;
        field.transition = Selectable.Transition.None;
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        field.lineType = InputField.LineType.SingleLine;
        field.characterLimit = limit;
        field.onValidateInput = (_, _, c) => allowed(c) ? c : '\0';
        if (label == "Name") {
            // Fit 20 full-width glyphs. Leave the original font size for short names.
            var rect = valueText.rectTransform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(540f, rect.rect.width));
            var normal = valueText.fontSize;
            void FitName(string name) {
                var size = Mathf.FloorToInt((rect.rect.width - 16f) / Mathf.Max(name.Length, 1));
                valueText.fontSize = Mathf.Clamp(size, 18, normal);
            }
            FitName(value);
            field.onValueChanged.AddListener(FitName);
        }
        var row = new Row(root, label, button) { Field = field, Value = valueText, Kept = hidden ? value : null };
        Display(row, value);
        field.onValueChanged.AddListener(text => {
            if (row.Kept != null) row.Kept = text;
            onChange(text);
        });
        field.onEndEdit.AddListener(_ => {
            _editEndFrame = Time.frameCount;
            Display(row, field.text);
            // the row is selected again at once: the Enter that ended the typing then reaches the row (ignored this
            // frame and the next), never the field, which a submit would start editing again; when the selection is
            // already changing (a click elsewhere), the next frame
            var events = EventSystem.current;
            if (events && !events.alreadySelecting) events.SetSelectedGameObject(button.gameObject);
            else MonoBehaviourUtilSelectNextFrame(button.gameObject);
        });

        MakeButton(button, () => {
            if (Time.frameCount - _editEndFrame <= 1) return;
            if (row.Kept != null) field.SetTextWithoutNotify(row.Kept);
            EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        });
        return Add(row);
    }

    /// <summary>A text row's value as shown: a hidden row's value as "Hidden" (nothing when empty).</summary>
    private static void Display(Row row, string value) {
        if (row.Kept != null) row.Kept = value;
        row.Field!.SetTextWithoutNotify(row.Kept != null && value.Length > 0 ? HiddenText : value);
    }

    /// <summary>
    /// An option row made a button: the game's left/right row with its choice replaced by a button that keeps the row's
    /// cursors, description and a flash borrowed from the game's buttons.
    /// </summary>
    private (GameObject Root, MenuButton Button, Text Value) ValueButtonRow(string label) {
        var root = NewRow(_choiceTemplate, label);
        var choice = root.GetComponentInChildren<MenuOptionHorizontal>(true);
        var option = choice.gameObject;
        var valueText = choice.optionText;
        var (left, right, description, highlight) =
            (choice.leftCursor, choice.rightCursor, choice.descriptionText, choice.selectHighlight);
        foreach (var setting in root.GetComponentsInChildren<MenuSetting>(true)) Object.DestroyImmediate(setting);
        Object.DestroyImmediate(choice);
        StripLocalisation(root);
        SetLabel(root, label, true);

        var button = option.AddComponent<MenuButton>();
        button.leftCursor = left;
        button.rightCursor = right;
        button.descriptionText = description;
        button.selectHighlight = highlight;
        button.flashEffect = Object.Instantiate(_flashTemplate, valueText.transform).GetComponent<Animator>();
        return (root, button, valueText);
    }

    /// <summary>A row that shows a label and a value and cannot be selected (the waiting room's names, its status).</summary>
    public GameObject AddLine(string label, string value) {
        var root = NewRow(_choiceTemplate, label);
        var choice = root.GetComponentInChildren<MenuOptionHorizontal>(true);
        var valueText = choice.optionText;
        if (choice.leftCursor) Object.DestroyImmediate(choice.leftCursor.gameObject);
        if (choice.rightCursor) Object.DestroyImmediate(choice.rightCursor.gameObject);
        foreach (var setting in root.GetComponentsInChildren<MenuSetting>(true)) Object.DestroyImmediate(setting);
        Object.DestroyImmediate(choice);
        StripLocalisation(root);
        SetLabel(root, label, value.Length > 0);
        valueText.text = value;
        return Add(new Row(root, label, null) {
            Value = valueText,
            IsPlayerList = label == "Players"
        });
    }

    /// <summary>A line of text in the game's description font, centred, not selectable (the waiting room's status).</summary>
    public GameObject AddNote(string text) {
        var root = AddLine(text, "");
        var label = root.GetComponentsInChildren<Text>(true).First(t => t.name is "Menu Option Label" or "Label");
        label.font = _message.font;
        label.fontSize = _message.fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        // the game's labels are 1 high and spill over their box
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(1600f, rect.sizeDelta.y);
        return root;
    }

    public void SetValue(GameObject row, string value) {
        var r = RowOf(row);
        if (r.Field) {
            Display(r, value);
        } else if (r.Choice) {
            var index = Array.IndexOf(r.Choice!.optionList, value);
            if (index >= 0) r.Choice.SetOptionTo(index);
        } else if (r.Value) {
            if (r.IsPlayerList) {
                SetPlayerList(r, value);
            } else {
                r.Value!.text = value;
            }
        }
    }

    /// <summary>Gives the waiting-room names their own full-width lines so long names do not run together or clip.</summary>
    private static void SetPlayerList(Row row, string value) {
        var names = value.Split('、', StringSplitOptions.RemoveEmptyEntries);
        var lineHeight = row.Value!.fontSize + 7f;
        var labelHeight = row.Value.fontSize + 10f;
        var height = System.Math.Max(44f, labelHeight + names.Length * lineHeight + 8f);
        var rootRect = (RectTransform) row.Root.transform;
        rootRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        var layout = row.Root.GetComponent<LayoutElement>() ?? row.Root.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;

        var label = row.Root.GetComponentsInChildren<Text>(true)
            .First(t => t.name is "Menu Option Label" or "Label");
        var labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0.04f, 1f);
        labelRect.anchorMax = new Vector2(0.96f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -2f);
        labelRect.sizeDelta = new Vector2(0f, labelHeight);
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;

        var valueText = row.Value;
        valueText.text = string.Join("\n", names);
        var valueRect = valueText.rectTransform;
        valueRect.SetParent(rootRect, false);
        valueRect.anchorMin = new Vector2(0.04f, 1f);
        valueRect.anchorMax = new Vector2(0.96f, 1f);
        valueRect.pivot = new Vector2(0.5f, 1f);
        valueRect.anchoredPosition = new Vector2(0f, -labelHeight);
        valueRect.sizeDelta = new Vector2(0f, height - labelHeight);
        valueText.alignment = TextAnchor.UpperCenter;
        valueText.horizontalOverflow = HorizontalWrapMode.Wrap;
        valueText.verticalOverflow = VerticalWrapMode.Overflow;
        if (valueText.GetComponent<FixVerticalAlign>() is { } align) Object.DestroyImmediate(align);
    }

    /// <summary>New choices for a left/right row (the Lobby choices follow the Connection), this one picked.</summary>
    public void SetChoices(GameObject row, string[] options, int index) {
        var r = RowOf(row);
        if (!r.Choice) return;
        r.Choice!.SetOptionList(options);
        r.Choice.SetOptionTo(Mathf.Clamp(index, 0, options.Length - 1));
    }

    /// <summary>A row's label (a line's text).</summary>
    public void SetLabel(GameObject row, string label) {
        var r = RowOf(row);
        r.Label = label;
        SetLabel(row, label, r.Selectable || (r.Value && r.Value!.text.Trim().Length > 0));
    }

    /// <summary>Moves the selection to this row (Back on the waiting room selects Leave).</summary>
    public void Select(GameObject row) {
        var r = RowOf(row);
        if (r.Selectable && EventSystem.current) EventSystem.current.SetSelectedGameObject(r.Selectable!.gameObject);
    }

    /// <summary>Shows or hides a row (navigation skips hidden rows).</summary>
    public void SetVisible(GameObject row, bool visible) {
        if (row.activeSelf == visible) return;
        row.SetActive(visible);
        Relink();
    }

    /// <summary>A row that cannot be used now is dimmed and skipped by navigation.</summary>
    public void SetInteractable(GameObject row, bool interactable) {
        var r = RowOf(row);
        if (!r.Selectable || r.Selectable!.interactable == interactable) return;
        r.Selectable.interactable = interactable;
        (row.GetComponent<CanvasGroup>() ?? row.AddComponent<CanvasGroup>()).alpha = interactable ? 1f : 0.5f;
        Relink();
    }

    public void SetMessage(string text) {
        if (_message) _message.text = text.Replace("\n", " ");
    }

    /// <summary>The message line's text (the probe reads it).</summary>
    public string Message => _message.text;

    /// <summary>What Back, Esc and B do on this screen.</summary>
    public void SetBack(Action onBack) => _onBack = onBack;

    /// <summary>Hides the Back button (the waiting room is left by its Leave row; Esc and B still do the back action).</summary>
    public void HideBackButton() {
        _back.gameObject.SetActive(false);
        Relink();
    }

    /// <summary>Removes every row (a list that is rebuilt, like the public games).</summary>
    public void Clear() {
        foreach (var row in _rows) Object.Destroy(row.Root);
        _rows.Clear();
        Relink();
    }

    public void Remove(GameObject row) {
        _rows.Remove(RowOf(row));
        Object.Destroy(row);
        Relink();
    }

    public IEnumerator Show() {
        Active = this;
        Shown = true;
        Relink();
        // the game highlights a screen's first row only when nothing is selected
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        yield return UIManager.instance.ShowMenu(_screen);
    }

    public IEnumerator Hide() {
        Shown = false;
        yield return UIManager.instance.HideMenu(_screen);
    }

    /// <summary>Hidden at once (entering the game).</summary>
    public void HideInstant() {
        if (!Shown) return;
        Shown = false;
        UIManager.instance.HideMenuInstant(_screen);
    }

    public void Destroy() {
        if (Active == this) Active = null;
        if (_screen) Object.Destroy(_screen.gameObject);
    }

    // For the probe: the rows as a player sees them, and what a press does.

    public IEnumerable<(string Label, string Value, bool Selected, bool Interactable)> Rows() {
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        foreach (var row in _rows.Where(r => r.Root.activeSelf)) {
            // the game's FixVerticalAlign ends a value with a line break
            var value = (row.Field ? row.Field!.text : row.Value ? row.Value!.text : "").TrimEnd();
            var isSelected = selected != null && row.Selectable &&
                             (selected == row.Selectable!.gameObject || row.Field && selected == row.Field!.gameObject);
            yield return (row.Label, value, isSelected, row.Selectable && row.Selectable!.interactable);
        }
    }

    public bool Pick(string label) {
        if (label == "Back") {
            Back();
            return true;
        }

        var row = _rows.FirstOrDefault(r => r.Root.activeSelf && r.Label == label && r.Selectable);
        if (row == null || !row.Selectable!.interactable) return false;
        ExecuteEvents.Execute(row.Selectable.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        return true;
    }

    public bool Set(string label, string value) {
        var row = _rows.FirstOrDefault(r => r.Root.activeSelf && r.Label == label);
        if (row?.Field) {
            row.Field!.text = value; // as typed: the row's onChange runs
            Display(row, value);
            return true;
        }

        if (row?.Choice && int.TryParse(value, out var index) && index >= 0 && index < row.Choice!.optionList.Length) {
            row.Choice.SetOptionTo(index);
            return true;
        }

        return false;
    }

    public void Back() => _onBack?.Invoke();

    /// <summary>
    /// Esc or B on a row: Back with the game's cancel sound, except for the Esc that just ended typing in a text row
    /// (it reaches the row the typing gave the selection back to).
    /// </summary>
    internal void CancelKey() {
        if (Time.frameCount - _editEndFrame <= 1) return;
        if (UIManager.instance && UIManager.instance.uiAudioPlayer) UIManager.instance.uiAudioPlayer.PlayCancel();
        Back();
    }

    private GameObject NewRow(GameObject template, string label) {
        var root = Object.Instantiate(template, _content);
        root.name = label;
        root.SetActive(true);
        return root;
    }

    private GameObject Add(Row row) {
        _rows.Add(row);
        Relink();
        return row.Root;
    }

    private Row RowOf(GameObject root) =>
        _rows.FirstOrDefault(r => r.Root == root) ?? throw new ArgumentException($"{root.name} is not a row of {Title}");

    /// <summary>Up and down through the rows that can be used, then Back, round again; the first is the default.</summary>
    private void Relink() {
        var order = _rows.Where(r => r.Root.activeSelf && r.Selectable && r.Selectable!.interactable)
            .Select(r => r.Selectable!).ToList();
        if (_back.gameObject.activeSelf) order.Add(_back);
        for (var i = 0; i < order.Count; i++) {
            order[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = order[(i - 1 + order.Count) % order.Count],
                selectOnDown = order[(i + 1) % order.Count]
            };
        }

        _screen.defaultHighlight = order[0];
        // a selected row that was hidden or switched off: the selection goes to the first that can be used
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (Shown && selected && selected!.transform.IsChildOf(_screen.transform) &&
            !order.Any(s => s.gameObject == selected) && _rows.All(r => !r.Field || r.Field!.gameObject != selected)) {
            EventSystem.current!.SetSelectedGameObject(order[0].gameObject);
        }
    }

    private void MakeButton(MenuButton button, Action onSubmit) {
        button.OnSubmitPressed = new UnityEvent();
        button.OnSubmitPressed.AddListener(() => onSubmit());
        var trigger = button.GetComponent<EventTrigger>();
        if (trigger) trigger.triggers = [];
        // no deselect on press: the selection stays for a controller (the game's Proceed buttons drop it)
        button.buttonType = MenuButton.MenuButtonType.Activate;
        MakeCancel(button);
    }

    private void MakeCancel(MenuSelectable selectable) {
        selectable.cancelAction = CancelAction.DoNothing;
        var back = selectable.GetComponent<BackOnCancel>() ?? selectable.gameObject.AddComponent<BackOnCancel>();
        back.Screen = this;
    }

    private static void SetLabel(GameObject root, string label, bool withValue) {
        var text = root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name is "Menu Option Label" or "Label");
        // the game's option labels end in a colon ("Camera Shake:")
        if (text) text!.text = MenuChoices.DisplayLabel(label) + (withValue ? "：" : "");
    }

    private static void StripLocalisation(GameObject root) {
        foreach (var part in root.GetComponentsInChildren<AutoLocalizeTextUI>(true)) Object.DestroyImmediate(part);
        Resources.FontManager.ApplyUiFont(root);
    }

    private static void MonoBehaviourUtilSelectNextFrame(GameObject target) =>
        SSMP.Util.MonoBehaviourUtil.Instance.StartCoroutine(SelectNextFrame(target));

    private static IEnumerator SelectNextFrame(GameObject target) {
        yield return null;
        if (target && EventSystem.current) EventSystem.current.SetSelectedGameObject(target);
    }

    /// <summary>Esc and B on a row: the screen's Back, with the game's cancel sound.</summary>
    private sealed class BackOnCancel : MonoBehaviour, ICancelHandler {
        public GameScreen? Screen;

        public void OnCancel(BaseEventData eventData) => Screen?.CancelKey();
    }

    /// <summary>A left/right row's choice, reported when it changes (the game's row only tells a menu setting).</summary>
    private sealed class ChoiceWatch : MonoBehaviour {
        public MenuOptionHorizontal? Choice;
        public int Last;
        public Action<int>? OnChange;

        private void Update() {
            if (!Choice || Choice!.selectedOptionIndex == Last) return;
            Last = Choice.selectedOptionIndex;
            OnChange?.Invoke(Last);
        }
    }
}
