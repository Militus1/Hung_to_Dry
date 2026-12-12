using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    // On the plain ship there is hardly a corner for a hammock, so the named jumper webs himself a den under the lever desk instead: a funnel
    // web across the front with a round way in, a dark silk tunnel behind it, and the bits he finds outside round it, built up over the moons
    // (Matthew, 12 Dec 2026). With 2 Story Ship or Wider Ship there are corners to choose from, and he hangs the hammock (JumpingSpiderHammock.cs).
    internal static partial class SpiderHammock
    {
        private const float DenFront = 0.5f;        // the entrance, this far in front of his spot
        private static int roomy = -1;              // a ship mod with more corners: looked up once

        internal static bool Den
        {
            get
            {
                if (roomy < 0)
                {
                    roomy = 0;
                    foreach (var pi in BepInEx.Bootstrap.Chainloader.PluginInfos.Values)
                    {
                        string name = pi.Metadata.Name.Replace(" ", "");
                        if (name.IndexOf("WiderShip", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("StoryShip", StringComparison.OrdinalIgnoreCase) >= 0) { roomy = 1; break; }
                    }
                }
                return roomy == 0;
            }
        }

        // how far from his spot the desk is that way (ship's own), from a point beside it; the fallback where nothing is there
        private static float Reaches(Vector3 from, Vector3 way, float most, float otherwise)
        {
            Transform ship = Stowaway.Ship;
            RaycastHit hit;
            return Physics.Raycast(ship.TransformPoint(from), ship.TransformDirection(way), out hit, most, Mask, QueryTriggerInteraction.Ignore) ? hit.distance : otherwise;
        }

        private const float Mouth = 0.4f;           // the middle of the round way in: this high, so it sits on the floor
        private const float Lip = 0.39f, Belly = 0.43f, Throat = 0.3f;   // the funnel's radius at the way in, inside, and at the far end
        private const int Wisps = 44, DebrisPerMoon = 4, DebrisMost = 16;
        internal static int Gathered;               // moons whose finds are on the den (brought home: it only changes in orbit)

        internal static void BuildDen(float step)
        {
            Gathered = Moons;
            if (Moons <= 0) return;
            Has = true;
            Built = Mathf.MoveTowards(Built, Mathf.Max(Built, DenSoFar(Moons)), step);
        }

        // how much of the den there is to be: it takes him as many moons as the hammock takes to think of
        private static float DenSoFar(int moons) { return Mathf.Clamp01((float)moons / Mathf.Max(1, AfterMoons.Value)); }

        // A funnel web (Matthew's photo): a thick mat of silk across the desk's opening that flares into a round way in and narrows back into
        // a dark tunnel, loose strands over the mat, and dry leaves and grass round it.
        private static void DrawDen(Material silk, float grown)
        {
            // the room under the desk, from his spot on the floor (the prop sits there)
            Vector3 spot = Stowaway.Corner(), front3 = spot + new Vector3(-DenFront, 0.3f, 0f);
            float left = Reaches(front3, Vector3.forward, 0.9f, 0.55f) - 0.02f, right = Reaches(front3, Vector3.back, 0.9f, 0.55f) - 0.02f;
            float top = Reaches(spot + Vector3.up * 0.3f, Vector3.up, 1.5f, 0.8f) + 0.28f;
            float back = Reaches(spot + Vector3.up * 0.4f, Vector3.right, 0.8f, 0.4f) - 0.02f;
            float front = -DenFront;

            // how far it is from the middle of the way in to the desk's frame, that way round
            Func<float, float> frame = angle =>
            {
                float z = Mathf.Cos(angle), y = Mathf.Sin(angle), far = 2f;
                if (z > 0.001f) far = Mathf.Min(far, left / z); else if (z < -0.001f) far = Mathf.Min(far, -right / z);
                if (y > 0.001f) far = Mathf.Min(far, (top - Mouth) / y); else if (y < -0.001f) far = Mathf.Min(far, (Mouth - 0.01f) / -y);
                return Mathf.Max(Lip, far);
            };
            Func<float, float, float, Vector3> round = (x, angle, r) =>
                new Vector3(x, Mathf.Clamp(Mouth + Mathf.Sin(angle) * r, 0.012f, top - 0.02f), Mathf.Clamp(Mathf.Cos(angle) * r, -right, left));

            // the funnel: s 0 at the frame, 0.35 at the way in, 1 at the far end; t round it
            Func<float, float, Vector3> funnel = (s, t) =>
            {
                float angle = t * 2f * Mathf.PI, lumps = 0.014f * Mathf.Sin(angle * 5f + s * 17f) + 0.01f * Mathf.Sin(angle * 9f - s * 29f);
                if (s <= 0.35f)
                {
                    float u = s / 0.35f;
                    return round(front - 0.05f * Mathf.Sin(Mathf.PI * u) + 0.07f * u * u, angle, Mathf.Lerp(frame(angle), Lip, Mathf.Sin(u * Mathf.PI * 0.5f)) + lumps * u);
                }
                float v = (s - 0.35f) / 0.65f;
                float r = v < 0.3f ? Mathf.Lerp(Lip, Belly, v / 0.3f) : Mathf.Lerp(Belly, Throat, (v - 0.3f) / 0.7f);
                return round(Mathf.Lerp(front + 0.07f, back, v), angle, r + lumps);
            };

            // white at the mouth, darker the deeper in; it is woven from the far end forward
            float deep = Mathf.Clamp01((grown - 0.3f) / 0.7f), from = 1f - deep;
            if (deep > 0f)
            {
                float[] ends = { 0f, 0.46f, 0.66f, 1f }, light = { 1f, 0.4f, 0.14f };
                for (int band = 0; band < light.Length; band++)
                {
                    float lo = Mathf.Max(from, ends[band]), hi = ends[band + 1];
                    if (lo >= hi) continue;
                    Weave(Shade(silk, light[band]), (hi - lo) * 1.2f, 2f * Mathf.PI * Belly, (s, t) => funnel(Mathf.Lerp(lo, hi, s), t), 24);
                }
                Weave(Shade(silk, 0.03f), 2f * Throat, 2f * Throat, (s, t) => round(back - 0.005f, t * 2f * Mathf.PI, Throat * s), 24);   // the dark at the end
                if (grown >= 1f)
                {
                    var rim = new Vector3[33];
                    for (int i = 0; i < rim.Length; i++) rim[i] = funnel(0.35f, i / 32f);
                    Thread(silk, rim, 0.045f);
                }
            }

            // loose strands over the mat, from the frame in towards the way in and across
            int strands = Mathf.CeilToInt(Mathf.Clamp01(grown / 0.5f) * Wisps);
            for (int i = 0; i < strands; i++)
            {
                var chance = new System.Random(4211 + i * 97);
                Func<float, float, float> between = (lo, hi) => lo + (float)chance.NextDouble() * (hi - lo);
                float one = between(0f, 2f * Mathf.PI), other = one + between(-0.6f, 0.6f);
                Vector3 a = round(front - between(0f, 0.04f), one, frame(one));
                Vector3 b = round(front - between(0f, 0.07f), other, i % 3 == 0 ? frame(other) * between(0.8f, 1f) : Lip + between(-0.01f, 0.07f));
                Thread(silk, new[] { a, (a + b) * 0.5f + new Vector3(-between(0f, 0.04f), -between(0f, 0.04f), 0f), b }, between(0.005f, 0.014f));
            }
            Finds(Mathf.Min(DebrisMost, Gathered * DebrisPerMoon), front, frame, round);
        }

        private static readonly Dictionary<float, Material> shades = new Dictionary<float, Material>();

        // the same silk, this much as light
        private static Material Shade(Material silk, float light)
        {
            if (light >= 1f) return silk;
            Material m;
            if (!shades.TryGetValue(light, out m) || m == null)
            {
                m = new Material(silk) { name = "HungToDry_DenShade" };
                foreach (string p in new[] { "_BaseColor", "_Color" })
                    if (m.HasProperty(p)) { Color c = m.GetColor(p); m.SetColor(p, new Color(c.r * light, c.g * light, c.b * light, c.a)); }
                shades[light] = m;
            }
            return m;
        }

        // what he has carried home from outside and stuck round it: dry leaves, grass stems, twigs, pebbles. The same ones, in the same
        // places, on every machine and every load (worked out from each find's number), and a few more after every moon
        private static void Finds(int count, float front, Func<float, float> frame, Func<float, float, float, Vector3> round)
        {
            // where round the way in each goes (degrees from the desk's left leg, anticlockwise), spread so every few make a ring
            float[] spots = { 40f, 215f, 140f, 325f, 90f, 0f, 180f, 265f, 60f, 235f, 120f, 300f, 20f, 200f, 160f, 340f };
            for (int i = 0; i < count; i++)
            {
                var chance = new System.Random(7919 + i * 131);
                Func<float, float, float> between = (lo, hi) => lo + (float)chance.NextDouble() * (hi - lo);
                float angle = (spots[i % spots.Length] + between(-10f, 10f)) * Mathf.Deg2Rad;
                Vector3 at = round(front - between(0.05f, 0.09f), angle, Mathf.Lerp(Lip + 0.1f, Mathf.Max(Lip + 0.12f, frame(angle)), between(0.2f, 0.8f)));
                at.y = Mathf.Max(at.y, 0.03f);
                // facing out of the den, turned every which way in that plane, a little askew
                Quaternion turn = Quaternion.Euler(between(-20f, 20f), 90f + between(-20f, 20f), 0f) * Quaternion.Euler(0f, 0f, between(0f, 360f));
                int kind = i % 4;
                if (kind == 0 || kind == 2)
                {
                    Color dry = new Color(0.62f, 0.47f, 0.18f);                       // a dry tan leaf
                    if (i % 8 == 6) dry = new Color(0.22f, 0.36f, 0.08f);             // a green one
                    else if (i % 8 == 2) dry = new Color(0.36f, 0.20f, 0.07f);        // a brown one
                    Find("Leaf", Leaf(between(0.2f, 0.28f)), at, turn, dry);
                }
                else if (kind == 1)
                {
                    // a grass stem, lying along the frame
                    Vector3 along = Quaternion.Euler(between(-12f, 12f), 0f, 0f) * new Vector3(0f, Mathf.Cos(angle), -Mathf.Sin(angle));
                    Find("Stem", Stick(between(0.4f, 0.55f), 0.014f), at, Quaternion.FromToRotation(Vector3.up, along.normalized), new Color(0.66f, 0.57f, 0.30f));
                }
                else if (i % 8 == 3) Find("Twig", Stick(between(0.24f, 0.34f), 0.022f), at, turn, new Color(0.30f, 0.17f, 0.07f));
                else Find("Pebble", Pebble(between(0.045f, 0.065f), chance), new Vector3(front - between(0.06f, 0.16f), 0.03f, (i % 16 < 8 ? 1f : -1f) * between(0.3f, 0.5f)), turn, new Color(0.36f, 0.33f, 0.28f));
            }
        }

        private static readonly Dictionary<Color, Material> paint = new Dictionary<Color, Material>();

        private static void Find(string name, Mesh mesh, Vector3 at, Quaternion turn, Color colour)
        {
            Material m;
            if (!paint.TryGetValue(colour, out m) || m == null)
            {
                Shader lit = Shader.Find("HDRP/Lit");
                if (lit == null) lit = Shader.Find("HDRP/Unlit");
                if (lit == null) return;
                m = new Material(lit) { name = "HungToDry_DenFind" };
                m.SetColor("_BaseColor", colour); m.SetColor("_UnlitColor", colour); m.SetFloat("_Smoothness", 0.1f);
                paint[colour] = m;
            }
            var g = new GameObject("Den" + name);
            g.transform.SetParent(prop.transform, false);
            g.transform.localPosition = at; g.transform.localRotation = turn;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;                    // (our own meshes: Remove destroys them)
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        // flat-shaded solids: every triangle gets its own corners, and faces away from the middle of the shape
        private static Mesh Solid(Vector3[] points, int[] faces)
        {
            var verts = new Vector3[faces.Length]; var tris = new int[faces.Length];
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = points[faces[i]], b = points[faces[i + 1]], c = points[faces[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) { Vector3 swap = b; b = c; c = swap; }
                verts[i] = a; verts[i + 1] = b; verts[i + 2] = c;
                tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
            }
            var mesh = new Mesh { name = "HungToDry_DenFind" };
            mesh.vertices = verts; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Stick(float length, float thick)
        {
            float l = length * 0.5f, t = thick * 0.5f;
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++) p[i] = new Vector3((i & 1) == 0 ? -t : t, (i & 2) == 0 ? -l : l, (i & 4) == 0 ? -t : t);
            return Solid(p, new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 });
        }

        private static Mesh Pebble(float size, System.Random chance)
        {
            var p = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int i = 0; i < p.Length; i++) p[i] *= size * (0.65f + 0.6f * (float)chance.NextDouble());
            return Solid(p, new[] { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 });
        }

        // a pointed oval, a little cupped, with two faces
        private static Mesh Leaf(float length)
        {
            float l = length * 0.5f, w = length * 0.3f;
            var p = new[] { new Vector3(0f, l, 0f), new Vector3(w, 0f, -0.012f), new Vector3(0f, -l, 0f), new Vector3(-w, 0f, -0.012f), new Vector3(0f, 0f, 0.01f) };
            int[] one = { 0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4 };
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < one.Length; i += 3)
                {
                    int n = verts.Count;
                    verts.Add(p[one[i]]); verts.Add(p[one[i + 1]]); verts.Add(p[one[i + 2]]);
                    tris.Add(n); tris.Add(side == 0 ? n + 1 : n + 2); tris.Add(side == 0 ? n + 2 : n + 1);
                }
            var mesh = new Mesh { name = "HungToDry_DenFind" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // a stretched patch of silk (a, b both 0..1; wide and high in metres, for the fibres' size): two layers crossing, each seen from both sides
        private static void Weave(Material silk, float wide, float high, Func<float, float, Vector3> at, int N)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            // (each side has its own vertices: shared ones would average to no normal at all and shade black)
            for (int layer = 0; layer < 2; layer++)
                for (int side = 0; side < 2; side++)
                {
                    int first = verts.Count;
                    for (int i = 0; i <= N; i++)
                        for (int j = 0; j <= N; j++)
                        {
                            float s = (float)i / N, t = (float)j / N;
                            verts.Add(at(s, t));
                            uvs.Add(layer == 0 ? new Vector2(s * wide * 2f, t * high * 2.4f) : new Vector2(t * high * 2f, s * wide * 2.4f));
                        }
                    for (int i = 0; i < N; i++)
                        for (int j = 0; j < N; j++)
                        {
                            int a = first + i * (N + 1) + j, b = a + N + 1;
                            tris.AddRange(side == 0 ? new[] { a, b, a + 1, b, b + 1, a + 1 } : new[] { a, a + 1, b, b, a + 1, b + 1 });
                        }
                }
            Hang(silk, verts, uvs, tris, "HammockDen");
        }
    }
}
