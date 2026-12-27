// Who needs him. The named jumping spider keeps a tally of who in the crew gets hurt or caught, and once it has learnt to (from
// enough of that happening, or by itself after enough moons with them; JumpingSpiderSchool.cs) it stays nearer to whoever it happens
// to most: it comes over when they are some way off, and follows them first inside the facility. It does not drop anything more
// urgent for this. Host only; the tally is saved with the pet. Log tag: [HTD-NEEDY].
using System;
using System.Collections.Generic;
using System.Text;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderNeedy
    {
        internal static readonly SpiderSchool.Trick Lesson = new SpiderSchool.Trick("needy", "Who needs him", 3, false);

        internal static int HurtLeast = 10;          // health lost at once that counts
        internal static float CountAgain = 10f;      // s before the same player counts again (one attack is one time)
        internal static int Least = 2;               // times before anyone is "the one"
        private const float LookEvery = 0.5f;
        private const int MostKept = 32;
        private const string SaveKey = "hurt:";

        private sealed class Seen { internal int Health; internal bool Caught; internal float Next; internal int Rate = 1; }
        private static readonly Dictionary<int, Seen> last = new Dictionary<int, Seen>();               // by player slot, while alive
        private static readonly Dictionary<string, int> tally = new Dictionary<string, int>();         // by SpiderFavourite.KeyOf
        private static float nextLook;

        // every game, once a frame
        internal static void Tick()
        {
            if (!Net.IsHost || Time.time < nextLook) return;
            nextLook = Time.time + LookEvery;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null || s.inShipPhase || !SpiderPet.Named) { last.Clear(); return; }
            for (int i = 0; i < s.allPlayerScripts.Length; i++)
            {
                PlayerControllerB p = s.allPlayerScripts[i];
                Seen was;
                bool known = last.TryGetValue(i, out was);
                if (p == null || (!p.isPlayerControlled && !p.isPlayerDead)) { last.Remove(i); continue; }
                if (p.isPlayerDead)
                {
                    if (known) { last.Remove(i); Count(p, was, "died"); }
                    continue;
                }
                bool caught = Caught(p);
                if (!known) { last[i] = new Seen { Health = p.health, Caught = caught, Rate = SpiderSchool.Rate(p) }; continue; }
                if (caught && !was.Caught) Count(p, was, "was caught");
                else if (was.Health - p.health >= HurtLeast) Count(p, was, "was hurt");
                was.Health = p.health; was.Caught = caught;
                was.Rate = SpiderSchool.Rate(p);    // for next time: what hurts them may knock him off their head before we look
            }
        }

        private static bool Caught(PlayerControllerB p)
        {
            return Cocoon.IsCocooned(p) || OgreNet.IsNetted(p) || TrapdoorGrip.Holds((int)p.playerClientId) || p.inAnimationWithEnemy != null;
        }

        private static void Count(PlayerControllerB p, Seen was, string how)
        {
            if (Time.time < was.Next) return;
            was.Next = Time.time + CountAgain;
            string k = SpiderFavourite.KeyOf(p);
            int n; tally.TryGetValue(k, out n);
            if (n == 0 && tally.Count >= MostKept) return;
            n += was.Rate;
            tally[k] = n;
            Plugin.Dbg("[HTD-NEEDY] " + p.playerUsername + " " + how + ": " + n + " time(s).");
            SpiderSchool.Saw(Lesson, was.Rate);
        }

        // host: the living crew member it happens to most, once it has learnt to tell; null = nobody stands out yet
        internal static PlayerControllerB One()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !SpiderPet.Named || !SpiderSchool.Knows(Lesson)) return null;
            PlayerControllerB best = null; int most = Least - 1;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || SpiderGrudge.Against(p)) continue;
                int n; tally.TryGetValue(SpiderFavourite.KeyOf(p), out n);
                if (n > most || (n == most && best != null && SpiderFavourite.Player == p)) { most = n; best = p; }
            }
            return best;
        }

        // ---- the save (in the school's rows) ----
        internal static void Save(StringBuilder b)
        {
            foreach (KeyValuePair<string, int> kv in tally)
                b.Append(SaveKey).Append(BobLearnt.Clean(kv.Key)).Append('\t').Append(kv.Value).Append('\n');
        }

        internal static bool Load(string key, int n)
        {
            if (!key.StartsWith(SaveKey, StringComparison.Ordinal)) return false;
            if (tally.Count < MostKept && n > 0) tally[key.Substring(SaveKey.Length)] = n;
            return true;
        }

        internal static void Clear() { tally.Clear(); last.Clear(); }

        // ---- the BOB page (BobLearnt.cs, host) ----
        internal static List<string> PageLines()
        {
            var lines = new List<string>();
            if (SpiderPet.Named && SpiderSchool.Knows(Lesson))
            {
                PlayerControllerB p = One();
                lines.Add(p == null ? Lesson.Page : Lesson.Page + ": " + p.playerUsername);
            }
            return lines;
        }
    }

    public partial class JumpingSpiderAI
    {
        private const float NeedyFar = 8f, NeedyClose = 3.5f, NeedySee = 45f;
        private PlayerControllerB needyOne;          // host: walking over to them now
        private float nextNeedyLook;

        // host, from the AI interval: out on the moon, they have got some way off and he goes over
        private bool NeedyInterval()
        {
            bool free = SpiderPet.Is(this) && mood == Mood.Calm && isOutside && !Recalled && !stowed && !Guarding && stunNormalizedTimer <= 0f
                && fetchStep == FetchStep.None && followStep == FollowStep.None;
            StartOfRound s = StartOfRound.Instance;
            if (!free || !s.shipHasLanded || s.shipIsLeaving) { needyOne = null; return false; }
            if (needyOne == null)
            {
                if (Time.time < nextNeedyLook) return false;
                nextNeedyLook = Time.time + 1f;
                PlayerControllerB p = SpiderNeedy.One();
                if (p == null || p.isInsideFactory || p.isInHangarShipRoom) return false;
                float off = Vector3.Distance(p.transform.position, transform.position);
                if (off < NeedyFar || off > NeedySee) return false;
                needyOne = p;
                Plugin.Dbg("[HTD-NEEDY] " + SpiderPet.Name + " goes to stay near " + p.playerUsername + " (" + off.ToString("0") + " m off).");
            }
            float d = Vector3.Distance(needyOne.transform.position, transform.position);
            if (needyOne.isPlayerDead || needyOne.isInsideFactory || needyOne.isInHangarShipRoom || d <= NeedyClose || d > NeedySee)
            {
                needyOne = null; nextNeedyLook = Time.time + 3f;
                return false;
            }
            watching = needyOne;
            FollowWalk(needyOne.transform.position, d > 14f ? 6f : 3.6f);
            base.DoAIInterval();
            return true;
        }

        // host, following the crew inside: that one before whoever is nearest
        private PlayerControllerB NeedyInside(PlayerControllerB nearest)
        {
            if (!SpiderPet.Is(this)) return nearest;
            PlayerControllerB p = SpiderNeedy.One();
            return p != null && p.isInsideFactory ? p : nearest;
        }
    }
}
