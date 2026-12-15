// The tarantula's front legs as feelers (Matthew, 13 Dec 2026: "the front spider legs act as feelers, so when they hit something like a
// wall or a high terrain, the spider should change course and look for another route"; from the reference clip: "it walked into the
// plant and recoiled back a little"). The route (navmesh) only knows where its middle fits, so two feelers ahead at the front legs and one
// in the middle feel for walls and steep rises. On a touch: the leg that met it lifts, the spider backs off a little, picks a heading
// that feels clear and has a way, walks a short detour, then goes on to where it was going.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static bool Feelers = true;
        internal static float FeelHeight = 1.1f;     // metres above the ground the feeler runs: anything lower is stepped over
        internal static float FeelStep = 0.8f;       // ground rising this much within one sample (0.35 m) is too high to walk up
        internal static float FeelReach = 3.2f;      // metres ahead of its middle (its feet span 6 m)
        internal static float FeelSide = 1.1f;       // metres out to each side the two front feelers run
        internal static float RecoilBack = 0.6f, RecoilTime = 0.7f;
        internal static float DetourLength = 4f, DetourFor = 6f;
        private const float FeelSample = 0.35f;

        private float feelAt, recoilAt = -9f, feelAgainAt, detourUntil, firstTouchAt;
        private bool recoiling, detouring;
        private int touches;
        private byte feelCode;                        // 0 none, 1 left leg, 2 right leg, 3 both (sent to the other games)
        private float feelL, feelR;
        private Vector3 realGoal;
        private readonly NavMeshPath trial = new NavMeshPath();
        // Things it has already felt and backed away from on this errand: its front legs know about them now and it follows its route
        // round them. Without this it met the same wall end each time round, and gave up (test course, 13 Dec 2026).
        private readonly HashSet<Collider> felt = new HashSet<Collider>();
        private Collider met; private bool newOnly;

        internal bool Recoiling { get { return recoiling; } }

        // test read-out: what it thinks of its route
        internal string RouteDump()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return "route: off the navmesh";
            return "route: hasGoal=" + hasGoal + " pending=" + agent.pathPending + " hasPath=" + agent.hasPath + " status=" + agent.pathStatus + " corner=" + agent.steeringTarget.ToString("F1")
                + " remaining=" + agent.remainingDistance.ToString("F1") + " dest=" + agent.destination.ToString("F1") + " recoiling=" + recoiling + " detouring=" + detouring;
        }
        private bool Feeling { get { return recoiling || detouring; } }

        private void CancelFeel() { regained = 0; recoiling = false; detouring = false; feelCode = 0; touches = 0; felt.Clear(); stuckFor = 0f; }

        private static int FeelMask()
        {
            StartOfRound sor = StartOfRound.Instance;
            return (sor != null ? sor.collidersAndRoomMaskAndDefault : ~0) | LegGround.TreeLayerMask;   // a trunk is a wall to a feeler
        }

        // Ground it can already walk is no obstacle, however steep it looks to a leg: the route's own mesh carries straight on along
        // that leg's line, past what the feeler met (Matthew, 14 Dec 2026). Never a tree: the mesh can run right up through one.
        private bool RouteRuns(Vector3 dir, Vector3 aside, float d, Collider met)
        {
            if (((1 << met.gameObject.layer) & LegGround.TreeLayerMask) != 0 || agent == null) return false;
            NavMeshHit from, end;
            if (!NavMesh.SamplePosition(transform.position, out from, 1f, agent.areaMask)) return false;
            return !NavMesh.Raycast(from.position, from.position + dir * (d + 0.5f) + aside * Mathf.Clamp01(d), out end, agent.areaMask);
        }

        private static string FaceDeg(Vector3 normal) => " face " + (Mathf.Acos(Mathf.Clamp(normal.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("0") + " deg";

        // One feeler: from its middle, 'side' metres out, along 'dir'. True if it meets a wall or a rise it cannot walk up within 'reach'.
        private bool Probe(Vector3 dir, float side, float reach, out float dist, out string what)
        {
            dist = 0f; what = null;
            int mask = FeelMask();
            Vector3 origin = transform.position, across = Vector3.Cross(Vector3.up, dir);
            float ground = origin.y;
            RaycastHit h;
            if (Physics.Raycast(origin + Vector3.up * FeelHeight, Vector3.down, out h, FeelHeight + 1.5f, mask, QueryTriggerInteraction.Ignore)) ground = h.point.y;
            Vector3 last = new Vector3(origin.x, ground + FeelHeight, origin.z);
            for (float d = FeelSample; d <= reach + 0.001f; d += FeelSample)
            {
                // the two side feelers splay out from the middle to their full width over the first metre
                Vector3 p = origin + dir * d + across * (side * Mathf.Clamp01(d));
                Vector3 next = new Vector3(p.x, ground + FeelHeight, p.z);
                if (Physics.Linecast(last, next, out h, mask, QueryTriggerInteraction.Ignore) && h.normal.y < 0.6f && !(newOnly && felt.Contains(h.collider)) && !RouteRuns(dir, across * side, d, h.collider)) { met = h.collider; dist = d; what = "wall " + h.collider.name + FaceDeg(h.normal); return true; }
                if (Physics.Raycast(next, Vector3.down, out h, FeelHeight + 1.5f, mask, QueryTriggerInteraction.Ignore))
                {
                    float rise = h.point.y - ground;
                    if (rise > FeelStep && !(newOnly && felt.Contains(h.collider)) && !RouteRuns(dir, across * side, d, h.collider)) { met = h.collider; dist = d; what = "high ground +" + rise.ToString("0.0") + " m " + h.collider.name + FaceDeg(h.normal); return true; }
                    ground = h.point.y;
                }
                last = new Vector3(p.x, ground + FeelHeight, p.z);
            }
            return false;
        }

        // Which front leg would meet something on this heading: 0 none, 1 left, 2 right, 3 the middle (both).
        private byte Touch(Vector3 dir, float reach, out float dist, out string what)
        {
            if (Probe(dir, 0f, reach, out dist, out what)) return 3;
            float dl, dr; string wl, wr;
            bool left = Probe(dir, -FeelSide, reach, out dl, out wl), right = Probe(dir, FeelSide, reach, out dr, out wr);
            // both sides and not the middle is a gap it is walking into (a doorway): it draws its legs in and goes through (Room)
            if (left == right) return 0;
            // one side only counts when it is close: further out the body will have turned or passed it
            float d = left ? dl : dr;
            if (d > reach * 0.75f) return 0;
            // nor when something stands just as close on the other side of the middle: that is a doorway it is a little off centre in
            // (test course, 13 Dec 2026: the left feeler met the door frame and it never got through)
            Vector3 mid = transform.position + dir * d + Vector3.up * FeelHeight, other = Vector3.Cross(Vector3.up, dir) * (left ? 1f : -1f);
            if (Physics.Raycast(mid, other, FeelSide * 1.6f, FeelMask(), QueryTriggerInteraction.Ignore)) return 0;
            dist = d; what = left ? wl : wr;
            return left ? (byte)1 : (byte)2;
        }

        // Owner, every frame from Move, while it is walking the way it faces.
        private void Feel(float off)
        {
            if (!Feelers || NearDen || recoiling || Time.time < threadingUntil || Time.time < feelAt || Time.time < feelAgainAt || off > 30f) return;
            feelAt = Time.time + 0.1f;
            // no further than just past the point it is heading for (TarantulaGap.cs): beyond that it turns anyway
            Vector3 ahead = aim - transform.position; ahead.y = 0f;
            // (the end of the route: a little further, or it would stop with its legs in a wall behind the goal)
            bool turns = (aim - agent.pathEndPosition).sqrMagnitude > 0.25f;
            float reach = Mathf.Min(FeelReach, ahead.magnitude + (turns ? 0.5f : 2f));
            if (reach < 1f) return;
            float dist; string what;
            newOnly = true; met = null;
            byte touch = Touch(transform.forward, reach, out dist, out what);
            newOnly = false;
            if (touch == 0) return;
            if (met != null) felt.Add(met);
            if (!detouring) realGoal = destination;
            if (touches == 0 || Time.time - firstTouchAt > 25f) { touches = 0; firstTouchAt = Time.time; }
            touches++;
            recoiling = true; detouring = false; recoilAt = Time.time; feelCode = touch;
            Plugin.Log.LogInfo("[TAIFEELER] touch " + (touch == 1 ? "left" : touch == 2 ? "right" : "middle") + " at " + dist.ToString("0.0") + " m: " + what + " (touch " + touches + ", from " + transform.position.ToString("F1") + " heading " + transform.eulerAngles.y.ToString("0") + ")");
        }

        // Owner, every frame while recoiling: it steps back, slowing as it goes, then looks for another way.
        private void Recoil(float dt)
        {
            float k = (Time.time - recoilAt) / RecoilTime;
            speedNow = 0f; agent.speed = 0f; agent.velocity = Vector3.zero;
            if (k < 1f)
            {
                // half a sine over the first 60 % of the time: the distances add up to RecoilBack
                if (k < 0.6f) agent.Move(-transform.forward * (RecoilBack * Mathf.PI / (2f * 0.6f * RecoilTime) * Mathf.Sin(Mathf.PI * k / 0.6f) * dt));
                return;
            }
            recoiling = false; byte touched = feelCode; feelCode = 0;
            feelAgainAt = Time.time + 1f;
            if (touches >= 4) { GiveUp("touched " + touches + " times"); return; }
            Detour(touched);
        }

        private void Detour(byte touched)
        {
            // away from the side that was touched first; each further touch tries wider
            float away = touched == 1 ? 1f : touched == 2 ? -1f : (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            float[] turns = { 50f, -50f, 85f, -85f, 125f, -125f, 165f };
            for (int i = Mathf.Min(touches - 1, 2) * 2; i < turns.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, turns[i] * away, 0f) * transform.forward; dir.y = 0f; dir.Normalize();
                float dist; string what;
                if (Touch(dir, FeelReach, out dist, out what) != 0) continue;
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(transform.position + dir * DetourLength, out hit, 1.5f, agent.areaMask)) continue;
                if (!agent.CalculatePath(hit.position, trial) || trial.status != NavMeshPathStatus.PathComplete) continue;
                detouring = true; detourUntil = Time.time + DetourFor; hasGoal = true;
                SetDestinationToPosition(hit.position);
                Plugin.Log.LogInfo("[TAIFEELER] another way: turning " + (turns[i] * away).ToString("0") + " deg to " + hit.position.ToString("F1"));
                return;
            }
            GiveUp("no clear heading");
        }

        private void GiveUp(string why)
        {
            Plugin.Log.LogInfo("[TAIFEELER] gives up on " + realGoal.ToString("F1") + ": " + why);
            CancelFeel(); hasGoal = false; restUntil = Time.time + 2f;
            if (Now == State.Follow) feelAgainAt = Time.time + 4f;
            SetDestinationToPosition(transform.position);
        }

        // Owner, from DoAIInterval while it is feeling its way: the normal errands wait.
        private void FeelInterval()
        {
            if (recoiling || agent.pathPending) return;
            if (agent.remainingDistance > agent.stoppingDistance + 0.5f && Time.time < detourUntil) return;
            detouring = false; hasGoal = true;
            SetDestinationToPosition(realGoal);
            Plugin.Log.LogInfo("[TAIFEELER] detour done, on to " + realGoal.ToString("F1"));
        }

        // Owner: it has somewhere to go and is not moving ([TAISTUCK], once per standstill).
        private float stuckFor; private Vector3 stuckAt;
        private bool hadPath; private Vector3 hadDest;
        private void Stuck(float dt)
        {
            bool has = agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath;
            if (hadPath && !has && hasGoal && !agent.pathPending)
                Plugin.Log.LogInfo("[TAIPATHLOST] frame " + Time.frameCount + " at " + transform.position.ToString("F1") + " errand " + destination.ToString("F1") + " had " + hadDest.ToString("F1") + " now " + agent.destination.ToString("F1")
                    + " enabled=" + agent.enabled + " onMesh=" + agent.isOnNavMesh + " status=" + agent.pathStatus + " stopped=" + agent.isStopped + " stale=" + agent.isPathStale + " speed=" + speedNow.ToString("0.00") + " recoiling=" + recoiling + " swimming=" + swimming + " regained=" + regained);
            hadPath = has; if (has) hadDest = agent.destination;
            if (!hasGoal || recoiling || (transform.position - stuckAt).sqrMagnitude > 0.04f) { stuckAt = transform.position; stuckFor = 0f; return; }
            float before = stuckFor; stuckFor += dt;
            if (before < 3f && stuckFor >= 3f) Plugin.Log.LogInfo("[TAISTUCK] at " + transform.position.ToString("F1") + " " + RouteDump() + " speed=" + speedNow.ToString("0.00") + " stunned=" + (stunNormalizedTimer > 0f));
        }

        // Owner, from DoAIInterval. Seen in the test log ([TAIPATHLOST]): now and then the agent's route is wiped in the middle of a walk
        // (its destination becomes where it stands; what does that is not known). The game hands the agent a destination only when it
        // differs from the last one it handed over, so it never came back and the spider stood there for good. So it is set again here.
        private int regained; private Vector3 regainedFor;
        private bool Regain()
        {
            if (!hasGoal || recoiling || agent.hasPath || agent.pathPending) return false;
            Vector3 left = destination - transform.position; left.y = 0f;
            float near = agent.stoppingDistance + 0.6f;
            if (left.sqrMagnitude <= near * near) return false;
            if ((destination - regainedFor).sqrMagnitude > 0.25f) { regainedFor = destination; regained = 0; }
            if (++regained > 5) return false;       // it cannot get there: let the errand end
            agent.SetDestination(destination);
            return true;
        }

        // Every game: the front leg that met something comes up quickly and goes down slowly.
        private void FeelPose(float dt)
        {
            bool l = (feelCode & 1) != 0, r = (feelCode & 2) != 0;
            feelL = Mathf.MoveTowards(feelL, l ? 1f : 0f, (l ? 6f : 2.5f) * dt);
            feelR = Mathf.MoveTowards(feelR, r ? 1f : 0f, (r ? 6f : 2.5f) * dt);
            if (legs != null) { legs.FeelL = feelL; legs.FeelR = feelR; }
        }
    }
}
