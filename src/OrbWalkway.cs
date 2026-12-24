// Orb weaver: does a web hang high enough over where players stand? (Trello "Orb weaver sits too close to the catwalk")
// The room height was counted from the floor under one spot, so a catwalk near the ceiling beside it did not count.
// Walkable places are taken from the navmesh (floors, catwalks and stairs alike), read once per landing.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class OrbWalkway
    {
        private const float Step = 1f;   // metres between the points tried on each navmesh triangle

        private const float Beside = 6f;   // metres past the edge of the sheet a walkway still counts as beside it

        // Points on the walkable places of one room, gathered once per room (the whole navmesh is scanned).
        internal static List<Vector3> Points(NavMeshTriangulation mesh, Bounds room)
        {
            List<Vector3> points = new List<Vector3>();
            Vector3 lo = room.min, hi = room.max;
            for (int i = 0; i + 2 < mesh.indices.Length; i += 3)
            {
                Vector3 a = mesh.vertices[mesh.indices[i]], b = mesh.vertices[mesh.indices[i + 1]], c = mesh.vertices[mesh.indices[i + 2]];
                // skip triangles wholly outside the room
                if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > hi.x || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < lo.x) continue;
                if (Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > hi.z || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < lo.z) continue;
                float longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
                int n = Mathf.Clamp(Mathf.CeilToInt(longest / Step), 1, 64);
                for (int u = 0; u <= n; u++)
                    for (int v = 0; u + v <= n; v++)
                    {
                        Vector3 p = a + (b - a) * ((float)u / n) + (c - a) * ((float)v / n);
                        if (room.Contains(p)) points.Add(p);
                    }
            }
            return points;
        }

        // Metres the sheet hangs above the highest walkable place under or beside it in the same room; anywhere = above the
        // highest one in the whole room. Infinity = none.
        internal static float HeightOver(List<Vector3> points, OrbWeb w, out float anywhere)
        {
            float best = float.PositiveInfinity, top = w.Hub.y + 0.3f;
            anywhere = float.PositiveInfinity;
            Vector3 right = w.Right, fwd = w.Fwd;
            foreach (Vector3 p in points)
            {
                if (p.y > top) continue;
                Vector3 d = p - w.Hub;
                float x = Vector3.Dot(d, right), z = Vector3.Dot(d, fwd);
                float side = Mathf.Max(0f, Mathf.Max(-w.HalfL - x, x - w.HalfR)), end = Mathf.Max(0f, Mathf.Max(-w.HalfB - z, z - w.HalfF)), down = Mathf.Max(0f, w.Hub.y - p.y);
                anywhere = Mathf.Min(anywhere, down);
                if (side * side + end * end <= Beside * Beside) best = Mathf.Min(best, down);
            }
            return best;
        }

        internal static string Metres(float away) { return float.IsInfinity(away) ? "nothing walkable" : away.ToString("0.0") + " m"; }
    }
}
