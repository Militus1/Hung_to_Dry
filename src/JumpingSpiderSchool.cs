// What the named jumping spider learns by watching the crew. It starts out knowing neither first aid nor the rescue carry: it
// learns each by seeing it done (or, in the end, on its own after enough moons with the crew). A new pet starts from scratch.
// First aid comes in four steps, each with something to see: a plain web patch (a bandage seen), a web wrap (an ogre-faced
// spider's net seen), gauze and bandage (one more bandage seen), and the tourniquet (treats wrapped, then a lost limb seen).
// Host decides everything. Only with Injury Overhaul: without it there is nothing to learn, so nothing is counted or shown.
// Another trick later = one more Trick below, a call to Saw() where it can be seen, and Knows() where it is used.
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderSchool
    {
        internal const string DressedName = "HungToDry.SchoolDressed", TipName = "HungToDry.SchoolTip";

        internal sealed class Trick
        {
            internal readonly string Key, Page;     // in the save, and on the BOB page
            internal readonly int Watches;          // times it must see it done
            internal readonly bool Medic;           // part of the first aid (needs it switched on; PetMedicKnowsAlready gives it)
            internal readonly int Alone;            // moons until it works this out by itself (0 = AloneMoons, -1 = not that way)
            internal int Seen;
            internal Trick(string key, string page, int watches, bool medic = true, int alone = 0) { Key = key; Page = page; Watches = watches; Medic = medic; Alone = alone; }
        }

        // the first aid steps, in order; a later one covers the earlier ones ("aid" is the gauze and bandage one)
        internal static readonly Trick Plain = new Trick("plain", "First aid: a web patch", 1, alone: 3),
            Wrap = new Trick("wrap", "First aid: a web wrap", 1, alone: -1),
            Aid = new Trick("aid", "First aid", 1, alone: 5),
            Tourniquet = new Trick("tq", "The tourniquet", 1, alone: 8);
        internal static readonly Trick Carry = new Trick("carry", "The rescue carry", 2),
            Dig = new Trick("dig", "Digging out burrows", 2, medic: false);      // (JumpingSpiderDig.cs)
        private static readonly Trick[] tricks = { Plain, Wrap, Aid, Tourniquet, Carry, Dig, SpiderDanger.Lesson, SpiderNeedy.Lesson, BobNet.Lesson };

        internal static float WatchRange = 10f;     // m, with a clear line of sight
        internal static float CarrySeen = 5f;       // s of one carry it has to watch for it to count
        internal static int AloneMoons = 5;         // moons with the crew after which it has worked everything out by itself
        private static int moons;
        internal static int TreatsToWrap = 3;       // treats it has wrapped before a lost limb can give it the idea
        internal static int IdeaMoons = 2;          // moons after the idea until it works the tourniquet out by itself
        private static int wrapped, idea;           // treats wrapped; the moons count when the idea came, plus 1 (0 = none yet)

        internal static ConfigEntry<bool> KnowsAlready;
        private static ConfigEntry<int> ridingRate;

        // host: is it on this player's head (as a creature, or as the figure in the ship)?
        internal static bool RidingOn(PlayerControllerB p)
        {
            if (p == null || !SpiderPet.Named) return false;
            float since;
            JumpingSpiderAI roamer = SpiderPet.Roamer;
            return roamer != null ? roamer.OnHeadOf(p, out since) : Stowaway.OnHeadOf(p, out since);
        }

        // how much one sighting of what p does counts: more while it rides their head, as it is looking right at it
        internal static int Rate(PlayerControllerB p) { return ridingRate != null && RidingOn(p) ? ridingRate.Value : 1; }

        internal static void Bind(ConfigFile c)
        {
            KnowsAlready = c.Bind("Jumping", "PetMedicKnowsAlready", false,
                "The named jumping spider knows how to look after hurt crew members from the start. Off: it has to learn it. Host's setting.");
            ridingRate = c.BindDoc("Jumping", "PetRidingLearnRate", 2,
                new ConfigDescription("How fast the named jumping spider learns from what you do while it rides on your head (1 = no faster, 2 = twice as fast). Host's setting.", new AcceptableValueRange<int>(1, 3)));
        }

        // there is a pet that can learn: a named spider (the medic lessons also need the first aid on)
        private static bool HasPupil { get { return SpiderPet.Named; } }

        internal static bool Knows(Trick t)
        {
            if (t == BobNet.Lesson) return BobNet.Knows;      // only ever by watching (JumpingSpiderNet.cs)
            if (t.Medic && KnowsAlready != null && KnowsAlready.Value) return true;
            int alone = t.Alone == 0 ? AloneMoons : t.Alone;
            if (t.Seen >= t.Watches || (t.Alone >= 0 && moons >= alone)) return true;
            if (t == Plain) return Knows(Wrap);
            if (t == Wrap) return Knows(Aid);
            return t == Tourniquet && idea > 0 && moons - (idea - 1) >= IdeaMoons;
        }

        // how far its first aid has got: 0 nothing, 1 web patch, 2 web wrap, 3 gauze and bandage, 4 tourniquet too
        internal static int AidStep
        {
            get
            {
                if (Knows(Tourniquet)) return 4;
                if (Knows(Aid)) return 3;
                if (Knows(Wrap)) return 2;
                return Knows(Plain) ? 1 : 0;
            }
        }

        // host: the crew gave it a treat and it wrapped it up (JumpingSpiderGift.cs)
        internal static void WrappedTreat()
        {
            if (!HasPupil || !SpiderMedic.Enabled || wrapped >= TreatsToWrap) return;
            Change(() => wrapped++, "wrapped a treat");
        }

        // host: it is looking at a lost limb that bleeds (his patient's, or one he sees from where he is)
        internal static void SawLostLimb()
        {
            if (!HasPupil || !SpiderMedic.Enabled || idea > 0 || wrapped < TreatsToWrap || !Knows(Aid) || Knows(Tourniquet)) return;
            Change(() => idea = moons + 1, "a lost limb gave it an idea");
        }

        // host: that player is hurt in a way it has not learnt to help with
        internal static bool Untaught(SpiderMedic.Report r)
        {
            if (r.NeedsCarry && !Knows(Carry)) return true;
            if (Knows(Aid)) return false;
            foreach (float b in r.Bleed) if (b > 0.001f) return true;       // below gauze and bandage it cannot stop the bleeding: it stays by them
            return false;
        }

        // ---- the save (with the pet's name; JumpingSpiderPet.cs) ----
        internal static string Blob()
        {
            var b = new StringBuilder("moons\t").Append(moons).Append('\n');
            b.Append("steps\t1\n");      // (missing in a save from before the steps: FromBeforeSteps)
            b.Append("wrapped\t").Append(wrapped).Append('\n');
            b.Append("idea\t").Append(idea).Append('\n');
            foreach (Trick t in tricks) b.Append(t.Key).Append('\t').Append(t.Seen).Append('\n');
            SpiderNeedy.Save(b);
            LineCraft.Save(b);       // his safety line practice (JumpingSpiderLineCraft.cs)
            return b.ToString();
        }

        internal static void FromBlob(string blob)
        {
            Reset();
            bool steps = false;
            foreach (string row in (blob ?? "").Split('\n'))
            {
                string[] f = row.Split('\t');
                int n;
                if (f.Length != 2 || !int.TryParse(f[1], out n)) continue;
                switch (f[0])
                {
                    case "moons": moons = n; break;
                    case "steps": steps = true; break;
                    case "wrapped": wrapped = n; break;
                    case "idea": idea = n; break;
                    default:
                        if (!SpiderNeedy.Load(f[0], n) && !LineCraft.Load(f[0], n))
                            foreach (Trick t in tricks) if (t.Key == f[0]) t.Seen = n;
                        break;
                }
            }
            if (!steps) FromBeforeSteps();
        }

        // a save from before the steps (first aid was one lesson: seen twice, or 5 moons): one that knew it keeps all of it
        private static void FromBeforeSteps()
        {
            if (Aid.Seen >= 2 || moons >= 5) Plain.Seen = Wrap.Seen = Aid.Seen = Tourniquet.Seen = 1;
            else if (Aid.Seen > 0) { Plain.Seen = 1; Aid.Seen = 0; }
        }

        internal static void Reset()
        {
            moons = wrapped = idea = 0;
            lastStrap.Clear();
            foreach (Trick t in tricks) t.Seen = 0;
            carried.Clear(); dressedAt.Clear();
            SpiderNeedy.Clear();
            LineCraft.Clear();
        }

        // host: one more moon with the crew (JumpingSpiderHammock.CountMoons)
        internal static void Moon()
        {
            if (!HasPupil) return;
            Change(() => moons++, "a moon with the crew");
        }

        // 'times' = what this one sighting counts for (Rate of the crewmate it was about)
        internal static void Saw(Trick t, int times = 1)
        {
            if (Knows(t) || !HasPupil) return;
            Change(() => t.Seen = Math.Min(t.Watches, t.Seen + times), "watched " + t.Key + (times > 1 ? " from their head (x" + times + ")" : ""));
        }

        // apply it, and tell the crew once if something is newly learnt
        private static void Change(Action apply, string why)
        {
            int before = Known();
            apply();
            var b = new StringBuilder("[HTD-SCHOOL] ").Append(why).Append(": moons ").Append(moons).Append(", wrapped ").Append(wrapped).Append(", idea ").Append(idea);
            foreach (Trick t in tricks) b.Append(", ").Append(t.Key).Append(' ').Append(t.Seen).Append('/').Append(t.Watches).Append(Knows(t) ? " (knows)" : "");
            Plugin.Dbg(b.ToString());
            if (Known() > before) Tell();
        }

        private static int Known()
        {
            int n = 0;
            foreach (Trick t in tricks) if ((!t.Medic || SpiderMedic.Enabled) && Knows(t)) n++;
            return n;
        }

        // ---- watching (host) ----
        private sealed class Watched { internal float Seconds; internal bool Counted; }
        private static readonly Dictionary<int, Watched> carried = new Dictionary<int, Watched>();   // by the carried player's slot, while carried
        private static readonly Dictionary<int, float> dressedAt = new Dictionary<int, float>();     // by the patient's slot
        private static readonly Dictionary<int, float> lastStrap = new Dictionary<int, float>();     // by slot and limb: seconds left at the last look
        private static float nextLook;
        private const float LookEvery = 0.5f;

        // every game, once a frame
        internal static void Tick()
        {
            if (!Net.IsHost || Time.time < nextLook) return;
            nextLook = Time.time + LookEvery;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null || !HasPupil || !SpiderMedic.Enabled) { carried.Clear(); lastStrap.Clear(); return; }
            WatchLostLimbs(s);
            WatchTourniquets(s);
            if (Knows(Carry)) { carried.Clear(); return; }
            for (int slot = 0; slot < s.allPlayerScripts.Length; slot++)
            {
                int by = InjuryOverhaulCompat.CarrierOf(slot);
                if (by < 0 || by >= s.allPlayerScripts.Length) { carried.Remove(slot); continue; }
                Watched w;
                if (!carried.TryGetValue(slot, out w)) carried[slot] = w = new Watched();
                if (w.Counted || !Watches(s.allPlayerScripts[by])) continue;
                w.Seconds += LookEvery;
                if (w.Seconds >= CarrySeen) { w.Counted = true; Saw(Carry, Rate(s.allPlayerScripts[by])); }
            }
        }

        // host: a crewmate near by with a lost limb that bleeds, while the idea can still come (his own patient: JumpingSpiderMedic.cs)
        private static void WatchLostLimbs(StartOfRound s)
        {
            if (idea > 0 || wrapped < TreatsToWrap || !Knows(Aid) || Knows(Tourniquet)) return;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                for (int part = 2; part < SpiderMedic.Parts; part++)
                    if (MedicWebs.OpenStump(p, part)) { if (Watches(p)) SawLostLimb(); break; }
            }
        }

        // host: a tourniquet going on someone (Injury Overhaul 1.8.0; MedicStraps.cs). Once it has the idea, one seen is enough.
        private static void WatchTourniquets(StartOfRound s)
        {
            if (idea == 0 || !MedicStraps.Ready || Knows(Tourniquet)) { lastStrap.Clear(); return; }
            for (int slot = 0; slot < s.allPlayerScripts.Length; slot++)
            {
                PlayerControllerB p = s.allPlayerScripts[slot];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                for (int part = 2; part < SpiderMedic.Parts; part++)
                {
                    int key = slot * 10 + part;
                    float left = MedicStraps.Left(p, part), before;
                    bool looked = lastStrap.TryGetValue(key, out before);
                    lastStrap[key] = left;
                    if (!looked || before != 0f || left <= 0f) continue;
                    if (Watches(p)) Saw(Tourniquet);
                    else Plugin.Dbg("[HTD-SCHOOL] a tourniquet on player " + slot + " that he did not see.");
                }
            }
        }

        // host: is it watching this player right now? If so it studies them, head tilted.
        internal static bool Watches(PlayerControllerB p)
        {
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) return false;
            JumpingSpiderAI roamer = SpiderPet.Roamer;
            Vector3 eye;
            if (roamer != null)
            {
                if (!roamer.CanWatch) return false;
                eye = roamer.transform.position;
            }
            else
            {
                // aboard: it looks on from wherever it sits in the ship (or on someone's head)
                if (!Stowaway.Taken || Stowaway.Hidden || Stowaway.Prop == null) return false;
                eye = Stowaway.Prop.transform.position;
            }
            eye += Vector3.up * 0.3f;
            Vector3 at = p.transform.position + Vector3.up * 1.2f;
            float d = Vector3.Distance(eye, at);
            if (Rate(p) == 1)     // on their head it sees what they do, whatever a distance or line check would say (not at rate 1)
            {
                if (d > WatchRange) return false;
                if (d > 1.5f && Physics.Linecast(eye, at, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            }
            if (roamer != null) roamer.StudyTheCrew();
            return true;
        }

        // ---- a dig-out by the crew (JumpingSpiderDig.cs) ----
        internal static void SawDig(PlayerControllerB digger)
        {
            if (Watches(digger)) Saw(Dig, Rate(digger));
            else Plugin.Dbg("[HTD-SCHOOL] a dig-out that he did not see.");
        }

        // ---- a bandage that worked (Injury Overhaul applies it on the patient's own game; IOCompat.cs) ----
        internal static void Dressed(int medicSlot)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                if (Net.IsHost) { SawDressing((int)GameNetworkManager.Instance.localPlayerController.playerClientId, medicSlot); return; }
                using (var w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(medicSlot);
                    nm.CustomMessagingManager.SendNamedMessage(DressedName, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SCHOOL] could not pass on a bandage: " + e.Message); }
        }

        internal static void OnDressed(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                int medic; reader.ReadValueSafe(out medic);
                int patient = Net.SlotOf(sender);
                if (patient >= 0) SawDressing(patient, medic);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SCHOOL] bandage message failed: " + e.Message); }
        }

        private static void SawDressing(int patient, int medic)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || medic < 0 || medic >= s.allPlayerScripts.Length || !HasPupil || !SpiderMedic.Enabled || Knows(Aid)) return;
            bool patch = Knows(Plain);
            if (patch && !Knows(Wrap)) return;                 // a patch he knows: the next step is the ogre's wrap
            Trick lesson = patch ? Aid : Plain;
            float last;
            if (dressedAt.TryGetValue(patient, out last) && Time.time - last < 3f) return;
            if (!Watches(s.allPlayerScripts[medic])) { Plugin.Dbg("[HTD-SCHOOL] a bandage by player " + medic + " that he did not see."); return; }
            dressedAt[patient] = Time.time;
            Saw(lesson);
        }

        // ---- the tip ----
        private static void Tell()
        {
            string name = SpiderPet.Name;
            Show(name);
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (var w = new FastBufferWriter(128, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(name);
                    nm.CustomMessagingManager.SendNamedMessageToAll(TipName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SCHOOL] tip not sent: " + e.Message); }
        }

        internal static void OnTip(ulong sender, FastBufferReader reader)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
                string name; reader.ReadValueSafe(out name);
                Show(SpiderPet.Clean(name));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SCHOOL] tip message failed: " + e.Message); }
        }

        private static void Show(string name)
        {
            string text = name + " Learnt something new";
            Plugin.Dbg("[HTD-SCHOOL] tip: " + text);
            try { if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Hung to Dry", text); }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SCHOOL] tip not shown: " + e.Message); }
        }

        // ---- the BOB page (BobLearnt.cs, host). null = nothing to learn here (no Injury Overhaul, or the first aid is off) ----
        internal static List<string> PageLines()
        {
            if (!SpiderMedic.Enabled) return null;
            var lines = new List<string>();
            if (SpiderPet.Named)
            {
                int step = AidStep;
                if (step >= 3) lines.Add(Aid.Page);
                else if (step == 2) lines.Add(Wrap.Page);
                else if (step == 1) lines.Add(Plain.Page);
                if (step == 4) lines.Add(Tourniquet.Page);
                if (Knows(Carry)) lines.Add(Carry.Page);
            }
            return lines;
        }
    }

    public partial class JumpingSpiderAI
    {
        private float schoolUntil;

        // host: free to look on: nothing has him, or he is only standing guard by someone
        internal bool CanWatch
        {
            get
            {
                return !isEnemyDead && !stowed && !Guarding && !Hoisting && (mood == Mood.Calm || mood == Mood.Latch || mood == Mood.Perch || (mood == Mood.Guard && medicStage == MedicGuarding));
            }
        }

        // the head tilt, while he can hold still for it (JumpingSpiderFetch.cs StudyTick)
        internal void StudyTheCrew() { schoolUntil = Time.time + 2.5f; }
    }
}
