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

// Built only in a disposable game copy. Exercise the game's own submit/move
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

    private IEnumerator Navigate() {
        var until = Time.realtimeSinceStartup + 55;
        GameObject initial;
        while (!Visible(initial = GameObject.Find("StartMultiplayerButton")) || !EventSystem.current ||
               !initial.GetComponent<Selectable>().IsInteractable() || !Labels(initial).Any(s => s == "多人游戏")) {
            if (Time.realtimeSinceStartup > until) throw new Exception("Multiplayer button not ready");
            yield return null;
        }
        var cap = AccessTools.TypeByName("SSMP.CoopLimit").GetField("Total").GetRawConstantValue();
        Record("READY StartMultiplayerButton players=" + cap);
        Submit(initial);
        var path = new[] {
            ("Multiplayer", "多人游戏", "Host a Game", new[]{"用户名：", "角色皮肤：", "创建房间", "加入房间"}),
            ("Host a Game", "创建房间", "Back", new[]{"连接方式：", "房间可见性：", "创建"}),
            ("Multiplayer", "多人游戏", "Join a Game", new[]{"创建房间", "加入房间"}),
            ("Join a Game", "加入房间", "Join by IP", new[]{"邀请码：", "加入", "IP 直连"}),
            ("Join by IP", "IP 直连", "Back", new[]{"服务器地址：", "端口：", "26960", "加入"}),
            ("Join a Game", "加入房间", "Back", new[]{"加入", "IP 直连"}),
            ("Multiplayer", "多人游戏", "", new[]{"用户名：", "创建房间", "加入房间"})
        };
        GameObject previous = null;
        foreach (var (name, title, next, expected) in path) {
            until = Time.realtimeSinceStartup + 10;
            GameObject screen;
            while (!Visible(screen = GameObject.Find("Silkbound " + name)) || Visible(previous) ||
                   screen.transform.Find("Title").GetComponent<Text>().text.Trim() != title ||
                   expected.Except(Labels(screen)).Any()) {
                if (Time.realtimeSinceStartup > until) throw new Exception("Expected " + title + ", saw " +
                    (screen ? string.Join(" | ", Labels(screen)) : "no active screen"));
                yield return null;
            }
            Record("VIEW " + name + " -> " + string.Join(" | ", Labels(screen)));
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
        var dress = GameObject.Find("Silkbound Multiplayer/Content/Dress").GetComponentInChildren<MenuOptionHorizontal>();
        if (!Labels(dress.gameObject).Any(s => s == "红色")) throw new Exception("Expected default red dress");
        EventSystem.current.SetSelectedGameObject(dress.gameObject);
        Record("ACTION dress move right");
        ExecuteEvents.Execute(dress.gameObject, new AxisEventData(EventSystem.current) {
            moveDir = MoveDirection.Right, moveVector = Vector2.right
        }, ExecuteEvents.moveHandler);
        until = Time.realtimeSinceStartup + 4;
        while (!Labels(dress.gameObject).Any(s => s == "橙色")) {
            if (Time.realtimeSinceStartup > until) throw new Exception("Choice did not turn orange");
            yield return null;
        }
        yield return null;
        Record("VIEW Dress -> 橙色");
    }
}
