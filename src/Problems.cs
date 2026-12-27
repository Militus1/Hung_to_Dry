// Telling the player when part of the mod is not working, so they need not read LogOutput.log (22 Dec).
// What failed while loading: one message on the main menu, in the game's own notice box, once per start of the game.
// What breaks later: one tip on the HUD per feature. "Breaks" means reported by the feature itself, or the same kind of error
// from our own code again and again; a single caught error stays in the log. Setting ShowProblemMessages turns both off.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class Problems
    {
        private const int RepeatCount = 10;         // this many errors from one of our classes...
        private const float RepeatWindow = 30f;     // ...within this many seconds = that feature is broken
        private const int MenuNames = 2;            // the notice box is small
        private const string OurNamespace = "SpiderCocoon.";

        internal static ConfigEntry<bool> Show;

        private static readonly HashSet<string> seen = new HashSet<string>();
        private static readonly List<string> atLoad = new List<string>();
        private static readonly Queue<string> later = new Queue<string>();
        private static readonly Dictionary<string, KeyValuePair<float, int>> errors = new Dictionary<string, KeyValuePair<float, int>>();
        private static bool loaded;

        internal static void Bind(ConfigFile c)
        {
            Show = c.BindDoc("General", "ShowProblemMessages", true,
                "Show a short message when part of the mod is not working: on the main menu if it failed to load, or as a tip in the game if it breaks later. Off = only the log says so. Only your own game.");
        }

        // end of loading: anything reported from now on is shown in the game
        internal static void LoadDone()
        {
            loaded = true;
            Application.logMessageReceived += Watch;
        }

        internal static void Report(string feature)
        {
            if (!seen.Add(feature)) return;
            Plugin.Log.LogWarning("[PROBLEM] not working" + (loaded ? "" : " (failed to load)") + ": " + feature);
            if (loaded) later.Enqueue(feature);
            else atLoad.Add(feature);
        }

        private static void Watch(string condition, string stack, LogType type)
        {
            if (type != LogType.Exception || stack == null) return;
            int at = stack.IndexOf(OurNamespace, StringComparison.Ordinal);
            if (at < 0) return;
            at += OurNamespace.Length;
            int end = at;
            while (end < stack.Length && (char.IsLetterOrDigit(stack[end]) || stack[end] == '_')) end++;
            string from = stack.Substring(at, end - at);
            float now = Time.realtimeSinceStartup;
            KeyValuePair<float, int> run;       // when this run of errors began, and how many so far
            if (!errors.TryGetValue(from, out run) || now - run.Key > RepeatWindow) run = new KeyValuePair<float, int>(now, 0);
            int count = run.Value + 1;
            errors[from] = new KeyValuePair<float, int>(run.Key, count);
            if (count == RepeatCount) Report(FeatureOf(from));
        }

        private static readonly string[,] Features =
        {
            { "JumpingSpider", "the jumping spider" }, { "Tarantula", "the tarantula" }, { "Trapdoor", "the trapdoor spider" },
            { "Orb", "the orb weaver" }, { "Ogre", "the ogre-faced spider" }, { "Cocoon", "cocoons" }, { "Hang", "cocoons" }, { "Web", "webs" },
        };

        private static string FeatureOf(string type)
        {
            for (int i = 0; i < Features.GetLength(0); i++)
                if (type.StartsWith(Features[i, 0], StringComparison.Ordinal)) return Features[i, 1];
            return "part of the mod (" + type + ")";
        }

        internal static string MenuText()
        {
            string names = string.Join(", ", atLoad.GetRange(0, Math.Min(MenuNames, atLoad.Count)));
            if (atLoad.Count > MenuNames) names += " and " + (atLoad.Count - MenuNames) + " more";
            // the box holds about five small lines above its button: keep this short
            return "<size=80%>Hung to Dry did not fully load. Not working: " + names + ".\nA game update or another mod may be why.</size>";
        }

        internal static bool HasLoadProblems { get { return atLoad.Count > 0; } }

        internal static string NextTip() { return later.Count > 0 ? later.Dequeue() : null; }
    }

    // our own object: the plugin's GameObject is destroyed after loading
    internal sealed class ProblemsRunner : MonoBehaviour
    {
        private static ProblemsRunner instance;
        private bool menuShown;
        private float next;

        internal static void Ensure()
        {
            if (instance != null) return;
            GameObject go = new GameObject("HungToDry_Problems");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ProblemsRunner>();
        }

        private bool tickFailed;

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            if (Problems.Show == null || !Problems.Show.Value) return;
            try
            {
                if (StartOfRound.Instance == null) MenuMessage();
                else GameTip();
            }
            catch (Exception e)
            {
                if (!tickFailed) Plugin.Log.LogWarning("Problem messages: could not show one: " + e);
                tickFailed = true;
            }
        }

        // waits for the menu itself, after the play stats question and any notice of the game's own (a kick, a lost connection)
        private void MenuMessage()
        {
            if (menuShown || !Problems.HasLoadProblems || StatsConsentBox.Open != null) return;
            MenuManager menu = FindObjectOfType<MenuManager>();
            if (menu == null || menu.isInitScene || menu.menuButtons == null || !menu.menuButtons.activeInHierarchy) return;
            if (menu.loadingScreen != null && menu.loadingScreen.activeInHierarchy) return;
            if (menu.menuNotification == null || menu.menuNotification.activeInHierarchy) return;
            menu.DisplayMenuNotification(Problems.MenuText(), "[ OK ]");
            menuShown = true;
        }

        private void GameTip()
        {
            if (HUDManager.Instance == null || GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null) return;
            string feature = Problems.NextTip();
            if (feature == null) return;
            HUDManager.Instance.DisplayTip("Hung to Dry", "Something stopped working: " + feature + ". The log has the details.", true);
            next = Time.unscaledTime + 10f;       // the game shows one tip at a time: let this one be read
        }
    }
}
