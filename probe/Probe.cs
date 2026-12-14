using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMProOld;

[BepInPlugin("local.zh.test", "Local menu verification", "1.0.0")]
[BepInDependency("silkbound.ssmp")]
public class Probe : BaseUnityPlugin {
    private static string Results => System.IO.Path.Combine(Paths.GameRootPath, "probe-results.txt");
    private static void Note(string message) => System.IO.File.AppendAllText(Results, message + Environment.NewLine);
    private static bool LocalSettings(ref string __result) {
        __result = System.IO.Path.Combine(Paths.GameRootPath,"LocalMenuTest");
        return false;
    }
    private void Awake() {
        System.IO.File.WriteAllText(Results, "Local menu checks\n");
        var harmony = new Harmony("local.zh.test");
        harmony.Patch(AccessTools.Method("SSMP.Util.FileUtil:GetConfigPath"), new HarmonyMethod(typeof(Probe),nameof(LocalSettings)));
    }
    private static object Call(object o, string method, params object[] values) => AccessTools.Method(o.GetType(), method).Invoke(o, values);
    private static object Field(object o, string name) => AccessTools.Field(o.GetType(), name).GetValue(o);
    private static object Get(object o, string name) => AccessTools.Property(o.GetType(), name).GetValue(o);
    private void Check(bool value, string test) {
        if (!value) throw new Exception("Failed: " + test);
        Note("PASS " + test);
        Logger.LogInfo("PASS " + test);
    }
    private void Update() {
        if (Time.realtimeSinceStartup > 65) Application.Quit(3);
    }
    private IEnumerator Start() {
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["silkbound.ssmp"].Instance;
        while (Field(plugin, "_gameManager") == null) yield return null;
        yield return new WaitForSecondsRealtime(2f);
        try { Verify(plugin); Note("ALL PROBES PASSED"); Logger.LogInfo("ALL PROBES PASSED"); }
        catch (Exception e) { Note(e.ToString()); Logger.LogError(e); Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit(0);
    }

    private void VerifyPatrol(Assembly asm) {
        var patrolType = asm.GetType("SSMP.Game.Client.Entity.RoomPatrol", true);
        var tryPlace = AccessTools.Method(patrolType, "TryPlace");
        var patrol = Activator.CreateInstance(patrolType, true);
        int terrain = LayerMask.NameToLayer("Terrain");
        Check(terrain >= 0, "patrol Terrain layer");
        var root = new GameObject("LocalPatrolTest");
        root.transform.position = new Vector3(724f, 506f, 0f);
        GameObject Box(string name, float x, float y, float w, float h, int layer) {
            var obj = new GameObject(name) { layer = layer };
            obj.transform.SetParent(root.transform, false);
            obj.transform.localPosition = new Vector3(x, y, 0f);
            obj.AddComponent<BoxCollider2D>().size = new Vector2(w, h);
            return obj;
        }
        void Placement(bool grounded, ushort id, int direction, string label) {
            Physics2D.SyncTransforms();
            object[] args = { new Bounds(root.transform.position, Vector3.one), grounded, 1 << terrain, id, 0f };
            var placed = (bool)tryPlace.Invoke(null, args);
            var offset = (float)args[4];
            Check(placed == (direction != 0) && Math.Sign(offset) == direction, "patrol " + label);
        }
        List<(ushort Source, GameObject Original, GameObject Extra)> Prepare(string scene, GameObject enemy) =>
            (List<(ushort, GameObject, GameObject)>)Call(patrol, "Prepare", scene, new List<GameObject>{ enemy });
        try {
            Placement(true, 2, 0, "no ground, no reinforcement");
            Placement(false, 2, 1, "airborne placement");
            var floor = Box("Ground", 0f, -.8f, 10f, .5f, terrain);
            Placement(true, 2, 1, "flat terrain right");
            Placement(true, 3, -1, "flat terrain left");
            var locate = AccessTools.Method(asm.GetType("SSMP.Game.BossRally"), "FindFloor");
            var origin=(Vector2)root.transform.position;
            var arenas=new[]{new Bounds(root.transform.position+Vector3.right, new Vector3(1,3,1))};
            var landArgs=new object[]{new Bounds(root.transform.position,Vector3.one),origin,origin,origin,arenas,Vector2.zero};
            Check((bool)locate.Invoke(null, landArgs) && ((Vector2)landArgs[5]).x>origin.x+.5f,"boss rally landing inside trigger");
            var danger = Box("Unsafe destination", 1.1f, 0f, .85f, .6f, 0);
            danger.AddComponent<DamageHero>();
            Physics2D.SyncTransforms();
            Check(!(bool)locate.Invoke(null, landArgs),"boss rally avoids damage and out-of-arena landings");
            danger.SetActive(false);
            var wall = Box("Wall", .85f, 0f, .2f, 2f, terrain);
            Placement(true, 2, -1, "blocked route uses opposite side");
            var spikes = Box("Spikes", -1.65f, -.4f, .7f, .25f, 0);
            spikes.AddComponent<DamageHero>();
            Placement(true, 2, 0, "wall and damaging ground reject both sides");
            wall.SetActive(false);
            Placement(true, 3, 1, "avoid damaging ground");
            spikes.SetActive(false);

            // This registry entry is an ordinary enemy without an FSM filter. Suppress
            // the game's normal enemy callbacks on the temporary components below.
            var enemy = Box("Judge Child", 0f, 0f, 1f, 1f, 0);
            enemy.AddComponent<Rigidbody2D>().gravityScale = 1f;
            enemy.AddComponent<ProbeDeathEffects>();
            var health = enemy.AddComponent<ProbeHealth>();
            health.hp = 9;
            Physics2D.SyncTransforms();
            Check(Prepare("Boss_Arena", enemy).Count == 0 && health.hp == 9, "patrol excludes scripted room");
            var extras = Prepare("Tut_02", enemy);
            Check(health.hp == 14, "patrol 9 HP rounds up to 14");
            Check(extras.Count == 1 && extras[0].Original == enemy && extras[0].Extra.activeSelf &&
                  extras[0].Extra.GetComponent<HealthManager>().hp == 14 &&
                  Mathf.Abs(extras[0].Extra.transform.position.x - enemy.transform.position.x) > 1f,
                  "patrol active partner inherits HP and has separate position");
            Check(Prepare("Tut_02", enemy).Count == 0 && health.hp == 14, "patrol repeated preparation does not stack");
            Call(patrol, "Clear");
            Check(!extras[0].Extra.activeSelf && health.hp == 9, "patrol clear removes partner and restores health");
            patrolType.GetProperty("DoubleHealth").SetValue(patrol,true);
            var twice = Prepare("Tut_02", enemy);
            Check(health.hp==18 && twice.Single().Extra.GetComponent<HealthManager>().hp==18,"patrol x2 includes reinforcements");
            Call(patrol,"Clear");
            floor.SetActive(false);
            Physics2D.SyncTransforms();
            var blocked = Prepare("Tut_02", enemy);
            Check(blocked.Count == 1 && blocked[0].Source == extras[0].Source && !blocked[0].Extra.activeSelf,
                  "patrol blocked partner keeps stable inactive slot");
            health.hp = 3;
            Call(patrol, "Clear");
            Check(health.hp == 3, "patrol clear preserves damage");
        } finally {
            Call(patrol, "Clear");
            root.SetActive(false);
            Destroy(root);
        }
    }

    private void Verify(BaseUnityPlugin plugin) {
        var asm = plugin.GetType().Assembly;
        Check(((string)AccessTools.Method("SSMP.Util.FileUtil:GetConfigPath").Invoke(null,null)).EndsWith("LocalMenuTest"),"isolated configuration");
        VerifyPatrol(asm);
        var skins = Activator.CreateInstance(asm.GetType("SSMP.Game.Client.Skin.SkinManager",true));
        var hue = AccessTools.Method(asm.GetType("SSMP.Game.Client.Skin.DressColors"), "Hue");
        var mock = new GameObject("Mock", typeof(MeshRenderer));
        var hues = new HashSet<float>();
        Check(asm.GetType("SSMP.Game.Client.Skin.OutfitAccessory")==null && asm.GetType("SSMP.Game.Client.Skin.OutfitArt")==null,"no accessory components in plugin");
        for (byte id = 248; id <= 252; ++id) {
            Call(skins,"UpdatePlayerSkin",mock,id);
            Check(hues.Add((float)hue.Invoke(null,new object[]{id})) && mock.transform.childCount==0, "colour only " + id);
        }
        Call(skins,"UpdatePlayerSkin",mock,(byte)0);
        Check(mock.transform.childCount==0,"reset to default without attachments");
        var peer = new GameObject("MockPeer",typeof(BoxCollider2D),typeof(MeshFilter),typeof(MeshRenderer),typeof(tk2dSprite));
        var spriteBody = peer.GetComponent<tk2dSprite>();
        var example = Resources.FindObjectsOfTypeAll<tk2dSprite>().FirstOrDefault(s=>s && s.Collection && s.spriteId >= 0);
        if (example) spriteBody.SetSprite(example.Collection,example.spriteId);
        var component = peer.AddComponent(asm.GetType("SSMP.Game.Client.PeerOverlap"));
        spriteBody.color = new Color(.25f,.5f,.25f,.8f);
        Call(skins,"UpdatePlayerSkin",peer,(byte)249);
        var localBox=peer.GetComponent<BoxCollider2D>().bounds;
        Call(component,"Apply",localBox,.25f);
        Check(Mathf.Abs(spriteBody.color.a-.192f)<.005f && Mathf.Abs(spriteBody.color.r-.25f)<.005f && peer.transform.childCount==0,"overlap fades remote body, preserving tint without attachments");
        Call(component,"Apply",new Bounds(Vector3.one*10f,Vector3.one),.25f);
        Check(Mathf.Abs(spriteBody.color.a-.8f)<.005f,"separation restores original alpha");
        Call(component,"Apply",localBox,.25f);
        peer.SetActive(false);
        Check(Mathf.Abs(spriteBody.color.a-.8f)<.005f,"pooled peer restored");
        Destroy(peer);
        var guideType = asm.GetType("SSMP.Game.Client.PartyGuide");
        var guide = Activator.CreateInstance(guideType, true);
        Call(guide,"ShowArrow",new Vector2(Screen.width*.5f,Screen.height*.5f));
        for (ushort id=1;id<=4;id++) Call(guide,"ShowRadar",id,"小黄蜂",new Vector2(10*id,-2*id));
        var overlay=(RectTransform)Field(guide,"_root");
        Check(overlay.Find("Self Arrow").gameObject.activeSelf && overlay.Find("Party Radar/Name 1").GetComponent<Text>().text == "#1 小黄蜂" && overlay.Find("Party Radar/Peer 4"), "local arrow and 4 radar peers");
        Canvas.ForceUpdateCanvases();
        foreach(var target in new[]{"Self Arrow", "Party Radar"}) {
            var drawn = overlay.Find(target).GetComponent<CanvasRenderer>().GetMesh();
            Check(drawn && drawn.vertexCount>0, "rendered geometry " + target);
        }
        var label = (Text)AccessTools.Method(guideType,"CreateMapLabel").Invoke(null,new object[]{mock.transform,(ushort)2,"小骑士"});
        Check(label.text == "#2 小骑士" && label.font.HasCharacter('骑'), "map player ID and name");
        Call(guide,"Remove",(ushort)1);
        Call(guide,"Clear");
        Check(!overlay.gameObject.activeSelf,"remove guide");
        var serverSettings = Activator.CreateInstance(asm.GetType("SSMP.Game.Settings.ServerSettings"));
        Check((bool)Get(serverSettings,"AlwaysShowMapIcons"), "map default");
        var cap = (int)asm.GetType("SSMP.CoopLimit").GetField("Total").GetRawConstantValue();
        var ui = Field(Field(plugin, "_gameManager"), "_uiManager");
        var menu = Call(ui, "GameStyleMenu");
        Check(menu != null, "GameStyleMenu");
        var screen = Field(menu, "_main");
        var names = new[]{"小黄蜂", "织梦者A", "小骑士2", "驿站铃", "一二三四五六七八九十一二三四五六七八九十"}.Take(cap).ToArray();
        var conn = Field(menu, "_connect");
        foreach (var name in names) {
            Call(screen, "Set", "Name", name);
            Check((string)Get(conn, "Name") == name, "Name input: " + name);
        }
        var fields = ((MenuScreen)Field(screen, "_screen")).GetComponentsInChildren<InputField>(true);
        fields[0].ForceLabelUpdate();
        Check(fields[0].textComponent.text == names.Last(), "name row shows all characters");
        Check(fields.Length > 0 && names.All(name => name.All(c => fields[0].textComponent.font.HasCharacter(c) && fields[0].onValidateInput("",0,c) == c)), "IME glyphs and validation");
        var panel = Get(conn, "WaitingRoom");
        Call(panel,"Show",true);
        Call(panel,"SetPlayers",(object)names);
        Call(menu,"RefreshRoom");
        foreach(var key in new[] {"_main", "_host", "_join", "_room"}) {
            var labels = ((MenuScreen)Field(Field(menu,key),"_screen")).GetComponentsInChildren<Text>(true);
            var lines = labels.Where(t => t.text.Any(c => c >= 0x4e00 && c <= 0x9fff)).ToArray();
            Logger.LogInfo(key + " -> " + string.Join(" | ",lines.Select(t => t.text.Replace("\n", " "))));
            Check(lines.Length > 0 && lines.All(t => t.text.Where(c => c >= 0x4e00 && c <= 0x9fff).All(c => t.font.HasCharacter(c))), key + " Chinese glyphs");
            if(key == "_room") Check(names.All(n => lines.Any(t => t.text.Contains(n))) && lines.Any(t=>t.text.Contains($"{cap}/{cap}")), "room roster " + cap);
        }
        var fontType = asm.GetType("SSMP.Ui.Resources.FontManager");
        var root = new GameObject("TestLabel");
        var mesh = root.AddComponent<TextMeshPro>();
        mesh.font = (TMP_FontAsset)fontType.GetField("InGameNameFont").GetValue(null);
        mesh.text = names[0];
        AccessTools.Method(fontType,"RenderWorldLabel").Invoke(null,new object[]{mesh});
        var zh = root.GetComponentInChildren<Text>(true);
        Check(zh != null && zh.text == names[0] && zh.font.HasCharacter('蜂'), "overhead name");
        var line = (string)AccessTools.Method("BossRule.DialogueShare:QuestLine").Invoke(null,new object[]{names[0],"测试",true});
        Check(line.Contains("完成"), "BossRule quest text");
        var hp = (float)AccessTools.Method("BossRule.BossScaling:Multiplier").Invoke(null,new object[]{cap,50,0});
        Check(hp == 1 + 0.5f * (cap-1), "Boss HP x" + hp);
        AccessTools.Method("BossRule.RebindLook:HintFor").Invoke(null,new object[]{root.transform,names[0],null});
        Check(root.transform.Find("Rebind Hint").GetComponentInChildren<Text>(true).text.Contains("救起"), "rescue prompt");
        var packetType = asm.GetType("SSMP.Networking.Packet.Packet");
        VerifyRally(asm,serverSettings,packetType);
        var p = Activator.CreateInstance(packetType);
        var playerType = asm.GetType("SSMP.Networking.Packet.Data.ServerInfo+PlayerInfo");
        byte skin = 248;
        foreach (var name in names) {
            var info = Activator.CreateInstance(playerType);
            playerType.GetProperty("Username").SetValue(info,name);
            playerType.GetProperty("SkinId").SetValue(info,skin++);
            Call(info,"WriteData",p);
        }
        var wire = Activator.CreateInstance(packetType, new object[]{Call(p,"ToArray")});
        skin = 248;
        foreach(var name in names) {
            var info = playerType.GetMethod("ReadData").Invoke(null,new object[]{wire});
            Check((string)Get(info,"Username") == name,"network roundtrip " + name);
            Check((byte)Get(info,"SkinId")==skin++, "skin id roundtrip");
        }
    }

    private void VerifyRally(Assembly asm, object settings, Type packetType) {
        var rally=asm.GetType("SSMP.Game.BossRally",true);
        var catalog=(IDictionary)AccessTools.Field(rally,"Catalog").GetValue(null);
        const string key="defeatedMossMother@Tut_03";
        Check(catalog.Count>=50 && catalog.Contains(key) && (string)Field(catalog[key],"Gate")=="right1", "boss room and entry gate " + catalog.Count);
        foreach(var hook in new[]{"Started","ShutsOnward"}) {
            var target=AccessTools.Method("BossRule.StartGate:"+hook);
            Check(Harmony.GetPatchInfo(target).Owners.Contains("silkbound.ssmp.zh.rally"),"boss hook " + hook);
        }
        object RoundTrip(object value) {
            var packet = Activator.CreateInstance(packetType);
            Call(value,"WriteData",packet);
            var read = Activator.CreateInstance(packetType,new object[]{Call(packet,"ToArray")});
            var copy = Activator.CreateInstance(value.GetType(),true);
            Call(copy,"ReadData",read);
            return copy;
        }
        var notice = Activator.CreateInstance(asm.GetType("SSMP.Game.BossRallyWire+Notice"),true);
        void Set(string name, object value) => AccessTools.Field(notice.GetType(),name).SetValue(notice,value);
        Set("Flag",key); Set("Source",(ushort)3); Set("X",110f); Set("Y",11.55f);
        var bundle = Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data.PacketDataCollection`1").MakeGenericType(notice.GetType()));
        ((IList)Get(bundle,"DataInstances")).Add(notice);
        var received = ((IList)Get(RoundTrip(bundle),"DataInstances"))[0];
        Check((string)Call(received,"ValidScene")=="Tut_03" && (ushort)Field(received,"Source")==3 && (float)Field(received,"Y")==11.55f,"boss rally reliable notice roundtrip");
        Set("X",float.NaN);
        Check(Call(notice,"ValidScene")==null,"boss rally ignores invalid position");
        Set("X",1f); Set("Flag","defeatedMossMother@Menu_Title");
        Check(Call(notice,"ValidScene")==null,"boss rally ignores unlisted destination");
        Check(!(bool)Get(settings,"DoubleMobHealth") && (bool)Get(settings,"RallyAtBoss"),"mob HP and boss rally defaults");
        settings.GetType().GetProperty("DoubleMobHealth").SetValue(settings,true);
        settings.GetType().GetProperty("RallyAtBoss").SetValue(settings,false);
        var update=Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data.ServerSettingsUpdate"));
        update.GetType().GetProperty("ServerSettings").SetValue(update,settings);
        var copySettings=Get(RoundTrip(update),"ServerSettings");
        Check((bool)Get(copySettings,"DoubleMobHealth") && !(bool)Get(copySettings,"RallyAtBoss"),"x2 / rally off network roundtrip");
    }
}

public sealed class ProbeHealth : HealthManager {
    private new void Awake() { }
    private new void OnEnable() { }
    private void OnDisable() { }
    private void OnDestroy() { }
}

public sealed class ProbeDeathEffects : EnemyDeathEffects {
    private new void Awake() { }
    private void OnEnable() { }
    private void OnDisable() { }
    private void OnDestroy() { }
}
