// The Ghost Girl (DressGirlAI) haunts one player and only picks another when that player is no longer controlled (dead). A wrapped
// player is still alive, so she kept haunting them: staring at their hidden body, chasing it, flickering the lights and tripping the
// breaker (she could not kill them: wrapped and freshly freed players are not targetable). Matthew's choice (6 Dec): she pauses while
// her player is wrapped and carries on haunting the same player once they are freed. Switching to someone else could be abused.
// Her haunt runs on the haunted player's own game (the game hands her to them), so the pause runs there: any stare or chase in
// progress ends the way the game itself ends one, and her haunt timer is held at 0 so she does not start a new one.
using System;
using System.Collections.Generic;
using HarmonyLib;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(DressGirlAI), nameof(DressGirlAI.Update))]
    internal static class GhostGirlPausePatch
    {
        private static readonly HashSet<int> Paused = new HashSet<int>();

        private static void Prefix(DressGirlAI __instance)
        {
            try
            {
                DressGirlAI g = __instance;
                if (g == null || g.isEnemyDead || !g.IsOwner || g.hauntingPlayer == null) return;
                if (GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController != g.hauntingPlayer) return;
                int id = g.GetInstanceID();
                if (!Cocoon.IsCocooned(g.hauntingPlayer))
                {
                    if (Paused.Remove(id)) Plugin.Log.LogInfo("Ghost Girl: player " + g.hauntingPlayer.playerClientId + " is free again, her haunt carries on.");
                    return;
                }
                if (Paused.Add(id)) Plugin.Log.LogInfo("Ghost Girl: player " + g.hauntingPlayer.playerClientId + " is wrapped, her haunt is paused until they are freed.");
                if (g.currentBehaviourStateIndex == 1) g.StopChasing();
                if (g.staringInHaunt || g.disappearingFromStare)
                {
                    if (g.disappearOnDelayCoroutine != null) { g.StopCoroutine(g.disappearOnDelayCoroutine); g.disappearOnDelayCoroutine = null; }
                    g.DisappearDuringHaunt();
                    g.creatureVoice.Stop();
                }
                g.timer = 0f;
            }
            catch (Exception e) { Plugin.Dbg("Ghost Girl pause failed: " + e.Message); }
        }
    }
}
