using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound 0.3.27) A black-threaded enemy's black-thread attack (Act 3's <c>BlackThreadState</c>: the void it spits,
/// Garmond's machine gun) as in the scene host's game. The game runs it from C#, not from the enemy's FSM: a coroutine
/// picks the moment and <c>DoAttack</c> switches on one of the attack objects made at start-up. SSMP replays FSM
/// actions only, so the other players never saw the scene host's attacks, while each copy ran a loop of its own, on its
/// own clock and its own random pick, at its own game's hero. A copy now runs none (<see cref="RunsOwnAttacks"/>): the
/// scene host's attack is sent (which of the enemy's attacks, by its place in the list, and where it sits and faces)
/// and the copy switches on its own object for it the same way; a cancel (a stun, a death) is sent too. The attack
/// object's own FSM then plays in each game. Whether the enemy is threaded at all is the scene host's too (see
/// <see cref="SetsUpOwnThread"/>).
/// </summary>
internal class BlackThreadAttackComponent : EntityComponent {
    private static readonly AccessTools.FieldRef<BlackThreadState, BlackThreadAttack[]> AttacksOf =
        AccessTools.FieldRefAccess<BlackThreadState, BlackThreadAttack[]>("attacks");

    private static readonly AccessTools.FieldRef<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>> SpawnedOf =
        AccessTools.FieldRefAccess<BlackThreadState, Dictionary<BlackThreadAttack, GameObject>>("spawnedAttackObjs");

    private static readonly AccessTools.FieldRef<BlackThreadState, GameObject?> ActiveOf =
        AccessTools.FieldRefAccess<BlackThreadState, GameObject?>("activeAttack");

    /// <summary>The component of each scene object's BlackThreadState, for the game's own calls.</summary>
    private static readonly Dictionary<BlackThreadState, BlackThreadAttackComponent> ByHost = new();

    /// <summary>The sent "which": no attack, the attack in progress is cancelled.</summary>
    private const byte Cancel = 0;

    private readonly BlackThreadState? _host;
    private readonly BlackThreadState? _client;

    public BlackThreadAttackComponent(NetClient netClient, ushort entityId, HostClientPair<GameObject> gameObject)
        : base(netClient, entityId, gameObject) {
        _host = gameObject.Host.GetComponent<BlackThreadState>();
        _client = gameObject.Client.GetComponent<BlackThreadState>();
        if (_host != null) ByHost[_host] = this;
    }

    private static readonly Func<BlackThreadState, System.Collections.IEnumerator> ThreadAttackTest =
        AccessTools.MethodDelegate<Func<BlackThreadState, System.Collections.IEnumerator>>(
            AccessTools.Method(typeof(BlackThreadState), "ThreadAttackTest"));

    private static readonly AccessTools.FieldRef<BlackThreadState, Coroutine?> AttackTestOf =
        AccessTools.FieldRefAccess<BlackThreadState, Coroutine?>("attackTestRoutine");

    /// <summary>
    /// In place of the game's <c>StartAttackTest</c> (as it does: no chosen attack, no test; a running one restarted):
    /// the attack loop, aimed (<see cref="Aimed"/>). None on a copy, which takes the scene host's attacks.
    /// </summary>
    public static void StartAttackTest(BlackThreadState state) {
        if (!RunsOwnAttacks(state) || !ChosenOf(state)) return;
        if (AttackTestOf(state) is { } running) state.StopCoroutine(running);
        AttackTestOf(state) = state.StartCoroutine(Aimed(ThreadAttackTest(state), state, tells: true));
    }

    /// <summary>After the game's <c>SetupThreaded</c>: its range wait, if it started one, restarted aimed.</summary>
    private static void AimRangeWait(BlackThreadState state) {
        if (WaitRangeOf(state) is not { } waiting || !state.isActiveAndEnabled) return;
        state.StopCoroutine(waiting);
        WaitRangeOf(state) = state.StartCoroutine(Aimed(WaitForInRange(state), state));
    }

    /// <summary>Each coroutine type's hero field (the Transform its first step takes from the hero).</summary>
    private static readonly Dictionary<Type, System.Reflection.FieldInfo?> HeroFields = new();

    /// <summary>
    /// The game's coroutine (the attack loop, the range wait), its hero swapped for <see cref="Target"/> after its first
    /// step takes it (both use it only after a yield, the range wait at most once before). Patching the coroutines' own
    /// code did not take: their MoveNext ran unpatched (live, 2026-11-27: a step by hand kept this game's hero).
    /// </summary>
    /// <remarks>
    /// (Silkbound) <paramref name="tells"/>: the attack loop's, whose tell (the enemy faded to black before its attack
    /// and back after) is sent as it starts and as it turns back (<see cref="Told"/>).
    /// </remarks>
    private static System.Collections.IEnumerator Aimed(System.Collections.IEnumerator inner, BlackThreadState state,
        bool tells = false) {
        if (!inner.MoveNext()) yield break;
        var type = inner.GetType();
        if (!HeroFields.TryGetValue(type, out var field)) {
            HeroFields[type] = field = type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .FirstOrDefault(f => f.Name.StartsWith("<hero>") && f.FieldType == typeof(Transform));
            if (field == null) Logger.Error($"(coop) {type.Name}: no hero to aim at the nearest player");
        }

        field?.SetValue(inner, Target(state));
        yield return inner.Current;
        var black = false;
        while (inner.MoveNext()) {
            if (tells) black = Told(state, black);
            yield return inner.Current;
        }
    }

    // ---- (Silkbound) the attack's tell ----
    // The game's attack loop fades the enemy to black (its pulse stopped) once it sings, attacks, and fades it back after
    // (pulse restarted): from C#, not its FSM, so a copy (which runs no loop) never darkened, and a friend got the void
    // attack out of an enemy that gave no warning. The scene host's fades are sent; a copy runs the game's own fade.

    private static readonly AccessTools.FieldRef<BlackThreadState, Coroutine?> PulseOf =
        AccessTools.FieldRefAccess<BlackThreadState, Coroutine?>("pulseRoutine");

    private static readonly AccessTools.FieldRef<BlackThreadState, tk2dSprite[]> SpritesOf =
        AccessTools.FieldRefAccess<BlackThreadState, tk2dSprite[]>("tk2dSprites");

    private static readonly AccessTools.FieldRef<BlackThreadState, Color[]> InitialColoursOf =
        AccessTools.FieldRefAccess<BlackThreadState, Color[]>("initialColors");

    private static readonly Action<BlackThreadState> StopPulse =
        AccessTools.MethodDelegate<Action<BlackThreadState>>(AccessTools.Method(typeof(BlackThreadState), "StopPulseRoutine"));

    private static readonly Action<BlackThreadState> StartPulse =
        AccessTools.MethodDelegate<Action<BlackThreadState>>(AccessTools.Method(typeof(BlackThreadState), "StartPulseRoutine"));

    /// <summary>The sent "which" of the tell: faded to black (the attack is coming), faded back (it is over).</summary>
    private const byte TintIn = byte.MaxValue - 1, TintOut = byte.MaxValue - 2;

    /// <summary>
    /// After a step of the scene host's attack loop: black (forced to sing, its pulse stopped: only between the fade's
    /// start and the fade back's end) begun or ended is sent. The fade back starts as the sing ends.
    /// </summary>
    private static bool Told(BlackThreadState state, bool was) {
        var black = state.IsInForcedSing && PulseOf(state) == null;
        if (black != was && ByHost.TryGetValue(state, out var component) && !component.IsControlled) {
            var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
            data.Packet.Write(black ? TintIn : TintOut);
            component.SendData(data);
        }

        return black;
    }

    /// <summary>The copy's fade in progress, and whether it last faded to black (a fade back follows only one).</summary>
    private Coroutine? _fade;
    private bool _black;

    /// <summary>On a copy: the scene host's fade, run as the game's attack loop runs it.</summary>
    private void Fade(bool toBlack) {
        // a fade back after this copy's own reset or death (its colours put back already) is not run
        if (_client == null || !_client.isActiveAndEnabled || !_client.IsVisiblyThreaded || (!toBlack && !_black)) return;
        _black = toBlack;
        if (_fade != null) _client.StopCoroutine(_fade);
        _fade = _client.StartCoroutine(Fading(_client, toBlack));
    }

    private static System.Collections.IEnumerator Fading(BlackThreadState copy, bool toBlack) {
        StopPulse(copy);
        var sprites = SpritesOf(copy);
        var initial = InitialColoursOf(copy);
        var from = sprites.Select(sprite => sprite ? sprite.color : Color.black).ToArray();
        var duration = GlobalSettings.Effects.BlackThreadEnemyAttackTintDuration;
        var curve = GlobalSettings.Effects.BlackThreadEnemyAttackTintCurve;
        for (var elapsed = 0f; elapsed <= duration; elapsed += Time.deltaTime) {
            var t = curve.Evaluate(elapsed / duration);
            for (var i = 0; i < sprites.Length; i++) {
                if (sprites[i]) sprites[i].color = toBlack ? Color.Lerp(from[i], Color.black, t) : Color.Lerp(Color.black, initial[i], t);
            }

            yield return null;
        }

        if (!toBlack) StartPulse(copy);
    }

    /// <summary>This game followed the enemy on its copy (InitializeClient) until a takeover.</summary>
    private bool _followed;

    public override void InitializeClient(uint sceneHostEpoch) {
        _followed = true;
    }

    /// <summary>
    /// (Silkbound) What this game saw of another's threading before it ran the enemy is stale now: a hand-back keeps
    /// the original's own unless the runner sends its threading meanwhile.
    /// </summary>
    public override void MakeFollower(uint epoch) {
        _seen = null;
        base.MakeFollower(epoch);
    }

    /// <summary>
    /// A takeover (this game followed the enemy and now runs it): the original SSMP shows again takes the threading the
    /// copy showed (<see cref="Follow"/>), not a roll of this game's own (and no second doubling of the health the copy
    /// already had). Before its first Start (the usual case: an original stays off while this game follows) its own set-up
    /// takes it; after one, it is redone now.
    /// </summary>
    public override void InitializeHost(uint sceneHostEpoch) {
        if (!_followed || _host == null) return;
        _followed = false;
        if (_seen is not { } seen) return;
        _mirror = seen;
        // its Start's set-up has not run yet (the game's own hasStarted was already set at takeovers seen live)
        if (!SetUpOnce.TryGetValue(_host, out _)) return;
        // its own threading (a roll, a wait, an attack loop) ends; the set-up the reset runs follows the copy's
        if (IsThreadedOf(_host) || _host.IsVisiblyThreaded) _host.ResetThreaded();
        else SetupThreaded(_host, false);
    }

    // ---- (Silkbound 0.3.27) whether the enemy is black-threaded at all ----
    // Each game rolls it per enemy (15%, BlackThreadState.SetupThreaded, kept in its own SceneData), then a threaded one
    // waits for its hero within 8 units for 2 s (or a hit), sings and turns black. So the scene host's threaded enemy was
    // an ordinary one on a friend's screen (live: Under_07's Pilgrim Staff, 70 health and threaded for the host, not for
    // the friend), with void attacks out of it, while each copy rolled its own. The scene host's set-up is sent now and
    // the copies do none of their own; a takeover keeps it.

    private static readonly AccessTools.FieldRef<BlackThreadState, bool> IsThreadedOf =
        AccessTools.FieldRefAccess<BlackThreadState, bool>("isThreaded");

    private static readonly AccessTools.FieldRef<BlackThreadState, bool> ThreadedOnEnableOf =
        AccessTools.FieldRefAccess<BlackThreadState, bool>("startAlreadyBlackThreadedOnEnable");

    private static readonly AccessTools.FieldRef<BlackThreadState, BlackThreadAttack?> ChosenOf =
        AccessTools.FieldRefAccess<BlackThreadState, BlackThreadAttack?>("chosenAttack");

    private static readonly AccessTools.FieldRef<BlackThreadState, bool> HasChosenOf =
        AccessTools.FieldRefAccess<BlackThreadState, bool>("hasChosenAttack");

    private static readonly AccessTools.FieldRef<BlackThreadState, Coroutine?> WaitRangeOf =
        AccessTools.FieldRefAccess<BlackThreadState, Coroutine?>("waitRangeRoutine");

    private static readonly Action<BlackThreadState, bool> SetupThreaded =
        AccessTools.MethodDelegate<Action<BlackThreadState, bool>>(AccessTools.Method(typeof(BlackThreadState), "SetupThreaded"));

    private static readonly Action<BlackThreadState, float> SetAmount =
        AccessTools.MethodDelegate<Action<BlackThreadState, float>>(AccessTools.Method(typeof(BlackThreadState), "SetBlackThreadAmount"));

    private static readonly Func<BlackThreadState, System.Collections.IEnumerator> WaitForActive =
        AccessTools.MethodDelegate<Func<BlackThreadState, System.Collections.IEnumerator>>(
            AccessTools.Method(typeof(BlackThreadState), "WaitForActive"));

    private static readonly Func<BlackThreadState, System.Collections.IEnumerator> WaitForInRange =
        AccessTools.MethodDelegate<Func<BlackThreadState, System.Collections.IEnumerator>>(
            AccessTools.Method(typeof(BlackThreadState), "WaitForInRange"));

    /// <summary>The sent "which" of a threading (see <see cref="SendState"/>), after the attack indices.</summary>
    private const byte State = byte.MaxValue;

    /// <summary>
    /// The scene host's threading as last heard: rolled threaded, turned (black), turned at once (threaded from the
    /// start: no sing, no start effect), its chosen attack (place in the list + 1, 0 none).
    /// </summary>
    private readonly record struct Threading(bool Threaded, bool Visible, bool Instant, byte Chosen);

    /// <summary>The scene host's threading, kept by a copy for a takeover.</summary>
    private Threading? _seen;

    /// <summary>The threading a taken-over original's next set-up follows.</summary>
    private Threading? _mirror;

    /// <summary>The BlackThreadStates whose Start has run its set-up (<c>SetupThreaded(isFirst: true)</c>).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BlackThreadState, object> SetUpOnce = new();

    /// <summary>
    /// Instead of the game's <c>SetupThreaded</c> (its roll): whether this BlackThreadState runs its own. A copy does not
    /// (it shows the scene host's); an original this game took over follows the copy's (<see cref="Follow"/>).
    /// </summary>
    public static bool SetsUpOwnThread(BlackThreadState state, bool isFirst) {
        if (state == null) return true;
        if (isFirst) SetUpOnce.AddOrUpdate(state, ByHost);
        if (Entity.OriginalOf(state.gameObject) != null) return false;
        if (!ByHost.TryGetValue(state, out var component) || component._mirror is not { } mirror) return true;
        component._mirror = null;
        Follow(state, mirror);
        component.SendState(state);
        return false;
    }

    /// <summary>
    /// A taken-over original as the scene host's was: threaded or not, turned at once if it was turned (the game's path
    /// for an enemy threaded from the start), else waiting for a player to come near as the game's does.
    /// </summary>
    private static void Follow(BlackThreadState state, Threading seen) {
        if (!seen.Threaded) return;
        IsThreadedOf(state) = true;
        Choose(state, seen.Chosen);
        if (seen.Visible) {
            TurnAtOnce(state);
            if (state.isActiveAndEnabled) StartAttackTest(state);
        } else if (state.isActiveAndEnabled) {
            WaitRangeOf(state) = state.StartCoroutine(Aimed(WaitForInRange(state), state));
        }

        Logger.Info($"(coop) {state.name}: threaded as the scene host's was (turned {seen.Visible})");
    }

    /// <summary>The scene host's chosen attack for this one (the list is the same prefab's in each game).</summary>
    private static void Choose(BlackThreadState state, byte chosen) {
        var list = Attacks(state);
        if (chosen == 0 || chosen > list.Length || list[chosen - 1] is not { } attack) return;
        ChosenOf(state) = attack;
        HasChosenOf(state) = true;
    }

    /// <summary>Turned with no sing and no start effect, as the game turns an enemy threaded from the start.</summary>
    private static void TurnAtOnce(BlackThreadState state) {
        ThreadedOnEnableOf(state) = true;
        if (!state.isActiveAndEnabled) return;   // its OnEnable turns it
        state.StartCoroutine(WaitForActive(state));
        SetAmount(state, 1f);
    }

    /// <summary>After the game's <c>SetupThreaded</c>: its range wait aimed, and in the scene host's game, sent.</summary>
    public static void ThreadSetUp(BlackThreadState state) {
        if (state == null) return;
        AimRangeWait(state);
        SetUp(state);
    }

    /// <summary>After the game's <c>SetupThreaded</c> and <c>SetVisiblyThreaded</c> in the scene host's game: sent.</summary>
    public static void SetUp(BlackThreadState state) {
        if (state != null && ByHost.TryGetValue(state, out var component)) component.SendState(state);
    }

    private void SendState(BlackThreadState state) {
        if (IsControlled) return;
        var chosen = ChosenOf(state) is { } attack ? Array.IndexOf(Attacks(state), attack) + 1 : 0;
        var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
        data.Packet.Write(State);
        data.Packet.Write((byte) ((IsThreadedOf(state) ? 1 : 0) | (state.IsVisiblyThreaded ? 2 : 0) |
                                  (ThreadedOnEnableOf(state) ? 4 : 0)));
        data.Packet.Write((byte) System.Math.Clamp(chosen, 0, byte.MaxValue));
        SendData(data);
        if (IsThreadedOf(state)) Logger.Info($"(coop) {state.name}: threaded, sent (turned {state.IsVisiblyThreaded})");
    }

    /// <summary>
    /// A copy shown as the scene host's enemy is: it turns as that one did (its sing comes with the animation), or at
    /// once if that one was threaded from the start or this player arrived after; turned back by the game's own reset.
    /// </summary>
    private static void Show(BlackThreadState copy, Threading seen, bool live) {
        Choose(copy, seen.Chosen);
        if (seen.Visible && !copy.IsVisiblyThreaded) {
            IsThreadedOf(copy) = true;
            if (live && !seen.Instant && copy.isActiveAndEnabled) copy.BecomeThreadedNoSing();
            else TurnAtOnce(copy);
            Logger.Info($"(coop) {copy.name}: black-threaded as in the scene host's game");
        } else if (!seen.Visible && copy.IsVisiblyThreaded) {
            copy.ResetThreaded();
        }
    }

    /// <summary>Whether an enemy has black-thread attacks to follow.</summary>
    public static bool Wanted(GameObject host) => host.GetComponent<BlackThreadState>() != null;

    /// <summary>
    /// Whether this BlackThreadState runs its own attack loop (<c>StartAttackTest</c>): not on a copy, which takes the
    /// scene host's attacks. Not inlined: a check's twin switches it on for copies again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool RunsOwnAttacks(BlackThreadState state) => state == null || Entity.OriginalOf(state.gameObject) == null;

    private static readonly AccessTools.FieldRef<BlackThreadState, Vector2> BufferOf =
        AccessTools.FieldRefAccess<BlackThreadState, Vector2>("activityRangeBuffer");

    /// <summary>
    /// After the game's <c>IsInActiveRange</c> (the enemy within this game's camera view, plus its buffer): also true in
    /// the scene host's game while the enemy is that close to another player (a view the same size around them). Its
    /// attack loop waits while not in range, so an enemy on a friend's screen but off the scene host's never attacked.
    /// </summary>
    public static bool InActiveRange(BlackThreadState state, bool inView) {
        if (inView || !AimsAtNearest() || state == null || !ByHost.TryGetValue(state, out var component) ||
            component.IsControlled) {
            return inView;
        }

        var at = state.transform.position;
        var reach = new Vector2(CameraInfoCache.HalfWidth, CameraInfoCache.HalfHeight) + BufferOf(state);
        var hero = HeroController.instance != null ? HeroController.instance.gameObject : null;
        foreach (var player in PlayerTargetRegistry.GetTrackedPlayers()) {
            if (player == hero || player == null) continue;
            var p = player.transform.position;
            if (Mathf.Abs(p.x - at.x) <= reach.x && Mathf.Abs(p.y - at.y) <= reach.y) {
                if (!component._friendInRange) Logger.Info($"(coop) {state.name}: in range of another player ({player.name})");
                component._friendInRange = true;
                return true;
            }
        }

        component._friendInRange = false;
        return false;
    }

    /// <summary>Whether an attack of this BlackThreadState is out (the game's private IsInAttack).</summary>
    public static bool InAttack(BlackThreadState state) => ActiveOf(state) is { } active && active;

    /// <summary>The enemy's attack list as the game uses it: its own, else the game's default set.</summary>
    private static BlackThreadAttack[] Attacks(BlackThreadState state) =>
        AttacksOf(state) is { Length: > 0 } own ? own : GlobalSettings.Effects.BlackThreadAttacksDefault ?? [];

    /// <summary>After the game's <c>DoAttack</c>: the scene host's attack, sent to the copies.</summary>
    public static void Attacked(BlackThreadState state, BlackThreadAttack attack) {
        if (!ByHost.TryGetValue(state, out var component) || component.IsControlled) return;
        if (ActiveOf(state) is not { } active || !active || !active.activeSelf) return;
        var index = Array.IndexOf(Attacks(state), attack);
        if (index < 0 || index + 1 >= TintOut) return;

        var t = active.transform;
        var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
        data.Packet.Write((byte) (index + 1));
        foreach (var f in new[] {
                     t.localPosition.x, t.localPosition.y, t.localPosition.z, t.localScale.x, t.localScale.y,
                     t.localScale.z, t.localEulerAngles.z
                 }) {
            data.Packet.Write(f);
        }

        component.SendData(data);
        var at = state.transform.position;
        var aim = Aims.TryGetValue(state, out var target) && target ? Vector2.Distance(target.position, at) : -1f;
        Logger.Info($"(coop) {state.name}: black-thread attack {attack.name} sent; its target {aim:0.0} away, this game's " +
                    $"hero {Vector2.Distance(HeroController.instance.transform.position, at):0.0}");
    }

    /// <summary>After the game's <c>CancelAttack</c> ended an attack in progress: sent to the copies.</summary>
    public static void Cancelled(BlackThreadState state) {
        if (!ByHost.TryGetValue(state, out var component) || component.IsControlled) return;
        var data = new EntityNetworkData { Type = EntityComponentType.BlackThreadAttack };
        data.Packet.Write(Cancel);
        component.SendData(data);
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var which = data.Packet.ReadByte();
        if (which == State) {
            var flags = data.Packet.ReadByte();
            _seen = new Threading((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, data.Packet.ReadByte());
            if (IsControlled && _client != null) Show(_client, _seen.Value, !alreadyInSceneUpdate);
            return;
        }

        if (which is TintIn or TintOut) {
            // a late entrant does not replay a fade long over
            if (IsControlled && !alreadyInSceneUpdate) Fade(which == TintIn);
            return;
        }

        var f = new float[which == Cancel ? 0 : 7];
        for (var i = 0; i < f.Length; i++) f[i] = data.Packet.ReadFloat();
        // an attack or its cancel comes from a turned enemy only, and is what a late entrant gets when it was the last
        _seen = new Threading(true, true, true, which == Cancel ? _seen?.Chosen ?? 0 : which);
        if (IsControlled && _client != null && !_client.IsVisiblyThreaded) Show(_client, _seen.Value, false);
        // a late entrant does not replay an attack long over
        if (!IsControlled || alreadyInSceneUpdate || _client == null) return;

        if (which == Cancel) {
            _client.CancelAttack();
            return;
        }

        var list = Attacks(_client);
        if (which - 1 >= list.Length || list[which - 1] is not { } attack ||
            !SpawnedOf(_client).TryGetValue(attack, out var obj) || !obj) {
            return;
        }

        // as DoAttack places it, with the scene host's facing
        obj.SetActive(false);
        var t = obj.transform;
        t.localPosition = new Vector3(f[0], f[1], f[2]);
        t.localScale = new Vector3(f[3], f[4], f[5]);
        var euler = t.localEulerAngles;
        euler.z = f[6];
        t.localEulerAngles = euler;
        obj.SetActive(true);
        // the copy's own CancelAttack (its death, a cancel sent) switches it off as the game's would
        ActiveOf(_client) = obj;
        Logger.Info($"(coop) {_client.name}: the scene host's black-thread attack {attack.name}");
    }

    /// <summary>The last InActiveRange came from another player's view (logged once each time it starts).</summary>
    private bool _friendInRange;

    /// <summary>Each BlackThreadState's stand-in for the hero (see <see cref="Target"/>).</summary>
    private static readonly Dictionary<BlackThreadState, Transform> Aims = new();

    /// <summary>
    /// What a BlackThreadState's attack test (<c>ThreadAttackTest</c>: in range, in sight), its attack's facing
    /// (<c>DoAttack</c>) and its wait to turn (<c>WaitForInRange</c>: within 8 for 2 s) aim at, in place of the game's
    /// <c>HeroController.instance.transform</c>: a stand-in that keeps
    /// itself at the nearest player while this game runs the enemy, at this game's hero otherwise (<see cref="Aim"/>).
    /// The game aims at its own hero only, so in the scene host's game an enemy next to a friend never attacked. The
    /// test takes its target once, as it starts at the enemy's threaded set-up (before SSMP has made its entity),
    /// hence a stand-in that moves rather than a player's transform.
    /// </summary>
    public static Transform Target(BlackThreadState state) {
        if (!AimsAtNearest() || state == null) return HeroController.instance.transform;
        if (Aims.TryGetValue(state, out var aim) && aim) return aim;
        var go = new GameObject("Black Thread Target (coop)");
        // in the enemy's own scene, so it lasts as long as the coroutine that holds it (a boss room loads additively)
        if (state.gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, state.gameObject.scene);
        go.AddComponent<Aim>().State = state;
        go.transform.position = HeroController.instance.transform.position;
        Aims[state] = go.transform;
        return go.transform;
    }

    /// <summary>Not inlined: a check's twin aims at the local hero again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool AimsAtNearest() => true;

    /// <summary>A BlackThreadState's stand-in for the hero, moved before the frame's coroutines run.</summary>
    private sealed class Aim : MonoBehaviour {
        public BlackThreadState? State;

        private void Update() {
            if (State == null) {
                // the enemy is gone (destroyed: the reference still keys its entry)
                if (State is not null) Aims.Remove(State);
                Destroy(gameObject);
                return;
            }

            var hero = HeroController.instance != null ? HeroController.instance.transform : null;
            var nearest = ByHost.TryGetValue(State, out var component) && !component.IsControlled
                ? PlayerTargetRegistry.GetNearestPlayer(State.gameObject)
                : null;
            if (nearest != null) transform.position = nearest.transform.position;
            else if (hero != null) transform.position = hero.position;
        }
    }

    /// <summary>
    /// IL for <c>DoAttack</c>: its <c>HeroController.instance.transform</c> (the attack's facing) becomes
    /// <see cref="Target"/> of the BlackThreadState.
    /// </summary>
    public static void AimAtTarget(ILContext il) {
        var self = il.Method.DeclaringType.Fields.FirstOrDefault(f => f.Name == "<>4__this");
        var c = new ILCursor(il);
        var replaced = 0;
        while (c.TryGotoNext(MoveType.Before,
                   i => i.MatchCall(typeof(HeroController), "get_instance"),
                   i => i.MatchCallvirt(typeof(UnityEngine.Component), "get_transform"))) {
            c.RemoveRange(2);
            c.Emit(OpCodes.Ldarg_0);
            if (self != null) c.Emit(OpCodes.Ldfld, self);
            c.Emit(OpCodes.Call, typeof(BlackThreadAttackComponent).GetMethod(nameof(Target))!);
            replaced++;
        }

        if (replaced == 0) Logger.Error($"(coop) {il.Method.FullName}: no hero lookup to aim at the nearest player");
        else Logger.Info($"(coop) {il.Method.Name}: {replaced} hero lookups aim at the nearest player");
    }

    public override void Destroy() {
        if (_host != null && ByHost.TryGetValue(_host, out var c) && c == this) ByHost.Remove(_host);
    }
}
