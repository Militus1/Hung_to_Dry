// What Bob has learnt, for the terminal's BOB page (BobCommand.cs). Each kind of learning registers one provider that returns its lines in
// plain words ("Jo runs in through the door"), or null when that learning is switched off. Only the host knows what was learnt (the
// counts live in the host's save), so the host collects the lines every couple of seconds and sends them to everyone when they change
// (and now and then, so a late joiner gets them too). Every game then shows the same page.
// To add a kind of learning: BobLearnt.Register("name", () => lines) once at start-up (see SpiderHabits.Bind); nothing else to touch.
using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BobLearnt
    {
        internal const string Name = "HungToDry.BobLearnt";
        private const string Habits = "habits";     // the crew's habits (SpiderHabits), registered under this name in Plugin.cs
        private const float CheckEvery = 2f, ResendEvery = 15f;
        private const int MaxLinesPerSource = 12, MaxSources = 8;

        private static readonly List<KeyValuePair<string, Func<List<string>>>> providers = new List<KeyValuePair<string, Func<List<string>>>>();
        // what this game shows: on the host what the providers returned last, on a joiner what the host sent. A source with no lines is
        // "on, nothing learnt yet"; a source that is missing is "off".
        private static readonly SortedDictionary<string, List<string>> shown = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        private static string lastSent = "";
        private static float nextCheck, nextResend;

        // text that is safe to show on the terminal: no rich-text tags, no line breaks or tabs (a player name is typed by the player)
        internal static string Clean(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Replace("<", "").Replace(">", "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        internal static void Register(string source, Func<List<string>> lines) { providers.Add(new KeyValuePair<string, Func<List<string>>>(source, lines)); }

        // true when at least one kind of learning is on (the page then has a "Learnt:" part)
        internal static bool Any { get { return shown.Count > 0; } }

        // every line, in a steady order: what he can do first, the crew's habits last, because the page only has room for a few (BobCommand.cs)
        internal static List<string> Lines()
        {
            var all = new List<string>();
            foreach (KeyValuePair<string, List<string>> kv in shown) if (kv.Key != Habits) all.AddRange(kv.Value);
            List<string> habits;
            if (shown.TryGetValue(Habits, out habits)) all.AddRange(habits);
            return all;
        }

        internal static void Clear() { shown.Clear(); lastSent = ""; nextCheck = nextResend = 0f; }

        // host: ask every provider now
        internal static void Refresh()
        {
            if (!Net.IsHost) return;
            shown.Clear();
            foreach (KeyValuePair<string, Func<List<string>>> p in providers)
            {
                try
                {
                    List<string> l = p.Value();
                    if (l == null) continue;
                    if (l.Count > MaxLinesPerSource) l = l.GetRange(0, MaxLinesPerSource);
                    shown[p.Key] = l;
                }
                catch (Exception e) { Plugin.Log.LogWarning("Bob learnt: '" + p.Key + "' failed: " + e.Message); }
            }
        }

        internal static void Tick()
        {
            if (!Net.IsHost || Time.time < nextCheck) return;
            nextCheck = Time.time + CheckEvery;
            Refresh();
            string payload = Pack();
            if (payload == lastSent && Time.time < nextResend) return;
            lastSent = payload;
            nextResend = Time.time + ResendEvery;
            Send(payload);
        }

        private static string Pack()
        {
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, List<string>> kv in shown)
            {
                if (kv.Value.Count == 0) sb.Append(kv.Key).Append('\t').Append('\n');
                foreach (string line in kv.Value) sb.Append(kv.Key).Append('\t').Append(Clean(line)).Append('\n');
            }
            return sb.ToString();
        }

        private static void Send(string payload)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (var w = new FastBufferWriter(payload.Length * 2 + 32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(payload);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w, NetworkDelivery.ReliableFragmentedSequenced);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Bob learnt: message failed: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
                string payload;
                reader.ReadValueSafe(out payload);
                shown.Clear();
                foreach (string row in payload.Split('\n'))
                {
                    int tab = row.IndexOf('\t');
                    if (tab <= 0) continue;
                    string source = row.Substring(0, tab), line = row.Substring(tab + 1);
                    List<string> l;
                    if (!shown.TryGetValue(source, out l))
                    {
                        if (shown.Count >= MaxSources) continue;   // a modified host could send any number: keep a few
                        shown[source] = l = new List<string>();
                    }
                    if (line.Length > 0 && l.Count < MaxLinesPerSource) l.Add(Clean(line));
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Bob learnt: message read failed: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Start))]
    internal static class BobLearntResetPatch { private static void Postfix() { BobLearnt.Clear(); } }
}
