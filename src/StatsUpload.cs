// Consent for the play stats (Stats.cs), and sending them.
// Two things must both say yes: the setting, and this computer's own record that the player chose Yes. A modpack can ship a
// setting with Yes in it; it cannot answer for the player, so they are still asked.
// The record also holds which version of the question they said Yes to. An ordinary update does not ask again; raising
// DataVersion does (once, and only players who said Yes).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace SpiderCocoon
{
    internal enum StatsAnswer { Unset, Yes, No }

    internal static class StatsConsent
    {
        internal const string Section = "Stats";
        internal static string PrefKey = "Militus.HungToDry.StatsYes";   // the game's own saved preferences (not the config file)
        internal static ConfigEntry<StatsAnswer> Entry;

        // Raise this only when what a summary collects changes, and update the question, the setting text and the README with it.
        // 1 (not stored): the first question, "no names, no IDs". 2: the daily random code, and lobby-size mods.
        internal const int DataVersion = 2;
        private static string VersionKey { get { return PrefKey + ".Version"; } }

        internal static void Bind(ConfigFile config)
        {
            Entry = config.BindDoc(Section, "Consent", StatsAnswer.Unset,
                "Anonymous play stats. Yes: after each in-game day, one small summary (which spiders caught players, rescues, moon, group size, errors, frame times, which related mods are installed, such as bigger-lobby mods, which settings you changed) is sent to the mod's author to help tune the mod. It also carries a random code that changes every day, so days can be counted by player; it can't be linked from one day to the next. No names, no Steam ID, no chat. A copy of everything sent is kept in the HungToDry-stats folder next to this file. No: nothing is recorded or sent. Unset: the main menu asks you. This setting is yours alone: a host's settings never change it.");
            // a change made while the game runs is the player's own (a config file loaded at start does not raise this)
            Entry.SettingChanged += (sender, args) =>
            {
                Remember(Entry.Value == StatsAnswer.Yes);
                if (Entry.Value == StatsAnswer.No) StatsUpload.DropWaiting();
            };
        }

        private static void Remember(bool yes)
        {
            if (yes && PlayerPrefs.GetInt(PrefKey, -1) == 0) StatsUpload.DropRefused();   // after a No, nothing from before it is sent again
            PlayerPrefs.SetInt(PrefKey, yes ? 1 : 0);
            PlayerPrefs.SetInt(VersionKey, DataVersion);
            if (!yes) StatsId.Forget();
            PlayerPrefs.Save();
        }

        private static bool SaidYesHere { get { return PlayerPrefs.GetInt(PrefKey, 0) == 1 && PlayerPrefs.GetInt(VersionKey, 1) >= DataVersion; } }

        internal static bool Sharing { get { return StatsUpload.Enabled && Entry != null && Entry.Value == StatsAnswer.Yes && SaidYesHere; } }

        // the main menu asks: never answered, or a Yes that this player did not give to the question as it is now
        internal static bool MustAsk
        {
            get { return StatsUpload.Enabled && Entry != null && (Entry.Value == StatsAnswer.Unset || (Entry.Value == StatsAnswer.Yes && !SaidYesHere)); }
        }

        internal static void Answer(bool yes)
        {
            Remember(yes);                                               // first: setting Yes over Yes raises no change event
            Entry.Value = yes ? StatsAnswer.Yes : StatsAnswer.No;
        }
    }

    internal static class StatsUpload
    {
        // The receiving web app (a Google Apps Script, see handoff_stats). Empty = uploads off, and nobody is asked anything.
        // A constant in the code on purpose: no config file or modpack can point the stats somewhere else.
        internal static string Url = "https://script.google.com/macros/s/AKfycbz9P5YuhMlX20tke83YZCxJZxgIJJCNHYVSee1-CtV8OncntqAv4UWcOgRDNNlGHn6A/exec";
        internal static string AnswerFrom = "https://script.googleusercontent.com/";   // where Apps Script's redirect goes

        private const int MaxWaiting = 20;
        private const int MaxKept = 500;
        private const int MaxRefused = 50;
        private const int Timeout = 20;

        // The receiver up to its Version 9 refused every summary that held this count (1.24.0 sends it). Those were set aside;
        // each is sent once more. Refused again, it is renamed so that it is never picked up a third time.
        private const string WronglyRefused = "\"tarantula_bite_close\":";
        private const string RefusedTwice = ".again.json";

        private static bool sending;

        internal static bool Enabled { get { return Url.Length > 0; } }

        internal static string Folder { get { return Path.Combine(BepInEx.Paths.ConfigPath, "HungToDry-stats"); } }
        private static string Waiting { get { return Path.Combine(Folder, "waiting"); } }
        private static string Sent { get { return Path.Combine(Folder, "sent"); } }
        private static string Refused { get { return Path.Combine(Folder, "refused"); } }

        // keep the day's packet, then try to send everything still waiting
        internal static void Send(string packet)
        {
            try
            {
                Directory.CreateDirectory(Waiting);
                File.WriteAllText(Path.Combine(Waiting, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".json"), packet);
                Trim(Waiting, MaxWaiting);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Play stats: could not save the day's summary: " + e.Message); return; }
            SendWaiting();
        }

        internal static void SendWaiting()
        {
            if (sending || !StatsConsent.Sharing) return;
            CocoonRunner.Run(SendAll());
        }

        internal static void DropWaiting()
        {
            try { if (Directory.Exists(Waiting)) Directory.Delete(Waiting, true); }
            catch (Exception e) { Plugin.Log.LogWarning("Play stats: could not clear the unsent summaries: " + e.Message); }
            DropRefused();
        }

        internal static void DropRefused()
        {
            try { if (Directory.Exists(Refused)) Directory.Delete(Refused, true); }
            catch (Exception e) { Plugin.Log.LogWarning("Play stats: could not clear the refused summaries: " + e.Message); }
        }

        private static List<string> WorthSendingAgain()
        {
            var again = new List<string>();
            foreach (string file in Files(Refused))
            {
                if (file.EndsWith(RefusedTwice, StringComparison.Ordinal)) continue;
                try { if (File.ReadAllText(file).Contains(WronglyRefused)) again.Add(file); }
                catch (Exception e) { Plugin.Log.LogWarning("Play stats: " + e.Message); }
            }
            return again;
        }

        // oldest first; a refused one is set aside (sending it again cannot help), any other failure stops here and is tried
        // again after the next day or at the next start
        private static IEnumerator SendAll()
        {
            sending = true;
            List<string> again = WorthSendingAgain();                     // listed first: one refused just now waits for the next start
            var files = new List<string>(Files(Waiting));
            files.AddRange(again);
            foreach (string file in files)
            {
                if (!StatsConsent.Sharing) break;
                if (!File.Exists(file)) continue;                        // trimmed or filed meanwhile
                byte[] body = null;
                try { body = File.ReadAllBytes(file); }
                catch (Exception e) { Plugin.Log.LogWarning("Play stats: " + e.Message); }
                if (body == null) break;
                if (again.Contains(file)) body = MarkLate(body);

                string moved = null;
                string reply = "";
                using (UnityWebRequest post = new UnityWebRequest(Url, UnityWebRequest.kHttpVerbPOST))
                {
                    post.uploadHandler = new UploadHandlerRaw(body);
                    post.uploadHandler.contentType = "text/plain";
                    post.downloadHandler = new DownloadHandlerBuffer();
                    post.timeout = Timeout;
                    post.redirectLimit = 0;                              // Apps Script answers through a redirect, fetched below
                    yield return post.SendWebRequest();
                    if (post.responseCode == 302) moved = post.GetResponseHeader("Location");
                    else reply = Reply(post);
                }
                if (moved != null && moved.StartsWith(AnswerFrom, StringComparison.Ordinal))
                {
                    using (UnityWebRequest answer = UnityWebRequest.Get(moved))
                    {
                        answer.timeout = Timeout;
                        yield return answer.SendWebRequest();
                        reply = Reply(answer);
                    }
                }
                if (reply == "ok") Move(file, Sent, MaxKept, "sent the day's summary");
                else if (reply == "refused" && again.Contains(file)) SetAside(file);
                else if (reply == "refused") Move(file, Refused, MaxRefused, "the receiver would not take a summary, so it is not sent again");
                else { Plugin.Log.LogInfo("Play stats: the summary could not be sent; it is kept to try again later."); break; }
            }
            sending = false;
        }

        // "late":1 has the receiver keep a summary sent again apart from the totals, which it counts by the day it arrives
        private static byte[] MarkLate(byte[] body)
        {
            string text = Encoding.UTF8.GetString(body);
            return text.Length > 0 && text[0] == '{' ? Encoding.UTF8.GetBytes("{\"late\":1," + text.Substring(1)) : body;
        }

        // the script answers "ok" once the row is written and "refused" for one it will never take; a sign-in page or an error
        // page is neither
        private static string Reply(UnityWebRequest r)
        {
            return r.result == UnityWebRequest.Result.Success ? r.downloadHandler.text.Trim() : "";
        }

        private static void Move(string file, string folder, int max, string what)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string to = Path.Combine(folder, Path.GetFileName(file));
                if (File.Exists(to)) File.Delete(to);
                File.Move(file, to);
                Trim(folder, max);
                Plugin.Log.LogInfo("Play stats: " + what + " (copy: " + Path.GetFileName(file) + " in HungToDry-stats/" + Path.GetFileName(folder) + ").");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Play stats: could not file the copy: " + e.Message); }
        }

        private static void SetAside(string file)
        {
            try
            {
                if (!File.Exists(file)) return;                          // another game filed it: keep its copy
                string to = Path.ChangeExtension(file, null) + RefusedTwice;
                if (File.Exists(to)) File.Delete(to);
                File.Move(file, to);
                Plugin.Log.LogInfo("Play stats: the receiver refused an old summary again; it stays in HungToDry-stats/refused for good.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Play stats: could not file the copy: " + e.Message); }
        }

        private static string[] Files(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return new string[0];
                string[] files = Directory.GetFiles(folder, "*.json");
                Array.Sort(files, StringComparer.Ordinal);
                return files;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return new string[0]; }
        }

        private static void Trim(string folder, int max)
        {
            string[] files = Files(folder);
            for (int i = 0; i < files.Length - max; i++) File.Delete(files[i]);
        }
    }
}
