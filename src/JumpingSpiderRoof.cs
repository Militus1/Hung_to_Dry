// The roof lookout. On a landed ship with a roof it can stand on (2 Story Ship's tall roof, or any ship's), now and then a wild jumper
// near the ship leaps up the outside of the hull, a few short leaps one above the other, over the edge on to the roof, and sits up
// there a while watching the crew come and go. It comes down on its web parachute (JumpingSpiderChute.cs). Never in a storm (the
// lightning), and never while the ship is taking off: it comes down first.
// Nothing here knows about any ship mod: the hull and the roof are found by rays against the ship's own colliders. The leaps are the
// jump queue's (JumpingSpiderJumps.cs), marked Roof so the queue lets them land on the ship (it keeps every other leap off it).
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning (host)
        internal static bool RoofOn = true;                              // false: no roof trips
        internal static float RoofChance = 0.12f;                        // of the hops of a jumper near the ship, how many become a roof trip
        internal static float RoofEvery = 240f;                          // seconds between roof trips (all jumpers together)
        internal static float RoofNear = 16f;                            // it starts only this close to the bottom leap on the hull
        internal static float RoofStep = 3.2f;                           // the most each leap up the hull climbs
        internal static float RoofSlope = 0.8f;                          // the steepest roof it sits on (normal.y; 0.8 is about 37 degrees)
        internal static float RoofMinUp = 3f;                            // a roof lower than this over the ground is not worth it
        internal static float RoofFirstUp = 7.5f;                        // its first leap, from the ground on to the hull, climbs at most this (the hull's low part is thrusters and pipes)
        internal static float RoofHoldMin = 25f, RoofHoldMax = 60f;      // seconds up there
        internal static float RoofWatch = 35f;                           // it turns to watch anyone this close
        internal static string RoofInfo = "none";

        private static float roofNext;                                   // host: no trip before this (all jumpers)
        private static JumpingSpiderAI roofer;                           // host: the one up there, or on its way (one at a time)
        private bool onRoof;                                             // host: perched on the roof (not on the way up)
        private float roofUntil, roofLookAt;
        private Vector3 roofOut;                                         // the way off: away from the ship, flat

        // (Hazard: a meteor shower or a tornado too, not only a storm)
        private static bool RoofWeatherOk { get { return !StowWeather.Stormy && !StowWeather.Hazard && !StowWeather.Flooded; } }

        // host, from the idle pick (JumpingSpiderUtility.cs): may it make a trip up to the roof now at all?
        private bool RoofReady()
        {
            return RoofOn && WallsOn && Time.time >= roofNext && (roofer == null || roofer == this || roofer.isEnemyDead);
        }

        // host: the trip itself. True: under way.
        private bool StartRoof() { return TryRoof(false) == null; }

        // Host: plan the way up and start it. Null when it went; otherwise why not. 'dry': only plan (for the kit).
        internal string TryRoof(bool dry)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.elevatorTransform == null || s.shipBounds == null) return RoofInfo = "no ship";
            if (!s.shipHasLanded || s.shipIsLeaving || s.inShipPhase) return RoofInfo = "the ship is not landed";
            if (!RoofWeatherOk) return RoofInfo = "not in this weather";
            if (!dry && (Jumping || mood != Mood.Calm || agent == null || !agent.enabled || !agent.isOnNavMesh)) return RoofInfo = "busy (" + mood + ")";
            List<JumpStep> plan; Vector3 outward;
            string why = PlanRoof(transform.position, out plan, out outward);
            if (why != null) return RoofInfo = why;
            RoofInfo = plan.Count + " leaps: " + string.Join(", ", plan.ConvertAll(j => j.ToString()).ToArray());
            if (dry) return "plan " + RoofInfo;
            float hold = Random.Range(RoofHoldMin, RoofHoldMax);
            if (!QueueJumps(plan, "up to the ship's roof", (sp, ok) => sp.OnTheRoof(ok, hold))) return RoofInfo = "queue refused (" + LastJumps + ")";
            roofer = this; roofNext = Time.time + RoofEvery; roofOut = outward;
            nextHop = Time.time + Random.Range(HopEveryMin, HopEveryMax);
            Plugin.Dbg("Jumping Spider: leaps up the outside of the ship to sit on the roof (" + RoofInfo + ").");
            return null;
        }

        // the jump queue's end: up there (ok) or cut short (it is somewhere on the way: the usual perch code brings it down)
        private void OnTheRoof(bool ok, float hold)
        {
            if (!ok || mood != Mood.Perch) { if (roofer == this) roofer = null; return; }
            onRoof = true; roofUntil = Time.time + hold; roofLookAt = 0f;
            Plugin.Dbg("Jumping Spider: up on the ship's roof at " + transform.position.ToString("F1") + ", it sits and watches for " + hold.ToString("0") + " s.");
        }

        // Host, every frame (from AttackUpdate). True: on the roof, this frame is dealt with.
        private bool RoofUpdate()
        {
            if (!onRoof) return false;
            if (mood != Mood.Perch) { onRoof = false; if (roofer == this) roofer = null; return false; }    // something moved it
            StartOfRound s = StartOfRound.Instance;
            string why = RoofLeaveReason(s);
            if (why != null) { RoofDown(why); return true; }
            if (Time.time >= roofLookAt)
            {   // turns to watch whoever is nearest (from up here, further than on a wall)
                roofLookAt = Time.time + Random.Range(SpinEveryMin, SpinEveryMax);
                PlayerControllerB p = Nearest(RoofWatch);
                Vector3 to = p != null ? Vector3.ProjectOnPlane(p.transform.position - transform.position, clingN) : Vector3.zero;
                if (to.sqrMagnitude > 0.01f) perchSpinTo = Vector3.SignedAngle(PerchBase() * Vector3.forward, to, clingN);
                else perchSpinTo = Mathf.Clamp(perchSpinTo + Random.Range(-100f, 100f), -170f, 170f);
                SendMood();
            }
            return true;
        }

        // host: why it has to leave the roof now; null = it can stay
        private string RoofLeaveReason(StartOfRound s)
        {
            if (s == null || s.shipIsLeaving || !s.shipHasLanded || s.inShipPhase) return "the ship is taking off";
            if (stunNormalizedTimer > 0f) return "stunned";
            if (StowWeather.Stormy) return "a storm: lightning";
            if (StowWeather.Hazard) return StowWeather.HazardName;
            if (StowWeather.Seeks(this)) return StowWeather.Why;
            if (Time.time >= roofUntil) return "done watching";
            if (MedicWantsHim()) return "someone is hurt";
            return null;
        }

        // host: off the roof, away from the ship, on the web parachute (a short leap if it is not far enough down for one)
        private void RoofDown(string why)
        {
            onRoof = false; onWall = false; if (roofer == this) roofer = null;
            Vector3 from = transform.position, to = from;
            bool found = false;
            for (float k = 4f; k <= 10f && !found; k += 1.5f)
            {
                // the ground out there: straight down from beside the ship (the navmesh point nearest, but well below the roof)
                Vector3 over = from + roofOut * k; RaycastHit g; NavMeshHit h;
                if (!Physics.Raycast(over, Vector3.down, out g, 40f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (g.transform.IsChildOf(StartOfRound.Instance.elevatorTransform)) continue;          // the catwalk or a step: not the ground
                if (!NavMesh.SamplePosition(g.point, out h, 2f, NavMesh.AllAreas) || h.position.y > from.y - 2f) continue;
                to = h.position; found = true;
            }
            if (!found) { NavMeshHit n; if (NavMesh.SamplePosition(from + Vector3.down * 3f, out n, 40f, NavMesh.AllAreas)) to = n.position; }
            Plugin.Dbg("Jumping Spider: comes down off the ship's roof (" + why + ").");
            if (MaybeChute(from, to)) return;
            leapFrom = from; leapTo = to;
            leapDur = Mathf.Clamp(Vector3.Distance(from, to) / LeapSpeed, 0.5f, 1.2f); leapArc = 0.8f;
            hopping = true; nextHop = Time.time + Random.Range(HopEveryMin, HopEveryMax);
            SetMood(Mood.Hop);
        }

        // notes why the face toward 'dir' will not do, and hands the reason back
        private static string RoofRefusal(System.Text.StringBuilder why, Vector3 dir, string reason)
        {
            why.Append(" [" + dir.ToString("F1") + ": " + reason + "]");
            return reason;
        }

        // Host: a way up from 'from': leaps up one face of the hull (each spot flat and roomy, each leap clear), then over the edge on
        // to the roof. Null when found; otherwise why not. 'outward': the flat direction away from that face (the way off later).
        internal static string PlanRoof(Vector3 from, out List<JumpStep> plan, out Vector3 outward)
        {
            plan = null; outward = Vector3.forward;
            StartOfRound s = StartOfRound.Instance;
            Transform ship = s.elevatorTransform; int mask = s.collidersAndRoomMaskAndDefault;
            Bounds b = s.shipBounds.bounds;
            Vector3 mid = new Vector3(b.center.x, 0f, b.center.z);
            // the faces round the ship, nearest first: a ray in toward the middle from 8 sides
            var sides = new List<Vector3>();
            for (int k = 0; k < 8; k++) sides.Add(Quaternion.Euler(0f, k * 45f, 0f) * ship.forward);
            Vector3 me = from - mid; me.y = 0f;
            sides.Sort((p, q) => Vector3.Angle(p, me).CompareTo(Vector3.Angle(q, me)));
            string last = "no hull face"; var why = new System.Text.StringBuilder();
            foreach (Vector3 dir0 in sides)
            {
                Vector3 dir = dir0.normalized;
                float reach = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)))) + 4f;
                Vector3 outside = mid + dir * reach;
                // the ground out there
                NavMeshHit g;
                if (!NavMesh.SamplePosition(new Vector3(outside.x, from.y, outside.z), out g, 6f, NavMesh.AllAreas)) { last = RoofRefusal(why, dir, "no ground by a face"); continue; }
                float gy = g.position.y;
                // the face: rays in from high over the roof down to 2 m over the ground; a run of hits on the ship's own wall about the
                // same distance in is one face (a rail or a thruster breaks a run). The longest run, top first.
                var hits = new List<RaycastHit>(); var run = new List<RaycastHit>();
                for (float y = b.max.y + 1f; y >= gy + 2f; y -= 0.25f)
                {
                    RaycastHit h;
                    Vector3 o = new Vector3(outside.x, y, outside.z);
                    bool wall = Physics.Raycast(o, -dir, out h, reach + 2f, mask, QueryTriggerInteraction.Ignore) && h.transform.IsChildOf(ship) && Mathf.Abs(h.normal.y) <= 0.3f;
                    if (wall && (run.Count == 0 || Mathf.Abs(h.distance - run[run.Count - 1].distance) <= 0.3f)) { run.Add(h); continue; }
                    if (run.Count > hits.Count) hits = run;
                    run = new List<RaycastHit>();
                    if (wall) run.Add(h);
                }
                if (run.Count > hits.Count) hits = run;
                if (hits.Count < 4) { last = "no tall hull face"; why.Append(" [" + dir.ToString("F1") + " face " + hits.Count + "]"); continue; }
                RaycastHit top = hits[0]; Vector3 n = top.normal; n.y = 0f; n.Normalize();
                // the roof: down just in from the top of the face; flat, open to the sky, its own collider
                RaycastHit r; Vector3 roof = Vector3.zero, roofN = Vector3.up; bool roofOk = false; string rw = "";
                for (float inset = 0.6f; inset <= 3f && !roofOk; inset += 0.3f)
                {
                    Vector3 o = top.point - n * inset + Vector3.up * 1.5f;
                    if (!Physics.Raycast(o, Vector3.down, out r, 2.5f, mask, QueryTriggerInteraction.Ignore)) { rw = "nothing under"; continue; }
                    if (!r.transform.IsChildOf(ship) || r.normal.y < RoofSlope) { rw = r.collider.name + " n" + r.normal.y.ToString("F2"); continue; }
                    if (r.point.y - gy < RoofMinUp) { rw = "low"; continue; }
                    RaycastHit sky; if (Physics.Raycast(r.point + Vector3.up * 0.3f, Vector3.up, out sky, 4f, mask, QueryTriggerInteraction.Ignore)) { rw = "covered by " + sky.collider.name; continue; }
                    if (!FlatPatch(r.point, r.normal, mask)) { rw = "not flat " + r.collider.name; continue; }
                    roof = r.point; roofN = r.normal; roofOk = true;
                }
                if (!roofOk) { last = "no roof spot over a face"; why.Append(" [" + dir.ToString("F1") + " top " + top.point.ToString("F1") + " " + top.collider.name + ": " + rw + "]"); continue; }
                // the steps up the face: from the top down, every RoofStep, each a good spot; the top one at least 0.5 m under the edge
                var steps = new List<RaycastHit>();
                float want = top.point.y - 0.5f;
                for (int k = 0; k < hits.Count; k++)
                {
                    RaycastHit h = hits[k];
                    if (h.point.y > want) continue;
                    if (!GoodSpot(h.point, h.normal, mask)) continue;
                    if (steps.Count > 0 && Physics.Linecast(h.point + h.normal * 0.5f, steps[steps.Count - 1].point + h.normal * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                    steps.Add(h); want = h.point.y - RoofStep;
                    if (h.point.y - gy < RoofStep) break;                               // low enough to reach from the ground
                }
                if (steps.Count == 0) { last = RoofRefusal(why, dir, "no spot to cling to on a face"); continue; }
                steps.Reverse();
                if (steps[0].point.y - gy > RoofFirstUp) { last = RoofRefusal(why, dir, "the hull's lowest spot is too high (" + (steps[0].point.y - gy).ToString("0.0") + " m)"); continue; }
                // its first leap is from where it is: near enough, and clear
                Vector3 first = steps[0].point + steps[0].normal * 0.03f;
                if (Vector3.Distance(from, first) > RoofNear) { last = RoofRefusal(why, dir, "too far from the ship (" + Vector3.Distance(from, first).ToString("0") + " m)"); continue; }
                if (Physics.Linecast(from + Vector3.up * 0.6f, first + steps[0].normal * 0.4f, mask, QueryTriggerInteraction.Ignore)) { last = RoofRefusal(why, dir, "the leap to the hull is blocked"); continue; }
                // the last leap, over the edge: the arc the queue will fly
                Vector3 lastAt = steps[steps.Count - 1].point, roofTo = roof + roofN * 0.03f;
                float len = Vector3.Distance(lastAt, roofTo), arc = 0.5f + 0.08f * len + Mathf.Max(0f, roofTo.y - lastAt.y) * 0.3f;
                if (!ArcFree(lastAt + n * 0.5f, roofTo + roofN * 0.4f, arc)) { last = RoofRefusal(why, dir, "the leap over the edge is blocked"); continue; }
                plan = new List<JumpStep>();
                foreach (RaycastHit h in steps) { JumpStep j = JumpStep.Wall(h.point, h.normal, 0.35f); j.Roof = true; plan.Add(j); }
                JumpStep up = JumpStep.Wall(roof, roofN, 0f); up.Roof = true; plan.Add(up);   // a pitched roof: it sits square on the slope
                outward = n;
                return null;
            }
            return last + why;
        }
    }
}
