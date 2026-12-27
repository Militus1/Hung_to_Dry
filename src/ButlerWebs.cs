// ProperBritishButler (plugin id "ProperButler") compatibility: his Butler sweeps spider webs away, but only while no spider is near.
//
// His mod already sweeps blood with the Butler's own broom ("MopStep": walk over, sweeping animation, clean up). Webs get the same
// treatment here, slotted in right behind it in his list of idle chores: this runs only when MopStep found nothing to do, and only
// while he is as idle as MopStep itself needs him to be (not stalking, not after a kill, not chatting, fetching or fighting a bug).
// The sweep is host-only like his other steps; the web goes away on every game through the game's own BreakWebClientRpc (the
// same call that runs when a player breaks a web), but not through BreakWebServerRpc, which would also send the spider after somebody.
// His mod's members are looked up by name (no reference to its DLL); without it nothing here does anything.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class ButlerWebs
    {
        private const float WalkLimit = 25f;        // seconds to get there before he gives up on that web
        private const float SweepSeconds = 2.5f;    // the broom animation, as long as his blood sweep
        private const float ArriveMeters = 1.3f;
        private const float MaxPath = 25f;
        private const float ScanEvery = 2f;

        private sealed class Job
        {
            public SandSpiderWebTrap Web; public SandSpiderAI Owner; public int TrapId;
            public Vector3 Spot; public float Start, SweepStart;
        }

        private sealed class State { public Job Job; public float NextScan; }

        private static readonly ConditionalWeakTable<ButlerEnemyAI, State> States = new ConditionalWeakTable<ButlerEnemyAI, State>();
        private static readonly HashSet<SandSpiderWebTrap> Claimed = new HashSet<SandSpiderWebTrap>();
        private static readonly HashSet<SandSpiderWebTrap> Skip = new HashSet<SandSpiderWebTrap>();
        private static readonly NavMeshPath PathBuf = new NavMeshPath();

        private static MethodInfo walkTo, endPatrol, flatDistance;
        private static FieldInfo[] idleNull;        // ButlerState fields that must be null for him to be idle
        private static FieldInfo[] idleZero;        // ...and these zero
        private static FieldInfo stalking, lootPile;

        internal static void Apply(Harmony harmony)
        {
            if (!Plugin.ButlerSweepsWebs.Value) return;
            BepInEx.PluginInfo pi;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(ButlerKnife.Guid, out pi) || pi == null || pi.Instance == null) return;
            Type mod = pi.Instance.GetType();
            Type state = mod.GetNestedType("ButlerState", BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo mop = AccessTools.Method(mod, "MopStep");
            walkTo = AccessTools.Method(mod, "WalkTo");
            endPatrol = AccessTools.Method(mod, "EndPatrol");
            flatDistance = AccessTools.Method(mod, "FlatDistance");
            if (state != null)
            {
                stalking = AccessTools.Field(state, "Stalking");
                lootPile = AccessTools.Field(state, "LootPile");
                idleNull = Lookup(state, new[] { "ExitWaitTarget", "UnlockTarget", "HuntBug", "ChatWith", "LootItem" });
                idleZero = Lookup(state, new[] { "AfterKill", "BugAfter" });
            }
            if (mop == null || walkTo == null || endPatrol == null || flatDistance == null
                || stalking == null || lootPile == null || idleNull == null || idleZero == null)
            {
                Plugin.Log.LogWarning("ProperBritishButler found, but not the parts needed: his Butler will not sweep spider webs.");
                Problems.Report("Butler web sweeping");
                return;
            }
            harmony.Patch(mop, postfix: new HarmonyMethod(typeof(ButlerWebs), nameof(AfterMopStep)));
            Plugin.Log.LogInfo("ProperBritishButler found: his Butler sweeps spider webs away while no spider is near.");
        }

        private static FieldInfo[] Lookup(Type t, string[] names)
        {
            FieldInfo[] r = new FieldInfo[names.Length];
            for (int i = 0; i < names.Length; i++) { r[i] = AccessTools.Field(t, names[i]); if (r[i] == null) return null; }
            return r;
        }

        // Host, every Update of a Butler that got as far as the chore list. __0 butler, __1 his state, __2 agent, __3 where he stands.
        private static void AfterMopStep(ButlerEnemyAI __0, object __1, NavMeshAgent __2, Vector3 __3, ref bool __result)
        {
            try
            {
                State st = States.GetOrCreateValue(__0);
                if (__result)
                {
                    Stop(__0, st, "something else came first");
                    return;                     // he is busy mopping blood
                }
                if (st.Job == null && Time.time < st.NextScan) return;
                if (!Idle(__1)) { Stop(__0, st, "something more pressing came up"); return; }
                if (st.Job == null)
                {
                    st.NextScan = Time.time + ScanEvery;
                    st.Job = Pick(__1, __3);
                    if (st.Job == null) return;
                }
                if (Step(__0, st, __1, __2, __3)) __result = true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[BUTLERWEB] sweep step failed: " + e.Message);
            }
        }

        private static bool Idle(object s)
        {
            if ((bool)stalking.GetValue(s)) return false;
            foreach (FieldInfo f in idleNull) if (f.GetValue(s) as UnityEngine.Object != null) return false;
            foreach (FieldInfo f in idleZero) if (Convert.ToInt32(f.GetValue(s)) != 0) return false;
            ICollection pile = lootPile.GetValue(s) as ICollection;
            return pile == null || pile.Count == 0;
        }

        // share 1 = the limit for starting; a lower share is the limit for breaking off, so a spider hovering at the edge does not send him back and forth
        private static bool SpiderNear(Vector3 at, float share = 1f)
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null) return false;
            float range = Plugin.ButlerWebSpiderRange.Value * share;
            foreach (EnemyAI e in rm.SpawnedEnemies)
                if (e is SandSpiderAI && !e.isEnemyDead && Vector3.Distance(e.transform.position, at) < range) return true;
            return false;
        }

        private static Job Pick(object s, Vector3 me)
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null) return null;
            Job best = null;
            float bestDist = 15f;
            foreach (EnemyAI e in rm.SpawnedEnemies)
            {
                SandSpiderAI spider = e as SandSpiderAI;
                if (spider == null || spider.webTraps == null) continue;
                foreach (SandSpiderWebTrap web in spider.webTraps)
                {
                    if (web == null || web.centerOfWeb == null || Claimed.Contains(web) || Skip.Contains(web)) continue;
                    if (web.trapID < 0 || web.trapID >= spider.webTraps.Count || spider.webTraps[web.trapID] != web) continue;
                    Vector3 c = web.centerOfWeb.position;
                    if (Mathf.Abs(c.y - me.y) > 3f) continue;
                    float d = Vector3.Distance(me, c);
                    if (d >= bestDist) continue;
                    if (SpiderNear(c)) continue;
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(c, out hit, 2.5f, NavMesh.AllAreas)
                        || !NavMesh.CalculatePath(me, hit.position, NavMesh.AllAreas, PathBuf)
                        || PathBuf.status != NavMeshPathStatus.PathComplete
                        || PathLength(me, PathBuf) > MaxPath)
                    {
                        Skip.Add(web);
                        continue;
                    }
                    best = new Job { Web = web, Owner = spider, TrapId = web.trapID, Spot = hit.position };
                    bestDist = d;
                }
            }
            if (best != null)
            {
                best.Start = Time.time;
                Claimed.Add(best.Web);
                endPatrol.Invoke(null, new object[] { s, null });
                Plugin.Dbg("[BUTLERWEB] spotted a web " + bestDist.ToString("0") + " m away, no spider near: going to sweep it.");
            }
            return best;
        }

        private static float PathLength(Vector3 from, NavMeshPath p)
        {
            float len = 0f; Vector3 prev = from;
            foreach (Vector3 c in p.corners) { len += Vector3.Distance(prev, c); prev = c; }
            return len;
        }

        private static bool Step(ButlerEnemyAI butler, State st, object s, NavMeshAgent agent, Vector3 me)
        {
            Job j = st.Job;
            string why = null;
            if (j.Web == null || j.Owner == null || j.Owner.webTraps == null || j.TrapId >= j.Owner.webTraps.Count || j.Owner.webTraps[j.TrapId] != j.Web) why = "the web is gone";
            else if (SpiderNear(j.Web.centerOfWeb.position, 0.75f)) why = "a spider is back";
            else if (Time.time - j.Start > WalkLimit + SweepSeconds) { Skip.Add(j.Web); why = "couldn't get there"; }
            if (why != null) { Stop(butler, st, why); return false; }

            if (j.SweepStart == 0f && ((float)flatDistance.Invoke(null, new object[] { me, j.Spot }) > ArriveMeters || Mathf.Abs(me.y - j.Spot.y) > 2f))
            {
                walkTo.Invoke(null, new object[] { butler, s, agent, j.Spot });
                return true;
            }
            agent.SetDestination(me);
            butler.sweepFloorTimer = 10f;
            if (j.SweepStart == 0f)
            {
                j.SweepStart = Time.time;
                SetSweeping(butler, true);
            }
            if (Time.time - j.SweepStart < SweepSeconds) return true;
            WebRepair.SweptOnPurpose = j.Web;   // the Butler cleaned it on purpose: its spider does not repair it
            j.Owner.BreakWebClientRpc(j.Web.centerOfWeb.position, j.TrapId);
            Plugin.Dbg("[BUTLERWEB] swept a web away.");
            Stop(butler, st, null);
            st.NextScan = Time.time + 1f;
            return true;
        }

        private static void SetSweeping(ButlerEnemyAI butler, bool on)
        {
            butler.isSweeping = on;
            try { butler.SetSweepingAnimServerRpc(on); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        private static void Stop(ButlerEnemyAI butler, State st, string why)
        {
            Job j = st.Job;
            st.Job = null;
            if (j == null) return;
            Claimed.Remove(j.Web);
            if (j.SweepStart > 0f)
            {
                butler.sweepFloorTimer = 2f;
                SetSweeping(butler, false);
            }
            if (why != null) Plugin.Dbg("[BUTLERWEB] left the web (" + why + ").");
        }
    }
}
