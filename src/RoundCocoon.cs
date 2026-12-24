// A small, rounded cocoon for small prey (loot bugs, fleas): the vanilla cocoon mesh, smoothed at run time and kept as a copy.
// The game's mesh is not readable by code (isReadable false), so it is copied back from the graphics card (Mesh.GetVertexBuffer /
// GetIndexBuffer, GraphicsBuffer.GetData), welded by position, smoothed (Taubin: shrink then un-shrink, so it stays full size),
// and rebuilt as a readable Mesh of our own. Nothing is patched here: other code asks Get() for the mesh and scales the object it puts it on.
// Log tag [ROUNDCOCOON]. Owner-independent (every game builds its own copy the first time it is asked).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpiderCocoon
{
    internal static class RoundCocoon
    {
        private const int Passes = 4;          // smoothing passes
        private const float Shrink = 0.5f;     // Taubin lambda: move towards the neighbours' average
        private const float Grow = -0.53f;     // Taubin mu: move back out a little more, so the size is kept

        private static Mesh smooth;
        private static bool tried;

        // The smoothed copy, or null if the game's mesh could not be read (the caller then uses the vanilla mesh).
        internal static Mesh Get()
        {
            if (tried) return smooth;
            EnemyType bt = BunkerSpiderType.Get();
            if (bt == null || bt.enemyPrefab == null) return null;   // not known yet: ask again later
            tried = true;
            try
            {
                SandSpiderAI sp = bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>();
                Mesh src = sp != null ? sp.playerBodyWebMesh : null;
                if (src == null) { Plugin.Log.LogWarning("[ROUNDCOCOON] the bunker spider has no cocoon mesh; small prey keeps the vanilla look."); return null; }
                smooth = Build(src);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ROUNDCOCOON] could not smooth the cocoon mesh: " + e.Message); smooth = null; }
            return smooth;
        }

        // Scale for an object carrying this mesh so the cocoon is about this long (metres), longest side.
        internal static float ScaleFor(Mesh m, float length)
        {
            Vector3 s = m.bounds.size;
            float longest = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            return longest > 0.001f ? length / longest : 1f;
        }

        private static Mesh Build(Mesh src)
        {
            int vc = src.vertexCount;
            if (src.subMeshCount < 1 || vc < 4) return Fail("no usable vertices or sub-meshes");
            // positions and uv from the graphics card
            VertexAttributeDescriptor[] attrs = src.GetVertexAttributes();
            VertexAttributeDescriptor pos = default(VertexAttributeDescriptor), uv = default(VertexAttributeDescriptor);
            bool hasPos = false, hasUv = false;
            foreach (VertexAttributeDescriptor d in attrs)
            {
                if (d.attribute == VertexAttribute.Position) { pos = d; hasPos = true; }
                else if (d.attribute == VertexAttribute.TexCoord0) { uv = d; hasUv = true; }
            }
            if (!hasPos || pos.format != VertexAttributeFormat.Float32 || pos.dimension != 3) return Fail("positions are not 3 x float32");
            Vector3[] v = new Vector3[vc];
            Vector2[] t = hasUv ? new Vector2[vc] : null;
            byte[][] streams = new byte[src.vertexBufferCount][];
            for (int s = 0; s < streams.Length; s++)
                using (GraphicsBuffer vb = src.GetVertexBuffer(s)) { streams[s] = new byte[vb.count * vb.stride]; vb.GetData(streams[s]); }
            int pStream = src.GetVertexAttributeStream(VertexAttribute.Position), pStride = src.GetVertexBufferStride(pStream), pOff = src.GetVertexAttributeOffset(VertexAttribute.Position);
            for (int i = 0; i < vc; i++)
            {
                int b = i * pStride + pOff;
                v[i] = new Vector3(BitConverter.ToSingle(streams[pStream], b), BitConverter.ToSingle(streams[pStream], b + 4), BitConverter.ToSingle(streams[pStream], b + 8));
            }
            if (hasUv)
            {
                int uStream = src.GetVertexAttributeStream(VertexAttribute.TexCoord0), uStride = src.GetVertexBufferStride(uStream), uOff = src.GetVertexAttributeOffset(VertexAttribute.TexCoord0);
                for (int i = 0; i < vc; i++)
                {
                    int b = i * uStride + uOff;
                    if (uv.format == VertexAttributeFormat.Float32) t[i] = new Vector2(BitConverter.ToSingle(streams[uStream], b), BitConverter.ToSingle(streams[uStream], b + 4));
                    else if (uv.format == VertexAttributeFormat.Float16) t[i] = new Vector2(Half(BitConverter.ToUInt16(streams[uStream], b)), Half(BitConverter.ToUInt16(streams[uStream], b + 2)));
                    else { t = null; break; }   // another uv format: build without uv rather than guess
                }
            }
            // triangles per sub-mesh
            byte[] ib; int ibStride;
            using (GraphicsBuffer g = src.GetIndexBuffer()) { ib = new byte[g.count * g.stride]; g.GetData(ib); ibStride = g.stride; }
            List<int[]> tris = new List<int[]>();
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                SubMeshDescriptor sd = src.GetSubMesh(sm);
                if (sd.topology != MeshTopology.Triangles) return Fail("sub-mesh " + sm + " is not triangles");
                int[] idx = new int[sd.indexCount];
                for (int k = 0; k < idx.Length; k++)
                {
                    int at = (sd.indexStart + k) * ibStride;
                    int val = ibStride == 2 ? BitConverter.ToUInt16(ib, at) : BitConverter.ToInt32(ib, at);
                    idx[k] = val + sd.baseVertex;
                    if (idx[k] < 0 || idx[k] >= vc) return Fail("index out of range");
                }
                tris.Add(idx);
            }
            Bounds before = Bound(v);
            Vector3[] sv = Smooth(v, tris);
            Mesh m = new Mesh { name = "RoundCocoon" };
            if (vc > 65000) m.indexFormat = IndexFormat.UInt32;
            m.vertices = sv;
            if (t != null) m.uv = t;
            m.subMeshCount = tris.Count;
            for (int sm = 0; sm < tris.Count; sm++) m.SetTriangles(tris[sm], sm);
            m.RecalculateNormals();
            if (t != null) m.RecalculateTangents();
            m.RecalculateBounds();
            Plugin.Log.LogInfo("[ROUNDCOCOON] smoothed the cocoon mesh '" + src.name + "': " + vc + " vertices, " + tris.Count + " sub-mesh(es), size " + before.size.ToString("F2") + " -> " + m.bounds.size.ToString("F2") + (t != null ? "" : " (no uv)"));
            return m;
        }

        private static Mesh Fail(string why) { Plugin.Log.LogWarning("[ROUNDCOCOON] the cocoon mesh cannot be copied (" + why + "); small prey keeps the vanilla look."); return null; }

        private static Bounds Bound(Vector3[] v)
        {
            Bounds b = new Bounds(v[0], Vector3.zero);
            for (int i = 1; i < v.Length; i++) b.Encapsulate(v[i]);
            return b;
        }

        // Taubin smoothing on the welded mesh (vertices at the same spot move together, so uv seams do not tear).
        private static Vector3[] Smooth(Vector3[] v, List<int[]> tris)
        {
            Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
            int[] group = new int[v.Length];
            List<Vector3> pts = new List<Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int key = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
                int g;
                if (!weld.TryGetValue(key, out g)) { g = pts.Count; weld[key] = g; pts.Add(v[i]); }
                group[i] = g;
            }
            List<HashSet<int>> adj = new List<HashSet<int>>();
            for (int i = 0; i < pts.Count; i++) adj.Add(new HashSet<int>());
            foreach (int[] idx in tris)
                for (int k = 0; k + 2 < idx.Length; k += 3)
                {
                    int a = group[idx[k]], b = group[idx[k + 1]], c = group[idx[k + 2]];
                    adj[a].Add(b); adj[a].Add(c); adj[b].Add(a); adj[b].Add(c); adj[c].Add(a); adj[c].Add(b);
                }
            Vector3[] cur = pts.ToArray(), next = new Vector3[cur.Length];
            for (int pass = 0; pass < Passes * 2; pass++)
            {
                float f = (pass % 2 == 0) ? Shrink : Grow;
                for (int i = 0; i < cur.Length; i++)
                {
                    HashSet<int> n = adj[i];
                    if (n.Count == 0) { next[i] = cur[i]; continue; }
                    Vector3 avg = Vector3.zero;
                    foreach (int j in n) avg += cur[j];
                    avg /= n.Count;
                    next[i] = cur[i] + f * (avg - cur[i]);
                }
                Vector3[] swap = cur; cur = next; next = swap;
            }
            Vector3[] outV = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) outV[i] = cur[group[i]];
            return outV;
        }

        // IEEE half float to float (netstandard2.1 has no System.Half)
        private static float Half(ushort h)
        {
            int sign = (h >> 15) & 1, exp = (h >> 10) & 0x1F, man = h & 0x3FF;
            float val;
            if (exp == 0) val = man / 16777216f; // sub-normal: man * 2^-24
            else if (exp == 31) val = man == 0 ? float.PositiveInfinity : float.NaN;
            else val = (1f + man / 1024f) * Mathf.Pow(2f, exp - 15);
            return sign == 1 ? -val : val;
        }
    }
}
