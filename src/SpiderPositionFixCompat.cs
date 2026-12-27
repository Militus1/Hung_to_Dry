// SpiderPositionFix (Fandovec03, plugin id fandovec03.SpiderPositionFix) compatibility.
// It patches the bunker spider every frame: it resets agent.speed to spiderSpeed (and to a third whenever the visible body is
// more than 2 m from the path-follower), turns the NavMeshAgent off and on from the onWall flag, steers the body towards the
// path-follower, and sends the body's position to the other players itself (SyncMeshContainerPositionClientRpc from LateUpdate),
// which skips our MeshSyncSurfacePatch. Our trapdoor, ceiling and tree spiders place their body themselves (underground, up on the
// ceiling or in a tree, far from the path-follower), so on them those patches fight ours: crawling spiders, and joiners seeing a
// buried spider at twice the depth. For those spiders only, its per-frame patches are skipped; every other spider keeps them,
// except its body target while the spider is held up at a closed door (HeldUp) or at the foot of its hang wall (AtWallFoot).
// Its types are looked up by name (no reference to its DLL); without SpiderPositionFix nothing is patched here (HeldUp is also
// used by the ceiling spider's own PinModel).
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderPositionFixCompat
    {
        internal const string Guid = "fandovec03.SpiderPositionFix";
        private static bool tried;

        // Void patches of SpiderPositionFix's SpiderPositionPatch, skipped for our own spiders.
        private static readonly string[] VoidPatches =
            { "UpdatePrefix", "UpdatePostfix", "MeshContainerPositionFix", BodyTargetPatch, "MeshMovementPostfixPatch" };
        private const string BodyTargetPatch = "CalculateSpiderPathToPositionPostfix";

        // Our spiders: buried/pulling trapdoor spiders, ceiling or tree ambushers and stalkers, and outdoor tree spiders.
        internal static bool Ours(SandSpiderAI s)
        {
            if (s == null || PlainSpider.Is(s)) return false;
            return Trapdoor.Applies(s) || Ceiling.Ambushing(s) || (Cocoon.SpiderOutdoors(s) && TreePerch.Chosen(s));
        }

        // Held up: the path-follower wants to walk but something (a closed door, almost always) stops it. SpiderPositionFix then
        // freezes the visible body where it is. The game itself lets the body reach up to 2 m ahead, and that is what touches a
        // door's trigger and opens it; with the body frozen short of it the spider stood at the door for good. So while a spider is
        // held up, the game's own body target is left alone. (Timed at closed doors in game: stuck often with that patch, never without.)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool HeldUp(SandSpiderAI s)
        {
            return s != null && !s.onWall && s.agent != null && s.agent.enabled
                && s.agent.velocity.sqrMagnitude <= 1f && s.agent.desiredVelocity.sqrMagnitude > 1f;
        }

        // Called once, as the ship scene starts (with FairAICompat): every plugin has loaded by then.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Type t = pi.Instance.GetType().Assembly.GetType("SpiderPositionFix.Patches.SpiderPositionPatch", false);
                if (t == null)
                {
                    Plugin.Log.LogWarning("SpiderPositionFix found, but not its spider patches: trapdoor and ceiling spiders may move oddly with it.");
                    return;
                }
                Harmony harmony = new Harmony("Militus.HungToDry.SpiderPositionFix");
                int n = 0;
                foreach (string name in VoidPatches)
                {
                    MethodInfo m = AccessTools.Method(t, name);
                    if (m == null || m.ReturnType != typeof(void)) { Plugin.Log.LogWarning("SpiderPositionFix: " + name + " not found, left as is."); continue; }
                    harmony.Patch(m, prefix: new HarmonyMethod(typeof(SpiderPositionFixCompat), name == BodyTargetPatch ? nameof(SkipBodyTarget) : nameof(SkipVoid)));
                    n++;
                }
                // Its CalculateMeshMovement prefix returns false to skip the game's own movement; when skipped here it must say true.
                MethodInfo mesh = AccessTools.Method(t, "MeshMovementPatch");
                if (mesh != null && mesh.ReturnType == typeof(bool))
                {
                    harmony.Patch(mesh, prefix: new HarmonyMethod(typeof(SpiderPositionFixCompat), nameof(SkipBool)));
                    n++;
                }
                Plugin.Log.LogInfo("SpiderPositionFix found: " + n + " of its spider patches leave our trapdoor, ceiling and tree spiders alone.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("SpiderPositionFix patch failed: " + e.Message); Problems.Report("SpiderPositionFix support"); }
        }

        // Each of its patches takes the spider as its first argument (__instance).
        private static bool SkipVoid(SandSpiderAI __0)
        {
            try { return !Ours(__0); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // Also at the foot of the wall it is about to climb: the climb starts once the body is within 0.7 m of floorPosition, but
        // SpiderPositionFix stops the body as soon as the path-follower has arrived (seen at 0.80 m). Walk it the last bit.
        private static bool SkipBodyTarget(SandSpiderAI __0)
        {
            try
            {
                if (Ours(__0) || HeldUp(__0)) return false;
                if (AtWallFoot(__0)) { __0.meshContainerTarget = __0.floorPosition; return false; }
                return true;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        private static bool AtWallFoot(SandSpiderAI s)
        {
            return s.IsOwner && !s.onWall && s.lookingForWallPosition && s.gotWallPositionInLOS && s.agent != null && s.agent.enabled
                && s.agent.velocity.sqrMagnitude <= 1f && Vector3.Distance(s.transform.position, s.floorPosition) < 1f;
        }

        private static bool SkipBool(SandSpiderAI __0, ref bool __result)
        {
            try
            {
                if (!Ours(__0)) return true;
                __result = true; // let the game's own CalculateMeshMovement run
                return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }
    }
}
