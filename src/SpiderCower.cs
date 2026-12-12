// Acting scared: a key of its own (InputUtils, rebindable) makes you duck and throw your hands up. The duck is the game's own crouch,
// which it already shares; the hands are the game's own hands-on-the-wall pose, started on every game from a message that goes to the
// host and on to everyone. Bob's door ambush (JumpingSpiderAmbush.cs) looks for it.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using LethalCompanyInputUtils.Api;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpiderCocoon
{
    internal static class SpiderCower
    {
        internal const string Name = "HungToDry.Cower";
        internal const string InputUtilsGuid = "com.rune580.LethalCompanyInputUtils";

        // seconds, live with the kit: 'set SpiderCower.Seconds 3'
        internal static float Seconds = 2f;

        private static readonly Dictionary<ulong, float> Started = new Dictionary<ulong, float>();   // player -> when (this game's clock)
        private static bool ducked, hasKey;

        // at load: without InputUtils there is no key, so nobody on this game can act scared
        internal static void Init()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(InputUtilsGuid)) { Plugin.Log.LogWarning("InputUtils is not installed: there is no key to act scared with."); return; }
            MakeKey(); hasKey = true;
        }

        // (kept apart, so nothing touches InputUtils' types when it is not installed)
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void MakeKey() { CowerKeys.Instance = new CowerKeys(); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Pressed() { return CowerKeys.Instance.Cower.triggered; }

        // when this player last started to cower (long ago if never)
        internal static float StartedAt(PlayerControllerB p)
        {
            float t; return p != null && Started.TryGetValue(p.playerClientId, out t) ? t : -999f;
        }

        // the on-screen prompt for this game's own player, with whatever key they have it on (keyboard or controller)
        internal static void Prompt()
        {
            if (!hasKey || HUDManager.Instance == null) return;
            string key = KeyName(StartOfRound.Instance.localPlayerUsingController);
            HUDManager.Instance.DisplayTip(SpiderPet.Name + " got you!", key != null ? "Press [" + key + "] to act scared." : "Set a key for \"Act scared\" in the controls settings.", true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string KeyName(bool pad)
        {
            foreach (InputBinding b in CowerKeys.Instance.Cower.bindings)
            {
                string path = b.effectivePath;
                if (!string.IsNullOrEmpty(path) && (pad ? path.StartsWith("<Gamepad>") : path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>")))
                    return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            }
            return null;
        }

        private static bool Cowering(PlayerControllerB p) { float since = Time.time - StartedAt(p); return since >= 0f && since < Seconds; }

        private static bool CanCower(PlayerControllerB p)
        {
            return p.isPlayerControlled && !p.isPlayerDead && !p.isTypingChat && !p.inTerminalMenu && !p.quickMenuManager.isMenuOpen
                && !p.inSpecialInteractAnimation && !p.isClimbingLadder && !p.isJumping && !Cocoon.IsCocooned(p) && !Cowering(p);
        }

        // every frame: this game's own player
        internal static void Tick()
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            if (ducked && !Cowering(me)) { ducked = false; if (me.isCrouching && !me.isPlayerDead) me.Crouch(false); }
            if (hasKey && Pressed()) Cower(me);
        }

        internal static void Cower(PlayerControllerB me)
        {
            if (me == null || !CanCower(me)) return;
            Mark(me);
            if (!me.isCrouching) { me.Crouch(true); ducked = me.isCrouching; }
            HUDManager.Instance.ShakeCamera(ScreenShakeType.Small);
            Plugin.Dbg("Cower: " + me.playerUsername + " acts scared.");
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) Tell(me.playerClientId, nm.LocalClientId);
            else Send(me.playerClientId, NetworkManager.ServerClientId);
        }

        private static void Send(ulong player, ulong to)
        {
            using (var w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(player);
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(Name, to, w);
            }
        }

        // host -> every other game but the one it came from
        private static void Tell(ulong player, ulong from)
        {
            NetworkManager nm = NetworkManager.Singleton;
            foreach (ulong id in nm.ConnectedClientsIds) if (id != nm.LocalClientId && id != from) Send(player, id);
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                ulong player; reader.ReadValueSafe(out player);
                NetworkManager nm = NetworkManager.Singleton;
                if (nm.IsServer)
                {
                    // the host goes by who sent it, not by what the message says
                    foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                        if (p != null && p.isPlayerControlled && p.actualClientId == sender)
                        {
                            Mark(p); Tell(p.playerClientId, sender);
                            Plugin.Dbg("Cower: " + p.playerUsername + " acts scared.");
                            return;
                        }
                }
                else Mark(StartOfRound.Instance.allPlayerScripts[player]);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Cower message failed: " + e.Message); }
        }

        // this game's note of it, and the hands up: the game holds its hands-on-the-wall pose while doingUpperBodyEmote runs, on every player
        private static void Mark(PlayerControllerB p)
        {
            Started[p.playerClientId] = Time.time;
            if (!p.twoHanded) p.doingUpperBodyEmote = Seconds;
        }
    }

    internal sealed class CowerKeys : LcInputActions
    {
        internal static CowerKeys Instance;

        [InputAction("<Keyboard>/x", Name = "Act scared (cower)")]
        public InputAction Cower { get; set; }
    }
}
