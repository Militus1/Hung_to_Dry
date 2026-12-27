// The burrowing tarantula's model (tarantula_spider.obj + tarantula_parts.txt, made by models	arantula\make_tarantula.py).
// A copy of JumperModel's loader and merged-mesh builder (Plugin.cs), so the two creatures can change apart: the same file format,
// one rigid bone per part, colours from a small palette picture. The material is borrowed from the game's bunker spider.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TarantulaModel
    {
        private sealed class Part { public Vector3 End; public bool HasEnd; public string Name, Parent; public Vector3 Joint; public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<Vector2> UV = new List<Vector2>(); public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>(); }
        private struct Mat { public Color C; public float Smooth, Glow; }   // jumper_parts.txt also has metal and glow columns: not used by the merged model
        private static List<Part> parts;
        private static Dictionary<string, Mat> mats;
        // Painted skin and fur (7 Dec 2026). tarantula_parts.txt may name a picture ("skin tarantula_skin.png") that is laid over the model
        // by the OBJ's own texture coordinates (vt) in place of the palette colours, and fur materials ("fur <material> <length>"): faces
        // of those materials grow fur, drawn as "shell" layers pushed out along the normals. The picture's alpha is the strand height
        // (1 at a strand's centre), so each layer further out is clipped at a higher alpha and every strand thins to a tip.
        private static string skinFile; private static bool hasUV;
        private static readonly Dictionary<string, float> furLen = new Dictionary<string, float>();
        private static Texture2D skinTex;
        // Hair cards (7 Dec 2026): "card <material> <picture>" in tarantula_parts.txt. Faces of that material are flat strips painted with
        // clumps of strands: drawn from both sides, clipped by their own picture's alpha at CardCut, coloured by its RGB, no fur layers.
        private static readonly List<string> cardMats = new List<string>();   // every card material; each one's own colour multiplies the picture
        private static string cardFile; private static Texture2D cardTex;
        internal static float CardCut = 0.5f;
        // Eyes that follow (Militus, 7 Dec 2026: "darken the outer ring of the eyes and make the red parts move in sync together and track
        // their target"). The model's eyeballs are dark; tarantula_parts.txt gives each one's centre and radius ("eye cx cy cz r [fx fy
        // fz]", model space, optional facing). The game draws the red glowing part itself, a cap just above each ball's surface, and
        // turns all the caps about their own eye centres by the same angle toward the nearest crew member.
        internal struct Eye { public Vector3 C, F; public float R; public bool HasF; }
        internal static readonly List<Eye> eyes = new List<Eye>();
        internal static float pupilPart = 0.4f;        // the cap's half-angle, as a part of a quarter turn (0.4 = 36 degrees; at 0.6 the dark ring was a hairline)
        private static Mesh capMesh; private static Material pupilMat;
        private static Mesh Cap()
        {
            if (capMesh != null) return capMesh;
            const int rings = 6, segs = 20; float half = pupilPart * 90f * Mathf.Deg2Rad;
            var v = new List<Vector3>(); var t = new List<int>();
            v.Add(Vector3.forward);
            for (int i = 1; i <= rings; i++)
            {
                float th = half * i / rings;
                for (int j = 0; j < segs; j++) { float ph = 2f * Mathf.PI * j / segs; v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th))); }
            }
            for (int j = 0; j < segs; j++) { t.Add(0); t.Add(1 + j); t.Add(1 + (j + 1) % segs); }
            for (int i = 1; i < rings; i++) for (int j = 0; j < segs; j++)
                {
                    int a0 = 1 + (i - 1) * segs + j, a1 = 1 + (i - 1) * segs + (j + 1) % segs, b0 = a0 + segs, b1 = a1 + segs;
                    t.Add(a0); t.Add(b0); t.Add(b1); t.Add(a0); t.Add(b1); t.Add(a1);
                }
            capMesh = new Mesh { name = "HungToDry_tarantula_pupil" };
            capMesh.SetVertices(v); capMesh.SetNormals(v); capMesh.SetTriangles(t, 0); capMesh.RecalculateBounds();
            return capMesh;
        }
        private static Material PupilMat()
        {
            if (pupilMat != null || mergedMats == null || mergedMats.Length < 3 || mergedMats[2] == null) return pupilMat;
            pupilMat = new Material(mergedMats[2]) { name = "HungToDry_tarantula_pupil" };
            foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                try { if (pupilMat.HasProperty(tex)) pupilMat.SetTexture(tex, null); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            Color c = new Color(0.36f, 0.02f, 0.02f, 1f);
            foreach (KeyValuePair<string, Mat> kv in mats) if (kv.Value.Glow > 0f) { c = kv.Value.C; break; }
            if (pupilMat.HasProperty("_BaseColor")) pupilMat.SetColor("_BaseColor", c);
            return pupilMat;
        }

        // Where a part's joint is, model space.
        internal static bool JointOf(string name, out Vector3 joint)
        {
            joint = Vector3.zero;
            if (parts != null) foreach (Part q in parts) if (q.Name == name) { joint = q.Joint; return true; }
            return false;
        }

        // The box round a part's vertices, model space (for the dead spider's ragdoll).
        internal static bool BoundsOf(string name, out Bounds box)
        {
            box = new Bounds();
            if (parts != null) foreach (Part q in parts) if (q.Name == name && q.V.Count > 0)
                {
                    box = new Bounds(q.V[0] + q.Joint, Vector3.zero);   // (the vertices are stored relative to the part's joint)
                    foreach (Vector3 v in q.V) box.Encapsulate(v + q.Joint);
                    return true;
                }
            return false;
        }

        // Where a part's far end is (the shin's end is the foot), model space.
        internal static bool EndOf(string name, out Vector3 end)
        {
            end = Vector3.zero;
            if (parts != null) foreach (Part q in parts) if (q.Name == name && q.HasEnd) { end = q.End; return true; }
            return false;
        }

        private static string Load()
        {
            if (parts != null) return null;
            string dir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            string obj = System.IO.Path.Combine(dir, "tarantula_spider.obj"), txt = System.IO.Path.Combine(dir, "tarantula_parts.txt");
            if (!ModAssets.Exists(obj) || !ModAssets.Exists(txt)) return "model files not found next to the mod";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var list = new List<Part>(); var byName = new Dictionary<string, Part>(); var mm = new Dictionary<string, Mat>();
            foreach (string raw in ModAssets.Lines(txt))
            {
                string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2 || w[0] == "#") continue;
                if (w[0] == "part") { Part q = new Part { Name = w[1], Parent = w[2], Joint = new Vector3(float.Parse(w[3], ci), float.Parse(w[4], ci), float.Parse(w[5], ci)) }; if (w.Length > 8) { q.End = new Vector3(float.Parse(w[6], ci), float.Parse(w[7], ci), float.Parse(w[8], ci)); q.HasEnd = true; } list.Add(q); byName[q.Name] = q; }
                else if (w[0] == "skin") skinFile = w[1];
                else if (w[0] == "card" && w.Length > 2) { if (!cardMats.Contains(w[1])) cardMats.Add(w[1]); cardFile = w[2]; }   // (one picture for all of them)
                else if (w[0] == "fur" && w.Length > 2) furLen[w[1]] = float.Parse(w[2], ci);
                else if (w[0] == "eye" && w.Length > 4)
                {
                    Eye e = new Eye { C = new Vector3(float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)), R = float.Parse(w[4], ci) };
                    if (w.Length > 7) { e.F = new Vector3(float.Parse(w[5], ci), float.Parse(w[6], ci), float.Parse(w[7], ci)); e.HasF = e.F.sqrMagnitude > 0.0001f; }
                    eyes.Add(e);
                }
                else if (w[0] == "pupil") pupilPart = Mathf.Clamp(float.Parse(w[1], ci), 0.15f, 0.9f);
                else if (w[0] == "material") mm[w[1]] = new Mat { C = new Color(float.Parse(w[2], ci), float.Parse(w[3], ci), float.Parse(w[4], ci), 1f), Smooth = float.Parse(w[5], ci), Glow = w.Length > 7 ? float.Parse(w[7], ci) : 0f };
            }
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var tex = new List<Vector2>();
            Part cur = null; Dictionary<(int, long), int> map = null; List<int> sub = null;
            foreach (string raw in ModAssets.Lines(obj))
            {
                string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2) continue;
                if (w[0] == "v") pos.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                else if (w[0] == "vt") tex.Add(new Vector2(float.Parse(w[1], ci), float.Parse(w[2], ci)));
                else if (w[0] == "vn") nrm.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                else if (w[0] == "o") { byName.TryGetValue(w[1], out cur); map = new Dictionary<(int, long), int>(); sub = null; }
                else if (w[0] == "usemtl" && cur != null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(w[1]); }
                else if (w[0] == "f" && cur != null && sub != null)
                {
                    int[] ids = new int[w.Length - 1];
                    for (int k = 1; k < w.Length; k++)
                    {
                        string[] t = w[k].Split('/');
                        int vi = int.Parse(t[0], ci) - 1, ni = int.Parse(t[2], ci) - 1, ti = t[1].Length > 0 ? int.Parse(t[1], ci) - 1 : -1;
                        // one vertex for every corner that has the same place, normal and texture spot BY VALUE: the fur export gives every
                        // face corner its own vn and vt numbers, which made three vertices a triangle (170 000 for 16 000 triangles)
                        Vector3 nn = nrm[ni]; Vector2 tt = ti >= 0 ? tex[ti] : Vector2.zero;
                        long nk = (long)Mathf.RoundToInt(nn.x * 500f) + 512L + (((long)Mathf.RoundToInt(nn.y * 500f) + 512L) << 10) + (((long)Mathf.RoundToInt(nn.z * 500f) + 512L) << 20);
                        long tk = (long)Mathf.RoundToInt(Mathf.Repeat(tt.x, 1f) * 8191f) + ((long)Mathf.RoundToInt(Mathf.Repeat(tt.y, 1f) * 8191f) << 13);
                        var key = (vi, (nk << 26) | tk); int id;   // nk is 30 bits and tk 26, so they pack into one long with no overlap; the vertex number stays apart
                        if (!map.TryGetValue(key, out id)) { id = cur.V.Count; map[key] = id; cur.V.Add(pos[vi]); cur.N.Add(nrm[ni]); cur.UV.Add(ti >= 0 ? tex[ti] : Vector2.zero); }
                        ids[k - 1] = id;
                    }
                    for (int k = 1; k + 1 < ids.Length; k++) { sub.Add(ids[0]); sub.Add(ids[k + 1]); sub.Add(ids[k]); }   // mirrored: reverse
                }
            }
            int tris = 0;
            foreach (Part q in list) foreach (List<int> sm in q.Subs) tris += sm.Count / 3;
            parts = list; mats = mm; hasUV = tex.Count > 0;
            Plugin.Log.LogInfo("Tarantula model: loaded " + list.Count + " parts, " + mm.Count + " materials, " + tris + " triangles.");
            return null;
        }

        // Drawn as ONE skinned mesh with every part as a bone and the colours looked up in a tiny palette picture, so a jumper costs two draws
        // (dull and glossy) instead of one for every colour of every part (frame drops when looked at).
        private static Mesh merged;                 // the mesh of the fur depth in use now (one of meshes)
        private static Material[] mergedMats;       // its materials: dull, gloss, glint, then one for every fur layer
        private static Material[] baseMats;
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        private static readonly Dictionary<int, Material[]> matSets = new Dictionary<int, Material[]>();

        // The painted skin, read once. Null: no picture named, not found, no texture coordinates in the OBJ, or it would not load.
        private static Texture2D Skin()
        {
            if (skinTex != null || skinFile == null || !hasUV) return skinTex;
            string file = skinFile; skinFile = null;                 // one try
            try
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), file);
                if (!ModAssets.Exists(path)) { Plugin.Log.LogInfo("Tarantula model: skin picture " + file + " not found next to the mod; using the palette colours."); return null; }
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_tarantula_skin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                if (!ImageConversion.LoadImage(t, ModAssets.Bytes(path), false)) { Plugin.Log.LogInfo("Tarantula model: could not read " + file + "; using the palette colours."); return null; }
                skinTex = t;
                Plugin.Log.LogInfo("Tarantula model: painted skin " + file + " loaded (" + t.width + " x " + t.height + "), " + furLen.Count + " fur materials.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Tarantula model: skin picture failed (" + e.Message + "); using the palette colours."); }
            return skinTex;
        }

        private static Texture2D Cards()
        {
            if (cardTex != null || cardFile == null || !hasUV) return cardTex;
            string file = cardFile; cardFile = null;                 // one try
            try
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), file);
                if (!ModAssets.Exists(path)) { Plugin.Log.LogInfo("Tarantula model: hair card picture " + file + " not found next to the mod; the hair strips are not drawn."); return null; }
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_tarantula_cards", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, mipMapBias = -0.5f };
                if (!ImageConversion.LoadImage(t, ModAssets.Bytes(path), false)) { Plugin.Log.LogInfo("Tarantula model: could not read " + file + "; the hair strips are not drawn."); return null; }
                cardTex = t;
                Plugin.Log.LogInfo("Tarantula model: hair card picture " + file + " loaded (" + t.width + " x " + t.height + ").");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Tarantula model: hair card picture failed (" + e.Message + ")."); }
            return cardTex;
        }

        // How many fur layers today, and how long the fur is (a share of the model's own lengths). A snowy moon (the game's own flag for
        // snow footprints: Rend, Dine, Titan and other mods' snowy moons) is cold: thick fur. Anywhere else: thin, shorter fur. The level
        // is the same on every game, so the host and a joiner pick alike with nothing to send.
        internal static bool ColdMoon()
        {
            StartOfRound sor = StartOfRound.Instance;
            return sor != null && sor.currentLevel != null && sor.currentLevel.levelIncludesSnowFootprints;
        }
        // Snowy moons: the hair strips are longer and a share of them is doubled by a copy turned round its own length, so the coat looks
        // fuller and shaggier, not only more shell layers. Warm moons: nothing changes. (Militus 15 Dec: "longer/denser hair cards on snow moons".)
        private static void ColdCards(out float longer, out float extra)
        {
            longer = 1f; extra = 0f;
            if (!ColdMoon()) return;
            longer = Mathf.Clamp(Plugin.TarantulaColdHairLength.Value, 1f, 3f);
            extra = Mathf.Clamp(Plugin.TarantulaColdHairExtra.Value, 0f, 1f);
        }
        private static void FattenCards(List<int> tris, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<BoneWeight> bw, float longer, float extra)
        {
            // A strip is 4 vertices of its own (2 on the root edge, uv.y 0, and 2 on the tip edge, uv.y 1) in 2 triangles: group by shared vertices.
            var groupOf = new Dictionary<int, int>(); var groups = new List<List<int>>();
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int g = -1;
                for (int k = 0; k < 3 && g < 0; k++)
                    if (groupOf.TryGetValue(tris[t + k], out int known)) g = known;
                if (g < 0) { g = groups.Count; groups.Add(new List<int>()); }
                for (int k = 0; k < 3; k++)
                    if (groupOf.TryAdd(tris[t + k], g)) groups[g].Add(tris[t + k]);
            }
            int made = 0, copies = 0, copyPercent = Mathf.RoundToInt(extra * 100f);
            for (int g = 0; g < groups.Count; g++)
            {
                List<int> ids = groups[g];
                if (ids.Count != 4) continue;
                Vector3 root = Vector3.zero, tip = Vector3.zero; int rootCount = 0;
                foreach (int id in ids)
                {
                    if (uv[id].y < 0.5f) { root += v[id]; rootCount++; }
                    else tip += v[id];
                }
                if (rootCount != 2) continue;
                root /= 2f; tip /= 2f;
                Vector3 axis = tip - root;
                foreach (int id in ids) if (uv[id].y >= 0.5f) v[id] += axis * (longer - 1f);
                made++;
                if (g * 37 % 100 >= copyPercent) continue;   // (every strip has the same chance, spread evenly over the coat)
                Quaternion turn = Quaternion.AngleAxis(70f, axis.normalized);
                int first = v.Count;
                foreach (int id in ids) { v.Add(root + turn * (v[id] - root)); n.Add(turn * n[id]); uv.Add(uv[id]); bw.Add(bw[id]); }
                ids.AddRange(new[] { first, first + 1, first + 2, first + 3 });   // a copied strip's group: its own 4 vertices, then the copy's 4 in the same order
                copies++;
            }
            // triangles of the copies: same winding as the strip they copy
            int total = tris.Count;
            for (int t = 0; t + 2 < total; t += 3)
            {
                List<int> ids = groups[groupOf[tris[t]]];
                if (ids.Count != 8) continue;
                for (int k = 0; k < 3; k++) tris.Add(ids[4 + ids.IndexOf(tris[t + k])]);
            }
            Plugin.Log.LogInfo("[HtD coldfur] hair strips lengthened x" + longer.ToString("0.00") + " on " + made + " strips, " + copies + " turned copies added.");
        }
        private static int FurLayers(out float length)
        {
            bool cold = ColdMoon();
            length = cold ? 1f : Mathf.Clamp(Plugin.TarantulaFurWarmLength.Value, 0.1f, 1f);
            if (Skin() == null || furLen.Count == 0) return 0;
            return Mathf.Clamp(cold ? Plugin.TarantulaFurLayersCold.Value : Plugin.TarantulaFurLayersWarm.Value, 0, 24);
        }

        // Shading painted into the palette picture: it is ShadeRows high, each colour's column running from ShadeLo to ShadeHi of itself.
        // A vertex picks its height from which way it faces (tops lit, undersides darker) and a little noise, so the fur is mottled and
        // graded instead of one flat colour. The eyes are not mottled; their glints glow so the face still reads in shade.
        internal static float ShadeLo = 0.62f, ShadeHi = 1.28f, GlintGlow = 0.9f, EyeLift = 1f;
        internal static float FurCutLo = 0.08f, FurCutHi = 0.92f;     // the alpha a fur layer is clipped at: innermost to outermost
        internal static float HairShade = 0.62f;                     // the hairs, as a share of their colour (they popped out as bright specks)
        private const int ShadeRows = 32;
        private static Texture2D palette; private static List<string> paletteNames;

        private static void PaintPalette()
        {
            if (palette == null) return;
            for (int i = 0; i < paletteNames.Count; i++)
            {
                Color c = mats[paletteNames[i]].C;
                if (paletteNames[i] == "eye") c = Color.Lerp(c, new Color(0.09f, 0.10f, 0.17f), Mathf.Clamp01(EyeLift));
                if (paletteNames[i].StartsWith("hair")) c *= HairShade;
                for (int j = 0; j < ShadeRows; j++)
                {
                    float k = Mathf.Lerp(ShadeLo, ShadeHi, j / (ShadeRows - 1f));
                    palette.SetPixel(i, j, new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f));
                }
            }
            palette.Apply();
        }

        private static float ShadeAt(string colour, Vector3 p, Vector3 normal)
        {
            // the row that leaves a colour as it is, for what should not vary
            float plain = (1f - 0.62f) / (1.28f - 0.62f);
            if (colour.StartsWith("eye")) return plain;
            float coarse = Mathf.PerlinNoise(p.x * 6.3f + p.y * 2.1f + 11.7f, p.z * 6.3f - p.y * 3.4f + 4.2f);
            float fine = Mathf.PerlinNoise(p.x * 17f - p.z * 5f + 31.3f, p.y * 17f + p.z * 9f + 7.9f);
            return Mathf.Clamp01(0.55f + 0.30f * normal.y + (coarse - 0.5f) * 0.75f + (fine - 0.5f) * 0.45f);
        }

        // (re)paints the palette and sets the glow of the eye glints
        private static bool glowLogged;
        private static void Reshade()
        {
            PaintPalette();
            if (mergedMats != null && mergedMats.Length > 2 && mergedMats[2] != null && mergedMats[2].HasProperty("_EmissiveColor"))
            {
                // a material with a glow value in tarantula_parts.txt (the eyes) glows in its own colour, that strong; else the old pale glint
                Color glow = new Color(0.9f, 0.95f, 1f) * GlintGlow;
                foreach (KeyValuePair<string, Mat> kv in mats) if (kv.Value.Glow > 0f) { glow = kv.Value.C.linear * kv.Value.Glow; break; }
                mergedMats[2].SetColor("_EmissiveColor", glow); if (pupilMat != null) pupilMat.SetColor("_EmissiveColor", glow);
                if (!glowLogged) { glowLogged = true; Plugin.Log.LogInfo("Tarantula model: eye glow _EmissiveColor = " + mergedMats[2].GetColor("_EmissiveColor") + " (keyword _EMISSIVE_COLOR_MAP " + mergedMats[2].IsKeywordEnabled("_EMISSIVE_COLOR_MAP") + ", exposure weight " + (mergedMats[2].HasProperty("_EmissiveExposureWeight") ? mergedMats[2].GetFloat("_EmissiveExposureWeight").ToString() : "?") + ")."); }
            }
        }

        private static void BuildMerged(Material template)
        {
            float furLength; int layers = FurLayers(out furLength);
            float cardLong, cardExtra; ColdCards(out cardLong, out cardExtra);
            int meshKey = layers * 1000 + Mathf.RoundToInt(furLength * 100f);
            if (ColdMoon()) meshKey += 100000 * (1 + Mathf.RoundToInt(cardLong * 10f)) + 10000000 * Mathf.RoundToInt(cardExtra * 100f);
            Texture2D skin = Skin(); Texture2D cardPic = Cards();
            if (meshes.TryGetValue(meshKey, out merged)) { mergedMats = matSets[meshKey]; return; }
            List<string> names = new List<string>(mats.Keys); names.Sort(StringComparer.Ordinal);
            Texture2D pal = new Texture2D(names.Count, ShadeRows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "HungToDry_tarantula_palette" };
            palette = pal; paletteNames = names; PaintPalette();
            var cards = new List<List<int>>(); foreach (string cm in cardMats) cards.Add(new List<int>());   // the hair strips' triangles, by card material
            var furV = new List<int>(); var furL = new List<float>(); var furTri = new List<int>();   // fur: vertex, its fur length, triangles
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var bw = new List<BoneWeight>();
            var dull = new List<int>(); var gloss = new List<int>(); var glint = new List<int>(); var binds = new Matrix4x4[parts.Count];
            for (int b = 0; b < parts.Count; b++)
            {
                Part q = parts[b]; binds[b] = Matrix4x4.Translate(-q.Joint);
                var map = new Dictionary<long, int>();
                for (int sm = 0; sm < q.Subs.Count; sm++)
                {
                    int ci = names.IndexOf(q.Mats[sm]); Mat d = mats[q.Mats[sm]];
                    int cardN = cardMats.IndexOf(q.Mats[sm]); bool isCard = cardN >= 0;
                    if (isCard && cardPic == null) continue;          // no picture: the strips would be solid slabs, so they are left out
                    List<int> into = isCard ? cards[cardN] : q.Mats[sm] == "eye_glint" || d.Glow > 0f ? glint : d.Smooth >= 0.65f ? gloss : dull;
                    foreach (int old in q.Subs[sm])
                    {
                        long key = old * 64L + ci; int id;
                        if (!map.TryGetValue(key, out id))
                        {
                            id = v.Count; map[key] = id;
                            v.Add(q.V[old] + q.Joint); n.Add(q.N[old]);
                            uv.Add(skin != null || isCard ? q.UV[old] : new Vector2((ci + 0.5f) / names.Count, (ShadeAt(q.Mats[sm], q.V[old] + q.Joint, q.N[old]) * (ShadeRows - 1) + 0.5f) / ShadeRows));
                            bw.Add(new BoneWeight { boneIndex0 = b, weight0 = 1f });
                            float fl;
                            if (layers > 0 && furLen.TryGetValue(q.Mats[sm], out fl)) { furV.Add(id); furL.Add(fl); }
                        }
                        into.Add(id);
                        if (layers > 0 && furLen.ContainsKey(q.Mats[sm])) furTri.Add(id);
                    }
                }
            }
            if (cardLong > 1f || cardExtra > 0f)
                foreach (List<int> cardTri in cards) FattenCards(cardTri, v, n, uv, bw, cardLong, cardExtra);
            // the fur: every layer is the fur faces again, pushed out along their normals
            var shells = new List<List<int>>();
            if (layers > 0 && furV.Count > 0)
            {
                var slot = new Dictionary<int, int>();
                for (int i = 0; i < furV.Count; i++) slot[furV[i]] = i;
                for (int l = 1; l <= layers; l++)
                {
                    int first = v.Count;
                    for (int i = 0; i < furV.Count; i++)
                    {
                        int src = furV[i];
                        v.Add(v[src] + n[src] * (furL[i] * furLength * l / layers)); n.Add(n[src]); uv.Add(uv[src]); bw.Add(bw[src]);
                    }
                    var tri = new List<int>(furTri.Count);
                    foreach (int id in furTri) tri.Add(first + slot[id]);
                    shells.Add(tri);
                }
            }
            Mesh m = new Mesh { name = "HungToDry_tarantula" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;   // past about 65 535 vertices a mesh needs 32-bit indices
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.boneWeights = bw.ToArray(); m.bindposes = binds;
            int cardAt = 3 + shells.Count, cardTris = 0;
            m.subMeshCount = cardAt + cards.Count; m.SetTriangles(dull, 0); m.SetTriangles(gloss, 1); m.SetTriangles(glint, 2);
            for (int l = 0; l < shells.Count; l++) m.SetTriangles(shells[l], 3 + l);
            for (int c = 0; c < cards.Count; c++) { m.SetTriangles(cards[c], cardAt + c); cardTris += cards[c].Count / 3; }
            m.RecalculateBounds();
            merged = m;
            mergedMats = new Material[cardAt + cards.Count];
            for (int i = 0; i < mergedMats.Length; i++)
            {
                if (i < 3 && baseMats != null) { mergedMats[i] = baseMats[i]; continue; }
                bool card = i >= cardAt;
                Texture pal2 = card ? (Texture)cardPic : skin != null ? (Texture)skin : pal;
                Material mm = template != null ? new Material(template) : new Material(Shader.Find("HDRP/Lit"));
                mm.name = i == 0 ? "HungToDry_tarantula_dull" : i == 1 ? "HungToDry_tarantula_gloss" : i == 2 ? "HungToDry_tarantula_glint" : card ? "HungToDry_tarantula_" + cardMats[i - cardAt] : "HungToDry_tarantula_fur" + (i - 2);
                foreach (string tex in new[] { "_NormalMap", "_MaskMap", "_EmissiveColorMap", "_DetailMap" })
                    try { if (mm.HasProperty(tex)) mm.SetTexture(tex, null); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                // their switches go off too: with _MASKMAP left on and no picture, the shader reads a blank one and the spider turns to black metal
                foreach (string key in new[] { "_MASKMAP", "_NORMALMAP", "_NORMALMAP_TANGENT_SPACE", "_EMISSIVE_COLOR_MAP", "_DETAIL_MAP" })
                    mm.DisableKeyword(key);
                foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                    try { if (mm.HasProperty(tex)) { mm.SetTexture(tex, pal2); mm.SetTextureScale(tex, Vector2.one); mm.SetTextureOffset(tex, Vector2.zero); } } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                if (mm.HasProperty("_BaseColor")) mm.SetColor("_BaseColor", Color.white);
                if (mm.HasProperty("_Smoothness")) mm.SetFloat("_Smoothness", i > 2 ? 0.05f : i == 0 ? 0.25f : 0.9f);
                if (mm.HasProperty("_Metallic")) mm.SetFloat("_Metallic", i == 0 || i > 2 ? 0f : 0.1f);
                if (mm.HasProperty("_EmissiveColor")) mm.SetColor("_EmissiveColor", Color.black);
                if (card)
                {
                    // hair strips: seen from both sides, cut out by their picture's alpha
                    mm.SetFloat("_AlphaCutoffEnable", 1f); mm.SetFloat("_AlphaCutoff", CardCut);
                    if (mm.HasProperty("_Cutoff")) mm.SetFloat("_Cutoff", CardCut);
                    mm.SetFloat("_DoubleSidedEnable", 1f);
                    if (mm.HasProperty("_DoubleSidedNormalMode")) mm.SetFloat("_DoubleSidedNormalMode", 0f);   // 0 = flip: the back is lit as a back
                    if (mm.HasProperty("_CullMode")) mm.SetFloat("_CullMode", 0f);
                    if (mm.HasProperty("_CullModeForward")) mm.SetFloat("_CullModeForward", 0f);
                    try { UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mm); }
                    catch (Exception e) { Plugin.Log.LogWarning("Tarantula model: hair card material could not be set up (" + e.Message + ")."); }
                    Mat cm; if (mats.TryGetValue(cardMats[i - cardAt], out cm) && mm.HasProperty("_BaseColor")) mm.SetColor("_BaseColor", new Color(cm.C.r, cm.C.g, cm.C.b, 1f));   // its colour times the near-white picture
                    if (i == cardAt) Plugin.Log.LogInfo("Tarantula model: hair cards, " + cardTris + " triangles in " + cards.Count + " colours (two-sided keyword " + mm.IsKeywordEnabled("_DOUBLESIDED_ON") + ", clip keyword " + mm.IsKeywordEnabled("_ALPHATEST_ON") + ", cull " + (mm.HasProperty("_CullMode") ? mm.GetFloat("_CullMode").ToString() : "?") + ").");
                }
                else if (i > 2)
                {
                    // a fur layer: clipped by the picture's alpha, higher the further out. Set by hand the keyword does not take (the layer
                    // draws solid); HDRP's own ValidateMaterial sets the keyword, the queue and the depth pass (tested in game, 7 Dec).
                    float cut = Mathf.Lerp(FurCutLo, FurCutHi, (i - 2) / (float)shells.Count);
                    mm.SetFloat("_AlphaCutoffEnable", 1f); mm.SetFloat("_AlphaCutoff", cut);
                    if (mm.HasProperty("_Cutoff")) mm.SetFloat("_Cutoff", cut);
                    try { UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mm); }
                    catch (Exception e) { Plugin.Log.LogWarning("Tarantula model: fur material could not be set up (" + e.Message + ")."); }
                }
                mergedMats[i] = mm;
            }
            if (baseMats == null) baseMats = new[] { mergedMats[0], mergedMats[1], mergedMats[2] };
            meshes[meshKey] = merged; matSets[meshKey] = mergedMats;
            Reshade();
            Plugin.Log.LogInfo("Tarantula model: merged into one mesh, " + v.Count + " vertices, " + (dull.Count + gloss.Count + glint.Count) / 3 + " triangles" + (shells.Count > 0 ? ", plus " + shells.Count + " fur layers of " + furTri.Count / 3 + " triangles (" + (ColdMoon() ? "cold moon" : "not a cold moon") + ", fur length x" + furLength.ToString("0.00") + ")" : "") + (skin != null ? ", painted skin." : ", palette colours."));
        }

        private static GameObject CreateMerged(SandSpiderAI like, Vector3 at, Quaternion rot, float scale)
        {
            SkinnedMeshRenderer body = like != null ? like.spiderNormalMesh : null;
            BuildMerged(body != null ? body.sharedMaterial : null);   // (kept per fur depth: a cold moon's spiders are furrier)
            GameObject root = new GameObject("HungToDry.TarantulaModel");
            var made = new Dictionary<string, Transform>(); var joint = new Dictionary<string, Vector3>(); var bones = new Transform[parts.Count];
            for (int b = 0; b < parts.Count; b++)
            {
                Part q = parts[b];
                GameObject g = new GameObject(q.Name);
                Transform parent; Vector3 pj;
                if (!made.TryGetValue(q.Parent, out parent)) parent = root.transform;
                if (!joint.TryGetValue(q.Parent, out pj)) pj = Vector3.zero;
                g.transform.SetParent(parent, false); g.transform.localPosition = q.Joint - pj;
                made[q.Name] = g.transform; joint[q.Name] = q.Joint; bones[b] = g.transform;
            }
            GameObject skin = new GameObject("skin"); skin.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer r = skin.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = merged; r.bones = bones; r.rootBone = root.transform; r.sharedMaterials = mergedMats;
            r.localBounds = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(4f, 3f, 4f));
            r.updateWhenOffscreen = false;
            if (body != null) { skin.layer = body.gameObject.layer; r.renderingLayerMask = body.renderingLayerMask; }
            Transform bodyBone; Vector3 bodyJoint;
            if (eyes.Count > 0 && made.TryGetValue("body", out bodyBone) && joint.TryGetValue("body", out bodyJoint) && PupilMat() != null)
            {
                TarantulaEyes te = root.AddComponent<TarantulaEyes>(); te.Body = bodyBone; te.Skin = r; te.Glint = mergedMats[2];
                te.Pupils = new Transform[eyes.Count]; te.Rest = new Quaternion[eyes.Count];
                Vector3 mid = Vector3.zero;
                for (int i = 0; i < eyes.Count; i++)
                {
                    Eye e = eyes[i]; Vector3 local = e.C - bodyJoint; mid += local / eyes.Count;
                    Vector3 f = e.HasF ? e.F.normalized : Vector3.forward;
                    GameObject g = new GameObject("pupil" + i);
                    g.transform.SetParent(bodyBone, false); g.transform.localPosition = local;
                    g.transform.localRotation = Quaternion.LookRotation(f, Vector3.up); g.transform.localScale = Vector3.one * (e.R * 1.03f);
                    g.AddComponent<MeshFilter>().sharedMesh = Cap();
                    MeshRenderer pr = g.AddComponent<MeshRenderer>(); pr.sharedMaterial = pupilMat;
                    pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (body != null) { g.layer = body.gameObject.layer; pr.renderingLayerMask = body.renderingLayerMask; }
                    te.Pupils[i] = g.transform; te.Rest[i] = g.transform.localRotation;
                }
                te.Mid = mid;
            }
            Transform palpL, palpR;
            if (made.TryGetValue("palp_L", out palpL) && made.TryGetValue("palp_R", out palpR))
            {
                TarantulaPalps pl = root.AddComponent<TarantulaPalps>(); pl.Left = palpL; pl.Right = palpR;
            }
            root.transform.position = at; root.transform.rotation = rot; root.transform.localScale = Vector3.one * scale;
            return root;
        }

        // For the jumping spider that is its own enemy: the model hung on its root (feet at its origin). The material is borrowed from the
        // game's bunker spider.
        internal static GameObject WearOn(Transform on)
        {
            string err = Load(); if (err != null) { Plugin.Log.LogInfo("Tarantula model: " + err); return null; }
            SandSpiderAI like = null;
            foreach (SandSpiderAI x in Resources.FindObjectsOfTypeAll<SandSpiderAI>()) if (x != null && x.spiderNormalMesh != null && x.spiderNormalMesh.sharedMaterial != null) { like = x; break; }
            GameObject m = CreateMerged(like, on.position, on.rotation, WearScale);
            m.transform.SetParent(on, true);
            m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            return m;
        }

        // World size of one model unit. Worked out from the model itself, so its feet are FeetAcross metres apart at their widest: "a
        // little bigger than the vanilla bunker spider" (Militus), whose resting feet are 4.4 m across (rig dump). 1.745 until it is loaded.
        internal static float FeetAcross { get { return Mathf.Clamp(Plugin.TarantulaFeetAcross.Value, 3f, 9f); } }   // (a setting; 6 m, which Militus chose on 7 Dec 2026 after finding 4.7 small)
        internal static float WearScale
        {
            get
            {
                if (wearScale > 0f) return wearScale;
                if (Load() != null || parts == null) return 1.745f;
                float half = 0f;
                foreach (Part q in parts) if (q.HasEnd && (q.Name.EndsWith("_shin") || q.Name.EndsWith("_foot"))) half = Mathf.Max(half, Mathf.Abs(q.End.x));
                if (half < 0.05f) return 1.745f;
                wearScale = FeetAcross / (2f * half);
                Plugin.Log.LogInfo("Tarantula model: feet " + (2f * half).ToString("F3") + " units across, so one unit is " + wearScale.ToString("F3") + " m.");
                return wearScale;
            }
        }
        private static float wearScale;
    }

    // Turns the tarantula's red pupils together toward the nearest living crew member (looked for a few times a second; the same on
    // every game, nothing sent). With nobody near they ease back to straight ahead.
    // The palps (the two short limbs by the fangs) keep moving (Militus, 13 Dec 2026: "the palps on the tarantula are currently static"):
    // each lifts and taps down again and sweeps a little from side to side, the two out of step, quicker while it walks. Their rest pose has
    // the tip forward and down, so they only ever lift from it. Every game does its own; a dead one is still.
    internal sealed class TarantulaPalps : MonoBehaviour
    {
        internal Transform Left, Right;
        internal static float Lift = 30f, Sweep = 12f;         // degrees: how far up from rest, and to each side
        internal static float TapStill = 1.7f, TapWalk = 0.8f; // seconds from one tap to the next, standing and walking
        private float clock, walking; private Vector3 last; private bool has; private EnemyAI owner; private float seed;
        // With a body in its grip (TarantulaAI) they stop tapping: each takes one side of the head and holds it there, following it as
        // it is brought to the mouth, and pulls at it turn about while it feeds it in (Militus, 14 Dec 2026).
        internal Transform Grip; internal float Guiding;
        internal float Flare;                                   // 0..1: up and apart, in the display at a jumping spider (JumperTarantulaFight.cs)
        internal static float HeadHalf = 0.12f, Pull = 0.035f;   // model units: each tip this far to the side of the middle of the head; how far it pulls
        private float gripW;
        private const float Length = 0.39f;                      // joint to tip, as modelled
        private void Start() { owner = GetComponentInParent<EnemyAI>(); seed = UnityEngine.Random.value * 10f; }
        private void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f || Left == null || Right == null) return;
            if (owner != null && owner.isEnemyDead) return;
            Vector3 now = transform.position; Vector3 d = has ? now - last : Vector3.zero; d.y = 0f; last = now; has = true;
            walking = Mathf.Lerp(walking, d.magnitude / dt > 0.2f ? 1f : 0f, 1f - Mathf.Exp(-4f * dt));
            clock += dt / Mathf.Lerp(TapStill, TapWalk, walking);
            Move(Left, clock, -1f, seed); Move(Right, clock + 0.5f, 1f, seed + 3.7f);
            gripW = Grip != null ? Mathf.MoveTowards(gripW, 1f, 4f * dt) : 0f;
            Clasp(Left); Clasp(Right);
            if (Flare > 0f) { Spread(Left, -1f, 0f); Spread(Right, 1f, 2f); }
            if (TarantulaLegs.StepLog && Time.time >= logAt)
            {
                logAt = Time.time + 0.3f;
                Plugin.Log.LogInfo("[TAIPALP] L " + Tip(Left) + " R " + Tip(Right) + " walking " + walking.ToString("0.00") + (Grip != null ? " holding: L tip from the head " + Off(Left) + ", R " + Off(Right) : ""));
            }
        }
        private float logAt;
        private void Spread(Transform palp, float side, float phase)
        {
            Quaternion up = Quaternion.Euler(-SpiderFight.PalpUp + 5f * Mathf.Sin(Time.time * 31f + phase), side * SpiderFight.PalpOut, 0f);
            palp.localRotation = Quaternion.Slerp(palp.localRotation, up, Flare);
        }
        // test log: how high a point by the palp's tip is over the spider's own floor, in metres
        private string Tip(Transform palp) { return transform.InverseTransformPoint(palp.TransformPoint(new Vector3(0f, -0.25f, 0.30f))).y.ToString("0.000"); }
        // one rigid piece, so it is aimed at its side of the head, and drawn in or let out a little so the tip ends there
        private void Clasp(Transform palp)
        {
            float length = 1f;
            if (gripW > 0f)
            {
                float side = Mathf.Sign(palp.localPosition.x);
                Vector3 want = transform.InverseTransformPoint(Grip.position);
                want.x += side * HeadHalf;
                want.z -= Pull * Guiding * Mathf.Max(0f, side * Mathf.Sin(Time.time * 9f));
                Vector3 to = palp.parent.InverseTransformPoint(transform.TransformPoint(want)) - palp.localPosition;
                palp.localRotation = Quaternion.Slerp(palp.localRotation, Quaternion.FromToRotation(new Vector3(side * 0.025f, -0.305f, 0.245f), to), gripW);
                length = Mathf.Lerp(1f, Mathf.Clamp(to.magnitude / Length, 0.7f, 1.2f), gripW);
            }
            palp.localScale = Vector3.one * length;
        }
        // test log: where the very tip is from the head's middle, in model units (x to its right, y up, z ahead)
        private string Off(Transform palp)
        {
            Vector3 tip = palp.TransformPoint(new Vector3(Mathf.Sign(palp.localPosition.x) * 0.025f, -0.305f, 0.245f));
            return (transform.InverseTransformPoint(tip) - transform.InverseTransformPoint(Grip.position)).ToString("F2") + " units";
        }
        private void Move(Transform palp, float t, float side, float noise)
        {
            // uneven, so it does not tick like a clock: some taps higher than others, the sweep wandering
            float up = Mathf.Sin(Mathf.Repeat(t, 1f) * Mathf.PI); up *= up * Mathf.Lerp(0.5f, 1f, Mathf.PerlinNoise(noise, Time.time * 0.7f));
            float out_ = (Mathf.PerlinNoise(noise + 5f, Time.time * 0.9f) - 0.5f) * 2f;
            palp.localRotation = Quaternion.Euler(-Lift * up, side * Sweep * out_, 0f);
        }
    }

    internal sealed class TarantulaEyes : MonoBehaviour
    {
        internal Transform Body; internal Transform[] Pupils; internal Quaternion[] Rest; internal Vector3 Mid;
        internal static float MaxTurn = 22f, SeeFar = 40f, Quick = 6f;
        private Quaternion turn = Quaternion.identity, want = Quaternion.identity; private float nextLook;
        // Eyeshine (Militus, 7 Dec 2026: "make the eyes light up when a torch hits them"): while a lit torch is on it, its eyes glow
        // FlashTimes as strong, in their own colour. Worked out on every game from the torches themselves (the same test as the dazzle),
        // nothing sent; set on this spider's own renderers, so the other tarantula's eyes are not lit with it.
        internal Renderer Skin; internal Material Glint;
        internal static float FlashTimes = 6f, FlashQuick = 10f;
        private TarantulaAI spider; private bool searched, lit; private float flash, shown = -1f; private MaterialPropertyBlock block; private Renderer[] pupilR;
        private void Shine()
        {
            if (Glint == null || !Glint.HasProperty("_EmissiveColor")) return;
            flash = Mathf.MoveTowards(flash, lit ? 1f : 0f, Time.deltaTime * FlashQuick);
            if (Mathf.Approximately(flash, shown)) return;
            shown = flash;
            if (block == null) block = new MaterialPropertyBlock();
            if (pupilR == null) { pupilR = new Renderer[Pupils.Length]; for (int i = 0; i < Pupils.Length; i++) if (Pupils[i] != null) pupilR[i] = Pupils[i].GetComponent<Renderer>(); }
            bool off = flash <= 0f;
            if (!off) block.SetColor("_EmissiveColor", Glint.GetColor("_EmissiveColor") * Mathf.Lerp(1f, FlashTimes, flash));
            if (Skin != null) Skin.SetPropertyBlock(off ? null : block, 2);
            foreach (Renderer pr in pupilR) if (pr != null) pr.SetPropertyBlock(off ? null : block);
        }

        private void LateUpdate()
        {
            if (Body == null || Pupils == null) return;
            if (!searched) { searched = true; spider = GetComponentInParent<TarantulaAI>(); }
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.2f; want = Quaternion.identity;
                try { GameNetcodeStuff.PlayerControllerB by; lit = spider != null && !spider.isEnemyDead && StartOfRound.Instance != null && TarantulaHunt.InTorchBeam(spider.transform.position + Vector3.up * 0.6f, out by); } catch (System.Exception swallowed) { CaughtLog.Once(swallowed); lit = false; }
                Vector3 from = Body.TransformPoint(Mid); float best = SeeFar * SeeFar; Vector3 to = Vector3.zero; bool any = false;
                if (StartOfRound.Instance != null) foreach (GameNetcodeStuff.PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    {
                        if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                        Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
                        float d = (head - from).sqrMagnitude; if (d < best) { best = d; to = head; any = true; }
                    }
                if (any)
                {
                    Vector3 dir = Body.InverseTransformPoint(to) - Mid;
                    if (dir.sqrMagnitude > 0.0001f)
                    {
                        Quaternion full = Quaternion.FromToRotation(Vector3.forward, dir.normalized);
                        want = Quaternion.RotateTowards(Quaternion.identity, full, MaxTurn);
                    }
                }
            }
            Shine();
            turn = Quaternion.Slerp(turn, want, Mathf.Clamp01(Time.deltaTime * Quick));
            for (int i = 0; i < Pupils.Length; i++) if (Pupils[i] != null) Pupils[i].localRotation = turn * Rest[i];
        }
    }
}
