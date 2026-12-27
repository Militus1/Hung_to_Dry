using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // The tarantula's open burrow (Militus, 7 Dec 2026): a rocky mound with a raised round rim and no lid. The spider sits in the mouth
    // with its front legs over the rim; a player it sees in front of the mouth brings it charging out.
    // The mound itself comes from the model thread's files (tarantula_burrow.obj / .txt / .png next to the mod): metres at final size,
    // origin on the ground under the middle of the mouth, +z the way the mouth faces, x negated in the OBJ like the spider's.
    internal static class TarantulaMound
    {
        private static bool tried;
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static Texture2D skin; private static string skinFile;
        private static readonly HashSet<string> groundParts = new HashSet<string>();   // drawn with the moon's own ground laid over them ("ground <object>" in the txt)
        private static Material skinMat, darkMat;
        internal static Vector3 MouthC = new Vector3(0f, 1.16f, 0f), MouthA = new Vector3(0f, 0.766f, 0.6428f), Sit = new Vector3(0f, 0.7f, -0.386f);
        internal static float MouthR = 1.3f;

        internal static bool Ready() { Load(); return meshes.ContainsKey("Mound") && meshes.ContainsKey("Rim"); }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string obj = System.IO.Path.Combine(dir, "tarantula_burrow.obj"), txt = System.IO.Path.Combine(dir, "tarantula_burrow.txt");
                if (!ModAssets.Exists(obj) || !ModAssets.Exists(txt)) { Plugin.Log.LogInfo("Tarantula burrow: mound files not found next to the mod; it keeps the lidded burrow."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (string raw in ModAssets.Lines(txt))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0].StartsWith("#")) continue;
                    if (w[0] == "mouth" && w.Length > 7)
                    {
                        MouthC = new Vector3(float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci));
                        MouthA = new Vector3(float.Parse(w[4], ci), float.Parse(w[5], ci), float.Parse(w[6], ci)).normalized;
                        MouthR = float.Parse(w[7], ci);
                    }
                    else if (w[0] == "sit" && w.Length > 3) Sit = new Vector3(float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci));
                    else if (w[0] == "skin") skinFile = w[1];
                    else if (w[0] == "ground") groundParts.Add(w[1]);
                }
                var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var tex = new List<Vector2>();
                string cur = null; List<Vector3> v = null, n = null; List<Vector2> uv = null; List<int> tri = null; Dictionary<(int, int, int), int> map = null;
                Action flush = () =>
                {
                    if (cur == null || v == null || tri.Count == 0) return;
                    Mesh m = new Mesh { name = "HungToDry_tarantula_burrow_" + cur };
                    if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
                    meshes[cur] = m;
                };
                foreach (string raw in ModAssets.Lines(obj))
                {
                    string[] w = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2) continue;
                    if (w[0] == "v") pos.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                    else if (w[0] == "vt") tex.Add(new Vector2(float.Parse(w[1], ci), float.Parse(w[2], ci)));
                    else if (w[0] == "vn") nrm.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci)));
                    else if (w[0] == "o")
                    {
                        flush();
                        cur = w[1]; v = new List<Vector3>(); n = new List<Vector3>(); uv = new List<Vector2>(); tri = new List<int>(); map = new Dictionary<(int, int, int), int>();
                    }
                    else if (w[0] == "f" && cur != null)
                    {
                        int[] ids = new int[w.Length - 1];
                        for (int k = 1; k < w.Length; k++)
                        {
                            string[] t = w[k].Split('/');
                            int vi = int.Parse(t[0], ci) - 1, ti = t.Length > 1 && t[1].Length > 0 ? int.Parse(t[1], ci) - 1 : -1, ni = t.Length > 2 && t[2].Length > 0 ? int.Parse(t[2], ci) - 1 : -1;
                            int id;
                            if (!map.TryGetValue((vi, ti, ni), out id))
                            {
                                id = v.Count; map[(vi, ti, ni)] = id;
                                v.Add(pos[vi]); n.Add(ni >= 0 ? nrm[ni] : Vector3.up); uv.Add(ti >= 0 ? tex[ti] : Vector2.zero);
                            }
                            ids[k - 1] = id;
                        }
                        for (int k = 1; k + 1 < ids.Length; k++) { tri.Add(ids[0]); tri.Add(ids[k + 1]); tri.Add(ids[k]); }   // mirrored: reverse
                    }
                }
                flush();
                Plugin.Log.LogInfo("Tarantula burrow: mound loaded (" + string.Join(", ", new List<string>(meshes.Keys).ToArray()) + "), mouth " + MouthR.ToString("0.00") + " m at " + MouthC.ToString("F2") + ".");
            }
            catch (Exception e) { meshes.Clear(); Plugin.Log.LogWarning("Tarantula burrow: could not read the mound (" + e.Message + "); it keeps the lidded burrow."); }
        }

        private static Material SkinMat(SandSpiderAI s)
        {
            if (skinMat != null) return skinMat;
            Renderer src = s != null && s.spiderNormalMesh != null ? s.spiderNormalMesh : (s != null ? s.GetComponentInChildren<Renderer>() : null);
            Material m = src != null && src.sharedMaterial != null ? new Material(src.sharedMaterial) : new Material(Shader.Find("HDRP/Lit"));
            m.name = "HungToDry_tarantula_burrow";
            if (skin == null && skinFile != null)
            {
                try
                {
                    string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), skinFile);
                    if (ModAssets.Exists(path))
                    {
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "HungToDry_tarantula_burrow_skin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                        if (ImageConversion.LoadImage(t, ModAssets.Bytes(path), false)) skin = t;
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Tarantula burrow: picture failed (" + e.Message + ")."); }
            }
            try
            {
                m.SetTexture("_BaseColorMap", skin); m.SetTexture("_NormalMap", null); m.SetTexture("_MaskMap", null);
                Color c = skin != null ? Color.white : new Color(0.21f, 0.09f, 0.07f);
                m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", Color.black);
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            skinMat = m; return m;
        }

        private static Material DarkMat(SandSpiderAI s)
        {
            if (darkMat != null) return darkMat;
            Material m = new Material(SkinMat(s)) { name = "HungToDry_tarantula_burrow_dark" };
            try { m.SetTexture("_BaseColorMap", null); Color c = new Color(0.012f, 0.009f, 0.008f); m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", 0f); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            darkMat = m; return m;
        }

        // The ground shows inside the tunnel where it dips under it (the terrain cannot be cut open): a dark floor just above the ground
        // there, the shape the tunnel cuts out of level ground.
        private static Mesh floor;
        private static Mesh Floor()
        {
            if (floor != null) return floor;
            const float y = 0.05f; const int segs = 28;
            float t = (y - MouthC.y) / Mathf.Max(0.2f, MouthA.y);
            Vector3 c = MouthC + MouthA * t;
            float rx = MouthR * 1.03f, rz = MouthR * 1.03f / Mathf.Max(0.3f, MouthA.y);
            var v = new List<Vector3> { new Vector3(c.x, y, c.z) }; var n = new List<Vector3> { Vector3.up }; var tri = new List<int>();
            for (int i = 0; i < segs; i++) { float a = i * Mathf.PI * 2f / segs; v.Add(new Vector3(c.x + Mathf.Cos(a) * rx, y, c.z + Mathf.Sin(a) * rz)); n.Add(Vector3.up); }
            for (int i = 0; i < segs; i++) { tri.Add(0); tri.Add(1 + (i + 1) % segs); tri.Add(1 + i); }
            floor = new Mesh { name = "HungToDry_tarantula_burrow_floor" };
            floor.SetVertices(v); floor.SetNormals(n); floor.SetTriangles(tri, 0); floor.RecalculateBounds();
            return floor;
        }

        // Builds the mound under a burrow's root. The root is scaled (the lidded burrow's parts are unit-sized); the mound is in metres.
        internal static void Build(Transform root, SandSpiderAI s, uint layers, Material ground, Func<float, float, Vector2> groundUv)
        {
            GameObject holder = new GameObject("Mound");
            holder.transform.SetParent(root, false);
            float k = root.lossyScale.x; if (k > 0.001f) holder.transform.localScale = Vector3.one / k;
            Material mat = SkinMat(s);
            foreach (KeyValuePair<string, Mesh> kv in meshes)
            {
                GameObject g = new GameObject(kv.Key);
                g.transform.SetParent(holder.transform, false);
                Mesh mesh = kv.Value; Material use = mat;
                if (ground != null && groundUv != null && groundParts.Contains(kv.Key))
                {
                    // the moon's own ground over it, laid flat by place like the old burrow's rim, so it runs on from the ground round it
                    mesh = UnityEngine.Object.Instantiate(kv.Value);
                    Vector3[] vs = mesh.vertices; Vector2[] uvs = new Vector2[vs.Length];
                    for (int i = 0; i < vs.Length; i++) uvs[i] = groundUv(vs[i].x / k, vs[i].z / k);
                    mesh.uv = uvs; use = ground;
                }
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = use;
                r.shadowCastingMode = kv.Key == "Tunnel" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (layers != 0u) r.renderingLayerMask = layers;
                // solid: players walk into and over it, and the spiders' feet find it (LegGround). The Tunnel (the inside of the mouth) too
                // since 13 Dec 2026: players walked straight through it (Militus). A one-sided mesh collider blocks only from its front face, and the
                // tunnel's faces look inward, so a player in the tunnel meets its walls; the mouth itself stays open. The spiders move on the
                // navmesh, not by colliding, and a carried victim is placed by script, so neither is held up by it.
                g.layer = 8;   // Room
                try { g.AddComponent<MeshCollider>().sharedMesh = kv.Value; } catch (Exception e) { Plugin.Log.LogWarning("Tarantula burrow: no collider on " + kv.Key + " (" + e.Message + ")."); }
            }
            GameObject f = new GameObject("Floor");
            f.transform.SetParent(holder.transform, false);
            f.AddComponent<MeshFilter>().sharedMesh = Floor();   // (no collider on the dark floor: a ray down the mouth would hit it and sink the spider sitting there; the ground itself is under it)
            MeshRenderer fr = f.AddComponent<MeshRenderer>();
            fr.sharedMaterial = DarkMat(s); fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (layers != 0u) fr.renderingLayerMask = layers;
        }

        // The mouth needs open ground in front of it (Militus, 7 Dec 2026): room to see, charge out, rear up and leap. MinFront metres
        // straight out must be clear for something as wide as the spider's body (it leaps from 7.7 m at this size, after a run-up), and
        // the ground has to carry on out there (no drop, no bank). A spot with no such direction is not used for a burrow.
        internal const float MinFront = 10f, LookFront = 25f;   // (Militus agreed 10 m, and the most open way is preferred)
        private static float Front(Vector3 at, Vector3 d)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            Vector3 o = at + Vector3.up * 1.8f;
            RaycastHit h;
            float len = Physics.SphereCast(o, 1.0f, d, out h, LookFront, mask, QueryTriggerInteraction.Ignore) ? h.distance : LookFront;
            for (float step = 4f; step <= MinFront && step < len; step += 4f)
            {
                // ground out there, within 2.5 m of the burrow's own height
                if (!Physics.Raycast(o + d * step, Vector3.down, out h, 4.3f, mask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.5f) { len = step - 2f; break; }
            }
            return len;
        }
        // (s null: a spider about to be placed; it will be a tarantula if they replace the trapdoor spiders)
        internal static bool Wanted(SandSpiderAI s) { return (s != null ? TarantulaSpider.Is(s) : TarantulaSpider.Replaces) && Plugin.TarantulaOpenBurrow.Value && Ready(); }
        // Is there a way for the mouth to face at this spot? (Always yes for a spider that does not make an open mound.)
        internal static bool ClearFront(SandSpiderAI s, Vector3 at)
        {
            if (!Wanted(s)) return true;
            // from the ground under the spot, as the burrow itself is made, and the same sixteen directions, so the two always agree
            RaycastHit g;
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out g, 10f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) at = g.point;
            for (int i = 0; i < 16; i++) if (Front(at, Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward) >= MinFront) return true;
            return false;
        }

        // Which way the mouth should face at a spot: the most open of sixteen directions that has MinFront clear straight out (the same in
        // every game, the level being the same); the most open of all if none has.
        internal static float BestYaw(Vector3 at, System.Random rnd)
        {
            float best = -1f, yaw = (float)rnd.NextDouble() * 360f; bool bestOk = false;
            float first = 0f;
            for (int i = 0; i < 16; i++)
            {
                float y = first + i * 22.5f;
                Vector3 d = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
                float front = Front(at, d), open = front * 2f;
                bool ok = front >= MinFront;
                for (int j = -1; j <= 1; j += 2)
                {
                    RaycastHit h;
                    open += Physics.Raycast(at + Vector3.up * 1.6f, Quaternion.Euler(0f, j * 25f, 0f) * d, out h, LookFront, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) ? h.distance : LookFront;
                }
                if ((ok && !bestOk) || (ok == bestOk && open > best + 0.5f)) { best = open; yaw = y; bestOk = ok; }
            }
            if (!bestOk) Plugin.Log.LogInfo("Tarantula burrow: no direction with " + MinFront.ToString("0") + " m clear in front at " + at.ToString("F1") + "; its mouth faces the most open way there is.");
            else Plugin.Log.LogInfo("Tarantula burrow: at " + at.ToString("F1") + " its mouth faces " + Mathf.Repeat(yaw, 360f).ToString("0") + " deg, " + Front(at, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward).ToString("0") + " m clear straight out.");
            return yaw;
        }
    }

    // The spider's side of the open burrow: sitting in the mouth, and the look-out that sends it charging.
    internal static class TarantulaSit
    {
        internal const float SitFrom = 0.3f;         // sunk at least this far at its burrow: it is drawn sitting in the mouth
        internal const float SeeFar = 20f;           // how far it sees from the mouth
        internal const float SeeHalfAngle = 35f;     // half the width of what it sees, to each side of straight ahead
        internal const float FeelNear = 3.5f;        // anyone this close to the mouth it notices whichever way they come
        // It does not charge at first sight (Militus, 13 Dec 2026): its alert fills while it can see someone, faster the closer they
        // are, and it charges when full. Seconds to fill: FillNear at FeelNear or closer, FillFar at SeeFar, in between by distance.
        internal const float FillNear = 1f, FillFar = 10f;
        // Crouched it takes this many times as long (Militus, 13 Dec). It has to beat the 1.5 times longer a crouched walk past takes.
        internal const float CrouchSlow = 2.5f;
        internal const float CalmTime = 3f;          // seconds for a full alert to drain once it can see nobody
        internal const float Leash = 35f;            // a day charge: it does not chase further than this from its burrow
        internal const float LoseAfter = 4f, ChargeMax = 40f;

        // Every game: is this tarantula sitting in the mouth of its open burrow right now?
        internal static bool Sitting(SandSpiderAI s, out TrapdoorBurrow.B b)
        {
            b = null;
            if (s == null || s.isEnemyDead || !TrapdoorBurrow.OpenOf(s, out b)) return false;
            if (Trapdoor.DepthOf(s) < SitFrom || TrapdoorGrip.Gripping(s) || Trapdoor.WantsHidden(s) || s.currentlyHeldBody != null) return false;
            return true;
        }

        // Owner, in its burrow by day: has it watched someone long enough to charge them? (About five looks a second.)
        internal static PlayerControllerB Spots(SandSpiderAI s, Trapdoor.TD td, TrapdoorBurrow.B b)
        {
            return Watch(s, b.MouthC + b.MouthA * 0.4f, b.Root.transform.forward, ref td.Alert, ref td.LastLook, ref td.NextLook);
        }

        // The look-out itself, for either tarantula: from 'eye', facing 'ahead'.
        internal static PlayerControllerB Watch(EnemyAI s, Vector3 eye, Vector3 ahead, ref float alert, ref float lastLook, ref float nextLook)
        {
            if (Time.time < nextLook) return null;
            nextLook = Time.time + 0.2f;
            float since = Time.time - lastLook;
            lastLook = Time.time;
            if (since > 1f) { alert = 0f; since = 0f; }   // it had stopped watching (out hunting, mending): it starts over
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.01f) return null;
            ahead.Normalize();
            PlayerControllerB best = null; float bd = 0f, fill = float.MaxValue;   // the one filling it fastest, not just the nearest
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(s, p) || !TarantulaAI.Fair(p)) continue;   // (not a group, not someone it is wary of)
                Vector3 chest = p.transform.position + Vector3.up * 1.0f;
                Vector3 to = chest - eye; float d = to.magnitude;
                if (d >= SeeFar) continue;
                float seconds = Mathf.Lerp(FillNear, FillFar, Mathf.InverseLerp(FeelNear, SeeFar, d)) * (p.isCrouching ? CrouchSlow : 1f);
                if (seconds >= fill) continue;
                if (d > FeelNear)
                {
                    Vector3 flat = to; flat.y = 0f;
                    if (Mathf.Abs(to.y) > 5f || Vector3.Angle(ahead, flat) > SeeHalfAngle) continue;
                    if (Physics.Linecast(eye, chest, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                }
                bd = d; fill = seconds; best = p;
            }
            if (best == null)
            {
                if (alert > 0f)
                {
                    alert -= since / CalmTime;
                    if (alert <= 0f) { alert = 0f; Plugin.Log.LogInfo("[TARMETER] t=" + Time.time.ToString("0.0") + " it has calmed down."); }
                }
                return null;
            }
            if (alert <= 0f) Plugin.Log.LogInfo("[TARMETER] t=" + Time.time.ToString("0.0") + " it notices player " + best.playerClientId + " at " + bd.ToString("0.0") + " m" + (best.isCrouching ? ", crouched." : "."));
            alert += since / fill;
            if (alert < 1f) return null;
            Plugin.Log.LogInfo("[TARMETER] t=" + Time.time.ToString("0.0") + " alert full, player " + best.playerClientId + " at " + bd.ToString("0.0") + " m.");
            alert = 0f;
            return best;
        }
    }
}
