// Bob the medic (the named jumping spider only, and only with MadHacker_999's Injury Overhaul installed; without it none of this runs).
// A player's own game knows their wounds, so it tells the host twice a second while they bleed or crawl (HungToDry.MedicReport).
// With nobody else near them, the host's Bob walks over (through a facility door if he must), looks them over, then covers each
// bleeding part with web: a gauze pad, a bandage over it, and a tourniquet on a limb that still bleeds. Each cover is told to every
// game (HungToDry.MedicCover) and gives out after a while (MedicWebs.cs slows the bleeding, MedicVisuals.cs draws it).
// A player who can only crawl is then dragged, slowly, to the main entrance, out of the door and on to the ship; outdoors Bob calls
// wild jumping spiders over to pull too. Someone bleeding inside (Injury Overhaul 1.3.0) too badly to heal by themselves is not
// pulled: he escorts them to the ship, a few steps ahead at their pace, and they walk on their own feet. The dragged player's own game moves them (HungToDry.Medic says who has hold of whom, and
// HungToDry.MedicCross takes them through the door). Jump refuses the carry (HungToDry.MedicNo) and Bob keeps away for a while.
// Where he can take them no further he stays and guards, hissing at anything that comes close, until a crewmate arrives.
// The host decides everything. Log tag: [HTD-MEDIC].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderMedic
    {
        internal const string StateName = "HungToDry.Medic", CoverName = "HungToDry.MedicCover", CrossName = "HungToDry.MedicCross",
            ReportName = "HungToDry.MedicReport", NoName = "HungToDry.MedicNo";
        internal static float HoldQuiet = 2f;              // s: the dragged player's game stops pulling when it has heard nothing of the carry for this long (the host says it again every second)
        internal static float PullAhead = 0.6f, PullDrop = 1.2f, PullWater = 0.4f;   // m: no pull when, this far on, the ground is more than PullDrop lower or has more than PullWater of water on it
        internal static float PullLevel = 1.5f;            // m: the dragged player is only pulled while the spider is within this of their own height (each game)
        private const float BleedMax = 1000f;              // a reported bleed above this (infinity too) is cut to it
        internal const int Parts = 6;                      // Injury Overhaul's parts: head, torso, left arm, right arm, left leg, right leg

        internal static ConfigEntry<bool> On, Helpers, DoorOut;
        internal static ConfigEntry<float> NobodyNear, Observe, ObserveFavourite, Weave, GauzeLeft, BandageLeft, GauzeSeconds, BandageSeconds,
            TourniquetSeconds, CarryInside, CarryOutside, CarryMax, HelperRange, HelperBoost, KeepAway, Cooldown;

        internal static void Bind(ConfigFile c)
        {
            const string s = "Jumping";
            On = c.Bind(s, "PetMedic", true, "With the Injury Overhaul mod installed, the named jumping spider looks after hurt crew members. Needs the Injury Overhaul mod: without it this does nothing. Host's setting.");
            DoorOut = c.Bind(s, "PetMedicCarriesOutside", true, "The named jumping spider takes a crawling crew member through the main entrance and on to the ship. Off: it stops at the inside of the main entrance and guards them there. Host's setting.");
            Helpers = c.Bind(s, "PetMedicCallsWildJumpers", true, "Outdoors, the named jumping spider calls wild jumping spiders over to help it drag a crawling crew member; each one makes the carry faster. Host's setting.");
            NobodyNear = c.Bind(s, "PetMedicNobodyNear", 15f, "Metres. The named jumping spider only tends a hurt crew member when no other living crew member is this near them. Host's setting.");
            Observe = c.Bind(s, "PetMedicLookSeconds", 5f, "Seconds the named jumping spider looks a hurt crew member over before it does anything. Host's setting.");
            ObserveFavourite = c.Bind(s, "PetMedicLookSecondsFavourite", 1f, "The same, for its favourite crew member. Host's setting.");
            Weave = c.Bind(s, "PetMedicWeaveSeconds", 3f, "Seconds it takes to weave one gauze pad, bandage or tourniquet. Host's setting.");
            GauzeLeft = c.Bind(s, "PetMedicGauzeBleed", 0.6f, "How much of a wound's bleeding is left under a web gauze pad (0.6 = 60%). Host's setting.");
            BandageLeft = c.Bind(s, "PetMedicBandageBleed", 0.5f, "How much of the bleeding left under the gauze still gets through the web bandage over it (0.5 with gauze 0.6 = 30% in all). Host's setting.");
            GauzeSeconds = c.Bind(s, "PetMedicGauzeSeconds", 180f, "Seconds a web gauze pad holds before it gives out. Host's setting.");
            BandageSeconds = c.Bind(s, "PetMedicBandageSeconds", 180f, "Seconds a web bandage holds before it gives out. Host's setting.");
            TourniquetSeconds = c.Bind(s, "PetMedicTourniquetSeconds", 120f, "Seconds a web tourniquet (arms and legs only; it stops the bleeding below it) holds before it gives out. With Injury Overhaul 1.8.0 or later his tourniquet is that mod's own and its TourniquetMinutes applies instead. Host's setting.");
            CarryInside = c.Bind(s, "PetMedicCarrySpeedInside", 1.2f, "Metres a second the named jumping spider drags a crawling crew member inside the facility. Host's setting.");
            CarryOutside = c.Bind(s, "PetMedicCarrySpeedOutside", 2.5f, "The same, outdoors on the way to the ship. Host's setting.");
            HelperRange = c.Bind(s, "PetMedicHelperRange", 40f, "Metres. Wild jumping spiders this near hear the call for help. Host's setting.");
            HelperBoost = c.Bind(s, "PetMedicHelperSpeed", 0.5f, "Metres a second each wild jumping spider that has hold adds to the carry. Host's setting.");
            CarryMax = c.Bind(s, "PetMedicCarrySpeedMax", 4f, "Metres a second: the fastest the carry gets with helpers. Host's setting.");
            KeepAway = c.Bind(s, "PetMedicKeepAwaySeconds", 0f, "Seconds before the named jumping spider offers the carry again to a crew member who refused it (jump key). 0 = not until they are back on their feet (and, if bleeding inside, healed enough not to need carrying). Until then it stays on guard beside them and still covers their wounds. Host's setting.");
            Cooldown = c.Bind(s, "PetMedicRestSeconds", 60f, "Seconds before the named jumping spider tends the same crew member again after it has finished with them. Host's setting.");
        }

        internal static bool Enabled { get { return On != null && On.Value && MedicWebs.Ready; } }

        // host: what each player's own game last said about them
        internal const int InsideStays = 2;                // bleeding inside from this stage up does not close by itself
        internal sealed class Report
        {
            internal bool Crawling, Weak; internal byte Inside; internal readonly float[] Bleed = new float[Parts]; internal float At = -99f;
            internal bool NeedsCarry { get { return Crawling || Inside >= InsideStays; } }
        }
        private static readonly Dictionary<int, Report> seen = new Dictionary<int, Report>();
        // host: who is left alone until when
        private static readonly Dictionary<int, float> restUntil = new Dictionary<int, float>();
        // host: when each player slot said no to the carry. He guards and keeps up the first aid, and offers the carry again once that
        // player no longer needs carrying, has died or left, or the round is over; or, with PetMedicKeepAwaySeconds above 0, after
        // that many seconds. Kept per player and not per tending: tending can end and start again while their no still stands.
        private static readonly Dictionary<int, float> refused = new Dictionary<int, float>();
        internal static bool SaidNo(PlayerControllerB p)
        {
            float at;
            CheckLobby();
            if (p == null || !refused.TryGetValue((int)p.playerClientId, out at)) return false;
            return KeepAway.Value <= 0f || Time.time - at < KeepAway.Value;
        }
        internal static void Refuse(PlayerControllerB p) { if (p != null) refused[(int)p.playerClientId] = Time.time; }
        // every game: when each cover on each part gives out (player slot, part, kind)
        private static readonly Dictionary<int, float> coverUntil = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> coverLeft = new Dictionary<int, float>();     // and how much bleeding it leaves
        // every game: who is being dragged, by which spider and how fast (player slot)
        private sealed class Hold { internal JumpingSpiderAI By; internal float Pace, At; }
        private static readonly Dictionary<int, Hold> held = new Dictionary<int, Hold>();

        private static readonly float[] mine = new float[Parts];
        private static bool meCrawling; private static int meInside; private static float nextCarryTip;
        private static float nextReport; private static bool reported; private static int tickFrame = -1;

        private static readonly Dictionary<int, int> stumpTries = new Dictionary<int, int>();   // host: stump wraps woven on that player's part so far
        internal const int StumpMaxTries = 3;
        internal static float StumpLook = 1f;                   // s: he looks someone with an open stump over only this long
        internal static float StumpWeaves = 2f;                 // a stump wrap takes this many times PetMedicWeaveSeconds
        internal static float FastBleed = 0.8f;                 // bleeding this fast in all (a stump is 0.85) calls him out of his door ambush
        internal static int Key(int slot, int part, byte kind) { return slot * 100 + part * 10 + kind; }
        // every game: that player's covers are over (they died or left, or the round ended), and so are the web pieces drawn for them.
        // Each game keeps its own list, and a cover left counting on the host would make Bob skip that part after a revive.
        internal static void Forget(int slot, string why)
        {
            int n = 0;
            for (int part = 0; part < Parts; part++)
                for (byte kind = MedicWebs.Gauze; kind <= MedicWebs.Tourniquet; kind++)
                {
                    int key = Key(slot, part, kind);
                    if (coverUntil.Remove(key)) n++;
                    coverLeft.Remove(key); MedicVisuals.Drop(key);
                }
            ForgetStumps(slot);
            held.Remove(slot); restUntil.Remove(slot); seen.Remove(slot); refused.Remove(slot); MedicStraps.Forget(slot); MedicShipAid.Forget(slot);      // and nothing else of theirs waits for whoever has that slot next
            if (n > 0) Plugin.Dbg("[HTD-MEDIC] " + (Net.IsHost ? "host" : "this game") + " forgets " + n + " cover(s) of player slot " + slot + " (" + why + ").");
        }

        // A new lobby (the host quit to the menu in mid-round, say): nothing kept by player slot may reach it. A no left behind would
        // stop the carry for whoever has that slot next. Checked wherever the tables are first used in a game.
        private static StartOfRound lobby;
        private static void CheckLobby()
        {
            StartOfRound now = StartOfRound.Instance;
            if (now == null || ReferenceEquals(now, lobby)) return;
            bool first = ReferenceEquals(lobby, null);
            lobby = now;
            int n = seen.Count + restUntil.Count + refused.Count + coverUntil.Count + held.Count;
            seen.Clear(); restUntil.Clear(); refused.Clear(); coverUntil.Clear(); coverLeft.Clear(); held.Clear(); stumpTries.Clear(); reported = false;
            MedicVisuals.DropAll(); MedicWebs.Reset(); MedicStraps.Clear(); MedicShipAid.Clear();
            if (!first) Plugin.Dbg("[HTD-MEDIC] new lobby: " + n + " thing(s) kept from the last one forgotten.");
        }

        internal static void ForgetAll(string why)
        {
            if (StartOfRound.Instance == null) return;
            for (int slot = 0; slot < StartOfRound.Instance.allPlayerScripts.Length; slot++) Forget(slot, why);
        }

        // his first aid was taken off: the stump wraps are counted afresh
        internal static void ForgetStumps(int slot)
        {
            for (int part = 0; part < Parts; part++) { stumpTries.Remove(Key(slot, part, MedicWebs.Stump)); stumpTries.Remove(Key(slot, part, MedicWebs.Dress)); }
        }

        internal static void Uncover(int slot, int part, byte kind)
        {
            int key = Key(slot, part, kind);
            coverUntil.Remove(key); coverLeft.Remove(key);
        }

        private static void TakeWebCovers(int slot, int part)
        {
            for (byte kind = MedicWebs.Gauze; kind <= MedicWebs.Tourniquet; kind++) { Uncover(slot, part, kind); MedicVisuals.Drop(Key(slot, part, kind)); }
        }

        internal static bool Covered(int slot, int part, byte kind)
        {
            float t;
            return coverUntil.TryGetValue(Key(slot, part, kind), out t) && t > Time.time;
        }

        // host: a fresh report on that player, or null
        internal static Report Fresh(PlayerControllerB p)
        {
            Report r;
            return p != null && seen.TryGetValue((int)p.playerClientId, out r) && Time.time - r.At < 2.5f ? r : null;
        }

        internal static bool Resting(PlayerControllerB p)
        {
            float t;
            return restUntil.TryGetValue((int)p.playerClientId, out t) && t > Time.time;
        }

        internal static void Rest(PlayerControllerB p, float seconds) { if (p != null) restUntil[(int)p.playerClientId] = Time.time + seconds; }

        // host: the next thing to weave on them (worst bleeding part first): gauze, then the bandage over it, then a tourniquet on a limb
        internal static bool Next(PlayerControllerB p, Report r, out int part, out byte kind)
        {
            part = -1; kind = 0;
            if (MedicShipAid.Blocked(p)) return false;                        // a crewmate is seeing to them (MedicShipAid.cs)
            int step = SpiderSchool.AidStep;                                  // how far he has learnt (JumpingSpiderSchool.cs)
            if (step == 0) return false;
            int slot = (int)p.playerClientId; float worst = 0f;
            // a lost limb's stump first, the worse one of two first, and in one go: it is the fastest bleed there is and never clots
            // (MedicWebs.Stump). After StumpMaxTries wraps that did not take, that stump is treated like any other wound.
            for (int i = 2; i < Parts && step >= 3; i++)
            {
                int tries;
                if (!MedicWebs.OpenStump(p, i) || (stumpTries.TryGetValue(Key(slot, i, MedicWebs.Stump), out tries) && tries >= StumpMaxTries)) continue;
                if (part >= 0 && r.Bleed[i] <= worst) continue;
                worst = r.Bleed[i]; part = i; kind = MedicWebs.Stump;
            }
            if (part >= 0) return true;
            // then a limb under a real tourniquet (his or a player's): the bandage that saves it, before anything else
            if (MedicStraps.Ready && step >= 3)
                for (int i = 2; i < Parts; i++)
                {
                    int tries;      // (a patient on an older Hung to Dry never takes it: after StumpMaxTries he stops repeating it)
                    if (MedicStraps.Left(p, i) <= 0f || (stumpTries.TryGetValue(Key(slot, i, MedicWebs.Dress), out tries) && tries >= StumpMaxTries)) continue;
                    part = i; kind = MedicWebs.Dress; return true;
                }
            for (int i = 0; i < Parts; i++)
            {
                if (r.Bleed[i] <= 0.001f || r.Bleed[i] <= worst) continue;
                byte k;
                // step 1 is the patch alone, step 2 the wrap alone, then both, then the tourniquet too
                if (step != 2 && !Covered(slot, i, MedicWebs.Gauze)) k = MedicWebs.Gauze;
                else if (step >= 2 && !Covered(slot, i, MedicWebs.Bandage)) k = MedicWebs.Bandage;
                else if (step >= 4 && i >= 2 && !Covered(slot, i, MedicWebs.Tourniquet) && MedicStraps.Left(p, i) == 0f) k = MedicWebs.Tourniquet;
                else continue;
                worst = r.Bleed[i]; part = i; kind = k;
            }
            return part >= 0;
        }

        // every game, once a frame, with or without a jumping spider alive (MedicWebs.Driver, and Tick below): what his covers need
        // after he is gone. The web pieces and HUD marks come off when their cover does, a new lobby forgets the last one's, and a
        // wound opened under a cover that is still on comes under it. Null when there is no local player yet.
        private static int upkeepFrame = -1; private static float nextRecover; private static PlayerControllerB upkeepMe;
        internal static PlayerControllerB Upkeep()
        {
            if (upkeepFrame == Time.frameCount) return upkeepMe;
            upkeepFrame = Time.frameCount; upkeepMe = null;
            if (!MedicWebs.Ready) return null;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || StartOfRound.Instance == null) return null;
            CheckLobby();
            MedicVisuals.Tick();
            MedicStraps.Upkeep();
            MedicShipAid.Upkeep(me);
            MedicHud.Tick(me);
            if (Time.time >= nextRecover) { nextRecover = Time.time + 0.5f; Recover(me); }
            return upkeepMe = me;
        }

        // every game, once a frame while a jumping spider is about (JumpingSpiderLatch.cs): the reports he works from, and the carry
        internal static void Tick()
        {
            if (tickFrame == Time.frameCount) return;
            tickFrame = Time.frameCount;
            PlayerControllerB me = Upkeep();
            if (me == null) return;
            if (Time.time >= nextReport)
            {
                nextReport = Time.time + 0.5f;
                bool crawling = false, hurt = false, alive = me.isPlayerControlled && !me.isPlayerDead;
                Recover(me);                                    // (again, right before the reading: the two timers are not in step)
                // a reading that failed says nothing: sent as "not crawling" it would end the tending and clear this player's no
                if (!alive) meInside = 0;
                if (!alive || MedicWebs.Status(me, mine, out crawling))
                {
                    meCrawling = crawling;
                    if (alive)
                    {
                        int inside = MedicWebs.Inside(me);
                        if (inside >= 0) meInside = inside;
                        hurt = crawling || meInside >= InsideStays;
                        for (int i = 0; i < Parts; i++) if (mine[i] > 0.001f) hurt = true;
                        if (MedicShipAid.Wears((int)me.playerClientId) && MedicWebs.Weak(me)) hurt = true;    // (weak under it, bleeding or not: the host must know)
                        if (hurt) SendReport(me, crawling, (byte)meInside);
                    }
                    if (!hurt && reported) { for (int i = 0; i < Parts; i++) mine[i] = 0f; SendReport(me, false, 0); }
                    reported = hurt;
                }
            }
            if (Net.IsHost) foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null) a.MedicWatch();
            Hold h;
            int slot = (int)me.playerClientId;
            if (!held.TryGetValue(slot, out h)) return;
            if (h.By == null || h.By.isEnemyDead || me.isPlayerDead || !me.isPlayerControlled) { held.Remove(slot); return; }
            try
            {
                var jump = IngamePlayerSettings.Instance.playerInput.actions.FindAction("Jump");
                if (jump != null && jump.WasPressedThisFrame() && !me.isTypingChat && !me.inTerminalMenu && !me.quickMenuManager.isMenuOpen) { SendNo(me); return; }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            if (!meCrawling)      // on their feet: nothing pulls them, they are told to follow (JumpingSpiderMedic MedicLead)
            {
                if (Time.time >= nextCarryTip && HUDManager.Instance != null)
                {
                    nextCarryTip = Time.time + 60f;
                    HUDManager.Instance.DisplayTip(SpiderPet.Name, "Follow me " + (me.isInsideFactory ? "out through the main entrance " : "") + "to the ship and rest there to stop the bleeding. Jump or walk away to say no.");
                }
                return;
            }
            if (h.Pace <= 0f || Time.time - h.At > HoldQuiet) return;      // not held, or the host has gone quiet about it (recall, a fight, he is gone)
            if (meCrawling && SpiderRide.Ready) return;                    // on his head or towed (JumpingSpiderRide.cs): nothing to pull
            Vector3 grip = h.By.transform.position + h.By.transform.forward * 0.9f + Vector3.up * 0.5f, chest = me.transform.position + Vector3.up * 0.5f;
            Vector3 to = grip - chest; to.y = 0f;
            float d = to.magnitude;
            if (d < 0.5f || d > 8f) return;                    // in his fangs already, or he has lost them
            // never pulled toward him when he is on another level or behind something: that drags them under floors and into corners
            if (Mathf.Abs(grip.y - chest.y) > PullLevel || Physics.Linecast(chest, grip, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return;
            if (!SafeAhead(me.transform.position, to / d, me.isInsideFactory)) return;
            if (me.thisController != null && me.thisController.enabled) me.thisController.Move(to / d * Mathf.Min(h.Pace * 1.6f, d * 4f) * Time.deltaTime);
        }

        // is there ground to be pulled onto a little further on, not a drop and not deep water (flood or a pond)?
        private static bool SafeAhead(Vector3 from, Vector3 dir, bool inside)
        {
            RaycastHit hit;
            if (!Physics.Raycast(from + dir * PullAhead + Vector3.up * 0.5f, Vector3.down, out hit, 0.5f + PullDrop, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            float flood = inside ? float.NaN : StowWeather.WaterY();      // the flood is outdoors only; the facility lies far below its level
            bool flooded = !float.IsNaN(flood) && flood - hit.point.y > PullWater;
            return !flooded && !WildWater.Wet(hit.point, PullWater);
        }

        // the local player's own game: a wound opened since under a cover that is still on is under it too
        private static void Recover(PlayerControllerB me)
        {
            int slot = (int)me.playerClientId;
            for (int part = 0; part < Parts; part++)
                for (byte kind = MedicWebs.Gauze; kind <= MedicWebs.Tourniquet; kind++)
                {
                    float until, left;
                    if (coverUntil.TryGetValue(Key(slot, part, kind), out until) && until > Time.time + 0.1f && coverLeft.TryGetValue(Key(slot, part, kind), out left))
                        MedicWebs.Apply(me, part, kind, until - Time.time, left);
                }
        }

        private static Unity.Netcode.NetworkManager Nm { get { return Unity.Netcode.NetworkManager.Singleton; } }

        private static void SendReport(PlayerControllerB me, bool crawling, byte inside)
        {
            bool weak = MedicWebs.Weak(me);
            if (Net.IsHost) { Mark((int)me.playerClientId, crawling, inside, mine, weak); return; }
            try
            {
                if (Nm == null || !Nm.IsClient) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(crawling); w.WriteValueSafe(inside);
                    for (int i = 0; i < Parts; i++) w.WriteValueSafe(mine[i]);
                    w.WriteValueSafe(weak);
                    Nm.CustomMessagingManager.SendNamedMessage(ReportName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not report wounds: " + e.Message); }
        }

        // host: a joiner's own reading of its player. Only the sender's own player counts.
        internal static void OnReport(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                bool crawling; reader.ReadValueSafe(out crawling);
                byte inside; reader.ReadValueSafe(out inside);
                float[] b = new float[Parts];
                for (int i = 0; i < Parts; i++) { reader.ReadValueSafe(out b[i]); if (float.IsNaN(b[i]) || b[i] < 0f) b[i] = 0f; else if (b[i] > BleedMax) b[i] = BleedMax; }      // never trust a number off the wire
                bool weak = false;
                if (reader.Position < reader.Length) reader.ReadValueSafe(out weak);
                int slot = Net.SlotOf(sender);
                if (slot >= 0) Mark(slot, crawling, inside, b, weak);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] report message failed: " + e.Message); }
        }

        private static void Mark(int slot, bool crawling, byte inside, float[] bleed, bool weak)
        {
            Report r;
            CheckLobby();
            if (!seen.TryGetValue(slot, out r)) seen[slot] = r = new Report();
            if (crawling != r.Crawling || inside != r.Inside || Time.time - r.At > 2.5f) Plugin.Dbg("[HTD-MEDIC] player " + slot + " reports: crawling " + crawling + ", inside " + inside + ", bleeding " + string.Join(" ", Array.ConvertAll(bleed, x => x.ToString("0.00"))));
            r.Crawling = crawling; r.Inside = inside; r.Weak = weak; r.At = Time.time;
            if (!r.NeedsCarry && refused.Remove(slot)) Plugin.Dbg("[HTD-MEDIC] player " + slot + " no longer needs carrying: their no to it is forgotten.");
            Array.Copy(bleed, r.Bleed, Parts);
        }

        private const float NoQuiet = 2f;          // s after their no in which their own game takes no hold
        private static float saidNoUntil;
        private static void SendNo(PlayerControllerB me)
        {
            held.Remove((int)me.playerClientId);
            saidNoUntil = Time.time + NoQuiet;
            if (Net.IsHost) { Refused(me); return; }
            try
            {
                if (Nm == null || !Nm.IsClient) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(4, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(true);
                    Nm.CustomMessagingManager.SendNamedMessage(NoName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not refuse the carry: " + e.Message); }
        }

        internal static void OnNo(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { if (Net.IsHost) Refused(Net.Player(Net.SlotOf(sender))); }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] refusal message failed: " + e.Message); }
        }

        private static void Refused(PlayerControllerB p)
        {
            if (p == null) return;
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                if (a != null && a.MedicRefusedBy(p)) return;
        }

        internal static float PlainLeft = 0.8f, PlainSeconds = 90f, WrapLeft = 0.5f;     // the first two steps (bleeding left)

        // host: a cover goes on, in every game
        internal static void Cover(PlayerControllerB p, int part, byte kind)
        {
            if (kind == MedicWebs.Tourniquet) stumpTries.Remove(Key((int)p.playerClientId, part, MedicWebs.Dress));    // a new tourniquet: its bandage counts afresh
            if (kind == MedicWebs.Stump || kind == MedicWebs.Dress) { int key = Key((int)p.playerClientId, part, kind), tries; stumpTries.TryGetValue(key, out tries); stumpTries[key] = tries + 1; }
            float seconds, left;
            if (kind == MedicWebs.Gauze) { seconds = GauzeSeconds.Value; left = GauzeLeft.Value; }
            else if (kind == MedicWebs.Bandage) { seconds = BandageSeconds.Value; left = BandageLeft.Value; }
            else { seconds = TourniquetSeconds.Value; left = 0f; }
            int step = SpiderSchool.AidStep;                  // the early web pieces work less well
            if (step == 1 && kind == MedicWebs.Gauze) { left = PlainLeft; seconds = PlainSeconds; }
            if (step == 2 && kind == MedicWebs.Bandage) left = WrapLeft;
            left = Mathf.Clamp01(left); seconds = Mathf.Max(1f, seconds);
            if (kind == MedicWebs.Tourniquet && MedicStraps.Ready) seconds = MedicStraps.Seconds;
            MedicShipAid.Treating((int)p.playerClientId);
            Covering((int)p.playerClientId, part, kind, seconds, left);
            try
            {
                if (Nm == null || !Nm.IsServer || Nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(24, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe((int)p.playerClientId); w.WriteValueSafe((byte)part); w.WriteValueSafe(kind); w.WriteValueSafe(seconds); w.WriteValueSafe(left);
                    Nm.CustomMessagingManager.SendNamedMessageToAll(CoverName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not send the cover: " + e.Message); }
        }

        internal static void OnCover(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                int slot; byte part, kind; float seconds, left;
                reader.ReadValueSafe(out slot); reader.ReadValueSafe(out part); reader.ReadValueSafe(out kind); reader.ReadValueSafe(out seconds); reader.ReadValueSafe(out left);
                if (part >= Parts || kind > MedicWebs.Dress || (kind == MedicWebs.Dress && (part < 2 || !MedicStraps.Ready))) return;
                Covering(slot, part, kind, Mathf.Clamp(seconds, 1f, 3600f), Mathf.Clamp01(left));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] cover message failed: " + e.Message); }
        }

        private static void Covering(int slot, int part, byte kind, float seconds, float left)
        {
            PlayerControllerB p = Net.Player(slot);
            if (p == null) return;
            if (kind == MedicWebs.Stump)
            {
                // the stump is wrapped for good, by the patient's own game (it owns their wounds and tells everyone). Web covers and
                // pieces on that limb are over: there is no limb for them to sit on.
                MedicShipAid.Stumped(slot);
                int wrapped = p == GameNetworkManager.Instance.localPlayerController ? MedicWebs.DressStump(p, part) : -1;
                TakeWebCovers(slot, part);
                Plugin.Log.LogInfo("[HTD-MEDIC] stump wrap on " + p.playerUsername + " part " + part + (wrapped < 0 ? " (their own game marks it treated)." : ": " + wrapped + " stump(s) marked treated in Injury Overhaul."));
                return;
            }
            if (kind == MedicWebs.Dress)
            {
                // a real bandage: web covers on that limb are over, one silk bandage stays
                TakeWebCovers(slot, part);
                MedicStraps.Dressed(p, part);
                SpiderManners.Did("medic");
                Plugin.Dbg("[HTD-STRAP] real bandage on " + p.playerUsername + " part " + part + ".");
                return;
            }
            if (kind == MedicWebs.Tourniquet && MedicStraps.Ready && part >= 2)
            {
                // a real one: Injury Overhaul stops the bleeding, so no web cover slows the wounds (coverLeft is what Recover re-applies)
                int key = Key(slot, part, kind);
                coverUntil[key] = Time.time + seconds; coverLeft.Remove(key);
                MedicStraps.Tied(p, part);
                Plugin.Dbg("[HTD-STRAP] tourniquet on " + p.playerUsername + " part " + part + " for " + seconds.ToString("0") + " s.");
                return;
            }
            coverUntil[Key(slot, part, kind)] = Time.time + seconds; coverLeft[Key(slot, part, kind)] = left;
            int n = MedicWebs.Apply(p, part, kind, seconds, left);
            MedicVisuals.Show(p, part, kind, seconds);
            Plugin.Dbg("[HTD-MEDIC] " + CoverWord(kind) + " on " + p.playerUsername + " part " + part + " for " + seconds.ToString("0") + " s (" + n + " wounds here, bleeding left x" + left.ToString("0.00") + ").");
        }

        private static string CoverWord(byte kind)
        {
            if (kind == MedicWebs.Gauze) return "gauze";
            if (kind == MedicWebs.Bandage) return "bandage";
            return "tourniquet";
        }

        // host: tell every game what a spider is doing for whom (stage, the part it looks at or works on, the drag pace)
        internal static void SendState(JumpingSpiderAI a, int slot, byte stage, byte part, float pace)
        {
            Held(a, slot, stage, pace);
            try
            {
                if (Nm == null || !Nm.IsServer || Nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(24, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(a.NetworkObjectId); w.WriteValueSafe(slot); w.WriteValueSafe(stage); w.WriteValueSafe(part); w.WriteValueSafe(pace);
                    Nm.CustomMessagingManager.SendNamedMessageToAll(StateName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not send the medic state: " + e.Message); }
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                ulong id; int slot; byte stage, part; float pace;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out slot); reader.ReadValueSafe(out stage); reader.ReadValueSafe(out part); reader.ReadValueSafe(out pace);
                JumpingSpiderAI a;
                if (!JumpingSpiderAI.All.TryGetValue(id, out a) || a == null) return;
                a.MedicHeard(Net.Player(slot), stage, part);
                Held(a, slot, stage, float.IsNaN(pace) ? 0f : Mathf.Clamp(pace, 0f, 10f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] state message failed: " + e.Message); }
        }

        // every game: the spider that has hold of this player right now, or null
        internal static JumpingSpiderAI HeldBy(int slot)
        {
            Hold h;
            PlayerControllerB me = GameNetworkManager.Instance.localPlayerController;
            if (Time.time < saidNoUntil && me != null && slot == (int)me.playerClientId) return null;
            return held.TryGetValue(slot, out h) && h.Pace > 0f && Time.time - h.At <= HoldQuiet && h.By != null && !h.By.isEnemyDead ? h.By : null;
        }

        private static void Held(JumpingSpiderAI a, int slot, byte stage, float pace)
        {
            int was = -1;
            foreach (KeyValuePair<int, Hold> k in held) if (k.Value.By == a) { was = k.Key; break; }
            if (stage != JumpingSpiderAI.MedicCarry || slot < 0) { if (was >= 0) held.Remove(was); return; }
            if (was >= 0 && was != slot) held.Remove(was);
            Hold h;
            if (!held.TryGetValue(slot, out h)) held[slot] = h = new Hold();
            h.By = a; h.Pace = pace; h.At = Time.time;
        }

        // host: the dragged player goes through that door ('toOutside' = from the inside door to the one on the surface)
        internal static void SendCross(PlayerControllerB p, int entranceId, bool toOutside)
        {
            if (p == GameNetworkManager.Instance.localPlayerController) { Crossing(entranceId, toOutside); return; }
            try
            {
                if (Nm == null || !Nm.IsServer) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(entranceId); w.WriteValueSafe(toOutside);
                    Nm.CustomMessagingManager.SendNamedMessage(CrossName, p.actualClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] could not send the door crossing: " + e.Message); }
        }

        internal static void OnCross(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                int id; bool toOutside;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out toOutside);
                Crossing(id, toOutside);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MEDIC] door message failed: " + e.Message); }
        }

        // the dragged player's own game: through the door, the way the door itself does it
        private static void Crossing(int entranceId, bool toOutside)
        {
            PlayerControllerB me = GameNetworkManager.Instance.localPlayerController;
            if (me == null || me.isPlayerDead || me.isInsideFactory != toOutside) return;      // already on that side
            foreach (EntranceTeleport e in UnityEngine.Object.FindObjectsOfType<EntranceTeleport>())
                if (e != null && e.entranceId == entranceId && e.isEntranceToBuilding != toOutside)
                {
                    e.TeleportPlayer();
                    Plugin.Dbg("[HTD-MEDIC] dragged through " + DoorCrossing.Name(e) + (toOutside ? ", out." : ", in."));
                    return;
                }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal const byte MedicApproach = 1, MedicObserve = 2, MedicTreat = 3, MedicWeave = 4, MedicCarry = 5, MedicGuarding = 6, MedicHelper = 7;
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.MedicReach 2.5'
        internal static float MedicReach = 2f;            // he works on them from this near
        internal static float MedicLost = 3.5f;           // they are this far off: he goes after them again
        internal static float MedicCompany = 6f;          // a crewmate this near the patient: he leaves them to it
        internal static float MedicGiveUp = 90f;          // s: he never got to them
        internal static float MedicFar = 4f;               // m: stuck no nearer than this, with nothing solid between, he works on them from where he stands
        internal static float MedicOver = 3f;              // m: right over or under them by up to this much counts as with them (the same clear line)
        internal static float MedicStall = 4f, MedicStallEnd = 15f;   // s no nearer in the approach: he tries from where he stands; this long: he lets go and starts over
        internal static float MedicStallAgain = 5f;        // s before he looks for them again after that
        internal static float MedicHissRange = 10f, MedicHissEvery = 6f;
        internal static int MedicCarryTries = 3;           // failed carries in one rescue before he only guards
        internal static float MedicLinkStop = 1.5f;        // m: he stops this far before a link the patient cannot be dragged over
        internal static float MedicRetryCarry = 20f;      // s on guard before he tries dragging again
        internal static float MedicNoProgress = 8f, MedicProgress = 0.5f;   // the patient no nearer the goal (by this much) for this long: he cannot get them further
        internal static float MedicStandOff = 8f, MedicHeadroom = 12f, MedicDeck = 3f;   // m: set down this far from the ship when no way goes aboard; clear height needed over the spot; how far under its middle node the ship's floor is sought
        internal static float MedicSetDown = 2.5f, MedicShort = 2f;         // at the ship: put down within this of the spot, which is this far short of where the way goes aboard

        private PlayerControllerB medicFor;               // every game: who he is tending (a helper: who it helps drag)
        private byte medicStage, medicPart, medicKind;    // every game: stage, and the part he looks at or works on (what he weaves: host only)
        private JumpingSpiderAI medicBoss;                // host, a wild helper: the named one it pulls for
        private int medicSeat;                            // host, a wild helper: its place beside the patient
        private float medicAt, medicBusySince, nextMedicLook, nextMedicSend, medicPace, nextMedicHiss, medicCrossedAt = -99f;
        private bool medicCalled, medicHolding, medicOnHead; private Vector3 medicGuardAt, medicDrop; private string medicDropWhy;
        private float medicNear, medicNearRoute, medicStill, medicTickAt; private Vector3 medicNearFor; private bool medicAfar, medicWasAfar, medicApart;
        private float medicBest, medicBestAt, medicDropAt = -99f, nextMedicLog, medicCarryAt, medicLeft, nextMedicRoute;
        internal static float MedicWalkedOff = 10f;        // m: someone he is leading who is this far behind him has walked away: that is a no
        internal static float MedicLeadGap = 3f, MedicLeadFastest = 11f;   // m: leading, how far ahead of them he keeps; m/s: the fastest he goes to stay there (a sprint is about 10.4)
        internal static float MedicGlance = 0.8f, MedicGlanceEvery = 2.2f;   // s: walking ahead, how long he looks back, and how often
        private float medicRejoinAt = -1f, medicRejoinLeft;   // host, leading: the carry (its medicAt) he is going back to them in; how far they then had to go
        private bool medicClipped;                                 // host: a tarantula has clipped him once while he looked after this one
        private bool medicFought;                                  // host: he left off to see a tarantula off them
        private bool medicLeading; private float medicMyLeft, medicTheirs, medicPaceAt; private int medicTooFast; private Vector3 medicPaceFrom;   // host, leading
        private bool medicHeld, medicAboard, medicDropWalker;    // host: they have been with him in this carry; he has seen them into the ship; the set-down spot is a walker's
        private bool medicNoWay; private Vector3 medicNoWayAt = Vector3.one * -9999f;   // the way on crosses a link they cannot be dragged over (and where, said once)
        private int medicFails; private UnityEngine.AI.NavMeshPath medicRoute;

        private float medicWardSince, medicWardSeenAt = -99f;                // host: when this wait on a rider's head began, and when it was last seen
        private float medicWardLogAt;                                       // host: next time the "stays on" line may be logged
        internal string MedicState() { return "stage " + medicStage + ", for " + (medicFor != null ? medicFor.playerUsername : "nobody") + ", part " + medicPart + ", pace " + medicPace.ToString("0.0") + ", mood " + mood; }

        // a joiner's game: what the host says this spider is doing
        internal void MedicHeard(PlayerControllerB p, byte stage, byte part) { medicFor = stage == 0 ? null : p; medicStage = stage; medicPart = part; }

        private void MedicSend()
        {
            nextMedicSend = Time.time + 1f;
            SpiderMedic.SendState(this, medicFor != null ? (int)medicFor.playerClientId : -1, medicStage, medicPart, medicStage == MedicCarry && medicHolding ? medicPace : 0f);
        }

        // Can he work on someone (or throw a line to them) at 'to' from 'from': no further than 'reach' m, and nothing solid between
        // (walls, floors and shut doors all stop it). Shared by the approach below and anything else that reaches a patient from a distance.
        internal static bool MedicClear(Vector3 from, Vector3 to, float reach)
        {
            from.y += 0.3f; to.y += 0.4f;      // his body, and theirs lying down, clear of the floor each is on
            return Vector3.Distance(from, to) <= reach
                && !Physics.Linecast(from, to, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // With the patient: beside them, right over or under them, or (once the approach has stalled) as near as he can get, on a clear line.
        private bool MedicWith(Vector3 at, float d)
        {
            if (d < MedicReach) return true;
            if (agent.isOnOffMeshLink) return false;                                   // (never left standing part way over a link)
            Vector3 me = transform.position;
            if (medicAfar) return MedicClear(me, at, MedicFar + 0.5f);                 // (a little slack, so he does not flip at the edge)
            if (Flat(me, at) >= MedicReach || Mathf.Abs(at.y - me.y) >= MedicOver) return false;
            return MedicClear(me, at, Mathf.Sqrt(MedicReach * MedicReach + MedicOver * MedicOver));
        }

        private void MedicStage(byte s)
        {
            if (medicStage != s) Plugin.Dbg("[HTD-MEDIC] stage " + medicStage + " -> " + s + " (" + (medicFor != null ? medicFor.playerUsername : "nobody") + ").");
            medicStage = s; medicAt = Time.time; hasGoal = false; medicHolding = false; medicLeading = false;
            if (s == MedicApproach) { medicNear = medicNearRoute = float.MaxValue; medicStill = 0f; medicAfar = false; nextMedicRoute = 0f; }   // (from a distance: only after a fresh stall)
            if (s == MedicCarry)
            {
                // each new hold: he calls for help again, and progress is counted afresh
                medicAfar = false; medicWasAfar = false; medicApart = false;
                medicHeld = false; medicTheirs = 0f; medicPaceAt = 0f; medicNoWay = false; medicCalled = false;
                medicBest = float.MaxValue; medicBestAt = Time.time; medicDropAt = -99f; boardAt = -99f; nextMedicRoute = 0f;
            }
            MedicSend();
        }

        private static bool OthersNear(PlayerControllerB p, float range)
        {
            foreach (PlayerControllerB o in StartOfRound.Instance.allPlayerScripts)
                if (o != null && o != p && o.isPlayerControlled && !o.isPlayerDead && Vector3.Distance(o.transform.position, p.transform.position) < range) return true;
            return false;
        }

        // host, from his door ambush (JumpingSpiderAmbush.cs), once a second: is someone he would treat bleeding as fast as a stump does?
        // Only that calls him out of it, so the ambush still plays for a scratch. (One ambush a day: he cannot go back and forth.)
        private float nextMedicUrgent;
        private bool MedicUrgent()
        {
            if (Time.time < nextMedicUrgent) return false;
            nextMedicUrgent = Time.time + 1f;
            StartOfRound s = StartOfRound.Instance;
            // MedicFind's own conditions, but for the mood: here he is in an ambush pose, and is Calm again once he is out of it
            if (!MedicFree(s) || wardStage != 0 || medicFor != null) return false;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                SpiderMedic.Report r;
                if (!MedicNeeds(p, out r)) continue;
                float all = 0f;
                for (int i = 0; i < SpiderMedic.Parts; i++) all += r.Bleed[i];
                if (all >= SpiderMedic.FastBleed) { Plugin.Log.LogInfo("[HTD-MEDIC] " + p.playerUsername + " is bleeding fast (" + all.ToString("0.00") + "): " + SpiderPet.Name + " leaves his ambush."); return true; }
            }
            return false;
        }

        // host: may he give first aid at all just now (whatever his mood)?
        private bool MedicFree(StartOfRound s)
        {
            return SpiderMedic.Enabled && SpiderPet.Is(this) && !isEnemyDead && !stowed && !Guarding && s != null && s.shipHasLanded && !s.shipIsLeaving;
        }

        // host: is there somewhere worth taking them? (someone on their feet is not led to the entrance only to be left there)
        private static bool MedicCarries(PlayerControllerB p, SpiderMedic.Report r)
        {
            if (!SpiderSchool.Knows(SpiderSchool.Carry)) return false;
            return r.Crawling || (r.NeedsCarry && (SpiderMedic.DoorOut.Value || !p.isInsideFactory));
        }

        // host: is that player someone he would tend now (hurt, on their own, not resting from him)?
        private bool MedicNeeds(PlayerControllerB p, out SpiderMedic.Report r)
        {
            r = null;
            bool owes = p != null && MedicStraps.Owes(p);      // his tourniquet waits for its bandage: neither company, rest nor the ship stops him
            if (p == null || !p.isPlayerControlled || p.isPlayerDead || (p.isInHangarShipRoom && !owes && !MedicShipAid.Abandoned(p)) || Cocoon.IsCocooned(p) || Cocoon.IsDormant(p) || SpiderGrudge.Against(p)) return false;
            r = SpiderMedic.Fresh(p);
            int part; byte kind;
            if (r == null || (SpiderMedic.Resting(p) && !owes)) return false;
            // a walker who said no, or who could only be taken as far as the entrance, is left to their own legs
            bool carry = MedicCarries(p, r) && (r.Crawling || !SpiderMedic.SaidNo(p));
            // what he has not learnt to help with, he still goes over and guards
            if (!carry && !SpiderMedic.Next(p, r, out part, out kind) && !SpiderSchool.Untaught(r)) return false;
            return owes || !OthersNear(p, SpiderMedic.NobodyNear.Value);
        }

        // host: someone hurt and on their own that he can do something for
        private PlayerControllerB MedicFind()
        {
            StartOfRound s = StartOfRound.Instance;
            if (!MedicFree(s)) return null;
            if (wardStage != 0) return null;                                // off his rider's head warding a web spider away: that first (JumpingSpiderWard.cs)
            PlayerControllerB best = null; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                SpiderMedic.Report r;
                if (!MedicNeeds(p, out r)) continue;
                float d = Vector3.Distance(transform.position, p.transform.position) * (SpiderFavourite.Player == p ? 0.5f : 1f) * (MedicStraps.Owes(p) ? 0.1f : 1f);   // his own unfinished tourniquet first
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best != null && mood == Mood.Latch && victim != null && Ward.Threatened(victim))
            {
                // riding someone who still stands under a web spider: on their head he keeps it off them (PetOn), and the moment he hopped
                // down to treat anyone it would take them. He stays on while they can walk away, for as long as they stay; no rescue has
                // started, so nothing counts as failed. A rider who can only crawl cannot easily leave: after Ward.CrawlWait he gets off
                // and drags them out. Easy to undo: this block alone.
                if (Time.time - medicWardSeenAt > 3f) medicWardSince = Time.time;      // a new wait (he was not holding back a moment ago)
                medicWardSeenAt = Time.time;
                SpiderMedic.Report mine = best == victim ? SpiderMedic.Fresh(victim) : null;
                if (mine == null || !mine.Crawling || Time.time - medicWardSince < Ward.CrawlWait)
                {
                    if (Time.time >= medicWardLogAt) { medicWardLogAt = Time.time + 5f; Plugin.Log.LogInfo("[BOBWARD] stays on " + victim.playerUsername + ": they are still under a web spider (first aid waits)."); }
                    return null;
                }
                Plugin.Log.LogInfo("[BOBWARD] gets off " + victim.playerUsername + " after " + Ward.CrawlWait.ToString("0") + " s: they can only crawl and are still under a web spider, so he drags them out.");
            }
            return best;
        }

        // host: someone he would tend now, looked at once a second (for what runs before MedicUpdate and would hold him: the roof)
        private bool MedicWantsHim()
        {
            if (Time.time < nextMedicUrgent) return false;
            nextMedicUrgent = Time.time + 1f;
            return medicFor == null && MedicFind() != null && !MonsterNear(transform.position);
        }

        // host: someone needs him while he is up to something of his own (perched, hopping about, playing, hunting): he drops it,
        // so that he is Calm and can go to them. A leap under way finishes first. Anything that guards his or someone's life is left be.
        private string medicNudged;
        // True = he changed what he was doing, and this frame is spent on that.
        private bool MedicNudge(PlayerControllerB p)
        {
            Mood before = mood; bool queued = Jumping;
            string was = mood.ToString() + (Jumping ? ", queued jumps" : "");
            if (Jumping) CancelJumps("someone is hurt");
            switch (mood)
            {
                case Mood.Aim: hopping = false; SetMood(Mood.Calm); break;
                case Mood.Perch: if (MedicSafeDown()) ComeDown("someone is hurt"); break;
                case Mood.Greet:
                case Mood.Dance:
                case Mood.Jam:
                case Mood.Court: watching = null; dancer = null; jamBox = null; suitor = null; SetMood(Mood.Calm); break;
                case Mood.Stalk:
                case Mood.Coil: GiveUp("someone is hurt"); break;
                case Mood.Warn: EndWarn("someone is hurt, first aid first"); break;   // (JumpingSpiderWarn.cs)
            }
            string line = p.playerUsername + " needs him, he was " + was;
            if (line != medicNudged) { medicNudged = line; Plugin.Dbg("[HTD-MEDIC] " + line + "."); }
            return queued || mood != before;
        }

        // host: may he leave his perch? Not while it shelters him (under the ship's hull in a storm), with a monster close or over flood water.
        private bool MedicSafeDown()
        {
            return !onHull && !MonsterNear(transform.position) && !StowWeather.Wet(Ground(transform.position, 8f));
        }

        // a hop, leap or climb that is over in a moment
        private bool MedicMidMove()
        {
            return mood == Mood.Aim || mood == Mood.Hop || mood == Mood.Air || mood == Mood.Landed || mood == Mood.Drop || mood == Mood.Climb || mood == Mood.Pounce;
        }

        private void MedicStart(PlayerControllerB p)
        {
            Plugin.Dbg("[HTD-MEDIC] " + p.playerUsername + " is hurt and alone, " + SpiderPet.Name + " goes to them (mood " + mood + ").");
            if (mood == Mood.Latch)
            {
                if (victim != null && !Outdoors(victim))
                {
                    // riding in the facility: hop down where they stand (as the body guard does)
                    Vector3 from = transform.position, to = ByTheBody(riderLast);
                    SetEnemyOutside(false);
                    leapFrom = from; leapTo = to; leapDur = 0.5f; leapArc = 0.6f; hopping = true;
                    SetMood(Mood.Hop);
                }
                else GetOff("someone is hurt");
            }
            FollowStop("someone is hurt");                                // (JumpingSpiderFollowIn.cs)
            medicFought = false; medicClipped = false; medicFor = p; medicBusySince = Time.time; medicFails = 0;
            medicNoWay = false; medicAfar = false; medicWasAfar = false; medicApart = false; medicCalled = false;
            watching = null; medicPace = 0f; medicAboard = false;
            MedicStage(MedicApproach);
        }

        // host: stop tending. 'rest' = seconds he then leaves that player alone
        private void MedicEnd(string why, float rest)
        {
            if (medicFor == null) return;
            Plugin.Dbg("[HTD-MEDIC] stops tending " + medicFor.playerUsername + " (" + why + ").");
            if (rest > 0f) SpiderMedic.Rest(medicFor, rest);
            medicFor = null; medicBoss = null; medicStage = 0; hasGoal = false; medicHolding = false; medicPace = 0f; ShroudForget();
            MedicSend();
            // his hop timer ran out while he tended: left like that he bounds off the moment he stops (6 test logs, 22 Dec)
            nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            Plugin.Dbg("[HTD-MEDIC] done with them (" + why + "), mood " + mood + ": next hop in " + (nextHop - Time.time).ToString("0") + " s.");
            if (mood == Mood.Guard)
            {
                if (agent != null && agent.enabled) { agent.speed = WalkSpeed; if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath(); }
                SetMood(Mood.Calm);
            }
        }

        // host: the player he is dragging pressed jump
        internal bool MedicRefusedBy(PlayerControllerB p)
        {
            if (medicFor != p || medicBoss != null || medicStage != MedicCarry) return false;
            // he lets go and stays by them (round 10: ending here, he wandered off and left them alone); no dragging again while their no stands (SaidNo)
            SpiderMedic.Refuse(p);
            SpiderMedic.Report r = SpiderMedic.Fresh(p);
            MedicHeedNo(p.transform.position, r == null || r.Crawling);
            return true;
        }

        // host: their no to the carry stands. A crawler he guards; someone on their feet he need not stand over
        private void MedicHeedNo(Vector3 at, bool crawling)
        {
            if (crawling) MedicGuard(at, "they refused the carry");
            else MedicEnd("they refused the carry", SpiderMedic.Cooldown.Value);
        }

        // host, every frame whatever else he is doing: a carry that has stopped being run (recall, a fight, a mine, stowed) lets go at once
        internal void MedicWatch()
        {
            if (medicLeaping)
            {
                // in the air with them: still his carry, and their game goes on hearing of it (it lets go after HoldQuiet)
                if (mood == Mood.Hop) { medicCarryAt = Time.time; if (Time.time >= nextMedicSend) MedicSend(); return; }
                medicLeaping = false; boardStep = 0; boardAloft = false;      // (a flight cut short: no landing will come)
            }
            if (medicStage != MedicCarry || !medicHolding || Time.time - medicCarryAt < 0.5f) return;
            medicHolding = false; medicPace = 0f; medicBestAt = Time.time; MedicSend();      // time away is not time stuck
            Plugin.Dbg("[HTD-MEDIC] lets go: something else has him.");
        }

        // host: his way to the goal is about to cross an off-mesh link (a jump, climb or drop between two pieces of nav mesh, made for
        // monsters) that a crawling player cannot be dragged over. He walks such a link through the air and they stay behind (Experimentation,
        // main entrance to ship: a 2.9 m wall, then an 8.5 m ladder; 22 Dec). The limits are the pull's own: their body steps up no more
        // than its character controller's step, and is never pulled over a drop deeper than SpiderMedic.PullDrop. Links within those are walked.
        private bool MedicWayBlocked(PlayerControllerB p, Vector3 goal, out string why)
        {
            why = null;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            UnityEngine.AI.OffMeshLinkData link;
            if (agent.isOnOffMeshLink)
            {
                link = agent.currentOffMeshLinkData;
                // on his way back to them over it (they went off a ledge, say): only a link they are still at the start of is in the way
                Vector3 at = p.transform.position;
                if (link.valid && (at - link.endPos).sqrMagnitude < (at - link.startPos).sqrMagnitude) return false;
            }
            else
            {
                if (agent.pathPending || !agent.hasPath || Flat(agent.destination, goal) > 3f) return false;      // (not yet his way to the goal)
                link = agent.nextOffMeshLinkData;
                if (!link.valid || Vector3.Distance(transform.position, link.startPos) > MedicLinkStop) return false;
            }
            if (!link.valid) return false;
            float rise = link.endPos.y - link.startPos.y, step = p.thisController != null ? p.thisController.stepOffset : 0.3f;
            if (rise <= step && -rise <= SpiderMedic.PullDrop) return false;
            why = "the way on " + (rise > 0f ? "climbs " : "drops ") + Mathf.Abs(rise).ToString("0.0") + " m at " + link.startPos.ToString("F1") + ", where they cannot be dragged";
            if ((link.startPos - medicNoWayAt).sqrMagnitude > 1f)
            {
                medicNoWayAt = link.startPos;
                Plugin.Log.LogInfo("[HTD-MEDIC] carry stops: " + why + " (a crawler can be dragged up " + step.ToString("0.0") + " m and down " + SpiderMedic.PullDrop.ToString("0.0") + " m). " + SpiderPet.Name + " sets " + p.playerUsername + " down here and guards them.");
            }
            return true;
        }

        // host: no way on for the two of them. Not a failed carry, and not tried again from the same place.
        private void MedicNoWay(Vector3 at, string why)
        {
            medicNoWay = true;
            MedicGuard(at, why);
        }

        // host: this carry got nowhere. After MedicCarryTries of those in one rescue he only guards.
        private void MedicFailed(Vector3 at, string why)
        {
            medicFails++;
            Plugin.Dbg("[HTD-MEDIC] carry failed " + medicFails + " of " + MedicCarryTries + (medicFails >= MedicCarryTries ? ": he stays on guard." : "."));
            MedicGuard(at, why);
        }

        // host: how far it is from there to the goal by the walking way (straight when no way is found)
        private float RouteLeft(Vector3 from, Vector3 goal)
        {
            UnityEngine.AI.NavMeshHit a, b;
            if (medicRoute == null) medicRoute = new UnityEngine.AI.NavMeshPath();
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out a, 2f, UnityEngine.AI.NavMesh.AllAreas) || !UnityEngine.AI.NavMesh.SamplePosition(goal, out b, 2f, UnityEngine.AI.NavMesh.AllAreas)
                || !UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, medicRoute)) return Flat(from, goal);
            Vector3[] c = medicRoute.corners;
            if (c.Length < 2) return Flat(from, goal);
            float sum = Flat(c[c.Length - 1], goal);                                   // a way that stops short: the rest straight
            for (int i = 1; i < c.Length; i++) sum += Vector3.Distance(c[i - 1], c[i]);
            return sum;
        }

        // Host: warding a tarantula off them (JumperTarantulaFight.cs), he lets go and leaves off, and takes it up again after. None of
        // it counts as time stuck or busy, and they are not taken to have walked off while he was away. Called when a fight starts and
        // however it ends: the fight takes most of his frames, so MedicUpdate may not run once during a short one.
        internal void MedicLeftOff()
        {
            if (medicFor == null) return;
            if (medicHolding) { medicHolding = false; medicPace = 0f; MedicSend(); }
            hasGoal = false; medicLeading = false; medicFought = true;
            medicAt = medicBestAt = medicBusySince = medicCarryAt = Time.time;
        }

        // Host, every frame, from AttackUpdate. True = the medic has dealt with this frame.
        private bool MedicUpdate()
        {
            if (medicBoss != null) return HelperUpdate();
            if (BoardOut()) return true;                                     // (JumpingSpiderRide.cs)
            if (stunNormalizedTimer > 0f)
            {
                // stunned (round 11: he dragged on through a stun): he lets go and stands still, and carries on when it wears off.
                // Not a failed carry, and the time is not time stuck or time busy elsewhere.
                if (medicFor == null || mood == Mood.Hop) return false;      // (in the hop off someone's head: the leap finishes first)
                if (medicHolding || hasGoal)
                {
                    medicHolding = false; medicPace = 0f; hasGoal = false; MedicSend();
                    if (agent != null && agent.enabled) { agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath(); }
                    Plugin.Dbg("[HTD-MEDIC] stunned: lets go and waits.");
                }
                medicBestAt = Time.time; medicBusySince = Time.time; medicCarryAt = Time.time;
                return true;
            }
            if (medicFor != null && SpiderFight.Of(this) != null)
            {
                MedicLeftOff();
                return false;
            }
            if (medicFor == null)
            {
                if (Time.time < nextMedicLook) return false;
                nextMedicLook = Time.time + 1f;
                PlayerControllerB found = MedicFind();
                if (found == null) { medicNudged = null; return false; }
                if (mood != Mood.Calm && mood != Mood.Latch)
                {
                    bool changed = MedicNudge(found);
                    // every frame while he moves or has just stopped something (the calm between two hops is short), otherwise once a second
                    if (changed || MedicMidMove()) nextMedicLook = Time.time;
                    return changed;                                // true: the checks below must not start him on something else this frame
                }
                MedicStart(found);
            }
            PlayerControllerB p = medicFor;
            StartOfRound s = StartOfRound.Instance;
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) { MedicEnd("they are gone", 0f); return false; }
            if (!SpiderMedic.Enabled || !SpiderPet.Is(this) || s.shipIsLeaving || Guarding) { MedicEnd("switched off, the ship is leaving or he has other work", 0f); return false; }
            if (Cocoon.IsCocooned(p) || Cocoon.IsDormant(p)) { MedicEnd("they are wrapped", 10f); return false; }
            if (mood != Mood.Guard)
            {
                // getting off a head, or something more pressing took him: wait for it, but not for ever
                if (mood == Mood.Calm) SetMood(Mood.Guard);
                else { if (Time.time - medicBusySince > 12f) MedicEnd("busy with something else (mood " + mood + ")", 5f); return false; }
            }
            medicBusySince = Time.time;
            if (medicFought)
            {
                // back from a fight: a carry or escort goes on, counted afresh; anything else starts again from walking up to them
                medicFought = false;
                if (medicStage == MedicCarry) { medicHeld = false; medicTheirs = 0f; medicPaceAt = 0f; medicBest = float.MaxValue; nextMedicRoute = 0f; }
                else if (medicStage != MedicGuarding) MedicStage(MedicApproach);
            }
            SpiderMedic.Report r = SpiderMedic.Fresh(p);
            if (r == null) { MedicEnd("they are not hurt any more", SpiderMedic.Cooldown.Value); return true; }
            // (a wrap he is weaving he finishes first, so nobody is left half treated)
            if (medicStage != MedicWeave && !MedicStraps.Owes(p) && OthersNear(p, MedicCompany)) { MedicEnd("a crewmate is with them", SpiderMedic.Cooldown.Value); return true; }
            if (Time.time >= nextMedicSend) MedicSend();

            Vector3 at = p.transform.position;
            float d = Vector3.Distance(transform.position, at);
            if (p.isInsideFactory == isOutside && Time.time - medicCrossedAt > 4f) { MedicToDoor(); return true; }     // they are on the other side of a door
            switch (medicStage)
            {
                case MedicApproach: MedicApproaching(p, at, d); break;
                case MedicObserve: MedicObserving(p, r, at, d); break;
                case MedicTreat: MedicTreating(p, r, at, d); break;
                case MedicWeave: MedicWeaving(p, at, d); break;
                case MedicCarry: MedicCarrying(p, r, at, d); break;
                case MedicGuarding: MedicKeepGuard(p, r, at, d); break;
            }
            return true;
        }

        private bool MedicOutOfReach(Vector3 at, float d)
        {
            return (d > MedicLost || medicAfar) && !MedicWith(at, d);
        }

        // host: on his way to them
        private void MedicApproaching(PlayerControllerB p, Vector3 at, float d)
        {
            if (MedicWith(at, d)) { MedicStage(MedicObserve); return; }
            // no nearer for a while (time busy elsewhere is not counted, and a patient who moves starts it again)
            float dt = Mathf.Min(Time.time - medicTickAt, 0.5f); medicTickAt = Time.time;
            if (Time.time >= nextMedicRoute) { nextMedicRoute = Time.time + 0.5f; medicLeft = RouteLeft(transform.position, at); }
            if (Vector3.Distance(at, medicNearFor) > 3f) { medicNear = medicNearRoute = float.MaxValue; medicNearFor = at; medicWasAfar = false; }
            bool nearer = d < medicNear - MedicProgress, shorter = medicLeft < medicNearRoute - MedicProgress;   // straight, or by the walking way (a way round leads off first)
            if (nearer) medicNear = d;
            if (shorter) medicNearRoute = medicLeft;
            medicStill = nearer || shorter ? 0f : medicStill + dt;
            // (the line was broken for a moment while he worked from here: on again half a second after it clears, not after a fresh stall)
            if (medicStill > (medicWasAfar ? 0.5f : MedicStall) && !agent.isOnOffMeshLink && MedicClear(transform.position, at, MedicFar))
            {
                Plugin.Dbg("[HTD-MEDIC] approach stalled " + d.ToString("0.0") + " m from " + p.playerUsername + " (height " + (at.y - transform.position.y).ToString("0.0") + " m): he works on them from where he stands.");
                medicAfar = medicWasAfar = true; MedicStage(MedicObserve);
            }
            else if (medicStill > MedicStallEnd) MedicEnd("could not get any nearer than " + d.ToString("0.0") + " m for " + MedicStallEnd.ToString("0") + " s", MedicStallAgain);
            else if (Time.time - medicAt > MedicGiveUp) MedicEnd("could not get to them", SpiderMedic.Cooldown.Value);
            else GoTo(at, FollowRunSpeed);
        }

        // host: looking them over
        private void MedicObserving(PlayerControllerB p, SpiderMedic.Report r, Vector3 at, float d)
        {
            if (MedicOutOfReach(at, d)) { MedicStage(MedicApproach); return; }
            int part; byte kind;
            float look = Mathf.Max(0.2f, SpiderFavourite.Player == p ? SpiderMedic.ObserveFavourite.Value : SpiderMedic.Observe.Value);
            if (SpiderMedic.Next(p, r, out part, out kind) && kind == MedicWebs.Stump) look = Mathf.Min(look, SpiderMedic.StumpLook);   // an open stump: only a glance first
            for (int i = 2; i < SpiderMedic.Parts; i++) if (MedicWebs.OpenStump(p, i)) { SpiderSchool.SawLostLimb(); break; }
            float t = (Time.time - medicAt) / look;
            if (t >= 1f) { MedicStage(MedicTreat); return; }
            // each bleeding part in turn
            int n = 0; for (int i = 0; i < SpiderMedic.Parts; i++) if (r.Bleed[i] > 0.001f) n++;
            int want = Mathf.Min(n - 1, (int)(t * n)), seenPart = n > 0 ? medicPart : 1;
            for (int i = 0, k = 0; i < SpiderMedic.Parts && n > 0; i++) if (r.Bleed[i] > 0.001f && k++ == want) seenPart = i;
            if (seenPart != medicPart) { medicPart = (byte)seenPart; MedicSend(); Plugin.Dbg("[HTD-MEDIC] looks at part " + seenPart + "."); }
        }

        // host: what comes next for them: another cover, the carry, guard, or done
        private void MedicTreating(PlayerControllerB p, SpiderMedic.Report r, Vector3 at, float d)
        {
            if (MedicOutOfReach(at, d)) { MedicStage(MedicApproach); return; }
            if (Time.time - medicAt < 0.8f) return;                        // time for a fresh report after the last cover
            int part; byte kind;
            if (SpiderMedic.Next(p, r, out part, out kind)) { medicPart = (byte)part; medicKind = kind; MedicStage(MedicWeave); }
            else if (r.NeedsCarry && SpiderSchool.Knows(SpiderSchool.Carry) && d >= MedicReach + 0.2f && (medicAfar || Mathf.Abs(at.y - transform.position.y) >= MedicReach))
            { medicApart = true; medicNoWay = false; MedicGuard(at, "he cannot get beside them to carry them"); }   // treated from a distance: no carry he cannot do
            else if (SpiderSchool.Untaught(r) && !MedicCarries(p, r)) MedicGuard(at, "he has not learnt how to help with that yet");
            else if (!MedicCarries(p, r)) MedicEnd("the bleeding is seen to", SpiderMedic.Cooldown.Value);
            else if (SpiderMedic.SaidNo(p)) MedicHeedNo(at, r.Crawling);   // a fresh cover does not undo their no
            else if (medicFails >= MedicCarryTries) MedicGuard(at, "carrying has failed too often");
            else if (medicNoWay && Vector3.Distance(at, medicGuardAt) <= 3f) MedicGuard(medicGuardAt, "still no way on from here");
            else MedicStage(MedicCarry);
        }

        // host: weaving one cover
        private void MedicWeaving(PlayerControllerB p, Vector3 at, float d)
        {
            if (MedicOutOfReach(at, d)) { MedicStage(MedicApproach); return; }
            if (Time.time - medicAt < Mathf.Max(0.2f, SpiderMedic.Weave.Value) * (medicKind == MedicWebs.Stump ? SpiderMedic.StumpWeaves : 1f) * SpiderManners.WeaveTakes) return;
            SpiderMedic.Cover(p, medicPart, medicKind);
            MedicStage(MedicTreat);
        }

        // host: on guard beside them
        private void MedicKeepGuard(PlayerControllerB p, SpiderMedic.Report r, Vector3 at, float d)
        {
            if ((!r.NeedsCarry && !SpiderSchool.Untaught(r)) || (!r.Crawling && !medicAboard && SpiderMedic.SaidNo(p))) { MedicEnd("nothing more to do for them", SpiderMedic.Cooldown.Value); return; }
            if (r.Crawling && !p.isInHangarShipRoom) medicAboard = false;   // down again outside: carried as any crawler
            if (medicAboard && !r.Crawling && !p.isInHangarShipRoom) { SpiderMedic.Refuse(p); MedicEnd("they left the ship", SpiderMedic.Cooldown.Value); return; }
            int part; byte kind;
            if (SpiderMedic.Next(p, r, out part, out kind)) { MedicStage(MedicWith(at, d) ? MedicTreat : MedicApproach); return; }
            if (medicApart && d < MedicReach + 0.2f) { medicApart = false; medicGuardAt = at; medicAt = Time.time - MedicRetryCarry; }   // he has got to them after all: carry
            if (SpiderMedic.SaidNo(p) || medicAboard) medicGuardAt = at;   // refused, or in the ship: he only keeps them company
            else if (!medicApart && r.NeedsCarry && SpiderSchool.Knows(SpiderSchool.Carry) && medicFails < MedicCarryTries && (Vector3.Distance(at, medicGuardAt) > 3f || (!medicNoWay && Time.time - medicAt > MedicRetryCarry))) { MedicStage(MedicCarry); return; }   // (no way on: only once they have moved)
            if (medicApart || d > MedicReach + 0.5f || agent.isOnOffMeshLink) GoTo(at, CornerSpeed); else hasGoal = false;   // (never left standing part way over a link)
            if (Time.time >= nextMedicHiss && ThreatNear(at)) { nextMedicHiss = Time.time + MedicHissEvery; guardHiss++; SendMood(); Plugin.Dbg("[HTD-MEDIC] hisses at something close."); }
        }

        private static bool ThreatNear(Vector3 at)
        {
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (e != null && !e.isEnemyDead && !(e is JumpingSpiderAI) && (e.enemyType == null || !e.enemyType.isDaytimeEnemy) && Vector3.Distance(e.transform.position, at) < MedicHissRange) return true;
            return false;
        }

        // for the carry log line: why he is or is not walking (23 Dec: he once stood 8 s after a leap, cause not known)
        private string MedicWalkState()
        {
            string s = " [mood " + mood + ", order " + (hasGoal ? guardGoal.ToString("F1") : "none") + ", leaping " + medicLeaping + ", stunned " + (stunNormalizedTimer > 0f);
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return s + ", not on the nav mesh]";
            return s + ", path " + (agent.pathPending ? "pending" : agent.hasPath ? agent.pathStatus.ToString() : "none") + " to " + agent.destination.ToString("F1") + ", speed " + agent.speed.ToString("0.0") + ", moving " + agent.velocity.magnitude.ToString("0.0") + ", stopped " + agent.isStopped + "]";
        }

        // host: taking them: a crawler is dragged, someone on their feet is led (MedicLead). Inside to the main entrance and through it; outside to the ship.
        private void MedicCarrying(PlayerControllerB p, SpiderMedic.Report r, Vector3 at, float d)
        {
            int part; byte kind;
            medicCarryAt = Time.time;
            if (!r.NeedsCarry) { MedicEnd("they are on their feet", SpiderMedic.Cooldown.Value); return; }
            if (SpiderMedic.Next(p, r, out part, out kind)) { MedicStage(MedicWith(at, d) ? MedicTreat : MedicApproach); return; }   // something bleeds with a cover missing or given out: that first
            if (SpiderRide.Grabbed(p)) { MedicSnatched(p); return; }    // (JumpingSpiderFlee.cs)
            bool holding = r.Crawling && d < (medicHolding ? MedicLost : MedicReach + 0.2f);
            medicOnHead = holding && SpiderRide.Ready;                  // (holding is for crawlers only)
            Vector3 load = medicOnHead ? transform.position : at;       // riding him, they are where he is (they lie above the floor)
            float pace; Vector3 goal;
            if (!isOutside)
            {
                goal = MainEntrance(false, transform.position);
                if (holding && Vector3.Distance(load, goal) < EntranceClose)
                {
                    EntranceTeleport door = SpiderMedic.DoorOut.Value ? MedicMainDoor(false) : null;
                    if (door != null && MedicCross(door))
                    {
                        SpiderMedic.SendCross(p, door.entranceId, true);
                        hasGoal = false; medicHolding = false; medicBest = float.MaxValue; medicDropAt = -99f; medicFails = 0;
                        return;
                    }
                    MedicGuard(at, "at the main entrance"); return;
                }
                pace = SpiderMedic.CarryInside.Value;
            }
            else
            {
                // to where the way to the ship goes aboard, and down just outside it: a crawler dragged on up into the ship is pulled
                // under its floor instead (round 10), and from there they can crawl aboard themselves
                if (medicDropAt < 0f || medicDropWalker == r.Crawling)
                {
                    medicDropWalker = !r.Crawling; medicDropAt = Time.time;
                    medicDrop = ShipSetDown(medicDropWalker, out medicDropWhy);
                    medicBest = float.MaxValue;
                    Plugin.Dbg("[HTD-MEDIC] set-down spot " + medicDrop.ToString("F1") + " (" + medicDropWhy + ").");
                }
                goal = medicDrop;
                if (p.isInHangarShipRoom)
                {
                    if (r.Crawling) MedicEnd("they are in the ship", SpiderMedic.Cooldown.Value);
                    else { medicAboard = true; MedicGuard(at, "resting in the ship"); }   // bleeding inside: he stays with them
                    return;
                }
                if (medicOnHead && BoardWay())                                  // straight up into it (JumpingSpiderRide.cs)
                {
                    goal = boardGround;
                    if (Flat(load, goal) < 1.5f && Mathf.Abs(load.y - goal.y) < 1.5f && Board()) return;
                }
                else
                {
                    if (medicDropWhy == NoWayToShip) { MedicFailed(at, NoWayToShip); return; }                // nowhere to take them: stay with them, do not call that a set-down
                    if (medicDropWhy != IntoShip && Flat(load, goal) < MedicSetDown && Mathf.Abs(load.y - goal.y) < 2f) { MedicEnd("set them down by the ship", SpiderMedic.Cooldown.Value); return; }
                }
                if (r.Crawling && !medicCalled && SpiderMedic.Helpers.Value) CallHelpers();
                pace = Mathf.Min(Mathf.Max(SpiderMedic.CarryOutside.Value, SpiderMedic.CarryMax.Value), SpiderMedic.CarryOutside.Value + SpiderMedic.HelperBoost.Value * HelpersHolding());
            }
            if (!r.Crawling) { MedicLead(p, at, d, goal); return; }
            if (isOutside && holding)                                   // never through vain shrouds (JumpingSpiderShrouds.cs)
            {
                Vector3 via; int shrouds = ShroudWay(goal, out via);
                if (shrouds == 2) { MedicNoWay(at, "vain shrouds in every way on"); return; }
                if (shrouds == 1) goal = via;
                if (shrouds == 3)                                       // still looking for a way round: he waits, them on his head
                {
                    if (medicOnHead && !SpiderRide.Tow && MedicFlee(p, goal)) return;
                    medicBest = float.MaxValue; medicBestAt = Time.time;
                    if (holding != medicHolding) { medicHolding = holding; medicPace = pace; MedicSend(); }
                    MedicHalt(); return;
                }
            }
            string wall;
            if (medicOnHead && !SpiderRide.Tow && MedicFlee(p, goal)) return;   // a tarantula after them (JumpingSpiderFlee.cs)
            if (medicOnHead && !SpiderRide.Tow && MedicAvoid(goal)) return;    // a big monster about: round it, or wait
            if (medicOnHead && MedicLeap(goal)) return;                     // (JumpingSpiderRide.cs)
            if (holding && !medicOnHead && MedicWayBlocked(p, goal, out wall)) { MedicNoWay(at, wall); return; }   // (on his head they go wherever he goes)
            if (holding) GoTo(goal, pace); else { pace = 0f; GoTo(at, CornerSpeed); }
            if (holding != medicHolding || Mathf.Abs(pace - medicPace) > 0.05f) { medicHolding = holding; medicPace = pace; MedicSend(); }
            // stuck = the patient has got no nearer the goal for a while, however much the two of them shuffle about
            // measured along the walking way, so a detour is not taken for being stuck; worked out twice a second
            if (Time.time >= nextMedicRoute) { nextMedicRoute = Time.time + 0.5f; medicLeft = RouteLeft(load, goal); }
            if (Time.time - medicCrossedAt < 4f) { medicBest = float.MaxValue; medicBestAt = Time.time; }      // just through a door: a joiner's place may still be the old one here
            else if (medicLeft < medicBest - MedicProgress) { medicBest = medicLeft; medicBestAt = Time.time; }
            if (Time.time >= nextMedicLog) { nextMedicLog = Time.time + 5f; Plugin.Dbg("[HTD-MEDIC] carry: patient " + at.ToString("F1") + ", " + SpiderPet.Name + " " + transform.position.ToString("F1") + ", goal " + goal.ToString("F1") + ", " + medicLeft.ToString("0.0") + " m to go, holding " + holding + ", pace " + pace.ToString("0.0") + ", no nearer for " + (Time.time - medicBestAt).ToString("0") + " s." + MedicWalkState()); }
            if (Time.time - medicBestAt > MedicNoProgress) MedicFailed(at, "no nearer for " + MedicNoProgress.ToString("0") + " s, cannot get them any further");
        }

        // host: someone on their feet is never pulled: he escorts them. He keeps a few steps ahead of them on the way, at their pace,
        // glancing back as he goes, and waits looking at them when they stop. Only walking well away (or jumping, or leaving the ship) is a no.
        private void MedicLead(PlayerControllerB p, Vector3 at, float d, Vector3 goal)
        {
            string wall;
            float now = Time.time, dt = now - medicPaceAt;
            if (dt >= 0.25f)
            {
                // their walking speed, smoothed. A reading too fast to be on foot (a joiner's place catching up on the host, a door, a
                // teleport) is passed over and the last speed kept: taken as none, he slowed right down in the middle of their sprint.
                // Too fast for longer than a catch-up lasts (in a Cruiser, say), the old speed is dropped
                float v = Flat(at, medicPaceFrom) / dt;
                medicTooFast = v > 12f ? medicTooFast + 1 : 0;
                if (dt > 1f || medicTooFast > 3) medicTheirs = 0f;
                else if (medicTooFast == 0) medicTheirs = Mathf.Lerp(medicTheirs, v, 0.5f);
                medicPaceFrom = at; medicPaceAt = now;
            }
            if (now >= nextMedicRoute) { nextMedicRoute = now + 0.5f; medicLeft = RouteLeft(at, goal); medicMyLeft = RouteLeft(transform.position, goal); }
            bool inFront = medicLeft > medicMyLeft;
            if (inFront && medicHeld && d > MedicWalkedOff && now - medicCrossedAt > 4f) { MedicTheyWalkedOff(p); return; }
            medicHeld |= d < MedicLeadGap + 1f;
            if (!medicHeld)
            {
                // not with them yet in this carry (back from a fight, say): he goes back to them before leading on. Someone who
                // meanwhile takes themselves further from the ship has still said no, and is not chased
                if (medicRejoinAt != medicAt) { medicRejoinAt = medicAt; medicRejoinLeft = medicLeft; medicBestAt = now; Plugin.Dbg("[HTD-MEDIC] lead: goes back to them, " + d.ToString("0.0") + " m off."); }
                medicRejoinLeft = Mathf.Min(medicRejoinLeft, medicLeft);
                if (medicLeft > medicRejoinLeft + MedicWalkedOff) { MedicTheyWalkedOff(p); return; }
                medicLeading = false; GoTo(at, Mathf.Min(d, MedicLeadFastest));
                if (now - medicBestAt > MedicNoProgress) MedicFailed(at, "he cannot get back to them");
                return;
            }
            // round vain shrouds where there is a way; where there is none, the short way: someone bleeding is not left standing
            Vector3 steer = goal, via; int around = isOutside ? ShroudWay(goal, out via) : 0;
            bool round = around == 1;
            if (round) steer = shroudVia;
            else if (around == 3) steer = transform.position;          // (a moment, looking for the way)
            if (MedicWayBlocked(p, steer, out wall)) { MedicNoWay(at, wall); return; }
            if (medicRejoinAt == medicAt) { medicRejoinAt = -1f; medicBest = float.MaxValue; medicBestAt = now; }
            // in front: their pace, a little more when they close on him, less when he gets ahead. Passed by them: faster, to get in front again
            float pace = Mathf.Min(inFront ? medicTheirs + MedicLeadGap - d : medicTheirs + 2f, MedicLeadFastest);
            // at the goal (the main entrance, or the ship) he waits for them: the door and the last steps are theirs to take
            bool stop = pace < 0.5f || Flat(transform.position, goal) < 1.5f;
            if (stop) hasGoal = false; else GoTo(steer, pace);
            medicLeading = true;
            if (stop) { medicBest = float.MaxValue; medicBestAt = now; }          // waiting for them is not being stuck
            else
            {
                float left = round ? RouteLeft(transform.position, steer) + Flat(steer, goal) : medicMyLeft;   // by the way he is taking
                if (left < medicBest - MedicProgress) { medicBest = left; medicBestAt = now; }
            }
            if (now >= nextMedicLog) { nextMedicLog = now + 5f; Plugin.Dbg("[HTD-MEDIC] lead: patient " + at.ToString("F1") + " at " + medicTheirs.ToString("0.0") + " m/s, " + SpiderPet.Name + " " + transform.position.ToString("F1") + " " + d.ToString("0.0") + " m from them, goal " + goal.ToString("F1") + ", " + medicMyLeft.ToString("0.0") + " m to go."); }
            if (now - medicBestAt > MedicNoProgress) MedicFailed(at, "he is getting no nearer");
        }

        // host: someone he is leading has walked away: that is a no
        private void MedicTheyWalkedOff(PlayerControllerB p)
        {
            SpiderMedic.Refuse(p);
            MedicEnd("they walked off", SpiderMedic.Cooldown.Value);
        }

        // host: where to put a dragged player down at the ship: out in the open, short of it, on a way a player walks. Round 10 showed
        // the nearest walkable ground to the ship's middle is the ground UNDER it (the node is 2.3 up, that ground 5.7 below it), so the
        // way is first sought to the ship's own floor; and no spot or step of the way may lie in, under or right beside the ship.
        private const string NoWayToShip = "no way to the ship from here";
        private const string IntoShip = "into the ship";
        private Vector3 ShipSetDown(bool walker, out string why)
        {
            StartOfRound s = StartOfRound.Instance;
            Vector3 node = s.middleOfShipNode.position;
            Bounds ship = s.shipBounds != null ? s.shipBounds.bounds : new Bounds(node, Vector3.one * 8f);
            why = NoWayToShip;
            if (!agent.enabled || !agent.isOnNavMesh) return transform.position;
            UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath(); UnityEngine.AI.NavMeshHit deck;
            bool aboard = UnityEngine.AI.NavMesh.SamplePosition(node, out deck, MedicDeck, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.CalculatePath(transform.position, deck.position, UnityEngine.AI.NavMesh.AllAreas, path)
                && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete && path.corners.Length >= 2;
            if (walker && aboard) { why = IntoShip; return deck.position; }          // on their own feet they can be led right in
            // no walking way onto its floor: then toward it over the ground, stopping well away from it
            if (!aboard && (!UnityEngine.AI.NavMesh.CalculatePath(transform.position, Ground(node, 8f), UnityEngine.AI.NavMesh.AllAreas, path) || path.corners.Length < 2)) return transform.position;
            // the way in quarter-metre steps, as far as the ship's footprint (in it, under it, or within a metre of its side)
            Vector3[] c = path.corners;
            List<Vector3> steps = new List<Vector3>(); List<float> far = new List<float>();
            float gone = 0f; bool reached = false;
            for (int i = 1; i < c.Length && !reached; i++)
            {
                float seg = Vector3.Distance(c[i - 1], c[i]);
                for (float t = 0f; t <= seg && !reached; t += 0.25f)
                {
                    Vector3 pt = Vector3.Lerp(c[i - 1], c[i], seg > 0.001f ? t / seg : 1f);
                    reached = pt.x > ship.min.x - 1f && pt.x < ship.max.x + 1f && pt.z > ship.min.z - 1f && pt.z < ship.max.z + 1f;
                    if (!reached) { steps.Add(pt); far.Add(gone + t); }
                }
                gone += seg;
            }
            if (steps.Count == 0) return transform.position;                       // he is at or under the ship already
            // back from there: the nearest step far enough short of the ship that has nothing overhead
            float back = !reached ? 0f : aboard ? MedicShort : MedicStandOff, end = far[far.Count - 1];
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                if (end - far[i] < back) continue;
                // the line between two corners of the way can float over a dip or cut through a rise: take the walkable ground there
                UnityEngine.AI.NavMeshHit on;
                if (!UnityEngine.AI.NavMesh.SamplePosition(steps[i], out on, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                Vector3 spot = on.position, side = ship.ClosestPoint(new Vector3(spot.x, ship.center.y, spot.z));
                // the way may run along the hull: the spot must also be clear of its side in a straight line
                if (Flat(spot, side) < (aboard || !reached ? 1f : MedicStandOff * 0.5f) || Covered(spot) || (!walker && Shrouds.Near(spot))) continue;   // (a walker is led there all the same)
                string how;
                if (aboard) how = "on the way a walker takes aboard";
                else if (reached) how = "no walking way onto the ship's floor, so in the open near it";
                else how = "the way does not reach the ship, so as far as it goes";
                why = how
                    + ": " + far[i].ToString("0.0") + " m on, " + (end - far[i]).ToString("0.0") + " m short of the ship";
                return spot;
            }
            // nothing far enough back: he is close to the ship already, which will do if it is in the open
            if (!Covered(steps[0])) why = "close to the ship already, in the open";
            return transform.position;

            bool Covered(Vector3 spot) { return Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.up, MedicHeadroom, s.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore); }
        }

        private void MedicGuard(Vector3 at, string why)
        {
            Plugin.Dbg("[HTD-MEDIC] guards them here (" + why + ").");
            medicGuardAt = at; nextMedicHiss = Time.time + 2f;
            MedicStage(MedicGuarding);
        }

        private static EntranceTeleport MedicMainDoor(bool onSurface)
        {
            foreach (EntranceTeleport e in DoorCrossing.Doors())
                if (e != null && e.entranceId == 0 && e.isEntranceToBuilding == onSurface && e.entrancePoint != null) return e;
            return null;
        }

        // host: they are on the other side of a door: to the nearest one on his side and through
        private void MedicToDoor()
        {
            if (medicStage != MedicApproach) MedicStage(MedicApproach);
            EntranceTeleport door = DoorCrossing.Nearest(isOutside, transform.position);
            if (door == null || Time.time - medicAt > MedicGiveUp) { MedicEnd("no way through to them", SpiderMedic.Cooldown.Value); return; }
            GoTo(door.entrancePoint.position, FollowRunSpeed);
            if (AtDoor(door) && !MedicCross(door)) MedicEnd("the door leads nowhere", SpiderMedic.Cooldown.Value);
        }

        // host: through that door (as FollowCross does it)
        private bool MedicCross(EntranceTeleport from)
        {
            EntranceTeleport to = DoorCrossing.Pair(from);
            if (to == null) return false;
            bool goingIn = from.isEntranceToBuilding;
            Vector3 at;
            if (!ExitSpot(to.entrancePoint.position, out at)) return false;
            SetEnemyOutside(!goingIn);
            agent.enabled = false; transform.position = at; serverPosition = at; agent.enabled = true; agent.Warp(at);
            snaps.Clear(); nextMove = 0f; hasGoal = false; medicCrossedAt = Time.time;
            SendMove();
            Plugin.Dbg("[HTD-MEDIC] through " + DoorCrossing.Name(from) + (goingIn ? ", in." : ", out."));
            return true;
        }

        // host: the call. Wild jumpers near enough, outdoors and at ease, come and pull too
        private void CallHelpers()
        {
            medicCalled = true;
            guardHiss++; SendMood();
            float boost = Mathf.Max(0.01f, SpiderMedic.HelperBoost.Value);
            int most = Mathf.Clamp(Mathf.CeilToInt((SpiderMedic.CarryMax.Value - SpiderMedic.CarryOutside.Value) / boost), 0, 6), n = 0;
            foreach (JumpingSpiderAI a in All.Values)
            {
                if (n >= most) break;
                if (a == null || a == this || a.isEnemyDead || a.stowed || SpiderPet.Is(a) || !a.isOutside || a.mood != Mood.Calm || a.medicBoss != null || a.Guarding) continue;
                if (a.agent == null || !a.agent.enabled || !a.agent.isOnNavMesh || Vector3.Distance(a.transform.position, transform.position) > SpiderMedic.HelperRange.Value) continue;
                a.medicBoss = this; a.medicFor = medicFor; a.medicSeat = n++; a.medicBusySince = Time.time; a.watching = null;
                a.SetMood(Mood.Guard); a.MedicStage(MedicHelper);
            }
            Plugin.Dbg("[HTD-MEDIC] calls for help: " + n + " wild jumping spider(s) answer.");
        }

        private int HelpersHolding()
        {
            int n = 0;
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && a.medicBoss == this && !a.isEnemyDead && a.medicFor != null && Vector3.Distance(a.transform.position, a.medicFor.transform.position) < 2.8f) n++;
            return n;
        }

        // host, a wild helper, every frame: beside the patient, pulling the way the named one goes
        private bool HelperUpdate()
        {
            JumpingSpiderAI b = medicBoss;
            if (b == null || b.isEnemyDead || b.medicStage != MedicCarry || b.medicFor != medicFor || medicFor == null || !b.isOutside || !isOutside || isEnemyDead || stowed)
            {
                Plugin.Dbg("[HTD-MEDIC] a helper lets go.");
                medicBoss = null; medicFor = null; medicStage = 0; hasGoal = false;
                MedicSend();
                if (mood == Mood.Guard) { if (agent != null && agent.enabled) agent.speed = WalkSpeed; SetMood(Mood.Calm); }
                return false;
            }
            if (mood != Mood.Guard)
            {
                if (mood == Mood.Calm) SetMood(Mood.Guard);
                else { if (Time.time - medicBusySince > 8f) medicBoss = null; return false; }
            }
            medicBusySince = Time.time;
            if (Time.time >= nextMedicSend) MedicSend();
            Vector3 at = medicFor.transform.position;
            Vector3 side = Vector3.Cross(Vector3.up, b.transform.forward) * ((medicSeat & 1) == 0 ? 1f : -1f) * (1.1f + 0.6f * (medicSeat / 2));
            Vector3 spot = Ground(at + side, 3f);
            GoTo(spot, Vector3.Distance(transform.position, at) > 4f ? ChaseSpeed : Mathf.Max(b.medicPace, 1f) + 0.4f);
            return true;
        }

        // Host, from the AI interval. True = the medic has dealt with this interval.
        private bool MedicInterval()
        {
            if (medicFor == null || mood != Mood.Guard) return false;
            watching = null; movingTowardsTargetPlayer = false;
            if (hasGoal) { agent.speed = guardPace; SetDestinationToPosition(guardGoal, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // host, from Update: which way he faces while tending (dragging, he walks backwards; on guard he looks outward)
        private Vector3 MedicFacing()
        {
            bool moving = agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f;
            if (moving && medicLeading && medicFor != null && Mathf.Repeat(Time.time, MedicGlanceEvery) < MedicGlance) return medicFor.transform.position - transform.position;
            if (moving) return medicStage == MedicCarry && medicHolding && !medicOnHead ? -agent.velocity : agent.velocity;
            if (medicFor == null) return Vector3.zero;
            Vector3 to = medicFor.transform.position - transform.position;
            return medicStage == MedicGuarding ? -to : to;
        }
    }
}
