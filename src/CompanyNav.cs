using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // The Company moon has no NavMesh of its own; NavMeshInCompanyRedux (a Thunderstore dependency) adds one. With it, Bob gets off
    // there like on any moon; without it he stays aboard. Either way he keeps away from the counter and what lives behind it, and off
    // the floor far under the dock that Redux's NavMesh also covers.
    internal static class CompanyNav
    {
        internal const float DeskKeepOut = 10f;   // round the counter: out of the monster's reach
        internal const float LevelBelow = 8f;     // this far under the ship's middle is no longer the level the crew uses
        private static DepositItemsDesk found;

        internal static bool AtCompany(StartOfRound s) { return s != null && s.currentLevel != null && s.currentLevel.sceneName == "CompanyBuilding"; }

        // there is ground to get off on
        internal static bool Ready
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                NavMeshHit hit;
                return AtCompany(s) && s.shipHasLanded && !s.inShipPhase && NavMesh.SamplePosition(s.middleOfShipNode.position, out hit, 20f, NavMesh.AllAreas);
            }
        }

        private static DepositItemsDesk Desk { get { if (found == null) found = Object.FindObjectOfType<DepositItemsDesk>(); return found; } }
        private static bool Below(StartOfRound s, Vector3 p) { return s.shipHasLanded && !s.shipIsLeaving && p.y < s.middleOfShipNode.position.y - LevelBelow; }
        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // a spot at the Company that he may not jump or cling to: under the yard, or by the counter (measured flat, so walls too)
        internal static bool Barred(Vector3 p)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!AtCompany(s)) return false;
            if (Below(s, p)) return true;
            return Desk != null && Flat(p - Desk.deskObjectsContainer.transform.position) < DeskKeepOut;
        }

        // a landing spot moved out of the counter's ring (for the leaps that must land somewhere)
        internal static Vector3 OutOfRing(Vector3 to)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!AtCompany(s) || Desk == null) return to;
            Vector3 at = Desk.deskObjectsContainer.transform.position;
            if (Flat(to - at) >= DeskKeepOut) return to;
            NavMeshHit hit;
            Vector3 p = PastRing(s, at, to); p.y = to.y;
            return NavMesh.SamplePosition(p, out hit, 4f, NavMesh.AllAreas) ? hit.position : to;
        }

        // 1 m outside the ring round the counter ('at', and at its height), on the side 'from' is on; right at the counter: on the ship's side
        private static Vector3 PastRing(StartOfRound s, Vector3 at, Vector3 from)
        {
            Vector3 away = from - at; away.y = 0f;
            if (away.sqrMagnitude < 1f) { away = s.middleOfShipNode.position - at; away.y = 0f; }
            return at + away.normalized * (DeskKeepOut + 1f);
        }

        // Redux makes wander points on the low floor too: Bob does without them
        internal static void DropLowPoints(JumpingSpiderAI bob)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!AtCompany(s) || bob.allAINodes == null) return;
            if (!System.Array.Exists(bob.allAINodes, n => n != null && Below(s, n.transform.position))) return;
            bob.allAINodes = System.Array.FindAll(bob.allAINodes, n => n != null && !Below(s, n.transform.position));
        }

        // after Bob has picked where to go: not under the yard, not to the counter (only his own walking; nobody else's)
        internal static void KeepFromCounter(JumpingSpiderAI bob)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!AtCompany(s) || bob.agent == null || !bob.agent.enabled || !bob.agent.isOnNavMesh) return;
            NavMeshHit hit;
            if (Below(s, bob.agent.destination) || Below(s, bob.transform.position))
            {   // on his way down there, or there already: back to the ship's level
                if (!NavMesh.SamplePosition(s.middleOfShipNode.position, out hit, 20f, bob.agent.areaMask) || Below(s, hit.position)) return;
                bob.destination = hit.position;
                bob.agent.SetDestination(hit.position);
                return;
            }
            if (Desk == null) return;
            Vector3 at = Desk.deskObjectsContainer.transform.position;
            if (Flat(bob.agent.destination - at) >= DeskKeepOut && Flat(bob.transform.position - at) >= DeskKeepOut) return;
            if (!NavMesh.SamplePosition(PastRing(s, at, bob.transform.position) + Vector3.up * (bob.transform.position.y - at.y), out hit, 4f, bob.agent.areaMask)) return;
            bob.destination = hit.position;
            bob.agent.SetDestination(hit.position);
        }
    }

    [HarmonyPatch(typeof(JumpingSpiderAI), "DoAIInterval")]
    internal static class CompanyCounterPatch
    {
        internal static void Prefix(JumpingSpiderAI __instance)
        {
            CompanyNav.DropLowPoints(__instance);
            __instance.NerveStopRoaming();
        }
        internal static void Postfix(JumpingSpiderAI __instance) { CompanyNav.KeepFromCounter(__instance); }
    }

    public partial class JumpingSpiderAI
    {
        private float cutOffLook;
        private Vector3 cutOffTo;
        // crouched for the leap off the patch: running home waits for it (RecallUpdate would stand him up again every frame)
        private bool CutOffAiming { get { return mood == Mood.Aim && hopping && hopTo == cutOffTo; } }

        // host: the Company's NavMesh has patches joined to nothing (one south of the counter). On one, no walk and no ordinary hop
        // (both want a whole path) could ever take him off, so he leaps to the nearest ground the ship can be walked to from.
        private bool CutOffInterval()
        {
            StartOfRound s = StartOfRound.Instance;
            if (mood != Mood.Calm || stunNormalizedTimer > 0f || Time.time < cutOffLook || !CompanyNav.Ready) return false;   // (stunned, AimUpdate would drop the crouch at once)
            cutOffLook = Time.time + 2f;
            NavMeshHit ship, h;
            if (!NavMesh.SamplePosition(s.middleOfShipNode.position, out ship, 20f, agent.areaMask)) return false;
            Vector3 from = transform.position;
            NavMeshPath path = new NavMeshPath();
            if (Walkable(from, ship.position, path)) return false;
            // somebody he can walk to is on the patch with him: he stays with them
            // (called home, by the horn or the ship leaving: he goes whoever is there)
            foreach (var p in s.allPlayerScripts)
                if (!Recalled && !HornBound && p != null && p.isPlayerControlled && !p.isPlayerDead && NavMesh.SamplePosition(p.transform.position, out h, 2f, agent.areaMask) && Walkable(from, h.position, path)) return false;
            for (float r = 2f; r <= HopFar; r += 2f)
                for (int i = 0; i < 16; i++)
                {
                    if (!NavMesh.SamplePosition(from + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * r, out h, 1.5f, agent.areaMask)) continue;
                    Vector3 to = h.position;
                    float up = to.y - from.y;
                    if (up > 4f || up < -6f || !Walkable(to, ship.position, path) || !ArcClear(from, to, HopArc(from, to))) continue;
                    if (System.Array.Exists(s.allPlayerScripts, p => Fair(p) && Vector3.Distance(p.transform.position, to) < 2.5f)) continue;   // not on top of anybody, as with his ordinary hops
                    hopTo = cutOffTo = to; hopping = true; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                    agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
                    SetMood(Mood.Aim);
                    Plugin.Dbg("Jumping Spider: cut off from the ship at " + from.ToString("F1") + ", it leaps to " + to.ToString("F1") + ".");
                    return true;
                }
            return false;
        }

        private bool Walkable(Vector3 from, Vector3 to, NavMeshPath path) { return NavMesh.CalculatePath(from, to, agent.areaMask, path) && path.status == NavMeshPathStatus.PathComplete; }

        // while the counter stirs the named one makes no jumps of his own accord
        internal bool NerveHolds { get { return SpiderPet.Is(this) && SpiderNerves.Stirring; } }

        // host: the counter has started: drop a roaming jump he is crouched for, and the rest of a chain (a leg in the air lands)
        internal void NerveStopRoaming()
        {
            if (!IsOwner || !NerveHolds) return;
            bool roaming = Jumping && jumpWhy == "roaming";
            if (mood == Mood.Aim && hopping && (roaming || plainHop && (hopTo - plainHopTo).sqrMagnitude < 0.01f)) { hopping = false; plainHop = false; SetMood(Mood.Calm); }
            if (roaming) CancelJumps("the counter stirs");
            followUps = 0; hopOnward = Vector3.zero;
        }
    }
}
