// A freshly freed (immune) player's eyes still hold a coil-head (Militus, 24 Dec).
// The coil-head only counts a gaze from a player who is PlayerIsTargetable, and SpiderTargetPatch answers "no" for immune players,
// so staring at one did nothing for the whole immunity. That rule is now skipped during the look check only. The look check is in
// SpringManAI.Update, but base.Update() in there also runs DoAIInterval, which picks targets and starts chases: the rule is back on
// for that. Touch damage is not part of Update, so it never sees the exemption. Cocooned players still do not count.
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class CoilLook
    {
        internal static bool Looking;       // true only while a coil-head is checking who looks at it

        // [HTD-COIL] test line: written when a coil-head stops or goes while someone is immune (owner's game only, debug logging).
        internal static void Report(SpringManAI coil)
        {
            if (Plugin.DebugLogging == null || !Plugin.DebugLogging.Value || StartOfRound.Instance == null) return;
            string immune = "";
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && Cocoon.IsImmune(p)) immune += " " + p.playerClientId;
            if (immune.Length == 0) return;
            PlayerControllerB target = coil.targetPlayer;
            Plugin.Dbg("[HTD-COIL] coil-head " + coil.NetworkObjectId + (coil.stoppingMovement ? " STOPS" : " GOES")
                + "; immune players:" + immune
                + "; chasing " + (target == null ? "nobody" : target.playerClientId + (Cocoon.IsImmune(target) ? " (IMMUNE, wrong)" : ""))
                + (coil.agent == null ? "" : "; agent radius " + coil.agent.radius.ToString("0.00") + ", avoidance "
                    + coil.agent.obstacleAvoidanceType + ", priority " + coil.agent.avoidancePriority
                    + ", speed " + coil.agent.speed.ToString("0.0")));
        }
    }

    [HarmonyPatch(typeof(SpringManAI), nameof(SpringManAI.Update))]
    internal static class CoilLookUpdatePatch
    {
        private static void Prefix(SpringManAI __instance, out bool __state)
        {
            __state = __instance.stoppingMovement;
            CoilLook.Looking = true;
        }

        private static void Finalizer(SpringManAI __instance, bool __state)
        {
            CoilLook.Looking = false;
            if (__instance.stoppingMovement != __state) CoilLook.Report(__instance);
        }
    }

    [HarmonyPatch(typeof(SpringManAI), nameof(SpringManAI.DoAIInterval))]
    internal static class CoilLookIntervalPatch
    {
        private static void Prefix(out bool __state)
        {
            __state = CoilLook.Looking;
            CoilLook.Looking = false;
        }

        private static void Finalizer(bool __state)
        {
            CoilLook.Looking = __state;
        }
    }
}
