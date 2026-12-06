// Ticking off where it has been. Each roaming jumper keeps a list of the roam points (the moon's outdoor AI nodes and the spots by the
// doors, JumpingSpiderEntrances.cs) it has come within VisitAt of. When it picks somewhere to walk or hop it takes one it has not
// been to; when none it has not been to is within a walk (6-30 m), it walks to the nearest one it has not been to, however far;
// when it has been to them all, the list is cleared and it starts again. Host only (the AI runs there); nothing is sent.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        internal static float VisitAt = 5f;             // this near a point (flat, and within 4 m up or down) counts as having been there
        private readonly HashSet<long> visited = new HashSet<long>();
        private int visitRounds;                        // how many times it has been everywhere (for the log and tests)

        private static long PointKey(Vector3 p) { return ((long)Mathf.RoundToInt(p.x * 2f) * 1000003L + Mathf.RoundToInt(p.z * 2f)) * 1009L + Mathf.RoundToInt(p.y); }

        internal bool Visited(Vector3 p) { return visited.Contains(PointKey(p)); }
        internal string VisitInfo { get { return visited.Count + " visited, round " + (visitRounds + 1); } }

        // tick off every point it is standing by; clear the list once it has been to them all
        private void TickVisits(List<Vector3> roam)
        {
            Vector3 at = transform.position;
            foreach (Vector3 p in roam)
                if (Flat(p, at) < VisitAt && Mathf.Abs(p.y - at.y) < 4f && visited.Add(PointKey(p)))
                    Plugin.Dbg("Jumping Spider: has been to " + p.ToString("F1") + " (" + visited.Count + " of " + roam.Count + ").");
            if (roam.Count == 0) return;
            foreach (Vector3 p in roam) if (!visited.Contains(PointKey(p))) return;
            visited.Clear(); visitRounds++;
            Plugin.Dbg("Jumping Spider: has been to all " + roam.Count + " roam points, starts over (round " + (visitRounds + 1) + ").");
        }

        // the walk picker (DoAIInterval): somewhere it has not been. True = a destination is set.
        private bool WalkSomewhereNew(List<Vector3> roam)
        {
            TickVisits(roam);
            Vector3 at = transform.position;
            var near = new List<Vector3>(); var far = new List<Vector3>();
            foreach (Vector3 p in roam)
            {
                if (Visited(p)) continue;
                float d = Vector3.Distance(p, at);
                if (d > 6f && d < 30f) near.Add(p); else if (d >= 30f) far.Add(p);
            }
            // one in walking range, at random
            for (int tries = 0; tries < 20 && near.Count > 0; tries++)
            {
                int i = Random.Range(0, near.Count); Vector3 p = near[i]; near.RemoveAt(i);
                if (SetDestinationToPosition(p, true)) return true;
            }
            // none: the nearest one it has not been to, however far (it walks the whole way)
            far.Sort((a, b) => (a - at).sqrMagnitude.CompareTo((b - at).sqrMagnitude));
            for (int i = 0; i < far.Count && i < 6; i++)
                if (SetDestinationToPosition(far[i], true)) { Plugin.Dbg("Jumping Spider: nothing new near, heads for " + far[i].ToString("F1") + " (" + Vector3.Distance(far[i], at).ToString("0") + " m)."); return true; }
            // none it can reach that it has not been to (the rest are off the navmesh or cut off): that counts as everywhere, it starts
            // over, and this time goes anywhere in range, as before
            if (visited.Count > 0)
            {
                visited.Clear(); visitRounds++;
                Plugin.Dbg("Jumping Spider: no roam point left that it can reach and has not been to, starts over (round " + (visitRounds + 1) + ").");
            }
            for (int tries = 0; tries < 20 && roam.Count > 0; tries++)
            {
                Vector3 p = roam[Random.Range(0, roam.Count)];
                float d = Vector3.Distance(p, at);
                if (d > 6f && d < 30f && SetDestinationToPosition(p, true)) return true;
            }
            return false;
        }
    }
}
