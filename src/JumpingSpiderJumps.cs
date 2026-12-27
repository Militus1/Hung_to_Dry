// A queue of jumps: the jumper carries out a list of leaps one after another (ground to tree to wall to ground...) instead of one hop at
// a time. Host only. Each leg is the ordinary crouch / flight / landing / cling the spider already does, announced with the ordinary mood
// message, so the other games draw it with nothing new sent. Before each leg the arc is checked again; a blocked arc, a stun, or anything
// else taking over the spider (hiding, a quake, a snake to help with, death) ends the queue.
//
// Other code (the weather routing, wall perches, treetops) uses it like this, on the host:
//     var plan = new List<JumpStep> { JumpStep.Ground(a), JumpStep.OnTree(treeObject), JumpStep.Wall(spot, normal, 2f), JumpStep.Ground(b) };
//     spider.QueueJumps(plan, "toward the ship", (s, ok) => { if (ok) Stowaway.TryDoor(s); });
// or let it plan a chain toward a goal itself:
//     List<JumpStep> plan; if (spider.PlanJumps(goal, 6, JumpKinds.Ground | JumpKinds.Tree, out plan, 4f) || plan.Count > 0) spider.QueueJumps(plan, "...");
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal enum JumpKind : byte { Ground, Tree, Wall, Ledge }

    [Flags] internal enum JumpKinds { Ground = 1, Tree = 2, Wall = 4, Ledge = 8, All = 15 }

    // One leg of a queue. To: where it lands (ground: a navmesh point; wall/ledge: the surface point; tree: worked out when the leg
    // starts, from the side it comes from). Normal: the surface's outward normal (wall), Vector3.up for ground and ledges.
    // Hold: seconds it stays there before the next leg (0 = straight on; on the last leg: how long before it goes back to its own
    // business, 0 = its usual perch time on a trunk/wall/ledge, nothing on the ground).
    internal struct JumpStep
    {
        public JumpKind Kind;
        public Vector3 To, Normal;
        public GameObject Tree;          // Tree only
        public float Height;             // Tree only: metres up the trunk (0 = the highest of the usual heights that fits)
        public float Hold;
        public float Radius;             // Wall only: a pole's radius (it wraps round it like a trunk); 0 = a flat wall
        public bool Roof;                // Wall/Ledge: a leap of the roof trip (JumpingSpiderRoof.cs): it may land on the ship, and the leap is checked along its arc
        public bool Reel;                // Bob only: go by a silk line (JumpingSpiderReel.cs) even if a leap would reach. Without it a line is still used when a leap cannot reach (too far, too high, roof arc blocked).

        public static JumpStep Ground(Vector3 to, float hold = 0f) { return new JumpStep { Kind = JumpKind.Ground, To = to, Normal = Vector3.up, Hold = hold }; }
        public static JumpStep OnTree(GameObject tree, float height = 0f, float hold = 0f) { return new JumpStep { Kind = JumpKind.Tree, Tree = tree, To = tree != null ? tree.transform.position : Vector3.zero, Normal = Vector3.up, Height = height, Hold = hold }; }
        public static JumpStep Wall(Vector3 at, Vector3 normal, float hold = 0f, float radius = 0f) { return new JumpStep { Kind = JumpKind.Wall, To = at, Normal = normal.normalized, Hold = hold, Radius = radius }; }
        public static JumpStep Ledge(Vector3 top, float hold = 0f) { return new JumpStep { Kind = JumpKind.Ledge, To = top, Normal = Vector3.up, Hold = hold }; }

        public override string ToString() { return Kind + " " + To.ToString("F1") + (Hold > 0f ? " hold " + Hold.ToString("0.#") : ""); }
    }

    public partial class JumpingSpiderAI
    {
        // ---- hooks other features may set (host) ----
        // spots it must never land on (deep flood water...). Checked by the planner, and again before each leg.
        internal static Func<Vector3, bool> AvoidLanding = null;
        // more places the planner may use (wall perches, ledges): given the spider, where it is, how far it may go
        internal static Func<JumpingSpiderAI, Vector3, float, IEnumerable<JumpStep>> ExtraJumpSpots = null;

        internal static float ChainLegMax = 26f;          // no single leg of a queue longer than this
        // the most a ground-to-ground hop may climb or drop; the jump queue and the flood route finder (Walls) use the same numbers
        internal const float MaxHopUp = 4.5f, MaxHopDown = 8f;
        // the arc of a leap off a trunk, wall or ledge down to the ground (lower than a hop from the ground, HopArc)
        private static float PerchArc(float len) { return 0.6f + 0.05f * len; }

        private readonly List<JumpStep> jumps = new List<JumpStep>();
        private int jumpAt = -1;                           // index of the leg under way (-1 = no queue)
        private Vector3 jumpLegTo;                         // where that leg was aimed, to notice something else taking the spider over
        private float jumpHoldUntil;
        private bool jumpLanded;                           // the leg under way has landed and is holding
        private string jumpWhy = "";
        private Action<JumpingSpiderAI, bool> jumpDone;

        internal bool Jumping { get { return jumpAt >= 0; } }
        internal int JumpsLeft { get { return jumpAt < 0 ? 0 : jumps.Count - jumpAt; } }
        internal static string LastJumps = "none";

        // a spot is avoided if any API no-landing zone or our own AvoidLanding test says so (a test that throws counts as "fine")
        private static bool AvoidAt(Vector3 p)
        {
            if (CompanyNav.Barred(p) || HungToDry.HungToDryAPI.Jumper.NoLanding(p)) return true;
            if (AvoidLanding == null) return false;
            try { return AvoidLanding(p); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return false; }
        }

        // Host: start (or replace) a queue. False if it cannot start now (not the host, dead, aboard the ship, busy with something that is
        // not roaming or perching). It starts at once; done(spider, true) after the last leg lands, done(spider, false) if it is cut short.
        internal bool QueueJumps(IList<JumpStep> steps, string why, Action<JumpingSpiderAI, bool> done = null)
        {
            if (!IsOwner || isEnemyDead || stowed || steps == null || steps.Count == 0) return false;
            if (Jumping) CancelJumps("replaced by a new queue");
            // roaming, crouched for an ordinary hop (that hop is dropped), just down from one, or perched
            if (mood != Mood.Calm && mood != Mood.Aim && mood != Mood.Landed && mood != Mood.Perch) { LastJumps = "busy (" + mood + ")"; return false; }
            if (mood != Mood.Perch && (agent == null || !agent.enabled || !agent.isOnNavMesh)) { LastJumps = "not on the ground"; return false; }
            if (stunNormalizedTimer > 0f) { LastJumps = "stunned"; return false; }
            if (mood == Mood.Aim) { hopping = false; SetMood(Mood.Calm); }
            jumps.Clear(); jumps.AddRange(steps); jumpWhy = why ?? ""; jumpDone = done; jumpAt = 0;
            Plugin.Dbg("Jumping Spider: queues " + jumps.Count + " jumps (" + jumpWhy + "): " + string.Join(" > ", jumps.ConvertAll(j => j.ToString()).ToArray()) + ".");
            if (!StartLeg()) return false;
            return true;
        }

        // Host: stop the queue. The leg in the air finishes (it lands or clings as usual) and the spider goes back to its own ways.
        internal void CancelJumps(string why)
        {
            if (!Jumping) return;
            EndJumps(false, why);
        }

        private void EndJumps(bool ok, string why)
        {
            int at = jumpAt, n = jumps.Count;
            jumpAt = -1; jumpLanded = false;
            Action<JumpingSpiderAI, bool> d = jumpDone; jumpDone = null;
            LastJumps = (ok ? "done: " : "stopped at leg " + (at + 1) + " of " + n + ": ") + why;
            Plugin.Dbg("Jumping Spider: jump queue (" + jumpWhy + ") " + LastJumps + ".");
            nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            if (d != null) { try { d(this, ok); } catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: jump queue callback failed: " + e); } }
        }

        // The start of a leg, from wherever it is now (on the ground after landing, or perched). False = the queue has ended.
        private bool StartLeg()
        {
            if (jumpAt >= jumps.Count) { EndJumps(true, "all " + jumps.Count + " legs"); return false; }
            JumpStep s = jumps[jumpAt];
            jumpLanded = false;
            bool perched = mood == Mood.Perch;
            Vector3 from = transform.position, start = from + (perched ? clingN * 0.5f : Vector3.up * 0.6f);
            string bad = null;
            switch (s.Kind)
            {
                case JumpKind.Ground:
                {
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(s.To, out h, 2.5f, NavMesh.AllAreas)) { bad = "no ground at " + s.To.ToString("F1"); break; }
                    Vector3 to = h.position;
                    if (AvoidAt(to)) { bad = "landing spot is to be avoided"; break; }
                    float len = Vector3.Distance(from, to);
                    bool reel = Reel.Wanted(this, s.Reel, len > ChainLegMax, false);     // a gap too wide to leap: a silk line (Bob only)
                    if (len > (reel ? Reel.MaxLen : ChainLegMax)) { bad = "too far (" + len.ToString("0") + " m)"; break; }
                    float arc = 0f;                 // a silk line pulls him straight
                    if (!reel) arc = perched ? PerchArc(len) : HopArc(from, to);
                    Vector3 end = to + Vector3.up * 0.6f;
                    bool blocked = reel ? Physics.Linecast(start, end, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) : !ArcFree(start, end, arc);
                    if (blocked) { bad = reel ? "silk line blocked" : "arc blocked"; break; }
                    jumpLegTo = to;
                    if (reel || perched || mood == Mood.Landed && (agent == null || !agent.enabled || !agent.isOnNavMesh))
                    {   // straight off the trunk / wall / ledge, as when coming down (or pulled along a silk line)
                        leapFrom = from; leapTo = to; onWall = false;
                        leapDur = reel ? Reel.Dur(len) : Mathf.Clamp(len / LeapSpeed, 0.45f, 1.3f); leapArc = arc;
                        hopping = true; watching = null;
                        if (agent != null && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
                        SetMood(Mood.Hop);
                        if (reel) Reel.Fire(this, to + Vector3.up * 0.1f, leapDur, "a gap of " + len.ToString("0") + " m");
                    }
                    else
                    {   // from the ground: crouch, turn, go (AimUpdate takes it from there)
                        hopTo = to; hopping = true; watching = null; looking = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                        if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); }
                        SetMood(Mood.Aim);
                    }
                    break;
                }
                case JumpKind.Tree:
                {
                    if (s.Tree == null) { bad = "tree gone"; break; }
                    Vector3 c0 = s.Tree.transform.position;
                    Vector3 outward = from - c0; outward.y = 0f; outward = outward.sqrMagnitude < 0.01f ? Vector3.forward : outward.normalized;
                    Vector3 p = Vector3.zero, n = outward, tc = c0; float tr = 0.85f; bool ok = false;
                    if (s.Height > 0f) ok = TrunkFit(s.Tree, outward, s.Height, out p, out n, out tc, out tr);
                    if (!ok) foreach (float hgt in TreeHeights) if (TrunkFit(s.Tree, outward, hgt, out p, out n, out tc, out tr)) { ok = true; break; }
                    if (!ok) { bad = "no trunk to cling to"; break; }
                    float off; bool bark = Bark(c0, p, n, out off);
                    Vector3 to = bark ? p + n * (off + TrunkGap) : p + n * 0.08f;
                    if (Vector3.Distance(from, to) > ChainLegMax) { bad = "tree too far"; break; }
                    if (Physics.Linecast(start, to + n * 0.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) { bad = "way to the trunk blocked"; break; }
                    float radius = bark ? TrunkRadius(c0, p, n, off, tr) : tr;
                    Cling(from, to, n, c0, radius, 0.8f + 0.1f * Vector3.Distance(from, to));
                    onWall = false;
                    break;
                }
                case JumpKind.Wall:
                case JumpKind.Ledge:
                {
                    Vector3 n = s.Kind == JumpKind.Ledge ? Vector3.up : s.Normal;
                    Vector3 to = s.To + n * 0.03f;
                    float len = Vector3.Distance(from, to);
                    Vector3 end = to + n * 0.4f;
                    float upArc = 0.5f + 0.08f * len + Mathf.Max(0f, to.y - from.y) * 0.3f;   // (the arc Cling flies, below)
                    bool arcBlocked = s.Roof && !ArcFree(start, end, upArc);
                    // too far or too high to leap, or the roof leap's arc is blocked: a silk line (Bob only)
                    bool reel = Reel.Wanted(this, s.Reel, len > ChainLegMax || to.y - from.y > Reel.RiseOver, arcBlocked);
                    if (len > (reel ? Reel.MaxLen : ChainLegMax)) { bad = "too far"; break; }
                    if (!s.Roof && AvoidAt(s.Kind == JumpKind.Wall ? to + Vector3.down * 0.6f : to)) { bad = "spot is to be avoided"; break; }
                    bool blocked = reel || !s.Roof ? Physics.Linecast(start, end, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) : arcBlocked;
                    if (blocked) { bad = reel ? "silk line blocked" : "way blocked"; break; }
                    // the ground under it, for when it comes down on its own
                    RaycastHit g; Vector3 ground = s.Kind == JumpKind.Ledge ? to
                        : Physics.Raycast(to + n * 0.6f, Vector3.down, out g, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) ? g.point : to;
                    Cling(from, to, n, ground, s.Radius > 0f ? s.Radius : 30f, reel ? 0f : upArc, reel ? Reel.Dur(len) : -1f);
                    if (reel) Reel.Fire(this, to, leapDur, s.Kind + " " + (to.y - from.y).ToString("0.0") + " m up, " + len.ToString("0") + " m away");
                    onWall = true;      // a wall, pole or ledge: no climbing for the treetop, and it moves on from it as from a wall
                    break;
                }
            }
            if (bad != null) { EndJumps(false, "leg " + (jumpAt + 1) + " (" + s.Kind + "): " + bad); return false; }
            Plugin.Dbg("Jumping Spider: jump " + (jumpAt + 1) + " of " + jumps.Count + " (" + s.Kind + ") to " + jumpLegTo.ToString("F1") + ".");
            return true;
        }

        // on to a trunk, wall or ledge: the tree climb's flight (Mood.Climb -> Clung -> Mood.Perch)
        private void Cling(Vector3 from, Vector3 to, Vector3 n, Vector3 anchor, float radius, float arc, float dur = -1f)
        {
            leapFrom = from; leapTo = to; clingN = n; trunkAt = anchor; clingR = radius; jumpLegTo = to;
            float len = Vector3.Distance(from, to);
            leapDur = dur > 0f ? dur : Mathf.Clamp(len / LeapSpeed, 0.5f, 1.3f); leapArc = arc;
            hopping = false; watching = null; moveTowardsDestination = false;
            if (agent != null && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Climb);
        }

        // is the hop's arc clear? 8 straight pieces along a sine arc that peaks 'arc' m above the line from start to end
        private static bool ArcFree(Vector3 start, Vector3 end, float arc)
        {
            Vector3 last = start;
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f;
                Vector3 next = Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * arc);
                if (Physics.Linecast(last, next, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
                last = next;
            }
            return true;
        }

        // Host, every frame from AttackUpdate (before the mood switch). True = the queue has handled this frame.
        private bool JumpQueueUpdate()
        {
            if (!Jumping) return false;
            if (isEnemyDead || stowed) { EndJumps(false, isEnemyDead ? "died" : "stowed away"); return false; }
            if (stunNormalizedTimer > 0f) { EndJumps(false, "stunned"); return false; }
            // something else has the spider now (hiding, a quake leap, a latch...): let it be. The leg is still ours only while the spider
            // flies (or has landed) where this leg aimed; anything that re-aimed it has taken over.
            bool ours = mood == Mood.Aim ? (hopTo - jumpLegTo).sqrMagnitude < 0.01f
                      : (mood == Mood.Hop || mood == Mood.Climb || mood == Mood.Landed || mood == Mood.Perch) && (leapTo - jumpLegTo).sqrMagnitude < 0.01f;
            if (!ours) { EndJumps(false, "something else took over (" + mood + ")"); return false; }
            if (mood == Mood.Aim || mood == Mood.Hop || mood == Mood.Climb) return false;            // under way: the usual code flies it
            JumpStep s = jumps[jumpAt];
            bool last = jumpAt == jumps.Count - 1;
            if (!jumpLanded)
            {
                if (mood == Mood.Landed && Time.time - moodAt < (rescueFor != null ? RescueCrouch : LandTime)) return false;
                jumpLanded = true;
                jumpHoldUntil = Time.time + Mathf.Max(0f, s.Hold);
                if (last)
                {   // the last leg is down: hand the spider back
                    if (mood == Mood.Perch) perchFor = s.Hold > 0f ? s.Hold : perchFor;
                    EndJumps(true, "all " + jumps.Count + " legs");
                    return false;                                                                   // Landed -> Calm, or PerchUpdate, as usual
                }
            }
            if (mood == Mood.Perch && jumpWhy != RescueWhy && Time.time >= nextSnakeLook) { nextSnakeLook = Time.time + 1f; if (Snaked() != null) { EndJumps(false, "someone has a tulip snake"); return false; } }
            if (Time.time < jumpHoldUntil) return true;                                             // holding: standing (Landed) or clinging (Perch)
            jumpAt++;
            if (!StartLeg())
            {   // could not go on: from the ground it simply roams again; from a perch PerchUpdate brings it down in a moment
                if (mood == Mood.Landed) { hopping = false; nextMove = Time.time + 0.8f; SetMood(Mood.Calm); }
                else if (mood == Mood.Perch) perchFor = Mathf.Min(perchFor, Time.time - moodAt + 1.5f);
                return true;
            }
            return true;
        }

        // ---- planning a chain toward a goal (host) ----
        // Greedy: from where it is, the reachable spot (of the kinds allowed) that is nearest the goal and at least 2 m nearer than here,
        // then again from there, up to maxSteps legs. True = the plan ends within 'arrive' metres (flat) of the goal; the plan may be
        // non-empty even when false (it gets as near as it can). It ends on the ground when it can.
        internal bool PlanJumps(Vector3 goal, int maxSteps, JumpKinds kinds, out List<JumpStep> plan, float arrive = 4f)
        {
            plan = new List<JumpStep>();
            Vector3 at = transform.position, atN = mood == Mood.Perch ? clingN : Vector3.up;
            bool atGround = mood != Mood.Perch;
            var usedTrees = new HashSet<GameObject>();
            string why = "";
            for (int k = 0; k < maxSteps; k++)
            {
                float now = Flat(at, goal);
                if (now <= arrive && atGround) break;
                JumpStep best = default(JumpStep); float bestD = now - 2f; bool found = false; Vector3 bestAt = at, bestN = Vector3.up;
                Vector3 start = at + atN * (atGround ? 0.6f : 0.5f);
                foreach (JumpStep c in Candidates(at, goal, kinds, usedTrees))
                {
                    Vector3 land; Vector3 n;
                    if (c.Kind == JumpKind.Tree)
                    {
                        Vector3 outward = at - c.Tree.transform.position; outward.y = 0f; outward = outward.sqrMagnitude < 0.01f ? Vector3.forward : outward.normalized;
                        Vector3 p, nn, tc; float tr; bool ok = false; p = Vector3.zero; nn = outward;
                        foreach (float hgt in c.Height > 0f ? new[] { c.Height } : TreeHeights) if (TrunkFit(c.Tree, outward, hgt, out p, out nn, out tc, out tr)) { ok = true; break; }
                        if (!ok) continue;
                        land = p + nn * 0.08f; n = nn;
                    }
                    else { land = c.To; n = c.Kind == JumpKind.Ledge ? Vector3.up : c.Normal; }
                    float d = Flat(land, goal);
                    // a trunk or wall only counts as clearly nearer: the planner likes to finish on the ground
                    if (c.Kind != JumpKind.Ground) d += 1f;
                    if (d >= bestD) continue;
                    float len = Vector3.Distance(at, land);
                    if (len > ChainLegMax || len < 2f) continue;
                    if (c.Kind == JumpKind.Ground && (land.y - at.y > MaxHopUp || land.y - at.y < -MaxHopDown)) continue;
                    if (AvoidAt(c.Kind == JumpKind.Wall ? land + Vector3.down * 0.6f : land)) continue;
                    bool clear = c.Kind == JumpKind.Ground ? ArcFree(start, land + Vector3.up * 0.6f, atGround ? HopArc(at, land) : PerchArc(len))
                                                          : !Physics.Linecast(start, land + n * 0.6f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                    if (!clear) continue;
                    best = c; bestD = d; bestAt = land; bestN = n; found = true;
                }
                if (!found) { why = "no spot nearer from " + at.ToString("F1"); break; }
                plan.Add(best);
                if (best.Kind == JumpKind.Tree) usedTrees.Add(best.Tree);
                at = bestAt; atN = best.Kind == JumpKind.Ground ? Vector3.up : bestN; atGround = best.Kind == JumpKind.Ground;
            }
            bool reached = atGround && Flat(at, goal) <= arrive;
            LastJumps = "plan " + plan.Count + " legs, ends " + Flat(at, goal).ToString("0") + " m from the goal" + (reached ? "" : " (" + (why.Length > 0 ? why : "out of legs") + ")");
            Plugin.Dbg("Jumping Spider: " + LastJumps + ": " + string.Join(" > ", plan.ConvertAll(j => j.ToString()).ToArray()) + ".");
            return reached;
        }

        // places one leg from 'at' could reach
        private IEnumerable<JumpStep> Candidates(Vector3 at, Vector3 goal, JumpKinds kinds, HashSet<GameObject> usedTrees)
        {
            float reach = Mathf.Min(HopFar, ChainLegMax);
            if ((kinds & JumpKinds.Ground) != 0)
            {
                if (allAINodes != null)
                    foreach (GameObject n in allAINodes)
                    {
                        if (n == null || Vector3.Distance(n.transform.position, at) > reach + 2f) continue;
                        NavMeshHit h;
                        if (NavMesh.SamplePosition(n.transform.position, out h, 2.5f, NavMesh.AllAreas)) yield return JumpStep.Ground(h.position);
                    }
                // straight toward the goal, too (the last stretch to the ship has no nodes)
                Vector3 way = goal - at; way.y = 0f; float left = way.magnitude;
                if (left > 1f)
                    foreach (float f in new[] { 1f, 0.75f, 0.5f, 0.3f })
                    {
                        float go = Mathf.Min(reach * f, left);
                        NavMeshHit h;
                        if (go >= 2f && NavMesh.SamplePosition(at + way / left * go, out h, 3f, NavMesh.AllAreas)) yield return JumpStep.Ground(h.position);
                    }
            }
            if ((kinds & JumpKinds.Tree) != 0 && Plugin.JumpingSpiderTrees.Value)
                foreach (GameObject t in TreePerch.Trees())
                    if (t != null && !usedTrees.Contains(t) && Flat(t.transform.position, at) <= TrunkReach && Flat(t.transform.position, at) > 2.5f) yield return JumpStep.OnTree(t);
            if (ExtraJumpSpots != null && (kinds & (JumpKinds.Wall | JumpKinds.Ledge)) != 0)
            {
                IEnumerable<JumpStep> more = null;
                try { more = ExtraJumpSpots(this, at, reach); } catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: extra jump spots failed: " + e.Message); }
                if (more != null)
                    foreach (JumpStep s in more)
                        if ((s.Kind == JumpKind.Wall && (kinds & JumpKinds.Wall) != 0) || (s.Kind == JumpKind.Ledge && (kinds & JumpKinds.Ledge) != 0)) yield return s;
            }
        }
    }
}
