// Web vibration sensing (Trello "Web vibration sensing"). A bunker spider's webs are its trip lines, but the game only reacts when a
// player's own body enters the web trigger (SandSpiderWebTrap.OnTriggerStay, local player only). Real orb/funnel spiders feel anything
// that shakes the silk, so here the spider also feels footsteps NEAR its webs and other creatures blundering into them:
//  - A player walking within WebFeelMeters of a web (sprinting 2x, crouched 0.2x, standing still nothing, walls do not matter because
//    the silk is anchored in the wall and floor): ALERT only (Militus, 23 Dec). A patrolling spider stops what it is doing, walks to that
//    web to look (Look below, up to LookSeconds, ends within 2.5 m of the web) and gets the existing web-alert speed burst on the way. No
//    chase is started here: it only hunts the player if it then notices them in its usual way. Once a look ends (arrived, or LookSeconds
//    ran out) the spider ignores that web for RestSeconds (45 s), players and creatures alike, so nobody can tether it to one web.
//    A settled spider (the game's state 1: at home / on its wall spot, no body) comes too: it is put on patrol (state 0) for the walk and,
//    when the look ends, back into state 1, which sends it home and onto a wall spot again.
//  - Another creature (not a spider) inside a web's strand: the same alert towards that web, at most every 5 s per web.
// Owner side only (the spider's owner runs its AI), nothing is sent over the network. Wrapped/dead players and the plain (vanilla)
// bunker spiders of other mods are ignored. Log tag [WEBFEEL].
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class WebFeelPatch
    {
        private const float Step = 0.2f;        // seconds between feels
        private const float FeltGap = 0.6f;     // a gap this long starts the count over
        private const float MovingAbove = 1.2f; // m/s: slower than this is standing still
        private const float EnemyCooldown = 5f;

        private sealed class State
        {
            public float Next;
            public float FeltSince = -1f, FeltLast;
            public ulong FeltBy;
            public float LookUntil;
            public Vector3 LookSpot;
            public SandSpiderWebTrap LookWeb;
            public bool FromSettled;   // this look took the spider out of the game's state 1 (home / on its wall spot): it goes back there after
            public readonly Dictionary<SandSpiderWebTrap, float> RestUntil = new Dictionary<SandSpiderWebTrap, float>();   // webs it has just looked at
            public readonly Dictionary<SandSpiderWebTrap, float> EnemyAt = new Dictionary<SandSpiderWebTrap, float>();
        }

        private static readonly ConditionalWeakTable<SandSpiderAI, State> States = new ConditionalWeakTable<SandSpiderAI, State>();
        private static readonly Dictionary<ulong, Vector3> LastPos = new Dictionary<ulong, Vector3>();
        private static readonly Dictionary<ulong, float> LastTime = new Dictionary<ulong, float>(), Speed = new Dictionary<ulong, float>();

        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                SandSpiderAI s = __instance;
                if (!Plugin.WebFeelEnabled.Value || s == null || !s.IsOwner || s.isEnemyDead) return;
                if (s.webTraps == null || s.webTraps.Count == 0) return;
                State st = States.GetOrCreateValue(s);
                if (Time.time < st.Next) return;
                st.Next = Time.time + Step;
                if (PlainSpider.Is(s)) return;
                // Nothing to feel for a spider that would not act on it (chasing, carrying, stunned, ambushing, venom): no look, no log.
                if (!CanLook(s)) return;
                FeelPlayers(s, st);
                FeelCreatures(s, st);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E092] [WEBFEEL] failed: " + e); }
        }

        private static Vector3 CenterOf(SandSpiderWebTrap w)
        {
            return w.centerOfWeb != null ? w.centerOfWeb.position : w.transform.position;
        }

        // Distance from a point to the web strand (its collider), 0 when inside.
        private static float DistanceTo(SandSpiderWebTrap w, Vector3 p)
        {
            Collider c = w.GetComponent<Collider>();
            if (c == null) return Vector3.Distance(CenterOf(w), p);
            bool simple = c is BoxCollider || c is SphereCollider || c is CapsuleCollider;
            Vector3 q = simple ? c.ClosestPoint(p) : c.bounds.ClosestPoint(p);
            return Vector3.Distance(q, p);
        }

        private static float SpeedOf(PlayerControllerB p)
        {
            ulong id = p.playerClientId;
            Vector3 now = p.transform.position;
            float t = Time.time, speed = 0f;
            if (LastTime.TryGetValue(id, out float t0) && LastPos.TryGetValue(id, out Vector3 before))
            {
                float dt = t - t0;
                if (dt < 0.1f) return Speed.TryGetValue(id, out float prev) ? prev : 0f;
                if (dt < 0.8f)
                {
                    Vector3 d = now - before; d.y = 0f;
                    speed = d.magnitude / dt;
                    PlayerRun.Sample("webfeel", p, speed, 25f);
                    if (speed > 25f) speed = 0f;   // a teleport, not a step (a full sprint passes 10 m/s)
                }
            }
            LastTime[id] = t; LastPos[id] = now; Speed[id] = speed;
            return speed;
        }

        // How far a player's steps carry, as a factor on WebFeelMeters.
        private static float StepStrength(PlayerControllerB p)
        {
            if (PlayerRun.IsRunning(p)) return 2f;
            if (p.isCrouching) return 0.2f;
            return 1f;
        }

        private static void FeelPlayers(SandSpiderAI s, State st)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null) return;
            PlayerControllerB best = null; float bestD = float.MaxValue; SandSpiderWebTrap bestWeb = null;
            foreach (PlayerControllerB p in sor.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                if (SpeedOf(p) <= MovingAbove) continue;
                float reach = Plugin.WebFeelMeters.Value * StepStrength(p);
                foreach (SandSpiderWebTrap w in s.webTraps)
                {
                    if (w == null) continue;
                    float d = DistanceTo(w, p.transform.position);
                    if (d <= reach && d < bestD) { bestD = d; best = p; bestWeb = w; }
                }
            }
            if (best == null)
            {
                if (st.FeltSince >= 0f && Time.time - st.FeltLast > FeltGap) st.FeltSince = -1f;
                return;
            }
            st.FeltLast = Time.time;
            if (Resting(st, bestWeb)) return;   // it has just looked at this web: walking back and forth must not tether it to it
            SpiderSpeedPatch.RaiseAlert(s, CenterOf(bestWeb));
            Look(st, bestWeb);
            if (st.FeltSince < 0f || st.FeltBy != best.playerClientId)
            {
                st.FeltSince = Time.time; st.FeltBy = best.playerClientId;
                Plugin.Log.LogInfo("[WEBFEEL] spider " + s.NetworkObjectId + " feels player " + best.playerClientId + " walking " + bestD.ToString("0.0") + " m from a web (reach " + (Plugin.WebFeelMeters.Value * StepStrength(best)).ToString("0.0") + " m).");
            }
        }

        private const float LookSeconds = 8f;   // longest it keeps going to a felt web
        private const float LookDone = 2.5f;    // close enough to have looked

        private const float RestSeconds = 45f;  // after a look it ignores that web (players and creatures) this long

        private static bool Resting(State st, SandSpiderWebTrap w)
        {
            float until;
            return st.RestUntil.TryGetValue(w, out until) && Time.time < until;
        }

        // A look already under way keeps its own end time: a new feel of the same web must not stretch it.
        private static void Look(State st, SandSpiderWebTrap w)
        {
            // A look whose time is up but not yet ended (ApplyLook ends it on the next AI interval, up to 0.2 s): no new look, no new 8 s.
            if (st.LookUntil > 0f && Time.time >= st.LookUntil) return;
            if (st.LookWeb == w && Time.time < st.LookUntil) return;
            if (st.LookUntil > Time.time)
            {
                // Already on its way to another web: go to this one instead, within the same 8 s (the first web rests as if looked at).
                if (st.LookWeb != null) st.RestUntil[st.LookWeb] = Time.time + RestSeconds;
                st.LookWeb = w;
                st.LookSpot = CenterOf(w);
                return;
            }
            st.LookWeb = w;
            st.LookSpot = CenterOf(w);
            st.LookUntil = Time.time + LookSeconds;
        }

        // Can this spider go and look right now? It must be patrolling (state 0) or settled (state 1) with empty legs, not stunned,
        // not an ambusher (burrow, ceiling, tree, stalker) and not busy with a venom victim.
        private static bool CanLook(SandSpiderAI s)
        {
            int state = s.currentBehaviourStateIndex;
            if (state != 0 && state != 1) return false;
            if (s.currentlyHeldBody != null || s.spoolingPlayerBody || s.stunNormalizedTimer > 0f) return false;
            if (s.agent == null || !s.agent.isOnNavMesh) return false;
            return !(Ceiling.Ambushing(s) || Trapdoor.Ambushing(s) || Cocoon.SpiderVenomActive(s));
        }

        // Forgets the look, with no rest for the web and no way back to state 1 (EndLook does those).
        private static void ClearLook(State st)
        {
            st.LookWeb = null;
            st.LookUntil = 0f;
            st.FromSettled = false;
        }

        private static void EndLook(State st, SandSpiderAI s)
        {
            if (st.LookWeb != null) st.RestUntil[st.LookWeb] = Time.time + RestSeconds;
            bool wasSettled = st.FromSettled;
            ClearLook(st);
            // A spider that was settled goes back to it: the game's state 1 sends it home and onto its wall spot again (it does not
            // return by itself from state 0 once its webs are all laid). Left alone if something else took it over (a chase, say).
            if (wasSettled && s != null && s.IsOwner && !s.isEnemyDead && s.currentBehaviourStateIndex == 0 && s.currentlyHeldBody == null)
                s.SwitchToBehaviourState(1);
        }

        // After the game's own interval work (so the patrol's destination does not win): a spider that felt something goes to look.
        internal static void ApplyLook(SandSpiderAI s)
        {
            State st;
            if (!States.TryGetValue(s, out st) || st.LookUntil <= 0f) return;
            // Ran out of time (blocked, busy, no route) or the web was broken on the way: the look ends, the web rests, a settled spider goes back.
            if (Time.time >= st.LookUntil || st.LookWeb == null) { EndLook(st, s); return; }
            if (!Plugin.WebFeelEnabled.Value || !s.IsOwner || s.isEnemyDead) { EndLook(st, s); return; }
            if (!CanLook(s)) return;   // chasing, carrying, stunned, ambushing or venom: the look just runs out
            if (Vector3.Distance(s.transform.position, st.LookSpot) < LookDone) { EndLook(st, s); return; }
            // Settled (state 1): in the game's state 1 the spider sits on its wall spot and never walks off, and with all its webs laid it
            // stays there. Take it out into state 0 (patrol), which is how the game itself lets a spider off the wall when it chases.
            if (s.currentBehaviourStateIndex == 1) { s.SwitchToBehaviourState(0); st.FromSettled = true; }
            s.SetDestinationToPosition(st.LookSpot, true);
        }

        private static void FeelCreatures(SandSpiderAI s, State st)
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null || rm.SpawnedEnemies == null) return;
            foreach (EnemyAI e in rm.SpawnedEnemies)
            {
                if (e == null || e.isEnemyDead || e is SandSpiderAI || e is JumpingSpiderAI) continue;
                foreach (SandSpiderWebTrap w in s.webTraps)
                {
                    if (w == null) continue;
                    if (DistanceTo(w, e.transform.position) > 0.6f) continue;
                    if (Resting(st, w)) continue;
                    if (st.EnemyAt.TryGetValue(w, out float last) && Time.time - last < EnemyCooldown) continue;
                    st.EnemyAt[w] = Time.time;
                    SpiderSpeedPatch.RaiseAlert(s, CenterOf(w));
                    Look(st, w);
                    Plugin.Log.LogInfo("[WEBFEEL] spider " + s.NetworkObjectId + " feels " + e.enemyType.enemyName + " in a web.");
                }
            }
        }
    }


    // guardcheck: ok - ApplyLook only acts on a spider WebFeelPatch (guarded) has sent to look
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class WebFeelLookPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { WebFeelPatch.ApplyLook(__instance); }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E093] [WEBFEEL] look failed: " + e); }
        }
    }
}
