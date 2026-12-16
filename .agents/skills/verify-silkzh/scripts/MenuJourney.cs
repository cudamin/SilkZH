using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Built only in a disposable game copy. Exercise the game's own submit
// handlers. Keep this journey separate from Probe.cs's synthetic fixtures.
[BepInPlugin("local.silkzh.journey", "SilkZH menu journey", "1.0.0")]
[BepInDependency("silkbound.ssmp")]
public sealed class MenuJourney : BaseUnityPlugin {
    private static int checks;
    private bool ready;

    // BepInEx may still have buffered lines when the game exits in batch mode.
    private void Record(string message) {
        File.AppendAllText(Path.Combine(Paths.GameRootPath, "menu-journey.txt"), message + Environment.NewLine);
        Logger.LogInfo(message);
    }

    private static bool LocalConfig(ref string __result) {
        __result = Path.Combine(Paths.GameRootPath, "LocalMenuTest");
        return false;
    }

    private static bool Offline(ref Task<bool?> __result) {
        ++checks;
        __result = Task.FromResult<bool?>(false);
        return false;
    }

    private void Awake() {
        if (!File.Exists(Path.Combine(Paths.GameRootPath, ".silkzh-journey"))) return;
        var patch = new Harmony("local.silkzh.journey");
        patch.Patch(AccessTools.Method("SSMP.Util.FileUtil:GetConfigPath"),
            prefix: new HarmonyMethod(typeof(MenuJourney), nameof(LocalConfig)));
        patch.Patch(AccessTools.Method("SSMP.Networking.Matchmaking.MmsClient:ProbeMatchmakingCompatibilityAsync"),
            prefix: new HarmonyMethod(typeof(MenuJourney), nameof(Offline)));
        ready = true;
    }

    private IEnumerator Start() {
        if (!ready) yield break;
        var steps = Navigate();
        while (true) {
            try {
                if (!steps.MoveNext()) break;
            } catch (Exception e) {
                Record("FAIL " + e.Message);
                Logger.LogError(e);
                Application.Quit(1);
                yield break;
            }
            yield return steps.Current;
        }
        Record("PASS menu-navigation");
        Application.Quit(0);
    }

    private static bool Visible(GameObject obj) => obj && obj.activeInHierarchy &&
        obj.GetComponentsInParent<CanvasGroup>().All(g => g.alpha > .95f);

    // GameScreen dims unavailable matchmaking rows to 0.5. They remain readable.
    private static string[] Labels(GameObject root) => root.GetComponentsInChildren<Text>()
        .Where(t => t.enabled && t.GetComponentsInParent<CanvasGroup>().All(g => g.alpha >= .49f))
        .Select(t => t.text.Trim()).Where(s => s.Length > 0).ToArray();

    private void Submit(GameObject button) {
        var control = button.GetComponent<Selectable>();
        if (!Visible(button) || !control || !control.IsInteractable()) throw new Exception("Unavailable: " + button.name);
        EventSystem.current.SetSelectedGameObject(button);
        Record("ACTION submit " + button.name + " " + string.Join(" | ", Labels(button)));
        if (!ExecuteEvents.Execute(button, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler))
            throw new Exception("No submit handler: " + button.name);
    }

    // Batch mode has no back buffer to screenshot. Render the active menu cameras
    // into a temporary target and restore the cameras before the next UI action.
    private void CaptureMenu(GameObject page, string filename) {
        var canvas = page.GetComponentInParent<Canvas>().rootCanvas;
        var mode = canvas.renderMode;
        var original = canvas.worldCamera;
        var depth = canvas.planeDistance;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        Camera overlay = null;
        try {
            RenderTexture.active = target;
            GL.Clear(true, true, Color.black);
            var cameras = Camera.allCameras.Where(c => c && !c.targetTexture).OrderBy(c => c.depth).ToList();
            if (mode == RenderMode.ScreenSpaceOverlay) {
                overlay = new GameObject("Menu proof").AddComponent<Camera>();
                overlay.enabled = false;
                overlay.cullingMask = 1 << canvas.gameObject.layer;
                overlay.clearFlags = CameraClearFlags.Depth;
                overlay.orthographic = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = overlay;
                canvas.planeDistance = 1;
                cameras.Add(overlay);
            }
            Canvas.ForceUpdateCanvases();
            foreach (var cam in cameras) {
                try {
                    cam.targetTexture = target;
                    cam.Render();
                } finally { cam.targetTexture = null; }
            }
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Paths.GameRootPath,filename), image.EncodeToPNG());
        } finally {
            if (overlay) {
                canvas.worldCamera = original;
                canvas.planeDistance = depth;
                canvas.renderMode = mode;
                Destroy(overlay.gameObject);
            }
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
        }
    }

    private void MoveChoice(GameObject screen, string key, bool right) {
        var control = screen.transform.Find("Content/" + key).GetComponentInChildren<MenuOptionHorizontal>();
        if (!control || !Visible(control.gameObject) || !control.IsInteractable()) throw new Exception("Cannot move " + key);
        EventSystem.current.SetSelectedGameObject(control.gameObject);
        if (!ExecuteEvents.Execute(control.gameObject, new AxisEventData(EventSystem.current) {
            moveDir = right ? MoveDirection.Right : MoveDirection.Left, moveVector = right ? Vector2.right : Vector2.left
        }, ExecuteEvents.moveHandler)) throw new Exception("Missing option move handler for " + key);
    }

    private IEnumerator Navigate() {
        var until = Time.realtimeSinceStartup + 210;
        GameObject initial;
        while (!Visible(initial = GameObject.Find("StartMultiplayerButton")) || !EventSystem.current ||
               !initial.GetComponent<Selectable>().IsInteractable() || !Labels(initial).Any(s => s == "多人游戏")) {
            if (Time.realtimeSinceStartup > until) throw new Exception("Multiplayer button not ready");
            yield return null;
        }
        var cap = (int)AccessTools.TypeByName("SSMP.CoopLimit").GetField("Total").GetRawConstantValue();
        var restart = File.ReadAllText(Path.Combine(Paths.GameRootPath, ".silkzh-journey")) == "restart";
        Record("READY StartMultiplayerButton players=" + cap);
        yield return new WaitForSecondsRealtime(.5f);
        CaptureMenu(initial, "native-title.png");
        yield return null;
        Submit(initial);
        var path = new[] {
            ("Multiplayer", "多人游戏", "Party View", new[]{"用户名：", "入房时自动分配造型，每人独占一款", "创建房间", "加入房间", "同行设置"}),
            ("Party View", "同行设置", "Back", new[]{"队友身影：", "动态淡化", "队友特效：", "首领战队友：", "仅留名字", restart ? "完整" : "简化"}),
            ("Multiplayer", "多人游戏", "Party View", new[]{"创建房间", "加入房间", "同行设置"}),
            ("Party View", "同行设置", "Back", new[]{"队友身影：", "动态淡化", "队友特效：", "首领战队友：", "仅留名字", "完整"}),
            ("Multiplayer", "多人游戏", "Host a Game", new[]{"用户名：", "创建房间", "加入房间", "同行设置"}),
            ("Host a Game", "创建房间", "Room Rules", new[]{"连接方式：", "房间可见性：", "房间规则", "创建"}),
            ("Room Rules", "房间规则", "Back", new[]{"玩法预设：", "首领集合：", "首领生命：", "常规加成", "每场救援：", "临时梯子：", "地图标记：",
                restart ? "自由探索" : cap == 5 ? "结伴同行" : "自定义", restart ? "各自行动" : "集合并等待", cap == 5 ? "两次" : "一次"}),
            ("Host a Game", "创建房间", "Back", new[]{"连接方式：", "房间可见性：", "创建"}),
            ("Multiplayer", "多人游戏", "Join a Game", new[]{"创建房间", "加入房间"}),
            ("Join a Game", "加入房间", "Join by IP", new[]{"邀请码：", "加入", "IP 直连"}),
            ("Join by IP", "IP 直连", "Back", new[]{"服务器地址：", "端口：", "26960", "加入"}),
            ("Join a Game", "加入房间", "Back", new[]{"加入", "IP 直连"}),
            ("Multiplayer", "多人游戏", "", new[]{"用户名：", "创建房间", "加入房间"})
        };
        GameObject previous = null;
        var viewedEffects = false;
        foreach (var (name, title, next, expected) in path) {
            until = Time.realtimeSinceStartup + 20;
            GameObject screen;
            while (!Visible(screen = GameObject.Find("Silkbound " + name)) || Visible(previous) ||
                   screen.transform.Find("Title").GetComponent<Text>().text.Trim() != title ||
                   expected.Except(Labels(screen)).Any()) {
                if (Time.realtimeSinceStartup > until) throw new Exception("Expected " + title + ", saw " +
                    (screen ? string.Join(" | ", Labels(screen)) : "no active screen"));
                yield return null;
            }
            // Wait for GoRoutine to return focus before Submit can set it itself.
            if (previous && (previous.name == "Silkbound Party View" || previous.name == "Silkbound Room Rules")) {
                var button = screen.transform.Find("Content/" + previous.name.Substring("Silkbound ".Length))
                    .GetComponentInChildren<MenuButton>();
                while (EventSystem.current.currentSelectedGameObject != button.gameObject) {
                    if (Time.realtimeSinceStartup > until) throw new Exception("Return focus lost from " + previous.name);
                    yield return null;
                }
            }
            Record("VIEW " + name + " -> " + string.Join(" | ", Labels(screen)));
            if (name == "Party View" || name == "Room Rules") {
                yield return new WaitForSecondsRealtime(.5f);
                var personal = name == "Party View";
                CaptureMenu(screen, personal ? "party-view.png" : "room-rules.png");
                yield return null;
                if (personal) {
                    if (screen.transform.Find("Content/Party Panel") || screen.transform.Find("Content/Party Signals") ||
                        Labels(screen).Any(s => s == "队伍状态：" || s == "同行标记："))
                        throw new Exception("Removed party controls are still present");
                    var fade = screen.transform.Find("Content/Party Fade").GetComponentInChildren<MenuOptionHorizontal>();
                    var effects = screen.transform.Find("Content/Party Effects").GetComponentInChildren<MenuOptionHorizontal>();
                    var boss = screen.transform.Find("Content/Party Boss").GetComponentInChildren<MenuOptionHorizontal>();
                    if (fade.navigation.selectOnDown != effects || effects.navigation.selectOnDown != boss ||
                        boss.navigation.selectOnDown !=
                        screen.transform.Find("Controls/ApplyButton").GetComponentInChildren<MenuButton>())
                        throw new Exception("Cannot navigate from fade to effects and back");
                    if (boss.optionText.text.Trim() != "仅留名字")
                        throw new Exception("Boss fight should hide peers by default");
                    if (!viewedEffects && !restart) {
                        MoveChoice(screen, "Party Effects", true);
                        yield return new WaitForSecondsRealtime(.4f);
                        MoveChoice(screen, "Party Boss", true);
                        yield return new WaitForSecondsRealtime(.4f);
                        if (boss.optionText.text.Trim() != "保持显示")
                            throw new Exception("Boss hide choice did not change");
                        MoveChoice(screen, "Party Boss", false);
                        yield return new WaitForSecondsRealtime(.4f);
                        if (boss.optionText.text.Trim() != "仅留名字")
                            throw new Exception("Boss hide choice did not return");
                    }
                    if (effects.optionText.text.Trim() != "完整") throw new Exception("Party Effects did not persist");
                    Record(viewedEffects ? "PASS Party Effects reopened" : "PASS Party Effects full and no retired controls");
                    viewedEffects = true;
                } else {
                    MoveChoice(screen, "Scaling", true);
                    yield return new WaitForSecondsRealtime(.4f);
                    var detail = Labels(screen).FirstOrDefault(x => x.Contains("参战人数") && x.Contains("1.7"));
                    if (detail == null || !detail.Contains("3.3") ||
                        (cap == 4 ? detail.Contains("五人") || detail.Contains("4 倍") : !detail.Contains("4 倍")))
                        throw new Exception("Scaling description does not match room capacity: " + detail);
                    MoveChoice(screen, "Scaling", false);
                    yield return new WaitForSecondsRealtime(.4f);
                    if (expected.Except(Labels(screen)).Any()) throw new Exception("Scaling toggle changed unrelated rules");

                    // A host can have a saved fixed override and a dormant dynamic preference.
                    var local = BepInEx.Bootstrap.Chainloader.PluginInfos["silkbound.ssmp"].Instance;
                    var options = Field(Call(Field(Field(local, "_gameManager"), "_uiManager"), "GameStyleMenu"), "_options");
                    var host = Field(options, "_host");
                    var fixedHp = AccessTools.Property(host.GetType(), "BossHealthFixed");
                    var dynamicHp = AccessTools.Property(host.GetType(), "DynamicDifficulty");
                    var scaling = screen.transform.Find("Content/Scaling").gameObject;
                    foreach (var dynamicOn in new[] { true, false }) {
                        fixedHp.SetValue(host, (byte)200);
                        dynamicHp.SetValue(host, dynamicOn);
                        Call(options, "Refresh");
                        yield return new WaitForSecondsRealtime(.4f);
                        if (!Labels(scaling).Any(x => x.Contains("固定") && x.Contains("200%")))
                            throw new Exception("Fixed override missing from scaling row: " + string.Join(" | ", Labels(scaling)));
                        MoveChoice(screen, "Scaling", false);
                        yield return new WaitForSecondsRealtime(.4f);
                        if ((byte)fixedHp.GetValue(host) != 0 || !(bool)dynamicHp.GetValue(host) || !Labels(scaling).Any(x => x == "参战人数"))
                            throw new Exception("Explicit dynamic choice left a fixed override active");
                        MoveChoice(screen, "Scaling", false);
                        yield return new WaitForSecondsRealtime(.4f);
                        if (expected.Except(Labels(screen)).Any() || (bool)dynamicHp.GetValue(host))
                            throw new Exception("Could not return from fixed override to regular scaling");
                    }
                    if (cap == 5) {
                        MoveChoice(screen, "Play Style", restart);
                        yield return new WaitForSecondsRealtime(.4f);
                        var style = restart ? "结伴同行" : "自由探索";
                        var assembly = restart ? "集合并等待" : "各自行动";
                        if (!Labels(screen).Any(s => s == style) || !Labels(screen).Any(s => s == assembly))
                            throw new Exception("Could not switch to " + style);
                        Record(restart ? "PASS preset B after restart then A" : "PASS preset A to B");
                    }
                }
            }
            if (next == "Host a Game" || name == "Host a Game") {
                yield return new WaitForSecondsRealtime(.5f);
                CaptureMenu(screen, name == "Multiplayer" ? "multiplayer.png" : "host.png");
                yield return null;
            }
            if (name == "Host a Game" || name == "Join a Game") {
                var offlineRow = screen.transform.Find(name == "Host a Game" ? "Content/Host" : "Content/Join");
                if (offlineRow.GetComponentInChildren<MenuButton>().IsInteractable())
                    throw new Exception("Offline matchmaking should be disabled");
            }
            if (next == "") break;
            var row = screen.transform.Find(next == "Back" ? "Controls/ApplyButton" : "Content/" + next);
            Submit(row.GetComponentInChildren<MenuButton>().gameObject);
            previous = screen;
        }
        if (checks == 0) throw new Exception("MMS boundary was not exercised");
        Record("MMS offline responses=" + checks);
        var content = GameObject.Find("Silkbound Multiplayer/Content").transform;
        var dress = content.Find("Dress").gameObject;
        var nameButton = content.Find("Name").GetComponentInChildren<MenuButton>();
        if (dress.GetComponentInChildren<Selectable>(true) ||
            !Labels(dress).Any(label => label == "入房时自动分配造型，每人独占一款") ||
            nameButton.navigation.selectOnDown != content.Find("Host a Game").GetComponentInChildren<MenuButton>())
            throw new Exception("The automatic outfit note should be visible and skipped in navigation");
        Record("PASS automatic outfit note and navigation");

        object Field(object owner, string key) => AccessTools.Field(owner.GetType(), key).GetValue(owner);
        object Call(object owner, string key, params object[] args) => AccessTools.Method(owner.GetType(), key).Invoke(owner, args);
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["silkbound.ssmp"].Instance;
        var ui = Field(Field(plugin, "_gameManager"), "_uiManager");
        var multiplayer = Call(ui, "GameStyleMenu");
        var connect = Field(multiplayer, "_connect");
        var panel = AccessTools.Property(connect.GetType(), "WaitingRoom").GetValue(connect);
        var roster = new[] {
            "小黄蜂", "织梦者A5", "小骑士2", "驿站铃", "一二三四五六七八九十一二三四五六七八九十"
        };
        foreach (var count in new[] { 3, cap }) {
            Call(panel, "Show", true);
            Call(panel, "SetRoster", (object)roster.Take(count).ToArray(), (byte)248);
            yield return (IEnumerator)Call(multiplayer, "ShowWaitingRoom");
            yield return new WaitForSecondsRealtime(.5f);
            var page = GameObject.Find("Silkbound Waiting Room");
            if (!page || !Visible(page)) throw new Exception("Waiting room did not open for its roster screenshot");
            Record($"VIEW Waiting Room fixture -> {count} players");
            CaptureMenu(page, count == 3 ? "waiting-room-3.png" : "waiting-room-full.png");
        }
        Call(panel, "Hide");
        yield return new WaitForSecondsRealtime(.5f);
    }
}
