// The trapdoor spider's burrow as the model thread made it (models\trapdoor\burrow3: Collar, Tunnel, Hinge, Lid in one OBJ, plus a
// .txt with the hinge point, lid radius and mouth). Read once from trapdoor_lid_burrow.obj / .txt next to the mod's DLL; with no file the
// spider builds its burrow from primitives (TrapdoorSpiderAI.Build). Same reader rules as BurrowModel: positions, normals, one part per
// "o", one submesh per "usemtl", mirrored on X (OBJ is right-handed, Unity left-handed) so the triangle order is reversed.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrapdoorBurrowModel
    {
        internal const string ObjFile = "trapdoor_lid_burrow.obj", InfoFile = "trapdoor_lid_burrow.txt";

        private sealed class Part { public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>(); }
        private static Dictionary<string, Part> parts;
        private static bool tried;

        // From the .txt (the numbers in the file at the time of writing are the defaults).
        internal static Vector3 Hinge = new Vector3(0f, 0.075f, -0.929f);
        internal static float OpenDegrees = 105f, LidRadius = 1.02f, MouthRadius = 1.03f;

        // Colours per material name (the obj names them; the file carries no colours). r, g, b, smoothness.
        private static readonly Dictionary<string, float[]> Looks = new Dictionary<string, float[]>
        {
            { "soil", new[] { 0.20f, 0.14f, 0.09f, 0.05f } }, { "soil2", new[] { 0.33f, 0.26f, 0.18f, 0.05f } },
            { "lidtop", new[] { 0.26f, 0.22f, 0.12f, 0.05f } }, { "lidedge", new[] { 0.17f, 0.13f, 0.08f, 0.05f } },
            { "lidunder", new[] { 0.45f, 0.42f, 0.34f, 0.15f } }, { "silk", new[] { 0.80f, 0.78f, 0.70f, 0.35f } },
            { "dark", new[] { 0.01f, 0.01f, 0.01f, 0f } }, { "moss", new[] { 0.24f, 0.30f, 0.08f, 0.05f } },
            { "leaf", new[] { 0.32f, 0.26f, 0.10f, 0.05f } }, { "leafgrey", new[] { 0.34f, 0.33f, 0.26f, 0.05f } },
            { "twig", new[] { 0.20f, 0.14f, 0.08f, 0.05f } },
        };
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        internal static bool Ready { get { Load(); return parts != null && parts.ContainsKey("Lid") && parts.ContainsKey("Collar"); } }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string dir = "?";
            try
            {
                dir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string path = System.IO.Path.Combine(dir, ObjFile);
                if (!System.IO.File.Exists(path)) { Plugin.Log.LogInfo("Trapdoor burrow model: no " + ObjFile + " next to the mod; using the burrow made in code."); return; }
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
                        else if (w[0] == "lid_radius" && w.Length >= 2) LidRadius = float.Parse(w[1], ci);
                        else if (w[0] == "mouth" && w.Length >= 8) MouthRadius = float.Parse(w[7], ci);
                    }
                parts = res;
                Plugin.Log.LogInfo("Trapdoor burrow model: loaded " + ObjFile + " (" + string.Join(", ", new List<string>(res.Keys).ToArray()) + "; lid radius " + LidRadius.ToString("0.00") + ", hinge " + Hinge.ToString("F2") + ").");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Trapdoor burrow model: could not read it from " + dir + " (" + e.Message + "); using the burrow made in code."); }
        }

        private static Material Mat(string name)
        {
            Material m;
            if (mats.TryGetValue(name, out m) && m != null) return m;
            float[] l; if (!Looks.TryGetValue(name, out l)) l = new[] { 0.3f, 0.25f, 0.15f, 0.05f };
            Shader sh = Shader.Find("HDRP/Lit");
            m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            Color c = new Color(l[0], l[1], l[2]);
            m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", l[3]); m.name = "HungToDry_trapdoor_" + name;
            mats[name] = m;
            return m;
        }

        // One part as a child of 'parent', its vertices moved by 'shift' (the lid is built around its hinge so it can swing about it).
        private static Transform Make(string name, Transform parent, Vector3 shift)
        {
            Part q = parts[name];
            Vector3[] v = new Vector3[q.V.Count];
            for (int i = 0; i < v.Length; i++) v[i] = q.V[i] - shift;
            Mesh mesh = new Mesh { name = "HungToDry_trapdoor_" + name };
            mesh.vertices = v; mesh.normals = q.N.ToArray();
            mesh.subMeshCount = q.Subs.Count;
            for (int i = 0; i < q.Subs.Count; i++)
            {
                List<int> tris = q.Subs[i];
                if (name == "Tunnel")   // seen from inside the tube it must show too: add every triangle the other way round
                {
                    tris = new List<int>(tris);
                    for (int k = 0; k + 2 < q.Subs[i].Count; k += 3) { tris.Add(q.Subs[i][k]); tris.Add(q.Subs[i][k + 2]); tris.Add(q.Subs[i][k + 1]); }
                }
                mesh.SetTriangles(tris, i);
            }
            mesh.RecalculateBounds();
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = shift;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material[] ms = new Material[q.Mats.Count];
            for (int i = 0; i < ms.Length; i++) ms[i] = Mat(q.Mats[i]);
            MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms;
            return g.transform;
        }

        // Builds every part under 'root' (collar, tunnel and hinge fixed; the lid under a pivot at the hinge point) and returns the pivot.
        internal static Transform Build(Transform root)
        {
            foreach (string n in parts.Keys)
                if (n != "Lid") Make(n, root, Vector3.zero);
            GameObject pivot = new GameObject("LidPivot");
            pivot.transform.SetParent(root, false); pivot.transform.localPosition = Hinge;
            Make("Lid", pivot.transform, Hinge);
            // (Make puts the lid's object at +Hinge under the pivot; its vertices are relative to the hinge, so cancel that)
            pivot.transform.Find("Lid").localPosition = Vector3.zero;
            return pivot.transform;
        }
    }
}
