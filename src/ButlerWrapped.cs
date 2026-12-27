// The Butler stays passive while it can see more than one player (ButlerEnemyAI.CheckLOS counts every player that is alive and
// controlled and whose head it can see, then keeps them "seen" for a few seconds). A wrapped player is alive and controlled, and
// their real body stands hidden near the cocoon, so the Butler counted them: a lone player next to a cocoon was never murdered,
// and the Butler could even pick the hidden body as the player it watches. Here a wrapped player counts as dead for that check
// only: the Butler forgets them (CheckLOS clears seenPlayers for anyone it skips) and they count again once freed.
// CheckLOS runs on the Butler's owner; Cocoon.IsCocooned is known on every game, so it is right whoever owns it.
using System;
using System.Collections.Generic;
using System.Reflection;
using OpCodes = System.Reflection.Emit.OpCodes;
using GameNetcodeStuff;
using HarmonyLib;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(ButlerEnemyAI), nameof(ButlerEnemyAI.CheckLOS))]
    internal static class ButlerIgnoreWrappedPatch
    {
        private static readonly FieldInfo DeadField = AccessTools.Field(typeof(PlayerControllerB), nameof(PlayerControllerB.isPlayerDead));
        private static readonly MethodInfo Helper = AccessTools.Method(typeof(ButlerIgnoreWrappedPatch), nameof(DeadOrWrapped));

        // replaces the player.isPlayerDead read in CheckLOS (same stack: takes the player, gives a bool)
        internal static bool DeadOrWrapped(PlayerControllerB p)
        {
            if (p.isPlayerDead) return true;
            try { return Cocoon.IsCocooned(p); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return false; }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int n = 0;
            foreach (CodeInstruction ci in list)
            {
                if (ci.LoadsField(DeadField))   // Harmony's own check for "reads this field"
                {
                    ci.opcode = OpCodes.Call; ci.operand = Helper;   // changed in place: labels and blocks on the instruction are kept
                    n++;
                }
            }
            if (n == 1) Plugin.Dbg("Butler: a wrapped player no longer counts as a player it can see.");
            else SafeStart.Warn("Butler player check", "Butler player check: expected 1 isPlayerDead read in CheckLOS, found " + n + (n == 0 ? "; a wrapped player may still keep a Butler passive." : "; all were changed."));
            return list;
        }
    }
}
