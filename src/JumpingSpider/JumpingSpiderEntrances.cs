// Spots by the doors. A roaming jumper walks and hops only between the moon's outdoor AI nodes, and on some moons none of them is
// anywhere near the main entrance or a fire exit (Experimentation: the nearest is 46 m from the main door, and its roaming picks
// nodes 6-30 m away), so it never went up there even though it can walk it. Once per landing this lays a trail of extra roam spots
// along the walking path from the nearest node to each outside door, one every TrailEvery metres, ending a little way out from the
// door. They go in with the AI nodes wherever it picks somewhere to wander or hop to. Host only (that is where the AI runs).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class EntranceSpots
    {
        // tuning, live with the kit on the host: 'set SpiderCocoon.EntranceSpots.TrailEvery 12'
        internal static float TrailEvery = 12f;     // metres between spots along the way to a door
        internal static float DoorGap = 3f;         // the last spot is this far (along the path) from the door, so it does not sit in the doorway
        internal static float NodeCovers = 9f;      // a spot this near an AI node adds nothing
        internal static float SearchNodes = 120f;   // a door with no node within this (by straight line) gets no trail

        private static readonly List<Vector3> spots = new List<Vector3>();
        private static int key = int.MinValue;
        internal static string Info = "not laid";

        // the extra spots for this landing (empty in orbit, or with no door outside)
        internal static List<Vector3> Spots()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !s.shipHasLanded || RoundManager.Instance == null) return spots;
            int k = s.randomMapSeed * 31 + s.currentLevelID;
            if (k != key) { key = k; Lay(); }
            return spots;
        }

        internal static void Relay() { key = int.MinValue; }

        private static void Lay()
        {
            spots.Clear();
            GameObject[] nodes = RoundManager.Instance.outsideAINodes;
            if (nodes == null || nodes.Length == 0) { Info = "no outdoor AI nodes"; return; }
            var lines = new List<string>();
            NavMeshPath path = new NavMeshPath();
            foreach (EntranceTeleport e in Object.FindObjectsOfType<EntranceTeleport>())
            {
                if (e == null || !e.isEntranceToBuilding) continue;            // the outside side of a door only
                string name = e.entranceId == 0 ? "main entrance" : "fire exit " + e.entranceId;
                Vector3 at = e.entrancePoint != null ? e.entrancePoint.position : e.transform.position;
                // the ground the door opens on to. Searched outward a little at a time: a wide search straight away can come back
                // with ground that is not the nearest (Experimentation's main door, on a platform about 2.7 m above the terrain:
                // with some mod lists a 3 m search answered with the walled-off terrain under the platform, y 0.3, not the
                // platform floor it stands on, y 3.0, and no node could walk there).
                var grounds = new List<Vector3>();
                foreach (float r in new[] { 0.5f, 1f, 2f, 3f })
                {
                    NavMeshHit h;
                    if (NavMesh.SamplePosition(at, out h, r, NavMesh.AllAreas) && !grounds.Exists(g => Vector3.Distance(g, h.position) < 0.3f)) grounds.Add(h.position);
                }
                if (grounds.Count == 0) { lines.Add(name + ": no ground by it"); continue; }
                // the nearest node it can walk to the door from (from the first of those grounds that any node walks to)
                Vector3[] way = null; float near = 0f; Vector3 door = grounds[0];
                foreach (Vector3 g in grounds)
                {
                    var order = new List<GameObject>();
                    foreach (GameObject n in nodes) if (n != null && Vector3.Distance(n.transform.position, g) <= SearchNodes) order.Add(n);
                    order.Sort((a, b) => (a.transform.position - g).sqrMagnitude.CompareTo((b.transform.position - g).sqrMagnitude));
                    for (int i = 0; i < order.Count && i < 6 && way == null; i++)
                    {
                        NavMeshHit nh;
                        if (!NavMesh.SamplePosition(order[i].transform.position, out nh, 2.5f, NavMesh.AllAreas)) continue;
                        if (NavMesh.CalculatePath(g, nh.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { way = path.corners; near = Vector3.Distance(nh.position, g); door = g; }
                    }
                    if (way != null) break;
                }
                if (way == null) { lines.Add(name + ": no node walks to it (ground " + door.ToString("F1") + ")"); continue; }
                // along the path from the door: the first spot DoorGap out, then one every TrailEvery, until the nodes take over
                int added = 0; float walked = 0f, next = DoorGap;
                for (int i = 1; i < way.Length; i++)
                {
                    Vector3 a = way[i - 1], b = way[i]; float len = Vector3.Distance(a, b);
                    while (len > 0.01f && walked + len >= next)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (next - walked) / len);
                        next += TrailEvery;
                        if (NearNode(p, nodes)) { i = way.Length; break; }     // the AI nodes reach this far: the trail is done
                        NavMeshHit ph; if (!NavMesh.SamplePosition(p, out ph, 1f, NavMesh.AllAreas)) continue;
                        if (spots.Exists(q => Vector3.Distance(q, ph.position) < TrailEvery * 0.4f)) continue;   // another door's trail runs here too
                        spots.Add(ph.position); added++;
                    }
                    walked += len;
                }
                lines.Add(name + ": " + added + " spots (nearest node " + near.ToString("0") + " m, path " + walked.ToString("0") + " m)");
            }
            Info = spots.Count + " spots by the doors: " + (lines.Count > 0 ? string.Join("; ", lines.ToArray()) : "no outside doors");
            Plugin.Dbg("Jumping Spider: " + Info + ".");
        }

        private static bool NearNode(Vector3 p, GameObject[] nodes)
        {
            foreach (GameObject n in nodes) if (n != null && Vector3.Distance(n.transform.position, p) < NodeCovers) return true;
            return false;
        }

        // the AI nodes' positions and the spots, for code that picks somewhere to go
        internal static List<Vector3> RoamPoints(GameObject[] nodes)
        {
            var l = new List<Vector3>();
            if (nodes != null) foreach (GameObject n in nodes) if (n != null) l.Add(n.transform.position);
            l.AddRange(Spots());
            return l;
        }
    }
}
