using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    // The game only starts a chase from a touched web when the player is within 25 m of the spider's nest or 15 m of the spider
    // (SandSpiderAI.TriggerChaseWithPlayer), so a far web did nothing. A web touch now starts the chase at any distance.
    // Its other conditions stay: a walkable path to the player, and a spider carrying a spooled body keeps to that.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.PlayerTripWebClientRpc))]
    internal static class WebTouchChasePatch
    {
        // Before the [WEBTOUCH] log line, so that shows what came of the touch.
        [HarmonyPriority(Priority.High)]
        private static void Postfix(SandSpiderAI __instance, int trapID, int playerNum)
        {
            try
            {
                SandSpiderAI s = __instance;
                if (!s.IsOwner || s.isEnemyDead || PlainSpider.Is(s) || Spiderling.Is(s)) return;
                if (s.currentBehaviourStateIndex == 2 && !s.watchFromDistance) return;
                if (s.currentBehaviourStateIndex == 1 && s.currentlyHeldBody != null && s.spooledPlayerBody) return;
                PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                if (trapID >= s.webTraps.Count || playerNum < 0 || playerNum >= players.Length) return;
                PlayerControllerB p = players[playerNum];
                if (!p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p) || Cocoon.IsImmune(p)) return;
                if (s.PathIsIntersectedByLineOfSight(p.transform.position, false, false, false)) return;
                s.watchFromDistance = false;
                s.targetPlayer = p;
                s.chaseTimer = Plugin.GameChaseSeconds;
                s.SwitchToBehaviourState(2);
                Plugin.Verbose("[WEBTOUCH] spider " + s.NetworkObjectId + " chases player " + playerNum + " from a web beyond the game's distance limits.");
            }
            catch (System.Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }
}
