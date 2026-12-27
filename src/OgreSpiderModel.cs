// The ogre-faced spider's body, capture net and dragline.
//  - The BODY and the NET are real model files (models\ogre\make_ogre_spider.py -> ogre_spider.obj, ogre_parts.txt, ogre_net.png,
//    ogre_overlay.png) packed in the AssetBundle htd_ogre (Unity project unity\HtdEyeShader, HtdOgreBundle.Build) and read through ModAssets,
//    like the trapdoor spider's. One "o" per rigid part with its vertices relative to its joint; ogre_parts.txt gives each joint (Unity axes,
//    head = +z, no mirroring) and its parent, and the materials. leg<N>_femur hangs from "body", leg<N>_tibia from its femur.
//  - The DRAGLINE is a LineRenderer, like the game's own hang rope; Pose sets its length every frame.
//  - The NET's mesh is rebuilt every frame between the feet of the two front leg pairs (InitNet, Pose).
// Frame: the root sits at the ANCHOR, rotated so its +z is "out into the room"; the spider hangs head-down (-y), belly towards the room.
// Pose(drop, restLen, dropLen, spread, shimmer, dead): drop 0..1 = how far down its dragline (a lunge), spread 0..1 = legs and net opened.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal class OgreSpiderModel
    {
        internal const string ObjFile = "ogre_spider.obj", PartsFile = "ogre_parts.txt", NetFile = "ogre_net.png";

        // yaw (from the head direction towards the side), pitch (towards the belly), knee bend; rest / spread / dead
        private static readonly float[,] RestPose = { { 38, 8, 56 }, { 62, 6, 60 }, { 106, 4, 66 }, { 150, 2, 76 } };   // none crosses in front of the face (Militus 20 Dec)
        private static readonly float[,] SpreadPose = { { 38, 4, 18 }, { 72, 2, 34 }, { 112, 2, 52 }, { 156, 2, 68 } };
        // clinging flat to the ceiling (belly up, back to the floor): the legs splay out sideways and the feet rest on the ceiling plane (Militus 20 Dec)
        private static readonly float[,] ClingPose = { { 52, 16, -12 }, { 80, 14, -10 }, { 112, 12, -8 }, { 152, 10, -6 } };
        private static readonly float[,] DeadPose = { { 10, 30, 110 }, { 30, 25, 112 }, { 60, 20, 115 }, { 90, 15, 118 } };

        // ---------------------------------------------------------------- reading the model files

        private sealed class Part
        {
            public string Name, Parent; public Vector3 Joint, End;
            public List<Vector3> V = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>();
            public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>();
        }
        private struct Look { public Color C; public float Smooth, Metal; }

        private static List<Part> parts;
        private static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static Texture2D netTex;
        private static string netFile = NetFile;
        private static bool tried;

        internal static bool Ready { get { Load(); return parts != null; } }
        private static string ModDir() { return System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location); }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = ModDir();
                string obj = System.IO.Path.Combine(dir, ObjFile), txt = System.IO.Path.Combine(dir, PartsFile);
                if (!ModAssets.Exists(obj) || !ModAssets.Exists(txt))
                {
                    Plugin.Log.LogWarning("[OGRE] model: no " + ObjFile + " / " + PartsFile
                        + " (htd_ogre bundle or loose files next to the mod): the spider has no body.");
                    return;
                }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                List<Part> list = new List<Part>(); Dictionary<string, Part> byName = new Dictionary<string, Part>();
                ReadParts(txt, ci, list, byName);
                ReadMeshes(obj, ci, byName);
                int tris = 0; foreach (Part q in list) foreach (List<int> sm in q.Subs) tris += sm.Count / 3;
                parts = list;
                Plugin.Log.LogInfo("[OGRE] model: loaded " + list.Count + " parts, " + tris + " triangles.");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("[OGRE] model: could not read it from " + dir + " (" + e.Message + "): the spider has no body."); }
        }

        // ogre_parts.txt: the parts and their joints, the net picture's name and the materials' looks
        private static void ReadParts(string txt, IFormatProvider ci, List<Part> list, Dictionary<string, Part> byName)
        {
            foreach (string raw in ModAssets.Lines(txt))
            {
                string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2 || w[0][0] == '#') continue;
                if (w[0] == "part" && w.Length >= 6)
                {
                    Part q = new Part { Name = w[1], Parent = w[2], Joint = Vec(w, 3, ci) };
                    if (w.Length >= 9) q.End = Vec(w, 6, ci);
                    list.Add(q); byName[q.Name] = q;
                }
                else if (w[0] == "netpic") netFile = w[1];
                else if (w[0] == "material" && w.Length >= 7)
                    looks[w[1]] = new Look { C = new Color(float.Parse(w[2], ci), float.Parse(w[3], ci), float.Parse(w[4], ci), 1f), Smooth = float.Parse(w[5], ci), Metal = float.Parse(w[6], ci) };
            }
        }

        // ogre_spider.obj: each "o" fills the mesh data of the part of the same name
        private static void ReadMeshes(string obj, IFormatProvider ci, Dictionary<string, Part> byName)
        {
            List<Vector3> pos = new List<Vector3>(); List<Vector2> tex = new List<Vector2>();
            Part cur = null; Dictionary<long, int> map = null; List<int> sub = null;
            foreach (string raw in ModAssets.Lines(obj))
            {
                string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2) continue;
                if (w[0] == "v") pos.Add(Vec(w, 1, ci));
                else if (w[0] == "vt") tex.Add(new Vector2(float.Parse(w[1], ci), float.Parse(w[2], ci)));
                else if (w[0] == "o") { byName.TryGetValue(w[1], out cur); map = new Dictionary<long, int>(); sub = null; }
                else if (w[0] == "usemtl" && cur != null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(w[1]); }
                else if (w[0] == "f" && cur != null && sub != null)
                {
                    int[] ids = new int[w.Length - 1];
                    for (int k = 1; k < w.Length; k++)
                    {
                        string[] t = w[k].Split('/');
                        int vi = int.Parse(t[0], ci) - 1, ti = t.Length > 1 && t[1].Length > 0 ? int.Parse(t[1], ci) - 1 : -1;
                        long key = vi * 4001L + (ti + 1);
                        int id;
                        if (!map.TryGetValue(key, out id)) { id = cur.V.Count; map[key] = id; cur.V.Add(pos[vi]); cur.UV.Add(ti >= 0 ? tex[ti] : Vector2.zero); }
                        ids[k - 1] = id;
                    }
                    for (int k = 1; k + 1 < ids.Length; k++) { sub.Add(ids[0]); sub.Add(ids[k + 1]); sub.Add(ids[k]); }
                }
            }
        }

        private static Vector3 Vec(string[] w, int at, IFormatProvider ci) { return new Vector3(float.Parse(w[at], ci), float.Parse(w[at + 1], ci), float.Parse(w[at + 2], ci)); }

        private static Texture2D Picture(string file, bool alpha)
        {
            try
            {
                string path = System.IO.Path.Combine(ModDir(), file);
                if (!ModAssets.Exists(path)) return null;
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                t.LoadImage(ModAssets.Bytes(path));
                t.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                return t;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[OGRE] picture " + file + " failed (" + e.Message + ")"); return null; }
        }

        private static Texture2D NetPicture { get { Load(); if (netTex == null) netTex = Picture(netFile, true); return netTex; } }

        // ---------------------------------------------------------------- materials

        private static Material threadMat, clothMat;

        // Own thread material (the game's silk donor draws black in the dark halls): a soft unlit grey-white.
        private static Material ThreadMaterial()
        {
            if (threadMat != null) return threadMat;
            Shader sh = Shader.Find("HDRP/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            threadMat = new Material(sh) { name = "HungToDry ogre thread" };
            Color c = new Color(0.62f, 0.64f, 0.66f, 1f);
            if (threadMat.HasProperty("_UnlitColor")) threadMat.SetColor("_UnlitColor", c);
            if (threadMat.HasProperty("_Color")) threadMat.SetColor("_Color", c);
            return threadMat;
        }

        // The net: the game's own see-through HDRP/Lit (SpiderFadePatch.TransparentDonor), the net picture's alpha cuts the strands out; lit to show in the dark.
        internal static Material ClothMaterial()
        {
            if (clothMat != null) return clothMat;
            Material donor = SpiderFadePatch.TransparentDonor();
            Shader sh = Shader.Find("HDRP/Lit");
            clothMat = donor != null ? new Material(donor) : new Material(sh);
            clothMat.name = "HungToDry ogre net";
            clothMat.SetTexture("_BaseColorMap", NetPicture);
            clothMat.SetColor("_BaseColor", Color.white); clothMat.color = Color.white;
            if (clothMat.HasProperty("_Smoothness")) clothMat.SetFloat("_Smoothness", 0.05f);
            if (clothMat.HasProperty("_Metallic")) clothMat.SetFloat("_Metallic", 0f);   // the donor is black with metal on: the strands were invisible
            if (clothMat.HasProperty("_EmissiveColor"))
            {
                clothMat.SetColor("_EmissiveColor", new Color(0.5f, 0.52f, 0.55f));
                clothMat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                if (clothMat.HasProperty("_EmissiveColorMap")) clothMat.SetTexture("_EmissiveColorMap", NetPicture);
            }
            if (clothMat.HasProperty("_DoubleSidedEnable")) clothMat.SetFloat("_DoubleSidedEnable", 1f);
            if (clothMat.HasProperty("_CullMode")) clothMat.SetFloat("_CullMode", 0f);
            Plugin.Log.LogInfo("[OGRE] net material: " + (donor != null ? "see-through donor " + donor.name : "no see-through donor, plain Lit"));
            return clothMat;
        }

        private static Material Mat(string name)
        {
            if (name == "net") return ClothMaterial();
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            Look l; if (!looks.TryGetValue(name, out l)) l = new Look { C = new Color(0.4f, 0.3f, 0.2f), Smooth = 0.3f };
            Shader sh = Shader.Find("HDRP/Lit");
            m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.name = "HungToDry_ogre_" + name;
            m.SetColor("_BaseColor", l.C); m.color = l.C; m.SetFloat("_Smoothness", l.Smooth); m.SetFloat("_Metallic", l.Metal);
            mats[name] = m;
            return m;
        }

        // ---------------------------------------------------------------- build

        private Transform root, bodyFrame, net;
        internal Transform Body { get { return bodyFrame; } }   // placed afresh by every Pose
        private readonly Transform[] hips = new Transform[8], knees = new Transform[8];
        private readonly float[] femLen = new float[8], tibLen = new float[8];
        private LineRenderer dragline;

        internal static OgreSpiderModel Build(Vector3 anchor, float yaw, float halfWidth, float restLen)
        {
            Load();
            OgreSpiderModel m = new OgreSpiderModel();
            m.root = new GameObject("HungToDry_OgreSpider").transform;
            m.root.position = anchor; m.root.rotation = Quaternion.Euler(0f, yaw, 0f);
            Material thread = ThreadMaterial();
            m.dragline = Line(m.root, thread, 0.005f, Vector3.zero, Vector3.down);
            // (no web rig any more: it roams, Militus 20 Dec)
            if (parts == null) return m;   // no model files: only the dragline

            Dictionary<string, Transform> made = new Dictionary<string, Transform>();
            foreach (Part p in parts)
            {
                Transform parent;
                if (p.Parent == "root" || !made.TryGetValue(p.Parent, out parent)) parent = m.root;
                GameObject g = new GameObject(p.Name);
                g.transform.SetParent(parent, false); g.transform.localPosition = p.Joint;
                Mesh mesh = new Mesh { name = p.Name, subMeshCount = p.Subs.Count };
                mesh.SetVertices(p.V); mesh.SetUVs(0, p.UV);
                for (int s = 0; s < p.Subs.Count; s++) mesh.SetTriangles(p.Subs[s], s);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                Material[] ms = new Material[p.Subs.Count];
                for (int s = 0; s < ms.Length; s++) ms[s] = Mat(p.Mats[s]);
                g.AddComponent<MeshRenderer>().sharedMaterials = ms;
                made[p.Name] = g.transform;
                if (p.Name == "body") m.bodyFrame = g.transform;
                else if (p.Name == "net") m.net = g.transform;
                else if (p.Name.StartsWith("leg"))
                {
                    int i = int.Parse(p.Name.Substring(3, 1));
                    if (p.Name.EndsWith("_femur")) { m.hips[i] = g.transform; m.femLen[i] = p.End.z; }
                    else { m.knees[i] = g.transform; m.tibLen[i] = p.End.z; }
                }
            }
            // the head points DOWN, the belly faces the room (+z of the root)
            if (m.net != null) m.InitNet();
            m.bodyFrame.localScale = Vector3.one * OgreSpiderAI.BodyScale;
            m.Pose(0f, 0.7f, 0.5f, 0f, 0f, false, 1f);
            return m;
        }

        private static LineRenderer Line(Transform parent, Material mat, float width, params Vector3[] pts)
        {
            GameObject g = new GameObject("Thread");
            g.transform.SetParent(parent, false);
            LineRenderer l = g.AddComponent<LineRenderer>();
            l.useWorldSpace = false; l.positionCount = pts.Length; l.SetPositions(pts);
            l.startWidth = l.endWidth = width; l.numCapVertices = 0; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mat != null) l.sharedMaterial = mat;
            return l;
        }

        // ---------------------------------------------------------------- pose

        private static Vector3 Dir(float yawDeg, float pitchDeg, float side)
        {
            float y = yawDeg * Mathf.Deg2Rad, p = pitchDeg * Mathf.Deg2Rad;
            return new Vector3(side * Mathf.Sin(y) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p)).normalized;
        }

        private static float L(float[,] a, float[,] b, int row, int col, float t) { return Mathf.Lerp(a[row, col], b[row, col], t); }

        internal float Walk;                 // 0..1: how hard it is crawling (set by the AI); the legs step faster and wider
        internal float Flinch;               // 0..1: recoiling from a blow or a stun (set by the AI)
        private float stepPhase;             // the leg beat so far: advanced a frame at a time, so a change of speed never jumps the legs
        private float deadK;                 // 0..1: how far it has curled up dead
        private float spreadNow, netShow;    // the legs' spread and the net's size, eased so neither snaps
        private Mesh netMesh;
        private readonly Vector3[] netV = new Vector3[9];
        private readonly Vector3[] tip = new Vector3[8];     // the feet, worked out anew every frame

        // The net is a 3x3 grid whose four corners are the feet of the two front pairs of legs, so it stretches and slackens as they move.
        private void InitNet()
        {
            MeshFilter mf = net.GetComponent<MeshFilter>();
            netMesh = new Mesh { name = "HungToDry ogre net (live)" }; netMesh.MarkDynamic();
            netMesh.vertices = new Vector3[9];
            Vector2[] uv = new Vector2[9];
            for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) uv[j * 3 + i] = new Vector2(i * 0.5f, j * 0.5f);
            netMesh.uv = uv;
            int[] tr = new int[2 * 4 * 6]; int n = 0;
            for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
            {
                int a = j * 3 + i, b = a + 1, c = a + 3, d = a + 4;
                tr[n++] = a; tr[n++] = c; tr[n++] = b; tr[n++] = b; tr[n++] = c; tr[n++] = d;       // front
                tr[n++] = a; tr[n++] = b; tr[n++] = c; tr[n++] = b; tr[n++] = d; tr[n++] = c;       // back
            }
            netMesh.triangles = tr;
            mf.sharedMesh = netMesh;
            net.localPosition = Vector3.zero; net.localRotation = Quaternion.identity; net.localScale = Vector3.one;
        }

        // cling 0..1: 1 = flat against the ceiling (waiting, crawling), 0 = hanging head down on the line (the drop)
        internal void Pose(float drop, float restLen, float dropLen, float spread, float shimmer, bool dead, float cling)
        {
            if (root == null) return;
            float len = restLen + drop * dropLen;
            dragline.SetPosition(1, new Vector3(0f, -len + 0.05f, 0f));
            if (bodyFrame == null) return;
            spreadNow = Mathf.MoveTowards(spreadNow, spread, Time.deltaTime * 5f);
            float time = Time.time, calm = 1f - spreadNow * 0.85f;               // the legs keep still while the net is held out to lunge
            cling = Mathf.Clamp01(cling);
            deadK = Mathf.MoveTowards(deadK, dead ? 1f : 0f, Time.deltaTime / 0.4f);   // it curls up over 0.4 s
            bodyFrame.localPosition = new Vector3(0f, Mathf.Lerp(-len - OgreSpiderAI.BodyBelowAnchor, -0.15f, cling), 0f);
            Quaternion baseRot = Quaternion.LookRotation(Vector3.down, Vector3.back);
            Quaternion clingRot = Quaternion.LookRotation(Vector3.forward, Vector3.down);   // head into the room, back to the floor
            // sways on its line, not on the ceiling
            Quaternion sway = Quaternion.Euler(
                Mathf.Sin(time * 0.7f) * 2.5f * calm * (1f - cling),
                0f,
                Mathf.Sin(time * 0.5f + 1f) * 3f * calm * (1f - cling));
            bodyFrame.localRotation = Quaternion.Slerp(sway * Quaternion.Slerp(baseRot, clingRot, cling), baseRot, deadK);
            stepPhase += Time.deltaTime * (1f + 1.8f * Walk);
            for (int i = 0; i < 8; i++)
            {
                int pair = i % 4; float side = i < 4 ? 1f : -1f;
                float yaw = L(RestPose, SpreadPose, pair, 0, spreadNow);
                float pitch = L(RestPose, SpreadPose, pair, 1, spreadNow);
                float bend = L(RestPose, SpreadPose, pair, 2, spreadNow);
                // flat on the ceiling the legs splay out (before the stepping is added, so they still step)
                yaw = Mathf.Lerp(yaw, ClingPose[pair, 0], cling);
                pitch = Mathf.Lerp(pitch, ClingPose[pair, 1], cling);
                bend = Mathf.Lerp(bend, ClingPose[pair, 2], cling);
                // never still: each leg drifts and flexes on its own beat; while crawling the legs step in two alternating sets
                float ph = (i * 1.9f) + (i % 2 == 0 ? 0f : Mathf.PI * Walk), amp = Mathf.Lerp(1f, 3.2f, Walk) * calm;
                yaw += (Mathf.Sin(stepPhase * 1.1f + ph) * 4f + Mathf.Sin(time * 0.37f + ph * 2.1f) * 3f) * amp;
                pitch += (Mathf.Sin(stepPhase * 0.8f + ph * 1.3f) * 4f + Mathf.Sin(time * 0.23f + ph) * 2f) * amp;
                bend += (Mathf.Sin(stepPhase * 1.3f + ph * 0.7f) * 6f + Mathf.Sin(time * 0.31f + ph * 1.7f) * 3f) * amp;
                bend += 35f * Flinch;
                pitch += 8f * Flinch;
                yaw = Mathf.Lerp(yaw, DeadPose[pair, 0], deadK);
                pitch = Mathf.Lerp(pitch, DeadPose[pair, 1], deadK);
                bend = Mathf.Lerp(bend, DeadPose[pair, 2], deadK);
                Vector3 f = Dir(yaw, pitch, side);
                Vector3 n = pair < 2 ? new Vector3(-side * 0.25f, -0.6f, 0.75f) : new Vector3(-side * 0.2f, -0.3f, 0.9f);   // towards the belly and the head (down)
                Vector3 tb = (f * Mathf.Cos(bend * Mathf.Deg2Rad) + n.normalized * Mathf.Sin(bend * Mathf.Deg2Rad)).normalized;
                hips[i].localRotation = Quaternion.LookRotation(f, Vector3.up);
                knees[i].localRotation = Quaternion.Inverse(hips[i].localRotation) * Quaternion.LookRotation(tb, Vector3.up);
                tip[i] = hips[i].localPosition + f * femLen[i] + tb * tibLen[i];
            }
            UpdateNet(cling, shimmer, dead, time);
        }

        // the net opens between the feet, which Pose has just worked out (tip)
        private void UpdateNet(float cling, float shimmer, bool dead, float time)
        {
            if (net == null) return;
            netShow = Mathf.MoveTowards(netShow, !dead && cling < 0.7f ? 1f : 0f, Time.deltaTime * 5f);   // it opens out and draws in
            net.gameObject.SetActive(netShow > 0.01f);
            if (netShow <= 0.01f || netMesh == null) return;
            // the net's four corners ARE the feet of the two front pairs (legs 0, 4, 1, 5): the mesh is pulled
            // out to them every frame, so the texture stretches as the legs move (Militus 20 Dec)
            Vector3 a = NetPoint(tip[0]), b = NetPoint(tip[4]), c = NetPoint(tip[1]), d = NetPoint(tip[5]);
            float slack = Mathf.Lerp(0.14f, 0.02f, spreadNow);
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    float u = i * 0.5f, v = j * 0.5f;
                    float si = Mathf.Sin(Mathf.PI * u), sj = Mathf.Sin(Mathf.PI * v), w = 0.25f * (si + sj) + 0.5f * si * sj;
                    netV[j * 3 + i] = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(c, d, u), v) + Vector3.down * (slack * w);
                    // the warning shimmer: the silk quivers about 2 cm, all but the four corners the feet hold
                    if (i == 1 || j == 1) netV[j * 3 + i] += Vector3.down * (shimmer * 0.02f * Mathf.Sin(time * 57f + i * 2.1f + j * 3.7f));
                }
            Vector3 mid = Vector3.zero;
            for (int k = 0; k < netV.Length; k++) mid += netV[k] / netV.Length;
            for (int k = 0; k < netV.Length; k++) netV[k] = Vector3.Lerp(mid, netV[k], netShow);
            netMesh.vertices = netV; netMesh.RecalculateNormals(); netMesh.RecalculateBounds();
        }

        private Vector3 NetPoint(Vector3 bodyLocal) { return root.InverseTransformPoint(bodyFrame.TransformPoint(bodyLocal)); }

        // test hook
        internal string NetInfo()
        {
            if (net == null) return "no net";
            MeshRenderer r = net.GetComponent<MeshRenderer>();
            return "net active=" + net.gameObject.activeInHierarchy + " pos=" + net.position.ToString("F2") + " scale=" + net.lossyScale.ToString("F2") + " visible=" + r.isVisible + " mat=" + r.sharedMaterial.name;
        }

        // the spider moves to another spot
        internal void Place(Vector3 pos, float yaw)
        {
            if (root == null) return;
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        internal void Destroy()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
