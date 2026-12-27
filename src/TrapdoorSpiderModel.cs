// The trapdoor spider's own model (models\trapdoor, round 17 or later): trapdoor_spider.obj + trapdoor_parts.txt (+ trapdoor_skin.png)
// next to the mod's DLL. One "o" per part with its vertices relative to the part's joint; parts.txt gives each joint (Unity axes, model
// units, ground at y = 0) and its parent, and each material's colour. Same file rules as the tarantula's (TarantulaModel.Load): the
// OBJ is mirrored on X, so vertices and normals are negated and the triangle order reversed.
//
// It is built in its rest pose as a hierarchy of static meshes; TrapdoorSpiderPose turns the joints for every phase.
// With no files the spider wears the placeholder body made of primitives.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrapdoorSpiderModel
    {
        internal const string ObjFile = "trapdoor_spider.obj", PartsFile = "trapdoor_parts.txt";

        private sealed class Part
        {
            public string Name, Parent; public Vector3 Joint, End; public bool HasEnd;
            public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>();
            public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>();
        }
        private struct Look { public Color C; public float Smooth, Metal; }

        private static List<Part> parts;
        private static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static Texture2D skin; private static string skinFile;
        private static bool tried;

        // the feet span the model was drawn at (leg 3's feet, x), used to size it to a wanted span
        internal static float FeetAcross { get; private set; }
        internal static bool Ready { get { Load(); return parts != null; } }

        // The folder the mod's DLL is in, where the model files sit.
        private static string ModDir() { return System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location); }

        private static Vector3 ParseVector(string[] w, int at, IFormatProvider ci)
        {
            return new Vector3(float.Parse(w[at], ci), float.Parse(w[at + 1], ci), float.Parse(w[at + 2], ci));
        }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = ModDir();
                string obj = System.IO.Path.Combine(dir, ObjFile), txt = System.IO.Path.Combine(dir, PartsFile);
                if (!ModAssets.Exists(obj) || !ModAssets.Exists(txt)) { Plugin.Log.LogInfo("Trapdoor spider model: no " + ObjFile + " / " + PartsFile + " next to the mod; it wears the placeholder body."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                List<Part> list = new List<Part>(); Dictionary<string, Part> byName = new Dictionary<string, Part>();
                float minX = 0f, maxX = 0f;
                foreach (string raw in ModAssets.Lines(txt))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0][0] == '#') continue;
                    if (w[0] == "part" && w.Length >= 6)
                    {
                        Part q = new Part { Name = w[1], Parent = w[2], Joint = ParseVector(w, 3, ci) };
                        list.Add(q); byName[q.Name] = q;
                        if (w.Length >= 9) { q.End = ParseVector(w, 6, ci); q.HasEnd = true; }
                        if (w[1].EndsWith("_foot") && q.HasEnd) { minX = Mathf.Min(minX, q.End.x); maxX = Mathf.Max(maxX, q.End.x); }
                    }
                    else if (w[0] == "skin") skinFile = w[1];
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
                parts = list;
                Plugin.Log.LogInfo("Trapdoor spider model: loaded " + list.Count + " parts, " + tris + " triangles, feet " + FeetAcross.ToString("0.00") + " across (skin " + (skinFile ?? "none") + ").");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Trapdoor spider model: could not read it from " + dir + " (" + e.Message + "); it wears the placeholder body."); }
        }

        private static Material Mat(string name)
        {
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            Look l; if (!looks.TryGetValue(name, out l)) l = new Look { C = new Color(0.1f, 0.06f, 0.05f), Smooth = 0.3f };
            Shader sh = Shader.Find("HDRP/Lit");
            m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.name = "HungToDry_trapdoor_spider_" + name;
            m.SetColor("_BaseColor", l.C); m.color = l.C; m.SetFloat("_Smoothness", l.Smooth); m.SetFloat("_Metallic", l.Metal);
            if (skinFile != null)
            {
                if (skin == null)
                {
                    try
                    {
                        string path = System.IO.Path.Combine(ModDir(), skinFile);
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_trapdoor_skin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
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

        // The whole spider in its rest pose, 'scale' metres per model unit, as a child of 'parent'. The root sits on the ground at the model's origin.
        internal static Transform Build(Transform parent, float scale) { TrapdoorSpiderPose unused; return Build(parent, scale, scale, out unused); }

        // 'metresPerUnit': the size it ends up in the world (the caller may scale it again), for the pose.
        internal static Transform Build(Transform parent, float scale, float metresPerUnit, out TrapdoorSpiderPose pose)
        {
            GameObject rootObj = new GameObject("TrapdoorSpiderModel");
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
                    Mesh mesh = new Mesh { name = "HungToDry_trapdoor_" + q.Name };
                    mesh.vertices = q.V.ToArray(); mesh.normals = q.N.ToArray(); mesh.uv = q.UV.ToArray();
                    mesh.subMeshCount = q.Subs.Count;
                    for (int i = 0; i < q.Subs.Count; i++) mesh.SetTriangles(q.Subs[i], i);
                    mesh.RecalculateBounds();
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    Material[] ms = new Material[q.Mats.Count];
                    for (int i = 0; i < ms.Length; i++) ms[i] = Mat(q.Mats[i]);
                    MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms;
                }
                made[q.Name] = g.transform;
            }
            Dictionary<string, Vector3[]> legs = new Dictionary<string, Vector3[]>();
            foreach (Part q in parts)
            {
                Part shin, foot;
                if (!q.Name.EndsWith("_femur")) continue;
                string leg = q.Name.Substring(0, q.Name.Length - "femur".Length);
                if (byName.TryGetValue(leg + "shin", out shin) && byName.TryGetValue(leg + "foot", out foot) && foot.HasEnd)
                    legs[leg] = new[] { q.Joint, shin.Joint, foot.Joint, foot.End };
            }
            pose = new TrapdoorSpiderPose(made, legs, metresPerUnit);
            return rootObj.transform;
        }
    }
}
