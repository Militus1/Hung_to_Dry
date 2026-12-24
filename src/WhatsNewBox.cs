// "What's new": once, on the main menu after the mod has updated, a box lists the changes of the new version (the top section of
// the changelog, kept in WhatsNew.txt inside the DLL). OK closes it for this version; "Don't show again" turns it off for good
// (ShowWhatsNew). The version already shown is kept in the config (WhatsNewSeen). A first install shows nothing: there is nothing new yet.
// The box is of the same kind as the play stats question (StatsConsentBox.cs): a canvas over a full-screen shade, so no click reaches the menu behind it.
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpiderCocoon
{
    internal static class WhatsNew
    {
        internal const string Resource = "HungToDry.WhatsNew.txt";   // the changelog's top section; the release step refreshes it (tools\make_whatsnew.py)
        internal static bool FreshInstall;                          // set at start-up, before the config file is written for the first time
        internal static ConfigEntry<bool> Show;
        private static ConfigEntry<string> seen;

        internal static void Bind(ConfigFile c)
        {
            Show = c.BindDoc("General", "ShowWhatsNew", true,
                "Show a short list of what changed, once, on the main menu after the mod updates. Off = never.");
            seen = c.BindDoc("General", "WhatsNewSeen", "",
                "Advanced. The mod version whose changes you were last shown. The mod sets this itself; clear it to see them again.");
            if (FreshInstall && seen.Value.Length == 0) seen.Value = Plugin.Version;
        }

        // the text to show, or null when nothing is due (off, already shown, nothing to show)
        internal static string Due()
        {
            if (Show == null || !Show.Value || seen.Value == Plugin.Version) return null;
            string raw = ReadResource();
            if (raw == null) { Plugin.Log.LogInfo("What's new: no notes inside this build."); return null; }
            string heading = "";
            StringBuilder body = new StringBuilder();
            foreach (string line in raw.Split('\n'))
            {
                string l = line.TrimEnd('\r');
                if (heading.Length == 0 && l.StartsWith("## ", StringComparison.Ordinal)) heading = l.Substring(3).Trim();
                if (l.StartsWith("#", StringComparison.Ordinal) || l.Trim().Length == 0) continue;
                // bullets, bold and code marks of the changelog, as the box can draw them
                l = l.Replace("<", "\u2039");
                l = Regex.Replace(l, @"\*\*(.+?)\*\*", "<b>$1</b>");
                l = Regex.Replace(l, "`([^`]*)`", "$1");
                if (l.StartsWith("- ", StringComparison.Ordinal)) l = "\u2022 " + l.Substring(2);
                body.Append(l).Append("\n\n");
            }
            // notes for another version (a release that forgot to refresh them) are not shown; "Unreleased" is a work build
            if (heading != Plugin.Version && heading != "Unreleased") { Plugin.Log.LogInfo("What's new: the notes inside this build are for " + heading + ", not " + Plugin.Version + "; nothing shown."); return null; }
            return body.Length > 0 ? body.ToString().TrimEnd() : null;
        }

        internal static void MarkSeen() { seen.Value = Plugin.Version; }

        private static string ReadResource()
        {
            using (Stream s = typeof(WhatsNew).Assembly.GetManifestResourceStream(Resource))
            {
                if (s == null) return null;
                using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }
    }

    [HarmonyPatch(typeof(MenuManager), nameof(MenuManager.Start))]
    internal static class WhatsNewMenuPatch
    {
        private static void Postfix(MenuManager __instance)
        {
            if (__instance.isInitScene || StatsConsent.MustAsk) return;       // the stats question goes first; this comes at the next start
            try
            {
                string notes = WhatsNew.Due();
                if (notes != null) WhatsNewBox.Show(__instance, notes);
            }
            catch (Exception e) { Plugin.Log.LogWarning("What's new: could not show the box (" + e.Message + ")."); }
        }
    }

    internal sealed class WhatsNewBox : MonoBehaviour
    {
        internal static WhatsNewBox Open;
        internal Button Ok, Never;
        internal ScrollRect Scroll;

        private MenuManager menu;
        private CanvasGroup group;

        internal static void Show(MenuManager menu, string notes)
        {
            if (Open != null) return;
            try
            {
                GameObject root = new GameObject("HungToDry_WhatsNew");   // in the menu scene: it goes when the menu does
                Open = root.AddComponent<WhatsNewBox>();
                Open.Build(menu, notes);
                Plugin.Log.LogInfo("What's new: showing the changes of " + Plugin.Version + ".");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("What's new: could not build the box (" + e.Message + ").");
                if (Open != null) Destroy(Open.gameObject);
                Open = null;
            }
        }

        private void Build(MenuManager m, string notes)
        {
            menu = m;
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29999;                       // under the stats question if both ever meet
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            SetVisible(false);

            TextMeshProUGUI sample = m.GetComponentInChildren<TextMeshProUGUI>(true)
                ?? m.menuButtons.GetComponentInChildren<TextMeshProUGUI>(true);
            TMP_FontAsset font = sample?.font;
            Color orange = new Color(1f, 0.45f, 0.1f);

            RectTransform shade = StatsConsentBox.Panel(transform, "shade", new Color(0f, 0f, 0f, 0.85f), Vector2.zero);
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.sizeDelta = Vector2.zero;
            RectTransform edge = StatsConsentBox.Panel(shade, "edge", orange, new Vector2(984f, 604f));
            RectTransform box = StatsConsentBox.Panel(edge, "box", new Color(0.08f, 0.03f, 0.02f, 1f), new Vector2(980f, 600f));

            StatsConsentBox.Text(box, font, "<size=130%>Hung to Dry " + Plugin.Version + ": what's new</size>", 28f, orange, new Vector2(0f, 255f), new Vector2(900f, 60f));

            // the notes scroll (mouse wheel, or the up and down keys): a version can have many
            RectTransform view = StatsConsentBox.Panel(box, "view", new Color(0f, 0f, 0f, 0.001f), new Vector2(900f, 400f));
            view.anchoredPosition = new Vector2(0f, 30f);
            view.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI text = StatsConsentBox.Text(view, font, notes, 24f, Color.white, Vector2.zero, Vector2.zero);
            text.alignment = TextAlignmentOptions.TopLeft;
            RectTransform content = (RectTransform)text.transform;
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Scroll = view.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = view; Scroll.content = content;
            Scroll.horizontal = false; Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 30f;

            Ok = StatsConsentBox.MakeButton(box, font, "OK", new Vector2(-190f, -240f), orange, () => Close(false));
            Never = StatsConsentBox.MakeButton(box, font, "Don't show again", new Vector2(190f, -240f), orange, () => Close(true));
            Ok.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = Never, selectOnLeft = Never };
            Never.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = Ok, selectOnLeft = Ok };
        }

        private void Close(bool never)
        {
            WhatsNew.MarkSeen();
            if (never) WhatsNew.Show.Value = false;
            Plugin.Log.LogInfo("What's new: closed" + (never ? " (and turned off)." : "."));
            Open = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Destroy(gameObject);
        }

        private void SetVisible(bool on)
        {
            group.alpha = on ? 1f : 0f;
            group.interactable = group.blocksRaycasts = on;
        }

        // only on the menu itself: not over the loading screen or one of the game's own notices
        private void Update()
        {
            if (menu == null) { Destroy(gameObject); return; }
            bool ready = menu.menuButtons != null && menu.menuButtons.activeInHierarchy
                && (menu.loadingScreen == null || !menu.loadingScreen.activeInHierarchy)
                && (menu.menuNotification == null || !menu.menuNotification.activeInHierarchy)
                && StatsConsentBox.Open == null;
            if (ready != group.interactable)
            {
                SetVisible(ready);
                if (ready && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(Ok.gameObject);
            }
            if (ready) ScrollWithKeys();
        }

        private void ScrollWithKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            float dir = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
            if (dir == 0f) return;
            float spare = Scroll.content.rect.height - Scroll.viewport.rect.height;
            if (spare <= 1f) return;
            Scroll.verticalNormalizedPosition = Mathf.Clamp01(Scroll.verticalNormalizedPosition + dir * 600f * Time.unscaledDeltaTime / spare);
        }

        private void OnDestroy() { if (Open == this) Open = null; }
    }
}
