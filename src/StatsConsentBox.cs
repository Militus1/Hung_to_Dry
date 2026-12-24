// The one-time Yes / No question about play stats, on the main menu. It is a box of the game's own UI kind (a canvas with two
// buttons over a full-screen shade), so clicks cannot fall through to the menu behind it, and it stays until answered.
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(MenuManager), nameof(MenuManager.Start))]
    internal static class StatsMenuPatch
    {
        private static void Postfix(MenuManager __instance)
        {
            if (__instance.isInitScene) return;
            if (StatsConsent.MustAsk) StatsConsentBox.Show(__instance);
            else StatsUpload.SendWaiting();                    // anything that could not be sent last time
        }
    }

    internal sealed class StatsConsentBox : MonoBehaviour
    {
        internal const string Question =
            "<size=130%>Hung to Dry: share anonymous play stats?</size>\n\n"
            + "After each in-game day, a small summary would be sent to the mod's author to help tune the spiders: "
            + "which spiders caught players, rescues, moon and group size, errors, frame times, which related mods are installed (such as bigger-lobby mods) and which of this mod's settings you changed.\n\n"
            + "It includes a random code that changes every day, so days can be counted by player but not followed from one day to the next. No names, no Steam ID, no chat. A copy of everything sent stays on your computer. "
            + "You can change your answer any time in the mod's settings (Stats, Consent).";

        internal static StatsConsentBox Open;

        private MenuManager menu;
        private CanvasGroup group;
        internal Button Yes, No;

        internal static void Show(MenuManager menu)
        {
            if (Open != null) return;
            try
            {
                GameObject root = new GameObject("HungToDry_StatsQuestion");   // in the menu scene: it goes when the menu does
                Open = root.AddComponent<StatsConsentBox>();
                Open.Build(menu);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("Play stats: could not show the question (" + e.Message + "); nothing is sent. The setting is in the config.");
                if (Open != null) Destroy(Open.gameObject);
                Open = null;
            }
        }

        private void Build(MenuManager m)
        {
            menu = m;
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            Show(false);

            TextMeshProUGUI sample = m.GetComponentInChildren<TextMeshProUGUI>(true)
                ?? m.menuButtons.GetComponentInChildren<TextMeshProUGUI>(true);
            TMP_FontAsset font = sample?.font;
            Color orange = new Color(1f, 0.45f, 0.1f);

            RectTransform shade = Panel(transform, "shade", new Color(0f, 0f, 0f, 0.85f), Vector2.zero);
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.sizeDelta = Vector2.zero;
            RectTransform edge = Panel(shade, "edge", orange, new Vector2(984f, 584f));
            RectTransform box = Panel(edge, "box", new Color(0.08f, 0.03f, 0.02f, 1f), new Vector2(980f, 580f));

            Text(box, font, Question, 28f, orange, new Vector2(0f, 60f), new Vector2(900f, 420f));
            Yes = MakeButton(box, font, "Yes, share", new Vector2(-190f, -220f), orange, () => Choose(true));
            No = MakeButton(box, font, "No", new Vector2(190f, -220f), orange, () => Choose(false));

            // keyboard and gamepad stay on the two buttons
            Navigation yes = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = No, selectOnLeft = No };
            Navigation no = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = Yes, selectOnLeft = Yes };
            Yes.navigation = yes; No.navigation = no;
        }

        // the box pieces below are shared with the what's-new box (WhatsNewBox.cs)
        internal static RectTransform Panel(Transform parent, string name, Color colour, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = colour;
            RectTransform r = (RectTransform)go.transform;
            r.sizeDelta = size;
            return r;
        }

        internal static TextMeshProUGUI Text(Transform parent, TMP_FontAsset font, string words, float size, Color colour, Vector2 at, Vector2 area)
        {
            GameObject go = new GameObject("text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = words; t.fontSize = size; t.color = colour;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
            RectTransform r = (RectTransform)go.transform;
            r.anchoredPosition = at; r.sizeDelta = area;
            return t;
        }

        internal static Button MakeButton(Transform parent, TMP_FontAsset font, string label, Vector2 at, Color colour, UnityEngine.Events.UnityAction onClick)
        {
            Vector2 size = new Vector2(320f, 70f);
            RectTransform r = Panel(parent, label, Color.white, size);
            r.anchoredPosition = at;
            Button b = r.gameObject.AddComponent<Button>();
            ColorBlock c = b.colors;
            c.normalColor = new Color(0.25f, 0.1f, 0.04f);
            c.highlightedColor = c.selectedColor = new Color(0.55f, 0.22f, 0.06f);
            c.pressedColor = colour;
            b.colors = c;
            b.onClick.AddListener(onClick);
            Text(r, font, label, 32f, Color.white, Vector2.zero, size);
            return b;
        }

        private void Choose(bool yes)
        {
            StatsConsent.Answer(yes);
            Plugin.Log.LogInfo("Play stats: the player chose " + (yes ? "Yes" : "No") + ".");
            Open = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Destroy(gameObject);
        }

        private void Show(bool on)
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
                && (menu.menuNotification == null || !menu.menuNotification.activeInHierarchy);
            if (ready == group.interactable) return;
            Show(ready);
            if (ready && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(No.gameObject);
        }

        private void OnDestroy() { if (Open == this) Open = null; }
    }
}
