// Silk-wrapped bundles in and around the orb weaver's web (Militus, 25 Dec: "arachnophilia style cocoons to the orb weavers web
// scattered around it"). Decoration only: no colliders, no prompt, nothing falls, nothing inside.
// The layout comes from the web's own shape and seed, so every game gets the same one without a message. All of a web's bundles are
// merged into ONE mesh (the game's cocoon mesh, smoothed by RoundCocoon) under the web's object, so they go and are spun again with it.
// Their silk threads are a second mesh beside it. Some hang inward of the rim, where a caught player can be: the bundles near a
// player on their way up, stuck or hanging are left out of both meshes until the player is down (KeepClear / Release; every game
// does this from its own copy of the catch, so no message). The same hides the bundles by the spider's own line while it is
// away from the hub. Log tag [ORBCOCOON].
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OrbWebCocoons
    {
        internal struct Bundle
        {
            internal Vector3 Centre, Axis;   // Axis: unit vector along the bundle's length
            internal float Length, Fat, Roll;
            internal float Radius { get { return Length * HalfWidth * Fat; } }
        }

        internal struct Thread { internal Vector3 A, B; internal float Width; internal int Owner; }   // Owner: its bundle's place in the list

        private const float HalfWidth = 0.145f;   // the cocoon mesh is about 4.4 x 3.4 x 15.3: half its width per metre of length
        private const float CaughtReach = 0.85f;  // players are wrapped and stuck inside this (OrbWeaverAI.RimAbove)
        private const float HeadRoom = 2.8f;      // a hanging bundle's bottom stays this far over the floor under the hub

        private const float HubClear = 3f;        // inward bundles stay this far (flat) from the hub, where the spider rests
        private const float PlayerClear = 1.5f;   // a bundle whose end comes this near a caught player is hidden while they are there

        private struct Kept { internal int Web; internal Vector3 Sheet, Floor; }
        private static readonly Dictionary<int, Kept> KeptClear = new Dictionary<int, Kept>();          // by player (spider: below 0)
        private static readonly Dictionary<int, OrbWebCocoonView> Views = new Dictionary<int, OrbWebCocoonView>();   // by web

        internal static void Plan(OrbWeb w, List<Bundle> bundles, List<Thread> silk)
        {
            System.Random rnd = new System.Random(w.Seed ^ 0x434F434F);   // its own stream: the web's torn gaps stay as they were
            float around = 0f;
            for (int i = 0; i < 24; i++) around += Vector3.Distance(w.Outline(Mathf.PI * i / 12f), w.Outline(Mathf.PI * (i + 1) / 12f));
            int hanging = Mathf.Clamp(Mathf.RoundToInt(around / 6f), 5, 14);
            int inward = Hanging(w, rnd, Mathf.RoundToInt(hanging * 0.7f), true, bundles, silk);
            Hanging(w, rnd, hanging - inward, false, bundles, silk);   // a small web has no room inward: they stay at the rim
            OnSheet(w, rnd, Mathf.Clamp(Mathf.RoundToInt(around / 8f), 3, 9), bundles, silk);
            OnGuyLines(w, rnd, bundles);
        }

        private static float Between(System.Random rnd, float a, float b) { return a + (b - a) * (float)rnd.NextDouble(); }

        // Out from the hub along one of the web's spokes (their strands have no sag or torn gaps, so a thread's top meets silk),
        // and how far the edge is that way. Steps of 7 spokes visit all 24 before repeating.
        private static Vector3 Spoke(OrbWeb w, int start, int i, out float edge)
        {
            Vector3 d = w.Outline(Mathf.PI * 2f * ((start + i * 7) % OrbWeb.Radials) / OrbWeb.Radials) - w.Hub;
            edge = d.magnitude;
            return d / Mathf.Max(0.01f, edge);
        }

        private static bool Crowded(List<Bundle> bundles, Bundle b)
        {
            foreach (Bundle o in bundles) if ((o.Centre - b.Centre).magnitude < (o.Length + b.Length) * 0.45f) return true;
            return false;
        }

        // Under the sheet on a thread: just inside the rim, or (inward) in the middle band. Some have a smaller one beside them.
        // Returns how many spokes got one.
        private static int Hanging(OrbWeb w, System.Random rnd, int want, bool inward, List<Bundle> bundles, List<Thread> silk)
        {
            int start = rnd.Next(OrbWeb.Radials), made = 0;
            for (int i = 0; i < OrbWeb.Radials && made < want; i++)
            {
                float edge;
                Vector3 dir = Spoke(w, start, i, out edge);
                float u = (float)rnd.NextDouble();
                float length = Mathf.Lerp(0.6f, 1.6f, u * u), fat = Between(rnd, 1.15f, 1.6f);
                float far = inward ? edge * 0.72f : edge - length * HalfWidth * fat - 0.1f;
                float near = inward ? Mathf.Max(edge * 0.4f, HubClear) : Mathf.Max(edge * 0.9f, far - 0.7f);
                float reach = Between(rnd, near, far);
                float drop = Mathf.Min(Between(rnd, 1.2f, 2.3f), w.Height - HeadRoom - length);
                bool pair = rnd.NextDouble() < 0.35;
                if (drop < 1.2f || (inward ? near > far : reach < edge * (CaughtReach + 0.01f))) continue;
                Vector3 top = w.Hub + dir * reach;
                if (!Hang(rnd, top, top + Vector3.down * drop, length, fat, bundles, silk)) continue;
                made++;
                // two more lines from further along the same spoke, so it hangs as if it was swung round in silk
                Vector3 head = silk[silk.Count - 1].B;
                int owner = bundles.Count - 1;
                silk.Add(new Thread { A = w.Hub + dir * Mathf.Min(reach + 0.35f, edge), B = head, Width = 0.018f, Owner = owner });
                silk.Add(new Thread { A = w.Hub + dir * (reach - 0.55f), B = head, Width = 0.014f, Owner = owner });
                if (!pair) continue;
                float small = length * Between(rnd, 0.5f, 0.65f);
                float lower = Mathf.Min(drop + Between(rnd, -0.1f, 0.5f), w.Height - HeadRoom - small);
                Vector3 beside = top + Vector3.down * lower + Vector3.Cross(Vector3.up, dir) * (length * 0.4f + 0.2f);
                Vector3 off = beside - w.Hub; off.y = 0f;
                bool fits = inward ? off.magnitude >= HubClear : w.Reach(beside) > CaughtReach + 0.01f;
                if (lower >= 1.2f && fits) Hang(rnd, top, beside, small, fat, bundles, silk);
            }
            return made;
        }

        // One bundle with its head at `head`, on a thread from `top` in the sheet.
        private static bool Hang(System.Random rnd, Vector3 top, Vector3 head, float length, float fat, List<Bundle> bundles, List<Thread> silk)
        {
            Vector3 axis = (Vector3.up + new Vector3(Between(rnd, -0.18f, 0.18f), 0f, Between(rnd, -0.18f, 0.18f))).normalized;
            Bundle b = new Bundle { Centre = head - axis * (length * 0.5f), Axis = axis, Length = length, Fat = fat, Roll = Between(rnd, 0f, 360f) };
            if (Crowded(bundles, b)) return false;
            bundles.Add(b);
            silk.Add(new Thread { A = top, B = head - axis * (length * 0.04f), Width = 0.035f, Owner = bundles.Count - 1 });   // the thread ends just inside the wrap
            return true;
        }

        // Stuck flat in the sheet along the rim, with a few strands pulled tight under each. Only where the rim is wide enough
        // to stay clear of a stuck player (webs under about 8 m across get none).
        private static void OnSheet(OrbWeb w, System.Random rnd, int want, List<Bundle> bundles, List<Thread> silk)
        {
            int start = rnd.Next(OrbWeb.Radials);
            for (int i = 0, made = 0; i < OrbWeb.Radials && made < want; i++)
            {
                float edge;
                Vector3 dir = Spoke(w, start, i, out edge);
                float length = Between(rnd, 0.55f, 1.2f), fat = Between(rnd, 1.25f, 1.8f), radius = length * HalfWidth * fat;
                float near = edge * CaughtReach + 0.45f + radius, far = edge - radius - 0.05f;
                if (near > far) continue;
                float reach = Between(rnd, near, far);
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 axis = (side + dir * Between(rnd, -0.2f, 0.2f)).normalized;
                Bundle b = new Bundle { Centre = w.Hub + dir * reach + Vector3.down * (radius * 0.45f), Axis = axis, Length = length, Fat = fat, Roll = Between(rnd, 0f, 360f) };
                if (w.Reach(b.Centre) > 0.99f || Crowded(bundles, b)) continue;
                bundles.Add(b);
                made++;
                int owner = bundles.Count - 1;
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 along = axis * (k * length * 0.28f);
                    Vector3 under = b.Centre + along + Vector3.down * (radius * (k == 0 ? 1f : 0.85f));
                    Vector3 skew = axis * Between(rnd, -0.25f, 0.25f);
                    Vector3 mid = b.Centre + along; mid.y = w.Hub.y;
                    silk.Add(new Thread { A = mid + dir * (radius + 0.25f) + skew, B = under, Width = 0.016f, Owner = owner });
                    silk.Add(new Thread { A = under, B = mid - dir * (radius + 0.25f) - skew, Width = 0.016f, Owner = owner });
                }
            }
        }

        // Out past the sheet, wrapped round the guy lines that run to the walls (only lines long enough to hold one).
        private static void OnGuyLines(OrbWeb w, System.Random rnd, List<Bundle> bundles)
        {
            Vector3[] dirs = { w.Right, -w.Right, w.Fwd, -w.Fwd };   // same order as OrbWeb.Anchor
            int[] quarters = { 0, 2, 1, 3 };                         // quarter turns round the outline to each of them
            for (int i = 0; i < dirs.Length; i++)
            {
                if (w.Anchor[i] < 0.9f) continue;
                Vector3 from = w.Outline(Mathf.PI * 0.5f * quarters[i]);
                Vector3 dir = dirs[i];
                float length = Mathf.Min(Between(rnd, 0.45f, 0.9f), w.Anchor[i] * 0.6f), fat = Between(rnd, 1.2f, 1.6f);
                Bundle b = new Bundle { Centre = from + dir * (w.Anchor[i] * Between(rnd, 0.4f, 0.6f)) + Vector3.down * (length * HalfWidth * fat * 0.3f),
                    Axis = dir, Length = length, Fat = fat, Roll = Between(rnd, 0f, 360f) };
                if (!Crowded(bundles, b)) bundles.Add(b);
            }
        }

        // ---------------- drawing
        // The game's cocoon mesh and material, or false where there is nothing to draw with (no readable copy; a game without
        // graphics reads it back as all zeros).
        internal static bool Look(out Mesh mesh, out Material material)
        {
            mesh = RoundCocoon.Get();
            EnemyType bt = BunkerSpiderType.Get();
            SandSpiderAI spider = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>(true) : null;
            material = spider != null ? spider.playerBodyWebMat : null;
            return mesh != null && material != null && mesh.bounds.size.sqrMagnitude > 0.000001f;
        }

        // ---------------- keeping clear of a caught player
        // Seen from above, their way goes from where they were grabbed to where they stick on the sheet (and back down).
        internal static bool Near(Bundle b, Vector3 sheet, Vector3 floor)
        {
            Vector2 p = new Vector2(b.Centre.x, b.Centre.z), a = new Vector2(sheet.x, sheet.z), ab = new Vector2(floor.x, floor.z) - a;
            float along = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (p - (a + ab * along)).magnitude < PlayerClear + b.Length * 0.5f;
        }

        internal static bool Hidden(int web, Bundle b)
        {
            foreach (Kept k in KeptClear.Values) if (k.Web == web && Near(b, k.Sheet, k.Floor)) return true;
            return false;
        }

        internal static void KeepClear(OrbWeb w, int key, Vector3 sheet, Vector3 floor)
        {
            KeptClear[key] = new Kept { Web = w.Id, Sheet = sheet, Floor = floor };
            Redraw(w.Id, "kept clear of " + Who(key));
        }

        internal static void Release(int key)
        {
            Kept k;
            if (!KeptClear.TryGetValue(key, out k)) return;
            KeptClear.Remove(key);
            Redraw(k.Web, Who(key) + (key < 0 ? " is done" : " is down"));
        }

        // Keys below zero are a web's own spider on its line (OrbWeaverAI.KeepDropClear).
        private static string Who(int key) { return key < 0 ? "the spider's way" : "player " + key; }

        internal static void Reset() { KeptClear.Clear(); Views.Clear(); }

        private static void Redraw(int web, string why)
        {
            OrbWebCocoonView view;
            if (!Views.TryGetValue(web, out view) || view == null) return;
            int shown = view.Draw();
            Plugin.Log.LogInfo("[ORBCOCOON] web " + web + ": " + shown + " of " + view.Bundles.Count + " bundles showing (" + why + ").");
        }

        // Two child objects under the web, built around the hub like the web's own mesh: every bundle in one, their threads in the other.
        internal static void Attach(GameObject web, OrbWeb w, List<Bundle> bundles, List<Thread> silk, Mesh cocoon, Material wrap, Material strand)
        {
            if (bundles.Count == 0) return;
            OrbWebCocoonView view = web.AddComponent<OrbWebCocoonView>();
            view.Web = w; view.Bundles = bundles; view.Threads = silk; view.Cocoon = cocoon;
            view.Wrapped = Child(web, "Cocoons", wrap);
            view.Silk = Child(web, "CocoonSilk", strand);
            Views[w.Id] = view;
            int shown = view.Draw();
            Plugin.Log.LogInfo("[ORBCOCOON] web " + w.Id + ": " + bundles.Count + " bundles, " + (shown > 0 ? view.Wrapped.sharedMesh.triangles.Length / 3 : 0) + " triangles.");
        }

        private static MeshFilter Child(GameObject web, string name, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(web.transform, false);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go.AddComponent<MeshFilter>();
        }

        internal static Mesh Merge(OrbWeb w, List<Bundle> bundles, Mesh cocoon)
        {
            Vector3 size = cocoon.bounds.size;
            int longest = 0;
            if (size.y > size.x) longest = 1;
            if (size.z > size[longest]) longest = 2;
            Vector3 meshAxis = Vector3.zero; meshAxis[longest] = 1f;
            List<CombineInstance> parts = new List<CombineInstance>();
            foreach (Bundle b in bundles)
            {
                float k = b.Length / size[longest];
                Vector3 scale = Vector3.one * (k * b.Fat); scale[longest] = k;
                Matrix4x4 place = Matrix4x4.TRS(b.Centre - w.Hub, Quaternion.AngleAxis(b.Roll, b.Axis) * Quaternion.FromToRotation(meshAxis, b.Axis), Vector3.one)
                    * Matrix4x4.Scale(scale) * Matrix4x4.Translate(-cocoon.bounds.center);
                for (int s = 0; s < cocoon.subMeshCount; s++) parts.Add(new CombineInstance { mesh = cocoon, subMeshIndex = s, transform = place });
            }
            Mesh merged = new Mesh { name = "OrbWebCocoons" };
            if (cocoon.vertexCount * parts.Count > 65000) merged.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            merged.CombineMeshes(parts.ToArray(), true, true);
            return merged;
        }
    }

    // Holds one web's bundle layout so its two meshes can be built again without the hidden ones.
    internal sealed class OrbWebCocoonView : MonoBehaviour
    {
        internal OrbWeb Web;
        internal List<OrbWebCocoons.Bundle> Bundles;
        internal List<OrbWebCocoons.Thread> Threads;
        internal Mesh Cocoon;
        internal MeshFilter Wrapped, Silk;

        internal int Draw()
        {
            List<OrbWebCocoons.Bundle> shown = new List<OrbWebCocoons.Bundle>();
            bool[] hidden = new bool[Bundles.Count];
            for (int i = 0; i < Bundles.Count; i++)
            {
                hidden[i] = OrbWebCocoons.Hidden(Web.Id, Bundles[i]);
                if (!hidden[i]) shown.Add(Bundles[i]);
            }
            List<OrbWebCocoons.Thread> threads = new List<OrbWebCocoons.Thread>();
            foreach (OrbWebCocoons.Thread t in Threads) if (!hidden[t.Owner]) threads.Add(t);
            Drop();
            if (shown.Count > 0)
            {
                Wrapped.sharedMesh = OrbWebCocoons.Merge(Web, shown, Cocoon);
                Silk.sharedMesh = OrbWebs.ThreadMesh(Web, threads);
            }
            return shown.Count;
        }

        private void Drop() { DropMesh(Wrapped); DropMesh(Silk); }

        private static void DropMesh(MeshFilter filter)
        {
            if (filter == null || filter.sharedMesh == null) return;
            Destroy(filter.sharedMesh);
            filter.sharedMesh = null;
        }

        private void OnDestroy() { Drop(); }
    }
}
