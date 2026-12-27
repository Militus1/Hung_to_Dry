// A wrapped player is still alive and controlled, and their real body stands hidden near the cocoon. Several of the game's monsters
// loop over every player and ask "is this one controlled (and alive)?" to decide whether someone is about, without going through
// the targeting checks the mod already patches (PlayerIsTargetable, GetClosestPlayer, CheckLineOfSightForPlayer). In these loops a
// wrapped player now counts as not there (Militus, 6 Dec):
//   Kidnapper fox (BushWolfEnemy.Update): a hidden body "looking at" the fox no longer counts as being watched by a player.
//   Jester (JesterAI.Update): a wrapped player inside no longer stops the Jester winding down when nobody else is inside.
//   Masked (MaskedPlayerEnemy.DoAIInterval): a wrapped player inside no longer keeps a Masked inside when nobody else is.
//   Old Bird (RadMechAI.AttemptGrabIfClose): a hidden body within 5.2 m no longer makes it stop and wait to grab.
//   Stingray (StingrayAI.Update / DoAIInterval): a hidden body within 9 m no longer speeds its spit timer or keeps it in place.
// Each of those loops reads allPlayerScripts[i].isPlayerControlled; that read (and only reads of an array element, so nothing else in
// the method) becomes ControlledAndFree. The counts are checked so a game update that changes the code shows up in the log.
using System;
using System.Collections.Generic;
using System.Reflection;
using OpCodes = System.Reflection.Emit.OpCodes;
using GameNetcodeStuff;
using HarmonyLib;

namespace SpiderCocoon
{
    [HarmonyPatch]
    internal static class NearbyWrappedPatch
    {
        private static readonly FieldInfo Controlled = AccessTools.Field(typeof(PlayerControllerB), nameof(PlayerControllerB.isPlayerControlled));
        private static readonly MethodInfo Helper = AccessTools.Method(typeof(NearbyWrappedPatch), nameof(ControlledAndFree));

        // method -> how many allPlayerScripts[i].isPlayerControlled reads it has (game v73+ code, checked 6 Dec)
        private static readonly Dictionary<MethodBase, int> Expected = new Dictionary<MethodBase, int>();

        private static IEnumerable<MethodBase> TargetMethods()
        {
            Add(typeof(BushWolfEnemy), "Update", 2);
            Add(typeof(JesterAI), "Update", 1);
            Add(typeof(MaskedPlayerEnemy), "DoAIInterval", 1);
            Add(typeof(RadMechAI), "AttemptGrabIfClose", 1);
            Add(typeof(StingrayAI), "Update", 1);
            Add(typeof(StingrayAI), "DoAIInterval", 1);
            return Expected.Keys;
        }

        private static void Add(Type t, string name, int count)
        {
            MethodInfo m = AccessTools.DeclaredMethod(t, name);
            if (m != null) Expected[m] = count;
            else SafeStart.Warn("nearby check " + t.Name + "." + name, "Wrapped players vs " + t.Name + "." + name + ": method not found, not patched.");
        }

        internal static bool ControlledAndFree(PlayerControllerB p)
        {
            if (!p.isPlayerControlled) return false;
            try { return !Cocoon.IsCocooned(p); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int n = 0;
            for (int i = 1; i < list.Count; i++)
            {
                // allPlayerScripts[i].isPlayerControlled: the array read, then the field read (Harmony's own check), which becomes ControlledAndFree
                if (list[i].LoadsField(Controlled) && list[i - 1].opcode == OpCodes.Ldelem_Ref)
                {
                    list[i].opcode = OpCodes.Call; list[i].operand = Helper;   // same stack: takes the player, gives a bool; labels kept
                    n++;
                }
            }
            int want;
            string where = __originalMethod.DeclaringType.Name + "." + __originalMethod.Name;
            if (Expected.TryGetValue(__originalMethod, out want) && n == want) Plugin.Dbg(where + ": wrapped players no longer count as players nearby.");
            else SafeStart.Warn("nearby check " + where, where + ": expected " + want + " player check(s), changed " + n + "; a wrapped player may still count as nearby there.");
            return list;
        }
    }
}
