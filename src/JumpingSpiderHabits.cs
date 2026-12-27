// Bob learns the crew's habits (design: bob-habits/design.md). Host only. Per crewmate (SpiderFavourite.KeyOf) three counts are kept with the
// named spider's save: how often they run in through the ship doors, how often they throw the fetch toy, and which facility entrance they use.
// Counts fade a little every day. Once a crewmate has done a thing Learned times, Bob's odds shift toward them (never certain: the shift is
// capped). Save lines: "habit<TAB>key<TAB>kind<TAB>value" (kind door/fetch/e<entranceId>), "habitday<TAB>day". Old versions skip them.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderHabits
    {
        internal static ConfigEntry<bool> On;
        internal static ConfigEntry<float> FadePerDay;
        internal const string Door = "door", Fetch = "fetch";
        internal const float Learned = 5f;       // a habit counts only from this many repeats
        internal const float MostBoost = 0.5f;   // chance = base x (1 + MostBoost x share), so at most 1.5x
        private static readonly Dictionary<string, Dictionary<string, float>> Counts = new Dictionary<string, Dictionary<string, float>>();
        private static int lastDay = -1;
        private static float nextWatch;

        // a crewmate at the last look; Out is where they last stood outdoors, used to tell which entrance they took
        private sealed class Was
        {
            internal bool InShip, InFactory;
            internal Vector3 Out, Last;
            internal float At;
            internal int Rate = 1, EnterRate = 1;                     // what their habits count for (more with it on their head)
            internal readonly List<float> Fast = new List<float>();   // when the last few fast samples were
            internal float EnteredAt = -99f;                          // the ship entry still being judged (-99: none)
        }

        // PlayerControllerB.isSprinting is only set on the player's own game, so the host judges running by how fast the player really moves.
        // Measured in game (22 Dec, 7 joiner sprints into the ship, 3 walks): the first sample at the doorway often reads only 5.6 to 7.6 m/s
        // (a short run-up from a standing start) but the sprint goes on at 7 to 9 m/s for the next second; a walk reads 3.3 to 5.4 m/s, with
        // a lone 6.4 spike. So: two samples above RunSpeed within RunWindow seconds either side of stepping into the ship = a run.
        private const float RunSpeed = 6f, RunWindow = 1f;
        private const int RunSamples = 2;
        private static readonly Dictionary<ulong, Was> was = new Dictionary<ulong, Was>();

        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetLearnsHabits", true,
                "The named jumping spider picks up its crew's habits. Only the host's setting matters.");
            FadePerDay = c.BindDoc("Jumping", "PetHabitFade", 0.1f,
                "How much of each habit it forgets every day (0 = never, 0.1 = a tenth). Only the host's setting matters.");
        }

        internal static bool Active { get { return On != null && On.Value && Net.IsHost && SpiderPet.Named; } }
        private static int Today { get { StartOfRound s = StartOfRound.Instance; return s != null && s.gameStats != null ? s.gameStats.daysSpent : 0; } }

        internal static void Clear() { Counts.Clear(); was.Clear(); lastDay = -1; cachedEntrance = null; cachedKey = missKey = null; }

        // ---- counting ----
        internal static void Add(PlayerControllerB p, string kind, int times = 1)
        {
            if (!Active || p == null) return;
            Fade();
            Dictionary<string, float> d = HabitsOf(SpiderFavourite.KeyOf(p));
            float v; d.TryGetValue(kind, out v);
            d[kind] = v += times;
            Plugin.Dbg("Jumping Spider: [HABITS] " + p.playerUsername + " " + kind + " = " + v.ToString("0.0") + ".");
        }

        // this crewmate's counts, created empty the first time
        private static Dictionary<string, float> HabitsOf(string key)
        {
            Dictionary<string, float> d;
            if (!Counts.TryGetValue(key, out d)) Counts[key] = d = new Dictionary<string, float>();
            return d;
        }

        private static string EntranceKind(EntranceTeleport e) { return "e" + e.entranceId; }

        private static void Fade()
        {
            int day = Today;
            if (lastDay < 0) { lastDay = day; return; }
            if (day <= lastDay) return;
            float keep = Mathf.Pow(1f - Mathf.Clamp01(FadePerDay != null ? FadePerDay.Value : 0.1f), day - lastDay);
            lastDay = day;
            foreach (Dictionary<string, float> d in Counts.Values)
                foreach (string kind in new List<string>(d.Keys)) d[kind] *= keep;
            Plugin.Dbg("Jumping Spider: [HABITS] a day passed; every habit fades to " + keep.ToString("0.00") + " of what it was.");
        }

        // how much of this habit (across the crew) belongs to p: 0 until p has done it Learned times, else p's share (0..1)
        internal static float Share(PlayerControllerB p, string kind)
        {
            if (!Active || p == null) return 0f;
            Fade();
            float mine = Get(SpiderFavourite.KeyOf(p), kind);
            if (mine < Learned) return 0f;
            float all = 0f;
            foreach (Dictionary<string, float> d in Counts.Values) { float v; if (d.TryGetValue(kind, out v)) all += v; }
            return all <= 0f ? 0f : mine / all;
        }

        private static float Get(string key, string kind)
        {
            Dictionary<string, float> d; float v;
            return Counts.TryGetValue(key, out d) && d.TryGetValue(kind, out v) ? v : 0f;
        }

        // multiplier for the day's chance of lying in wait at the doors: the biggest door runner's share (a crew that all run in changes little)
        internal static float AmbushBoost()
        {
            if (!Active) return 1f;
            float best = 0f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled) best = Mathf.Max(best, Share(p, Door));
            return 1f + MostBoost * best;
        }

        // the facility entrance (outside end) the crew uses most, once one has been used Learned times and takes at least half the uses; else the given one
        internal static EntranceTeleport PreferDoor(EntranceTeleport nearest)
        {
            if (!Active || nearest == null) return nearest;
            Fade();
            EntranceTeleport e = TopEntrance();
            if (e == null) return nearest;
            if (e != nearest) Plugin.Dbg("Jumping Spider: [HABITS] it heads for the entrance the crew uses most (" + DoorCrossing.Name(e) + ") instead of the nearest.");
            return e;
        }

        // the facility entrance (outside end) that has been used Learned times and takes at least half the crew's uses, or null
        private static EntranceTeleport TopEntrance()
        {
            var byEntrance = new Dictionary<string, float>();
            float all = 0f;
            foreach (Dictionary<string, float> d in Counts.Values)
                foreach (KeyValuePair<string, float> kv in d)
                {
                    if (!kv.Key.StartsWith("e")) continue;
                    float v; byEntrance.TryGetValue(kv.Key, out v);
                    byEntrance[kv.Key] = v + kv.Value;
                    all += kv.Value;
                }
            string top = null;
            float topV = 0f;
            foreach (KeyValuePair<string, float> kv in byEntrance)
                if (kv.Value > topV) { top = kv.Key; topV = kv.Value; }
            if (top == null || topV < Learned || topV / all < 0.5f) return null;
            // looking the doors up walks every object in the scene: keep the one found, and after a miss (the doors are not there, say in
            // orbit) wait before looking again. A door of an earlier moon is destroyed, which counts as null here.
            if (cachedEntrance != null && cachedKey == top) return cachedEntrance;
            if (missKey == top && Time.time < lookAgainAt) return null;
            foreach (EntranceTeleport e in UnityEngine.Object.FindObjectsOfType<EntranceTeleport>())
                if (e != null && e.isEntranceToBuilding && EntranceKind(e) == top) { cachedEntrance = e; cachedKey = top; return e; }
            missKey = top; lookAgainAt = Time.time + 10f;
            return null;
        }
        private static EntranceTeleport cachedEntrance;
        private static string cachedKey, missKey;
        private static float lookAgainAt;

        // What Bob has learnt, in plain words, for the BOB page (host only; see BobLearnt.cs). Only habits that already change what he
        // does are listed: the same Learned threshold as Share and PreferDoor. null = switched off; empty = on, nothing learnt yet.
        internal static List<string> LearntLines()
        {
            if (On == null || !On.Value) return null;
            var r = new List<string>();
            StartOfRound s = StartOfRound.Instance;
            if (!Active || s == null || s.allPlayerScripts == null) return r;
            Fade();
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || string.IsNullOrEmpty(p.playerUsername) || !(p.isPlayerControlled || p.isPlayerDead)) continue;
                string key = SpiderFavourite.KeyOf(p);
                if (Get(key, Door) >= Learned) r.Add(BobLearnt.Clean(p.playerUsername) + " runs in through the door");
                if (Get(key, Fetch) >= Learned) r.Add(BobLearnt.Clean(p.playerUsername) + " throws the fetch toy");
            }
            EntranceTeleport top = TopEntrance();
            if (top != null) r.Add("The crew usually goes in by " + DoorCrossing.Name(top));
            return r;
        }

        // ---- watching the crew (host, every frame from the plugin's tick; works at 5 Hz) ----
        internal static void Watch()
        {
            if (!Active || Time.time < nextWatch) return;
            nextWatch = Time.time + 0.2f;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !s.shipHasLanded) return;
            float now = Time.time;
            Vector3 door = Stowaway.DoorOutside();
            foreach (PlayerControllerB p in s.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead) WatchPlayer(p, now, door);
        }

        // one look at one living crewmate: running into the ship, going into the facility, where they were last outdoors
        private static void WatchPlayer(PlayerControllerB p, float now, Vector3 door)
        {
            bool inShip = p.isInHangarShipRoom, inFactory = p.isInsideFactory;
            Vector3 pos = p.transform.position;
            Was w;
            if (!was.TryGetValue(p.playerClientId, out w))
            {
                was[p.playerClientId] = new Was { InShip = inShip, InFactory = inFactory, Out = pos, Last = pos, At = now };
                return;
            }
            Vector3 step = pos - w.Last; step.y = 0f;
            float moved = step.magnitude, dt = now - w.At;
            float speed = dt > 0.05f ? moved / dt : 0f;
            if (moved < 3f && speed > RunSpeed && speed < SpiderThreat.MostSpeed) w.Fast.Add(now);
            w.Fast.RemoveAll(t => now - t > 2f * RunWindow);
            w.Last = pos; w.At = now;
            if (!w.InShip && inShip && door != Vector3.zero && Vector3.Distance(pos, door) < 6f) { w.EnteredAt = now; w.EnterRate = w.Rate; }
            if (w.EnteredAt > 0f) JudgeRun(p, w, now);
            if (!w.InFactory && inFactory)
            {
                EntranceTeleport e = DoorCrossing.Nearest(true, w.Out);
                if (e != null && Vector3.Distance(e.entrancePoint.position, w.Out) < 12f) Add(p, EntranceKind(e), w.Rate);
            }
            if (!inFactory && !inShip) { w.Out = pos; w.Rate = SpiderSchool.Rate(p); }
            w.InShip = inShip;
            w.InFactory = inFactory;
        }

        // a ship entry is judged for RunWindow seconds: RunSamples fast samples from RunWindow before it up to now make it a run
        private static void JudgeRun(PlayerControllerB p, Was w, float now)
        {
            int fast = 0;
            foreach (float t in w.Fast) if (t >= w.EnteredAt - RunWindow) fast++;
            bool ran = fast >= RunSamples, expired = now - w.EnteredAt > RunWindow;
            if (!ran && !expired) return;
            if (ran) Add(p, Door, w.EnterRate);
            Plugin.Dbg("Jumping Spider: [HABITS] " + p.playerUsername + " stepped into the ship with " + fast + " fast sample(s): " + (ran ? "a run" : "a walk") + ".");
            w.EnteredAt = -99f;
        }

        // ---- the save ----
        internal static void Save(StringBuilder b)
        {
            if (Counts.Count == 0) return;
            b.Append("habitday\t").Append(lastDay).Append('\n');
            foreach (KeyValuePair<string, Dictionary<string, float>> kv in Counts)
            {
                string key = kv.Key.Replace('\t', ' ').Replace('\n', ' ');
                foreach (KeyValuePair<string, float> h in kv.Value)
                    if (h.Value >= 0.05f)
                        b.Append("habit\t").Append(key).Append('\t').Append(h.Key).Append('\t')
                            .Append(h.Value.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        // true if the line was one of ours
        internal static bool Load(string[] w)
        {
            if (w.Length == 2 && w[0] == "habitday")
            {
                int day;
                if (int.TryParse(w[1], out day)) lastDay = day;
                return true;
            }
            if (w.Length < 4 || w[0] != "habit") return false;
            float v;
            if (!float.TryParse(w[3], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return true;
            HabitsOf(w[1])[w[2]] = v;
            return true;
        }

        // test and log: what Bob has learned
        internal static string Report()
        {
            var r = new StringBuilder("habits (lastDay " + lastDay + "):");
            foreach (KeyValuePair<string, Dictionary<string, float>> kv in Counts)
                foreach (KeyValuePair<string, float> h in kv.Value)
                    r.Append(' ').Append(kv.Key).Append('/').Append(h.Key).Append('=').Append(h.Value.ToString("0.0"));
            return r.ToString();
        }
        internal static void AddForTest(PlayerControllerB p, string kind, int n) { for (int i = 0; i < n; i++) Add(p, kind); }
    }
}
