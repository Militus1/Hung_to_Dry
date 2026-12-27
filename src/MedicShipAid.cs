// Back in the ship, a crewmate takes Bob's makeshift first aid off a hurt player by hand (a key held for two seconds, offered only
// to someone carrying an Injury Overhaul bandage roll) and bandages them properly. Once the bleeding is seen to, anyone can pet Bob
// for a good effort. The one holding the key asks the host; the host tells every game; the patient's own game reopens the wounds.
// Without InputUtils there is no key; without Injury Overhaul none of this runs (it hangs off SpiderMedic.Upkeep).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using LethalCompanyInputUtils.Api;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpiderCocoon
{
    internal static class MedicShipAid
    {
        internal const string Name = "HungToDry.ShipAid";
        private const byte Peel = 0, Pet = 1, Over = 2;   // to the host: take it off that player slot / I petted him / that slot bandaged me over it
        private const byte Peeled = 0, Praise = 1, TooWeak = 2;   // from the host: it came off / he can be petted / not on them now (1 = they still bleed, 0 = they do not, 2 = not known)
        private const float HoldSeconds = 2f;          // s the key is held
        private const float Reach = 3f, Aim = 35f;     // m and degrees: what counts as looking at them
        private const float Near = 4f;                 // m: the remover still at their side
        private const float Grace = 10f, Longest = 60f;   // s he keeps off: after the remover leaves, and at most
        private const float PraiseFor = 60f;            // s he can be petted for it
        private const float Forgotten = 180f;          // s after which an unwrapped player is no longer kept track of
        internal const float WeakBlood = 25f;          // below this a real bandage stays on: reopening it could kill them

        private static bool hasKey;
        private static float held;                     // s the key has been held; below 0 = done, let go first
        private static int heldSlot = -1;              // for which player slot
        private static int weakSlot = -1;              // whose silk the refused try was for
        private static float praiseUntil, weakUntil;
        private static string weakLine;                // why the last try was refused
        private static ulong praiseBob;
        private static string tip, said;               // our prompt line: this frame's, and the one on screen (null = none)
        private static readonly HashSet<int> stumps = new HashSet<int>();     // every game: player slots with a stump wrap of his

        // host: a player whose silk was just taken off
        private class Off { internal PlayerControllerB Who, By; internal float At, Away; internal bool Bled; }
        private static readonly Dictionary<int, Off> off = new Dictionary<int, Off>();
        private static readonly HashSet<ulong> petted = new HashSet<ulong>();

        internal static void Init()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(SpiderCower.InputUtilsGuid))
            {
                Plugin.Log.LogWarning("InputUtils is not installed: there is no key to take Bob's first aid off with.");
                return;
            }
            MakeKey(); hasKey = true;
        }

        // (kept apart, so nothing touches InputUtils' types when it is not installed)
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void MakeKey() { ShipAidKeys.Instance = new ShipAidKeys(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool KeyDown() { return ShipAidKeys.Instance.TakeOff.IsPressed(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string KeyName() { return ShipAidKeys.Instance.TakeOff.GetBindingDisplayString(0); }   // the keyboard one (else "J | ")

        // ---- every game ----
        internal static void Stumped(int slot) { stumps.Add(slot); }

        internal static void Forget(int slot) { stumps.Remove(slot); off.Remove(slot); }

        internal static void Clear() { stumps.Clear(); off.Clear(); petted.Clear(); held = praiseUntil = weakUntil = 0f; }

        internal static bool Wears(int slot)
        {
            if (stumps.Contains(slot) || MedicStraps.Any(slot)) return true;
            for (int part = 0; part < SpiderMedic.Parts; part++)
                for (byte kind = MedicWebs.Gauze; kind <= MedicWebs.Tourniquet; kind++)
                    if (SpiderMedic.Covered(slot, part, kind)) return true;
            return false;
        }

        private static bool InShip(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInHangarShipRoom; }

        private static bool Roll(GrabbableObject o) { return o != null && o.GetType().Name == "BandageItem"; }

        private static bool Carries(PlayerControllerB p)
        {
            foreach (GrabbableObject o in p.ItemSlots) if (Roll(o)) return true;
            return Roll(p.ItemOnlySlot);                   // (the utility slot)
        }

        private static float Angle(PlayerControllerB me, Vector3 at)
        {
            Transform eye = me.gameplayCamera.transform;
            return Vector3.Distance(eye.position, at) > Reach ? float.MaxValue : Vector3.Angle(eye.forward, at - eye.position);
        }

        private static PlayerControllerB LookedAt(PlayerControllerB me)
        {
            PlayerControllerB best = null; float bestAngle = Aim;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == me || !InShip(p) || Cocoon.IsCocooned(p) || !Wears((int)p.playerClientId)) continue;
                float a = Angle(me, p.transform.position + Vector3.up * (p.isCrouching ? 0.4f : 1.2f));
                if (a < bestAngle) { bestAngle = a; best = p; }
            }
            return best;
        }

        // every game, once a frame
        internal static void Upkeep(PlayerControllerB me)
        {
            if (Net.IsHost) HostTick();
            tip = null;
            LocalUpkeep(me);
            if (tip == null && said != null) Say(me, null);      // (the game may not be writing its prompt just now)
        }

        // our line goes on each time the game has written its own, so it does not matter which script runs first
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.SetHoverTipAndCurrentInteractTrigger))]
        private static class Prompt
        {
            [HarmonyPostfix, HarmonyPriority(Priority.Last)]
            private static void After(PlayerControllerB __instance)
            {
                if ((tip != null || said != null) && __instance == GameNetworkManager.Instance.localPlayerController) Say(__instance, tip);
            }
        }

        private static void LocalUpkeep(PlayerControllerB me)
        {
            bool busy = !me.isPlayerControlled || me.isPlayerDead || me.isTypingChat || me.inTerminalMenu || me.quickMenuManager.isMenuOpen;
            if (held < 0f && (!hasKey || !KeyDown())) held = 0f;
            if (busy || me.gameplayCamera == null) { held = Mathf.Min(held, 0f); return; }
            if (praiseUntil > Time.time) PetPrompt(me);
            PlayerControllerB p = hasKey && InShip(me) ? LookedAt(me) : null;
            if (p == null) { held = Mathf.Min(held, 0f); heldSlot = -1; return; }
            int slot = (int)p.playerClientId;
            if (weakUntil > Time.time && slot == weakSlot) { tip = weakLine; return; }
            if (!Carries(me)) { held = Mathf.Min(held, 0f); tip = "Carry a bandage roll to take off " + BobName() + "'s first aid"; return; }
            if (slot != heldSlot) { heldSlot = slot; held = Mathf.Min(held, 0f); }
            if (!KeyDown()) { held = 0f; tip = "Take off " + BobName() + "'s first aid : [Hold " + KeyName() + "]"; return; }
            if (held < 0f) return;                                  // done: let go of the key first
            held += Time.deltaTime;
            if (held < HoldSeconds) { tip = "Taking it off... " + (HoldSeconds - held).ToString("0.0"); return; }
            held = -1f;
            weakSlot = slot; weakUntil = 0f;
            if (Net.IsHost) Asked(me, Peel, slot); else Send(Peel, (ulong)slot);
        }

        private static string BobName() { return SpiderPet.Named ? SpiderPet.Name : "the spider"; }

        // our line goes under whatever the game (or Injury Overhaul) is saying, and comes off again: the game does not rewrite its
        // prompt every frame for us, so last frame's line is taken out first
        private static void Say(PlayerControllerB me, string text)
        {
            if (me.cursorTip == null) return;
            string now = me.cursorTip.text ?? "";
            if (said != null) now = now.Replace("\n" + said, "").Replace(said, "");
            said = text;
            if (text == null) me.cursorTip.text = now;
            else if (now.Length == 0) me.cursorTip.text = text;
            else me.cursorTip.text = now + "\n" + text;
        }

        private static void PetPrompt(PlayerControllerB me)
        {
            JumpingSpiderAI bob = JumpingSpiderAI.Find(praiseBob);
            if (bob == null || bob.isEnemyDead || Angle(me, bob.transform.position + Vector3.up * 0.4f) > Aim) return;
            tip = "Pet " + BobName() + " : [E]";
            var use = IngamePlayerSettings.Instance.playerInput.actions.FindAction("Interact");
            if (use == null || !use.WasPressedThisFrame()) return;
            praiseUntil = 0f;                       // once each
            if (Net.IsHost) Asked(me, Pet, 0); else Send(Pet, 0);
        }

        private static void Send(byte what, ulong value)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsClient) return;
                using (var w = new FastBufferWriter(16, Allocator.Temp))
                {
                    w.WriteValueSafe(what); w.WriteValueSafe(value);
                    nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SHIPAID] could not send: " + e.Message); }
        }

        private static void Tell(byte what, ulong value)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (var w = new FastBufferWriter(16, Allocator.Temp))
                {
                    w.WriteValueSafe(what); w.WriteValueSafe(value);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SHIPAID] could not send: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (StartOfRound.Instance == null) return;
                byte what; ulong value; reader.ReadValueSafe(out what); reader.ReadValueSafe(out value);
                int slot = (int)Math.Min(value, 1000UL);      // (a Praise carries his id instead)
                if (Net.IsHost)
                {
                    if (sender == NetworkManager.ServerClientId) return;      // our own "to all" comes back to us; the host's own asks call Asked
                    PlayerControllerB by = Net.Player(Net.SlotOf(sender));
                    if (by != null) Asked(by, what, slot);
                    return;
                }
                if (sender != NetworkManager.ServerClientId) return;
                if (what == Peeled) Strip(slot);
                else if (what == TooWeak) Refused(value);
                else if (what == Praise) { praiseBob = value; praiseUntil = Time.time + PraiseFor; }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SHIPAID] message failed: " + e.Message); }
        }

        // the helper's own game
        private static void Refused(ulong advice)
        {
            weakLine = "Too weak to take it off: " + (advice == 1UL ? "bandage them first" : advice == 0UL ? "let them recover first" : "bandage them or let them recover first");
            weakUntil = Time.time + 4f;
        }

        private static void TellOne(PlayerControllerB to, byte what, ulong value)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                using (var w = new FastBufferWriter(16, Allocator.Temp))
                {
                    w.WriteValueSafe(what); w.WriteValueSafe(value);
                    nm.CustomMessagingManager.SendNamedMessage(Name, to.actualClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SHIPAID] could not send: " + e.Message); }
        }

        // every game: all he put on that player comes off
        private static void Strip(int slot)
        {
            PlayerControllerB p = Net.Player(slot);
            if (p == null) return;
            if (p == GameNetworkManager.Instance.localPlayerController) MedicWebs.Unwrap(p);    // (before the straps are forgotten)
            for (int part = 0; part < SpiderMedic.Parts; part++)
                for (byte kind = MedicWebs.Gauze; kind <= MedicWebs.Tourniquet; kind++)
                {
                    SpiderMedic.Uncover(slot, part, kind);
                    MedicVisuals.Drop(SpiderMedic.Key(slot, part, kind));
                }
            SpiderMedic.ForgetStumps(slot);
            MedicStraps.Forget(slot);
            stumps.Remove(slot);
        }

        // the patient's own game: a crewmate's bandage roll has just wrapped us, over whatever he had put on
        internal static void BandagedBy(PlayerControllerB me, int slot)
        {
            if (!Wears((int)me.playerClientId)) return;
            if (Net.IsHost) Asked(me, Over, slot); else Send(Over, (ulong)slot);
        }

        // ---- host ----
        private static void Asked(PlayerControllerB by, byte what, int slot)
        {
            if (what == Over)
            {
                // "by" is the patient here: once their bleeding has stopped he can be petted, as after taking it off first
                if (InShip(by) && Wears((int)by.playerClientId)) off[(int)by.playerClientId] = new Off { Who = by, By = Net.Player(slot), At = Time.time, Away = Time.time, Bled = true };
                return;
            }
            if (what == Pet) { Petted(by); return; }
            PlayerControllerB p = Net.Player(slot);
            if (p == null || p == by || !InShip(p) || !InShip(by) || Cocoon.IsCocooned(p) || !Carries(by) || !Wears(slot)) return;
            if (Vector3.Distance(p.transform.position, by.transform.position) > Near + 1f) return;
            SpiderMedic.Report now = SpiderMedic.Fresh(p);
            if ((now != null && now.Weak) || MedicWebs.Weak(p))      // (no report while no jumper is walking about)
            {
                ulong advice = now == null ? 2UL : Bleeding(now) ? 1UL : 0UL;
                if (by == GameNetworkManager.Instance.localPlayerController) Refused(advice); else TellOne(by, TooWeak, advice);
                Plugin.Log.LogInfo("[HTD-SHIPAID] " + p.playerUsername + " is too weak to have it taken off.");
                return;
            }
            off[slot] = new Off { Who = p, By = by, At = Time.time, Away = Time.time };
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null) a.MedicHandOff(p);
            Strip(slot);
            SpiderMedic.Rest(p, 0f);      // his rest was for the aid that just came off: once the crewmate leaves (or they grow weak) he may
            Tell(Peeled, (ulong)slot);
            Plugin.Log.LogInfo("[HTD-SHIPAID] " + by.playerUsername + " takes the first aid off " + p.playerUsername + ".");
        }

        // host: leave them to the crewmate for now
        internal static bool Blocked(PlayerControllerB p)
        {
            Off o;
            if (!off.TryGetValue((int)p.playerClientId, out o)) return false;
            SpiderMedic.Report r = SpiderMedic.Fresh(p);
            if (r != null && r.Weak && Bleeding(r)) return false;      // left open too long: he steps in
            float since = Time.time - o.At;
            return since < Longest && (since < Grace || Time.time - o.Away < Grace);
        }

        // host: unwrapped and left like that: he may see to them again, ship or not
        internal static bool Abandoned(PlayerControllerB p) { return off.ContainsKey((int)p.playerClientId) && !Blocked(p); }

        // host: he is putting something on them again
        internal static void Treating(int slot) { off.Remove(slot); }

        private static void HostTick()
        {
            if (off.Count == 0) return;
            foreach (int slot in new List<int>(off.Keys))
            {
                Off o = off[slot];
                if (o.Who == null || o.Who.isPlayerDead || !o.Who.isPlayerControlled || Time.time - o.At > Forgotten) { off.Remove(slot); continue; }
                if (o.By != null && !o.By.isPlayerDead && Vector3.Distance(o.By.transform.position, o.Who.transform.position) < Near) o.Away = Time.time;
                SpiderMedic.Report r = SpiderMedic.Fresh(o.Who);
                if (r == null) continue;
                if (Bleeding(r)) o.Bled = true;
                else if (o.Bled) { off.Remove(slot); Patched(o.Who); }
            }
        }

        private static bool Bleeding(SpiderMedic.Report r)
        {
            for (int part = 0; part < SpiderMedic.Parts; part++) if (r.Bleed[part] > 0.001f) return true;
            return false;
        }

        // host: bandaged properly: he can be petted for his effort
        private static void Patched(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
            {
                if (a == null || a.isEnemyDead || !SpiderPet.Is(a)) continue;
                a.MedicHandOff(p);
                praiseBob = a.NetworkObjectId; praiseUntil = Time.time + PraiseFor; petted.Clear();
                Tell(Praise, praiseBob);
                Plugin.Log.LogInfo("[HTD-SHIPAID] " + p.playerUsername + " is bandaged; " + BobName() + " can be petted.");
                return;
            }
        }

        private static void Petted(PlayerControllerB by)
        {
            JumpingSpiderAI bob = JumpingSpiderAI.Find(praiseBob);
            if (bob == null || bob.isEnemyDead || !SpiderPet.Is(bob) || SpiderGrudge.Against(by)) return;
            if (Vector3.Distance(by.transform.position, bob.transform.position) > Reach + 1f) return;
            if (!petted.Add(by.playerClientId)) return;
            SpiderFavourite.Petted(by, false);
            Net.Chat(by.playerUsername + " petted " + SpiderPet.Name + ". Good effort!");
            bob.MedicThank(by);
        }
    }

    internal sealed class ShipAidKeys : LcInputActions
    {
        internal static ShipAidKeys Instance;

        [InputAction("<Keyboard>/j", Name = "Take off the spider's first aid (hold)")]
        public InputAction TakeOff { get; set; }
    }

    public partial class JumpingSpiderAI
    {
        // host: a crewmate is seeing to them now
        internal void MedicHandOff(PlayerControllerB p) { if (medicFor == p) MedicEnd("a crewmate is seeing to them", 0f); }

        // host: a happy wave at whoever petted him, if he has nothing better to do (his greeting: he stays where he stands)
        internal void MedicThank(PlayerControllerB by)
        {
            if (mood != Mood.Calm || medicFor != null) return;
            if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.velocity = Vector3.zero; agent.ResetPath(); }
            greetWave = true; victim = by; greetGone = 0f; thankUntil = Time.time + GreetSeconds; SetMood(Mood.Greet);
        }
    }
}
