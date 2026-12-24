// Vain shrouds (Matthew, 23 Dec): the medic never carries a player through them. Once grown, the game draws them as instances and keeps
// where each one stands in MoldSpreadManager.grassInstancer.batchedPositions, cut ones taken out (generatedMold is emptied again after
// growing, and moldContainer only holds colliders for the thick patches). They do not cut the nav mesh, so his way is checked against them here. His way crosses some: round
// them by as many corners as it takes (ShroudSearch). No clean way: he stays and guards. Nor does he leap or set a patient down among them.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class Shrouds
    {
        internal static float Radius = 1.5f;        // m: a shroud counts this far round its middle
        private const float Cell = 4f;
        private static readonly Dictionary<long, List<Vector3>> grid = new Dictionary<long, List<Vector3>>();
        private static MoldSpreadManager mold;
        private static float nextRead;
        private static int searched;                // the round (map seed) the game was last searched for its shrouds in
        private static int counted;                 // how many there were at the last read, for the log

        private static long Key(int x, int z) { return ((long)x << 32) ^ (uint)z; }

        private static void Read()
        {
            if (Time.time < nextRead && Time.time > nextRead - 10f) return;
            nextRead = Time.time + 3f;                  // (they are grown at landing, and cut or sprayed away now and then)
            grid.Clear();
            // a scene search is dear: once a round is enough, found or not
            int round = StartOfRound.Instance.randomMapSeed;
            if (mold == null && searched != round) { searched = round; mold = Object.FindObjectOfType<MoldSpreadManager>(); }
            List<Vector3> stand = mold != null && mold.grassInstancer != null ? mold.grassInstancer.batchedPositions : null;
            int n = stand != null ? stand.Count : 0;                                  // (null once the game has cleared them all)
            if (n != counted) { counted = n; Plugin.Dbg("[HTD-SHROUD] " + n + " vain shrouds standing."); }
            if (stand == null) return;
            foreach (Vector3 at in stand)
            {
                long k = Key(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));
                List<Vector3> list;
                if (!grid.TryGetValue(k, out list)) grid[k] = list = new List<Vector3>();
                list.Add(at);
            }
        }

        internal static bool Any { get { Read(); return grid.Count > 0; } }

        internal static bool Near(Vector3 p, float extra = 0f)
        {
            Read();
            if (grid.Count == 0) return false;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int z = cz - 1; z <= cz + 1; z++)
                {
                    List<Vector3> list;
                    if (!grid.TryGetValue(Key(x, z), out list)) continue;
                    foreach (Vector3 s in list)
                    {
                        float dx = s.x - p.x, dz = s.z - p.z;
                        float r = Radius + extra;
                        if (dx * dx + dz * dz < r * r && Mathf.Abs(s.y - p.y) < 3f) return true;
                    }
                }
            return false;
        }
    }

    // A way round them: a search over 2 m squares of the ground (A*), a little each frame, so a wide patch or a goal at its far edge
    // is got round by as many corners as it takes. Squares are tied by NavMesh.Raycast (nothing in the way on the nav mesh) and by
    // having no shroud on the line between them; the squares found are then pulled tight into a few corners.
    internal sealed class ShroudSearch
    {
        private const float Cell = 2f, Margin = 30f;           // m: square size; how far outside the box round start and goal it looks
        private const int PerFrame = 16, Most = 2500;           // squares opened up each frame, and in all
        private const float LongestLook = 3f;                   // s: and no longer than this, however slow the frames
        private const int PullPerFrame = 24;                    // straight-line checks a frame while the corners are pulled tight
        private readonly float began = Time.time;
        private readonly Vector3 end;                           // Goal, on the nav mesh
        private List<Vector3> found; private int from, to;      // the squares' way, while it is pulled tight
        private readonly List<Vector3> pulled = new List<Vector3>();
        private const float Spare = 0.3f;                       // m: kept further off than the check on the way asks, so a corner does not graze
        private sealed class Node { public int X, Z; public Vector3 At; public float G, F; public Node From; public bool Done; }
        private readonly Dictionary<long, Node> nodes = new Dictionary<long, Node>();     // (null: no ground there)
        private readonly List<Node> open = new List<Node>();
        internal readonly Vector3 Start, Goal;
        private readonly float minX, maxX, minZ, maxZ;
        internal List<Vector3> Way;                            // the corners and the goal last; null = none found
        internal int Opened;

        private static long Key(int x, int z) { return ((long)x << 32) ^ (uint)z; }
        private static float Flat(Vector3 a, Vector3 b) { a.y = b.y; return Vector3.Distance(a, b); }

        internal ShroudSearch(Vector3 start, Vector3 goal)
        {
            Start = start; Goal = goal;
            NavMeshHit on;
            end = NavMesh.SamplePosition(goal, out on, 2f, NavMesh.AllAreas) ? on.position : goal;     // (a Raycast to a point off the mesh never gets there)
            minX = Mathf.Min(start.x, goal.x) - Margin; maxX = Mathf.Max(start.x, goal.x) + Margin;
            minZ = Mathf.Min(start.z, goal.z) - Margin; maxZ = Mathf.Max(start.z, goal.z) + Margin;
            Node n = new Node { X = Mathf.RoundToInt(start.x / Cell), Z = Mathf.RoundToInt(start.z / Cell), At = start, F = Flat(start, goal) };
            nodes[Key(n.X, n.Z)] = n; open.Add(n);
        }

        // a clear straight walk: nothing on the nav mesh in the way and no shroud along it (2 m at the two ends of the journey is let be)
        private bool Straight(Vector3 a, Vector3 b)
        {
            NavMeshHit h;
            if (NavMesh.Raycast(a, b, out h, NavMesh.AllAreas)) return false;
            float len = Vector3.Distance(a, b);
            for (float t = 0f; t <= len; t += 0.5f)
            {
                Vector3 p = Vector3.Lerp(a, b, len > 0.001f ? t / len : 1f);
                if (Flat(p, Start) >= 2f && Flat(p, end) >= 2f && Shrouds.Near(p, Spare)) return false;
            }
            return true;
        }

        // true = finished, one way or the other
        internal bool Step()
        {
            if (found != null) return Pull();
            if (Time.time - began > LongestLook) return true;
            for (int k = 0; k < PerFrame; k++)
            {
                if (open.Count == 0 || Opened >= Most) return true;
                int best = 0;
                for (int i = 1; i < open.Count; i++) if (open[i].F < open[best].F) best = i;
                Node c = open[best];
                open[best] = open[open.Count - 1]; open.RemoveAt(open.Count - 1);
                if (c.Done) continue;
                c.Done = true; Opened++;
                if (Flat(c.At, end) < 3f && Straight(c.At, end))
                {
                    found = new List<Vector3>();
                    for (Node p = c; p != null; p = p.From) found.Add(p.At);
                    found.Reverse(); found.Add(end);
                    from = 0; to = 1;
                    return false;
                }
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        Node n = At(c.X + dx, c.Z + dz, c.At.y);
                        if (n == null || n.Done) continue;
                        float g = c.G + Vector3.Distance(c.At, n.At);
                        if (n.From != null && g >= n.G) continue;
                        if (Mathf.Abs(n.At.y - c.At.y) > 2f || !Straight(c.At, n.At)) continue;
                        n.From = c; n.G = g; n.F = g + Flat(n.At, end);
                        open.Add(n);
                    }
            }
            return false;
        }

        private Node At(int x, int z, float y)
        {
            Node n;
            if (nodes.TryGetValue(Key(x, z), out n)) return n;
            Vector3 p = new Vector3(x * Cell, y, z * Cell);
            NavMeshHit h;
            if (p.x >= minX && p.x <= maxX && p.z >= minZ && p.z <= maxZ && NavMesh.SamplePosition(p, out h, 1.5f, NavMesh.AllAreas) && Flat(h.position, p) < 1f)
                n = new Node { X = x, Z = z, At = h.position };
            nodes[Key(x, z)] = n;
            return n;
        }

        // the squares' way into a few corners, a few checks a frame (a long way costs a lot of them). True = all done.
        private bool Pull()
        {
            for (int k = 0; k < PullPerFrame && from < found.Count - 1; k++)
            {
                if (to + 1 < found.Count && Straight(found[from], found[to + 1])) { to++; continue; }
                pulled.Add(found[to]); from = to; to = from + 1;
            }
            if (from < found.Count - 1) return false;
            Way = pulled;
            return true;
        }
    }

    public partial class JumpingSpiderAI
    {
        private float nextShroudLook; private int shroudWay; private Vector3 shroudVia, shroudGoal;
        private float shroudPickSince = -99f; private int shroudPicks;     // searches for a way round lately
        private const int ShroudPickMost = 3;
        private ShroudSearch shroudSearch; private List<Vector3> shroudRoute; private int shroudAt; private Vector3 shroudRouteGoal;
        private int shroudRound;

        // nothing of one carry, or one moon, is kept for the next
        private void ShroudForget() { shroudSearch = null; shroudRoute = null; shroudWay = 0; nextShroudLook = 0f; shroudPicks = 0; shroudPickSince = -99f; }

        // host, carrying outside: 0 = the way to 'goal' is clean, 1 = go by 'via' first, 2 = no clean way, 3 = still looking, wait
        private int ShroudWay(Vector3 goal, out Vector3 via)
        {
            if (shroudRound != StartOfRound.Instance.randomMapSeed) { shroudRound = StartOfRound.Instance.randomMapSeed; ShroudForget(); }
            via = shroudVia;
            if (!Shrouds.Any || agent == null || !agent.enabled || !agent.isOnNavMesh) { shroudSearch = null; return 0; }
            Vector3 me = transform.position;
            if (shroudSearch != null)
            {
                if (Flat(goal, shroudSearch.Goal) >= 2f || Flat(me, shroudSearch.Start) > 4f) { shroudSearch = null; nextShroudLook = 0f; }
                else
                {
                    if (!shroudSearch.Step()) return 3;
                    ShroudSearch done = shroudSearch; shroudSearch = null;
                    shroudGoal = goal; shroudRoute = done.Way; shroudRouteGoal = done.Goal; shroudAt = 0;
                    if (shroudRoute == null)
                    {
                        shroudWay = 2; nextShroudLook = Time.time + 5f;
                        Plugin.Log.LogInfo("[HTD-SHROUD] no way clear of vain shrouds from " + me.ToString("F1") + " (" + done.Opened + " squares looked at).");
                    }
                    else
                    {
                        shroudWay = 1; shroudVia = shroudRoute[0]; nextShroudLook = 0f;     // (the real walk to it is checked at once)
                        medicBest = float.MaxValue; medicBestAt = Time.time;
                        string by = "";
                        foreach (Vector3 c in shroudRoute) by += " > " + c.ToString("F1");
                        Plugin.Log.LogInfo("[HTD-SHROUD] round the vain shrouds" + by + " (" + done.Opened + " squares looked at).");
                    }
                    via = shroudVia;
                    return shroudWay;
                }
            }
            if (shroudWay == 1 && shroudRoute != null && shroudAt < shroudRoute.Count - 1 && Flat(me, shroudRoute[shroudAt]) < 0.8f)
            {
                shroudAt++; nextShroudLook = 0f;
                medicBest = float.MaxValue; medicBestAt = Time.time;          // the next leg: progress counts afresh
            }
            if (Time.time < nextShroudLook && Flat(goal, shroudGoal) < 2f) return shroudWay;
            nextShroudLook = Time.time + 1f; shroudGoal = goal;
            NavMeshPath path = new NavMeshPath();
            Vector3 dirty; float len;
            int was = shroudWay;
            if (CleanLeg(me, goal, me, goal, path, out len, out dirty)) { shroudWay = 0; shroudRoute = null; }
            // the route he is on is kept while its next leg stays clean, so he does not dither between sides
            else if (shroudRoute != null && Flat(goal, shroudRouteGoal) < 2f && CleanLeg(me, shroudRoute[shroudAt], me, goal, path, out len, out dirty)) { shroudWay = 1; shroudVia = shroudRoute[shroudAt]; }
            // search after search and still not through: no more of them (a walker then goes the short way, a crawler is guarded)
            else if (shroudPicks >= ShroudPickMost && Time.time - shroudPickSince < 60f) shroudWay = 2;
            else
            {
                if (Time.time - shroudPickSince >= 60f) { shroudPickSince = Time.time; shroudPicks = 0; }
                shroudPicks++;
                shroudRoute = null; shroudSearch = new ShroudSearch(me, goal);
                shroudWay = 3;
            }
            if (shroudWay != was && (shroudWay == 0 || shroudWay == 2))
            {
                medicBest = float.MaxValue; medicBestAt = Time.time;
                Plugin.Log.LogInfo("[HTD-SHROUD] " + (shroudWay == 0 ? "the way is clear of vain shrouds." : "no way clear of vain shrouds from " + me.ToString("F1") + "."));
            }
            via = shroudVia;
            return shroudWay;
        }

        // is the walk from 'from' to 'to' clean? Right where he stands and at the journey's end cannot be helped, so 2 m of each is let be
        private bool CleanLeg(Vector3 from, Vector3 to, Vector3 start, Vector3 end, NavMeshPath path, out float len, out Vector3 dirty)
        {
            len = 0f; dirty = to;
            NavMeshHit a, b;
            if (!NavMesh.SamplePosition(from, out a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out b, 2f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            Vector3[] c = path.corners;
            for (int i = 1; i < c.Length; i++)
            {
                float seg = Vector3.Distance(c[i - 1], c[i]);
                len += seg;
                for (float t = 0f; t <= seg; t += 0.5f)
                {
                    Vector3 p = Vector3.Lerp(c[i - 1], c[i], seg > 0.001f ? t / seg : 1f);
                    if (Flat(p, start) < 2f || Flat(p, end) < 2f) continue;
                    if (Shrouds.Near(p)) { dirty = p; return false; }
                }
            }
            return true;
        }
    }
}
