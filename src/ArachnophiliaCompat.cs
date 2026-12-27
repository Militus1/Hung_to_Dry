// Arachnophilia (SillySquad, plugin id impulse.Arachnophilia) compatibility: nest-decoration nudge.
// Arachnophilia gives each spider a few fake bodies to wrap and hang as nest decoration ("Extra Cocoons"), but it only starts one
// while the spider is in the game's "back to the nest" state (1), which a patrolling spider reaches only after laying all its webs
// or catching someone. With fewer webs (our NearbyWebLimit, or webs turned off) a spider may never decorate. So, on the spider's
// owner, a patrolling spider that still has decorations left is nudged into that state now and then; Arachnophilia then makes the
// body, and HeldBodyPatrolPatch sends the spider to wrap and hang it. Arachnophilia's own count is read so it stops when done.
// Its types are looked up by name (no reference to its DLL); without Arachnophilia nothing here does anything.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class ArachnophiliaCompat
    {
        internal const string Guid = "impulse.Arachnophilia";
        private const float FirstNudgeSeconds = 20f, NudgeGapSeconds = 30f;
        private static bool tried;
        private static object state;            // Arachnophilia's SandSpiderUpdatePatch.state
        private static FieldInfo countsField, wantedField;
        private static readonly Dictionary<int, float> nextNudge = new Dictionary<int, float>();

        internal static bool Active => state != null;

        // How long a spider stays still after a bite: the game's 0.5 s, or the 2 s Arachnophilia's code rewrite makes it (its WebTimeRange / 2 in the pack).
        internal static float BitePause => Active ? packPause : 0.5f;
        private static float packPause = 2f;   // WebTimeRange / 2 read from its config in Apply; 2 s if that fails

        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Assembly asm = pi.Instance.GetType().Assembly;
                Type upd = asm.GetType("Arachnophilia.Patches.SandSpiderUpdatePatch", false);
                Type st = asm.GetType("Arachnophilia.Patches.SandSpiderState", false);
                FieldInfo sf = upd != null ? AccessTools.Field(upd, "state") : null;
                countsField = st != null ? AccessTools.Field(st, "bodyCounts") : null;
                wantedField = st != null ? AccessTools.Field(st, "randomSpooledBodies") : null;
                state = sf != null ? sf.GetValue(null) : null;
                if (state == null || countsField == null || wantedField == null)
                {
                    state = null;
                    Plugin.Log.LogWarning("Arachnophilia found, but not its nest-body count: no decoration nudge.");
                    return;
                }
                ReadBitePause(asm);
                PatchUnseenSpawn(asm);
                Plugin.Log.LogInfo("Arachnophilia found: patrolling spiders get nudged to make their nest bodies (after-bite pause " + packPause.ToString("0.##") + " s).");
            }
            catch (Exception e) { state = null; Plugin.Log.LogWarning("Arachnophilia patch failed: " + e.Message); Problems.Report("Arachnophilia support"); }
        }

        // Its code rewrite turns the game's 0.5 s after-bite pause into its "Web Placement Interval Variation" setting / 2, using the
        // local config value when it patches. Read the same setting by name (CSync entry: LocalValue, else Value); keep 2 s on failure.
        private static void ReadBitePause(Assembly asm)
        {
            try
            {
                Type cfg = asm.GetType("Arachnophilia.SyncConfig", false);
                if (cfg == null) return;
                PropertyInfo inst = cfg.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
                object c = inst != null ? inst.GetValue(null, null) : null;
                PropertyInfo ep = cfg.GetProperty("WebTimeRange", BindingFlags.Public | BindingFlags.Instance);
                object entry = ep != null && c != null ? ep.GetValue(c, null) : null;
                if (entry == null) return;
                PropertyInfo vp = entry.GetType().GetProperty("LocalValue") ?? entry.GetType().GetProperty("Value");
                object v = vp != null ? vp.GetValue(entry, null) : null;
                if (v is float f && f >= 0f && f < 60f) packPause = f / 2f;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Arachnophilia after-bite pause not read, using 2 s: " + e.Message); }
        }

        // Its fake nest body is created out of thin air at the spider's home node, 3 s after the spider is idle. Seen by a player it
        // looks like a body appearing from nowhere. The creating coroutine (compiler-generated type of InstantiateRagdoll) yields
        // WaitForSeconds(3) once and has no yield after it, so when its MoveNext resumes with a WaitForSeconds as Current, the next
        // statements are the spawn. There we hold it (Current = a short wait, return true, skip the step) while any player can see
        // the spot, for at most MaxHoldSeconds. Every game starts its own copy of that coroutine; only the spider's owner's gets to
        // spawn (see SpawnPrefix).
        private const float HoldStepSeconds = 1f, MaxHoldSeconds = 90f;
        private static FieldInfo coCurrent, coThis;
        private static float nextHoldLog;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> holdStart =
            new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();

        private static void PatchUnseenSpawn(Assembly asm)
        {
            try
            {
                Type co = null;
                foreach (Type t in asm.GetTypes())
                    if (t.Name.StartsWith("<InstantiateRagdoll>") && typeof(IEnumerator).IsAssignableFrom(t)) { co = t; break; }
                MethodInfo move = co != null ? AccessTools.Method(co, "MoveNext") : null;
                coCurrent = co != null ? AccessTools.Field(co, "<>2__current") : null;
                coThis = co != null ? AccessTools.Field(co, "__instance") : null;
                if (move == null || coCurrent == null || coThis == null)
                {
                    Plugin.Log.LogWarning("Arachnophilia found, but not its nest-body routine: its fake bodies may appear in view.");
                    return;
                }
                Harmony h = new Harmony("Militus.HungToDry.Arachnophilia");
                SafeStart.Group("Arachnophilia nest bodies", ref PatchGroup.NestBodies, () =>
                {
                    h.Patch(move, prefix: new HarmonyMethod(typeof(ArachnophiliaCompat), nameof(SpawnPrefix)));
                    h.Patch(AccessTools.Method(typeof(SandSpiderAI), nameof(SandSpiderAI.SpiderTurnBodyIntoWebClientRpc)),
                        prefix: new HarmonyMethod(typeof(ArachnophiliaCompat), nameof(ClientBodyPrefix)));
                    h.Patch(AccessTools.Method(typeof(SandSpiderAI), nameof(SandSpiderAI.SpiderHangBodyClientRpc)),
                        prefix: new HarmonyMethod(typeof(ArachnophiliaCompat), nameof(ClientBodyPrefix)));
                });
            }
            catch (Exception e) { Plugin.Log.LogWarning("Arachnophilia nest-body patch failed: " + e.Message); Problems.Report("Arachnophilia support"); }
        }

        // Only the spider's owner (normally the host) runs Arachnophilia's routine, so the owner decides when and where a nest body
        // appears. Every other game makes its own local copy of the body when the wrap/hang message arrives (ClientBodyPrefix),
        // so all players see the body made, wrapped and hung together, instead of each game guessing its own timing.
        private static bool SpawnPrefix(object __instance, ref bool __result)
        {
            if (!PatchGroup.NestBodies) return true;
            try
            {
                SandSpiderAI spider = coThis.GetValue(__instance) as SandSpiderAI;
                if (spider != null && !spider.IsOwner) { __result = false; return false; }
                if (!(coCurrent.GetValue(__instance) is WaitForSeconds)) return true;
                if (spider == null || spider.isEnemyDead || spider.homeNode == null) return true;
                // It checks for a held body only before its 3 s wait. A spider that caught a player since then would have the fake body
                // put in its legs instead, and drop the player: wait until its legs are free again, however long that takes.
                if (spider.currentlyHeldBody != null)
                {
                    if (Cocoon.HoldsPlayerBody(spider) && Time.time >= nextHoldLog)
                    {
                        nextHoldLog = Time.time + 10f;
                        Plugin.Log.LogInfo("Spider: carries a player, so Arachnophilia's next nest body waits.");
                    }
                    return HoldStep(__instance, ref __result);
                }
                object start;
                if (!holdStart.TryGetValue(__instance, out start)) { start = Time.time; holdStart.Add(__instance, start); }
                if (Time.time - (float)start > MaxHoldSeconds || !SeenByAnyPlayer(spider.homeNode.position)) return true;
                return HoldStep(__instance, ref __result);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // Skips this step of the coroutine and has it wait a little before the next try. Returns false: the prefix's "skip".
        private static bool HoldStep(object co, ref bool result)
        {
            coCurrent.SetValue(co, new WaitForSeconds(HoldStepSeconds));
            result = true;
            return false;
        }

        // On a non-owner game, just before the game wraps or hangs "the body the spider holds": if it holds none and no real player
        // is being wrapped by it, this is a nest body the host made, so make the local copy now (same steps the game's own body use:
        // an unshared ragdoll, no scan node or map dot, no collider, grabbed in the spider's mouth).
        private static void ClientBodyPrefix(SandSpiderAI __instance)
        {
            if (!PatchGroup.NestBodies) return;
            try
            {
                SandSpiderAI s = __instance;
                if (!Active || s == null || s.IsOwner || s.isEnemyDead || s.currentlyHeldBody != null || s.mouthTarget == null) return;
                if (Cocoon.HasCocoonFor(s)) return;
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.playerRagdolls == null || sor.playerRagdolls.Count == 0) return;
                GameObject go = UnityEngine.Object.Instantiate(sor.playerRagdolls[0], s.mouthTarget.position, Quaternion.identity);
                DeadBodyInfo b = go.GetComponent<DeadBodyInfo>();
                if (b == null) { UnityEngine.Object.Destroy(go); return; }
                HideChild(go, "ScanNode");
                HideChild(go, "MapDot");
                BoxCollider box = go.GetComponent<BoxCollider>(); if (box != null) box.enabled = false;
                s.spooledPlayerBody = false;
                s.GrabBody(b);
                Plugin.Log.LogInfo("Arachnophilia: made this game's copy of the host's nest body.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Nest body copy failed: " + e.Message); }
        }

        private static void HideChild(GameObject parent, string name)
        {
            Transform child = parent.transform.Find(name);
            if (child != null) child.gameObject.SetActive(false);
        }

        // Any living player (a wrapped one too: they still look around) with a clear view of the spot.
        private static bool SeenByAnyPlayer(Vector3 spot)
        {
            PlayerControllerB[] all = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                PlayerControllerB p = all[i];
                if (p == null || p.isPlayerDead || !p.isPlayerControlled) continue;
                if (p.HasLineOfSightToPosition(spot + Vector3.up * 0.5f, 70f, 45, 4f)) return true;
            }
            return false;
        }

        // True while Arachnophilia still wants to give this spider a body (it adds the spider to its lists on its first Update).
        private static bool WantsMore(SandSpiderAI s)
        {
            IDictionary counts = countsField.GetValue(state) as IDictionary;
            IDictionary wanted = wantedField.GetValue(state) as IDictionary;
            if (counts == null || wanted == null || !counts.Contains(s) || !wanted.Contains(s)) return false;
            return (int)counts[s] < (int)wanted[s];
        }

        internal static void Interval(SandSpiderAI s)
        {
            if (!Active || s == null || !s.IsOwner || s.isEnemyDead || s.isOutside) return;
            if (s.currentBehaviourStateIndex != 0 || s.currentlyHeldBody != null || s.spoolingPlayerBody) return;
            if (PlainSpider.Is(s) || Spiderling.Is(s) || Trapdoor.Applies(s) || Ceiling.Ambushing(s)) return;
            int id = s.GetInstanceID();
            float next;
            if (!nextNudge.TryGetValue(id, out next)) { nextNudge[id] = Time.time + FirstNudgeSeconds; return; }
            if (Time.time < next) return;
            nextNudge[id] = Time.time + NudgeGapSeconds;
            if (!WantsMore(s)) return;
            s.SwitchToBehaviourState(1);
            Plugin.Log.LogInfo("Spider: nudged back to its nest so Arachnophilia can give it a body to wrap and hang.");
        }

        internal static void RoundEnd() { nextNudge.Clear(); }
    }

    // Arachnophilia's per-frame Update patch makes any spider in the chase state (2) let go of the body it holds. For a spider
    // carrying one of our wrapped players that drops or unwraps the player. While Arachnophilia is loaded, a let-go requested
    // from inside the spider's Update is refused when the held body is a wrapped player's; our own drops come from elsewhere.
    // guardcheck: ok - only sets a flag for the patch below
    [HarmonyPatch(typeof(SandSpiderAI), "Update")]
    internal static class ArachnophiliaUpdateScopePatch
    {
        internal static bool InUpdate;
        [HarmonyPriority(Priority.First)]
        private static void Prefix() { InUpdate = ArachnophiliaCompat.Active; }
        private static void Finalizer() { InUpdate = false; }
    }

    // guardcheck: ok - acts only on a spider holding one of our cocooned players
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.CancelSpoolingBody))]
    internal static class ArachnophiliaKeepCocoonPatch
    {
        private static bool Prefix(SandSpiderAI __instance)
        {
            try
            {
                if (ArachnophiliaUpdateScopePatch.InUpdate && Cocoon.HoldsPlayerBody(__instance)) return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            return true;
        }
    }

    // guardcheck: ok - ArachnophiliaCompat.Interval guards with PlainSpider.Is
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class ArachnophiliaNudgePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { ArachnophiliaCompat.Interval(__instance); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }
}
