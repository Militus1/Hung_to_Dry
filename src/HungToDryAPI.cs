using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using SpiderCocoon;
using UnityEngine;

namespace HungToDry
{
    // The public face of Hung to Dry for other mods. Everything here is a promise: names and meanings stay as they are,
    // and new things are only ever added (ApiVersion goes up when they are). Inside, it only calls our own code, so the
    // rest of the mod can be renamed freely. See API.md for how another mod uses it as a soft dependency.
    /// <summary>
    /// Hung to Dry's public API for other mods (see API.md in the Hung to Dry repository).
    /// Good practice for mods using Hung to Dry, kindly asked:
    /// 1. Use this class rather than reflection on Hung to Dry's internal classes and fields: those can change in any version, this class will not.
    /// 2. For the game's own private members, use a publicizer (BepInEx.AssemblyPublicizer), not System.Reflection.
    /// 3. Put Update, OnDestroy and other per-frame or teardown logic on your own MonoBehaviour, never on your BaseUnityPlugin class
    ///    (Thunderstore Code of Conduct rule 3-B: the plugin's GameObject can be destroyed after loading).
    /// </summary>
    public static partial class HungToDryAPI
    {
        /// <summary>Hung to Dry's BepInEx GUID, for [BepInDependency(..., SoftDependency)] and Chainloader checks.</summary>
        public const string PluginGuid = "Militus.HungToDry";

        /// <summary>Goes up by one whenever something is added to this API. 1 = the first version, 2 = added Jumper, 3 = added Tarantula.</summary>
        public const int ApiVersion = 3;

        // ---------------- Queries (true on every player's game) ----------------

        /// <summary>The player is alive and wrapped in a cocoon: being carried, hanging, lying where a spider dropped them, or buried. A player collapsed by a tarantula's venom counts too, though no web is on them.</summary>
        public static bool IsWrapped(PlayerControllerB player) { return Live(player) != null; }

        /// <summary>The player's cocoon is hanging up (their death timer is running).</summary>
        public static bool IsHung(PlayerControllerB player) { CocoonState s = Live(player); return s != null && s.Hung; }

        /// <summary>A trapdoor spider dragged the wrapped player underground. Teammates dig them out at the cocoon position.</summary>
        public static bool IsBuried(PlayerControllerB player) { CocoonState s = Live(player); return s != null && s.Buried; }

        /// <summary>A spider dropped the wrapped player (it was hit while carrying them): they lie on the ground, not hung.</summary>
        public static bool IsOnGround(PlayerControllerB player) { return Cocoon.LyingOnGround(Live(player)); }

        /// <summary>The player died in the cocoon, but it still hangs there unopened (setting "dead stay hanging" or a mask trap).</summary>
        public static bool IsDormant(PlayerControllerB player)
        {
            CocoonState s;
            return player != null && Cocoon.Dormants.TryGetValue((int)player.playerClientId, out s) && s.Player == player;
        }

        /// <summary>Where the player's cocoon is (the body's chest, or the dig spot if buried); null if they have no cocoon.</summary>
        public static Vector3? GetCocoonPosition(PlayerControllerB player)
        {
            CocoonState s = Live(player);
            if (s == null && IsDormant(player)) s = Cocoon.Dormants[(int)player.playerClientId];
            if (s == null) return null;
            if (s.Buried) return s.DigSpot;
            DeadBodyInfo body = s.Player.deadBody;
            if (body != null && body.bodyParts != null && body.bodyParts.Length > 6 && body.bodyParts[6] != null) return body.bodyParts[6].position;
            return s.Player.transform.position;
        }

        /// <summary>Every player who is wrapped right now (alive, see IsWrapped). A new list each call.</summary>
        public static List<PlayerControllerB> GetWrappedPlayers()
        {
            List<PlayerControllerB> list = new List<PlayerControllerB>();
            foreach (CocoonState s in Cocoon.ActiveStates.Values)
                if (s.Player != null && !s.Player.isPlayerDead && !s.Dormant) list.Add(s.Player);
            return list;
        }

        // ---------------- Actions ----------------

        /// <summary>
        /// Cuts the player's cocoon down (or digs them out, or opens a dormant cocoon), exactly as a teammate holding the cut-down key does.
        /// It goes through the host, which checks it the same way as a player's own cut-down: from a joiner's game it is only
        /// carried out if the cocoon is that joiner's own, held by a spider that game owns, or close to that joiner's player.
        /// The host itself may cut any cocoon. A mask-trapped cocoon springs its Masked instead, as usual.
        /// Returns false when there is nothing to cut or no network session; true means the request was sent, not that it passed.
        /// </summary>
        public static bool CutDown(PlayerControllerB player)
        {
            if (player == null || (Live(player) == null && !IsDormant(player))) return false;
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return false;
            CocoonNet.RequestRelease((int)player.playerClientId, true);
            return true;
        }

        // ---------------- Events (raised on every player's game, from the main thread) ----------------

        /// <summary>A player was wrapped in a cocoon.</summary>
        public static event Action<PlayerControllerB> OnWrapped;
        /// <summary>A wrapped player's cocoon was hung up.</summary>
        public static event Action<PlayerControllerB> OnHung;
        /// <summary>A wrapped player got out alive: cut down, dug out, struggled free, or recovered because no spider came for them.</summary>
        public static event Action<PlayerControllerB> OnCutDown;
        /// <summary>A wrapped player died in their cocoon.</summary>
        public static event Action<PlayerControllerB> OnCocoonDied;

        // What we last saw for each wrapped player, so the events fire once per change. Compared once a frame (from
        // CocoonRunner) instead of hooking every place the cocoon code changes, so one list of rules covers all the ways in and out.
        private sealed class Seen { public PlayerControllerB Player; public bool Hung; public bool Died; }
        private static readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        private static readonly List<int> gone = new List<int>();

        internal static void Tick()
        {
            Jumper.Tick();
            Tarantula.Tick();
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) { seen.Clear(); return; } // out of a lobby: nothing carries over

            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                PlayerControllerB p = kv.Value.Player;
                if (p == null) continue;
                Seen w;
                if (!seen.TryGetValue(kv.Key, out w) || w.Player != p)
                {
                    if (p.isPlayerDead) continue; // a dead body still being tidied up, not a new wrap
                    w = new Seen { Player = p };
                    seen[kv.Key] = w;
                    Raise(OnWrapped, p, "OnWrapped");
                }
                if (!w.Hung && kv.Value.Hung && !p.isPlayerDead) { w.Hung = true; Raise(OnHung, p, "OnHung"); }
                if (!w.Died && p.isPlayerDead) { w.Died = true; Raise(OnCocoonDied, p, "OnCocoonDied"); }
            }

            gone.Clear();
            foreach (KeyValuePair<int, Seen> kv in seen)
            {
                CocoonState s;
                if (Cocoon.ActiveStates.TryGetValue(kv.Key, out s) && s.Player == kv.Value.Player) continue;
                gone.Add(kv.Key);
                PlayerControllerB p = kv.Value.Player;
                if (kv.Value.Died || p == null) continue;
                if (p.isPlayerDead || (Cocoon.Dormants.TryGetValue(kv.Key, out s) && s.Player == p)) { Raise(OnCocoonDied, p, "OnCocoonDied"); continue; }
                if (p.isPlayerControlled) Raise(OnCutDown, p, "OnCutDown"); // (not controlled = left the game: no event)
            }
            foreach (int id in gone) seen.Remove(id);
        }

        // The living cocoon of this player, or null.
        private static CocoonState Live(PlayerControllerB player)
        {
            CocoonState s;
            if (player == null || player.isPlayerDead) return null;
            if (!Cocoon.ActiveStates.TryGetValue((int)player.playerClientId, out s) || s.Player != player || s.Dormant) return null;
            return s;
        }

        // One listener that throws must not stop the others, or our own frame.
        private static void Raise<T1, T2>(Action<T1, T2> ev, T1 a, T2 b, string name)
        {
            if (ev == null) return;
            foreach (Delegate d in ev.GetInvocationList())
            {
                try { ((Action<T1, T2>)d)(a, b); }
                catch (Exception e) { Plugin.Log.LogWarning("A listener of HungToDryAPI." + name + " threw: " + e); }
            }
        }

        private static void Raise<T>(Action<T> ev, T arg, string name)
        {
            if (ev == null) return;
            foreach (Delegate d in ev.GetInvocationList())
            {
                try { ((Action<T>)d)(arg); }
                catch (Exception e) { Plugin.Log.LogWarning("A listener of HungToDryAPI." + name + " threw: " + e); }
            }
        }
    }
}
