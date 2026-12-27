// What Bob's web first aid looks like on a player: a gauze pad, a bandage wrap and a tourniquet, from the htd_medic AssetBundle next to
// the DLL (built in Unity: unity\HtdEyeShader, HtdMedicBundle.Build; meshes in metres, +Y along the limb, made for a limb 5 cm in radius,
// the bandage's bulge and the tourniquet's rod on +X). The bundle has no material: one silk-white material is made here from its texture.
// Every game draws its own, on the bones Injury Overhaul uses for the same parts, and takes each piece off when it gives out.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class MedicVisuals
    {
        // tuning, live with the kit (each game): 'set MedicVisuals.Margin 1.1'. A piece is sized from the suit's own thickness where it goes
        // (measured off the player model's mesh), times Margin so it sits just outside, times the part's own factor.
        internal static bool Measured = true;                                  // false: the guessed radii below instead (also used when the mesh cannot be read)
        internal static float Margin = 1.06f;
        internal static float ArmSize = 1f, LegSize = 1f, TorsoSize = 1f;
        internal static float ArmGuess = 0.07f, LegGuess = 0.11f, TorsoGuess = 0.2f, HeadGuess = 0.13f;   // m, guesses (legs seen too tight at 0.065 and too loose at 0.15)
        internal static float Slab = 0.06f;                                    // m either side of the spot along the limb that is measured
        internal static bool AlwaysRebuild = false;                                  // the kit: every cover is drawn afresh, so a changed size shows
        internal static float GauzeAlong = 0.5f, TourniquetAlong = 0.45f;      // limbs: how far down the bone each sits (0 = its joint, 1 = the next joint)
        // the torso and head have no next joint: how far up the bone, in lengths of 25 cm (torso) and 18 cm (head). The torso's bone (spine.003)
        // is at the collar, so its wrap sits below it, round the chest (seen right at -0.6 in game, 22 Dec). Head: 0.5 is round the visor, about 0.9 the forehead.
        internal static float TorsoAlong = -0.6f;
        internal static float GauzeLimbFit = 0.6f, GauzeSink = 1f;            // arms and legs: a narrower pad, set this fraction of the way out, so its flat corners stay under the round bandage
        internal static float GauzeFit = 0.85f;                                // the pad's width against the limb's (a square pad on a round limb: wider and its corners stick out)
        private const int MinVerts = 12;
        private const float Limb = 0.05f;

        private static readonly string[] upper = { "spine.004", "spine.003", "arm.L_upper", "arm.R_upper", "thigh.L", "thigh.R" };
        private static readonly string[] lower = { null, null, "arm.L_lower", "arm.R_lower", "shin.L", "shin.R" };
        private static readonly string[] end = { null, null, "hand.L", "hand.R", "foot.L", "foot.R" };
        private static readonly string[] meshNames = { "medic_gauze_pad", "medic_bandage_wrap", "medic_tourniquet" };

        private sealed class Piece { internal GameObject Go; internal Renderer Mr; internal Mesh Own; internal PlayerControllerB On; internal float Until; }
        private static readonly Dictionary<int, Piece> pieces = new Dictionary<int, Piece>();
        private static readonly List<int> gone = new List<int>();
        private static AssetBundle bundle; private static bool tried; private static Material silk;

        private static bool Load()
        {
            if (bundle != null) return true;
            if (tried) return false;
            tried = true;
            try
            {
                string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "htd_medic");
                if (!System.IO.File.Exists(file)) { Plugin.Log.LogWarning("No htd_medic file next to the mod: the web gauze, bandage and tourniquet still work but are not drawn."); return false; }
                bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null) Plugin.Log.LogWarning("htd_medic did not load: the web gauze, bandage and tourniquet still work but are not drawn.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("htd_medic could not be read (" + e.Message + ")."); }
            return bundle != null;
        }

        // the small web drawn on the HUD's body figure (MedicHud.cs); null when the bundle or the picture is missing
        internal static Texture2D HudWeb() { return Load() ? bundle.LoadAsset<Texture2D>("medic_hud_web") : null; }

        // the wraps' silk strands, also used by a jumper's patch over its own wound (SpiderPlug.cs); null when the bundle is missing
        internal static Texture2D SilkTexture() { return Load() ? bundle.LoadAsset<Texture2D>("medic_silk") : null; }

        private static Material Silk()
        {
            if (silk != null) return silk;
            Shader sh = Shader.Find("HDRP/Lit");
            if (sh == null) return null;
            silk = new Material(sh) { name = "HtdMedicSilk" };
            Texture2D t = bundle.LoadAsset<Texture2D>("medic_silk");
            if (t != null) silk.SetTexture("_BaseColorMap", t);
            silk.SetColor("_BaseColor", new Color(0.9f, 0.89f, 0.85f, 1f));
            silk.SetFloat("_Smoothness", 0.06f);       // matte: silk, not plastic
            return silk;
        }

        // the bone at the middle of that body part (for where he looks and reaches while tending)
        internal static Transform PartBone(PlayerControllerB p, int part)
        {
            if (p == null || part < 0 || part >= upper.Length) return null;
            return Bone(p, part >= 2 ? lower[part] : upper[part]);
        }

        private static Transform Bone(PlayerControllerB p, string name)
        {
            if (name == null || p.thisPlayerModel == null) return null;
            foreach (Transform b in p.thisPlayerModel.bones) if (b != null && b.name == name) return b;
            return null;
        }

        // The suit's skin around a bone, read once per mesh: which vertices belong to the bone, and where they are in the bone's own space.
        private sealed class Skin { internal Vector3[] V; internal BoneWeight[] W; internal Matrix4x4[] Bind; internal int[] T; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, Skin> skins = new System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, Skin>();
        private static readonly List<float> xs = new List<float>(), zs = new List<float>();

        private static Skin SkinOf(Mesh m)
        {
            Skin k = skins.GetOrCreateValue(m);
            if (k.Bind == null)
            {
                k.Bind = m.bindposes;
                if (m.isReadable) { k.V = m.vertices; k.W = m.boneWeights; }
            }
            return k.V != null && k.W != null && k.V.Length == k.W.Length && k.V.Length > 0 ? k : null;
        }

        // How thick the suit is round a bone at one spot along it, in the bone's own space: the slice of the bone's own vertices within
        // 'slab' of 'centre' along 'axis'. Gives the middle of that slice (it is rarely on the bone itself) and its half-width along 'outward'
        // and across it. The outermost 5% each side are left out (folds, pockets).
        private static bool Measure(SkinnedMeshRenderer model, Transform bone, bool wholeSpine, Vector3 centre, Vector3 axis, Vector3 outward, float slab, out Vector3 middle, out float halfOut, out float halfSide, out int count)
        {
            middle = Vector3.zero; halfOut = halfSide = 0f; count = 0;
            Mesh m = model.sharedMesh;
            Skin k = m != null ? SkinOf(m) : null;
            Transform[] bones = model.bones;
            int bi = Array.IndexOf(bones, bone);
            if (k == null || bi < 0 || bi >= k.Bind.Length) return false;
            // the torso: the wrap sits below its bone, where the suit belongs to the spine bones under it, so any spine bone's vertices count
            // (in the bind pose one bone's space serves for all of them). Elsewhere only the bone's own.
            bool[] counts = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) counts[i] = wholeSpine ? bones[i] != null && bones[i].name.StartsWith("spine") && bones[i].name != "spine.004" : i == bi;
            Vector3 side = Vector3.Cross(axis, outward);
            Matrix4x4 toBone = k.Bind[bi];
            for (int widen = 0; widen < 2; widen++)
            {
                xs.Clear(); zs.Clear();
                for (int i = 0; i < k.V.Length; i++)
                {
                    BoneWeight w = k.W[i];
                    if (w.weight0 < 0.5f || w.boneIndex0 < 0 || w.boneIndex0 >= counts.Length || !counts[w.boneIndex0]) continue;
                    Vector3 q = toBone.MultiplyPoint3x4(k.V[i]) - centre;
                    if (Mathf.Abs(Vector3.Dot(q, axis)) > slab) continue;
                    xs.Add(Vector3.Dot(q, outward)); zs.Add(Vector3.Dot(q, side));
                }
                if (xs.Count >= MinVerts) break;
                slab *= 2f;                                    // few vertices in so thin a slice: one wider try
            }
            count = xs.Count;
            if (count < MinVerts) return false;
            xs.Sort(); zs.Sort();
            int lo = count / 20, hi = count - 1 - lo;
            halfOut = (xs[hi] - xs[lo]) * 0.5f; halfSide = (zs[hi] - zs[lo]) * 0.5f;
            middle = outward * ((xs[hi] + xs[lo]) * 0.5f) + side * ((zs[hi] + zs[lo]) * 0.5f);
            return halfOut > 0.0001f && halfSide > 0.0001f;
        }

        // where a piece goes on a part and how big: the bone, the spot on it, the way along the limb and out of it, and the suit's half-widths there (metres)
        private static bool Fit(PlayerControllerB p, int part, byte kind, out Transform from, out Vector3 at, out Vector3 dir, out Vector3 outward, out float rOut, out float rSide, out string how)
        {
            at = dir = outward = Vector3.zero; rOut = rSide = 0f; how = "";
            // the gauze and bandage go on the lower limb, the tourniquet above them on the upper limb, never on the joint
            bool limb = part >= 2, high = kind == MedicWebs.Tourniquet || !limb;
            from = Bone(p, high ? upper[part] : lower[part]);
            Transform to = limb ? Bone(p, high ? lower[part] : end[part]) : null;
            if (from == null) return false;
            Vector3 along = to != null ? to.position - from.position : from.up * (part == 0 ? 0.18f : 0.25f);
            float len = along.magnitude;
            dir = len > 0.001f ? along / len : Vector3.up;
            outward = Vector3.ProjectOnPlane(part == 2 || part == 4 ? -p.transform.right : part == 3 || part == 5 ? p.transform.right : p.transform.forward, dir);
            outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.ProjectOnPlane(p.transform.forward, dir).normalized;
            at = from.position + dir * len * (part == 0 ? 0.5f : part == 1 ? TorsoAlong : kind == MedicWebs.Tourniquet ? TourniquetAlong : GauzeAlong);
            float extra = part == 0 ? 1f : part == 1 ? TorsoSize : part <= 3 ? ArmSize : LegSize;
            float scale = Mathf.Max(0.0001f, Mathf.Abs(from.lossyScale.x));
            Vector3 middle; float ho, hs; int n;
            Vector3 axisL = from.InverseTransformDirection(dir).normalized, outL = from.InverseTransformDirection(outward).normalized;
            if (Measured && Measure(p.thisPlayerModel, from, part == 1, from.InverseTransformPoint(at), axisL, outL, Slab / scale, out middle, out ho, out hs, out n))
            {
                Vector3 off = from.TransformVector(middle);
                at += off;
                rOut = ho * scale * Margin * extra; rSide = hs * scale * Margin * extra;
                how = from.name + " measured from " + n + " vertices: suit half-width " + (ho * scale * 100f).ToString("0.0") + " cm outward, " + (hs * scale * 100f).ToString("0.0") + " cm across, middle " + (off.magnitude * 100f).ToString("0.0") + " cm off the bone";
            }
            else
            {
                rOut = rSide = (part == 0 ? HeadGuess : part == 1 ? TorsoGuess : part <= 3 ? ArmGuess : LegGuess) * extra;
                how = from.name + " NOT measured (mesh readable " + (p.thisPlayerModel.sharedMesh != null && p.thisPlayerModel.sharedMesh.isReadable) + "): guessed radius " + (rOut * 100f).ToString("0.0") + " cm";
            }
            return true;
        }

        // The piece laid on the suit's real surface and skinned to the suit's own bones, so it follows the limb's true outline (the suit's
        // arms and legs are far from round: an oval sized from two half-widths let the corners poke through, seen 22 Dec) and bends
        // with it. Round the limb's axis the suit's surface is found by rays against its triangles (bind pose, the bone's own space),
        // each vertex of the piece is set that far out plus Clear plus its own relief, and takes the bone weights of the suit there.
        // Null (and the stiff piece is used) when the suit's mesh or the piece's cannot be read, or the rays find too little.
        internal static bool Conformed = true;
        internal static float Clear = 0.004f;        // m the silk lies off the suit
        internal static float PadClear = 0.0015f;    // the gauze pad lies under the wrap
        internal static float Relief = 1f;           // how much of the piece's own thickness is kept
        // The torso: the air tanks and their frame are part of the suit's mesh and stand well off the back. The wrap goes round the
        // body under them (seen 22 Dec: laid over them it was a spiky shell), so there the FIRST surface out from the middle counts,
        // not the last. Limbs keep the last (folds and pockets stay inside the wrap).
        internal static bool TorsoInner = true;
        internal static float TorsoCore = 0.06f;     // m: nothing closer to the torso's axis than this is its surface
        internal static bool TorsoDump = false;
        internal static int TorsoSpread = 0;
        internal static float TorsoTall = 1f;        // the chest wrap's height against the model's (1.5 reached up into the armpits)
        private const int TorsoCalm = 2;             // directions either side (5 degrees each) that settle the torso's outline
        private const int Sectors = 72, Rings = 7, Spread = 2;

        private static GameObject Conform(PlayerControllerB p, int part, byte kind, Mesh src, Transform from, Vector3 at, Vector3 dir, Vector3 outward, float rOut, float rSide, float pad, float tall, out Renderer made, out string how)
        {
            made = null; how = "";
            SkinnedMeshRenderer model = p.thisPlayerModel;
            Mesh bm = model.sharedMesh;
            Skin k = bm != null ? SkinOf(bm) : null;
            Transform[] bones = model.bones;
            int bi = Array.IndexOf(bones, from);
            if (!Conformed || k == null || bi < 0 || bi >= k.Bind.Length || !src.isReadable) return null;
            if (k.T == null) k.T = bm.triangles;
            float scale = Mathf.Max(0.0001f, Mathf.Abs(from.lossyScale.x));
            Vector3 c = from.InverseTransformPoint(at), ax = from.InverseTransformDirection(dir).normalized, o = from.InverseTransformDirection(outward);
            o = (o - ax * Vector3.Dot(o, ax)).normalized;
            Vector3 s2 = Vector3.Cross(o, ax);

            // every vertex of the piece as: angle round the limb, metres along it, metres of its own relief
            Vector3[] v = src.vertices;
            int n = v.Length;
            float[] ang = new float[n], along = new float[n], high = new float[n];
            float lo = float.MaxValue, hi = float.MinValue, minY = float.MaxValue;
            bool flat = kind == MedicWebs.Gauze;
            if (flat) for (int i = 0; i < n; i++) minY = Mathf.Min(minY, v[i].y);
            for (int i = 0; i < n; i++)
            {
                if (flat) { ang[i] = Mathf.Clamp(v[i].x * pad / Mathf.Max(0.01f, rOut), -1.4f, 1.4f); along[i] = v[i].z * pad; high[i] = (v[i].y - minY) * pad; }
                else { ang[i] = Mathf.Atan2(v[i].z, v[i].x); along[i] = v[i].y * tall; high[i] = Mathf.Max(0f, Mathf.Sqrt(v[i].x * v[i].x + v[i].z * v[i].z) - Limb); }
                lo = Mathf.Min(lo, along[i]); hi = Mathf.Max(hi, along[i]);
            }
            if (hi - lo < 0.0005f) hi = lo + 0.0005f;

            // the suit's triangles that belong here, in the bone's own space
            bool[] counts = new bool[bones.Length];
            Transform next = part >= 2 ? Bone(p, from.name == lower[part] ? end[part] : lower[part]) : null;
            for (int i = 0; i < bones.Length; i++)
                counts[i] = bones[i] != null && (part == 1 ? bones[i].name.StartsWith("spine") && bones[i].name != "spine.004" : i == bi || bones[i] == next || bones[i] == from.parent);
            Matrix4x4 toBone = k.Bind[bi];
            float reach = 4f * Mathf.Max(rOut, rSide) / scale, aLo = lo / scale, aHi = hi / scale;
            bool inner = part == 1 && TorsoInner; float core = inner ? TorsoCore / scale : 0f;
            List<Vector3> tri = new List<Vector3>(); List<int> triV = new List<int>();
            for (int t = 0; t + 2 < k.T.Length; t += 3)
            {
                int own = 0;
                for (int e = 0; e < 3; e++) { int bw = k.W[k.T[t + e]].boneIndex0; if (bw >= 0 && bw < counts.Length && counts[bw]) own++; }
                if (own < 2) continue;
                Vector3 q0 = toBone.MultiplyPoint3x4(k.V[k.T[t]]) - c, q1 = toBone.MultiplyPoint3x4(k.V[k.T[t + 1]]) - c, q2 = toBone.MultiplyPoint3x4(k.V[k.T[t + 2]]) - c;
                float d0 = Vector3.Dot(q0, ax), d1 = Vector3.Dot(q1, ax), d2 = Vector3.Dot(q2, ax);
                float tLo = Mathf.Min(d0, Mathf.Min(d1, d2)), tHi = Mathf.Max(d0, Mathf.Max(d1, d2));
                if (tHi < aLo || tLo > aHi) continue;
                tri.Add(q0); tri.Add(q1); tri.Add(q2); triV.Add(k.T[t]); triV.Add(k.T[t + 1]); triV.Add(k.T[t + 2]);
            }
            if (tri.Count == 0) { how = "no suit triangles there, so the stiff piece"; return null; }

            // how far out the suit's surface is, per ring along the limb and per direction round it: the farthest hit (outside
            // everything), or for the torso the nearest one past its core (TorsoInner)
            float[,] far = new float[Rings, Sectors]; int[,] near = new int[Rings, Sectors];
            int found = 0;
            for (int j = 0; j < Rings; j++)
            {
                Vector3 from0 = ax * Mathf.Lerp(aLo, aHi, j / (Rings - 1f));
                for (int i = 0; i < Sectors; i++)
                {
                    float th = i * (2f * Mathf.PI / Sectors);
                    Vector3 u = o * Mathf.Cos(th) + s2 * Mathf.Sin(th);
                    float best = -1f; int bv = -1;      // (-1: nothing hit yet)
                    for (int t = 0; t < tri.Count; t += 3)
                    {
                        // ray against triangle (Moeller-Trumbore), either face
                        Vector3 e1 = tri[t + 1] - tri[t], e2 = tri[t + 2] - tri[t], h = Vector3.Cross(u, e2);
                        float det = Vector3.Dot(e1, h);
                        if (det > -1e-9f && det < 1e-9f) continue;
                        float inv = 1f / det;
                        Vector3 sv = from0 - tri[t];
                        float bu = Vector3.Dot(sv, h) * inv;
                        if (bu < 0f || bu > 1f) continue;
                        Vector3 qv = Vector3.Cross(sv, e1);
                        float bw = Vector3.Dot(u, qv) * inv;
                        if (bw < 0f || bu + bw > 1f) continue;
                        float dist = Vector3.Dot(e2, qv) * inv;
                        if (dist <= core || dist > reach || (best > 0f && (inner ? dist >= best : dist <= best))) continue;
                        best = dist;
                        // whose bone weights the piece takes there: the corner of the triangle nearest the hit, among the corners that
                        // belong to these bones (a corner that belongs to the arm would swing a chest wrap out with the arm, seen 22 Dec)
                        float b0 = 1f - bu - bw, top = -1f;
                        for (int e = 0; e < 3; e++)
                        {
                            int vi = triV[t + e], owner = k.W[vi].boneIndex0;
                            float share = e == 0 ? b0 : e == 1 ? bu : bw;
                            if (owner >= 0 && owner < counts.Length && counts[owner] && share > top) { top = share; bv = vi; }
                        }
                    }
                    far[j, i] = best; near[j, i] = bv;
                    if (best > 0f) found++;
                }
            }
            if (found < Rings * Sectors / 2) { how = "the suit's surface was found in only " + found + " of " + (Rings * Sectors) + " directions, so the stiff piece"; return null; }
            // a direction that found nothing takes the nearest one that did: round its ring first, then from the ring beside it.
            // A borrowed value is kept as -value - 2 until its ring is done, so only true hits (above 0) are lent on.
            for (int j = 0; j < Rings; j++)
                for (int i = 0; i < Sectors; i++)
                {
                    if (far[j, i] > 0f) continue;
                    for (int step = 1; step <= Sectors / 2; step++)
                    {
                        int i2 = (i + step) % Sectors;
                        if (far[j, i2] <= 0f) i2 = (i - step + Sectors) % Sectors;
                        if (far[j, i2] <= 0f) continue;
                        far[j, i] = -far[j, i2] - 2f; near[j, i] = near[j, i2];
                        break;
                    }
                }
            for (int j = 0; j < Rings; j++)
                for (int i = 0; i < Sectors; i++)
                {
                    if (far[j, i] < -1f) far[j, i] = -far[j, i] - 2f;
                    else if (far[j, i] < 0f) far[j, i] = 0f;      // still -1: nothing hit in the whole ring
                }
            for (int pass = 0; pass < Rings; pass++)
                for (int j = 0; j < Rings; j++)
                    for (int i = 0; i < Sectors; i++)
                    {
                        if (far[j, i] > 0f) continue;
                        int j2 = j > 0 && far[j - 1, i] > 0f ? j - 1 : j + 1 < Rings && far[j + 1, i] > 0f ? j + 1 : -1;
                        if (j2 >= 0) { far[j, i] = far[j2, i]; near[j, i] = near[j2, i]; }
                    }
            if (inner && TorsoDump)
            {
                // for the log (test hook): the first surface per ring, every 30 degrees from 'outward' round by the side, in cm
                System.Text.StringBuilder sb = new System.Text.StringBuilder("[HTD-MEDIC] torso rings (cm, every 30 degrees), axis " + (lo * 100f).ToString("0") + " to " + (hi * 100f).ToString("0") + " cm along:");
                for (int j = 0; j < Rings; j++) { sb.Append("\n  ring ").Append(j).Append(':'); for (int i = 0; i < Sectors; i += 6) sb.Append(' ').Append((far[j, i] * scale * 100f).ToString("0")); }
                Plugin.Dbg(sb.ToString());
            }
            if (inner)
            {
                // The torso is all straps, buckles and seams to the arms, and here and there a ray slips out through a sleeve: the odd
                // direction or ring comes back far too long, and the wrap stood out in jagged plates (seen 22 Dec). Each value becomes
                // the middle one of its own ring's neighbours, then the middle one of the rings above and below. The real outline
                // stays ring by ring (one outline for all rings left the lower bands standing off and the upper ones inside the suit).
                float[,] calm = new float[Rings, Sectors]; float[] win = new float[2 * TorsoCalm + 1], three = new float[3];
                for (int j = 0; j < Rings; j++)
                    for (int i = 0; i < Sectors; i++)
                    {
                        for (int d = -TorsoCalm; d <= TorsoCalm; d++) win[d + TorsoCalm] = far[j, (i + d + Sectors) % Sectors];
                        Array.Sort(win); calm[j, i] = win[TorsoCalm];
                    }
                for (int j = 0; j < Rings; j++)
                    for (int i = 0; i < Sectors; i++)
                    {
                        three[0] = calm[Mathf.Max(j - 1, 0), i]; three[1] = calm[j, i]; three[2] = calm[Mathf.Min(j + 1, Rings - 1), i];
                        Array.Sort(three); far[j, i] = three[1];
                        if (near[j, i] < 0) near[j, i] = near[Rings / 2, i];
                    }
            }
            // a corner of the suit between two vertices of the piece would still poke through: each direction takes the farthest of its neighbours
            // (seen from the torso's axis, which is well off its middle, the outline changes fast with the direction: the same spread
            // there stood the wrap 2 cm off the suit, so the torso takes TorsoSpread instead)
            float[,] wide = new float[Rings, Sectors];
            float least = float.MaxValue, most = 0f, cut = 0f; int cuts = 0, mid = Rings / 2, spread = part == 1 ? TorsoSpread : Spread;
            for (int j = 0; j < Rings; j++)
                for (int i = 0; i < Sectors; i++)
                {
                    float w = 0f;
                    for (int d = -spread; d <= spread; d++) w = Mathf.Max(w, far[j, (i + d + Sectors) % Sectors]);
                    wide[j, i] = w;
                    if (j != mid) continue;
                    // for the log: the suit's real outline against the oval the stiff piece was sized to
                    float th = i * (2f * Mathf.PI / Sectors), cs = Mathf.Cos(th) / rOut, sn = Mathf.Sin(th) / rSide, oval = 1f / Mathf.Sqrt(cs * cs + sn * sn), real = far[j, i] * scale;
                    least = Mathf.Min(least, real); most = Mathf.Max(most, real);
                    if (real > oval) { cuts++; cut = Mathf.Max(cut, real - oval); }
                }

            Matrix4x4 toMesh = toBone.inverse;
            Vector3[] nv = new Vector3[n]; BoneWeight[] nw = new BoneWeight[n];
            float clear = flat ? PadClear : Clear;
            for (int i = 0; i < n; i++)
            {
                float fj = Mathf.Clamp01((along[i] - lo) / (hi - lo)) * (Rings - 1), fi = Mathf.Repeat(ang[i], 2f * Mathf.PI) / (2f * Mathf.PI) * Sectors;
                int j0 = Mathf.Min((int)fj, Rings - 2), i0 = (int)fi % Sectors, i1 = (i0 + 1) % Sectors;
                float tj = fj - j0, ti = fi - (int)fi;
                float r = Mathf.Lerp(Mathf.Lerp(wide[j0, i0], wide[j0, i1], ti), Mathf.Lerp(wide[j0 + 1, i0], wide[j0 + 1, i1], ti), tj);
                Vector3 u = o * Mathf.Cos(ang[i]) + s2 * Mathf.Sin(ang[i]);
                nv[i] = toMesh.MultiplyPoint3x4(c + ax * (along[i] / scale) + u * (r + (clear + high[i] * Relief) / scale));
                int at2 = near[tj < 0.5f ? j0 : j0 + 1, ti < 0.5f ? i0 : i1];
                nw[i] = k.W[at2 >= 0 ? at2 : triV[0]];
            }
            Mesh m = new Mesh { name = "HtdMedicFit_" + src.name };
            m.vertices = nv; m.uv = src.uv; m.triangles = src.triangles; m.boneWeights = nw; m.bindposes = k.Bind;
            m.RecalculateNormals(); m.RecalculateBounds();
            GameObject go = new GameObject("HtdMedic_" + src.name);
            go.transform.SetParent(model.transform, false);
            SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = m; smr.bones = bones; smr.rootBone = model.rootBone; smr.sharedMaterial = silk;
            smr.localBounds = model.localBounds; smr.updateWhenOffscreen = model.updateWhenOffscreen;
            made = smr;
            how = "laid on the suit from " + (tri.Count / 3) + " triangles, " + found + " of " + (Rings * Sectors) + " directions found; at its middle the suit is " + (least * 100f).ToString("0.0") + " to " + (most * 100f).ToString("0.0")
                + " cm from the axis, and the oval of the stiff piece (" + (rOut * 100f).ToString("0.0") + " x " + (rSide * 100f).ToString("0.0") + " cm) is inside the suit in " + cuts + " of " + Sectors + " directions, by up to " + (cut * 100f).ToString("0.0") + " cm";
            return go;
        }

        // any game: the fit of every part on that player, for the log (test hook)
        internal static string Describe(PlayerControllerB p)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int part = 0; part < upper.Length; part++)
                foreach (byte kind in new[] { MedicWebs.Bandage, MedicWebs.Tourniquet })
                {
                    if (kind == MedicWebs.Tourniquet && part < 2) continue;
                    Transform from; Vector3 at, dir, outward; float ro, rs; string how;
                    sb.Append("\n  part ").Append(part).Append(kind == MedicWebs.Tourniquet ? " tourniquet: " : " gauze/bandage: ")
                      .Append(Fit(p, part, kind, out from, out at, out dir, out outward, out ro, out rs, out how) ? how : "no bone");
                }
            return sb.ToString();
        }

        // a piece's end: its object, and the mesh that was made for it alone (a mesh made in code does not go with its object; the
        // stiff piece's mesh is the bundle's own and stays)
        private static void End(Piece c)
        {
            if (c == null) return;
            if (c.Go != null) UnityEngine.Object.Destroy(c.Go);
            if (c.Own != null) UnityEngine.Object.Destroy(c.Own);
        }

        // a new lobby: every piece is over
        internal static void DropAll()
        {
            foreach (Piece c in pieces.Values) End(c);
            pieces.Clear();
            said.Clear();
        }

        // things worth one log line per player and lobby, not one per cover (player slot * 2 + which)
        private static readonly HashSet<int> said = new HashSet<int>();
        private static bool Once(PlayerControllerB p, int which) { return said.Add((int)p.playerClientId * 2 + which); }

        private static float Until(Piece old, PlayerControllerB p, float seconds) { return old != null && old.On == p ? Mathf.Max(old.Until, Time.time + seconds) : Time.time + seconds; }

        internal static bool Has(int key) { Piece c; return pieces.TryGetValue(key, out c) && c.Go != null; }

        // that piece is over now (its wearer died or left, or the round ended)
        internal static void Drop(int key)
        {
            Piece old;
            if (!pieces.TryGetValue(key, out old)) return;
            End(old);
            pieces.Remove(key);
        }

        // every game: draw that cover on that part (0..5: head, torso, left arm, right arm, left leg, right leg) for so long
        internal static void Show(PlayerControllerB p, int part, byte kind, float seconds)
        {
            try
            {
                if (p == null || p.thisPlayerModel == null || part < 0 || part >= upper.Length || kind >= meshNames.Length) return;
                if (MedicWebs.Gone(p, part)) return;      // a lost limb: there is no limb to lay a piece on
                if (part == 0) return;      // no piece on the head: the helmet would cover it (Militus, 22 Dec). The head is still treated.
                int key = SpiderMedic.Key((int)p.playerClientId, part, kind);
                Piece old;
                pieces.TryGetValue(key, out old);
                if (!AlwaysRebuild && old != null && old.Go != null && old.On == p) { old.Until = Mathf.Max(old.Until, Time.time + seconds); return; }     // renewed, never shortened
                // a replaced player model (ModelReplacementAPI): the pieces are fitted to the normal suit, which is hidden under it, and
                // would float over the new body. No pieces for them; the marks on their HUD figure are not drawn here and stay.
                if (SuitModelCompat.Has(p))
                {
                    if (Once(p, 0)) Plugin.Log.LogInfo("[HTD-MEDIC] player " + p.playerClientId + " wears a replacement model: no web covers are drawn on their body (the HUD marks stay).");
                    return;
                }
                if (!Load() || Silk() == null) return;
                Mesh mesh = bundle.LoadAsset<Mesh>(meshNames[kind]);
                Transform from; Vector3 at, dir, outward; float rOut, rSide; string how;
                if (mesh == null || !Fit(p, part, kind, out from, out at, out dir, out outward, out rOut, out rSide, out how))
                {
                    if (Once(p, 1)) Plugin.Log.LogInfo("[HTD-MEDIC] nothing to draw " + meshNames[kind] + " on for player " + p.playerClientId + " (mesh " + (mesh != null) + "): their web covers are not drawn.");
                    return;
                }
                Plugin.Dbg("[HTD-MEDIC] fit " + meshNames[kind] + " part " + part + ": " + how + ".");
                float pad = Mathf.Clamp(rSide / 0.06f * (part >= 2 ? GauzeLimbFit : GauzeFit), 0.4f, 1.8f), tall = part == 1 ? TorsoTall : Mathf.Clamp((rOut + rSide) / (2f * Limb), 1f, 1.5f);
                Renderer mr; string shape;
                GameObject go = Conform(p, part, kind, mesh, from, at, dir, outward, rOut, rSide, pad, tall, out mr, out shape);
                if (shape != "") Plugin.Dbg("[HTD-MEDIC] shape " + meshNames[kind] + " part " + part + ": " + shape + ".");
                if (go != null)
                {
                    End(old);
                    pieces[key] = new Piece { Go = go, Mr = mr, Own = ((SkinnedMeshRenderer)mr).sharedMesh, On = p, Until = Until(old, p, seconds) };
                    return;
                }
                // the suit's shape could not be read: the stiff piece on the bone, sized from the half-widths
                go = new GameObject("HtdMedic_" + meshNames[kind]);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = silk;
                if (kind == MedicWebs.Gauze)
                {
                    // flat on the suit: its +Y points out of the limb
                    go.transform.position = at + outward * rOut * (part >= 2 ? GauzeSink : 1f);
                    go.transform.rotation = Quaternion.LookRotation(dir, outward);
                    go.transform.localScale = Vector3.one * pad;
                }
                else
                {
                    // round the limb, just outside the suit: +Y along it, +X (the bulge over the gauze, the tourniquet's rod) outward
                    go.transform.position = at;
                    go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(outward, dir), dir);
                    go.transform.localScale = new Vector3(rOut / Limb, tall, rSide / Limb);
                }
                go.transform.SetParent(from, true);
                End(old);
                pieces[key] = new Piece { Go = go, Mr = mr, On = p, Until = Until(old, p, seconds) };
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not draw the web cover: " + e.Message); }
        }

        // every game, once a frame: seen exactly when the body is (so not in the wearer's own first-person view), gone when it gives out
        internal static void Tick()
        {
            if (pieces.Count == 0) return;
            gone.Clear();
            foreach (KeyValuePair<int, Piece> k in pieces)
            {
                Piece c = k.Value;
                if (c.Go == null || c.On == null || c.Until <= Time.time || c.On.isPlayerDead || !c.On.isPlayerControlled) { gone.Add(k.Key); continue; }
                SkinnedMeshRenderer body = c.On.thisPlayerModel;
                if (body == null) continue;
                if (c.Go.layer != body.gameObject.layer) c.Go.layer = body.gameObject.layer;
                if (c.Mr.shadowCastingMode != body.shadowCastingMode) c.Mr.shadowCastingMode = body.shadowCastingMode;
                if (c.Mr.enabled != body.enabled) c.Mr.enabled = body.enabled;
            }
            foreach (int key in gone)
            {
                End(pieces[key]);
                pieces.Remove(key);
            }
        }
    }
}
