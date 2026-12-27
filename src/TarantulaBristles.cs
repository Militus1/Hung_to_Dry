// The bristles themselves (Trello 9kYRPaki): the host tells every game who was hit (their spider's back legs scrape), and the one who
// was hit gets them on their visor: a smear of short hairs that wears off by itself. [TABRISTLE] in the log.
using System;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SpiderCocoon
{
    internal static class TarantulaBristles
    {
        internal const string Name = "HtD_Bristles";
        private const float FadeFor = 2f;       // the last seconds of it, wearing off
        private static float until;
        private static Canvas canvas; private static RawImage smear; private static Texture2D tex;

        // Host.
        internal static void Throw(ulong spider, PlayerControllerB victim, float seconds)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (!Net.IsHost || victim == null || nm == null || nm.CustomMessagingManager == null) return;
            byte id = (byte)victim.playerClientId;
            using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(spider); w.WriteValueSafe(id); w.WriteValueSafe(seconds);
                nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
            Apply(spider, id, seconds);       // the host does not receive its own broadcast
        }

        internal static void Register(CustomMessagingManager mm)
        {
            until = 0f;
            mm.RegisterNamedMessageHandler(Name, OnMessage);
        }

        private static void OnMessage(ulong sender, FastBufferReader r)
        {
            try
            {
                if (Net.IsHost) return;       // only the host sends it
                ulong spider; byte id; float seconds;
                r.ReadValueSafe(out spider); r.ReadValueSafe(out id); r.ReadValueSafe(out seconds);
                Apply(spider, id, seconds);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E082] [TABRISTLE] message failed: " + e); }
        }

        private static void Apply(ulong spider, byte id, float seconds)
        {
            TarantulaAI a;
            if (TarantulaAI.All.TryGetValue(spider, out a) && a != null) a.KickBristles();
            PlayerControllerB p = Net.Player(id);
            if (p == null || !Cocoon.IsLocal(p) || p.isPlayerDead) return;
            until = Time.time + seconds;
            Plugin.Log.LogInfo("[TABRISTLE] bristles on your visor for " + seconds.ToString("0") + " s.");
        }

        // Every game, every frame.
        internal static void Tick()
        {
            float left = until - Time.time;
            PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null;
            // gone early when they die, are wrapped up, or the round ends
            if (left <= 0f || me == null || me.isPlayerDead || Cocoon.IsCocooned(me) || StartOfRound.Instance.inShipPhase || StartOfRound.Instance.shipIsLeaving)
            {
                until = 0f;
                if (canvas != null && canvas.enabled) canvas.enabled = false;
                return;
            }
            Ensure();
            canvas.enabled = true;
            smear.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / FadeFor));
        }

        private static void Ensure()
        {
            if (canvas != null) return;
            GameObject go = new GameObject("HungToDry_Bristles");
            UnityEngine.Object.DontDestroyOnLoad(go);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 19;   // under the venom overlay
            GameObject gv = new GameObject("smear"); gv.transform.SetParent(go.transform, false);
            smear = gv.AddComponent<RawImage>(); smear.raycastTarget = false; smear.texture = Hairs();
            RectTransform rt = smear.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // Short, slightly curved brown hairs in a few clumps over the middle of the view, with a faint haze round each clump.
        private static Texture2D Hairs()
        {
            if (tex != null) return tex;
            const int w = 960, h = 540;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] px = new Color32[w * h];
            System.Random rng = new System.Random(914);
            Func<float> roll = () => (float)rng.NextDouble();
            for (int clump = 0; clump < 14; clump++)
            {
                float cx = w * (0.12f + 0.76f * roll()), cy = h * (0.15f + 0.7f * roll()), size = 40f + 70f * roll();
                for (int y = Mathf.Max(0, (int)(cy - size)); y < Mathf.Min(h, (int)(cy + size)); y++)
                    for (int x = Mathf.Max(0, (int)(cx - size)); x < Mathf.Min(w, (int)(cx + size)); x++)
                    {
                        float haze = 1f - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / size;
                        if (haze > 0f) Dot(px, w, h, x, y, haze * 0.35f);
                    }
                for (int hair = 0; hair < 70; hair++)
                {
                    float x = cx + (roll() - 0.5f) * size * 2f, y = cy + (roll() - 0.5f) * size * 1.6f;
                    float dir = roll() * Mathf.PI * 2f, bend = (roll() - 0.5f) * 0.08f, len = 12f + 34f * roll(), thick = 0.55f + 0.4f * roll();
                    for (float s = 0f; s < len; s += 0.8f)
                    {
                        x += Mathf.Cos(dir) * 0.8f; y += Mathf.Sin(dir) * 0.8f; dir += bend;
                        float a = thick * (1f - 0.7f * s / len);      // thinning to the tip
                        Dot(px, w, h, (int)x, (int)y, a); Dot(px, w, h, (int)x + 1, (int)y, a * 0.6f);
                    }
                }
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        private static void Dot(Color32[] px, int w, int h, int x, int y, float a)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            float was = px[y * w + x].a / 255f;
            px[y * w + x] = new Color32(48, 34, 22, (byte)Mathf.RoundToInt((was + a * (1f - was)) * 255f));
        }
    }
}
