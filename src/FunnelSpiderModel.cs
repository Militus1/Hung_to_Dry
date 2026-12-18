// The funnel web spider's own model (modelsunnelweb, v1, a copy of TrapdoorSpiderModel with its own file names): funnel_spider.obj + funnel_parts.txt (+ funnel_skin.png)
// next to the mod's DLL. One "o" per part with its vertices relative to the part's joint; parts.txt gives each joint (Unity axes, model
// units, ground at y = 0) and its parent, and each material's colour. Same file rules as the tarantula's (TarantulaModel.Load): the
// OBJ is mirrored on X, so vertices and normals are negated and the triangle order reversed.
//
// It is drawn in its rest pose as a hierarchy of static meshes: the trapdoor spider never walks, it only sits and lunges, and the
// whole body moves as one (TrapdoorSpiderAI.Visuals). Posing the legs for the strike and the grab is stage 4. With no files the spider
// wears the placeholder body made of primitives.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class FunnelSpiderModel
    {
        internal const string ObjFile = "funnel_spider.obj", PartsFile = "funnel_parts.txt";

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

        // the feet span the model was drawn at (leg 3's feet, x), used to size it to a wanted span
        internal static float FeetAcross { get; private set; }
        // how high the highest joint of the legs stands above the ground, in model units (the knees)
        internal static float KneeHeight { get; private set; }

        internal static bool Ready { get { Load(); return parts != null; } }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string obj = System.IO.Path.Combine(dir, ObjFile), txt = System.IO.Path.Combine(dir, PartsFile);
                if (!System.IO.File.Exists(obj) || !System.IO.File.Exists(txt)) { Plugin.Log.LogInfo("Funnel web spider model: no " + ObjFile + " / " + PartsFile + " next to the mod; it wears the placeholder body."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                List<Part> list = new List<Part>(); Dictionary<string, Part> byName = new Dictionary<string, Part>();
                float minX = 0f, maxX = 0f;
                foreach (string raw in System.IO.File.ReadAllLines(txt))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0][0] == '#') continue;
                    if (w[0] == "part" && w.Length >= 6)
                    {
                        Part q = new Part { Name = w[1], Parent = w[2], Joint = new Vector3(float.Parse(w[3], ci), float.Parse(w[4], ci), float.Parse(w[5], ci)) };
                        list.Add(q); byName[q.Name] = q;
                        if (w[1].EndsWith("_foot") && w.Length >= 9) { float x = float.Parse(w[6], ci); minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
                        if (w[1].EndsWith("_femur") && w.Length >= 9) KneeHeight = Mathf.Max(KneeHeight, float.Parse(w[7], ci));
                    }
                    else if (w[0] == "skin") skinFile = w[1];
                    else if (w[0] == "material" && w.Length >= 7)
                        looks[w[1]] = new Look { C = new Color(float.Parse(w[2], ci), float.Parse(w[3], ci), float.Parse(w[4], ci), 1f), Smooth = float.Parse(w[5], ci), Metal = float.Parse(w[6], ci) };
                }
                FeetAcross = Mathf.Max(0.5f, maxX - minX);
                List<Vector3> pos = new List<Vector3>(), nrm = new List<Vector3>(); List<Vector2> tex = new List<Vector2>();
                Part cur = null; Dictionary<long, int> map = null; List<int> sub = null;
                foreach (string raw in System.IO.File.ReadAllLines(obj))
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
                Plugin.Log.LogInfo("Funnel web spider model: loaded " + list.Count + " parts, " + tris + " triangles, feet " + FeetAcross.ToString("0.00") + " across (skin " + (skinFile ?? "none") + ").");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Funnel web spider model: could not read it from " + dir + " (" + e.Message + "); it wears the placeholder body."); }
        }

        private static Material Mat(string name)
        {
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            Look l; if (!looks.TryGetValue(name, out l)) l = new Look { C = new Color(0.1f, 0.06f, 0.05f), Smooth = 0.3f };
            Shader sh = Shader.Find("HDRP/Lit");
            m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.name = "HungToDry_funnel_spider_" + name;
            m.SetColor("_BaseColor", l.C); m.color = l.C; m.SetFloat("_Smoothness", l.Smooth); m.SetFloat("_Metallic", l.Metal);
            if (skinFile != null)
            {
                if (skin == null)
                {
                    try
                    {
                        string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), skinFile);
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_funnel_skin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                        if (System.IO.File.Exists(path) && ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(path), false)) skin = t;
                    }
                    catch (Exception) { }
                }
                // the skin picture carries every colour (a swatch per material), so it replaces the flat colour
                if (skin != null) { m.SetTexture("_BaseColorMap", skin); m.SetColor("_BaseColor", Color.white); m.color = Color.white; }
            }
            mats[name] = m;
            return m;
        }

        // The whole spider in its rest pose, 'scale' metres per model unit, as a child of 'parent'. The root sits on the ground at the model's origin.
        internal static Transform Build(Transform parent, float scale)
        {
            GameObject rootObj = new GameObject("FunnelSpiderModel");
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
                    Mesh mesh = new Mesh { name = "HungToDry_funnel_" + q.Name };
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
            return rootObj.transform;
        }
    }
}
