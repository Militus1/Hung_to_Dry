// Jumping more than once in a row while roaming. Two ways, both host only and both made of the ordinary hop / cling the spider already
// does (so the other games draw them with nothing new sent):
//  - a roaming chain: now and then, when a hop is due, it picks a roam point some way off and leaps there in 2-4 legs with the jump
//    queue (JumpingSpiderJumps.cs): ground spots, trunks and wall perches, with only a moment's pause between legs.
//  - a follow-up hop: after an ordinary hop it sometimes goes again a second or two later instead of waiting the usual 10-25 s, on in
//    much the same direction (at most FollowUpMax times in a row).
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning (host)
        internal static float ChainChance = 0.25f;                        // of the hops that come due, how many become a roaming chain
        internal static int ChainMinLegs = 2, ChainMaxLegs = 4;
        internal static float ChainGoalMin = 30f, ChainGoalMax = 70f;     // how far off (flat) the roam point it makes for
        internal static int ChainGoalTries = 4;                            // how many far roam points it plans toward before giving up
        internal static float ChainPauseMin = 0.15f, ChainPauseMax = 0.5f; // between legs, on the ground (after the usual landing)
        internal static float ChainPerchMin = 0.6f, ChainPerchMax = 1.5f;  // between legs, on a trunk or wall
        internal static float FollowUpChance = 0.4f;                       // after an ordinary hop: how often it goes again at once
        internal static int FollowUpMax = 2;                               // follow-ups in a row at most (so up to 3 hops)
        internal static float FollowUpMin = 0.8f, FollowUpWait = 2.5f;     // seconds from landing to the next hop
        internal static float FollowUpAhead = 0.3f;                        // a follow-up goes only to spots this much ahead (the cosine: 0.3 is about 70 degrees either side)
        internal static string ChainInfo = "none";

        private Vector3 plainHopTo, hopOnward;                             // the ordinary hop under way, and its direction (flat)
        private bool plainHop;
        private int followUps;

        // Host, from MaybeHop when a hop is due. True: a chain is under way.
        private bool TryRoamChain()
        {
            if (allAINodes == null || Jumping) return false;
            Vector3 from = transform.position;
            // roam points some way off, those it has not been to first
            var far = new List<Vector3>();
            foreach (Vector3 p in EntranceSpots.RoamPoints(allAINodes)) { float d = Flat(p, from); if (d >= ChainGoalMin && d <= ChainGoalMax) far.Add(p); }
            if (far.Count == 0) { ChainInfo = "no roam point " + ChainGoalMin.ToString("0") + "-" + ChainGoalMax.ToString("0") + " m off"; return false; }
            var fresh = far.FindAll(p => !Visited(p)); if (fresh.Count > 0) far = fresh;
            // the chain toward a few of them in turn: the first that comes to enough safe legs (trees and walls block many a way)
            int legs = Random.Range(ChainMinLegs, ChainMaxLegs + 1);
            JumpKinds kinds = JumpKinds.Ground | JumpKinds.Tree | (WallsOn ? JumpKinds.Wall | JumpKinds.Ledge : 0);
            List<JumpStep> plan = null; Vector3 goal = from;
            for (int tries = 0; tries < ChainGoalTries && far.Count > 0; tries++)
            {
                int i = Random.Range(0, far.Count);
                goal = far[i]; far.RemoveAt(i);
                PlanJumps(goal, legs, kinds, out List<JumpStep> planned, 4f);
                List<JumpStep> safe = SafeChain(from, planned);
                if (plan == null || safe.Count > plan.Count) plan = safe;
                if (plan.Count >= ChainMinLegs) break;
            }
            if (plan == null || plan.Count < ChainMinLegs) { ChainInfo = "no chain of " + ChainMinLegs + " safe legs from here"; return false; }

            // a short pause between legs; the last one keeps its usual time (none on the ground, its perch time on a trunk or wall)
            for (int i = 0; i < plan.Count - 1; i++)
            {
                JumpStep s = plan[i];
                s.Hold = s.Kind == JumpKind.Ground ? Random.Range(ChainPauseMin, ChainPauseMax) : Random.Range(ChainPerchMin, ChainPerchMax);
                plan[i] = s;
            }
            if (!QueueJumps(plan, "roaming")) { ChainInfo = "queue refused (" + LastJumps + ")"; return false; }
            ChainInfo = plan.Count + " legs toward " + goal.ToString("F0"); followUps = 0;
            Plugin.Dbg("Jumping Spider: bounds off in a chain of " + plan.Count + " leaps.");
            return true;
        }

        // the plan up to its first leg that is not safe to land on (flood water, a meteor's spot, beside a player, the ship's top, or a
        // ground spot it could not walk away from), and never ending on a trunk or wall it reached in an unsafe way
        private List<JumpStep> SafeChain(Vector3 from, List<JumpStep> plan)
        {
            var ok = new List<JumpStep>();
            var path = new NavMeshPath();
            PlayerControllerB p = Nearest(40f);
            foreach (JumpStep s in plan)
            {
                if (s.Kind == JumpKind.Ground)
                {
                    if (StowWeather.Wet(s.To) || MeteorWatch.Unsafe(s.To) || StowWeather.OnShipTop(s.To)) break;
                    if (p != null && Vector3.Distance(p.transform.position, s.To) < 2.5f) break;
                    if (!NavMesh.CalculatePath(from, s.To, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) break;
                }
                else if (s.Kind != JumpKind.Tree && (StowWeather.Wet(s.To + Vector3.down * 0.6f) || StowWeather.OnShipTop(s.To))) break;
                ok.Add(s);
                if (s.Kind != JumpKind.Ground) break;      // a trunk, wall or ledge ends the chain: the leap on from one is planned from a guess of where it will cling, and is often blocked
            }
            return ok;
        }

        // Host, from MaybeHop as an ordinary hop starts: remember it, so its landing can be told from every other kind of leap
        private void PlainHopStarts(Vector3 to)
        {
            plainHop = true; plainHopTo = to;
        }

        // Host, as a hop lands (Mood.Landed with 'hopping' set). Only for an ordinary hop: now and then it goes again at once.
        private void HopLanded()
        {
            bool mine = plainHop && (leapTo - plainHopTo).sqrMagnitude < 0.01f;
            plainHop = false;
            // not its own ordinary hop, or something else has put the next hop off on purpose (fetching...): leave it be
            if (!mine || Jumping || nextHop > Time.time + HopEveryMax + 1f || followUps >= FollowUpMax || Random.value >= FollowUpChance)
            { followUps = 0; hopOnward = Vector3.zero; return; }
            followUps++;
            Vector3 dir = leapTo - leapFrom; dir.y = 0f; hopOnward = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.zero;
            nextHop = Time.time + Random.Range(FollowUpMin, FollowUpWait);
            Plugin.Dbg("Jumping Spider: goes again (follow-up " + followUps + " of at most " + FollowUpMax + ").");
        }

        // how far a spot lies in the direction of the hop before (1 = dead ahead, -1 = straight back)
        private float Onward(Vector3 spot, Vector3 from)
        {
            Vector3 d = spot - from; d.y = 0f;
            return d.sqrMagnitude > 0.01f ? Vector3.Dot(d.normalized, hopOnward) : -1f;
        }

        // a follow-up hop never doubles back: of the spots HopSpot found, only those ahead stay
        private void OnwardOnly(List<Vector3> found, Vector3 from)
        {
            if (hopOnward != Vector3.zero) found.RemoveAll(p => Onward(p, from) < FollowUpAhead);
        }

        // HopSpot's pick among the spots it found: on a follow-up, the one most in the direction it was going; otherwise at random
        private int PickHop(List<Vector3> found, Vector3 from)
        {
            if (hopOnward == Vector3.zero) return Random.Range(0, found.Count);
            int best = 0; float bestDot = float.MinValue;
            for (int i = 0; i < found.Count; i++)
            {
                float dot = Onward(found[i], from);
                if (dot > bestDot) { bestDot = dot; best = i; }
            }
            return best;
        }
    }
}
