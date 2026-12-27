// Opt-in anonymous play stats: one small summary per in-game day, to see what needs tuning.
// Nothing is counted or sent unless this player pressed Yes (StatsConsent). No names, Steam IDs, positions, chat or free text go in a
// packet (the one code in it, player_id, is StatsId's and changes every day), only the mod's own keys and numbers, moon and
// weather names, and names of settings.
// Almost everything is WATCHED from one object of our own (the cocoons, the spawned spiders, the stowaway), so the rest of the mod
// only has a few one-line Stats.X calls, and each of those does nothing while no day is being recorded.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class Stats
    {
        private const int Schema = 2;   // 2 = adds "day" and "player_id" (StatsId)

        // one day's numbers; null while nothing is being recorded
        internal static StatsDay Day;

        internal static void Count(string key) { if (Day != null) Day.Add(Day.Counts, key); }

        // a catch that wraps nobody, so there is no cocoon for WatchCocoons to see (the ogre-faced spider's net)
        internal static void Catch(string kind) { if (Day != null) Day.Add(Day.Catches, kind); }

        // burrows and webs put down while the level is still being built, before the day's recording has begun
        internal static readonly Dictionary<string, int> Early = new Dictionary<string, int>();

        // a tarantula's pounce at a player has landed
        internal static void Pounce(bool caught) { Count(caught ? "tarantula_pounce_hit" : "tarantula_pounce_dodged"); }

        // a tarantula bit a player at point blank, with no leap
        internal static void CloseBite() { Count("tarantula_bite_close"); }

        // a burrow or web was put down, or there was no room for one
        internal static void Placed(string what, bool ok, int n = 1)
        {
            if (n <= 0) return;
            string key = what + (ok ? "_placed" : "_no_room");
            if (Day != null) { Day.Add(Day.Counts, key, n); return; }
            if (!StatsConsent.Sharing) return;                  // nothing is counted without a Yes
            int have;
            Early.TryGetValue(key, out have);
            Early[key] = have + n;
        }

        // ---------------- the packet ----------------

        // mods we have code for, and the lobby-size mods (frame times and errors read differently in a big lobby): only whether
        // each one is there. The receiver must know a name before the mod sends it, or it refuses the whole summary.
        private static readonly string[,] KnownMods =
        {
            { "lethallib", "evaisa.lethallib" }, { "dawnlib", "com.github.teamxiaolan.dawnlib" }, { "lethalconfig", "ainavt.lc.lethalconfig" },
            { "lunarconfig", "Crafty.LunarConfig" }, { "wesley_moons", "JacobG5.WesleyMoons" }, { "wesley_tools", "MagicWesley.WesleysInteriorTools" },
            { "wider_ship", "mborsh.WiderShipMod" }, { "two_story_ship", "MelanieMelicious.2StoryShip" }, { "needycats", "Jordo.NeedyCats" },
            { "fairai", "GoldenKitten.FairAI" }, { "starlancer_ai_fix", "AudioKnight.StarlancerAIFix" }, { "natural_selection", "fandovec03.NaturalSelection" },
            { "spider_position_fix", "fandovec03.SpiderPositionFix" }, { "arachnophilia", "impulse.Arachnophilia" }, { "sellbodies", "Entity378.sellbodies" },
            { "butler_knife", "ProperButler" }, { "bullmoose", "lethalmoose.bullmoose" }, { "tempcy_gun", "TempcyGunMod" },
            { "true_terror", "TrueTerrorInside" }, { "model_replacement", "meow.ModelReplacementAPI" }, { "ship_turret", "daniel.lethalcompany.shipturret" },
            { "utility_drone", "achachala.utilitydrone" },
            { "more_company", "me.swipez.melonloader.morecompany" }, { "bigger_lobby", "BiggerLobby" },
        };

        internal static string Build(StatsDay day, string ended)
        {
            JObject p = new JObject();
            p["schema"] = Schema;
            p["mod"] = Plugin.Version;
            p["game"] = day.GameVersion;
            p["role"] = day.Host ? "host" : "joiner";
            p["players"] = day.Players;
            p["moon"] = day.Moon;
            p["weather"] = day.Weather;
            p["ended"] = ended;
            string today = StatsId.Today();
            p["day"] = today;
            p["player_id"] = StatsId.For(today);
            p["seconds"] = Mathf.RoundToInt(day.Seconds);
            p["counts"] = Numbers(day.Counts);
            p["catches"] = Numbers(day.Catches);
            p["spawned"] = Numbers(day.Spawned);
            p["still_wrapped"] = day.Wrapped.Count;
            p["rescue_seconds"] = day.RescueSeconds.ToString();
            p["death_seconds"] = day.DeathSeconds.ToString();
            p["errors"] = Numbers(day.Errors);
            p["failed_parts"] = new JArray(SafeStart.FailedParts);
            p["frames_spiders_seen"] = day.Seen.ToJson();
            p["frames_no_spider_seen"] = day.Unseen.ToJson();
            JObject mods = new JObject();
            for (int i = 0; i < KnownMods.GetLength(0); i++)
                mods[KnownMods[i, 0]] = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(KnownMods[i, 1]);
            p["mods"] = mods;
            p["settings_changed"] = ChangedSettings();
            return p.ToString(Newtonsoft.Json.Formatting.None);
        }

        private static JObject Numbers(Dictionary<string, int> d)
        {
            JObject o = new JObject();
            foreach (KeyValuePair<string, int> kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        // "Section/Key" of each setting that is not at its default; the value too for switches, numbers and choices, never for text
        private static JObject ChangedSettings()
        {
            JObject o = new JObject();
            foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> kv in (IDictionary<ConfigDefinition, ConfigEntryBase>)Plugin.Cfg)
            {
                ConfigEntryBase e = kv.Value;
                if (kv.Key.Section == StatsConsent.Section || kv.Key.Key == "SettingsUpdate" || Equals(e.BoxedValue, e.DefaultValue)) continue;
                string name = kv.Key.Section + "/" + kv.Key.Key;
                Type t = e.SettingType;
                if (t == typeof(bool) || t == typeof(int) || t == typeof(float) || t.IsEnum)
                    o[name] = e.GetSerializedValue();
                else o[name] = null;
            }
            return o;
        }

        // ---------------- errors ----------------

        private static readonly Regex OurFrame = new Regex(@"(?:at )?(SpiderCocoon\.[A-Za-z0-9_.+<>]+)");
        private static readonly Regex ExceptionType = new Regex(@"\b([A-Za-z]+Exception)\b");

        // every error line of ours starts with its own code (tools\error_codes, ERROR_CODES.md)
        private static readonly Regex ErrorCode = new Regex(@"\[HTD-(E\d{3,4})\]");
        // for a coded line only a real stack line counts, so a path or name in the message can never pass for one
        private static readonly Regex StackLine = new Regex(@"^\s*at (SpiderCocoon\.[A-Za-z0-9_.+<>]+)", RegexOptions.Multiline);

        // Which part of the mod an error came from, as its code and code names only ("E019 Cocoon.Begin NullReferenceException"):
        // never the message's own words, which can hold a player's name or a file path. Null = not one of ours.
        internal static string ErrorKey(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match code = ErrorCode.Match(text);
            Match at = (code.Success ? StackLine : OurFrame).Match(text);
            if (!code.Success && !at.Success) return null;
            Match type = ExceptionType.Match(text);
            string where = at.Success ? at.Groups[1].Value.Substring("SpiderCocoon.".Length).TrimEnd('.') : "";
            string key = code.Success ? code.Groups[1].Value + (at.Success ? " " + where : "") : where;
            return key + (type.Success ? " " + type.Groups[1].Value : "");
        }
    }

    // A code that tells "how many different players sent stats today" without telling who. Each computer keeps one random secret
    // (the game's saved preferences, like the Yes answer); a summary carries only SHA-256(secret:date), cut to 16 hex
    // characters. The secret never leaves the computer, and the codes of two days cannot be linked to each other or to a player.
    // The secret is made when the first summary is built (so only after a Yes) and thrown away on a No.
    internal static class StatsId
    {
        private const int SecretBytes = 32;

        private static string SecretKey { get { return StatsConsent.PrefKey + ".Secret"; } }

        internal static string Today() { return DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        internal static string For(string day)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Secret() + ":" + day));
                return Hex(hash, 8);
            }
        }

        internal static void Forget() { PlayerPrefs.DeleteKey(SecretKey); }

        private static string Secret()
        {
            string secret = PlayerPrefs.GetString(SecretKey, "");
            if (secret.Length == SecretBytes * 2) return secret;
            byte[] bytes = new byte[SecretBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            secret = Hex(bytes, bytes.Length);
            PlayerPrefs.SetString(SecretKey, secret);
            PlayerPrefs.Save();
            return secret;
        }

        private static string Hex(byte[] bytes, int count) { return BitConverter.ToString(bytes, 0, count).Replace("-", "").ToLowerInvariant(); }
    }

    // frame times, kept as totals
    internal struct FrameTally
    {
        internal int Frames, Over33, Over50;
        internal float Time;

        internal void Add(float dt)
        {
            Frames++; Time += dt;
            if (dt > 0.0333f) Over33++;
            if (dt > 0.05f) Over50++;
        }

        internal JObject ToJson()
        {
            JObject o = new JObject();
            o["frames"] = Frames;
            o["average_ms"] = Frames == 0 ? 0f : (float)Math.Round(Time * 1000f / Frames, 2);
            o["over_33ms"] = Over33;
            o["over_50ms"] = Over50;
            return o;
        }
    }

    // how long wrapped players waited: how many, the total and the longest
    internal struct Waits
    {
        private int n; private float total, longest;
        internal void Add(float s) { n++; total += s; if (s > longest) longest = s; }
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "n={0} total={1:0} longest={2:0}", n, total, longest);
        }
    }

    internal sealed class StatsDay
    {
        internal int GameVersion, Players;
        internal bool Host;
        internal string Moon = "", Weather = "";
        internal float Seconds;
        internal readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        internal readonly Dictionary<string, int> Catches = new Dictionary<string, int>();   // by kind of spider
        internal readonly Dictionary<string, int> Spawned = new Dictionary<string, int>();   // by kind of spider
        internal readonly Dictionary<string, int> Errors = new Dictionary<string, int>();
        internal readonly Dictionary<int, float> Wrapped = new Dictionary<int, float>();     // player id -> when they were caught
        internal readonly HashSet<int> Settled = new HashSet<int>();                          // dead, still hanging: already counted
        internal Waits RescueSeconds, DeathSeconds;
        internal FrameTally Seen, Unseen;

        internal void Add(Dictionary<string, int> d, string key, int n = 1)
        {
            int have;
            if (!d.TryGetValue(key, out have) && d.Count >= 60) return;   // a runaway key can't grow a packet without end
            d[key] = have + n;
        }
    }

    // Our own object (the plugin's is destroyed after loading): watches the day.
    internal sealed class StatsRunner : MonoBehaviour, ILogListener
    {
        private static StatsRunner instance;
        private readonly Dictionary<EnemyAI, Renderer[]> spiders = new Dictionary<EnemyAI, Renderer[]>();
        private readonly List<string> pendingErrors = new List<string>();
        private float nextLook, nextSpiders;
        private bool wasStowed, wasPerched, wasMourning;
        private string favourite = "";

        internal static void Ensure()
        {
            if (instance != null) return;
            GameObject go = new GameObject("HungToDry_Stats");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StatsRunner>();
            Application.logMessageReceivedThreaded += instance.UnityLog;
            BepInEx.Logging.Logger.Listeners.Add(instance);
        }

        // ---- errors: from our own log lines, and from exceptions nothing caught. Either can arrive on another thread. ----

        public void LogEvent(object sender, LogEventArgs e)
        {
            if (Stats.Day == null || e.Level > LogLevel.Error || e.Source != Plugin.Log) return;
            Note(Stats.ErrorKey(e.Data as string) ?? "other logged error");
        }

        private void UnityLog(string message, string stack, LogType type)
        {
            if (Stats.Day == null || type != LogType.Exception) return;
            string key = Stats.ErrorKey(message + "\n" + stack);
            if (key != null) Note(key);
        }

        private void Note(string key)
        {
            lock (pendingErrors) { if (pendingErrors.Count < 200) pendingErrors.Add(key); }
        }

        public void Dispose() { }

        // ---- the day ----

        private void Update()
        {
            StatsDay day = Stats.Day;
            if (day != null)
            {
                float dt = Time.unscaledDeltaTime;
                day.Seconds += dt;
                if (AnySpiderSeen()) day.Seen.Add(dt); else day.Unseen.Add(dt);
            }
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.25f;
            try { Look(); }
            catch (Exception e)
            {
                nextLook = Time.unscaledTime + 30f;
                Plugin.Log.LogWarning("Play stats: " + e.Message);
            }
        }

        private bool AnySpiderSeen()
        {
            foreach (KeyValuePair<EnemyAI, Renderer[]> s in spiders)
                foreach (Renderer r in s.Value)
                    if (r != null && r.enabled && r.isVisible) return true;
            return false;
        }

        private void Look()
        {
            StartOfRound sor = StartOfRound.Instance;
            bool onMoon = sor != null && !sor.inShipPhase && sor.currentLevel != null;
            if (sor == null || !StatsConsent.Sharing) Stats.Early.Clear();    // back at the menu, or switched off
            if (!StatsConsent.Sharing) CaughtLog.Forget();   // (kept at the menu, so a failure while loading is still reported)
            if (Stats.Day == null)
            {
                if (onMoon && StatsConsent.Sharing) Begin(sor);
                return;
            }
            if (!StatsConsent.Sharing) { End(null); return; }          // switched off mid-day: nothing of it is kept
            if (!onMoon) { End(sor == null ? "left" : "day"); return; }

            StatsDay day = Stats.Day;
            day.Players = Mathf.Max(day.Players, sor.connectedPlayersAmount + 1);
            if (day.Weather.Length == 0 && TimeOfDay.Instance != null) day.Weather = TimeOfDay.Instance.currentLevelWeather.ToString();
            WatchCocoons(day, sor);
            if (Time.unscaledTime >= nextSpiders) { nextSpiders = Time.unscaledTime + 2f; WatchSpiders(day); }
            WatchBob(day);
            lock (pendingErrors)
            {
                foreach (string key in pendingErrors) day.Add(day.Errors, key);
                pendingErrors.Clear();
            }
        }

        private void Begin(StartOfRound sor)
        {
            Stats.Day = new StatsDay
            {
                GameVersion = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.gameVersionNum : 0,
                Host = Net.IsHost,
                Moon = sor.currentLevel.PlanetName,
                Players = sor.connectedPlayersAmount + 1,
            };
            foreach (KeyValuePair<string, int> kv in Stats.Early) Stats.Day.Add(Stats.Day.Counts, kv.Key, kv.Value);
            Stats.Early.Clear();
            spiders.Clear();
            lock (pendingErrors) pendingErrors.Clear();
            wasStowed = wasPerched = wasMourning = false;
            favourite = SpiderFavourite.Has ? SpiderFavourite.Key : "";
            nextSpiders = 0f;
        }

        private const int MaxCaughtPerReport = 20;

        // why = null: throw the day away
        private void End(string why)
        {
            StatsDay day = Stats.Day;
            Stats.Day = null;
            spiders.Clear();
            if (why == null || day.Seconds < 30f) return;              // a lobby left on landing says nothing
            day.Add(day.Counts, "had_favourite", SpiderFavourite.Has ? 1 : 0);
            // after the logged errors and only a few, so harmless caught ones cannot push the real ones out of the report
            foreach (string key in CaughtLog.Take(MaxCaughtPerReport)) day.Add(day.Errors, key);
            StatsUpload.Send(Stats.Build(day, why));
        }

        // a player caught = a new cocoon; it ends in a death or, if they are alive when it is gone, a rescue
        private static void WatchCocoons(StatsDay day, StartOfRound sor)
        {
            Dictionary<int, CocoonState> active = Cocoon.ActiveStates;
            foreach (KeyValuePair<int, CocoonState> kv in active)
            {
                if (day.Wrapped.ContainsKey(kv.Key) || day.Settled.Contains(kv.Key) || kv.Value.Player == null || kv.Value.Player.isPlayerDead) continue;
                CocoonState st = kv.Value;
                // venom with no spider left to come for them: they lie down and get up again, which is neither a catch nor a rescue
                if (st.NoLiveSpider && st.Catcher == null) { day.Add(day.Counts, "venom_collapse_no_spider"); day.Settled.Add(kv.Key); continue; }
                day.Wrapped[kv.Key] = Time.time;
                day.Add(day.Catches, Catcher(st));
            }
            List<int> over = null;
            foreach (KeyValuePair<int, float> w in day.Wrapped)
            {
                PlayerControllerB p = w.Key < sor.allPlayerScripts.Length ? sor.allPlayerScripts[w.Key] : null;
                bool dead = p != null && p.isPlayerDead;
                if (!dead && active.ContainsKey(w.Key)) continue;
                if (over == null) over = new List<int>();
                over.Add(w.Key);
                if (dead) { day.Add(day.Counts, "died_wrapped"); day.DeathSeconds.Add(Time.time - w.Value); }
                else if (p == null || !p.isPlayerControlled) day.Add(day.Counts, "left_while_wrapped");
                else if (sor.shipIsLeaving) day.Add(day.Counts, "wrapped_at_takeoff");
                else { day.Add(day.Counts, "rescued"); day.RescueSeconds.Add(Time.time - w.Value); }
            }
            if (over != null)
                foreach (int id in over) { day.Wrapped.Remove(id); if (active.ContainsKey(id)) day.Settled.Add(id); }
            day.Settled.RemoveWhere(id => !active.ContainsKey(id));
        }

        private static string Catcher(CocoonState s)
        {
            if (s.Catcher != null) return s.Catcher;          // the spiders that wrap without a bunker spider say who they are
            if (s.Spider == null) return "other";
            if (TarantulaSpider.Is(s.Spider)) return "tarantula";
            return s.Spider.isOutside ? "bunker_outdoors" : "bunker";
        }

        private void WatchSpiders(StatsDay day)
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null || rm.SpawnedEnemies == null) return;
            foreach (EnemyAI e in rm.SpawnedEnemies)
            {
                if (e == null) continue;
                string kind = Kind(e);
                if (kind == null) continue;
                Renderer[] had;
                if (!spiders.TryGetValue(e, out had)) day.Add(day.Spawned, kind);
                if (had == null || had.Length == 0) spiders[e] = e.GetComponentsInChildren<Renderer>();
            }
        }

        private static string Kind(EnemyAI e)
        {
            if (e is TarantulaAI) return "tarantula";
            if (e is TrapdoorSpiderAI) return "trapdoor";
            if (e is OrbWeaverAI) return "orb_weaver";
            if (e is JumpingSpiderAI) return "jumper";
            if (e is OgreSpiderAI) return "ogre";
            SandSpiderAI s = e as SandSpiderAI;
            if (s == null) return null;
            if (TarantulaSpider.Is(s)) return "tarantula";
            return s.isOutside ? "bunker_outdoors" : "bunker";
        }

        // Bob aboard: boarding, perching on the ship's wall, sitting sad, and a change of favourite (the number only, never who)
        private void WatchBob(StatsDay day)
        {
            CountStart(day, "bob_stowaway", Stowaway.Taken, ref wasStowed);
            CountStart(day, "bob_ship_perch", Stowaway.StateName == "Perch", ref wasPerched);
            CountStart(day, "bob_mourning", Stowaway.Mourning, ref wasMourning);
            string now = SpiderFavourite.Has ? SpiderFavourite.Key : "";
            if (now.Length > 0 && now != favourite) day.Add(day.Counts, "bob_new_favourite");
            favourite = now;
        }

        // counts the moment something becomes true, not every look while it stays true
        private static void CountStart(StatsDay day, string key, bool now, ref bool was)
        {
            if (now && !was) day.Add(day.Counts, key);
            was = now;
        }
    }
}
