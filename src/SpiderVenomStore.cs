// Venom build-up (setting [Venom] VenomBuildUp or [Difficulty] HardMode, both off by default): a bunker spider starts full, so its bite poisons, wraps and
// hangs as usual. After that it is spent for VenomRefillSeconds and its bite does VenomSpentBiteDamage and nothing else.
// The game's OnCollideWithPlayer is not run for it (SpiderAttackPatch), so neither its 90 nor another mod's number applies.
// Every game keeps its own times from the game's own hit message. The one thing that message cannot say is "this bite had
// no venom", so the biting game sends a mark just ahead of it (same connection, so it arrives first).
using System;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderVenomStore
    {
        internal const string Name = "HungToDry.VenomFull";
        private const byte DryBite = 0, GrabBite = 1, State = 2, FollowUp = 3, FollowUpEnd = 4;
        private const float MarkSeconds = 1f;   // how long a mark counts for the hit message that follows it (bites are over 1 s apart)

        private sealed class Sac
        {
            internal float Born = float.NegativeInfinity, LastVenom = float.NegativeInfinity;
            internal float DryAt = float.NegativeInfinity; internal int DryPlayer = -1;
        }

        private static readonly ConditionalWeakTable<SandSpiderAI, Sac> Sacs = new ConditionalWeakTable<SandSpiderAI, Sac>();
        private static Sac Of(SandSpiderAI s) { return Sacs.GetOrCreateValue(s); }

        // Set only while this game runs a spent spider's bite for a stalk grab: the grip's "no ordinary bite" rules step aside.
        internal static SandSpiderAI GrabBiting;

        // Hard mode is read here and never written into the other settings, so the host's own values are untouched and come
        // back the moment it is off. It never makes a spent bite lighter than the host's own number.
        private const int HardSpentBiteDamage = 90;   // the game's own spider bite
        internal static bool BuildsUp => Plugin.VenomBuildUp.Value || Plugin.HardMode.Value;
        internal static int SpentBiteDamage => Plugin.HardMode.Value ? Mathf.Max(HardSpentBiteDamage, Plugin.VenomSpentBiteDamage.Value) : Plugin.VenomSpentBiteDamage.Value;

        // This spider takes part at all: a bunker spider of this mod's that bites to poison.
        internal static bool Applies(SandSpiderAI s)
        {
            return s != null && BuildsUp && !PlainSpider.Is(s) && !Spiderling.Is(s) && !TarantulaSpider.Is(s) && !Trapdoor.Applies(s);
        }

        internal static bool Spent(SandSpiderAI s) { return Applies(s) && SecondsToFull(s) > 0f; }

        internal static float SecondsToFull(SandSpiderAI s)
        {
            Sac sac = Of(s);
            float refill = Mathf.Max(0f, Plugin.VenomRefillSeconds.Value);
            float empty = 1f - Mathf.Clamp01(Plugin.VenomStartPercent.Value / 100f);
            return Mathf.Max(0f, Mathf.Max(sac.Born + empty * refill, sac.LastVenom + refill) - Time.time);
        }

        internal static void VenomBite(SandSpiderAI s) { Of(s).LastVenom = Time.time; }

        // True if the hit on this player that just arrived from the game was marked as having no venom.
        internal static bool Marked(SandSpiderAI s, int playerId)
        {
            Sac sac = Of(s);
            return sac.DryPlayer == playerId && Time.time - sac.DryAt < MarkSeconds;
        }

        // A bite with no venom (a spent spider, or CrewBite's pick), on the bitten player's game. The game's hit message gives everyone the attack and its sound; the
        // mark sent just ahead of it says there was no venom.
        internal static void OrdinaryBite(SandSpiderAI s, PlayerControllerB me, int damage)
        {
            int playerId = (int)me.playerClientId;
            if (damage > 0) me.DamagePlayer(damage, true, true, CauseOfDeath.Mauling, 0);
            Send(DryBite, s.NetworkObjectId, playerId, 0f, 0f);
            s.HitPlayerServerRpc(playerId);
            Plugin.Log.LogInfo("[VENOMFULL] ordinary bite on player " + playerId + " for " + damage + ", venom full in " + SecondsToFull(s).ToString("0") + " s.");
        }

        private static void Mark(SandSpiderAI s, int playerId)
        {
            Sac sac = Of(s);
            sac.DryPlayer = playerId; sac.DryAt = Time.time;
        }

        // ---- messages ----
        // Host, to every game: the crew bite's second player (CrewFollowUp.cs; 'since' carries the first one's slot), and the end of it.
        internal static void SendFollowUp(SandSpiderAI s, int second, int first) { Send(FollowUp, s.NetworkObjectId, second, 0f, first); }
        internal static void SendFollowUpEnd(SandSpiderAI s, int why) { Send(FollowUpEnd, s.NetworkObjectId, why, 0f, 0f); }

        private static void Send(byte kind, ulong spider, int playerId, float age, float since, ulong? to = null)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(kind); w.WriteValueSafe(spider); w.WriteValueSafe(playerId); w.WriteValueSafe(age); w.WriteValueSafe(since);
                    if (to.HasValue) nm.CustomMessagingManager.SendNamedMessage(Name, to.Value, w);
                    else if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                    else nm.CustomMessagingManager.SendNamedMessage(Name, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e, "venom message"); }
        }

        // A player's body the spider carries that is not one of the mod's catches. The game picks up the body of whoever the
        // spider was chasing when they died, whatever killed them (a spent spider's own bite included).
        internal static bool Corpse(DeadBodyInfo held)
        {
            return held != null && HangHeight.IsPlayersBody(held) && !Cocoon.IsCatch(held);
        }

        // Outdoors, on every game, where the spider would hang what it carries: there is no ceiling, and OutdoorDrop only lets
        // go of the mod's own catches, so it would hold on to a corpse until its next chase. True = the body was one of those,
        // and has been let go. This does not depend on VenomBuildUp.
        internal static bool LetGoOfCorpse(SandSpiderAI s, ref DeadBodyInfo held)
        {
            if (!Corpse(held)) return false;
            held.attachedTo = null;
            held.attachedLimb = null;
            held.matchPositionExactly = false;
            held.canBeGrabbedBackByPlayers = true;
            held = null;
            if (s.IsOwner)
            {
                s.targetPlayer = null;   // still chasing them, it would pick the body straight up again
                s.SwitchToBehaviourState(0);
            }
            Plugin.Log.LogInfo("[VENOMFULL] no ceiling outdoors: the spider lets go of the dead body it carried.");
            return true;
        }

        // Spider owner: a spent spider's stalk grab. The damage can only be done by the victim's own game.
        internal static void AskGrabBite(SandSpiderAI s, int playerId) { Send(GrabBite, s.NetworkObjectId, playerId, 0f, 0f); }

        // Host, to a joining game: how old each spider is and how long ago it last used its venom.
        internal static void SendAllTo(ulong client)
        {
            if (!BuildsUp) return;
            foreach (SandSpiderAI s in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
            {
                if (s == null || s.NetworkObject == null || !s.NetworkObject.IsSpawned) continue;
                Sac sac = Of(s);
                Send(State, s.NetworkObjectId, -1, Time.time - sac.Born, Time.time - sac.LastVenom, client);
            }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                byte kind; ulong id; int playerId; float age, since;
                reader.ReadValueSafe(out kind); reader.ReadValueSafe(out id); reader.ReadValueSafe(out playerId);
                reader.ReadValueSafe(out age); reader.ReadValueSafe(out since);
                SandSpiderAI s = Net.Find<SandSpiderAI>(id, true);
                if (s == null) return;
                if (Net.JoinerToHost(sender))
                {
                    // a dry mark comes from the player who was bitten, a grab bite from the spider's owner; both go on to everyone
                    bool allowed = (kind == DryBite && Net.SlotOf(sender) == playerId) || (kind == GrabBite && s.OwnerClientId == sender);
                    if (allowed) Send(kind, id, playerId, age, since);
                    return;
                }
                if (kind == DryBite) Mark(s, playerId);
                else if (kind == GrabBite) BiteHeldPlayer(s, playerId);
                else if (kind == FollowUp && sender == Unity.Netcode.NetworkManager.ServerClientId) CrewFollowUp.Start(s, playerId, (int)since);
                else if (kind == FollowUpEnd && sender == Unity.Netcode.NetworkManager.ServerClientId) CrewFollowUp.End(s, playerId);
                else if (kind == State && sender == Unity.Netcode.NetworkManager.ServerClientId)
                {
                    Sac sac = Of(s);
                    sac.Born = Time.time - age; sac.LastVenom = Time.time - since;
                }
            }
            catch (Exception e) { CaughtLog.Once(e, "venom message read"); }
        }

        private static void BiteHeldPlayer(SandSpiderAI s, int playerId)
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || (int)me.playerClientId != playerId) return;
            int before = me.health;
            GrabBiting = s;
            try { s.OnCollideWithPlayer(me.GetComponent<Collider>()); }
            finally { GrabBiting = null; }
            Plugin.Log.LogInfo("[VENOMFULL] stalk grab by a spent spider: health " + before + " -> " + me.health + (me.isPlayerDead ? " (dead)" : "") + ".");
        }

        // The game hangs on the spot only while decidedChanceToHangBodyEarly is false, then sets it; only its own hang method
        // clears it, and outdoors that is skipped. So after one outdoor catch a corpse would go to the search for a wall,
        // and with no wall the spider would keep it. Cleared again for a corpse, so it reaches LetGoOfCorpse.
        [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
        private static class CorpseHangPatch
        {
            private static void Prefix(SandSpiderAI __instance)
            {
                try
                {
                    if (__instance.IsOwner && __instance.decidedChanceToHangBodyEarly && Corpse(__instance.currentlyHeldBody)
                        && !PlainSpider.Is(__instance) && !Trapdoor.Applies(__instance) && Cocoon.SpiderOutdoors(__instance))
                        __instance.decidedChanceToHangBodyEarly = false;
                }
                catch (Exception e) { CaughtLog.Once(e, "venom corpse"); }
            }
        }

        [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Start))]
        private static class BornPatch
        {
            private static void Postfix(SandSpiderAI __instance)
            {
                Of(__instance).Born = Time.time;
                __instance.gameObject.AddComponent<SpiderVenomDrip>().Spider = __instance;
            }
        }
    }
}
