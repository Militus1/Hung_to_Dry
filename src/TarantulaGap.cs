// The tarantula and the middle of a gap (Matthew, 13 Dec 2026: "can the spider be made to go for the middle of a gap rather than
// trying to squeak by the very edge of a wall?"). The route (navmesh) keeps only the baked radius (0.35 m) from walls and turns
// right on that line, which is far less than this spider is wide. So it does not walk at the route's next corner: it aims at a point
// a little way along the route, moved sideways to the middle where the room is narrow, and away from a wall on one side otherwise.
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static bool MiddleOfGaps = true;
        internal static float GapClear = 2.2f;    // metres it likes between its middle and a wall (less: it takes the middle)
        internal static float LookAhead = 2f;     // metres along the route it aims at
        internal static bool GapLog;

        private readonly Vector3[] corners = new Vector3[32];
        private int cornerCount;
        private float gapLogAt, aimAt, threadingUntil;   // threading: in a gap too narrow for its spread feelers
        private Vector3 aim;

        private bool AtLink()
        {
            if (agent.isOnOffMeshLink) return true;
            OffMeshLinkData next = agent.nextOffMeshLinkData;
            return next.valid && Mathf.Min((next.startPos - transform.position).sqrMagnitude, (next.endPos - transform.position).sqrMagnitude) < 1f;
        }

        // Where to head just now.
        private Vector3 Aim()
        {
            if (Time.time < aimAt && (aim - transform.position).sqrMagnitude > 0.25f) return aim;
            aimAt = Time.time + 0.1f;
            cornerCount = agent.path.GetCornersNonAlloc(corners);
            if (cornerCount < 2) return aim = agent.steeringTarget;
            Vector3 to = agent.steeringTarget;
            // as far along as it can walk to in a straight line: nearer where the route bends round something
            for (float ahead = LookAhead; ahead > 0.4f; ahead *= 0.5f)
            {
                Vector3 p = Along(ahead);
                if (MiddleOfGaps) p = Vector3.Lerp(p, Roomy(p, Along(ahead + 1f) - Along(Mathf.Max(0f, ahead - 1f))), Mathf.Clamp01((agent.remainingDistance - ahead) / Mathf.Max(LookAhead, 0.1f)));   // close to its goal it walks to the goal itself
                NavMeshHit block;
                if (!NavMesh.Raycast(transform.position, p, out block, agent.areaMask)) { to = p; break; }
            }
            if (MiddleOfGaps)
            {
                // and away from what is beside it now
                Vector3 off = Roomy(transform.position, to - transform.position) - transform.position; off.y = 0f;
                Vector3 moved = to + off * Mathf.Clamp01((agent.remainingDistance - 1f) / Mathf.Max(LookAhead, 0.1f));
                NavMeshHit block;
                if (!NavMesh.Raycast(transform.position, moved, out block, agent.areaMask)) to = moved;
            }
            return aim = to;
        }

        // The point moved sideways (across the way it is going, never back) from the nearest edge of the walkable ground, up to
        // GapClear, and no further than the middle of the room there is that way. Twice, for a corner with a second wall near it.
        private Vector3 Roomy(Vector3 p, Vector3 run)
        {
            NavMeshHit on, edge, h;
            if (!NavMesh.SamplePosition(p, out on, 1.5f, agent.areaMask)) return p;
            run.y = 0f; run.Normalize();
            Vector3 at = on.position;
            for (int i = 0; i < 2; i++)
            {
                if (!NavMesh.FindClosestEdge(at, out edge, agent.areaMask) || edge.distance >= GapClear) break;
                Vector3 away = edge.distance > 0.05f ? at - edge.position : edge.normal;
                away.y = 0f; away.Normalize();
                away -= run * Vector3.Dot(away, run);
                if (away.sqrMagnitude < 0.04f) break;      // the edge is straight ahead or behind: nothing to step away from sideways
                away.Normalize();
                bool blocked = NavMesh.Raycast(at, at + away * (2f * GapClear), out h, agent.areaMask);
                float free = blocked ? h.distance : 2f * GapClear;
                float want = Mathf.Min(GapClear, (edge.distance + free) * 0.5f);
                if (want < FeelSide) threadingUntil = Time.time + 1f;
                if (want - edge.distance < 0.05f) break;
                Vector3 to = at + away * (want - edge.distance);
                at = NavMesh.Raycast(at, to, out h, agent.areaMask) ? h.position : to;
            }
            return at;
        }

        private Vector3 Along(float metres)
        {
            for (int i = 1; i < cornerCount; i++)
            {
                float leg = Vector3.Distance(corners[i - 1], corners[i]);
                if (metres <= leg) return Vector3.Lerp(corners[i - 1], corners[i], metres / Mathf.Max(leg, 0.001f));
                metres -= leg;
            }
            return corners[cornerCount - 1];
        }

        // ---- test read-out ([TAIGAP]): how near the walls it walks ----
        private float Side(Vector3 from, Vector3 dir)
        {
            RaycastHit h;
            return Physics.Raycast(from + Vector3.up * 0.8f, dir, out h, 8f, FeelMask(), QueryTriggerInteraction.Ignore) ? h.distance : 8f;
        }

        private void GapReadOut()
        {
            if (!GapLog || Time.time < gapLogAt || speedNow < 0.1f) return;
            gapLogAt = Time.time + 0.25f;
            NavMeshHit here;
            NavMesh.FindClosestEdge(transform.position, out here, agent.areaMask);
            Plugin.Log.LogInfo("[TAIGAP] at " + transform.position.ToString("F1") + " left " + Side(transform.position, -transform.right).ToString("0.00")
                + " right " + Side(transform.position, transform.right).ToString("0.00") + " meshEdge " + here.distance.ToString("0.00")
                + " aim " + aim.ToString("F1") + " corner " + agent.steeringTarget.ToString("F1") + " middle " + MiddleOfGaps);
        }
    }
}
