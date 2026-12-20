// Walking about inside the ship. The stowaway's walks are straight lines in the ship's own space, which is fine in the vanilla room
// but goes through walls and floors once a ship mod adds rooms (Wider Ship Mod's inner walls) or floors (2 Story Ship). This keeps a
// floor grid over the ship's room bounds (rebuilt when asked, at most every few seconds, so moved furniture counts): every grid cell
// keeps every walkable surface under it (each floor of the ship), cells next to each other are joined where it can step between them,
// and floors far apart are joined by a leap where the way down (or up) is clear. A walk that would hit something is planned over the
// grid (A*) and smoothed back to a few straight legs. Nothing here knows about any ship mod: it works from the game's own room bounds
// and colliders, so vanilla, Wider Ship and 2 Story Ship all go through the same code.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class ShipWalk
    {
        // tuning (host)
        internal static float Cell = 0.4f;                    // grid spacing (m)
        internal static float Step = 0.35f;                   // the highest step it walks up or down between two cells
        internal static float Body = 0.25f;                   // radius of the clear space it needs to stand
        internal static float Clear = 0.7f;                   // how much headroom it needs over the floor
        internal static float LeapMin = 1.5f, LeapMax = 6.5f, LeapReach = 3f;   // a leap between floors: drop (or climb) and how far out
        internal static float LeapArc = 0.6f;                 // how high a leap between floors arcs
        internal static int HopCells = 2;                     // a hop up onto a rail or crate: from this many grid cells away at most
        internal static float Keep = 1800f;                   // seconds a built grid is used again at most (it is rebuilt sooner when the ship's layout changes)
        internal static float LayoutEvery = 1f;               // seconds between looks at whether the layout has changed
        internal static string Info = "not built";

        private class Node { public Vector3 p; public int i, j; public bool edge, off, open; public List<int> to = new List<int>(); public List<bool> leap = new List<bool>(); }
        private static readonly List<Node> nodes = new List<Node>();
        private static readonly Dictionary<int, List<int>> cells = new Dictionary<int, List<int>>();
        private static Vector3 lo;                            // the grid's corner (ship's own)
        private static int nx, nz;
        private static float builtAt = -100f, layoutAt = -100f;
        private static Transform builtFor;
        private static string builtLayout = "";

        private static Transform Ship { get { return Stowaway.Ship; } }
        private static int Mask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault; } }

        // ---- the grid ----
        internal static bool Ready()
        {
            StartOfRound s = StartOfRound.Instance; Transform ship = Ship;
            if (s == null || ship == null || s.shipInnerRoomBounds == null) return false;
            if (builtFor == ship && Time.time - builtAt < Keep && nodes.Count > 0)
            {
                if (Time.time - layoutAt < LayoutEvery) return true;
                layoutAt = Time.time;
                if (Layout(s, ship) == builtLayout) return true;
                Plugin.Dbg("Jumping Spider: the ship's layout changed, the floor grid is built again.");
            }
            Build(s, ship);
            layoutAt = Time.time; builtLayout = Layout(s, ship);
            return nodes.Count > 0;
        }

        // What the grid depends on, as text: the room's bounds, the doors, and where the crew's furniture stands (ship's own). The grid
        // took up to a second to build on 2 Story Ship with Wider Ship, so it is kept until one of these changes (or Keep runs out).
        private static string Layout(StartOfRound s, Transform ship)
        {
            Bounds wb = s.shipInnerRoomBounds.bounds;
            var sb = new System.Text.StringBuilder();
            sb.Append(ship.InverseTransformPoint(wb.center).ToString("F1")).Append(wb.size.ToString("F1")).Append(s.hangarDoorsClosed ? "c" : "o");
            int n = 0; Vector3 sum = Vector3.zero, turn = Vector3.zero;
            foreach (PlaceableShipObject o in Object.FindObjectsOfType<PlaceableShipObject>())
            {
                Transform t = o.mainTransform != null ? o.mainTransform : o.transform;
                n++; sum += ship.InverseTransformPoint(t.position); turn += t.eulerAngles;
            }
            sb.Append(' ').Append(n).Append(sum.ToString("F1")).Append(turn.ToString("F0"));
            return sb.ToString();
        }

        private static void Build(StartOfRound s, Transform ship)
        {
            float t0 = Time.realtimeSinceStartup;
            nodes.Clear(); cells.Clear(); builtFor = ship; builtAt = Time.time;
            Bounds wb = s.shipInnerRoomBounds.bounds;
            Vector3 mn = Vector3.one * 1e6f, mx = -Vector3.one * 1e6f;
            for (int k = 0; k < 8; k++)
            {
                Vector3 c = new Vector3((k & 1) == 0 ? wb.min.x : wb.max.x, (k & 2) == 0 ? wb.min.y : wb.max.y, (k & 4) == 0 ? wb.min.z : wb.max.z);
                Vector3 l = ship.InverseTransformPoint(c); mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
            }
            lo = mn; nx = Mathf.Min(200, Mathf.CeilToInt((mx.x - mn.x) / Cell) + 1); nz = Mathf.Min(200, Mathf.CeilToInt((mx.z - mn.z) / Cell) + 1);
            int mask = Mask; Vector3 up = ship.up;
            float depth = mx.y - mn.y + 0.8f;
            int sky = 0; bool backs = Physics.queriesHitBackfaces;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 w = ship.TransformPoint(new Vector3(lo.x + i * Cell, mx.y + 0.3f, lo.z + j * Cell));
                    float left = depth;
                    for (int k = 0; k < 8 && left > 0.05f; k++)
                    {
                        RaycastHit h;
                        if (!Physics.Raycast(w, -up, out h, left, mask, QueryTriggerInteraction.Ignore)) break;
                        left -= h.distance + 0.05f; w = h.point - up * 0.05f;            // on down, past this surface, for the floor below
                        if (Vector3.Dot(h.normal, up) < 0.75f) continue;
                        if (Physics.CheckCapsule(h.point + up * (Body + 0.08f), h.point + up * Clear, Body, mask, QueryTriggerInteraction.Ignore)) continue;
                        Vector3 lp = ship.InverseTransformPoint(h.point);
                        if (lp.y + Clear > mx.y + 0.05f) continue;                         // on top of the room (its roof): not inside the ship
                        Node n = new Node { p = lp, i = i, j = j, open = OnTop(h.point, up, mask, ship, backs) };
                        int key = i * 1000 + j; List<int> list;
                        if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<int>();
                        list.Add(nodes.Count); nodes.Add(n);
                    }
                }
            // Out on the roof: 2 Story Ship's room bounds reach up over its roof. A spot open to the sky above the highest floor that has
            // a ceiling is on the roof (one open to the sky lower down, a balcony, is part of the ship), so it is left out.
            float top = float.NegativeInfinity;
            foreach (KeyValuePair<float, int> f in Heights(false)) top = Mathf.Max(top, f.Key);
            if (!float.IsNegativeInfinity(top))
            {
                var keep = new List<Node>(); foreach (Node n in nodes) if (n.open && n.p.y > top + 1.5f) sky++; else keep.Add(n);
                if (sky > 0)
                {
                    nodes.Clear(); cells.Clear();
                    foreach (Node n in keep) { int key = n.i * 1000 + n.j; List<int> list; if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<int>(); list.Add(nodes.Count); nodes.Add(n); }
                }
            }
            // steps between cells next to each other (each pair once)
            int[,] dirs = { { 1, 0 }, { 0, 1 }, { 1, 1 }, { 1, -1 } };
            int[] same = new int[nodes.Count];
            for (int a = 0; a < nodes.Count; a++)
            {
                Node n = nodes[a];
                for (int d = 0; d < 4; d++)
                {
                    List<int> there; if (!cells.TryGetValue((n.i + dirs[d, 0]) * 1000 + n.j + dirs[d, 1], out there)) continue;
                    foreach (int b in there)
                    {
                        if (Mathf.Abs(nodes[b].p.y - n.p.y) > Step || !Open(n.p, nodes[b].p)) continue;
                        Link(a, b, false); same[a]++; same[b]++;
                    }
                }
            }
            for (int a = 0; a < nodes.Count; a++) nodes[a].edge = same[a] < 8;
            // hops up onto something too high to step on (a railing's top, a crate) from a spot right beside it, where the way is clear:
            // 2 Story Ship's ladder hatch and open middle have railings round them, so the way down is a hop onto the rail, then the leap
            int hops = 0;
            for (int a = 0; a < nodes.Count; a++)
            {
                Node n = nodes[a]; if (!n.edge) continue;
                for (int di = -HopCells; di <= HopCells; di++)
                    for (int dj = -HopCells; dj <= HopCells; dj++)
                    {
                        List<int> there; if (!cells.TryGetValue((n.i + di) * 1000 + n.j + dj, out there)) continue;
                        foreach (int b in there)
                        {
                            float rise = nodes[b].p.y - n.p.y;          // each pair once: from the lower one
                            if (rise <= Step || rise >= LeapMin || !nodes[b].edge || !LeapClear(nodes[b].p, n.p)) continue;
                            Link(a, b, true); hops++;
                        }
                    }
            }
            // leaps between floors: from the edge of a higher floor down to a lower one (and back up), where the way is clear
            int r = Mathf.CeilToInt(LeapReach / Cell), leaps = 0;
            for (int a = 0; a < nodes.Count; a++)
            {
                Node n = nodes[a]; if (!n.edge) continue;
                int best = -1; float bd = 1e9f;
                for (int di = -r; di <= r; di++)
                    for (int dj = -r; dj <= r; dj++)
                    {
                        List<int> there; if (!cells.TryGetValue((n.i + di) * 1000 + n.j + dj, out there)) continue;
                        foreach (int b in there)
                        {
                            float drop = n.p.y - nodes[b].p.y;
                            if (drop < LeapMin || drop > LeapMax) continue;
                            float flat = new Vector2(nodes[b].p.x - n.p.x, nodes[b].p.z - n.p.z).magnitude;
                            if (flat > LeapReach || flat + drop * 0.3f >= bd) continue;
                            if (!LeapClear(n.p, nodes[b].p)) continue;
                            best = b; bd = flat + drop * 0.3f;
                        }
                    }
                if (best >= 0) { Link(a, best, true); leaps++; }
            }
            int cut = CutOff(ship);
            Info = nodes.Count - cut + " floor spots (" + sky + " on the roof, " + cut + " it cannot get to, left out), " + leaps + " leaps, " + hops + " hops, grid " + nx + "x" + nz + ", " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms";
            Plugin.Dbg("Jumping Spider: ship floor grid: " + Info + ".");
        }

        // Open to the sky: nothing of the ship over it, and open air round it (indoors under a skylight every way meets a wall).
        // Back faces count for the look up, as a roof made of a one-sided mesh is only hit from above otherwise.
        private static bool OnTop(Vector3 at, Vector3 up, int mask, Transform ship, bool backs)
        {
            Physics.queriesHitBackfaces = true; RaycastHit over;
            bool roofed = Physics.Raycast(at + up * Clear, up, out over, 40f, mask, QueryTriggerInteraction.Ignore) && over.transform.IsChildOf(ship);
            Physics.queriesHitBackfaces = backs;
            if (roofed) return false;
            int open = 0;
            for (int d = 0; d < 8 && open < 2; d++)
            {
                RaycastHit wall;                                  // (landed, a hill or a tree out there is not a wall of the ship)
                if (!Physics.Raycast(at + up * 1f, Quaternion.AngleAxis(d * 45f, up) * ship.forward, out wall, 25f, mask, QueryTriggerInteraction.Ignore) || !wall.transform.IsChildOf(ship)) open++;
            }
            return open >= 2;
        }

        // Spots it cannot get to from its own spot under the desk (2 Story Ship's room bounds reach up over the roof, so the roof is in
        // the grid; tops of things it cannot hop on to) are left out: no trip goes there, and they do not count as a floor. Says how many.
        private static int CutOff(Transform ship)
        {
            int s = Nearest(Stowaway.Corner());
            if (s < 0) return 0;
            var seen = new bool[nodes.Count]; var todo = new Stack<int>(); seen[s] = true; todo.Push(s);
            while (todo.Count > 0) { int c = todo.Pop(); foreach (int d in nodes[c].to) if (!seen[d]) { seen[d] = true; todo.Push(d); } }
            int cut = 0;
            for (int k = 0; k < nodes.Count; k++) if (!seen[k]) { nodes[k].off = true; cut++; }
            return cut;
        }

        private static void Link(int a, int b, bool leap) { nodes[a].to.Add(b); nodes[a].leap.Add(leap); nodes[b].to.Add(a); nodes[b].leap.Add(leap); }

        // nothing in the way of a walk from a to b (ship's own floor points): low (a step, a crate) and at body height
        private static bool Open(Vector3 a, Vector3 b)
        {
            Transform ship = Ship; Vector3 up = Vector3.up;
            Vector3 wa = ship.TransformPoint(a), wb = ship.TransformPoint(b); up = ship.up;
            int mask = Mask;
            return !Physics.Linecast(wa + up * 0.2f, wb + up * 0.2f, mask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(wa + up * 0.55f, wb + up * 0.55f, mask, QueryTriggerInteraction.Ignore);
        }

        // a leap from the higher floor point out over the edge and down to the lower one: out level, then straight down
        private static bool LeapClear(Vector3 high, Vector3 low)
        {
            Transform ship = Ship; Vector3 up = ship.up; int mask = Mask;
            Vector3 h = ship.TransformPoint(high) + up * 0.5f, over = ship.TransformPoint(new Vector3(low.x, high.y, low.z)) + up * 0.5f, l = ship.TransformPoint(low) + up * 0.5f;
            return !Physics.Linecast(h, over, mask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(over, l, mask, QueryTriggerInteraction.Ignore);
        }

        // the grid spot nearest a ship's own point, on the same floor (-1: none)
        private static int Nearest(Vector3 p)
        {
            int ci = Mathf.RoundToInt((p.x - lo.x) / Cell), cj = Mathf.RoundToInt((p.z - lo.z) / Cell);
            int best = -1; float bd = 1e9f;
            for (int ring = 0; ring <= 5 && best < 0; ring++)
                for (int di = -ring; di <= ring; di++)
                    for (int dj = -ring; dj <= ring; dj++)
                    {
                        if (Mathf.Max(Mathf.Abs(di), Mathf.Abs(dj)) != ring) continue;
                        List<int> there; if (!cells.TryGetValue((ci + di) * 1000 + cj + dj, out there)) continue;
                        foreach (int b in there)
                        {
                            if (nodes[b].off) continue;
                            Vector3 q = nodes[b].p; float dy = Mathf.Abs(q.y - p.y);
                            if (dy > 1.2f) continue;
                            float d = new Vector2(q.x - p.x, q.z - p.z).magnitude + dy * 2f;
                            if (d < bd) { bd = d; best = b; }
                        }
                    }
            return best;
        }

        // ---- the way ----
        // Would a straight walk from a to b (world) go through something, or off the floor it starts on (up or down a floor)?
        internal static bool Blocked(Vector3 a, Vector3 b)
        {
            Transform ship = Ship; if (ship == null) return false;
            Vector3 up = ship.up; int mask = Mask;
            if (Physics.Linecast(a + up * 0.2f, b + up * 0.2f, mask, QueryTriggerInteraction.Ignore)) return true;
            if (Physics.Linecast(a + up * 0.55f, b + up * 0.55f, mask, QueryTriggerInteraction.Ignore)) return true;
            float len = Vector3.Distance(a, b);
            for (float t = 0.5f; t < len; t += 0.5f)
            {
                Vector3 p = Vector3.Lerp(a, b, t / len); RaycastHit h;
                if (!Physics.Raycast(p + up * 0.6f, -up, out h, 1.2f, mask, QueryTriggerInteraction.Ignore)) return true;      // nothing to walk on
                if (Mathf.Abs(Vector3.Dot(h.point - p, up)) > 0.25f) return true;                                          // a floor at another height
            }
            return false;
        }

        // A way from a to b (world), round what is in between: the points (a first, b last) and each leg's arc (0 = a walk,
        // more = a leap between floors). False if the grid has no way (or there is no ship).
        internal static bool Way(Vector3 a, Vector3 b, out List<Vector3> way, out List<float> legArcs)
        {
            way = null; legArcs = null;
            if (!Ready()) return false;
            Transform ship = Ship;
            Vector3 la = ship.InverseTransformPoint(a), lb = ship.InverseTransformPoint(b);
            int s = Nearest(la), g = Nearest(lb);
            if (s < 0 || g < 0) { Plugin.Dbg("Jumping Spider: no ship floor spot near " + (s < 0 ? "the start" : "the end") + " of a walk."); return false; }
            List<int> path = Search(s, g); List<bool> leapTo = new List<bool>();
            if (path == null) { Plugin.Dbg("Jumping Spider: no way across the ship from " + la.ToString("F1") + " to " + lb.ToString("F1") + "."); return false; }
            for (int k = 1; k < path.Count; k++) leapTo.Add(nodes[path[k - 1]].leap[nodes[path[k - 1]].to.IndexOf(path[k])]);
            // smoothed: from each kept point, straight on to the furthest point it can walk to in one line
            List<Vector3> pts = new List<Vector3> { la }; List<float> arcs = new List<float>();
            List<Vector3> all = new List<Vector3> { la }; foreach (int n in path) all.Add(nodes[n].p); all.Add(lb);
            List<bool> leapAll = new List<bool> { false }; leapAll.AddRange(leapTo); leapAll.Add(false);   // leg k: all[k] -> all[k+1]
            int at = 0;
            while (at < all.Count - 1)
            {
                if (leapAll[at]) { pts.Add(all[at + 1]); arcs.Add(LeapArc); at++; continue; }
                int far = at + 1;
                for (int k = at + 2; k < all.Count; k++)
                {
                    if (leapAll[k - 1]) break;
                    if (Blocked(ship.TransformPoint(all[at]), ship.TransformPoint(all[k]))) break;
                    far = k;
                }
                pts.Add(all[far]); arcs.Add(0f); at = far;
            }
            way = new List<Vector3>(); foreach (Vector3 p in pts) way.Add(ship.TransformPoint(p));
            way[0] = a; way[way.Count - 1] = b;
            legArcs = arcs;
            return true;
        }

        // A* over the grid (walks cost their length, leaps a bit more)
        private static List<int> Search(int s, int g)
        {
            if (s == g) return new List<int> { s };
            int n = nodes.Count;
            float[] cost = new float[n]; int[] from = new int[n]; bool[] done = new bool[n];
            for (int k = 0; k < n; k++) { cost[k] = float.MaxValue; from[k] = -1; }
            var open = new Heap(); cost[s] = 0f; open.Push(s, Vector3.Distance(nodes[s].p, nodes[g].p));
            int seen = 0;
            while (open.Count > 0)
            {
                int c = open.Pop(); if (done[c]) continue; done[c] = true;
                if (c == g) break;
                if (++seen > 20000) return null;
                Node nc = nodes[c];
                for (int k = 0; k < nc.to.Count; k++)
                {
                    int d = nc.to[k]; if (done[d]) continue;
                    float step = Vector3.Distance(nc.p, nodes[d].p); if (nc.leap[k]) step = step * 1.5f + 1f;
                    float nd = cost[c] + step;
                    if (nd < cost[d]) { cost[d] = nd; from[d] = c; open.Push(d, nd + Vector3.Distance(nodes[d].p, nodes[g].p)); }
                }
            }
            if (from[g] < 0) return null;
            var path = new List<int>(); for (int c = g; c >= 0; c = from[c]) path.Add(c);
            path.Reverse();
            return path;
        }

        private class Heap
        {
            private readonly List<int> id = new List<int>(); private readonly List<float> key = new List<float>();
            internal int Count { get { return id.Count; } }
            internal void Push(int v, float k)
            {
                id.Add(v); key.Add(k); int i = id.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (key[p] <= key[i]) break; Swap(i, p); i = p; }
            }
            internal int Pop()
            {
                int top = id[0]; int last = id.Count - 1;
                Swap(0, last); id.RemoveAt(last); key.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < id.Count && key[l] < key[m]) m = l;
                    if (r < id.Count && key[r] < key[m]) m = r;
                    if (m == i) break; Swap(i, m); i = m;
                }
                return top;
            }
            private void Swap(int a, int b) { int t = id[a]; id[a] = id[b]; id[b] = t; float f = key[a]; key[a] = key[b]; key[b] = f; }
        }

        // Is the ship bigger than the game's own (a ship mod has added rooms or floors)? The vanilla ship has about 470 floor spots on
        // one floor; Wider Ship Mod about 1200. The trips round the ship and the perches from elsewhere on the floor only happen then,
        // so the vanilla ship behaves as before.
        internal static int BigSpots = 600;
        internal static bool Bigger { get { return Ready() && (Spots > BigSpots || Floors().Count > 1); } }
        private static int Spots { get { int n = 0; foreach (Node k in nodes) if (!k.off) n++; return n; } }

        // The ship's floors: the heights (ship's own y) where there are at least 'min' walkable grid spots, lowest first, each with how
        // many spots it has. Spots within half a metre of each other count as one floor. Empty if there is no grid.
        internal static int FloorMin = 60;                    // a floor needs at least this many spots: the vanilla ship landed has ~21 on top of things by the desk
        internal static List<KeyValuePair<float, int>> Floors(int min = -1)
        {
            if (min < 0) min = FloorMin;
            var r = new List<KeyValuePair<float, int>>();
            if (!Ready()) return r;
            return Heights(true, min);
        }

        // the heights with at least 'min' spots (all spots, or only those with a ceiling)
        private static List<KeyValuePair<float, int>> Heights(bool all, int min = -1)
        {
            if (min < 0) min = FloorMin;
            var r = new List<KeyValuePair<float, int>>();
            var ys = new List<float>(); foreach (Node n in nodes) if (!n.off && (all || !n.open)) ys.Add(n.p.y);
            ys.Sort();
            int k = 0;
            while (k < ys.Count)
            {
                int start = k; float sum = 0f;
                while (k < ys.Count && ys[k] - ys[start] < 0.5f) { sum += ys[k]; k++; }
                if (k - start >= min) r.Add(new KeyValuePair<float, int>(sum / (k - start), k - start));
            }
            return r;
        }

        // ---- spots for the side rooms ----
        // Can it get from a to the grid spot nearest b (both world)?
        internal static bool Reaches(Vector3 a, Vector3 b)
        {
            if (!Ready()) return false;
            int s = Nearest(Ship.InverseTransformPoint(a)), g = Nearest(Ship.InverseTransformPoint(b));
            return s >= 0 && g >= 0 && Search(s, g) != null;
        }

        // every floor spot (world) it can get to, and whether this one is still one of them (JumpingSpiderHammock.cs)
        internal static IEnumerable<Vector3> FloorSpots()
        {
            if (!Ready()) yield break;
            foreach (Node n in nodes) if (!n.off) yield return Ship.TransformPoint(n.p);
        }

        internal static bool Stands(Vector3 at)
        {
            if (!Ready()) return false;
            Vector3 p = Ship.InverseTransformPoint(at);
            return nodes.Exists(n => !n.off && (n.p - p).sqrMagnitude < 0.12f);
        }

        // a random floor spot (world) that it can walk to from 'from'; out of sight of the middle of the ship if 'tucked' (a side room,
        // another floor), with a wall close by if 'byWall'. Zero if none found.
        internal static Vector3 Spot(Vector3 from, bool tucked, bool byWall, float minAway)
        {
            if (!Ready()) return Vector3.zero;
            Transform ship = Ship; Vector3 up = ship.up; int mask = Mask;
            Vector3 mid = StartOfRound.Instance.middleOfShipNode.position;
            int s = Nearest(ship.InverseTransformPoint(from)); if (s < 0) return Vector3.zero;
            for (int tries = 0; tries < 60; tries++)
            {
                int pick = Random.Range(0, nodes.Count); Node n = nodes[pick];
                if (n.off) continue;
                Vector3 w = ship.TransformPoint(n.p);
                if (Vector3.Distance(w, from) < minAway) continue;
                if (tucked && !Physics.Linecast(mid, w + up * 0.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (byWall && !NearWall(w, up, mask)) continue;
                if (Search(s, pick) == null) continue;
                return w;
            }
            return Vector3.zero;
        }

        private static bool NearWall(Vector3 w, Vector3 up, int mask)
        {
            Transform ship = Ship;
            foreach (Vector3 d in new[] { ship.forward, -ship.forward, ship.right, -ship.right })
                if (Physics.Raycast(w + up * 0.4f, d, 0.75f, mask, QueryTriggerInteraction.Ignore)) return true;
            return false;
        }

        // A floor spot (world) on its side of a see-through wall (Wider Ship Mod's beam walls, found by name: any active child
        // called "Beams" under an object called wall_left or wall_right), right up against it, facing this player on the other side.
        // Zero if there is none it can walk to.
        internal static Vector3 PeekSpot(Vector3 from, Transform who)
        {
            Vector3 none = Vector3.zero;
            if (who == null || !Ready()) return none;
            Transform ship = Ship; Vector3 up = ship.up; int mask = Mask;
            Vector3 eye = who.position + up * 1.2f;
            int s = Nearest(ship.InverseTransformPoint(from)); if (s < 0) return none;
            int best = -1; float bd = 1e9f;
            for (int k = 0; k < nodes.Count; k++)
            {
                if (nodes[k].off) continue;
                Vector3 w = ship.TransformPoint(nodes[k].p);
                float far = Vector3.Distance(w, eye); if (far > 7f || far >= bd) continue;
                RaycastHit h;
                if (!Physics.Linecast(w + up * 0.5f, eye, out h, mask, QueryTriggerInteraction.Ignore)) continue;   // in plain sight: no wall
                if (h.distance > 0.9f || !SeeThrough(h.collider)) continue;                                         // not right up against a beam wall
                best = k; bd = far;
            }
            if (best < 0 || Search(s, best) == null) return none;
            return ship.TransformPoint(nodes[best].p);
        }

        private static bool SeeThrough(Collider c)
        {
            for (Transform t = c.transform; t != null; t = t.parent)
                if (t.name == "wall_left" || t.name == "wall_right") { Transform b = t.Find("Beams"); return b != null && b.gameObject.activeInHierarchy; }
            return false;
        }
    }
}
