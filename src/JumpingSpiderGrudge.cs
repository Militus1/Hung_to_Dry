// The named jumper's grudges: a crewmate who hits it is remembered for some days. Until then it keeps away from them out on the
// moon, does not greet them, ride on them, learn from them or let them pet it, and they cannot be its favourite (one who already is
// gets no favourite's treatment until it forgives them). Each new hit starts the days again. The host decides and saves it with the
// pet counts (JumpingSpiderFavourite.cs), which also tell the others who is in its bad books.
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;

namespace SpiderCocoon
{
    internal static class SpiderGrudge
    {
        internal static ConfigEntry<int> Days, TreatsWanted;
        private const string All = "*";         // in place of a crewmate: it is furious with all of them (JumpingSpiderLeftBehind.cs)
        internal static void Bind(ConfigFile c)
        {
            Days = c.BindDoc("Jumping", "PetGrudgeDays", 2,
                "A crewmate who hits the named jumping spider is in its bad books for this many days (the day of the hit counts as one; another hit starts again). Hold E on it to apologise (accepted from the next day). Meanwhile it keeps away from them, will not ride on them, learn from them or be petted by them, and they cannot be its favourite. 0 = no grudges.");
            TreatsWanted = c.BindDoc("Jumping", "PetLeftBehindTreats", 5,
                "A named jumping spider left behind in the facility waits on that moon, and is furious with the whole crew when you land there again: this many treats win it round. 0 = it is not angry.");
        }

        // who (SpiderFavourite.KeyOf) and the day count at which it is over (the other games only get who, not when)
        private static readonly Dictionary<string, int> Until = new Dictionary<string, int>();

        private static bool Enabled { get { return Days == null || Days.Value > 0; } }
        internal static bool Furious { get { return Until.ContainsKey(All); } }
        internal static bool Any { get { return Furious || Sulky || (Enabled && Until.Count > 0); } }
        private const string SulkKey = "~sulk";     // kept aboard too long (JumpingSpiderSulk.cs): sulking, with nobody in particular
        internal static bool Sulky { get { return Until.ContainsKey(SulkKey); } }
        internal static void Sulk(bool on)
        {
            if (!Net.IsHost || on == Sulky) return;
            if (on) Until[SulkKey] = int.MaxValue; else Until.Remove(SulkKey);
            SpiderFavourite.Send();
        }
        internal static bool Against(PlayerControllerB p) { return p != null && (Furious || (Enabled && Until.ContainsKey(SpiderFavourite.KeyOf(p)))); }

        // host: furious with the whole crew, or over it
        internal static void Everyone(bool furious)
        {
            if (!Net.IsHost) return;
            if (furious) Until[All] = int.MaxValue; else Until.Remove(All);
            SpiderFavourite.Send();
        }
        private static int Today { get { StartOfRound s = StartOfRound.Instance; return s != null && s.gameStats != null ? s.gameStats.daysSpent : 0; } }

        // host: this crewmate wronged the named one (hit it; anything else that upsets it can call this too)
        internal static void Start(PlayerControllerB p)
        {
            if (!Net.IsHost || !Enabled || !SpiderPet.Named || p == null) return;
            string k = SpiderFavourite.KeyOf(p);
            bool fresh = !Until.ContainsKey(k);
            int today = Today;
            Until[k] = today + (Days != null ? Days.Value : 2);
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " holds a grudge against " + p.playerUsername + " until day " + Until[k] + " (today " + today + ").");
            if (!fresh) return;
            Net.Chat(SpiderPet.Name + " will remember that, " + p.playerUsername + ".");
            SpiderFavourite.Send();
        }

        // host: this crewmate says sorry (hold E on it). Accepted from the day after the hit, so a hit still costs something.
        internal static void Apologise(PlayerControllerB p)
        {
            if (!Net.IsHost) return;
            string k = SpiderFavourite.KeyOf(p);
            if (Furious) { Net.Chat(SpiderPet.Name + " will not hear sorry. It wants a " + SpiderLeftBehind.Craving + "."); return; }
            int until;
            if (!Until.TryGetValue(k, out until)) return;
            int hitDay = until - (Days != null ? Days.Value : 2);
            if (Today <= hitDay) { Net.Chat(SpiderPet.Name + " isn't ready to forgive you yet, " + p.playerUsername + "."); return; }
            Forgive(k);
            Net.Chat(SpiderPet.Name + " forgives " + p.playerUsername + ".");
        }

        // host: forgiven (time is up, an apology or a gift). True if there was a grudge.
        internal static bool Forgive(string key)
        {
            if (!Net.IsHost || !Until.Remove(key)) return false;
            SpiderFavourite.Send();
            return true;
        }

        // host, from the favourite's tick: time is up once the ship is back in orbit
        internal static void Tick(StartOfRound s)
        {
            if (!s.inShipPhase || Until.Count == 0) return;
            int today = Today;
            List<string> over = null;
            foreach (KeyValuePair<string, int> kv in Until)
            {
                if (today < kv.Value) continue;
                if (over == null) over = new List<string>();
                over.Add(kv.Key);
            }
            if (over == null) return;
            foreach (string k in over) { Forgive(k); Plugin.Dbg("Jumping Spider: the grudge against " + k + " is over."); }
        }

        internal static void Clear() { Until.Clear(); }

        // ---- the save: one "grudge<TAB>key<TAB>day" line each, in the favourite's blob (older versions skip them) ----
        internal static void Save(System.Text.StringBuilder b)
        {
            foreach (KeyValuePair<string, int> kv in Until) b.Append("grudge\t").Append(kv.Key.Replace('\t', ' ').Replace('\n', ' ')).Append('\t').Append(kv.Value).Append('\n');
        }

        internal static bool Load(string[] w)
        {
            if (w.Length < 3 || w[0] != "grudge") return false;
            int day; if (w[1].Length > 0 && int.TryParse(w[2], out day)) Until[w[1]] = day;
            return true;
        }

        // ---- telling the others (inside the favourite's message) ----
        internal static string Keys() { return Any ? string.Join("\t", Until.Keys) : ""; }
        internal static void SetKeys(string keys)
        {
            Until.Clear();
            if (string.IsNullOrEmpty(keys)) return;
            foreach (string k in keys.Split('\t')) Until[k] = int.MaxValue;
        }
    }
}
