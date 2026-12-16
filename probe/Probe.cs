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
        yield return new WaitForSecondsRealtime(1f);
        try { CaptureDps(plugin.GetType().Assembly); }
        catch (Exception e) { Note(e.ToString()); Logger.LogError(e); Application.Quit(1); yield break; }
        yield return new WaitForSecondsRealtime(.2f);
        Note("ALL PROBES PASSED"); Logger.LogInfo("ALL PROBES PASSED");
        Application.Quit(0);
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

    private void VerifyWings(Assembly asm) {
        var skins = Activator.CreateInstance(asm.GetType("SSMP.Game.Client.Skin.SkinManager", true));
        var jump = AccessTools.Method(typeof(HeroController), "DoDoubleJump");
        var player = new GameObject("Wing wearer", typeof(BoxCollider2D), typeof(MeshFilter), typeof(MeshRenderer), typeof(tk2dSprite));
        Texture2D fixtureSheet = null;
        Material fixtureMaterial = null;
        try {
            Call(skins, "RegisterHooks");
            // Harmony's ILGenerator parameter is defined in the game's mscorlib.
            var current = typeof(PatchProcessor).GetMethods().Single(m => m.Name == "GetCurrentInstructions" &&
                m.GetParameters()[1].ParameterType == typeof(int));
            var code = (List<CodeInstruction>)current.Invoke(null, new object[] { jump, int.MaxValue, null });
            var field = AccessTools.Field(typeof(HeroController), "doubleJumpEffectPrefab");
            int load = code.FindIndex(i => Equals(i.operand, field));
            int spawn = code.FindIndex(load + 1, i => i.operand is MethodInfo m && m.DeclaringType == typeof(ObjectPoolExtensions) &&
                m.Name == "Spawn" && m.GetParameters().Length == 3);
            var painter = code.Skip(spawn + 1).TakeWhile(i => i.opcode != System.Reflection.Emit.OpCodes.Pop)
                .Select(i => i.operand).OfType<MethodInfo>().SingleOrDefault(m => m.DeclaringType == skins.GetType() &&
                    m.Name == "PaintLocalWings");
            Check(field != null && load >= 0 && spawn > load && painter != null, "local double jump spawn hook");

            var sprite = player.GetComponent<tk2dSprite>();
            var idle = Resources.FindObjectsOfTypeAll<tk2dSpriteAnimation>().Where(l => l.name == "Knight")
                .SelectMany(l => l.clips).FirstOrDefault(c => c?.name == "Idle" && c.frames.Length > 0);
            if (idle == null) throw new Exception("Wing probe requires a loaded Knight Idle frame");
            sprite.SetSprite(idle.frames[0].spriteCollection, idle.frames[0].spriteId);
            var prefab = Resources.FindObjectsOfTypeAll<HeroController>().Select(h => field.GetValue(h) as GameObject)
                .FirstOrDefault(g => g);
            if (!prefab) prefab = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == "hornet d jump effect");
            if (!prefab) {
                Note("NOTE wing probe uses a synthetic particle fixture. Native double jump prefab unavailable in title scene.");
                prefab = new GameObject("Wing test fixture");
                prefab.transform.SetParent(player.transform, false);
                prefab.SetActive(false);
                var child = new GameObject("debris_particle_fling", typeof(ParticleSystem));
                child.transform.SetParent(prefab.transform, false);
                new GameObject("jump_double_glow").transform.SetParent(prefab.transform, false);
                fixtureSheet = new Texture2D(38, 114, TextureFormat.RGBA32, false) { name = "down_particle" };
                fixtureSheet.SetPixels(Enumerable.Repeat(Color.white, 38 * 114).ToArray());
                fixtureSheet.Apply(false, true);
                fixtureMaterial = new Material(player.GetComponent<MeshRenderer>().sharedMaterial) { mainTexture = fixtureSheet };
                child.GetComponent<ParticleSystemRenderer>().sharedMaterial = fixtureMaterial;
            } else Note("NOTE wing probe uses the loaded double jump prefab " + prefab.name);
            var effect = Instantiate(prefab, player.transform);
            var wing = effect.transform.Find("debris_particle_fling")?.GetComponent<ParticleSystemRenderer>();
            if (!wing || !wing.sharedMaterial || !wing.sharedMaterial.mainTexture)
                throw new Exception("Missing feather renderer or source texture on " + prefab.name);
            var original = wing.sharedMaterial;
            var sheet = original.mainTexture;
            var glow = effect.transform.Find("jump_double_glow");
            var particles = wing.GetComponent<ParticleSystem>();
            float speed = particles.main.simulationSpeed;
            void Burst() {
                effect.SetActive(false);
                effect.SetActive(true);
                painter.Invoke(null, new object[] { effect, sprite });
            }
            var names = new[] { "霜冠", "绯印", "青藤", "流焰", "星月" };
            for (int i = 0; i < names.Length; ++i) {
                Call(skins, "UpdatePlayerSkin", player, (byte)(248 + i));
                Burst();
                var painted = wing.sharedMaterial.mainTexture;
                if (wing.sharedMaterial == original || original.mainTexture != sheet || painted.name != "双跳羽翼·" + names[i]
                    || painted.width != 114 || painted.height != 342 || !glow || particles.main.simulationSpeed != speed)
                    throw new Exception("Wrong feather material or effect for " + names[i]);
            }
            // Replay the remote animation on a second instance using the same prefab.
            var effects = new GameObject("Effects");
            effects.transform.SetParent(player.transform, false);
            var peer = Instantiate(prefab, effects.transform);
            peer.name = "double_jump_feathers";
            var remote = Activator.CreateInstance(asm.GetType("SSMP.Animation.Effects.Movement.FaydownCloak", true));
            var crest = Activator.CreateInstance(asm.GetType("SSMP.Internals.CrestType", true));
            Call(remote, "Play", player, crest, new byte[] { 0 });
            var peerWing = peer.transform.Find("debris_particle_fling").GetComponent<ParticleSystemRenderer>();
            Check(wing.sharedMaterial.shader == original.shader && wing.sharedMaterial != peerWing.sharedMaterial &&
                peerWing.sharedMaterial.mainTexture.name == wing.sharedMaterial.mainTexture.name &&
                peer.transform.Find("jump_double_glow"), "five pooled wing designs");
            Call(skins, "UpdatePlayerSkin", player, (byte)0);
            bool cleared = wing.sharedMaterial == original && peerWing.sharedMaterial == original;
            Burst();
            Check(cleared && wing.sharedMaterial == original && original.mainTexture == sheet,
                fixtureMaterial ? "restore fixture wing material" : "restore vanilla wings");
        } finally {
            Call(skins, "DeregisterHooks");
            Destroy(player);
            if (fixtureMaterial) Destroy(fixtureMaterial);
            if (fixtureSheet) Destroy(fixtureSheet);
        }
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
        var messages = (Array)Field(chat,"_messages");
        var prior = messages.GetValue(0);
        void Update(params (string name, object value)[] fields) {
            var settings = Call(Get(client, "ServerSettings"), "GetCopy");
            foreach (var (name, value) in fields) settings.GetType().GetProperty(name).SetValue(settings, value);
            var packet = Activator.CreateInstance(AccessTools.TypeByName("SSMP.Networking.Packet.Data.ServerSettingsUpdate"));
            packet.GetType().GetProperty("ServerSettings").SetValue(packet, settings);
            Call(client, "OnServerSettingsUpdated", packet);
            if (!settings.Equals(Get(client, "ServerSettings")))
                throw new Exception("Room settings were not applied: " + string.Join(", ", fields.Select(f => f.name)));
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
            Update(("RallyAtBoss", true), ("ConfirmRally", true));
            Update(("ConfirmRally", false), ("BossWaitRule", true));
            Update(("DynamicDifficulty", true));
            Update(("BossHealthPerPlayer", (byte)80));
            Update(("BossHealthFixed", (byte)200));
            Update(("BossHealthFixed", (byte)0));
            Update(("DoubleMobHealth", true), ("AlwaysShowMapIcons", false));
            // ChatBox prepends a new message even if the history is full.
            Check(ReferenceEquals(prior, messages.GetValue(0)), "room rule updates apply without chat");
        } finally { Call(Get(client, "ServerSettings"), "SetAllProperties", original); }
        if (failures.Count != 0) throw new Exception("Room feedback: " + string.Join(", ",failures));
    }

    private void VerifyHostProfile(Assembly asm, int players) {
        var path = System.IO.Path.Combine(Paths.GameRootPath, "LocalMenuTest", "modsettings.json");
        var original = System.IO.File.ReadAllBytes(path);
        var type = asm.GetType("SSMP.Game.Settings.ModSettings", true);
        object Load() => AccessTools.Method(type, "Load").Invoke(null, null);
        object Five(object settings) => Get(settings, "FivePlayerRules");
        object Four(object settings) => Get(settings, "ServerSettings");
        var party = asm.GetType("SSMP.Game.Settings.PartyRules", true);
        string Style(object rules) => AccessTools.Method(party, "Match").Invoke(null, new[]{rules})?.ToString();
        try {
            // A legacy host's five-player B and a custom four-player profile in the same file.
            const string legacy = """{"ServerSettings":{"BossHealthPerPlayer":81,"RebindsPerFight":1,"RebindWindowSeconds":12,"AlwaysShowMapIcons":false},"FivePlayerRules":{"RallyAtBoss":false,"BossWaitRule":false,"BossHealthPerPlayer":50,"RebindsPerFight":2,"ItemSharing":false,"KeepLadders":false}}""";
            System.IO.File.WriteAllText(path, legacy);
            var loaded = Load();
            var rules = Call(loaded, "HostRules");
            var five = players == 5;
            if (rules != (five ? Five(loaded) : Four(loaded)) || Style(Five(loaded)) != (five ? "Together" : "Explore"))
                throw new Exception("Wrong host profile or scheme after migration");
            if (five) {
                var explore = Enum.Parse(asm.GetType("SSMP.Game.Settings.PlayStyle", true), "Explore");
                AccessTools.Method(party, "Apply").Invoke(null, new[]{rules, explore});
            } else rules.GetType().GetProperty("BossHealthPerPlayer").SetValue(rules, (byte)89);
            Call(loaded, "Save");
            var saved = Load();
            if ((bool)Get(saved, "FivePlayerSchemeAApplied") != five || Style(Five(saved)) != "Explore" ||
                (bool)Get(Five(saved), "KeepLadders") || (bool)Get(Five(saved), "ItemSharing") ||
                (byte)Get(Four(saved), "BossHealthPerPlayer") != (five ? 81 : 89) ||
                (five && ((byte)Get(Four(saved), "RebindWindowSeconds") != 12 || (bool)Get(Four(saved), "AlwaysShowMapIcons"))))
                throw new Exception("Saved profile did not survive reload");
            System.IO.File.WriteAllText(path, legacy.Replace("Player\":50", "Player\":67"));
            var custom = Load();
            Check((byte)Get(Five(custom), "BossHealthPerPlayer") == 67 && (bool)Get(custom, "FivePlayerSchemeAApplied") == five,
                "isolated host profile " + players + "P");
        } finally { System.IO.File.WriteAllBytes(path, original); }
    }

    private void VerifyAddonCompatibility(Assembly asm, object game, int players) {
        var expected = "3.1-" + players;
        var host = Field(Field(game, "_serverManager"), "AddonManager");
        var client = Field(Field(game, "_clientManager"), "_addonManager");
        foreach (var manager in new[]{host, client}) {
            foreach (var name in new[]{"SilkboundZH", "SilkZH.Status", "SilkZH.Signal", "SilkZH.Dps"}) {
                if (!(bool)Call(manager, "TryGetNetworkedAddon", name, expected, null))
                    throw new Exception("Missing addon " + name + " " + expected);
            }
        }
        foreach (var incompatible in new[]{"3.0-" + players, players == 4 ? "3.1-5" : "3.1-4"}) {
            if ((bool)Call(host, "TryGetNetworkedAddon", "SilkboundZH", incompatible, null))
                throw new Exception("Incompatible version accepted: " + incompatible);
            var addons = (IList)Call(host, "GetNetworkedAddonData");
            addons.Clear();
            addons.Add(Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.Data.AddonData", true), "SilkboundZH", incompatible));
            var failure = Activator.CreateInstance(asm.GetType("SSMP.Networking.Client.ConnectionInvalidAddonsResult", true));
            failure.GetType().GetProperty("AddonData").SetValue(failure, addons);
            var message = (string)AccessTools.Method("SSMP.Ui.ConnectInterface:InvalidAddonsMessage").Invoke(null, new[]{failure});
            if (!message.Contains("房主") || !message.Contains(incompatible) || !message.Contains(expected))
                throw new Exception("Missing version in refusal: " + message);
        }
        Check(true, "addon compatibility " + expected);
    }

    private static bool SimulateQuickMap(GameMap map, out string displayName) {
        displayName = map ? "织梦" : "未开启";
        return map != null;
    }

    private void VerifyQuickMapHook(Assembly asm, GameMap template) {
        var hooks = asm.GetType("SSMP.Hooks.EventHooks", true);
        var hook = AccessTools.Field(hooks, "_gameMapTryOpenQuickMapHook").GetValue(null);
        var open = AccessTools.Method(hooks, "OnGameMapTryOpenQuickMap");
        var original = Delegate.CreateDelegate(open.GetParameters()[0].ParameterType, AccessTools.Method(typeof(Probe), nameof(SimulateQuickMap)));
        var positioned = hooks.GetEvent("GameMapPositionCompassAndCorpse");
        int count = 0;
        Action<GameMap> observe = map => { if (map != template) throw new Exception("Wrong map in quick map callback"); count++; };
        positioned.AddEventHandler(null, observe);
        try {
            object[] closed = { original, null, null }, opened = { original, template, null };
            Check(hook != null && (bool)Get(hook, "IsApplied") &&
                !(bool)open.Invoke(null, closed) && (string)closed[2] == "未开启" && count == 0 &&
                (bool)open.Invoke(null, opened) && (string)opened[2] == "织梦" && count == 1, "native quick map hook");
        } finally { positioned.RemoveEventHandler(null, observe); }
    }

    // Render a local detail view using only the game's existing compass art and the production labels.
    private static void CaptureMapSample(Transform root, Bounds framing, float headHeight) {
        const int width = 840, height = 380;
        var camera = new GameObject("Map proof").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 27, 35, 255);
        camera.cullingMask = 0;
        foreach (var node in root.GetComponentsInChildren<Transform>()) camera.cullingMask |= 1 << node.gameObject.layer;
        camera.transform.position = framing.center + Vector3.back * 10;
        camera.orthographicSize = Mathf.Max(headHeight * height / 80f, framing.extents.y * 1.2f, framing.extents.x * height / width * 1.15f);
        var prior = RenderTexture.active;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try {
            camera.targetTexture = target;
            camera.aspect = (float)width / height;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Paths.GameRootPath, "party-sample.png"), image.EncodeToPNG());
            Note($"Map sample {width}x{height} size={camera.orthographicSize} headPx={headHeight * height / (2 * camera.orthographicSize)}");
            foreach (var head in root.GetComponentsInChildren<Renderer>()) {
                var point = camera.WorldToScreenPoint(head.bounds.center);
                int x = Mathf.RoundToInt(point.x), y = Mathf.RoundToInt(point.y);
                if (!image.GetPixels(x - 12, y - 12, 24, 24).Any(c => c.maxColorComponent > .5f))
                    throw new Exception("No visible compass at " + head.name);
            }
            foreach (var text in root.GetComponentsInChildren<Text>()) {
                var corners = new Vector3[4];
                text.rectTransform.GetWorldCorners(corners);
                var min = camera.WorldToScreenPoint(corners[0]);
                var max = camera.WorldToScreenPoint(corners[2]);
                var pixels = image.GetPixels((int)min.x, (int)min.y, (int)(max.x - min.x), (int)(max.y - min.y));
                if (pixels.Count(c => c.maxColorComponent > .55f) < text.text.Length * 5)
                    throw new Exception("No visible map username for " + text.text);
            }
        } finally {
            camera.targetTexture = null;
            RenderTexture.active = prior;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
            Destroy(camera.gameObject);
        }
    }

    private void VerifyPartyMap(Assembly asm, int cap) {
        var guideType = asm.GetType("SSMP.Game.Client.PartyGuide", true);
        var guide = Activator.CreateInstance(guideType, true);
        Call(guide, "ShowArrow", new Vector2(Screen.width * .5f, Screen.height * .5f));
        var overlay = (RectTransform)Field(guide, "_root");
        Canvas.ForceUpdateCanvases();
        var arrow = overlay.Find("Self Arrow");
        var geometry = arrow.GetComponent<CanvasRenderer>().GetMesh();
        Check(arrow.gameObject.activeSelf && geometry && geometry.vertexCount > 0, "rendered geometry Self Arrow");
        Check(new[]{"Client.PartyDial", "PartyStatusPanel", "SignalDisplay", "SignalClient"}.All(name => asm.GetType("SSMP.Game." + name) == null) &&
            guideType.GetMethod("ShowRadar", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null &&
            !overlay.Find("Party Radar") && !GameObject.Find("Party Radar") && !GameObject.Find("Silkbound.PartyStatus"), "retired party overlays absent");
        Call(guide, "Clear");
        Check(!overlay.gameObject.activeSelf, "remove guide");

        var cams = GameCameras.SilentInstance;
        var camera = cams ? cams.hudCamera : null;
        var hud = camera ? camera.GetComponent<HUDCamera>() : null;
        if (camera) Note($"HUD {camera.pixelWidth}x{camera.pixelHeight} size={camera.orthographicSize} mask={camera.cullingMask}");
        var inventory = hud ? Field(hud, "mapManager") as InventoryMapManager : null;
        if (!inventory) inventory = Resources.FindObjectsOfTypeAll<InventoryMapManager>().FirstOrDefault();
        var template = inventory ? Field(inventory, "gameMapPrefab") as GameMap : null;
        if (!template) template = Resources.FindObjectsOfTypeAll<GameMap>().FirstOrDefault(m => Field(m, "compassIcon") is GameObject);
        var native = template ? Field(template, "compassIcon") as GameObject : null;
        if (!native) throw new Exception($"Native compass unavailable in menu, HUD={hud}, InventoryMapManager={inventory}, GameMap={template}");
        VerifyQuickMapHook(asm, template);

        var data = asm.GetType("SSMP.Game.Client.ClientPlayerData", true);
        var players = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(ushort), data));
        var rules = Activator.CreateInstance(asm.GetType("SSMP.Game.Settings.ServerSettings", true));
        var manager = Activator.CreateInstance(asm.GetType("SSMP.Game.Client.MapManager", true), null, rules, players);
        var vector = asm.GetType("SSMP.Math.Vector2", true);
        void Move(ushort id, Vector2 point) => Call(manager, "UpdatePlayerIcon", id, Activator.CreateInstance(vector, point.x, point.y));
        var root = new GameObject("Map fixture").transform;
        root.position = new Vector3(120, 120, 0);
        try {
            var fade = root.gameObject.AddComponent(AccessTools.TypeByName("TeamCherry.NestedFadeGroup.NestedFadeGroup"));
            var local = Instantiate(native, root);
            local.transform.localPosition = Vector3.zero;
            local.SetActive(true);
            var head = local.GetComponentInChildren<Renderer>(true);
            if (!head) throw new Exception("Native compass has no renderer");
            foreach (var r in local.GetComponentsInChildren<Renderer>(true))
                Note($"Compass {r.name} {r.GetType().Name} layer={r.gameObject.layer} sorting={r.sortingLayerID}/{r.sortingOrder} enabled={r.enabled} bounds={r.bounds} scale={r.transform.lossyScale}");
            var unit = head.bounds.size.y;
            if (unit < .001f) throw new Exception("Native compass has zero height");
            var names = new[]{"织梦者A5", "小骑士2", "一二三四五六七八九十一二三四五六七八九十", "驿站铃"};
            var positions = new[]{new Vector2(-6f, 1.8f), new Vector2(-4.6f, 1.8f), new Vector2(3.9f, -2.2f), new Vector2(6f, 1.9f)};
            for (ushort id = 1; id < cap; ++id) {
                var peer = Activator.CreateInstance(data, true);
                data.GetProperty("Id").SetValue(peer, id);
                data.GetProperty("Username").SetValue(peer, names[id-1]);
                data.GetProperty("SkinId").SetValue(peer, (byte)(247 + id));
                players.Add(id, peer);
                Call(manager, "UpdatePlayerHasIcon", id, true);
                Move(id, positions[id-1] * unit);
            }
            void Draw() { Call(manager, "DrawMapIcons", root, local); Canvas.ForceUpdateCanvases(); }
            Transform Peer(int id) => root.Find("Silkbound.Peer." + id);
            var quickScale = (Vector3)AccessTools.Field(typeof(GameMap), "QuickMapScale").GetValue(null);
            foreach (var zoom in new[]{quickScale.x, 1.15f, 1.4f}) {
                root.localScale = new Vector3(zoom, zoom, 1f);
                Draw();
                var frame = head.bounds;
                var boxes = new List<Rect>();
                var corners = new Vector3[4];
                for (int id = 1; id < cap; ++id) {
                    var marker = Peer(id);
                    if (!marker || !marker.gameObject.activeSelf) throw new Exception("Missing peer icon " + id);
                    var b = marker.GetComponentInChildren<Renderer>(true).bounds;
                    var text = marker.GetComponentInChildren<Text>();
                    text.rectTransform.GetWorldCorners(corners);
                    var box = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                    Note($"Peer {id} zoom={zoom} head={b} font={text.font.name} size={text.fontSize} caption={box} layer={text.gameObject.layer}");
                    if (text.text != names[id-1] || !text.text.All(text.font.HasCharacter) || text.alignment != TextAnchor.MiddleCenter ||
                        Vector2.Distance(marker.localPosition, positions[id-1] * unit) > .001f || Mathf.Abs(box.center.x - b.center.x) > .001f ||
                        box.yMin <= b.max.y || boxes.Any(other => other.Overlaps(box)) || Mathf.Abs(b.size.y - unit * zoom) > .001f)
                        throw new Exception("Incorrect map marker or caption for " + id);
                    boxes.Add(box);
                    frame.Encapsulate(b);
                    frame.Encapsulate(corners[0]);
                    frame.Encapsulate(corners[2]);
                }
                if (zoom == quickScale.x) CaptureMapSample(root, frame, unit * zoom);
            }
            Check(true, "map usernames above peer icons");
            var alpha = AccessTools.Property(fade.GetType(), "AlphaSelf");
            alpha.SetValue(fade, .35f);
            var captions = root.GetComponentsInChildren<Text>().Select(t => t.GetComponentInParent<CanvasGroup>()).ToArray();
            Check(captions.Length == cap - 1 && captions.All(c => c && !c.blocksRaycasts && Mathf.Abs(c.alpha - .35f) < .001f),
                "map names follow the native fade");
            alpha.SetValue(fade, 1f);
            Call(manager, "OnSceneChanged");
            Check(root.GetComponentsInChildren<Text>().Length == 0, "map scene change hides names");
            Draw();
            Check(root.GetComponentsInChildren<Text>().Length == cap - 1, "map names restored once on reopen");
            Call(manager, "UpdatePlayerHasIcon", (ushort)1, false);
            Move(1, Vector2.zero);
            Move(2, new Vector2(-1000f, -1000f));
            Move(3, new Vector2(float.NaN, 0f));
            Draw();
            Check(!Peer(1).gameObject.activeSelf && !Peer(2).gameObject.activeSelf && !Peer(3).gameObject.activeSelf,
                "disabled and invalid map positions hidden");
            Call(manager, "UpdatePlayerHasIcon", (ushort)1, true);
            Move(1, Vector2.zero);
            Draw();
            var first = Peer(1);
            Check(first.gameObject.activeSelf, "map origin restored");
            Call(manager, "RemoveEntryForPlayer", (ushort)1);
            Check(!first.gameObject.activeSelf, "removed map peer hidden");
            local.SetActive(false);
            Call(manager, "RemoveAllIcons");
            Move(2, Vector2.one);
            Move(3, -Vector2.one);
            Draw();
            Check(!local.activeSelf && root.GetComponentsInChildren<Text>().Length == cap - 2,
                "peer names independent of local compass visibility");
            local.SetActive(true);
            Call(manager, "OnDisconnect");
            Check(((IDictionary)Field(manager, "_mapEntries")).Count == 0 && root.GetComponentsInChildren<Text>().Length == 0 && local.activeSelf,
                "map icons cleared without changing local compass");
        } finally { Destroy(root.gameObject); }
    }

    private void VerifyBossHide(Assembly asm) {
        var clientType = asm.GetType("SSMP.Game.BossDpsClient", true);
        var current = AccessTools.Field(clientType, "_current").GetValue(null);
        if (current == null) throw new Exception("BossDpsClient is not initialized");
        var fights = Field(current, "_fights");
        var preferences = asm.GetType("SSMP.Game.PartyPreferences", true);
        var settings = AccessTools.Field(preferences, "_settings").GetValue(null);
        var toggle = settings.GetType().GetProperty("PartyBossHide");
        if (toggle == null) throw new Exception("Missing PartyBossHide preference");
        var original = (bool)toggle.GetValue(settings);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        var container = new GameObject("Boss hide fixture");
        var peer = new GameObject("Player Prefab", typeof(BoxCollider2D), typeof(MeshFilter), typeof(MeshRenderer), typeof(tk2dSprite));
        peer.transform.SetParent(container.transform, false);
        var glow = new GameObject("Wing glow", typeof(SpriteRenderer));
        glow.transform.SetParent(peer.transform, false);
        var username = new GameObject("Username", typeof(MeshFilter));
        username.transform.SetParent(container.transform, false);
        var nameRenderer = username.AddComponent<MeshRenderer>();
        var bodyRenderer = peer.GetComponent<MeshRenderer>();
        var glowRenderer = glow.GetComponent<SpriteRenderer>();
        var overlap = peer.AddComponent(asm.GetType("SSMP.Game.Client.PeerOverlap", true));
        try {
            toggle.SetValue(settings, true);
            Call(fights, "Begin", scene, 41u);
            Call(overlap, "LateUpdate");
            Check(bodyRenderer.forceRenderingOff && glowRenderer.forceRenderingOff && username.activeSelf &&
                !nameRenderer.forceRenderingOff, "boss fight hides peer figure and keeps overhead name");

            toggle.SetValue(settings, false);
            Call(overlap, "LateUpdate");
            Check(!bodyRenderer.forceRenderingOff && !glowRenderer.forceRenderingOff && !nameRenderer.forceRenderingOff,
                "boss hide follows local switch");

            toggle.SetValue(settings, true);
            Call(overlap, "LateUpdate");
            if (!bodyRenderer.forceRenderingOff || !glowRenderer.forceRenderingOff)
                throw new Exception("Boss hide did not reapply after the switch");

            Call(fights, "Finish", scene, 41u);
            Call(overlap, "LateUpdate");
            Check(!bodyRenderer.forceRenderingOff && !glowRenderer.forceRenderingOff &&
                !nameRenderer.forceRenderingOff && username.activeSelf, "boss finish restores peer figure");
        } finally {
            toggle.SetValue(settings, original);
            Call(fights, "Clear");
            Destroy(container);
        }
    }

    private void Verify(BaseUnityPlugin plugin) {
        var asm = plugin.GetType().Assembly;
        var cap = (int)asm.GetType("SSMP.CoopLimit").GetField("Total").GetRawConstantValue();
        VerifyPartyMap(asm, cap);
        VerifyMasks(asm);
        VerifyWings(asm);
        VerifyBossHide(asm);
        Check(((string)AccessTools.Method("SSMP.Util.FileUtil:GetConfigPath").Invoke(null,null)).EndsWith("LocalMenuTest"),"isolated configuration");
        VerifySceneReturn(asm);
        VerifyPatrol(asm);
        var serverSettings = Activator.CreateInstance(asm.GetType("SSMP.Game.Settings.ServerSettings"));
        Check((bool)Get(serverSettings,"AlwaysShowMapIcons"), "map default");
        VerifyHostProfile(asm, cap);
        VerifyAddonCompatibility(asm, Field(plugin, "_gameManager"), cap);
        var ui = Field(Field(plugin, "_gameManager"), "_uiManager");
        var menu = Call(ui, "GameStyleMenu");
        Check(menu != null, "GameStyleMenu");
        VerifyRoomFeedback(plugin, menu);
        var screen = Field(menu, "_main");
        var names = new[]{"小黄蜂", "织梦者A", "小骑士2", "驿站铃"}.Take(cap - 1)
            .Append("一二三四五六七八九十一二三四五六七八九十").ToArray();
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
        float BossHp(object rules) => (float)multiplier.Invoke(null, new object[] {
            cap, (int)(byte)Get(rules, "BossHealthPerPlayer"), (int)(byte)Get(rules, "BossHealthFixed")
        });
        var defaults = Field(Field(menu, "_options"), "_host");
        Check(BossHp(defaults) == (cap == 5 ? 4f : 2.5f), cap == 5 ? "Boss HP default x4" : "Boss HP default x2.5");
        if (cap == 5) {
            var explore = Call(defaults, "GetCopy");
            var style = Enum.Parse(asm.GetType("SSMP.Game.Settings.PlayStyle", true), "Explore");
            AccessTools.Method("SSMP.Game.Settings.PartyRules:Apply").Invoke(null, new[] { explore, style });
            Check(BossHp(explore) == 3f, "Boss HP scheme B x3");
        }
        AccessTools.Method("BossRule.RebindLook:HintFor").Invoke(null,new object[]{root.transform,names[0],null});
        Check(root.transform.Find("Rebind Hint").GetComponentInChildren<Text>(true).text.Contains("救起"), "rescue prompt");
        var atCocoon = AccessTools.Method("BossRule.RebindRule:AtCocoon");
        Check((bool)atCocoon.Invoke(null,new object[]{4f,0f}) && !(bool)atCocoon.Invoke(null,new object[]{4.6f,0f}),
            "rebind reach widened");
        Check(Harmony.GetPatchInfo(AccessTools.Method("BossRule.Rebind:GoDown"))?.Owners.Contains("silkbound.ssmp.zh.rebind") == true &&
              Harmony.GetPatchInfo(AccessTools.Method("BossRule.Rebind:Received"))?.Owners.Contains("silkbound.ssmp.zh.rebind") == true,
            "rebind ground and revive state hooks");
        var rebindType = AccessTools.TypeByName("BossRule.Rebind");
        var instanceField = AccessTools.Field(rebindType, "<Instance>k__BackingField");
        var previousRebind = instanceField.GetValue(null);
        var fakeRebind = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(rebindType);
        try {
            AccessTools.Field(rebindType, "_down").SetValue(fakeRebind, true);
            instanceField.SetValue(null, fakeRebind);
            var messageType = AccessTools.TypeByName("BossRule.RebindMessage");
            var freed = Activator.CreateInstance(messageType);
            AccessTools.Field(messageType, "Yours").SetValue(freed, true);
            var kindField = AccessTools.Field(messageType, "Kind");
            var freedKind = Enum.Parse(AccessTools.TypeByName("BossRule.RebindKind"), "Freed");
            kindField.SetValue(freed, kindField.FieldType.IsEnum ? freedKind : Convert.ChangeType(freedKind, kindField.FieldType));
            var reviveArguments = new object[] { freed, false };
            AccessTools.Method("SSMP.Game.Client.RebindFix:ReceivedPrefix").Invoke(null, reviveArguments);
            Check((bool)reviveArguments[1], "rebind revive decision captured before release");
            AccessTools.Field(rebindType, "_down").SetValue(fakeRebind, false);
            Check(!(bool)AccessTools.Method("SSMP.Game.Client.RebindFix:OwnFreed").Invoke(null, new[] { freed }) &&
                  (bool)reviveArguments[1], "rebind revive decision survives released state");
            AccessTools.Method("SSMP.Game.Client.RebindFix:ReceivedPostfix").Invoke(null, new[] { reviveArguments[1] });
        } finally { instanceField.SetValue(null, previousRebind); }
        var packetType = asm.GetType("SSMP.Networking.Packet.Packet");
        VerifyOutfitPackets(asm,serverSettings,packetType);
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

    private static T NewReport<T>(byte _) => (T)Activator.CreateInstance(typeof(T));

    // Exercise the real queue and server dispatcher without connecting a transport.
    private static void VerifyQueuedFinals(Assembly asm, Type packetType, Type reportType) {
        const byte addon = 245, id = 1, count = 4; // Report is the second of four wire slots.
        var sender = Activator.CreateInstance(asm.GetType("SSMP.Networking.Client.ClientUpdateManager", true));
        Call(sender, "InitializeManagersIfNeeded");
        var dispatcher = Activator.CreateInstance(asm.GetType("SSMP.Networking.Packet.PacketManager", true));
        var updateType = Get(sender, "CurrentUpdatePacket").GetType();
        var registry = (IDictionary)updateType.GetProperty("AddonPacketInfoDict",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
        var info = asm.GetType("SSMP.Networking.Packet.AddonPacketInfo", true);
        var factory = typeof(Probe).GetMethod(nameof(NewReport), BindingFlags.Static | BindingFlags.NonPublic)
            .MakeGenericMethod(reportType).CreateDelegate(info.GetProperty("PacketDataInstantiator").PropertyType);
        var received = new List<(string, uint, long, bool)>();
        Action<ushort, object> collect = (source, data) => received.Add(((string)Field(data, "Scene"),
            (uint)Field(data, "Round"), (long)Field(data, "Damage"), (bool)Field(data, "Final")));
        var handler = asm.GetType("SSMP.Networking.Packet.ServerPacketHandler", true);
        Call(dispatcher, "RegisterServerAddonUpdatePacketHandler", addon, id, collect.Method.CreateDelegate(handler, collect.Target));
        void Queue(string scene, uint round, long damage, bool final = true) {
            var report = Activator.CreateInstance(reportType);
            reportType.GetField("Scene").SetValue(report, scene);
            reportType.GetField("Round").SetValue(report, round);
            reportType.GetField("Damage").SetValue(report, damage);
            reportType.GetField("Final").SetValue(report, final);
            Call(sender, "SetAddonData", addon, id, count, report);
        }
        void Deliver() {
            var outgoing = Get(sender, "CurrentUpdatePacket");
            Call(sender, "CreateAndSendPacket");
            var wire = Activator.CreateInstance(packetType);
            Call(outgoing, "CreatePacket", wire);
            var bytes = (byte[])Call(wire, "ToArray");
            var payload = Activator.CreateInstance(packetType, bytes, 2, bytes.Length - 2);
            var incoming = Activator.CreateInstance(updateType);
            if (!(bool)Call(incoming, "ReadPacket", payload)) throw new Exception("Invalid DPS update");
            Call(dispatcher, "HandleServerUpdatePacket", (ushort)1, incoming);
        }
        registry.Add(addon, Activator.CreateInstance(info, factory, count));
        try {
            foreach (var (reverse, other) in new[] { (false, 0L), (true, 0L), (false, 42L) }) {
                received.Clear();
                if (reverse) Queue("Tut_04", 2, other);
                Queue("Tut_03", 1, 65, false);
                Queue("Tut_03", 1, 70);
                if (!reverse) Queue("Tut_04", 2, other);
                Deliver();
                Deliver();
                if (received.Count != 2 || !received.Contains(("Tut_03", 1u, 70L, true)) ||
                    !received.Contains(("Tut_04", 2u, other, true)))
                    throw new Exception("Lost simultaneous finals: " + string.Join(", ", received));
            }
            received.Clear();
            Queue("Tut_03", 3, 71);
            Queue("Tut_03", 4, 81);
            var lost = Get(sender, "CurrentUpdatePacket");
            Call(sender, "CreateAndSendPacket");
            Call(sender, "ResendReliableData", lost);
            Deliver();
            if (received.Count != 2 || !received.Contains(("Tut_03", 3u, 71L, true)) ||
                !received.Contains(("Tut_03", 4u, 81L, true))) throw new Exception("Lost a retried final");
            Queue("Tut_03", 5, 91);
            Queue("Tut_04", 6, 92);
            Call(sender, "Reset");
            Deliver();
            Deliver();
            if (received.Count != 2) throw new Exception("Queued report survived reset");
        } finally { registry.Remove(addon); }
    }

    private void VerifyDps(Assembly asm, Type packetType) {
        var tracker = Activator.CreateInstance(AccessTools.TypeByName("BossRule.FightTracker"), true);
        var server = AccessTools.Field(asm.GetType("SSMP.Game.BossDpsServer", true), "_current").GetValue(null);
        var board = Field(server, "_board");
        var active = (IDictionary)Field(board, "_active");
        if (((IDictionary)Field(board, "_rounds")).Count != 0) throw new Exception("Expected idle DPS board");
        const string scene = "Probe_DPS";
        try {
            Call(tracker, "Start", scene, "boss", Array.Empty<ushort>());
            if (active.Contains(scene)) throw new Exception("Empty roster started a DPS round");
            Call(tracker, "Start", scene, "boss", new ushort[] { 1 });
            Check(active.Contains(scene), "boss DPS start hook");
            var first = active[scene];
            // With no spectators BossRule returns null to its broadcaster even though the fight ended.
            if (Call(tracker, "Left", (ushort)1) != null || active.Contains(scene))
                throw new Exception("Last fighter left an active DPS round");
            Call(tracker, "Start", scene, "boss", new ushort[] { 1 });
            Call(tracker, "BossDefeated");
            var finishes = (IList)Field(Call(board, "Drain", System.Diagnostics.Stopwatch.GetTimestamp()), "Finishes");
            Check(finishes.Count == 2 && finishes[0] == first && (byte)Field(first, "Kind") == 2 &&
                (byte)Field(finishes[1], "Kind") == 1 && (uint)Field(finishes[1], "Round") > (uint)Field(first, "Round"),
                "boss DPS outcome hook");
        } finally { Call(server, "Clear"); }
        object RoundTrip(object value) {
            var packet = Activator.CreateInstance(packetType);
            Call(value,"WriteData",packet);
            var read = Activator.CreateInstance(packetType,new object[]{Call(packet,"ToArray")});
            var copy = Activator.CreateInstance(value.GetType(),true);
            Call(copy,"ReadData",read);
            return copy;
        }
        var begin = Activator.CreateInstance(asm.GetType("SSMP.Game.BossDpsWire+Begin",true));
        AccessTools.Field(begin.GetType(),"Scene").SetValue(begin,"Tut_03");
        AccessTools.Field(begin.GetType(),"Flag").SetValue(begin,"defeatedMossMother");
        AccessTools.Field(begin.GetType(),"Round").SetValue(begin,9u);
        var beginRead = RoundTrip(begin);
        Check((string)Field(beginRead,"Scene") == "Tut_03" && (string)Field(beginRead,"Flag") == "defeatedMossMother" &&
            (uint)Field(beginRead,"Round") == 9u, "boss DPS begin roundtrip");
        var report = Activator.CreateInstance(asm.GetType("SSMP.Game.BossDpsWire+Report",true));
        AccessTools.Field(report.GetType(),"Scene").SetValue(report,"Tut_03");
        AccessTools.Field(report.GetType(),"Round").SetValue(report,9u);
        AccessTools.Field(report.GetType(),"Damage").SetValue(report,1234L);
        AccessTools.Field(report.GetType(),"Hits").SetValue(report,12u);
        AccessTools.Field(report.GetType(),"Final").SetValue(report,true);
        var reportRead = RoundTrip(report);
        Check((long)Field(reportRead,"Damage") == 1234L && (uint)Field(reportRead,"Hits") == 12u &&
            (bool)Field(reportRead,"Final"), "boss DPS report roundtrip");
        VerifyQueuedFinals(asm, packetType, report.GetType());
        Check(true, "boss DPS queued finals");
        var result = Activator.CreateInstance(asm.GetType("SSMP.Game.BossDpsWire+Result",true));
        AccessTools.Field(result.GetType(),"Scene").SetValue(result,"Tut_03");
        AccessTools.Field(result.GetType(),"Flag").SetValue(result,"defeatedMossMother");
        AccessTools.Field(result.GetType(),"Round").SetValue(result,9u);
        AccessTools.Field(result.GetType(),"Kind").SetValue(result,(byte)1);
        AccessTools.Field(result.GetType(),"Duration").SetValue(result,12.5f);
        var entries = (IList)Field(result,"Entries");
        var entryType = asm.GetType("SSMP.Game.BossDpsWire+ResultEntry",true);
        var entry = Activator.CreateInstance(entryType,true);
        AccessTools.Field(entryType,"Id").SetValue(entry,(ushort)2);
        AccessTools.Field(entryType,"Name").SetValue(entry,"织梦者A5");
        AccessTools.Field(entryType,"Damage").SetValue(entry,4321L);
        AccessTools.Field(entryType,"Hits").SetValue(entry,21u);
        entries.Add(entry);
        var resultRead = RoundTrip(result);
        var readEntries = (IList)Field(resultRead,"Entries");
        Check(readEntries.Count == 1 && (string)Field(readEntries[0],"Name") == "织梦者A5" &&
            (long)Field(readEntries[0],"Damage") == 4321L && (float)Field(resultRead,"Duration") == 12.5f,
            "boss DPS result roundtrip");
        var rules = asm.GetType("SSMP.Game.BossDpsRules",true);
        Check((bool)AccessTools.Method(rules,"IsBoss").Invoke(null,new object[]{"Dancer A|Dancer B","Dancer B(Clone)","Root/Dancer B(Clone)"}) &&
            !(bool)AccessTools.Method(rules,"IsBoss").Invoke(null,new object[]{"Dancer A","Dancer B","Root/Dancer B"}),
            "boss DPS body matching");
        var dpsEntryType = asm.GetType("SSMP.Game.BossDpsEntry",true);
        var listType = typeof(List<>).MakeGenericType(dpsEntryType);
        var list = (IList)Activator.CreateInstance(listType);
        var e1 = Activator.CreateInstance(dpsEntryType,true);
        AccessTools.Field(dpsEntryType,"Id").SetValue(e1,(ushort)1);
        AccessTools.Field(dpsEntryType,"Name").SetValue(e1,"织梦者A5");
        AccessTools.Field(dpsEntryType,"Damage").SetValue(e1,300L);
        AccessTools.Field(dpsEntryType,"Hits").SetValue(e1,10u);
        var e2 = Activator.CreateInstance(dpsEntryType,true);
        AccessTools.Field(dpsEntryType,"Id").SetValue(e2,(ushort)2);
        AccessTools.Field(dpsEntryType,"Name").SetValue(e2,"小骑士2");
        AccessTools.Field(dpsEntryType,"Damage").SetValue(e2,100L);
        AccessTools.Field(dpsEntryType,"Hits").SetValue(e2,4u);
        list.Add(e2); list.Add(e1);
        var lines = (IList)AccessTools.Method(rules,"ChatLines").Invoke(null,new object[]{(byte)1,2.0,list});
        Check(lines.Count == 3 && ((string)lines[0]).Contains("全队伤害 400") && ((string)lines[1]).StartsWith("#1 织梦者A5") &&
            ((string)lines[1]).Contains("占比 75.0%"), "boss DPS settlement lines");
    }

    private void CaptureDps(Assembly asm) {
        var panel = Activator.CreateInstance(asm.GetType("SSMP.Game.BossDpsPanel",true), true);
        var entryType = asm.GetType("SSMP.Game.BossDpsEntry",true);
        var listType = typeof(List<>).MakeGenericType(entryType);
        var list = (IList)Activator.CreateInstance(listType);
        var cap = (int)asm.GetType("SSMP.CoopLimit").GetField("Total").GetRawConstantValue();
        var names = new[]{"霜冠", "绯印", "青藤", "流焰", "星月"}.Take(cap)
            .Select(prefix => prefix + "一二三四五六七八九十一二三四五六七八").ToArray();
        for (ushort id = 1; id <= cap; id++) {
            var name = names[id-1];
            long damage = id == cap ? 0 : (cap-id) * 100;
            uint hits = (uint)(damage / 10);
            var entry = Activator.CreateInstance(entryType,true);
            AccessTools.Field(entryType,"Id").SetValue(entry,id);
            AccessTools.Field(entryType,"Name").SetValue(entry,name);
            AccessTools.Field(entryType,"Damage").SetValue(entry,damage);
            AccessTools.Field(entryType,"Hits").SetValue(entry,hits);
            list.Add(entry);
        }
        Call(panel,"Show",(byte)1,48.6,list);
        Canvas.ForceUpdateCanvases();
        var root = (RectTransform)Field(panel,"_root");
        var body = (Text)Field(panel, "_body");
        bool Fits(string title) {
            Canvas.ForceUpdateCanvases();
            var lines = body.text.Split('\n');
            return root.gameObject.activeSelf && root.GetComponentsInChildren<Text>().Any(t=>t.text==title) &&
                lines.Length == cap+1 && names.Select((name, i) => lines[i+1].Contains(name) &&
                    lines[i+1].Contains("伤害") && lines[i+1].Contains("DPS") && lines[i+1].Contains("占比")).All(ok=>ok) &&
                body.cachedTextGenerator.lineCount == cap+1 && body.preferredHeight <= root.rect.height-76;
        }
        Check(Fits("首领战胜利"), "boss DPS panel layout");
        var victory = body.text;
        Call(panel,"Show",(byte)2,48.6,list);
        Check(Fits("首领战失败（团灭）") && body.text == victory, "boss DPS full roster wipe");
        var canvas = root.GetComponentInParent<Canvas>().rootCanvas;
        var original = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance);
        var camera = new GameObject("DPS proof").AddComponent<Camera>();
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
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Paths.GameRootPath,"dps-sample.png"),image.EncodeToPNG());
        } finally {
            canvas.worldCamera = original.worldCamera;
            canvas.planeDistance = original.planeDistance;
            canvas.renderMode = original.renderMode;
            RenderTexture.active = prior;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(camera.gameObject);
            Destroy(image);
            Call(panel,"Clear");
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
        Check(!(bool)Get(settings,"DoubleMobHealth") && (bool)Get(settings,"RallyAtBoss") &&
            (bool)Get(settings,"BossWaitRule") && (byte)Get(settings,"RebindsPerFight") == (five ? 2 : 1) &&
            (bool)Get(settings,"RebindEnabled") && (bool)Get(settings,"KeepLadders") && !(bool)Get(settings,"DynamicDifficulty") &&
            (byte)Get(settings,"BossHealthFixed") == 0 && (byte)Get(settings,"BossHealthPerPlayer") == (five ? 75 : 50),
            five ? "scheme A five-player defaults" : "classic 4P defaults");
        VerifyDps(asm, packetType);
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
