// Diversity (Chaos.Diversity): its Walker (LongBoiAI) and Watcher (WatcherAI) do not know about cocoons. A wrapped player is
// alive and controlled, so the Walker could haunt them and carry their hidden body off to its stairs, both could hurt or kill
// them, and the Watcher could grab them. Here wrapped and just-freed players are left out. Patched by name and only when
// Diversity is loaded; without it nothing happens. Written against Diversity 4.0.0's signatures.
using System;
using System.Collections.Generic;
using System.Reflection;
using OpCodes = System.Reflection.Emit.OpCodes;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class DiversityCompat
    {
        private const string Guid = "Chaos.Diversity";
        private static bool tried;
        private static bool sweeping;   // inside a Diversity attack that hits everyone nearby

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Assembly a = pi.Instance.GetType().Assembly;
                Harmony harmony = new Harmony("Militus.HungToDry.Diversity");
                Type walker = a.GetType("DiversityRemastered.Monsters.LongBoiAI", false) ?? AccessTools.TypeByName("DiversityRemastered.Monsters.LongBoiAI");
                Type watcher = a.GetType("DiversityRemastered.Monsters.WatcherAI", false) ?? AccessTools.TypeByName("DiversityRemastered.Monsters.WatcherAI");

                int done = 0;
                done += Patch(harmony, walker, "TargetPlayer", transpiler: nameof(TargetTranspiler));
                done += Patch(harmony, walker, "OnCollideWithPlayer", prefix: nameof(TouchPrefix));
                done += Patch(harmony, walker, "BashDoor", prefix: nameof(SweepStart), finalizer: nameof(SweepEnd));
                done += Patch(harmony, watcher, "OnPlayerCollide", prefix: nameof(GrabPrefix));
                done += Patch(harmony, watcher, "Slam", prefix: nameof(SweepStart), finalizer: nameof(SweepEnd));
                if (done == 5) Plugin.Log.LogInfo("Diversity found: its Walker and Watcher leave wrapped players alone.");
                else Warn("Diversity found, but not all of it could be guarded (" + done + " of 5): its Walker or Watcher may get at a wrapped player.");
            }
            catch (Exception e) { Warn("Diversity patch failed: " + e.Message); }
        }

        private static int Patch(Harmony harmony, Type type, string name, string prefix = null, string transpiler = null, string finalizer = null)
        {
            try
            {
                MethodInfo target = type != null ? AccessTools.Method(type, name) : null;
                if (target == null) return 0;
                harmony.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(DiversityCompat), prefix) : null,
                    transpiler: transpiler != null ? new HarmonyMethod(typeof(DiversityCompat), transpiler) : null,
                    finalizer: finalizer != null ? new HarmonyMethod(typeof(DiversityCompat), finalizer) : null);
                return 1;
            }
            catch (Exception e) { Warn("Diversity: could not patch " + name + ": " + e.Message); return 0; }
        }

        // through SafeStart, so it is also shown to the player once the problem messages are in
        private static void Warn(string message) { SafeStart.Warn("Diversity support", message); }

        private static bool Spared(PlayerControllerB p)
        {
            return p != null && (Cocoon.IsCocooned(p) || Cocoon.IsImmune(p));
        }

        // replaces the player.isPlayerControlled read in the Walker's target pick (same stack: takes the player, gives a bool)
        private static bool Fair(PlayerControllerB p) { return p.isPlayerControlled && !Spared(p); }

        private static IEnumerable<CodeInstruction> TargetTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int n = 0;
            foreach (CodeInstruction ci in list)
            {
                FieldInfo f = ci.operand as FieldInfo;
                if (ci.opcode == OpCodes.Ldfld && f != null && f.DeclaringType == typeof(PlayerControllerB) && f.Name == nameof(PlayerControllerB.isPlayerControlled))
                {
                    ci.opcode = OpCodes.Call; ci.operand = AccessTools.Method(typeof(DiversityCompat), nameof(Fair));
                    n++;
                }
            }
            if (n != 1) Warn("Diversity: expected 1 isPlayerControlled read in the Walker's target pick, found " + n + ".");
            return list;
        }

        private static bool TouchPrefix(Collider __0)
        {
            return __0 == null || !Spared(__0.GetComponent<PlayerControllerB>());
        }

        private static bool GrabPrefix(PlayerControllerB __0) { return !Spared(__0); }

        private static void SweepStart() { sweeping = true; }

        // a finalizer, so the flag is cleared even if the mod's method throws
        private static void SweepEnd() { sweeping = false; }

        // false = skip the game's damage or death for this player
        internal static bool Harm(PlayerControllerB p) { return !sweeping || !Spared(p); }
    }

    // Always in place, but they only ever act during one of Diversity's area attacks.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.KillPlayer))]
    internal static class DiversityNoKillPatch
    {
        private static bool Prefix(PlayerControllerB __instance) { return DiversityCompat.Harm(__instance); }
    }

    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.DamagePlayer))]
    internal static class DiversityNoDamagePatch
    {
        private static bool Prefix(PlayerControllerB __instance) { return DiversityCompat.Harm(__instance); }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class DiversityCompatStartPatch
    {
        private static void Prefix() { DiversityCompat.Apply(); }
    }
}
