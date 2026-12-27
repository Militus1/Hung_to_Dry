// The orb weaver's own model (same format as the trapdoor and funnel models): orbweaver_spider.obj + orbweaver_parts.txt (+ skin png)
// next to the mod's DLL. One "o" per part with its vertices relative to the part's joint; parts.txt gives each joint (Unity axes, model
// units, ground at y = 0) and its parent, and each material's colour. Same file rules as the tarantula's (TarantulaModel.Load): the
// OBJ is mirrored on X, so vertices and normals are negated and the triangle order reversed.
//
// It is drawn in its rest pose as a hierarchy of static meshes. With no files the spider wears the placeholder body made of
// primitives (OrbWeaverAI.Build).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OrbWeaverModel
    {
        internal const string ObjFile = "orbweaver_spider.obj", PartsFile = "orbweaver_parts.txt";

        private sealed class Part
        {
            public string Name, Parent; public Vector3 Joint;
            public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>();
            public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>();
        }
        private struct Look { public Color C; public float Smooth, Metal; }

        private static List<Part> parts;
        private static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static Texture2D skin; private static string skinFile;
        private static bool tried;
        internal static readonly Dictionary<string, Vector3> footEnd = new Dictionary<string, Vector3>();
        // Hair cards (same idea as the tarantula's): "card <material> <picture>" in parts.txt. Faces of that material are flat strips painted
        // with clumps of strands: drawn from both sides, clipped by the picture's alpha, tinted by the material's colour.
        private static readonly List<string> cardMats = new List<string>();
        private static string cardFile; private static Texture2D cardTex; private static bool cardTried;
        internal static float CardCut = 0.5f;

        // the feet span the model was drawn at (leg 3's feet, x), used to size it to a wanted span
        internal static float FeetAcross { get; private set; }
        // how high the highest joint of the legs stands above the ground, in model units (the knees)
        internal static float KneeHeight { get; private set; }

        // the lowest point of the body itself (legs and palps aside), model units above the origin: what rests on the floor
        internal static float BellyHeight { get; private set; }

        internal static bool Ready { get { Load(); return parts != null; } }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string obj = Path.Combine(dir, ObjFile), txt = Path.Combine(dir, PartsFile);
                if (!ModAssets.Exists(obj) || !ModAssets.Exists(txt)) { Plugin.Log.LogInfo("Orb weaver model: no " + ObjFile + " / " + PartsFile + " next to the mod; it wears the placeholder body."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                List<Part> list = new List<Part>(); Dictionary<string, Part> byName = new Dictionary<string, Part>();
                float minX = 0f, maxX = 0f;
                foreach (string raw in ModAssets.Lines(txt))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0][0] == '#') continue;
                    if (w[0] == "part" && w.Length >= 6)
                    {
                        Part q = new Part { Name = w[1], Parent = w[2], Joint = new Vector3(float.Parse(w[3], ci), float.Parse(w[4], ci), float.Parse(w[5], ci)) };
                        list.Add(q); byName[q.Name] = q;
                        if (w[1].EndsWith("_foot") && w.Length >= 9)
                        {
                            float x = float.Parse(w[6], ci); minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                            footEnd[w[1]] = new Vector3(x, float.Parse(w[7], ci), float.Parse(w[8], ci)) - q.Joint;   // the toe tip, relative to the ankle joint
                        }
                        if (w[1].EndsWith("_femur") && w.Length >= 9) KneeHeight = Mathf.Max(KneeHeight, float.Parse(w[7], ci));
                    }
                    else if (w[0] == "skin") skinFile = w[1];
                    else if (w[0] == "card" && w.Length > 2) { if (!cardMats.Contains(w[1])) cardMats.Add(w[1]); cardFile = w[2]; }
                    else if (w[0] == "material" && w.Length >= 7)
                        looks[w[1]] = new Look { C = new Color(float.Parse(w[2], ci), float.Parse(w[3], ci), float.Parse(w[4], ci), 1f), Smooth = float.Parse(w[5], ci), Metal = float.Parse(w[6], ci) };
                }
                FeetAcross = Mathf.Max(0.5f, maxX - minX);
                List<Vector3> pos = new List<Vector3>(), nrm = new List<Vector3>(); List<Vector2> tex = new List<Vector2>();
                Part cur = null; Dictionary<long, int> map = null; List<int> sub = null;
                foreach (string raw in ModAssets.Lines(obj))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2) continue;
                    if (w[0] == "v") pos.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                    else if (w[0] == "vn") nrm.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                    else if (w[0] == "vt") tex.Add(new Vector2(float.Parse(w[1], ci), float.Parse(w[2], ci)));
                    else if (w[0] == "o") { byName.TryGetValue(w[1], out cur); map = new Dictionary<long, int>(); sub = null; }
                    else if (w[0] == "usemtl" && cur != null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(w[1]); }
                    else if (w[0] == "f" && cur != null && sub != null)
                    {
                        int[] ids = new int[w.Length - 1];
                        for (int k = 1; k < w.Length; k++)
                        {
                            string[] t = w[k].Split('/');
                            int vi = int.Parse(t[0], ci) - 1, ti = t.Length > 1 && t[1].Length > 0 ? int.Parse(t[1], ci) - 1 : -1, ni = t.Length > 2 && t[2].Length > 0 ? int.Parse(t[2], ci) - 1 : -1;
                            long key = (vi * 4001L + (ti + 1)) * 4000037L + (ni + 1);
                            int id;
                            if (!map.TryGetValue(key, out id))
                            {
                                id = cur.V.Count; map[key] = id;
                                cur.V.Add(pos[vi]); cur.N.Add(ni >= 0 ? nrm[ni] : Vector3.up); cur.UV.Add(ti >= 0 ? tex[ti] : Vector2.zero);
                            }
                            ids[k - 1] = id;
                        }
                        for (int k = 1; k + 1 < ids.Length; k++) { sub.Add(ids[0]); sub.Add(ids[k + 1]); sub.Add(ids[k]); }   // mirrored: reverse
                    }
                }
                int tris = 0; foreach (Part q in list) foreach (List<int> sm in q.Subs) tris += sm.Count / 3;
                float belly = float.MaxValue;
                foreach (Part q in list) if (q.Name == "body" || q.Name == "abdomen") foreach (Vector3 v in q.V) belly = Mathf.Min(belly, q.Joint.y + v.y);
                BellyHeight = belly < float.MaxValue ? belly : 0f;
                parts = list;
                Plugin.Log.LogInfo("Orb weaver model: loaded " + list.Count + " parts, " + tris + " triangles, feet " + FeetAcross.ToString("0.00") + " across (skin " + (skinFile ?? "none") + ").");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Orb weaver model: could not read it from " + dir + " (" + e.Message + "); it wears the placeholder body."); }
        }

        private static Material Mat(string name)
        {
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            Look l; if (!looks.TryGetValue(name, out l)) l = new Look { C = new Color(0.1f, 0.06f, 0.05f), Smooth = 0.3f };
            Shader sh = Shader.Find("HDRP/Lit");
            m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.name = "HungToDry_orbweaver_spider_" + name;
            if (cardMats.Contains(name) && Cards() != null) { SetupCard(m, l); mats[name] = m; return m; }
            m.SetColor("_BaseColor", l.C); m.color = l.C; m.SetFloat("_Smoothness", l.Smooth); m.SetFloat("_Metallic", l.Metal);
            if (skinFile != null)
            {
                if (skin == null)
                {
                    try
                    {
                        string path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), skinFile);
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_orbweaver_skin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                        if (ModAssets.Exists(path) && ImageConversion.LoadImage(t, ModAssets.Bytes(path), false)) skin = t;
                    }
                    catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                }
                // the skin picture carries every colour (a swatch per material), so it replaces the flat colour
                if (skin != null) { m.SetTexture("_BaseColorMap", skin); m.SetColor("_BaseColor", Color.white); m.color = Color.white; }
            }
            mats[name] = m;
            return m;
        }

        private static Texture2D Cards()
        {
            if (cardTex != null || cardTried || cardFile == null) return cardTex;
            cardTried = true;                                        // one try
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), cardFile);
                if (!ModAssets.Exists(path)) { Plugin.Log.LogInfo("Orb weaver model: hair card picture " + cardFile + " not found next to the mod; the hair strips are not drawn."); return null; }
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_orbweaver_cards", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, mipMapBias = -0.5f };
                if (!ImageConversion.LoadImage(t, ModAssets.Bytes(path), false)) { Plugin.Log.LogInfo("Orb weaver model: could not read " + cardFile + "; the hair strips are not drawn."); return null; }
                cardTex = t;
                Plugin.Log.LogInfo("Orb weaver model: hair card picture " + cardFile + " loaded (" + t.width + " x " + t.height + ").");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Orb weaver model: hair card picture failed (" + e.Message + ")."); }
            return cardTex;
        }

        // Two-sided, alpha-clipped material for the hair strips (same settings as TarantulaModel's card material, tested in game 7 Dec).
        private static void SetupCard(Material m, Look l)
        {
            foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                if (m.HasProperty(tex)) m.SetTexture(tex, cardTex);
            m.SetColor("_BaseColor", new Color(l.C.r, l.C.g, l.C.b, 1f));   // its colour times the near-white picture
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", CardCut);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", CardCut);
            m.SetFloat("_DoubleSidedEnable", 1f);
            if (m.HasProperty("_DoubleSidedNormalMode")) m.SetFloat("_DoubleSidedNormalMode", 0f);
            if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", 0f);
            if (m.HasProperty("_CullModeForward")) m.SetFloat("_CullModeForward", 0f);
            try { UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); }
            catch (Exception e) { Plugin.Log.LogWarning("Orb weaver model: hair card material could not be set up (" + e.Message + ")."); }
        }

        // The whole spider in its rest pose, 'scale' metres per model unit, as a child of 'parent'. The root sits on the ground at the model's origin.
        internal static Transform Build(Transform parent, float scale)
        {
            GameObject rootObj = new GameObject("OrbWeaverModel");
            rootObj.transform.SetParent(parent, false);
            rootObj.transform.localScale = Vector3.one * scale;
            Dictionary<string, Transform> made = new Dictionary<string, Transform>();
            Dictionary<string, Part> byName = new Dictionary<string, Part>();
            foreach (Part q in parts) byName[q.Name] = q;
            // (parents are listed before their children in parts.txt)
            foreach (Part q in parts)
            {
                Transform up = rootObj.transform; Vector3 at = q.Joint;
                Transform p;
                if (q.Parent != "-" && made.TryGetValue(q.Parent, out p)) { up = p; at = q.Joint - byName[q.Parent].Joint; }
                GameObject g = new GameObject(q.Name);
                g.transform.SetParent(up, false); g.transform.localPosition = at;
                if (q.V.Count > 0)
                {
                    Mesh mesh = new Mesh { name = "HungToDry_orbweaver_" + q.Name };
                    mesh.vertices = q.V.ToArray(); mesh.normals = q.N.ToArray(); mesh.uv = q.UV.ToArray();
                    mesh.subMeshCount = q.Subs.Count;
                    for (int i = 0; i < q.Subs.Count; i++) mesh.SetTriangles(cardMats.Contains(q.Mats[i]) && Cards() == null ? new List<int>() : q.Subs[i], i);   // no card picture: the strips would be solid slabs, so they are left out
                    mesh.RecalculateBounds();
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    Material[] ms = new Material[q.Mats.Count];
                    for (int i = 0; i < ms.Length; i++) ms[i] = Mat(q.Mats[i]);
                    MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms;
                }
                made[q.Name] = g.transform;
            }
            return rootObj.transform;
        }
    }

    // Feet on the web (Militus, 15 Dec): each of the eight feet is put on the nearest web strand and eased there softly. The model is a rest-pose
    // hierarchy, so this is a small IK: every frame the femur, shin and foot are set back to rest, then the toe is moved to its target. The
    // ankle moves by the same step as the toe (the foot keeps its rest angle), femur and shin reach it with a two-bone solve whose knee keeps
    // bending the way it does at rest, and the foot is turned to put its tip exactly on the target. Target = rest toe blended to the strand point.
    internal sealed partial class OrbLegs
    {
        private sealed class Leg
        {
            public int Pair; public bool Right;   // Pair: 1 (front) to 4 (back); Right: the right-hand side
            public Transform Femur, Shin, Foot; public Vector3 End;   // End: toe tip in the foot's local space
            public Vector3 Planted, Cur; public bool Init;
            public bool Swing, GroupA; public float U; public Vector3 From, To;   // a step in the air: where it began and where it lands
        }
        private readonly List<Leg> legs = new List<Leg>();
        private float weight, missMax, moveMax, nextLog;
        private Transform spiderRoot; private Vector3 lastRoot, vel; private bool haveRoot;
        internal const float StepSecs = 0.16f, LiftMeters = 0.3f;   // how long a foot is in the air, and how high it is lifted (model metres, times the spider's scale)
        internal const float StepMeters = 0.35f;   // a foot is lifted and put on a new strand when its rest spot is this far from the strand it holds
        internal const float Softness = 14f;       // how fast a foot eases onto its strand (1 / second)

        internal OrbLegs(Transform root)
        {
            spiderRoot = root;
            var all = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all[t.name] = t;
            for (int n = 1; n <= 4; n++)
                foreach (string side in new[] { "L", "R" })
                {
                    string b = "leg" + n + "_" + side + "_";
                    Transform f, s, o; Vector3 end;
                    if (all.TryGetValue(b + "femur", out f) && all.TryGetValue(b + "shin", out s) && all.TryGetValue(b + "foot", out o) && OrbWeaverModel.footEnd.TryGetValue(b + "foot", out end))
                        legs.Add(new Leg { Pair = n, Right = side == "R", GroupA = ((n + (side == "L" ? 0 : 1)) % 2) == 0, Femur = f, Shin = s, Foot = o, End = end });
                }
        }

        // Wrapping the prey: all eight legs work the roll by turns, each pair a beat behind the one in front (after Solve, which has put every joint back to rest).
        // 'amount' 0..1 fades the motion in and out; each leg is a little out of step with the next.
        internal void Work(float time, float amount)
        {
            if (amount <= 0f) return;
            for (int i = 0; i < legs.Count; i++)
            {
                Leg g = legs[i];
                float ph = time * 7f + (g.Pair - 1) * 1.6f + (g.Right ? Mathf.PI : 0f);   // each pair a beat behind the one in front, the sides opposite
                float s = Mathf.Sin(ph) * amount * (g.Pair > 2 ? 0.75f : 1f);   // the rear pairs work a little less
                g.Femur.localRotation = Quaternion.Euler(-28f * s, 0f, 10f * s);
                g.Shin.localRotation = Quaternion.Euler(22f * s, 0f, 0f);
            }
        }

        // Shutting round the prey (after Solve, joints at rest): each bone is aimed along the joints OrbHug lays out. 'amount' eases from rest into it.
        internal void Hug(Vector3 feet, Vector3 back, float size, float close, float amount)
        {
            foreach (Leg g in legs)
            {
                Quaternion f0 = g.Femur.localRotation, s0 = g.Shin.localRotation, o0 = g.Foot.localRotation;
                Vector3 knee, ankle, toe;
                OrbHug.Leg(g.Femur.position, Vector3.Distance(g.Femur.position, g.Shin.position), Vector3.Distance(g.Shin.position, g.Foot.position),
                    Vector3.Distance(g.Foot.position, g.Foot.TransformPoint(g.End)), feet, back, g.Pair, size, close, out knee, out ankle, out toe);
                Aim(g.Femur, g.Shin.position, knee); Aim(g.Shin, g.Foot.position, ankle); Aim(g.Foot, g.Foot.TransformPoint(g.End), toe);
                g.Femur.localRotation = Quaternion.Slerp(f0, g.Femur.localRotation, amount);
                g.Shin.localRotation = Quaternion.Slerp(s0, g.Shin.localRotation, amount);
                g.Foot.localRotation = Quaternion.Slerp(o0, g.Foot.localRotation, amount);
            }
        }

        private static void Aim(Transform joint, Vector3 end, Vector3 to) { joint.rotation = Quaternion.FromToRotation(end - joint.position, to - joint.position) * joint.rotation; }

        // For the test log: where the joints really ended up, measured from the prey's upright axis.
        internal string HugReport(Vector3 feet)
        {
            float near = 99f; var sb = new System.Text.StringBuilder("[ORBHUG] legs shut; toes (metres out from their middle, above their feet):");
            foreach (Leg g in legs)
            {
                Vector3 toe = g.Foot.TransformPoint(g.End);
                foreach (Vector3 p in new[] { g.Shin.position, g.Foot.position, toe }) near = Mathf.Min(near, new Vector2(p.x - feet.x, p.z - feet.z).magnitude);
                sb.Append(" " + g.Pair + (g.Right ? "R " : "L ") + new Vector2(toe.x - feet.x, toe.z - feet.z).magnitude.ToString("0.00") + "/" + (toe.y - feet.y).ToString("0.00") + ";");
            }
            return sb.Append(" nearest joint " + near.ToString("0.00") + " m.").ToString();
        }

        // Puts one leg on a toe target (joints must be at rest first): two-bone solve, knee bending as it does at rest, foot turned onto the target.
        private void Reach(Leg g, Vector3 toe)
        {
            Vector3 p1 = g.Femur.position, restKnee = g.Shin.position, restAnkle = g.Foot.position, restEnd = g.Foot.TransformPoint(g.End);
            Vector3 ankle = restAnkle + (toe - restEnd);
            float l1 = (restKnee - p1).magnitude, l2 = (restAnkle - restKnee).magnitude;
            Vector3 axis0 = (restAnkle - p1).normalized, pole = restKnee - p1; pole -= axis0 * Vector3.Dot(pole, axis0);
            Vector3 reach = ankle - p1; float d = Mathf.Clamp(reach.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f);
            Vector3 axis = reach.sqrMagnitude > 1e-6f ? reach.normalized : axis0;
            pole -= axis * Vector3.Dot(pole, axis);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.up;
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            Vector3 knee = p1 + axis * a + pole.normalized * h;
            g.Femur.rotation = Quaternion.FromToRotation(restKnee - p1, knee - p1) * g.Femur.rotation;
            g.Shin.rotation = Quaternion.FromToRotation(g.Foot.position - g.Shin.position, p1 + axis * d - g.Shin.position) * g.Shin.rotation;
            g.Foot.rotation = Quaternion.FromToRotation(g.Foot.TransformPoint(g.End) - g.Foot.position, toe - g.Foot.position) * g.Foot.rotation;
            missMax = Mathf.Max(missMax, (g.Foot.TransformPoint(g.End) - toe).magnitude);   // how far the toe is from where it should be (reach limit)
        }

        // One hand-over-hand step on the silk line ('cycles' counts steps; the left leg is half a step behind the right): how far from the body the toe
        // grips, in leg scales. It slides from 1.8 in to 0.5 for most of the step as the body moves past it, then reaches back out for the next hold.
        private static float HandOverHand(float cycles, bool right)
        {
            float u = Mathf.Repeat(cycles + (right ? 0.5f : 0f), 1f);
            return u < 0.7f ? Mathf.Lerp(1.8f, 0.5f, u / 0.7f) : Mathf.Lerp(0.5f, 1.8f, (u - 0.7f) / 0.3f);
        }

        // How far the body travels in one whole hand-over-hand step, in metres: a hand grips for 0.7 of the step and must stay put on the silk while it
        // does, sliding 1.8 - 0.5 leg scales past the body. Taken at full size, so the shrink while hiding does not jump the steps.
        private static float Stride { get { return (1.8f - 0.5f) / 0.7f * OrbWeaverAI.FootSpan / OrbWeaverModel.FeetAcross; } }

        // Going down its own silk line head first (after Solve): the front pair go hand over hand down the line (grip, are pulled up past the body as it
        // sinks, reach down for the next hold, the left half a beat behind the right) and the other six tuck in round the line close to the body.
        // 'line' is where the silk starts on the sheet (the steps are counted from its height), 'cross' the level way across the spider.
        internal void Descend(float amount, Vector3 line, Vector3 cross)
        {
            if (amount <= 0f) return;
            Vector3 mid = spiderRoot.position;
            foreach (Leg g in legs)
            {
                float scale = g.Femur.lossyScale.x;
                Vector3 restEnd = g.Foot.TransformPoint(g.End), target;
                if (g.Pair == 1)
                {
                    target = new Vector3(line.x, mid.y - HandOverHand((line.y - mid.y) / Stride, g.Right) * scale, line.z);
                }
                else
                {
                    float side = Mathf.Sign(Vector3.Dot(restEnd - mid, cross));
                    Vector3 around = new Vector3(line.x, 0f, line.z) + cross * (side * 0.45f * scale);
                    target = new Vector3(around.x, mid.y + (g.Pair - 2.5f) * 0.45f * scale, around.z);
                }
                Reach(g, Vector3.Lerp(restEnd, target, amount));
            }
        }

        // Climbing back up the silk line (after Solve, which has put every joint back to rest): the two rear legs go hand over hand on the
        // line (grip and be pulled down past the body as it rises, then reach up for the next hold, the left half a beat behind the right), and the six
        // others clasp the cocoon, or with none tuck in round the line. 'cocoon' is the cocoon's middle (null = climbing empty-handed), 'line' where the silk starts on the sheet (steps counted from its height), 'cross' the level way across.
        internal void Climb(float amount, Vector3? cocoon, Vector3 line, Vector3 cross)
        {
            if (amount <= 0f) return;
            Vector3 mid = spiderRoot.position;
            foreach (Leg g in legs)
            {
                float scale = g.Femur.lossyScale.x;
                Vector3 restEnd = g.Foot.TransformPoint(g.End), target;
                if (g.Pair == 4)
                {
                    target = new Vector3(line.x, mid.y + HandOverHand((mid.y - line.y) / Stride, g.Right) * scale, line.z);
                }
                else
                {
                    float side = Mathf.Sign(Vector3.Dot(restEnd - mid, cross));
                    target = cocoon.HasValue ? cocoon.Value + cross * (side * 0.3f) + Vector3.up * ((2f - g.Pair) * 0.5f)
                        : new Vector3(line.x, mid.y + (g.Pair - 2.5f) * 0.45f * scale, line.z) + cross * (side * 0.45f * scale);
                }
                Reach(g, Vector3.Lerp(restEnd, target, amount));
            }
        }

        private Quaternion[] shown, blendFrom;   // every joint as last drawn, and as it was when the pose last changed
        private int poseMode = -1; private float blendAt, blendSecs;

        // Call last, after every other posing: when 'mode' changes, the legs ease from the pose last drawn into the new one over 'secs'.
        internal void Blend(int mode, float secs)
        {
            if (shown == null) { shown = new Quaternion[legs.Count * 3]; blendFrom = new Quaternion[legs.Count * 3]; }
            if (mode != poseMode)
            {
                if (poseMode >= 0) { Array.Copy(shown, blendFrom, shown.Length); blendAt = Time.time; blendSecs = secs; }
                poseMode = mode;
            }
            float u = blendSecs > 0f ? (Time.time - blendAt) / blendSecs : 1f;
            for (int i = 0; i < legs.Count; i++)
            {
                EaseJoint(legs[i].Femur, i * 3, u); EaseJoint(legs[i].Shin, i * 3 + 1, u); EaseJoint(legs[i].Foot, i * 3 + 2, u);
            }
        }

        private void EaseJoint(Transform joint, int k, float u)
        {
            if (u < 1f) joint.localRotation = Quaternion.Slerp(blendFrom[k], joint.localRotation, Mathf.SmoothStep(0f, 1f, u));
            shown[k] = joint.localRotation;
        }

        internal bool Any { get { return legs.Count > 0; } }

        // snap: world point on the sheet -> nearest strand point. on: standing on the sheet (blend to 1) or not (blend to 0).
        internal void Solve(bool on, float dt, System.Func<Vector3, Vector3> snap)
        {
            weight = Mathf.MoveTowards(weight, on ? 1f : 0f, dt * 5f);
            Vector3 now = spiderRoot.position;   // how fast the spider is going, to place each landing ahead
            vel = haveRoot && dt > 1e-4f ? Vector3.Lerp(vel, (now - lastRoot) / dt, 0.3f) : Vector3.zero;
            lastRoot = now; haveRoot = true;
            foreach (Leg g in legs)
            {
                g.Femur.localRotation = Quaternion.identity; g.Shin.localRotation = Quaternion.identity; g.Foot.localRotation = Quaternion.identity;
                if (weight <= 0f) { g.Init = false; g.Swing = false; continue; }
                Vector3 p1 = g.Femur.position, restKnee = g.Shin.position, restAnkle = g.Foot.position, restEnd = g.Foot.TransformPoint(g.End);
                float scale = g.Femur.lossyScale.x;
                if (!g.Init) { g.Planted = snap(restEnd); g.Cur = restEnd; g.Init = true; g.Swing = false; }
                else if (!g.Swing && (Flat(restEnd) - Flat(g.Planted)).magnitude > StepMeters * scale && !OppositeSwinging(g))
                { g.Swing = true; g.U = 0f; g.From = g.Cur; g.To = snap(restEnd + Flat(vel) * StepSecs); }   // lift it and put it down ahead, on a strand
                if (g.Swing)
                {
                    g.U += dt / StepSecs;
                    if (g.U >= 1f) { g.Swing = false; g.Planted = g.To; g.Cur = g.To; }
                    else g.Cur = Vector3.Lerp(g.From, g.To, g.U * g.U * (3f - 2f * g.U)) + spiderRoot.up * (LiftMeters * scale * Mathf.Sin(Mathf.PI * g.U));   // lifted off the silk towards the body
                }
                else
                {
                    Vector3 want = Vector3.Lerp(restEnd, g.Planted, weight);
                    g.Cur = Vector3.Lerp(g.Cur, want, 1f - Mathf.Exp(-Softness * dt));
                }
                Reach(g, g.Cur);
                moveMax = Mathf.Max(moveMax, (g.Planted - restEnd).magnitude);
            }
            if (weight >= 1f && Time.time > nextLog)
            {
                nextLog = Time.time + 4f;
                Plugin.Log.LogInfo("[ORBFEET] " + legs.Count + " feet on the strands: largest move from the rest spot " + moveMax.ToString("0.00") + " m, toe miss (reach limit) " + missMax.ToString("0.000") + " m.");
                missMax = 0f; moveMax = 0f;
            }
        }

        // Dying (after Solve): every leg folds in towards the belly, the tips ending above it ('amount' 0..1; 'belly' points from the body out through its belly).
        // Starts from the rest pose, so it works wherever the legs were; a little out of step from leg to leg, front pair first.
        internal void Curl(float amount, Vector3 centre, Vector3 belly, Vector3 fwd)
        {
            foreach (Leg g in legs) { g.Femur.localRotation = Quaternion.identity; g.Shin.localRotation = Quaternion.identity; g.Foot.localRotation = Quaternion.identity; }
            if (amount <= 0f) return;
            foreach (Leg g in legs)
            {
                float s = g.Femur.lossyScale.x, a = Mathf.Clamp01(amount * 1.25f - (g.Pair - 1) * 0.08f);
                a = a * a * (3f - 2f * a);
                Vector3 side = g.Femur.position - centre; side -= belly * Vector3.Dot(side, belly);
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.up;
                Vector3 tip = centre + belly * (0.25f * s) + side * (0.1f * s) + fwd * ((2.5f - g.Pair) * 0.12f * s);   // front pair forward, rear pair back
                Reach(g, Vector3.Lerp(g.Foot.TransformPoint(g.End), tip, a));
            }
        }

        // At most one group of four feet is in the air at a time: a foot waits while one of the other group is stepping (an alternating gait).
        private bool OppositeSwinging(Leg g)
        {
            foreach (Leg o in legs) if (o.GroupA != g.GroupA && o.Swing) return true;
            return false;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
