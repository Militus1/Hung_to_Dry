// Petting Bob while he sits on your own head: you cannot look at him to press E, so he has a key of his own (InputUtils,
// rebindable). The host decides. It gives a happy wiggle every game draws; the first pet of a ride counts as a pet toward the
// favourite and says so in chat. One player's pet counts at most once per LatchRest, so neither pressing the key over and over
// nor a ride that is interrupted and resumed (warding off a web spider, a rescue) earns more.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using LethalCompanyInputUtils.Api;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpiderCocoon
{
    internal static class SpiderHeadPet
    {
        internal const string Name = "HungToDry.HeadPet";

        // seconds, live with the kit: how long it wiggles, and how soon the same ride can be petted again
        internal static float WiggleFor = 1.6f, Again = 3f;

        private static bool hasKey;
        private static float readyAt;                    // host: not before this
        // host: per player, the ride (when it began) whose pet last counted, and when that was
        private static readonly Dictionary<ulong, (float ride, float at)> counted = new Dictionary<ulong, (float ride, float at)>();
        private static float wiggleUntil; private static ulong wiggler;   // every game: who is wiggling (0 = the figure in the ship)

        // at load: without InputUtils there is no key
        internal static void Init()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(SpiderCower.InputUtilsGuid)) { Plugin.Log.LogWarning("InputUtils is not installed: there is no key to pet Bob on your head with."); return; }
            MakeKey(); hasKey = true;
        }

        // (kept apart, so nothing touches InputUtils' types when it is not installed)
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void MakeKey() { HeadPetKeys.Instance = new HeadPetKeys(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Pressed() { return HeadPetKeys.Instance.Pet.WasPressedThisFrame(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Down() { return HeadPetKeys.Instance.Pet.IsPressed(); }

        // seconds the key is held to say "no" (JumpingSpiderManners.cs); let go sooner and it is a pet
        internal static float HoldForNo = 0.6f;
        private static float downSince = -1f;

        internal static bool Wiggling(ulong id) { return id == wiggler && Time.time < wiggleUntil; }

        // every frame: this game's own player
        internal static void Tick()
        {
            if (!hasKey) return;
            if (Pressed()) downSince = Time.time;
            if (downSince < 0f) return;
            bool no = Time.time - downSince >= HoldForNo;
            if (!no && Down()) return;
            downSince = -1f;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || me.isPlayerDead || me.isTypingChat || me.inTerminalMenu || me.quickMenuManager.isMenuOpen || Cocoon.IsCocooned(me)) return;
            if (no) SpiderManners.SayNo(me); else Press(me);
        }

        internal static void Press(PlayerControllerB me)
        {
            ulong id; float ride;
            if (!OnHeadOf(me, out id, out ride) && !Beside(me)) return;     // not on this head or close by: the key does nothing
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { Pet(me); return; }
            using (var w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
        }

        // is Bob on this player's head (as a creature on the moon, or going out of the airlock with them)?
        private static bool OnHeadOf(PlayerControllerB p, out ulong id, out float ride)
        {
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                if (a != null && !a.isEnemyDead && SpiderPet.Is(a) && a.OnHeadOf(p, out ride)) { id = a.NetworkObjectId; return true; }
            id = 0UL;
            ride = 0f;
            return SpiderPet.Named && Stowaway.OnHeadOf(p, out ride);     // (an unnamed stowaway rides out too)
        }

        // is Bob standing close by? (only the host knows if it is waiting to be petted for a catch)
        private static bool Beside(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                if (a != null && !a.isEnemyDead && SpiderPet.Is(a) && Vector3.Distance(p.transform.position, a.transform.position) < JumpingSpiderAI.PetReach) return true;
            return false;
        }

        // host
        private static void Pet(PlayerControllerB by)
        {
            ulong id; float ride;
            if (by == null || !by.isPlayerControlled || by.isPlayerDead || Cocoon.IsCocooned(by)) return;
            if (Time.time < readyAt || SpiderGrudge.Against(by)) return;
            JumpingSpiderAI showing = null;
            if (!OnHeadOf(by, out id, out ride))
            {
                showing = JumpingSpiderAI.ShowingNear(by.transform.position);      // waiting by a catch at their feet (JumpingSpiderCatch.cs)
                if (showing == null) return;
                id = showing.NetworkObjectId;
                showing.CatchPraised();
            }
            readyAt = Time.time + Again;
            SpiderManners.Praised(by);
            Wiggle(id);
            NetworkManager nm = NetworkManager.Singleton;
            if (nm.ConnectedClientsIds.Count > 1)
                using (var w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            if (showing == null)     // on their head: the same ride, or one too soon after, does not count again
            {
                (float ride, float at) last;
                if (counted.TryGetValue(by.playerClientId, out last) && (ride == last.ride || Time.time - last.at < JumpingSpiderAI.LatchRest)) return;
                counted[by.playerClientId] = (ride, Time.time);
            }
            SpiderFavourite.Petted(by, false);
            Net.Chat(by.playerUsername + " petted " + SpiderPet.Name + ". Good spider!");
            Plugin.Dbg("[HTD-HEADPET] " + by.playerUsername + " petted " + SpiderPet.Name + (showing == null ? " on their head." : " for its catch."));
        }

        private static void Wiggle(ulong id) { wiggler = id; wiggleUntil = Time.time + WiggleFor; }

        // to the host: "I pet the one on my head"; from the host: "it wiggles"
        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (StartOfRound.Instance == null) return;
                if (Net.IsHost)
                {
                    if (sender == NetworkManager.ServerClientId) return;      // our own "to all" comes back to us
                    Pet(Net.Player(Net.SlotOf(sender)));                      // the host goes by who sent it
                    return;
                }
                if (sender != NetworkManager.ServerClientId) return;
                ulong id; reader.ReadValueSafe(out id);
                Wiggle(id);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-HEADPET] message failed: " + e.Message); }
        }
    }

    internal sealed class HeadPetKeys : LcInputActions
    {
        internal static HeadPetKeys Instance;

        [InputAction("<Keyboard>/p", Name = "Pet Bob (on your head)")]
        public InputAction Pet { get; set; }
    }

    public partial class JumpingSpiderAI
    {
        // riding this player, and since when
        internal bool OnHeadOf(PlayerControllerB p, out float since) { since = moodAt; return mood == Mood.Latch && victim == p; }
    }

    internal static partial class Stowaway
    {
        // the fired ride (the figure drawn in the ship): on this player's head, and since when
        internal static bool OnHeadOf(PlayerControllerB p, out float ride)
        {
            ride = since;
            StartOfRound s = StartOfRound.Instance;
            return state == State.Ride && s != null && rider < s.allPlayerScripts.Length && s.allPlayerScripts[rider] == p;
        }
    }
}
