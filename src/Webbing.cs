// What a cocoon leaves behind (Matthew, 12 Dec): somebody cut free, alive or dead, wears their own suit with patches of web still
// clinging to it, which thin out and are gone after a minute. The patches are a second material drawn over the same mesh, so they
// sit exactly on any suit, a custom model too (on a model made of several parts only its last part gets them). Purely visual: every
// game adds its own when it sees the release, so nothing has to be sent.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal class Webbing : MonoBehaviour
    {
        private const float Lasts = 60f, FadesFrom = 20f;
        private static readonly string[] TextureProps = { "_BaseColorMap", "_MainTex" };
        private static readonly string[] ColorProps = { "_BaseColor", "_Color" };
        private static Texture2D patches;

        private PlayerControllerB player;
        private DeadBodyInfo body; // null: on the living player
        private Material web;
        private float since, nextLook;
        private readonly List<Renderer> dressed = new List<Renderer>();
        private readonly List<Renderer> found = new List<Renderer>();

        // The game's wrapped-body material: is this body still in its cocoon skin?
        internal static bool IsWrapped(DeadBodyInfo body)
        {
            SkinnedMeshRenderer r = body != null ? body.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            return r != null && r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("SpooledPlayerMat", StringComparison.Ordinal);
        }

        // A dead body cut out of its cocoon gets its own shape and the suit its player wore back.
        internal static void Unwrap(DeadBodyInfo body, PlayerControllerB p, Mesh mesh, Material plain)
        {
            if (p == null || mesh == null || !IsWrapped(body)) return;
            List<UnlockableItem> items = StartOfRound.Instance.unlockablesList.unlockables;
            Material suit = p.currentSuitID > 0 && p.currentSuitID < items.Count ? items[p.currentSuitID].suitMaterial : plain;
            body.ChangeMesh(mesh, suit);
        }

        internal static void Add(PlayerControllerB p, DeadBodyInfo body, SandSpiderAI spider)
        {
            if (p == null || !Plugin.LeftoverWebbing.Value) return;
            Material gauze = WebSilk.GauzeFor(spider);
            if (gauze == null) return;
            GameObject on = body != null ? body.gameObject : p.gameObject;
            Webbing w = on.GetComponent<Webbing>();
            if (w == null) w = on.AddComponent<Webbing>();
            w.player = p;
            w.body = body;
            w.since = Time.time;
            if (w.web != null) return;
            if (patches == null) patches = Patches();
            w.web = new Material(gauze) { name = "HungToDry leftover web" };
            foreach (string n in TextureProps)
                if (w.web.HasProperty(n)) { w.web.SetTexture(n, patches); w.web.SetTextureScale(n, new Vector2(8f, 8f)); }
            // See-through, not solid with holes cut: a solid layer lying exactly on the suit is drawn wherever the suit is (the game cuts
            // the holes in an earlier pass, and the suit's own depth fills them), so it covered the whole body in white.
            UnityEngine.Rendering.HighDefinition.HDMaterial.SetSurfaceType(w.web, true);
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(w.web);
        }

        private void LateUpdate()
        {
            float age = Time.time - since;
            if (age >= Lasts || (body == null && player.isPlayerDead)) { Destroy(this); return; }
            // the see-through cut-off eats the thin fibres first as the colour's alpha drops
            Color c = new Color(0.94f, 0.93f, 0.9f, 1f - 0.7f * Mathf.Clamp01((age - FadesFrom) / (Lasts - FadesFrom)));
            foreach (string n in ColorProps) if (web.HasProperty(n)) web.SetColor(n, c);
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.5f; // a suit mod makes its own models a moment later, or anew after a suit change
            found.Clear();
            if (body != null) found.AddRange(body.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            else
            {
                found.Add(player.thisPlayerModel);
                found.Add(player.thisPlayerModelLOD1);
                found.Add(player.thisPlayerModelLOD2);
                found.Add(player.thisPlayerModelArms);
            }
            SuitModelCompat.Renderers(player, body != null, found);
            foreach (Renderer r in found)
            {
                if (r == null) continue;
                Material[] now = r.sharedMaterials;
                if (Array.IndexOf(now, web) >= 0) continue;
                Array.Resize(ref now, now.Length + 1);
                now[now.Length - 1] = web;
                r.sharedMaterials = now;
                dressed.Add(r);
            }
        }

        private void OnDestroy()
        {
            foreach (Renderer r in dressed)
                if (r != null) r.sharedMaterials = Array.FindAll(r.sharedMaterials, m => m != web);
            if (web != null) Destroy(web);
        }

        // Scattered tufts of web: short fibres crossing each other round a few centres, clear in between. Wraps round both ways.
        private static Texture2D Patches()
        {
            const int S = 256;
            System.Random rnd = new System.Random(1213);
            Color[] px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.85f, 0.85f, 0.85f, 0f);
            for (int tuft = 0; tuft < 9; tuft++)
            {
                Vector2 mid = new Vector2(rnd.Next(S), rnd.Next(S));
                float size = 16f + 22f * (float)rnd.NextDouble();
                for (int f = 0; f < 14; f++)
                {
                    float a = (float)rnd.NextDouble() * 6.283f;
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 from = mid + new Vector2(-dir.y, dir.x) * size * ((float)rnd.NextDouble() - 0.5f) - dir * size;
                    float alpha = 0.6f + 0.4f * (float)rnd.NextDouble();
                    for (float t = 0f; t < size * 2f; t += 0.5f)
                    {
                        Vector2 at = from + dir * t;
                        int x = ((int)at.x % S + S) % S, y = ((int)at.y % S + S) % S;
                        Set(px, y * S + x, alpha); // one pixel wide: a suit's small UV pieces stretch this a lot
                    }
                }
            }
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "HungToDry web tufts", wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static void Set(Color[] px, int i, float alpha)
        {
            if (alpha > px[i].a) px[i] = new Color(0.9f, 0.9f, 0.9f, alpha);
        }
    }
}
