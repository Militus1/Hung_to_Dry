// The jumping spider and trees. While roaming it sometimes leaps up on to a trunk, clings there looking about, hops on to other trunks
// and comes down again. The trunk finding is the earlier jumper's (it reads the tree's visible mesh). The host decides.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.ClimbChance 1'
        internal static float ClimbChance = 0.35f;                     // of a hop becoming a climb, with a trunk in reach
        internal static float PerchMin = 8f, PerchMax = 20f;           // seconds on a trunk before the next move
        internal static float TrunkReach = 14f;

        private Vector3 clingN = Vector3.forward, trunkAt; private float perchFor, clingR = 0.6f;

        private static readonly Dictionary<int, Vector3[]> VCache = new Dictionary<int, Vector3[]>();
        private const int TreeMask = 33554432;   // the game's tree layer
        private static readonly float[] TreeHeights = { 4.2f, 3.4f, 2.8f };   // how high above the ground it perches: as high as the trunk reaches, up to the first
        private static Vector3 lastTC; private static float lastTR = 0.85f;   // the trunk (centre, radius) PickTrunk last chose
        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        private static Vector3[] TreeVerts(GameObject tree)
        {
            try
            {
                MeshFilter mf = tree.GetComponentInChildren<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return null;
                Mesh m = mf.sharedMesh;
                int key = m.GetInstanceID();
                Vector3[] arr;
                if (VCache.TryGetValue(key, out arr)) return arr;
                arr = null;
                if (m.name.IndexOf("Combined", StringComparison.OrdinalIgnoreCase) >= 0 && m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Position)
                    && m.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.Position) == UnityEngine.Rendering.VertexAttributeFormat.Float32)
                {
                    int stream = m.GetVertexAttributeStream(UnityEngine.Rendering.VertexAttribute.Position);
                    int off = m.GetVertexAttributeOffset(UnityEngine.Rendering.VertexAttribute.Position);
                    int stride = m.GetVertexBufferStride(stream);
                    using (UnityEngine.GraphicsBuffer gb = m.GetVertexBuffer(stream))
                    {
                        UnityEngine.Rendering.AsyncGPUReadbackRequest req = UnityEngine.Rendering.AsyncGPUReadback.Request(gb);
                        req.WaitForCompletion();
                        if (!req.hasError)
                        {
                            byte[] raw = req.GetData<byte>().ToArray();
                            arr = new Vector3[m.vertexCount];
                            for (int i = 0; i < arr.Length; i++)
                            {
                                int o = i * stride + off;
                                arr[i] = new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8));
                            }
                            Plugin.Dbg("Jumping Spider: read back " + arr.Length + " tree vertices from the GPU.");
                        }
                    }
                }
                VCache[key] = arr;
                return arr;
            }
            catch (Exception e) { Plugin.Dbg("Jumping Spider: tree vertices unavailable: " + e.Message); return null; }
        }

        // Centre and radius of the visible trunk at world height y (false when the mesh is not available or has too few points there).
        private static bool VisibleTrunk(GameObject tree, float y, out Vector3 C, out float R)
        {
            C = tree.transform.position; R = 0f;
            Vector3[] vs = TreeVerts(tree);
            if (vs == null) return false;
            Vector3 b = tree.transform.position;
            List<Vector3> near = new List<Vector3>();
            for (int i = 0; i < vs.Length; i++) { Vector3 v = vs[i]; if (Mathf.Abs(v.y - y) < 1.5f && Flat(v, b) < 3.5f) near.Add(v); }
            if (near.Count < 6) return false;
            near.Sort((u, w) => Flat(u, b).CompareTo(Flat(w, b)));
            int k = Mathf.Clamp(near.Count / 4, 4, near.Count);
            Vector3 cen = Vector3.zero; for (int i = 0; i < k; i++) cen += near[i]; cen /= k;
            // second pass round the first centre: the closest half of the points within 1.2 m of it
            List<Vector3> ring = new List<Vector3>();
            foreach (Vector3 v in near) if (Flat(v, cen) < 1.2f) ring.Add(v);
            if (ring.Count >= 4)
            {
                ring.Sort((u, w) => Flat(u, cen).CompareTo(Flat(w, cen)));
                int k2 = Mathf.Max(4, ring.Count / 2);
                Vector3 c2 = Vector3.zero; for (int i = 0; i < k2; i++) c2 += ring[i]; c2 /= k2;
                float r2 = 0f; for (int i = 0; i < k2; i++) r2 += Flat(ring[i], c2); r2 /= k2;
                cen = c2; R = r2;
            }
            else { float r1 = 0f; for (int i = 0; i < k; i++) r1 += Flat(near[i], cen); R = r1 / k; }
            R = Mathf.Clamp(R, 0.15f, 1.1f);
            C = new Vector3(cen.x, y, cen.z);
            return true;
        }

        // The spot on this tree's trunk, h metres above the ground, on the side facing 'outward': the visible trunk if its mesh can be read,
        // else the collider. tc/tr = the trunk's centre and radius there.
        private static bool TrunkFit(GameObject tree, Vector3 outward, float h, out Vector3 p, out Vector3 n, out Vector3 tc, out float tr)
        {
            p = Vector3.zero; n = outward; tc = tree.transform.position; tr = 0.85f;
            float gy = tree.transform.position.y;
            UnityEngine.AI.NavMeshHit nh;
            if (UnityEngine.AI.NavMesh.SamplePosition(tree.transform.position, out nh, 10f, UnityEngine.AI.NavMesh.AllAreas)) gy = nh.position.y;
            Vector3 C; float R;
            if (VisibleTrunk(tree, gy + h, out C, out R)) { n = outward; p = C + outward * R; tc = C; tr = R; return true; }
            if (TrunkPoint(tree.transform.position, outward, h, out p, out n)) { tc = p - n * 0.85f; tr = 0.85f; return true; }
            return false;
        }

        // A point on a trunk's surface, h metres above the ground, on the side that faces 'outward'.
        private static bool TrunkPoint(Vector3 c, Vector3 outward, float h, out Vector3 p, out Vector3 n)
        {
            p = Vector3.zero; n = outward;
            float gy = c.y;
            UnityEngine.AI.NavMeshHit nh;
            if (UnityEngine.AI.NavMesh.SamplePosition(c, out nh, 10f, UnityEngine.AI.NavMesh.AllAreas)) gy = nh.position.y;
            Vector3 o = new Vector3(c.x, gy + h, c.z) + outward * 3f;
            RaycastHit[] hits = Physics.RaycastAll(o, -outward, 6f, TreeMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;
            RaycastHit hit = hits[0]; float nearest = 1e9f;
            foreach (RaycastHit hh in hits) { float da = Flat(hh.point, c); if (da < nearest) { nearest = da; hit = hh; } } // the trunk is what is nearest the axis; branches stick out
            p = hit.point; n = hit.normal; n.y = 0f;
            n = n.sqrMagnitude < 0.01f ? outward : n.normalized;
            return true;
        }

        // The best trunk within maxD of 'from' (not the one at center0): nearest to the target when there is one, else random.
        private static bool PickTrunk(Vector3 from, float minD, float maxD, Vector3 center0, bool hasTarget, Vector3 target, out Vector3 p, out Vector3 n, out Vector3 c)
        {
            p = Vector3.zero; n = Vector3.forward; c = Vector3.zero;
            GameObject[] trees = TreePerch.Trees();
            float bestScore = 1e9f; bool found = false;
            Vector3 bestTC = Vector3.zero; float bestTR = 0.85f;
            float curToT = hasTarget ? Flat(center0, target) : 0f;
            for (int i = 0; i < trees.Length; i++)
            {
                GameObject tg = trees[i];
                if (tg == null) continue;
                Vector3 cc = tg.transform.position;
                if (Flat(from, cc) > maxD) continue;
                if (Flat(from, cc) < minD || Flat(cc, center0) < 2.5f) continue;
                float score;
                if (hasTarget) { float dT = Flat(cc, target); if (dT > curToT - 2f) continue; score = dT; }
                else score = UnityEngine.Random.value;
                if (score >= bestScore) continue;
                Vector3 outward = from - cc; outward.y = 0f;
                outward = outward.sqrMagnitude < 0.01f ? Vector3.forward : outward.normalized;
                Vector3 pp, nn, ptc; float ptr;
                pp = Vector3.zero; nn = outward; ptc = cc; ptr = 0.85f;
                bool okTrunk = false;
                foreach (float hgt in TreeHeights) { if (TrunkFit(tg, outward, hgt, out pp, out nn, out ptc, out ptr)) { okTrunk = true; break; } }
                if (!okTrunk) continue;
                bestScore = score; found = true; p = pp; n = nn; c = cc; bestTC = ptc; bestTR = ptr;
            }
            if (found) { lastTC = bestTC; lastTR = bestTR; }
            return found;
        }

        // Where the bark that is actually drawn is: the collider (and the radius guessed from the mesh's corners) can stand off it, which
        // left the spider hanging in the air beside the trunk. This casts a line in at the spot against the tree mesh's own triangles.
        private static readonly Dictionary<int, int[]> ICache = new Dictionary<int, int[]>();
        internal static float TrunkGap = 0.02f;                       // how far off the bark its feet are put, metres

        private static int[] TreeTris(Mesh m)
        {
            int[] tris;
            if (ICache.TryGetValue(m.GetInstanceID(), out tris)) return tris;
            tris = null;
            try
            {
                using (UnityEngine.GraphicsBuffer gb = m.GetIndexBuffer())
                {
                    UnityEngine.Rendering.AsyncGPUReadbackRequest req = UnityEngine.Rendering.AsyncGPUReadback.Request(gb);
                    req.WaitForCompletion();
                    if (!req.hasError)
                    {
                        byte[] raw = req.GetData<byte>().ToArray();
                        bool wide = m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32;
                        var list = new List<int>();
                        for (int s = 0; s < m.subMeshCount; s++)
                        {
                            UnityEngine.Rendering.SubMeshDescriptor d = m.GetSubMesh(s);
                            if (d.topology != MeshTopology.Triangles) continue;
                            for (int i = d.indexStart; i < d.indexStart + d.indexCount; i++)
                                list.Add((wide ? BitConverter.ToInt32(raw, i * 4) : BitConverter.ToUInt16(raw, i * 2)) + d.baseVertex);
                        }
                        tris = list.ToArray();
                    }
                }
            }
            catch (Exception e) { Plugin.Dbg("Jumping Spider: tree triangles unavailable: " + e.Message); }
            ICache[m.GetInstanceID()] = tris;
            return tris;
        }

        // p = a spot near the trunk, n = outward. True: 'off' is how far outward of p the drawn surface is (negative = further in).
        private static bool Bark(Vector3 trunk, Vector3 p, Vector3 n, out float off)
        {
            off = 0f;
            GameObject tree = null;
            foreach (GameObject t in TreePerch.Trees()) if (t != null && Flat(t.transform.position, trunk) < 0.2f) { tree = t; break; }
            if (tree == null) return false;
            Vector3[] v = TreeVerts(tree);
            MeshFilter mf = tree.GetComponentInChildren<MeshFilter>();
            if (v == null || mf == null || mf.sharedMesh == null) return false;
            int[] tr = TreeTris(mf.sharedMesh);
            if (tr == null) return false;
            Vector3 from = p + n * 1.5f, dir = -n;
            bool found = false; float best = 1e9f;
            for (int i = 0; i + 2 < tr.Length; i += 3)
            {
                if (tr[i] >= v.Length || tr[i + 1] >= v.Length || tr[i + 2] >= v.Length) continue;
                Vector3 a = v[tr[i]];
                if ((a.x - p.x) * (a.x - p.x) + (a.z - p.z) * (a.z - p.z) > 36f) continue;        // nowhere near this trunk
                Vector3 e1 = v[tr[i + 1]] - a, e2 = v[tr[i + 2]] - a, h = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, h);
                if (det > -1e-7f && det < 1e-7f) continue;
                float f = 1f / det; Vector3 s = from - a;
                float u = f * Vector3.Dot(s, h); if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = f * Vector3.Dot(dir, q); if (w < 0f || u + w > 1f) continue;
                float d = f * Vector3.Dot(e2, q); if (d < 0f || d > 2.9f) continue;
                if (Mathf.Abs(1.5f - d) < Mathf.Abs(best)) { best = 1.5f - d; found = true; }     // the surface nearest the spot (branches stick out further)
            }
            off = found ? best : 0f;
            return found;
        }

        internal static void ForgetTrees() { VCache.Clear(); ICache.Clear(); }

        private static Quaternion OnTrunk(Vector3 n) { return Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, n).normalized, n); }

        // a leap from where it is to a trunk in reach (not the one it is on)
        private bool TryClimb()
        {
            if (!Plugin.JumpingSpiderTrees.Value) return false;
            Vector3 from = transform.position, p, n, c;
            if (!PickTrunk(from, 3f, TrunkReach, mood == Mood.Perch ? trunkAt : new Vector3(1e6f, 0f, 1e6f), false, Vector3.zero, out p, out n, out c)) return false;
            float off; bool bark = Bark(c, p, n, out off);
            Vector3 to = bark ? p + n * (off + TrunkGap) : p + n * 0.08f;
            if (Physics.Linecast(from + (mood == Mood.Perch ? clingN : Vector3.up) * 0.8f, to + n * 0.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            leapFrom = from; leapTo = to; clingN = n; trunkAt = c;
            // how round the drawn trunk is here: how much further in the bark lies a little to the side
            float radius = lastTR, aside;
            if (bark && Bark(c, p + n * off + Vector3.Cross(Vector3.up, n).normalized * 0.22f, n, out aside))
            {
                float drop = Mathf.Max(0.005f, -aside);
                radius = Mathf.Clamp((0.22f * 0.22f + drop * drop) / (2f * drop), 0.22f, 1.2f);
            }
            clingR = radius;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / 9f, 0.5f, 1.2f); leapArc = 0.8f + 0.1f * len;
            hopping = false; watching = null; moveTowardsDestination = false;
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Climb);
            Plugin.Dbg("Jumping Spider: leaps on to a trunk (" + len.ToString("0.0") + " m; " + (bark ? "bark " + off.ToString("0.00") + " m from the first guess" : "bark not found") + ", radius " + radius.ToString("0.00") + ").");
            return true;
        }

        private void Clung()
        {
            transform.SetPositionAndRotation(leapTo, OnTrunk(clingN)); serverPosition = leapTo;
            perchFor = UnityEngine.Random.Range(PerchMin, PerchMax);
            SetMood(Mood.Perch);
        }

        private void PerchUpdate()
        {
            if (stunNormalizedTimer > 0f) { ComeDown("stunned"); return; }
            if (Time.time >= nextSnakeLook) { nextSnakeLook = Time.time + 1f; if (Snaked() != null) { ComeDown("someone has a tulip snake"); return; } }
            if (Time.time - moodAt < perchFor) return;
            if (UnityEngine.Random.value < 0.5f && TryClimb()) return;
            ComeDown("done up there");
        }

        private void ComeDown(string why)
        {
            Vector3 from = transform.position;
            Vector3 to = Ground(from + clingN * 3f + Vector3.down * Mathf.Max(0f, from.y - trunkAt.y), 8f);
            NavMeshHit h; if (NavMesh.SamplePosition(new Vector3(to.x, trunkAt.y, to.z), out h, 10f, NavMesh.AllAreas)) to = h.position;
            leapFrom = from; leapTo = to;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / 9f, 0.5f, 1.1f); leapArc = 0.8f;
            hopping = true; nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: leaps down from the trunk (" + why + ").");
        }

        // every game, from LateUpdate
        private void PerchDraw()
        {
            if (isEnemyDead) return;
            if (mood == Mood.Perch) transform.SetPositionAndRotation(leapTo, OnTrunk(clingN));
            else if (mood == Mood.Climb) transform.rotation = Quaternion.Slerp(transform.rotation, OnTrunk(clingN), Mathf.Clamp01((Time.time - moodAt) / leapDur - 0.4f) * 1.7f);
        }

    }
}
