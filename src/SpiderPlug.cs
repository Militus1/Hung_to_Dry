// A jumping spider that Injury Overhaul has left bleeding lays a patch of webbing over the wound once it is left alone, and the
// bleeding stops. Jumpers only (Militus, 23 Dec: they are the clever ones); the other spiders bleed on. What it has already lost
// stays lost. Only there with Injury Overhaul's monster wounds (BeastBleedCompat.cs hands us its classes); with "Monsters bleed" at
// 0 there are no wounds, so nothing happens. The host decides; every game then closes its own copy of the wounds and shows the patch.
//   Its wounds are InjuryOverhaul.BeastWounds on the monster: a list "cuts", each with what is still to drain (Left) and where it is
//   (Bone, Local, Dir), and "debt", the part-point drained but not yet taken.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderPlug
    {
        internal const string Name = "HungToDry_SpiderPlug";

        private const float QuietFor = 3f, DabFor = 1.5f;           // unhurt this long, then this long over the wound
        private const float StartClear = 8f, StopClear = 5f;        // no player this near to begin, or to carry on
        private const float StillWithin = 0.5f;                     // it has to stay put to finish
        private const float WorthIt = 0.15f;                        // less than this left to drain: it has all but stopped by itself
        private const int MostDabs = 5;
        private const string DabName = "HtD_SilkPlug";

        private class State { public float Total, QuietSince, DabUntil; public Vector3 From; public bool Held; public int Behaviour; public PlayerControllerB Target; }

        private static Type woundsType;
        private static FieldInfo cutsField, debtField, dyingField, leftField, boneField, localField;
        private static readonly Dictionary<EnemyAI, State> states = new Dictionary<EnemyAI, State>();
        private static readonly List<EnemyAI> gone = new List<EnemyAI>();
        private static SpiderPlugRunner runner;
        private static float nextLook;

        internal static void Setup(Assembly injuryOverhaul)
        {
            Type wounds = injuryOverhaul.GetType("InjuryOverhaul.BeastWounds");
            Type cut = wounds != null ? wounds.GetNestedType("Cut", BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (cut != null)
            {
                cutsField = AccessTools.Field(wounds, "cuts"); debtField = AccessTools.Field(wounds, "debt"); dyingField = AccessTools.Field(wounds, "dying");
                leftField = AccessTools.Field(cut, "Left"); boneField = AccessTools.Field(cut, "Bone"); localField = AccessTools.Field(cut, "Local");
            }
            if (cutsField == null || debtField == null || dyingField == null || leftField == null || boneField == null || localField == null)
            {
                SafeStart.Warn("Injury Overhaul spiders plugging wounds", "Injury Overhaul's wounds are not as expected; bleeding spiders will not plug them.");
                return;
            }
            woundsType = wounds;
            if (runner != null) return;
            GameObject go = new GameObject("HungToDry_SpiderPlug");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<SpiderPlugRunner>();
        }

        // the wild jumping spiders; the named one doesn't bleed at all (BeastBleedCompat.cs)
        private static bool Ours(EnemyAI e)
        {
            JumpingSpiderAI jumper = e as JumpingSpiderAI;
            return jumper != null && !SpiderPet.Is(jumper);
        }

        private static Component Wounds(EnemyAI e) { return woundsType != null && e != null ? e.GetComponent(woundsType) : null; }

        // ---- the host ----

        internal static void Tick()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || !nm.IsServer || RoundManager.Instance == null) { ReleaseAll(); return; }
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.2f;

            // whatever is no longer looked at below is let go first, or it would be held still for good
            gone.Clear();
            foreach (EnemyAI e in states.Keys) if (e == null || e.isEnemyDead || !RoundManager.Instance.SpawnedEnemies.Contains(e) || Wounds(e) == null || !Ours(e)) gone.Add(e);
            foreach (EnemyAI e in gone) Release(e, "nothing to plug any more");

            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (e == null || e.isEnemyDead) continue;
                Component wounds = Wounds(e);
                if (wounds == null || !Ours(e)) continue;
                try { Look(e, wounds); }
                catch (Exception ex) { Plugin.Dbg("[HTD-PLUG] " + e.enemyType.enemyName + ": " + ex.Message); Release(e, "an error"); }
            }
        }

        private static void Release(EnemyAI e, string why)
        {
            State s;
            if (!states.TryGetValue(e, out s)) return;
            if (e != null) Stop(e, s, why);
            states.Remove(e);
        }

        private static void ReleaseAll()
        {
            if (states.Count == 0) return;
            foreach (EnemyAI e in new List<EnemyAI>(states.Keys)) Release(e, "the session ended");
        }

        private static void Look(EnemyAI e, Component wounds)
        {
            IList cuts = (IList)cutsField.GetValue(wounds);
            float total = 0f;
            foreach (object cut in cuts) total += (float)leftField.GetValue(cut);

            State s;
            if (!states.TryGetValue(e, out s))
            {
                if (total < WorthIt) return;
                states[e] = s = new State();
            }
            bool fresh = total > s.Total + 0.01f;   // what is left only falls, unless it was wounded again
            s.Total = total;
            if (fresh) { Stop(e, s, "hit again"); return; }
            if (total < WorthIt || (bool)dyingField.GetValue(wounds)) { Release(e, "nothing left to plug"); return; }

            if (s.DabUntil <= 0f)
            {
                if (Time.time - s.QuietSince < QuietFor || e.stunNormalizedTimer > 0f || PlayerNear(e, StartClear) || ((JumpingSpiderAI)e).Hunting) return;
                s.Behaviour = e.currentBehaviourStateIndex; s.Target = e.targetPlayer;
                s.DabUntil = Time.time + DabFor;
                s.From = e.transform.position;
                if (e.agent != null && e.agent.enabled && e.agent.isOnNavMesh && !e.agent.isStopped) { e.agent.isStopped = true; s.Held = true; }
                Plugin.Dbg("[HTD-PLUG] " + e.enemyType.enemyName + " stops to plug its wound (" + total.ToString("0.0") + " still to bleed).");
                return;
            }
            if (e.stunNormalizedTimer > 0f || PlayerNear(e, StopClear)) { Stop(e, s, "disturbed"); return; }
            if (((JumpingSpiderAI)e).Hunting || e.currentBehaviourStateIndex != s.Behaviour || (e.targetPlayer != null && e.targetPlayer != s.Target)) { Stop(e, s, "it has something else to do"); return; }
            if ((e.transform.position - s.From).sqrMagnitude > StillWithin * StillWithin) { Stop(e, s, "it moved off"); return; }
            if (Time.time < s.DabUntil) return;

            Stop(e, s, null);
            states.Remove(e);
            Plugin.Dbg("[HTD-PLUG] " + e.enemyType.enemyName + " plugged its wound at " + e.enemyHP + " health.");
            Vector3 spot;
            bool marked = Close(wounds, out spot);
            Tell(e, marked, spot);   // first, so a drawing fault can't keep the others bleeding
            if (marked) Lay(e, spot);
        }

        private static void Stop(EnemyAI e, State s, string why)
        {
            s.QuietSince = Time.time;   // the quiet wait starts over, dabbing or not
            if (s.DabUntil <= 0f) return;
            s.DabUntil = 0f;
            if (s.Held && e.agent != null && e.agent.enabled && e.agent.isOnNavMesh) e.agent.isStopped = false;
            s.Held = false;
            if (why != null) Plugin.Dbg("[HTD-PLUG] " + e.enemyType.enemyName + " breaks off: " + why + ".");
        }

        // the spiders set their own speed every frame, so it is held down after them
        internal static void Hold()
        {
            foreach (KeyValuePair<EnemyAI, State> kv in states)
            {
                EnemyAI e = kv.Key;
                if (!kv.Value.Held || e == null || e.agent == null || !e.agent.enabled || !e.agent.isOnNavMesh) continue;
                e.agent.isStopped = true;
                e.agent.velocity = Vector3.zero;
            }
        }

        private static bool PlayerNear(EnemyAI e, float within)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && (p.transform.position - e.transform.position).sqrMagnitude < within * within) return true;
            return false;
        }

        // ---- every game ----

        // The spot goes along, in the spider's own space: a game that joined after the blow has no wound to read it from.
        private static void Tell(EnemyAI e, bool marked, Vector3 spot)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm.CustomMessagingManager == null) return;
                using (FastBufferWriter w = new FastBufferWriter(40, Allocator.Temp))
                {
                    w.WriteValueSafe(e.NetworkObjectId);
                    w.WriteValueSafe(marked);
                    w.WriteValueSafe(e.transform.InverseTransformPoint(spot));
                    foreach (ulong id in nm.ConnectedClientsIds)
                        if (id != NetworkManager.ServerClientId) nm.CustomMessagingManager.SendNamedMessage(Name, id, w);
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[HTD-PLUG] message failed: " + ex.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (sender != NetworkManager.ServerClientId || NetworkManager.Singleton.IsServer) return;
                ulong id; bool marked; Vector3 spot;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out marked); reader.ReadValueSafe(out spot);
                NetworkObject no;
                if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) return;
                EnemyAI e = no.GetComponent<EnemyAI>();
                if (e == null) return;
                Component wounds = Wounds(e);
                if (wounds != null) Close(wounds, out _);
                if (marked) Lay(e, e.transform.TransformPoint(spot));
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[HTD-PLUG] message read failed: " + ex.Message); }
        }

        // no wound bleeds any more; true with the newest one's place, where the patch goes
        private static bool Close(Component wounds, out Vector3 spot)
        {
            spot = Vector3.zero;
            IList cuts = (IList)cutsField.GetValue(wounds);
            object cut = cuts.Count > 0 ? cuts[cuts.Count - 1] : null;
            cuts.Clear();
            debtField.SetValue(wounds, 0f);
            Transform bone = cut != null ? (Transform)boneField.GetValue(cut) : null;
            if (bone == null) return false;
            spot = bone.TransformPoint((Vector3)localField.GetValue(cut));
            return true;
        }

        // ---- the patch ----

        private const string PatchFile = "jumper_plug_patch.obj";   // models\spiderplug\build_plug.py: flat, about 1 in radius, facing +Z
        // in the spider model's own units (its body is about 0.9 wide): the size picked from the render, and the gap over the fur
        private const float PatchRadius = 0.085f, PatchLift = 0.007f, PatchLayers = 0.03f;

        // white silk, and where the wound was a faint pale blue stain (spider blood): paler round its rim
        private static readonly Color[] Tints = { new Color(0.92f, 0.93f, 0.94f), new Color(0.76f, 0.84f, 0.93f), new Color(0.60f, 0.74f, 0.90f) };
        private const float StainRim = 0.50f, StainCore = 0.32f;   // of the patch's radius, before the outline is made uneven

        private static Material[] silks;
        private static bool noShader;
        private static Vector3[] flat;
        private static Vector2[] flatUv;
        private static int[][] flatTris;   // one list per tint

        // the medic wraps' silk, tinted
        private static Material[] PatchSilk()
        {
            if (silks != null && silks[0] != null) return silks;
            Shader lit = Shader.Find("HDRP/Lit");
            if (lit == null)
            {
                if (!noShader) Plugin.Log.LogWarning("[HTD-PLUG] the HDRP/Lit shader was not found; jumpers close their wounds with no patch shown.");
                noShader = true;
                return null;
            }
            Texture2D silk = MedicVisuals.SilkTexture();
            silks = new Material[Tints.Length];
            for (int i = 0; i < silks.Length; i++)
            {
                silks[i] = new Material(lit) { name = "HtdPlugSilk" };
                if (silk != null) silks[i].SetTexture("_BaseColorMap", silk);
                silks[i].SetColor("_BaseColor", Tints[i]);
                silks[i].SetFloat("_Smoothness", 0f);
            }
            return silks;
        }

        // which tint a face of the flat patch takes, by how far its middle is from the wound
        private static int TintAt(Vector3 middle)
        {
            float angle = Mathf.Atan2(middle.y, middle.x);
            float r = new Vector2(middle.x, middle.y).magnitude / (1f + 0.22f * Mathf.Sin(3f * angle + 0.6f) + 0.13f * Mathf.Sin(7f * angle + 2f));
            return r < StainCore ? 2 : r < StainRim ? 1 : 0;
        }

        private static bool LoadFlat()
        {
            if (flat != null) return flat.Length > 0;
            List<Vector3> v = new List<Vector3>(), outV = new List<Vector3>();
            List<Vector2> t = new List<Vector2>(), outT = new List<Vector2>();
            List<int> tris = new List<int>();
            try
            {
                CultureInfo ci = CultureInfo.InvariantCulture;
                foreach (string line in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), PatchFile)))
                {
                    string[] p = line.Split(' ');
                    if (p[0] == "v") v.Add(new Vector3(float.Parse(p[1], ci), float.Parse(p[2], ci), float.Parse(p[3], ci)));
                    else if (p[0] == "vt") t.Add(new Vector2(float.Parse(p[1], ci), float.Parse(p[2], ci)));
                    else if (p[0] == "f")
                    {
                        int first = outV.Count;
                        for (int i = 1; i < p.Length; i++)
                        {
                            string[] c = p[i].Split('/');
                            outV.Add(v[int.Parse(c[0], ci) - 1]); outT.Add(t[int.Parse(c[1], ci) - 1]);
                            if (i >= 3) { tris.Add(first); tris.Add(first + i - 2); tris.Add(first + i - 1); }
                        }
                    }
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[HTD-PLUG] " + PatchFile + " could not be read (" + ex.Message + "); wounds are closed with no patch shown."); outV.Clear(); }
            flat = outV.ToArray(); flatUv = outT.ToArray();
            List<int>[] byTint = { new List<int>(), new List<int>(), new List<int>() };
            if (flat.Length > 0)
                for (int i = 0; i + 2 < tris.Count; i += 3)
                    byTint[TintAt((flat[tris[i]] + flat[tris[i + 1]] + flat[tris[i + 2]]) / 3f)].AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            flatTris = Array.ConvertAll(byTint, l => l.ToArray());
            return flat.Length > 0;
        }

        // The flat patch, laid on top of the head or the abdomen (whichever is nearer the wound) and riding it. Injury Overhaul's wound
        // point is only an estimate on the box round the whole spider, legs and air included, so the nearest point to it is often a leg
        // or the belly, where nobody sees the patch. The jumper is one skinned mesh ("skin", JumperModel.CreateMerged), so it is posed
        // here from its bones: that also tells which part each point belongs to.
        private static void Lay(EnemyAI e, Vector3 wound)
        {
            Material[] silk = PatchSilk();
            if (silk == null || !LoadFlat()) return;
            if (e.GetComponentsInChildren<SpiderPlugShow>(true).Length >= MostDabs) return;

            List<Renderer> body = new List<Renderer>();
            SkinnedMeshRenderer skin = null;
            foreach (Renderer r in e.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || r.name == DabName || r.name.StartsWith("MapDot")) continue;   // the radar dot is never hidden
                body.Add(r);
                if (r.name == "skin") skin = r as SkinnedMeshRenderer;
            }
            if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable) { Plugin.Dbg("[HTD-PLUG] no jumper skin to lay the patch on."); return; }

            Mesh of = skin.sharedMesh;
            Transform[] bones = skin.bones;
            Matrix4x4[] bind = of.bindposes, pose = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) pose[i] = bones[i].localToWorldMatrix * bind[i];
            Vector3[] skinned = of.vertices;
            BoneWeight[] weights = of.boneWeights;
            for (int i = 0; i < skinned.Length; i++)
                skinned[i] = pose[weights[i].boneIndex0].MultiplyPoint3x4(skinned[i]);   // every point of this model follows one bone

            int part = -1;
            Vector3 middle = Vector3.zero;
            float best = float.MaxValue;
            for (int b = 0; b < bones.Length; b++)
            {
                if (bones[b].name != "body" && bones[b].name != "abdomen") continue;
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < skinned.Length; i++) if (weights[i].boneIndex0 == b) { sum += skinned[i]; count++; }
                if (count == 0) continue;
                Vector3 centroid = sum / count;
                float d = (centroid - wound).sqrMagnitude;
                if (d < best) { best = d; part = b; middle = centroid; }
            }
            if (part < 0) { Plugin.Dbg("[HTD-PLUG] no head or abdomen to lay the patch on."); return; }

            float unit = Mathf.Abs(skin.transform.lossyScale.x), radius = PatchRadius * unit;
            // up from the part's middle, leaning to the side the wound was on
            Vector3 up = pose[part].MultiplyVector(Vector3.up).normalized, side = Vector3.ProjectOnPlane(wound - middle, up);
            Vector3 n = (up + side.normalized * 0.6f).normalized;

            // that part's own faces only, so a leg or a palp over it can't pull the patch up to it
            List<Vector3> own = new List<Vector3>();
            int[] all = of.triangles;
            for (int i = 0; i + 2 < all.Length; i += 3)
                if (weights[all[i]].boneIndex0 == part) { own.Add(skinned[all[i]]); own.Add(skinned[all[i + 1]]); own.Add(skinned[all[i + 2]]); }
            float depthTo;
            Vector3 high = middle + n * unit * 2f;
            if (!Cast(own, high, -n, out depthTo)) { Plugin.Dbg("[HTD-PLUG] no surface to lay the patch on."); return; }
            Vector3 centre = high - n * depthTo;
            List<Vector3> faces = new List<Vector3>();
            float within = radius * 2.5f * radius * 2.5f;
            for (int i = 0; i + 2 < own.Count; i += 3)
                if ((own[i] - centre).sqrMagnitude <= within || (own[i + 1] - centre).sqrMagnitude <= within || (own[i + 2] - centre).sqrMagnitude <= within)
                { faces.Add(own[i]); faces.Add(own[i + 1]); faces.Add(own[i + 2]); }
            Plugin.Dbg("[HTD-PLUG] patch on the " + bones[part].name + ", " + Vector3.Distance(centre, wound).ToString("0.00") + " m from the recorded wound.");

            Vector3 right = Vector3.Cross(Mathf.Abs(n.y) > 0.95f ? Vector3.forward : Vector3.up, n).normalized, top = Vector3.Cross(n, right);

            Vector3[] verts = new Vector3[flat.Length];
            Dictionary<Vector3, Vector3> laid = new Dictionary<Vector3, Vector3>();   // the faces share corners: cast each once
            for (int i = 0; i < flat.Length; i++)
            {
                if (laid.TryGetValue(flat[i], out verts[i])) continue;
                Vector3 p = centre + (right * flat[i].x + top * flat[i].y) * radius;
                float depth;   // down from 2 radii above; off the edge of the part it stays level with the wound
                if (!Cast(faces, p + n * radius * 2f, -n, out depth) || depth > radius * 2.6f) depth = radius * 2f;
                verts[i] = laid[flat[i]] = p + n * (radius * 2f - depth + (PatchLift + flat[i].z * PatchLayers) * unit);
            }

            int[][] tris = Array.ConvertAll(flatTris, l => (int[])l.Clone());
            foreach (int[] l in tris)
                for (int i = 0; i < l.Length; i += 3)   // every face toward the outside, or it isn't drawn
                    if (Vector3.Dot(Vector3.Cross(verts[l[i + 1]] - verts[l[i]], verts[l[i + 2]] - verts[l[i]]), n) < 0f)
                    { int swap = l[i + 1]; l[i + 1] = l[i + 2]; l[i + 2] = swap; }

            GameObject patch = new GameObject(DabName);
            patch.transform.position = centre;
            for (int i = 0; i < verts.Length; i++) verts[i] = patch.transform.InverseTransformPoint(verts[i]);
            Mesh mesh = new Mesh { name = DabName, vertices = verts, uv = flatUv, subMeshCount = tris.Length };
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            patch.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mine = patch.AddComponent<MeshRenderer>();
            mine.sharedMaterials = silk;
            mine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mine.renderingLayerMask = skin.renderingLayerMask;
            patch.layer = skin.gameObject.layer;
            patch.transform.SetParent(bones[part], true);
            SpiderPlugShow show = patch.AddComponent<SpiderPlugShow>();
            show.Mine = mine; show.Body = body; show.Mesh = mesh;
        }

        // the nearest face a ray meets (Moller-Trumbore, either side)
        private static bool Cast(List<Vector3> tris, Vector3 from, Vector3 dir, out float nearest)
        {
            nearest = float.MaxValue;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 ab = tris[i + 1] - tris[i], ac = tris[i + 2] - tris[i], p = Vector3.Cross(dir, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                Vector3 s = from - tris[i];
                float u = Vector3.Dot(s, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, ab);
                float w = Vector3.Dot(dir, q) / det;
                if (w < 0f || u + w > 1f) continue;
                float d = Vector3.Dot(ac, q) / det;
                if (d > 0f && d < nearest) nearest = d;
            }
            return nearest < float.MaxValue;
        }
    }

    // by its mood alone: its prey and victim stay set long after it has stopped caring (a greeting sets victim; a blow leaves prey)
    public partial class JumpingSpiderAI
    {
        internal bool Hunting { get { return mood == Mood.Stalk || mood == Mood.Coil || mood == Mood.Pounce || mood == Mood.Tell || mood == Mood.Air || mood == Mood.Drop || mood == Mood.Mount || mood == Mood.Latch; } }
    }
    // shown only while the spider itself is drawn
    internal class SpiderPlugShow : MonoBehaviour
    {
        internal Renderer Mine;
        internal List<Renderer> Body;
        internal Mesh Mesh;

        private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }

        private void LateUpdate()
        {
            if (Mine == null || Body == null) return;
            bool shown = Body.Count == 0;
            foreach (Renderer r in Body) if (r != null && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy) { shown = true; break; }
            Mine.enabled = shown;
        }
    }

    internal class SpiderPlugRunner : MonoBehaviour
    {
        private void Update() { SpiderPlug.Tick(); }
        private void LateUpdate() { SpiderPlug.Hold(); }
    }
}
