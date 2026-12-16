using System;
using System.Linq;
using System.Reflection;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client;

/// <summary>
/// (coop) Compatibility patches for BossRule 0.3.40's Rebind rescue, leaving the companion assembly untouched on disk:
/// - a wider Bind-to-cocoon reach, with its glow scaled to match;
/// - an airborne lethal hit goes down on the floor below the hero, so the cocoon and a later rescue do not hang in
///   mid-air;
/// - freeing this game's own downed player resets held state before the normal release and repairs body, gravity and
///   control afterwards, so a mid-air rescue returns a normal falling hero.
/// </summary>
internal static class RebindFix {
    private const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;
    private const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static bool _installed;
    private static byte _freedKind;
    private static FieldInfo? _lastHazard;
    private static FieldInfo? _lastHitFrame;
    private static PropertyInfo? _isDown;

    internal static void Install() {
        if (_installed) return;
        try {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRule");
            if (assembly == null) return;

            var rule = assembly.GetType("BossRule.RebindRule", false);
            var rebind = assembly.GetType("BossRule.Rebind", false);
            var look = assembly.GetType("BossRule.RebindLook", false);
            var kind = assembly.GetType("BossRule.RebindKind", false);
            var atCocoon = rule?.GetMethod("AtCocoon", BindingFlags.Static | BindingFlags.Public);
            var goDown = rebind?.GetMethod("GoDown", InstanceAny);
            var received = rebind?.GetMethod("Received", InstanceAny);
            if (rule == null || rebind == null || kind == null || atCocoon == null || goDown == null || received == null) {
                Logger.Warn("Rebind fixes: no compatible BossRule Rebind; skipped.");
                return;
            }

            _freedKind = Convert.ToByte(Enum.Parse(kind, "Freed"));
            _lastHazard = rebind.GetField("_lastHazard", StaticNonPublic);
            _lastHitFrame = rebind.GetField("_lastHitFrame", StaticNonPublic);
            _isDown = rebind.GetProperty("IsDown", BindingFlags.Static | BindingFlags.Public);
            if (_lastHazard == null || _lastHitFrame == null || _isDown == null) {
                Logger.Warn("Rebind fixes: BossRule Rebind fields changed; skipped.");
                return;
            }

            var harmony = new Harmony("silkbound.ssmp.zh.rebind");
            harmony.Patch(atCocoon, prefix: new HarmonyMethod(typeof(RebindFix), nameof(AtCocoonPrefix)));
            var reachGlow = look?.GetMethod("ReachGlow", StaticNonPublic);
            if (reachGlow != null)
                harmony.Patch(reachGlow, postfix: new HarmonyMethod(typeof(RebindFix), nameof(ReachGlowPostfix)));
            harmony.Patch(goDown, prefix: new HarmonyMethod(typeof(RebindFix), nameof(GoDownPrefix)));
            harmony.Patch(received,
                prefix: new HarmonyMethod(typeof(RebindFix), nameof(ReceivedPrefix)),
                postfix: new HarmonyMethod(typeof(RebindFix), nameof(ReceivedPostfix)));
            _installed = true;
            Logger.Info("ZH rebind fixes installed");
        } catch (Exception e) {
            Logger.Warn("Cannot install rebind fixes: " + e.Message);
        }
    }

    private static bool AtCocoonPrefix(float __0, float __1, ref bool __result) {
        __result = ReviveRules.AtCocoon(__0, __1);
        return false;
    }

    private static void ReachGlowPostfix(SpriteRenderer? __result) {
        if (__result == null) return;
        var scale = ReviveRules.GlowScale;
        var t = __result.transform;
        var local = t.localScale;
        t.localScale = new Vector3(local.x * scale, local.y * scale, local.z);
    }

    /// <summary>
    /// Before BossRule captures the down position: a non-hazard lethal hit taken in the air goes down on the floor
    /// below, so the held hero, its cocoon and the real death if not rescued are not left hanging in mid-air.
    /// </summary>
    private static void GoDownPrefix(HeroController __0) {
        try {
            if (__0 == null) return;
            if (!NoHazardHit()) return;
            var onGround = __0.CheckTouchingGround();
            if (!ReviveRules.GroundsDown(false, onGround)) return;

            var at = __0.transform.position;
            var ground = __0.FindGroundPoint(at, true);
            var drop = at.y - ground.y;
            if (!ReviveRules.UsableGroundDrop(drop, ReviveRules.MaxGroundDrop)) return;

            ground.z = at.z;
            __0.transform.position = ground;
            var body = __0.Body;
            if (body != null) body.position = new Vector2(ground.x, ground.y);
        } catch (Exception e) {
            Logger.Warn("Rebind down ground snap failed: " + e.Message);
        }
    }

    private static bool NoHazardHit() {
        if (_lastHazard?.GetValue(null) is not HazardType hazard || _lastHitFrame?.GetValue(null) is not int hitFrame)
            return false;
        var hazardDown = hazard is not (HazardType.ENEMY or HazardType.NON_HAZARD or HazardType.EXPLOSION) &&
                         hitFrame == Time.frameCount;
        return !hazardDown;
    }

    private static void ReceivedPrefix(object __0, out bool __state) {
        __state = false;
        try {
            __state = OwnFreed(__0);
            if (!__state) return;
            var hero = HeroController.SilentInstance;
            if (hero == null) return;
            // A held hero may carry binding, attacking, swimming or other stale flags from the hit that downed it.
            // Reset it before BossRule releases body, gravity, control, heal and invulnerability.
            hero.ResetState();
        } catch (Exception e) {
            Logger.Warn("Rebind revive state reset failed: " + e.Message);
        }
    }

    private static void ReceivedPostfix(bool __state) {
        try {
            // BossRule clears IsDown during Received. Preserve the prefix decision
            // so restoration still runs after that normal state transition.
            if (!__state) return;
            var hero = HeroController.SilentInstance;
            if (hero == null) return;
            var body = hero.Body;
            if (body != null && body.bodyType != RigidbodyType2D.Dynamic) body.bodyType = RigidbodyType2D.Dynamic;
            if (!hero.IsGravityApplied && !hero.IsBlocked(HeroLockStates.GravityLocked)) hero.TryRestoreGravity();
            if (hero.controlReqlinquished && !hero.cState.dead && !hero.IsBlocked(HeroLockStates.ControlLocked))
                hero.RegainControl();
            HeroBox.Inactive = false;
        } catch (Exception e) {
            Logger.Warn("Rebind revive state repair failed: " + e.Message);
        }
    }

    private static bool OwnFreed(object? message) {
        if (message == null) return false;
        var type = message.GetType();
        var yours = type.GetField("Yours")?.GetValue(message) is true;
        var kind = type.GetField("Kind")?.GetValue(message);
        if (kind == null) return false;
        var down = _isDown?.GetValue(null) is true;
        return ReviveRules.RestoresOnFreed(yours, Convert.ToByte(kind), _freedKind, down);
    }
}
