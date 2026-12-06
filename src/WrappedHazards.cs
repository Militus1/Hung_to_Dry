// More dangers that must not reach a wrapped player's hidden real body (found in the 6 Dec bug audit), plus two small tidy-ups.
//
// A wrapped player's real body stays hidden where they were caught (or where it was moved to, often 8 to 12 m from the cocoon).
// The game still treats it as a living player for:
// - drowning: PlayerControllerB.SetFaceUnderwaterFilters drowns a player whose own camera is inside water (a flooded moon);
// - the Earth Leviathan: SandWormAI.OnCollideWithPlayer eats any local player it touches, with no "can this player be targeted";
// - explosions: Landmine.SpawnExplosion (mines, lightning, Old Bird rockets, ...) hits every player collider in range.
// Drowning is simply ignored while wrapped. The Earth Leviathan and explosions are measured from the cocoon instead, the same
// rule as the Old Bird's stomp (OldBirdStompWrapped.cs): what happens at the cocoon counts, what happens at the hidden body
// does not (Matthew, 6 Dec: otherwise a wrapped player dies without knowing why while they still had time left).
using System;
using System.Reflection;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    // Drowning. The water's trigger marks the hidden body as under water again every physics step; clearing the mark just before
    // the game's check makes it take its own "not under water" path (no filter, the breath timer recovers, the server is told).
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.SetFaceUnderwaterFilters))]
    internal static class WrappedNoDrownPatch
    {
        private static void Prefix(PlayerControllerB __instance)
        {
            try { if (__instance.isUnderwater && Cocoon.IsCocooned(__instance)) __instance.isUnderwater = false; }
            catch (Exception) { }
        }
    }

    // The Earth Leviathan does not eat a wrapped player's hidden body ...
    [HarmonyPatch(typeof(SandWormAI), nameof(SandWormAI.OnCollideWithPlayer))]
    internal static class WrappedNoWormPatch
    {
        private static bool Prefix(Collider other)
        {
            try
            {
                PlayerControllerB p = other != null ? other.gameObject.GetComponent<PlayerControllerB>() : null;
                if (p != null && Cocoon.IsCocooned(p))
                {
                    Plugin.Verbose("An Earth Leviathan touched a wrapped player's hidden body: ignored.");
                    return false;
                }
            }
            catch (Exception) { }
            return true;
        }
    }

    // ... but it does eat this game's own wrapped player when their cocoon is inside it while it is out of the ground. The game
    // only notices objects tagged "Player" inside the worm's trigger colliders, and the cocoon is not one, so this looks itself.
    [HarmonyPatch(typeof(SandWormAI), nameof(SandWormAI.Update))]
    internal static class WrappedWormAtCocoonPatch
    {
        private static void Postfix(SandWormAI __instance)
        {
            try
            {
                if (__instance.isEnemyDead || !__instance.emerged) return;
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || me.isPlayerDead || !Cocoon.IsCocooned(me)) return;
                Transform part = me.deadBody != null && me.deadBody.bodyParts != null && me.deadBody.bodyParts.Length > 6 && me.deadBody.bodyParts[6] != null ? me.deadBody.bodyParts[6].transform : null;
                if (part == null) return;
                Vector3 at = part.position;
                foreach (EnemyAICollisionDetect d in __instance.GetComponentsInChildren<EnemyAICollisionDetect>())
                {
                    if (d == null || d.mainScript != __instance) continue;
                    foreach (Collider c in d.GetComponents<Collider>())
                    {
                        if (c == null || !c.enabled || !c.isTrigger || !Inside(c, at)) continue;
                        Plugin.Log.LogInfo("An Earth Leviathan came up through player " + me.playerClientId + "'s cocoon: it eats them.");
                        __instance.EatPlayer(me);
                        return;
                    }
                }
            }
            catch (Exception e) { Plugin.Dbg("Earth Leviathan against a cocoon failed: " + e.Message); }
        }

        // Is the point inside the collider? ClosestPoint only works on box, sphere, capsule and convex mesh colliders; for any
        // other kind the collider's bounding box is used.
        private static bool Inside(Collider c, Vector3 at)
        {
            MeshCollider mesh = c as MeshCollider;
            if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (mesh != null && mesh.convex))
                return (c.ClosestPoint(at) - at).sqrMagnitude < 0.0001f;
            return c.bounds.Contains(at);
        }
    }

    // Explosions. The game's own hit on the hidden body is refused in WrappedNoShotPatch / WrappedNoKickPatch (cause Blast);
    // here, after the explosion, this game's own wrapped player is hit if their cocoon is in range (same ranges, same damage).
    [HarmonyPatch(typeof(Landmine), nameof(Landmine.SpawnExplosion))]
    internal static class WrappedBlastPatch
    {
        internal static bool FromCocoon;   // true only while this patch itself is hurting the player

        private static void Postfix(Vector3 explosionPosition, float killRange, float damageRange, int nonLethalDamage)
        {
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || me.isPlayerDead || !Cocoon.IsCocooned(me)) return;
                Transform part = me.deadBody != null && me.deadBody.bodyParts != null && me.deadBody.bodyParts.Length > 6 ? me.deadBody.bodyParts[6].transform : null;
                if (part == null) return;   // no cocoon to measure from: nothing to hit
                float d = Vector3.Distance(part.position, explosionPosition);
                if (d >= killRange && d >= damageRange)
                {
                    if (Vector3.Distance(me.transform.position, explosionPosition) < damageRange)
                        Plugin.Dbg("Explosion near player " + me.playerClientId + "'s hidden body but " + d.ToString("0.0") + " m from their cocoon: no damage.");
                    return;
                }
                FromCocoon = true;
                try
                {
                    if (d < killRange)
                    {
                        Plugin.Log.LogInfo("Explosion " + d.ToString("0.0") + " m from player " + me.playerClientId + "'s cocoon: it kills them.");
                        me.KillPlayer(Vector3.zero, spawnBody: true, CauseOfDeath.Blast);
                    }
                    else
                    {
                        Plugin.Log.LogInfo("Explosion " + d.ToString("0.0") + " m from player " + me.playerClientId + "'s cocoon: " + nonLethalDamage + " damage.");
                        me.DamagePlayer(nonLethalDamage, hasDamageSFX: true, callRPC: true, CauseOfDeath.Blast);
                    }
                }
                finally { FromCocoon = false; }
            }
            catch (Exception e) { FromCocoon = false; Plugin.Dbg("Explosion against a wrapped player failed: " + e.Message); }
        }
    }

    // The game's own wrap routine (SandSpiderAI.turnBodyIntoWeb) ends with a look at the body the spider holds. On a joiner's game
    // the "hang it up" message can arrive just before that last line, the body is no longer held, and the game logs a red
    // NullReferenceException (seen in joiners' logs from 1.8.2 to 1.16.0). The routine's flags are already set by then, so the
    // error is only noise: swallow that one error, and if it ever came earlier in the routine, clear the "busy wrapping" flags it
    // would have left set (a spider that is "wrapping" cannot bite).
    [HarmonyPatch]
    internal static class WrapRoutineQuietPatch
    {
        private static AccessTools.FieldRef<object, SandSpiderAI> owner;   // the spider the routine belongs to
        private static MethodInfo moveNext;
        private static bool looked;

        // the routine's MoveNext, found by Harmony from the coroutine method itself (looked up once: Prepare asks too)
        private static MethodBase TargetMethod()
        {
            if (looked) return moveNext;
            looked = true;
            MethodInfo routine = AccessTools.Method(typeof(SandSpiderAI), nameof(SandSpiderAI.turnBodyIntoWeb));
            moveNext = routine != null ? AccessTools.EnumeratorMoveNext(routine) : null;
            if (moveNext != null)
            {
                // "<>4__this" is the C# compiler's own name for the routine's owner; it can't be written as code
                try { owner = AccessTools.FieldRefAccess<SandSpiderAI>(moveNext.DeclaringType, "<>4__this"); }
                catch (Exception) { owner = null; }
            }
            return moveNext;
        }

        private static bool Prepare()
        {
            bool found = TargetMethod() != null;
            if (!found) Plugin.Log.LogWarning("Could not find the spider's wrap routine; a harmless game error may still show in joiners' logs.");
            return found;
        }

        private static Exception Finalizer(Exception __exception, object __instance, ref bool __result)
        {
            if (!(__exception is NullReferenceException)) return __exception;
            try
            {
                SandSpiderAI s = owner != null ? owner(__instance) : null;
                if (s != null && s.currentlyHeldBody == null) { s.spoolingPlayerBody = false; s.turnBodyIntoWebCoroutine = null; }
                Plugin.Dbg("The spider's wrap routine ended after its body had already been taken from it (hung up or dropped): the game's error is not logged.");
            }
            catch (Exception) { }
            __result = false;   // the routine is over
            return null;
        }
    }

    // See ConfigSync.BeforeSave: a save of the config file never writes the host's values into a joiner's own file.
    [HarmonyPatch(typeof(ConfigFile), nameof(ConfigFile.Save))]
    internal static class ConfigSaveOwnValuesPatch
    {
        private static void Prefix(ConfigFile __instance, out bool __state)
        {
            __state = false;
            try { if (ReferenceEquals(__instance, Plugin.Cfg)) __state = ConfigSync.BeforeSave(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Config sync: could not set your own values aside for the save: " + e.Message);
                try { ConfigSync.AfterSave(); } catch (Exception) { }
            }
        }

        private static void Finalizer(bool __state)
        {
            try { if (__state) ConfigSync.AfterSave(); }
            catch (Exception e) { Plugin.Log.LogWarning("Config sync: could not put the host's values back after the save: " + e.Message); }
        }
    }
}
