// Bob's medic, on the HUD (Matthew, 22 Dec): a small web on each part of the little body figure (top left) that carries one of his
// covers, the head too (no web is drawn on the head in the world: the helmet would hide it).
//
// The figure is the game's own picture "Self" under IngamePlayerHUD/TopLeftCorner. Injury Overhaul already colours each body part on
// it with one picture per part ("IO_Mark_Head", "IO_Mark_ArmL", ...), children of Self. Our web is one more child of Self, small, at
// the middle of that part, so it sits on top of Injury Overhaul's colour without hiding it, moves and scales with the figure, and is
// hidden with the HUD like everything under it. Injury Overhaul's part pictures cannot be read back (it makes them unreadable), so
// the middles are fixed spots.
using System;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.UI;

namespace SpiderCocoon
{
    internal static class MedicHud
    {
        internal static bool On = true;
        internal static float Size = 0.12f;            // the web's height as a share of the figure's
        internal static float Alpha = 0.95f;
        // each part's middle, as shares of the figure's own picture: x from the picture's left, y from its bottom. From Injury Overhaul's
        // split of that picture (head above 72/256 from the top, legs below 143/256, arms outside 102 and 149 across) and one screenshot.
        // On screen the figure is seen from behind, and the game showed these the right way round (22 Dec test): left arm on the left.
        internal static Vector2[] Spots =
        {
            new Vector2(0.48f, 0.82f), new Vector2(0.49f, 0.58f), new Vector2(0.66f, 0.58f), new Vector2(0.32f, 0.61f), new Vector2(0.56f, 0.23f), new Vector2(0.43f, 0.23f)
        };

        private static Image self; private static readonly Image[] webs = new Image[SpiderMedic.Parts];
        private static Sprite web, placedFor; private static Vector2 placedSize; private static float nextLook; private static bool told;
        private static int tickFrame;

        // keeps the marks right when no jumping spider is about to run SpiderMedic.Tick (a mark must still go when its cover does)
        private sealed class Driver : MonoBehaviour { private void LateUpdate() { Tick(GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null); } }

        // the local player's game, once a frame
        internal static void Tick(PlayerControllerB me)
        {
            try
            {
                if (tickFrame == Time.frameCount) return;
                tickFrame = Time.frameCount;
                if (!Build()) return;
                int slot = me != null ? (int)me.playerClientId : -1;
                // not while the figure itself is switched off (children do not follow that by themselves)
                bool alive = On && me != null && me.isPlayerControlled && !me.isPlayerDead && self.enabled && self.color.a > 0.01f;
                Place();
                for (int part = 0; part < SpiderMedic.Parts; part++)
                {
                    bool show = false;
                    for (byte kind = MedicWebs.Gauze; alive && !show && kind <= MedicWebs.Tourniquet; kind++) show = SpiderMedic.Covered(slot, part, kind);
                    if (webs[part].enabled != show)
                    {
                        webs[part].enabled = show;
                        Plugin.Dbg("[HTD-MEDIC] HUD web on part " + part + (show ? " shown at " + Spots[part].ToString("F2") + "." : " gone."));
                    }
                }
            }
            catch (Exception e) { if (!told) { told = true; Plugin.Log.LogWarning("[HTD-MEDIC] HUD web marks failed: " + e.Message); } }
        }

        private static bool Build()
        {
            bool whole = self != null;
            for (int i = 0; whole && i < webs.Length; i++) whole = webs[i] != null;
            if (whole) return true;
            if (Time.time < nextLook) return false;
            nextLook = Time.time + 2f;
            if (HUDManager.Instance == null) return false;
            if (web == null)
            {
                Texture2D t = MedicVisuals.HudWeb();
                if (t == null) return false;
                web = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            }
            GameObject corner = GameObject.Find("Systems/UI/Canvas/IngamePlayerHUD/TopLeftCorner");
            Transform s = corner != null ? corner.transform.Find("Self") : null;
            self = s != null ? s.GetComponent<Image>() : null;
            if (self == null) return false;
            for (int part = 0; part < webs.Length; part++)
            {
                if (webs[part] != null) UnityEngine.Object.Destroy(webs[part].gameObject);
                GameObject go = new GameObject("HtdMedicWeb_" + part, typeof(RectTransform));
                go.layer = self.gameObject.layer;
                go.transform.SetParent(self.transform, false);
                Image im = go.AddComponent<Image>();
                im.sprite = web; im.raycastTarget = false; im.preserveAspect = true; im.color = new Color(1f, 1f, 1f, Alpha); im.enabled = false;
                webs[part] = im;
                if (part == 0) go.AddComponent<Driver>();
            }
            placedFor = null;
            Plugin.Dbg("[HTD-MEDIC] HUD web marks made on the body figure.");
            return true;
        }

        // put each web at the middle of its part; again whenever the figure's picture or size changes, and keep them on top of Injury Overhaul's
        private static void Place()
        {
            Rect r = self.rectTransform.rect;
            if (placedFor == self.sprite && placedSize == r.size && webs[0].transform.GetSiblingIndex() >= self.transform.childCount - webs.Length) return;
            placedFor = self.sprite; placedSize = r.size;
            // the picture is drawn inside the figure's box, keeping its shape: find the share of the box it fills
            Vector2 fill = Vector2.one;
            if (self.preserveAspect && self.sprite != null && r.width > 0f && r.height > 0f)
            {
                float sa = self.sprite.rect.width / self.sprite.rect.height, ra = r.width / r.height;
                if (sa < ra) fill.x = sa / ra; else fill.y = ra / sa;
            }
            for (int part = 0; part < webs.Length; part++)
            {
                Vector2 pv = self.rectTransform.pivot, a = new Vector2(pv.x + (Spots[part].x - pv.x) * fill.x, pv.y + (Spots[part].y - pv.y) * fill.y);   // the picture's spare room is shared out about the pivot
                float h = Size * fill.y * 0.5f, w = r.width > 0f ? h * r.height / r.width : h;
                RectTransform rt = webs[part].rectTransform;
                rt.anchorMin = new Vector2(a.x - w, a.y - h); rt.anchorMax = new Vector2(a.x + w, a.y + h);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
                rt.SetAsLastSibling();
            }
            Plugin.Dbg("[HTD-MEDIC] HUD web spots placed.");
        }
    }
}
