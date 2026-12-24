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
        private const int Wisps = 44, DebrisPerMoon = 4, DebrisMost = 16, CurtainStrands = 26;
        private const float TunnelFrom = 0.34f;     // the tunnel shows once its far third is woven (less than that was a black disc hanging in the air)
        internal static int Gathered;               // finds on the den (FindCount; the host sends it)

        internal static void BuildDen(float step)
        {
            if (Trips <= 0) brought = Mathf.Max(brought, Mathf.Min(DebrisMost, Moons * DebrisPerMoon));   // trips off: keep count, so switching them on takes nothing away
            Gathered = FindCount;
            if (Moons <= 0) return;
            Has = true;
            Built = Mathf.MoveTowards(Built, Mathf.Max(Built, DenSoFar(Moons)), step);
        }

        // how much of the den there is to be: it takes him as many moons as the hammock takes to think of
        private static float DenSoFar(int moons) { return Mathf.Clamp01((float)moons / Mathf.Max(1, AfterMoons.Value)); }

        // A funnel web (Matthew's photo): a thick mat of silk across the desk's opening that flares into a round way in and narrows back into
        // a dark tunnel, loose strands over the mat, and dry leaves and grass round it.
        private static void DrawDen(Material silk, float grown, bool shut)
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
            if (deep >= TunnelFrom)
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
                Thread(Fine(silk), new[] { a, (a + b) * 0.5f + new Vector3(-between(0f, 0.04f), -between(0f, 0.04f), 0f), b }, between(0.006f, 0.012f));
            }
            // threads looped across those, over the top and down the sides, so it reads as a web being spun
            for (int ring = 0; ring < Mathf.CeilToInt(Mathf.Clamp01(grown / 0.5f) * Rings.Length); ring++)
            {
                var loop = new Vector3[17];
                for (int i = 0; i < loop.Length; i++)
                {
                    float angle = Mathf.Lerp(-35f, 215f, i / 16f) * Mathf.Deg2Rad, sag = i % 2 == 0 ? 0f : 0.015f;   // (every other point hangs in a little)
                    loop[i] = round(front - 0.035f, angle, Mathf.Lerp(Lip, frame(angle), Rings[ring]) - sag);
                }
                Thread(Fine(silk), loop, 0.007f);
            }
            Finds(Gathered, front, frame, round);
            if (shut) Curtain(silk, front + 0.06f, round);
        }

        // sulking: strands criss-crossed over the way in, rim to rim (the same ones on every machine)
        private static void Curtain(Material silk, float x, Func<float, float, float, Vector3> round)
        {
            var chance = new System.Random(3571);
            Func<float, float, float> between = (lo, hi) => lo + (float)chance.NextDouble() * (hi - lo);
            for (int i = 0; i < CurtainStrands; i++)
            {
                float one = i * 2f * Mathf.PI / CurtainStrands, other = one + Mathf.PI + between(-1.1f, 1.1f);
                Vector3 a = round(x, one, Lip), b = round(x, other, Lip);
                Thread(Fine(silk), new[] { a, (a + b) * 0.5f + Vector3.left * between(0f, 0.03f), b }, between(0.008f, 0.018f));
            }
        }

        private static readonly float[] Rings = { 0.2f, 0.5f, 0.8f };   // how far from the way in to the desk's frame
        private static Material fine;

        // the same silk without its picture, for the fine threads: the picture is mostly gaps, made for bands many times wider, and
        // squeezed onto a centimetre it breaks into dashes
        private static Material Fine(Material silk)
        {
            if (fine != null) return fine;
            fine = new Material(silk) { name = "HungToDry_DenThread" };
            foreach (string p in new[] { "_BaseColorMap", "_MainTex" })
                if (fine.HasProperty(p)) fine.SetTexture(p, Texture2D.whiteTexture);
            return fine;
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
            for (int i = Mathf.Max(0, count - DebrisMost); i < count; i++)     // the latest ones: a new find takes the oldest one's spot
            {
                var chance = new System.Random(7919 + i * 131);
                Func<float, float, float> between = (lo, hi) => lo + (float)chance.NextDouble() * (hi - lo);
                float angle = (spots[i % spots.Length] + between(-10f, 10f)) * Mathf.Deg2Rad;
                Vector3 at = round(front - between(0.05f, 0.09f), angle, Mathf.Lerp(Lip + 0.1f, Mathf.Max(Lip + 0.12f, frame(angle)), between(0.2f, 0.8f)));
                at.y = Mathf.Max(at.y, 0.03f);
                // facing out of the den, turned every which way in that plane, a little askew
                Quaternion turn = Quaternion.Euler(between(-20f, 20f), 90f + between(-20f, 20f), 0f) * Quaternion.Euler(0f, 0f, between(0f, 360f));
                Piece(i, chance, prop.transform, at, turn, angle);
            }
        }

        // what sort of thing find i is: shifted by one each time round, so a replacement shows
        private static int Look(int i) { return i + i / DebrisMost; }

        // find number i, the same shape and colour wherever it is drawn; 'chance' is its own, six numbers in (spot, place and turn)
        private static void Piece(int i, System.Random chance, Transform parent, Vector3 at, Quaternion turn, float angle)
        {
                Func<float, float, float> between = (lo, hi) => lo + (float)chance.NextDouble() * (hi - lo);
                const float front = -DenFront;
                int look = Look(i), kind = look % 4;
                if (kind == 0 || kind == 2)
                {
                    Color dry = new Color(0.62f, 0.47f, 0.18f);                       // a dry tan leaf
                    if (look % 8 == 6) dry = new Color(0.22f, 0.36f, 0.08f);             // a green one
                    else if (look % 8 == 2) dry = new Color(0.36f, 0.20f, 0.07f);        // a brown one
                    float length = between(0.2f, 0.28f);
                    Find("Leaf", Leaf(length), at, turn, dry, parent);
                    Find("Rib", Stick(length * 1.2f, 0.007f), at + turn * new Vector3(0f, -length * 0.1f, -0.006f), turn, dry * 0.55f, parent);   // its midrib, running out into a stalk
                }
                else if (kind == 1)
                {
                    // a grass stem, lying along the frame
                    Vector3 along = Quaternion.Euler(between(-12f, 12f), 0f, 0f) * new Vector3(0f, Mathf.Cos(angle), -Mathf.Sin(angle));
                    Find("Stem", Stick(between(0.4f, 0.55f), 0.014f), at, Quaternion.FromToRotation(Vector3.up, along.normalized), new Color(0.66f, 0.57f, 0.30f), parent);
                }
                else if (look % 8 == 3) Find("Twig", Stick(between(0.24f, 0.34f), 0.022f), at, turn, new Color(0.30f, 0.17f, 0.07f), parent);
                else Find("Pebble", Pebble(between(0.045f, 0.065f), chance), parent == prop?.transform ? new Vector3(front - between(0.06f, 0.16f), 0.03f, (i % 16 < 8 ? 1f : -1f) * between(0.3f, 0.5f)) : at, turn, new Color(0.36f, 0.33f, 0.28f), parent);
        }

        // the same find, crosswise in his jaws
        internal static GameObject MouthPiece(int i, Transform body)
        {
            var holder = new GameObject("HungToDry_DenPiece");
            holder.transform.SetParent(body, false);
            holder.transform.localPosition = new Vector3(0f, -JumpingSpiderAI.GripDown, JumpingSpiderAI.GripAhead);
            float size = Mathf.Max(0.01f, body.lossyScale.x);
            holder.transform.localScale = Vector3.one / size * 0.8f;
            var chance = new System.Random(7919 + i * 131);
            for (int k = 0; k < 6; k++) chance.NextDouble();
            Quaternion across = Look(i) % 4 == 0 || Look(i) % 4 == 2 ? Quaternion.Euler(75f, 0f, 90f) : Quaternion.Euler(0f, 0f, 90f);
            Piece(i, chance, holder.transform, Vector3.zero, across, 0f);
            return holder;
        }

        private static readonly Dictionary<Color, Material> paint = new Dictionary<Color, Material>();

        private static void Find(string name, Mesh mesh, Vector3 at, Quaternion turn, Color colour, Transform parent)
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
            g.transform.SetParent(parent, false);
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

        // a leaf: broad near the stalk and drawn out to a point, ragged at the edges, folded a little along the middle, with two faces
        private static Mesh Leaf(float length)
        {
            const int N = 10;
            var verts = new List<Vector3>(); var tris = new List<int>();
            Func<int, int, Vector3> at = (i, edge) =>     // i from stalk to tip; edge -1, 0 (the middle) or 1
            {
                float s = (float)i / N;
                float half = length * 0.36f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * s)), 0.8f) * (1.15f - 0.5f * s) * (i % 2 == 0 ? 0.82f : 1f);
                return new Vector3(edge * half, (s - 0.5f) * length, edge == 0 ? 0f : -0.014f * Mathf.Sin(Mathf.PI * s));
            };
            for (int i = 0; i < N; i++)
                foreach (int edge in new[] { -1, 1 })
                {
                    Vector3[] quad = { at(i, 0), at(i, edge), at(i + 1, edge), at(i + 1, 0) };
                    for (int side = 0; side < 2; side++)
                    {
                        int n = verts.Count;
                        verts.AddRange(quad);
                        tris.AddRange(side == 0 ? new[] { n, n + 1, n + 2, n, n + 2, n + 3 } : new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                    }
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
