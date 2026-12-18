// The funnel web spider's nest as the model thread made it (models\funnelweb, funnel_nest.obj + funnel_nest.txt next to the mod's DLL):
// Funnel (silk tent + lining), Rim, Mat (floor web), Lines (trip-lines), Sheet (hangs across the mouth, hinged at the top) and SheetTorn
// (the same sheet with a hole, swapped in after a rescue). Unity axes, origin on the ground at the middle of the front plane, +z out into
// the room. With no files the nest is built from primitives (FunnelWebSpiderAI.Build). Same reader rules as TrapdoorBurrowModel:
// mirrored on X, so the triangle order is reversed.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class FunnelNestModel
    {
        internal const string ObjFile = "funnel_nest.obj", InfoFile = "funnel_nest.txt";

        private sealed class Part { public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>(); }
        private static Dictionary<string, Part> parts;
        private static bool tried;

        internal static Vector3 Hinge = new Vector3(0f, 2.22f, 0.05f);
        internal static float OpenDegrees = 80f;

        // r, g, b, smoothness (the obj names the materials, the file carries no colours). Kept dull: pale silk blows out under a torch.
        private static readonly Dictionary<string, float[]> Looks = new Dictionary<string, float[]>
        {
            { "silk", new[] { 0.55f, 0.52f, 0.45f, 0.25f } }, { "silkdirty", new[] { 0.34f, 0.31f, 0.26f, 0.15f } },
            { "dark", new[] { 0.01f, 0.01f, 0.012f, 0f } }, { "sheet", new[] { 0.45f, 0.43f, 0.37f, 0.1f } },
            { "line", new[] { 0.70f, 0.68f, 0.60f, 0.3f } },
        };
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        internal static bool Ready { get { Load(); return parts != null && parts.ContainsKey("Sheet") && parts.ContainsKey("Funnel"); } }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string path = System.IO.Path.Combine(dir, ObjFile);
                if (!System.IO.File.Exists(path)) { Plugin.Log.LogInfo("Funnel nest model: no " + ObjFile + " next to the mod; using the nest made in code."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                List<Vector3> pos = new List<Vector3>(), nrm = new List<Vector3>();
                Dictionary<string, Part> res = new Dictionary<string, Part>();
                Part cur = null; Dictionary<long, int> map = null; List<int> sub = null;
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    switch (w[0])
                    {
                        case "o": cur = new Part(); res[w[1]] = cur; map = new Dictionary<long, int>(); sub = null; break;
                        case "v": pos.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci))); break;
                        case "vn": nrm.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci))); break;
                        case "usemtl": if (cur != null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(w.Length > 1 ? w[1] : ""); } break;
                        case "f":
                        {
                            if (cur == null) break;
                            if (sub == null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(""); }
                            int[] ids = new int[w.Length - 1];
                            for (int k = 1; k < w.Length; k++)
                            {
                                string[] t = w[k].Split('/');
                                int vi = int.Parse(t[0], ci) - 1;
                                int ni = t.Length > 2 && t[2].Length > 0 ? int.Parse(t[2], ci) - 1 : -1;
                                long key = vi * 1000003L + ni;
                                int id;
                                if (!map.TryGetValue(key, out id)) { id = cur.V.Count; map[key] = id; cur.V.Add(pos[vi]); cur.N.Add(ni >= 0 ? nrm[ni] : Vector3.up); }
                                ids[k - 1] = id;
                            }
                            for (int k = 1; k + 1 < ids.Length; k++) { sub.Add(ids[0]); sub.Add(ids[k + 1]); sub.Add(ids[k]); }
                            break;
                        }
                    }
                }
                string info = System.IO.Path.Combine(dir, InfoFile);
                if (System.IO.File.Exists(info))
                    foreach (string raw in System.IO.File.ReadAllLines(info))
                    {
                        string[] w = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (w.Length == 0 || w[0][0] == '#') continue;
                        if (w[0] == "hinge" && w.Length >= 8) { Hinge = new Vector3(float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)); OpenDegrees = float.Parse(w[7], ci); }
                    }
                parts = res;
                Plugin.Log.LogInfo("Funnel nest model: loaded " + ObjFile + " (" + string.Join(", ", new List<string>(res.Keys).ToArray()) + "; hinge " + Hinge.ToString("F2") + ", opens " + OpenDegrees.ToString("0") + " deg).");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Funnel nest model: could not read it from " + dir + " (" + e.Message + "); using the nest made in code."); }
        }

        private static Material Mat(string name)
        {
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            float[] l; if (!Looks.TryGetValue(name, out l)) l = new[] { 0.4f, 0.37f, 0.3f, 0.15f };
            Shader sh = Shader.Find("HDRP/Lit");
            Material donor = name == "sheet" ? SpiderFadePatch.TransparentDonor() : null;
            m = donor != null ? new Material(donor) : sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            Color c = new Color(l[0], l[1], l[2]);
            m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", l[3]); m.name = "HungToDry_funnelnest_" + name;
            if (donor != null)
            {
                if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", null);
                c.a = SheetAlpha; m.SetColor("_BaseColor", c); m.color = c;
                Plugin.Log.LogInfo("Funnel nest model: the sheet is see-through (the game's '" + donor.name + "' as the base).");
            }
            else if (name == "sheet") Plugin.Log.LogInfo("Funnel nest model: no see-through material in the game; the sheet stays opaque.");
            mats[name] = m;
            return m;
        }

        // How see-through the silk sheet is (0 = invisible, 1 = opaque): the cocoon hanging behind it shows as a silhouette.
        internal static float SheetAlpha = 0.6f;

        // One part as a child of 'parent', its vertices moved by -shift (so the sheet can swing about its hinge).
        // The funnel and the sheets also get every triangle's back face: silk is seen from both sides.
        private static Transform Make(string name, Transform parent, Vector3 shift)
        {
            Part q = parts[name];
            Vector3[] v = new Vector3[q.V.Count];
            for (int i = 0; i < v.Length; i++) v[i] = q.V[i] - shift;
            bool twoSided = name == "Funnel" || name == "Sheet" || name == "SheetTorn";
            Mesh mesh = new Mesh { name = "HungToDry_funnelnest_" + name };
            mesh.vertices = v; mesh.normals = q.N.ToArray();
            mesh.subMeshCount = q.Subs.Count;
            for (int i = 0; i < q.Subs.Count; i++)
            {
                List<int> tris = new List<int>(q.Subs[i]);
                if (twoSided)
                    for (int k = 0; k + 2 < q.Subs[i].Count; k += 3) { tris.Add(q.Subs[i][k]); tris.Add(q.Subs[i][k + 2]); tris.Add(q.Subs[i][k + 1]); }
                mesh.SetTriangles(tris, i);
            }
            mesh.RecalculateBounds();
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material[] ms = new Material[q.Mats.Count];
            for (int i = 0; i < ms.Length; i++) ms[i] = Mat(q.Mats[i]);
            MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms;
            return g.transform;
        }

        // Builds the fixed parts under 'root' and the sheet and the torn sheet under a pivot at the hinge. Returns the pivot; the sheet and the
        // torn sheet are its children "Sheet" and "SheetTorn" (the torn one starts hidden).
        internal static Transform Build(Transform root)
        {
            foreach (string n in parts.Keys)
                if (n != "Sheet" && n != "SheetTorn") Make(n, root, Vector3.zero);
            GameObject pivot = new GameObject("ModelSheetPivot");
            pivot.transform.SetParent(root, false); pivot.transform.localPosition = Hinge;
            foreach (string n in new[] { "Sheet", "SheetTorn" })
            {
                if (!parts.ContainsKey(n)) continue;
                Transform t = Make(n, pivot.transform, Hinge);    // the vertices are relative to the hinge
                if (n == "SheetTorn") t.gameObject.SetActive(false);
            }
            return pivot.transform;
        }
    }
}
