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
        if (Time.realtimeSinceStartup > 240) Application.Quit(3);
    }
    private IEnumerator Start() {
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["silkbound.ssmp"].Instance;
        while (Field(plugin, "_gameManager") == null) yield return null;
        yield return new WaitForSecondsRealtime(2f);
        try { Verify(plugin); }
        catch (Exception e) { Note(e.ToString()); Logger.LogError(e); Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(.35f);
        try { CaptureParty(); }
        catch (Exception e) { Note(e.ToString()); Logger.LogError(e); Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(1f);
        Note("ALL PROBES PASSED"); Logger.LogInfo("ALL PROBES PASSED");
        Application.Quit(0);
    }

    // In batch mode the screen back buffer is unavailable. Render only our
    // synthetic HUD on a plain dark ground, without loading any save slots.
    private void CaptureParty() {
        var canvas = GameObject.Find("Silkbound.PartyStatus").GetComponentInParent<Canvas>().rootCanvas;
        var original = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance);
        var camera = new GameObject("Party proof").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(20, 19, 31, 255);
        camera.cullingMask = 1 << canvas.gameObject.layer;
        var prior = RenderTexture.active;
        var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            image.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Paths.GameRootPath,"party-sample.png"),image.EncodeToPNG());
        } finally {
            canvas.worldCamera = original.worldCamera;
            canvas.planeDistance = original.planeDistance;
            canvas.renderMode = original.renderMode;
            RenderTexture.active = prior;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(camera.gameObject);
            Destroy(image);
        }
    }

    private void VerifySceneReturn(Assembly asm) {
        const string room = "Tut_03";
        const ushort returning = 1, leaving = 2;
        var position = Activator.CreateInstance(asm.GetType("SSMP.Math.Vector2", true), 18f, 6f);
        object Sender() => Activator.CreateInstance(asm.GetType("SSMP.Networking.Server.ServerUpdateManager", true));
        void Enter(object sender) => Call(sender, "AddPlayerEnterSceneData", returning, position, true, (ushort)1);
        void Leave(object sender, ushort id) => Call(sender, "AddPlayerLeaveSceneData", id, room);
        var receiver = Activator.CreateInstance(asm.GetType("SSMP.Networking.Client.ClientUpdateManager", true));
        Call(receiver, "InitializeManagersIfNeeded");
        IDictionary Receive(object sender, ushort sequence = 0) {
            var outgoing = Get(sender, "CurrentUpdatePacket");
            outgoing.GetType().GetProperty("Sequence").SetValue(outgoing, sequence);
            var wire = Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Packet", true));
            Call(outgoing, "CreatePacket", wire);
            var bytes = (byte[])Call(wire, "ToArray");
            var payload = Activator.CreateInstance(wire.GetType(), bytes, 2, bytes.Length - 2);
            var incoming = Activator.CreateInstance(outgoing.GetType());
            if (!(bool)Call(incoming, "ReadPacket", payload)) throw new Exception("Invalid scene update");
            if (sequence != 0) {
                var packetId = asm.GetType("SSMP.Networking.Packet.Update.ClientUpdatePacketId");
                AccessTools.Method(receiver.GetType(), "OnReceivePacket").MakeGenericMethod(incoming.GetType(), packetId)
                    .Invoke(receiver, new[]{incoming});
            }
            return (IDictionary)Call(incoming, "GetPacketData");
        }
        ushort[] Ids(IDictionary packet, string kind) {
            var key = Enum.Parse(asm.GetType("SSMP.Networking.Packet.Update.ClientUpdatePacketId"), kind);
            if (!packet.Contains(key)) return Array.Empty<ushort>();
            return ((IList)Get(packet[key], "DataInstances")).Cast<object>().Select(p => (ushort)Get(p, "Id")).ToArray();
        }

        // Both peers leave, but only the first comes back before the next send tick.
        var batch = Sender();
        Leave(batch, returning);
        Leave(batch, leaving);
        Enter(batch);
        var result = Receive(batch);
        var departures = Ids(result, "PlayerLeaveScene");
        Note("Scene return departures: " + string.Join(",", departures));
        Check(Ids(result, "PlayerEnterScene").SequenceEqual(new[]{returning}) && departures.SequenceEqual(new[]{leaving}),
            "scene return keeps the returning peer and removes only the leaver");

        var client = Activator.CreateInstance(asm.GetType("SSMP.Networking.Client.ClientUpdateManager", true));
        Call(client, "SetLeftScene", room);
        Call(client, "SetEnterSceneData", room, position, true, (ushort)1);
        var updates = Receive(client);
        Check(updates.Count == 1 && (string)Get(updates.Values.Cast<object>().Single(), "NewSceneName") == room,
            "same-room reload keeps the new scene on the host");

        // Tick 10 was lost. Only peer 1 came back at 11. The retry at 12 still carries peer 2's valid leave.
        var lost = Sender();
        Leave(lost, returning);
        Leave(lost, leaving);
        var original = Get(lost, "CurrentUpdatePacket");
        original.GetType().GetProperty("Sequence").SetValue(original, (ushort)10);
        var returned = Sender();
        Enter(returned);
        Check(Ids(Receive(returned, 11), "PlayerEnterScene").SequenceEqual(new[]{returning}), "scene re-entry received");
        var retry = Sender();
        Call(retry, "ResendReliableData", original);
        var delayed = Ids(Receive(retry, 12), "PlayerLeaveScene");
        Note("Delayed departures: " + string.Join(",", delayed));
        Check(delayed.SequenceEqual(new[]{leaving}), "late leave cannot remove a returned peer");
        var next = Sender();
        Leave(next, returning);
        Check(Ids(Receive(next, 13), "PlayerLeaveScene").SequenceEqual(new[]{returning}), "later real departure still works");

        var firstRetry = Sender();
        Leave(firstRetry, 3);
        Call(firstRetry, "ResendReliableData", original);
        var carrier = Get(firstRetry, "CurrentUpdatePacket");
        carrier.GetType().GetProperty("Sequence").SetValue(carrier, (ushort)15);
        var secondRetry = Sender();
        Call(secondRetry, "ResendReliableData", carrier);
        Check(Ids(Receive(secondRetry, 16), "PlayerLeaveScene").SequenceEqual(new ushort[]{3}),
            "second retry preserves original scene order and new departures");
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
            var ranked = AccessTools.Method(asm.GetType("SSMP.Game.BossRally"), "FindRankedFloor");
            var destinations = new HashSet<float>();
            for (byte rank = 0; rank < 4; rank++) {
                var args = new object[]{landArgs[0], origin, origin, origin, Array.Empty<Bounds>(), rank, Vector2.zero};
                Check((bool)ranked.Invoke(null, args) && destinations.Add(((Vector2)args[6]).x), "boss landing rank " + rank);
            }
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

    private void VerifyRoomLayout(object menu, object panel, string[] names) {
        var room = (MenuScreen)Field(Field(menu, "_room"), "_screen");
        var players = (GameObject)Field(menu, "_roomPlayers");
        var content = (RectTransform)room.transform.Find("Content");
        var showCode = (GameObject)Field(menu, "_roomShow");
        var status = (GameObject)Field(menu, "_roomStatus");
        Bounds Ink(Text text) {
            var vertices = text.cachedTextGenerator.verts.Select(v =>
                content.InverseTransformPoint(text.transform.TransformPoint(v.position / text.pixelsPerUnit)));
            var bounds = new Bounds(vertices.First(), Vector3.zero);
            foreach (var point in vertices) bounds.Encapsulate(point);
            return bounds;
        }

        void Verify(bool host, string[] roster) {
            Call(panel, "Show", host);
            Call(panel, "SetRoster", roster, host ? (byte)248 : (byte)252);
            Call(menu, "RefreshRoom");
            // Reserve both invite rows for the host without creating a lobby.
            ((GameObject)Field(menu, "_roomCode")).SetActive(host);
            showCode.SetActive(host);
            room.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();

            var labels = players.GetComponentsInChildren<Text>();
            var list = labels.Single(t => t.text == string.Join("\n", roster));
            var lines = list.cachedTextGenerator.lines;
            var area = Ink(list);
            var count = Ink(labels.Single(t => t.text.StartsWith("玩家（")));
            var statusText = status.GetComponentsInChildren<Text>().Single(t => t.text.Trim().Length > 0);
            Check(statusText.text.Contains(host ? "「霜冠」" : "「星月」"), "assigned outfit in waiting room");
            var note = Ink(statusText);
            Check(lines.Count == roster.Length && lines.Zip(lines.Skip(1), (a, b) => a.topY - a.height > b.topY).All(ok => ok)
                && area.min.x > count.max.x && area.max.x < content.rect.xMax && area.min.y > note.max.y
                && (!host || showCode.GetComponentsInChildren<Text>().Where(t => t.text.Trim().Length > 0)
                    .All(t => Ink(t).min.y > area.max.y)),
                $"room layout {(host ? "host" : "guest")} {roster.Length} rows");
        }

        var longNames = names.Select((name, i) => new string('丝', 19) + (char)('一' + i)).ToArray();
        Verify(true, names.Take(3).ToArray());
        Verify(true, longNames);
        Verify(true, names.Take(1).ToArray());
        Verify(false, longNames);
        room.gameObject.SetActive(false);
    }

    // Check the actual tk2d draw, including packed frames, without loading a save.
    private void VerifyMasks(Assembly asm) {
        var skins = Activator.CreateInstance(asm.GetType("SSMP.Game.Client.Skin.SkinManager",true));
        var type = asm.GetType("SSMP.Game.Client.Skin.FacePaint",true);
        var lib = Resources.FindObjectsOfTypeAll<tk2dSpriteAnimation>().First(l => l.name=="Knight" && l.clips.Any(c => c?.name == "Sprint"));
        var poses = new[]{"Idle", "Sit Idle", "Run", "Sprint", "LookUp", "Dash"};
        var frames = poses.Select(name => lib.clips.First(c => c?.name==name).frames[0]).ToArray();
        var names = new[]{"霜冠", "绯印", "青藤", "流焰", "星月"};
        GameObject Figure() => new GameObject("MockPeer",typeof(BoxCollider2D),typeof(MeshFilter),typeof(MeshRenderer),typeof(tk2dSprite));
        var peer = Figure();
        var other = Figure();
        var sprite = peer.GetComponent<tk2dSprite>();
        var body = peer.GetComponent<MeshRenderer>();
        var props = new MaterialPropertyBlock();
        int main = Shader.PropertyToID("_MainTex");
        Texture Override(GameObject o) {
            o.GetComponent<MeshRenderer>().GetPropertyBlock(props);
            return props.GetTexture(main);
        }
        const int side = 320;
        var camera = new GameObject("Outfit proof").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = 1.9f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(30,35,49,255);
        peer.layer = 30;
        peer.transform.position = new Vector3(10000,10000,0);
        camera.cullingMask = 1 << peer.layer;
        var sheet = new Texture2D(5*side,frames.Length*side,TextureFormat.RGBA32,false);
        var prior = RenderTexture.active;
        var target = RenderTexture.GetTemporary(side,side,24);
        try {
            camera.targetTexture = target;
            var pixels = new HashSet<int>[frames.Length];
            for (int row=0;row<frames.Length;row++) pixels[row] = new HashSet<int>();
            var allDrawn = true;
            for (int col=0;col<5;col++) {
                for (int row=0;row<frames.Length;row++) {
                    var f = frames[row];
                    sprite.SetSprite(f.spriteCollection,f.spriteId);
                    var source = body.sharedMaterial.mainTexture;
                    if (row==0) Call(skins,"UpdatePlayerSkin",peer,(byte)(248+col));
                    Call(peer.GetComponent(type),"LateUpdate");
                    var texture = Override(peer);
                    if (!texture || texture.name != names[col] || peer.transform.childCount!=0 || body.sharedMaterial.mainTexture!=source)
                        throw new Exception("Missing body paint: " + names[col] + " " + poses[row]);
                    camera.transform.position = body.bounds.center + Vector3.back*10;
                    camera.Render();
                    RenderTexture.active = target;
                    int x=col*side, y=(frames.Length-row-1)*side;
                    sheet.ReadPixels(new Rect(0,0,side,side),x,y,false);
                    int hash=17, bright=0;
                    foreach (Color32 c in sheet.GetPixels(x,y,side,side)) {
                        if (c.g > 150 && c.b > 120) ++bright;
                        hash=unchecked(hash*31+c.r*65536+c.g*256+c.b);
                    }
                    if (bright<300 || !pixels[row].Add(hash)) {
                        allDrawn=false;
                        Note($"Check render {names[col]} {poses[row]} visible={bright}, hash={hash}");
                    }
                }
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Paths.GameRootPath,"outfit-sample.png"),sheet.EncodeToPNG());
            Check(allDrawn,"distinct painted renders for all six poses");
            for (int i=0;i<5;i++) Check(pixels.All(set=>set.Count==5),"unique mask " + (248+i) + " " + names[i]);
            var idle=frames[0];
            sprite.SetSprite(idle.spriteCollection,idle.spriteId);
            other.GetComponent<tk2dSprite>().SetSprite(idle.spriteCollection,idle.spriteId);
            var atlas=body.sharedMaterial.mainTexture;
            Call(skins,"UpdatePlayerSkin",other,(byte)248);
            Call(peer.GetComponent(type),"LateUpdate");
            Check(Override(other).name==names[0] && Override(peer).name==names[4] && body.sharedMaterial.mainTexture==atlas &&
                other.GetComponent<MeshRenderer>().sharedMaterial.mainTexture==atlas,"independent masks on shared atlas");
            var component=peer.AddComponent(asm.GetType("SSMP.Game.Client.PeerOverlap"));
            sprite.color = new Color(.25f,.5f,.25f,.8f);
            var localBox=peer.GetComponent<BoxCollider2D>().bounds;
            Call(component,"Apply",localBox,.25f);
            Check(Mathf.Abs(sprite.color.a-.192f)<.005f && Mathf.Abs(sprite.color.r-.25f)<.005f && Override(peer),"overlap fades painted body");
            Call(component,"Apply",new Bounds(Vector3.one*10f,Vector3.one),.25f);
            Check(Mathf.Abs(sprite.color.a-.8f)<.005f,"separation restores original alpha");
            Call(component,"Apply",localBox,.25f);
            peer.SetActive(false);
            Check(Mathf.Abs(sprite.color.a-.8f)<.005f && !Override(peer) && !body.additionalVertexStreams &&
                (int)Field(peer.GetComponent(type),"_cachedPixels")==0,"pooled peer restored");
            peer.SetActive(true);
            Call(skins,"UpdatePlayerSkin",peer,(byte)251);
            Check(Override(peer).name==names[3] && peer.GetComponents(type).Length==1,"pooled mask reassigned");
            Call(skins,"UpdatePlayerSkin",peer,(byte)0);
            Check(!Override(peer) && !body.additionalVertexStreams && body.sharedMaterial.mainTexture==atlas &&
                peer.transform.childCount==0 && Override(other).name==names[0],"restore original face and renderer");
        } finally {
            camera.targetTexture=null;
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(target);
            Destroy(camera.gameObject); Destroy(peer); Destroy(other); Destroy(sheet);
        }
    }

    // Run only against local UI components. No socket or real room is opened.
    private void VerifyRoomFeedback(object plugin, object menu) {
        var client = Field(Field(plugin, "_gameManager"), "_clientManager");
        var original = Call(Get(client, "ServerSettings"), "GetCopy");
        var chat = AccessTools.Field(AccessTools.TypeByName("SSMP.Ui.UiManager"), "InternalChatBox").GetValue(null);
        IEnumerable<object> Messages() => ((IEnumerable)Field(chat,"_messages")).Cast<object>().Where(m => m != null);
        string Update(params (string name, object value)[] fields) {
            var prior = Messages().FirstOrDefault();
            var settings = Call(Get(client, "ServerSettings"), "GetCopy");
            foreach (var (name, value) in fields) settings.GetType().GetProperty(name).SetValue(settings, value);
            var packet = Activator.CreateInstance(AccessTools.TypeByName("SSMP.Networking.Packet.Data.ServerSettingsUpdate"));
            packet.GetType().GetProperty("ServerSettings").SetValue(packet, settings);
            Call(client, "OnServerSettingsUpdated", packet);
            return string.Concat(Messages().TakeWhile(m => m != prior).Reverse().Select(m =>
                ((Text)Field(Field(m, "_textComponent"), "_textObject")).text));
        }
        var failures = new List<string>();
        void Expect(bool ok, string label, string seen) {
            if (ok) { Check(true, label); return; }
            failures.Add(label);
            Note("FAIL " + label + ", got [" + seen + "]");
        }
        var connect = Field(menu, "_connect").GetType();
        bool Port(string raw) => (bool)AccessTools.Method(connect,"TryParsePort").Invoke(null,new object[]{raw,0});
        bool Endpoint(string raw) => (bool)AccessTools.Method(connect,"TryParseConnectionData").Invoke(null,new object[]{raw,null,0});
        Expect(Port("1") && Port("65535") && !Port("0") && !Port("65536") && !Port("99999") && !Port("-1"),
            "direct port bounds", "99999 accepted=" + Port("99999"));
        Expect(Endpoint("localhost:26960") && !Endpoint(":26960") && !Endpoint("localhost:0") && !Endpoint("localhost:99999"),
            "room endpoint bounds", "empty host accepted=" + Endpoint(":26960") + ", zero accepted=" + Endpoint("localhost:0"));
        try {
            Update(("RallyAtBoss", false), ("BossWaitRule", false), ("ConfirmRally", false));
            var invite = Update(("RallyAtBoss",true), ("ConfirmRally",true));
            Expect(invite.Contains("邀请") && !invite.Contains("自动集合已开启"), "invite is voluntary", invite);
            var automatic = Update(("ConfirmRally", false));
            Expect(automatic.Contains("自动集合"), "switch from invitation to auto rally", automatic);
            var dynamic = Update(("DynamicDifficulty", true));
            Expect(dynamic.Contains("参战人数"), "dynamic scaling announced", dynamic);
            var lastLine = ((Text)Field(Field(Messages().First(), "_textComponent"), "_textObject")).text;
            Expect(lastLine.Contains("参战人数") && lastLine.Contains("首领"), "dynamic scaling fits chat row", lastLine);
            var inactive = Update(("BossHealthPerPlayer", (byte)75));
            Expect(!inactive.Contains("75%"), "inactive bonus is not announced", inactive);
            var fixedHp = Update(("BossHealthFixed", (byte)200));
            Expect(fixedHp.Contains("200%"), "fixed scaling announced", fixedHp);
            var restored = Update(("BossHealthFixed", (byte)0));
            Expect(restored.Contains("参战人数") && !restored.Contains("75%"), "dynamic scaling restored", restored);
        } finally { Call(Get(client, "ServerSettings"), "SetAllProperties", original); }
        if (failures.Count != 0) throw new Exception("Room feedback: " + string.Join(", ",failures));
    }

    private void Verify(BaseUnityPlugin plugin) {
        var asm = plugin.GetType().Assembly;
        VerifyMasks(asm);
        Check(((string)AccessTools.Method("SSMP.Util.FileUtil:GetConfigPath").Invoke(null,null)).EndsWith("LocalMenuTest"),"isolated configuration");
        VerifySceneReturn(asm);
        VerifyPatrol(asm);
        var mock = new GameObject("Mock", typeof(MeshRenderer));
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
        VerifyRoomFeedback(plugin, menu);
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
        VerifyRoomLayout(menu, panel, names);
        Call(panel,"Show",true);
        Call(panel,"SetPlayers",(object)names);
        Call(menu,"RefreshRoom");
        foreach(var key in new[] {"_main", "_host", "_join", "_room", "_view", "_rules"}) {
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
        var multiplier = AccessTools.Method("BossRule.BossScaling:Multiplier");
        Check(Harmony.GetPatchInfo(multiplier)?.Owners.Contains("silkbound.ssmp.zh.dynamic-scaling") == true,
            "optional boss scaling hook");
        var hp = (float)multiplier.Invoke(null,new object[]{cap,50,0});
        Check(hp == 1 + 0.5f * (cap-1), "Boss HP x" + hp);
        AccessTools.Method("BossRule.RebindLook:HintFor").Invoke(null,new object[]{root.transform,names[0],null});
        Check(root.transform.Find("Rebind Hint").GetComponentInChildren<Text>(true).text.Contains("救起"), "rescue prompt");
        var packetType = asm.GetType("SSMP.Networking.Packet.Packet");
        VerifyOutfitPackets(asm,serverSettings,packetType);
        VerifyRally(asm,serverSettings,packetType);
        VerifyPartyPresentation(asm, names);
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

    private void VerifyOutfitPackets(Assembly asm, object settings, Type packetType) {
        object New(string name) => Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data." + name, true));
        void Put(object obj, string name, object value) => obj.GetType().GetProperty(name).SetValue(obj,value);
        var initial = New("ServerInfo");
        var update = New("ServerSettingsUpdate");
        Put(update, "ServerSettings", settings);
        Put(initial, "ServerSettingsUpdate", update);
        Put(initial, "AddonOrder", new byte[] { 2, 1 });
        Put(initial, "GameStarted", true);
        Put(initial, "RunId", 123ul);
        Put(initial, "LocalSkinId", (byte)252);
        var roster = (IList)Activator.CreateInstance(initial.GetType().GetProperty("PlayerInfos").PropertyType);
        var peer = New("ServerInfo+PlayerInfo");
        Put(peer, "Username", "先到");
        Put(peer, "SkinId", (byte)249);
        roster.Add(peer);
        Put(initial, "PlayerInfos", roster);
        var joined = New("PlayerConnect");
        Put(joined, "Id", (ushort)17);
        Put(joined, "Username", "后到");
        Put(joined, "SkinId", (byte)248);
        var p = Activator.CreateInstance(packetType);
        Call(initial, "WriteData", p);
        Call(joined, "WriteData", p);
        var wire = Activator.CreateInstance(packetType, new object[] { Call(p, "ToArray") });
        var result = New("ServerInfo");
        Call(result, "ReadData", wire);
        Check((byte)Get(result,"LocalSkinId") == 252 && (bool)Get(result,"GameStarted") && (ulong)Get(result,"RunId") == 123 &&
            (byte)Get(((IList)Get(result,"PlayerInfos"))[0],"SkinId") == 249, "outfit login roundtrip");
        var arrival = New("PlayerConnect");
        Call(arrival,"ReadData",wire);
        Check((bool)Get(arrival,"IsReliable") && (byte)Get(arrival,"SkinId") == 248 && (ushort)Get(arrival,"Id") == 17 &&
            (string)Get(arrival,"Username") == "后到", "reliable outfit arrival roundtrip");
    }

    // Synthetic overlay on a plain background. This tests layout, not a live connection.
    private void VerifyPartyPresentation(Assembly asm, string[] names) {
        var view = Activator.CreateInstance(asm.GetType("SSMP.Game.PartyStatusPanel",true), true);
        var wheel = Activator.CreateInstance(asm.GetType("SSMP.Game.SignalDisplay",true), true);
        var client = asm.GetType("SSMP.Game.Client.ClientPlayerData",true);
        var guide = Activator.CreateInstance(asm.GetType("SSMP.Game.Client.PartyGuide",true),true);
        string[] states = {"同房", "待救援", "异地", "换房中"};
        for (var i=0; i<names.Length-1; i++) {
            var player = Activator.CreateInstance(client,true);
            client.GetProperty("Id").SetValue(player,(ushort)(i+1));
            client.GetProperty("Username").SetValue(player,names[i+1]);
            Call(view,"Show",i,player,i==1 ? 0x04000500u : i==3 ? 0x01000000u : 0x00000503u,
                states[i],false,i==1,i==1 ? Vector2.down : Vector2.zero);
            Call(guide,"ShowRadar",(ushort)(i+1),names[i+1],new Vector2(17*(i%2==0 ? 1 : -1),12*(i<2 ? 1 : -1)));
        }
        Call(wheel,"Wheel",true,Enum.Parse(asm.GetType("SSMP.Game.SignalKind",true),"Help"),false);
        var radial = (RectTransform)Field(wheel,"_root");
        radial.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        var rows = (RectTransform)Field(view,"_root");
        Check(rows.childCount == names.Length-1 && rows.GetComponentsInChildren<Text>().Any(t=>t.text=="待救援") &&
            rows.GetComponentsInChildren<Text>().Any(t=>t.text=="3/5"), "party status masks and rescue hint");
        Check(radial.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("帮帮我")), "party signal wheel labels");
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
        Set("Number",27u); Set("Rank",(byte)2); Set("Confirm",true);
        var bundle = Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data.PacketDataCollection`1").MakeGenericType(notice.GetType()));
        ((IList)Get(bundle,"DataInstances")).Add(notice);
        var received = ((IList)Get(RoundTrip(bundle),"DataInstances"))[0];
        Check((string)Call(received,"ValidScene")=="Tut_03" && (ushort)Field(received,"Source")==3 && (float)Field(received,"Y")==11.55f,"boss rally reliable notice roundtrip");
        Check((uint)Field(received,"Number") == 27u && (byte)Field(received,"Rank") == 2 && (bool)Field(received,"Confirm"),
            "boss invitation sequence and rank");
        var flip = AccessTools.Method(typeof(DropPlatform),"Flip");
        Check(Harmony.GetPatchInfo(flip)?.Owners.Contains("silkbound.ssmp.zh.ladders")==true,"temporary step hook");
        Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(TrapBridge),"OpenBehaviour"))?.Owners.Contains("silkbound.ssmp.zh.ladders")==true,"timed passage hook");
        var status = Activator.CreateInstance(asm.GetType("SSMP.Game.PartyStatusWire+Notice"),true);
        AccessTools.Field(status.GetType(),"Source").SetValue(status,(ushort)4);
        AccessTools.Field(status.GetType(),"Value").SetValue(status,0x00000503u);
        AccessTools.Field(status.GetType(),"Sequence").SetValue(status,(ushort)61);
        var state = RoundTrip(status);
        Check((ushort)Field(state,"Source")==4 && (ushort)Field(state,"Sequence")==61 &&
            (uint)Field(state,"Value")==0x00000503u,"party status notice roundtrip");
        var signal = Activator.CreateInstance(asm.GetType("SSMP.Game.SignalWire+Notice"),true);
        AccessTools.Field(signal.GetType(),"Scene").SetValue(signal,"Tut_03");
        AccessTools.Field(signal.GetType(),"Source").SetValue(signal,(ushort)2);
        AccessTools.Field(signal.GetType(),"Number").SetValue(signal,73u);
        AccessTools.Field(signal.GetType(),"X").SetValue(signal,3.25f);
        var mark = RoundTrip(signal);
        Check((string)Field(mark,"Scene")=="Tut_03" && (ushort)Field(mark,"Source")==2 &&
            (uint)Field(mark,"Number")==73 && (float)Field(mark,"X")==3.25f,"party signal notice roundtrip");
        Set("X",float.NaN);
        Check(Call(notice,"ValidScene")==null,"boss rally ignores invalid position");
        Set("X",1f); Set("Flag","defeatedMossMother@Menu_Title");
        Check(Call(notice,"ValidScene")==null,"boss rally ignores unlisted destination");
        var five = (int)asm.GetType("SSMP.CoopLimit").GetField("Total").GetRawConstantValue() == 5;
        Check(!(bool)Get(settings,"DoubleMobHealth") && (bool)Get(settings,"RallyAtBoss") != five &&
            (bool)Get(settings,"BossWaitRule") != five && (byte)Get(settings,"RebindsPerFight") == (five ? 2 : 1) &&
            (bool)Get(settings,"RebindEnabled") && (bool)Get(settings,"KeepLadders") && !(bool)Get(settings,"DynamicDifficulty") &&
            (byte)Get(settings,"BossHealthFixed") == 0 && (byte)Get(settings,"BossHealthPerPlayer") == 50,
            five ? "free exploration B defaults" : "classic 4P defaults");
        settings.GetType().GetProperty("DoubleMobHealth").SetValue(settings,true);
        settings.GetType().GetProperty("RallyAtBoss").SetValue(settings,false);
        settings.GetType().GetProperty("DynamicDifficulty").SetValue(settings,true);
        settings.GetType().GetProperty("KeepLadders").SetValue(settings,false);
        var update=Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data.ServerSettingsUpdate"));
        update.GetType().GetProperty("ServerSettings").SetValue(update,settings);
        var copySettings=Get(RoundTrip(update),"ServerSettings");
        Check((bool)Get(copySettings,"DoubleMobHealth") && !(bool)Get(copySettings,"RallyAtBoss"),"x2 / rally off network roundtrip");
        Check((bool)Get(copySettings,"DynamicDifficulty") && !(bool)Get(copySettings,"KeepLadders") &&
            !(bool)Get(copySettings,"ConfirmRally"), "party rules network roundtrip");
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
