// Cobweb silk (Matthew, 9 Dec): the spiders' silk lines look like stretched fake cobweb, a gauzy band of many fine fibres,
// bunched in the middle and wispy at the sides, with see-through gaps. A hang rope also fans out into a few strands where it
// meets the ceiling. The game's own rope material (a thin squiggly thread drawn in a 1 m wide see-through strip) is copied and
// given a fibre picture made here, so it is lit and alpha-cut exactly like the game's. Purely visual: each game draws its own.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class WebSilk
    {
        private static Material gauze;
        private static Material gauzeSource;

        // The game's hang rope material ("SilkShotTrail 2"), the one every silk line of the spider uses.
        internal static bool IsGameSilk(Material m) { return m != null && m.name.StartsWith("SilkShotTrail", StringComparison.Ordinal); }

        // Gives a silk line the cobweb look, widest at its start. Does nothing with the setting off or without the game's material.
        internal static void Dress(LineRenderer l, float startWidth, float endWidth)
        {
            if (l == null || !Plugin.CobwebSilk.Value) return;
            Material g = Gauze(l.sharedMaterial);
            if (g == null) return;
            l.sharedMaterial = g;
            l.widthMultiplier = 1f;
            l.startWidth = startWidth; l.endWidth = endWidth;
            l.textureMode = LineTextureMode.Tile;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // The same silk for other uses, taken from the spider's hang rope if no line has been dressed yet.
        internal static Material GauzeFor(SandSpiderAI spider)
        {
            SetLineRendererPoints rope = spider != null && spider.hangBodyPhysicsPrefab != null ? spider.hangBodyPhysicsPrefab.GetComponent<SetLineRendererPoints>() : null;
            return Gauze(rope != null && rope.lineRenderer != null ? rope.lineRenderer.sharedMaterial : null);
        }

        internal static Material Gauze(Material src)
        {
            if (gauze != null) return gauze;
            if (!IsGameSilk(src)) src = gauzeSource;
            if (src == null) return null;
            gauzeSource = src;
            Texture2D tex = Fibres();
            gauze = new Material(src) { name = "HungToDry cobweb silk" };
            foreach (string p in new[] { "_BaseColorMap", "_MainTex" })
                if (gauze.HasProperty(p)) { gauze.SetTexture(p, tex); gauze.SetTextureScale(p, new Vector2(0.5f, 1f)); gauze.SetTextureOffset(p, Vector2.zero); }
            Color c = new Color(0.94f, 0.93f, 0.9f, 1f);
            foreach (string p in new[] { "_BaseColor", "_Color" }) if (gauze.HasProperty(p)) gauze.SetColor(p, c);
            if (gauze.HasProperty("_Smoothness")) gauze.SetFloat("_Smoothness", 0.15f);
            Plugin.Dbg("Cobweb silk made from '" + src.name + "' (" + src.shader.name + ").");
            return gauze;
        }

        // Fibre picture: along the line (x, wraps round) by across it (y). Many fine fibres wander along the band, crowded in the
        // middle and thinning out towards the sides, where they break up into wisps; a few thicker clumps run down the middle.
        private static Texture2D Fibres()
        {
            const int W = 512, H = 128;
            System.Random rnd = new System.Random(1913);
            Func<float> r = () => (float)rnd.NextDouble();
            const int N = 42;
            float[] centre = new float[N], amp = new float[N], ph = new float[N], amp2 = new float[N], ph2 = new float[N], thick = new float[N], gap = new float[N], gph = new float[N];
            int[] freq = new int[N], gfreq = new int[N];
            for (int i = 0; i < N; i++)
            {
                float g = (r() + r() + r() - 1.5f) / 1.5f;                        // roughly bell-shaped: most fibres near the middle
                centre[i] = 0.5f + g * 0.46f;
                amp[i] = 0.02f + 0.1f * r(); freq[i] = 1 + rnd.Next(3); ph[i] = r() * 6.283f;
                amp2[i] = 0.015f * r(); ph2[i] = r() * 6.283f;
                bool clump = i < 4;
                thick[i] = clump ? 2.5f + 1.5f * r() : 1.1f + 0.8f * r();
                if (clump) centre[i] = 0.5f + (r() - 0.5f) * 0.25f;
                float side = Mathf.Abs(centre[i] - 0.5f) * 2f;                    // 0 middle .. 1 edge
                gap[i] = clump ? -1f : Mathf.Lerp(-1f, 0.2f, side * side);              // edge fibres break up more
                gfreq[i] = 2 + rnd.Next(5); gph[i] = r() * 6.283f;
            }
            Color[] px = new Color[W * H];
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                for (int i = 0; i < N; i++)
                {
                    // a fibre is missing where its own slow wave is low: broken, wispy ends at the sides
                    if (Mathf.Sin(u * 6.283f * gfreq[i] + gph[i]) < gap[i]) continue;
                    float cy = (centre[i] + amp[i] * Mathf.Sin(u * 6.283f * freq[i] + ph[i]) + amp2[i] * Mathf.Sin(u * 6.283f * 7f + ph2[i])) * H;
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - thick[i] - 1f)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(cy + thick[i] + 1f));
                    for (int y = y0; y <= y1; y++)
                    {
                        float a = Mathf.Clamp01(thick[i] + 0.5f - Mathf.Abs(y + 0.5f - cy));
                        int k = y * W + x;
                        Color p = px[k];
                        p.a = Mathf.Max(p.a, a);
                        float b = 0.78f + 0.22f * a;
                        if (b > p.r) p.r = p.g = p.b = b;
                        px[k] = p;
                    }
                }
            }
            for (int k = 0; k < px.Length; k++) if (px[k].a <= 0f) px[k] = new Color(0.85f, 0.85f, 0.85f, 0f);
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "HungToDry cobweb fibres", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels(px);
            t.Apply(true);
            // Smaller mip levels average thin fibres away below the alpha cut-off, so a rope seen from afar would vanish:
            // strengthen their alpha so the fibres stay visible at a distance.
            for (int m = 1; m < t.mipmapCount; m++)
            {
                Color[] mp = t.GetPixels(m);
                float boost = 1f + 0.9f * m;
                for (int k = 0; k < mp.Length; k++) mp[k].a = Mathf.Clamp01(mp[k].a * boost);
                t.SetPixels(mp, m);
            }
            t.Apply(false, true);
            return t;
        }
    }

    // Every hang rope (the game's own and this mod's: they all come from the spider's hangBodyPhysicsPrefab) gets the cobweb
    // look and, under a ceiling, a few strands fanning out to it.
    [HarmonyPatch(typeof(SetLineRendererPoints), "Start")]
    internal static class WebSilkRopePatch
    {
        private static void Postfix(SetLineRendererPoints __instance)
        {
            try
            {
                LineRenderer l = __instance.lineRenderer;
                if (l == null || !Plugin.CobwebSilk.Value || !WebSilk.IsGameSilk(l.sharedMaterial)) return;
                WebSilk.Dress(l, 0.3f, 0.16f);
                if (__instance.anchor != null && __instance.target != null) __instance.gameObject.AddComponent<WebSilkFan>().Init(__instance, l);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cobweb silk: could not dress a hang rope: " + e.Message); }
        }
    }

    // Stretched cobweb round a hung cocoon: three to five strands from just under the ceiling, where the rope comes down, out to
    // the ceiling round its top, and two or three from the cocoon itself out to the walls, ceiling and floor close by. Each strand
    // keeps its far end where it landed and its near end on the swinging rope or cocoon. Purely visual (no colliders); the strands
    // are children of the rope, so they go when the rope does (cut down, round over).
    internal class WebSilkFan : MonoBehaviour
    {
        private const float Down = 0.6f;       // how far under the ceiling the top strands leave the rope
        private float ceilY;
        private SetLineRendererPoints rope;
        private readonly List<LineRenderer> strands = new List<LineRenderer>();
        private readonly List<Vector3> ends = new List<Vector3>();
        private readonly List<Vector3> bodyOffsets = new List<Vector3>();   // per strand: offset from the cocoon; x = NaN for a top strand (starts on the rope)
        private bool hasCeiling;

        internal void Init(SetLineRendererPoints r, LineRenderer main)
        {
            rope = r;
            int mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            Vector3 body = r.target.position;
            System.Random rnd = new System.Random(Mathf.RoundToInt(body.x * 73f + body.z * 31f));
            Func<float> rf = () => (float)rnd.NextDouble();
            RaycastHit hit;

            // The rope's top can sit a little inside the ceiling (HangHeight), so find the ceiling from below, above the cocoon.
            if (Physics.Raycast(body + Vector3.up * 0.4f, Vector3.up, out hit, 20f, mask, QueryTriggerInteraction.Ignore))
            {
                hasCeiling = true;
                ceilY = hit.point.y;
                Vector3 c = hit.point;
                int want = 3 + rnd.Next(3);
                float a0 = rf() * 360f;
                for (int i = 0; i < want; i++)
                {
                    float ang = (a0 + i * 360f / want + rf() * 40f - 20f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    float reach = 0.5f + 0.9f * rf();
                    // out and up from just under the ceiling: lands on the ceiling, or on a wall or beam close by
                    Vector3 from = new Vector3(c.x, ceilY - Down, c.z);
                    if (Physics.Raycast(from, (dir * reach + Vector3.up * Down).normalized, out hit, reach * 1.6f, mask, QueryTriggerInteraction.Ignore))
                        Add(main, hit.point, new Vector3(float.NaN, 0f, 0f), 0.14f, 0.07f);
                }
            }
            int top = strands.Count;

            // From the cocoon: rays out level, up and down at spread angles; the closest surfaces get a strand each.
            float b0 = rf() * 360f;
            int maxBody = 2 + rnd.Next(2);                                      // 2 or 3 (Matthew, 9 Dec)
            for (int i = 0; i < 14 && strands.Count - top < maxBody; i++)
            {
                float ang = (b0 + i * 137.5f) * Mathf.Deg2Rad;                   // golden-angle spread round the cocoon
                float elev = i % 3 == 0 ? 35f + rf() * 35f : i % 3 == 1 ? -40f - rf() * 40f : -15f + rf() * 30f;
                Vector3 dir = Quaternion.AngleAxis(-elev, Vector3.Cross(Vector3.up, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)))) * new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 off = Vector3.down * (0.2f + 0.7f * rf()) + new Vector3(dir.x, 0f, dir.z).normalized * 0.12f;
                if (Physics.Raycast(body + off, dir, out hit, 6f, mask, QueryTriggerInteraction.Ignore) && hit.distance > 0.8f)
                    Add(main, hit.point, off, 0.17f, 0.07f);
            }
            Plugin.Dbg("Cobweb silk: hang rope gets " + top + " strands to the ceiling and " + (strands.Count - top) + " from the cocoon.");
            if (strands.Count == 0) { Destroy(this); return; }
            LateUpdate();
        }

        private void Add(LineRenderer main, Vector3 end, Vector3 offset, float w0, float w1)
        {
            GameObject g = new GameObject("CobwebStrand");
            g.transform.SetParent(transform, true);
            LineRenderer s = g.AddComponent<LineRenderer>();
            s.useWorldSpace = true; s.positionCount = 2;
            s.sharedMaterial = main.sharedMaterial;
            WebSilk.Dress(s, w0, w1);
            strands.Add(s); ends.Add(end); bodyOffsets.Add(offset);
        }

        private void LateUpdate()
        {
            if (rope == null || rope.anchor == null || rope.target == null) return;
            Vector3 a = rope.anchor.position, b = rope.target.position;
            Vector3 onRope = a;
            if (hasCeiling && a.y - b.y > 0.01f) onRope = Vector3.Lerp(b, a, Mathf.Clamp01((ceilY - Down - b.y) / (a.y - b.y)));
            for (int i = 0; i < strands.Count; i++)
            {
                if (strands[i] == null) continue;
                Vector3 off = bodyOffsets[i];
                strands[i].SetPosition(0, float.IsNaN(off.x) ? onRope : b + off);
                strands[i].SetPosition(1, ends[i]);
            }
        }
    }
}
