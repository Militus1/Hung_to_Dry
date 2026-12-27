// Fair AI (TheFluff, plugin id GoldenKitten.FairAI) compatibility: turrets and wrapped players.
// Fair AI replaces the turret's whole Update with its own copy (so turrets can shoot monsters) and never runs the game's
// CheckForPlayersInLineOfSight / TurnTowardsTargetIfHasLOS, which is where HazardIgnorePatch makes a turret ignore a wrapped
// player's hidden body. With Fair AI installed those two patches never run, so the same two rules are put on Fair AI's own copies:
//   TurretAIPatch.CheckForPlayersInLOS  - a wrapped player is not seen (not detected, not hit)
//   TurretAIPatch.SetTargetToEnemyBody  - a turret already locked onto a player who gets wrapped treats them like a dead target:
//                                         no line of sight, so it gives up after its 2 s timer
// Fair AI's types are looked up by name (no reference to its DLL); without Fair AI nothing here does anything.
using System;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;

namespace SpiderCocoon
{
    internal static class FairAICompat
    {
        internal const string Guid = "GoldenKitten.FairAI";
        private static bool tried;

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Type t = pi.Instance.GetType().Assembly.GetType("TurretAIPatch", false);
                MethodInfo see = t != null ? AccessTools.Method(t, "CheckForPlayersInLOS") : null;
                MethodInfo aim = t != null ? AccessTools.Method(t, "SetTargetToEnemyBody") : null;
                if (see == null || see.ReturnType != typeof(PlayerControllerB))
                {
                    Plugin.Log.LogWarning("Fair AI found, but not its turret player check: with Fair AI installed a turret may still shoot at a wrapped player.");
                    return;
                }
                Harmony harmony = new Harmony("Militus.HungToDry.FairAI");
                harmony.Patch(see, postfix: new HarmonyMethod(typeof(HazardIgnorePatch), "TurretPostfix"));
                if (aim != null) harmony.Patch(aim, postfix: new HarmonyMethod(typeof(FairAICompat), nameof(AimPostfix)));
                else Plugin.Log.LogWarning("Fair AI found, but not its turret aim code: a turret locked onto a player who gets wrapped may keep aiming at them.");
                Plugin.Log.LogInfo("Fair AI found: its turrets ignore wrapped players.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Fair AI turret patch failed: " + e.Message); Problems.Report("Fair AI turret support"); }
        }

        // Fair AI's SetTargetToEnemyBody(ref Turret) sets targetingDeadPlayer false for a living player target every frame, on every
        // game. Straight after it: a wrapped target counts as a dead one (same as HazardIgnorePatch.TurretLosPrefix on the game's own code).
        private static void AimPostfix(ref Turret __0)
        {
            try
            {
                Turret t = __0;
                if (t != null && t.targetPlayerWithRotation != null && Cocoon.IsCocooned(t.targetPlayerWithRotation)) t.targetingDeadPlayer = true;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }

    // A Prefix, not a Postfix: Fair AI has a Postfix of its own on this method, and if that one throws (seen in a test: it could not
    // save its config file) a later Postfix is never reached.
    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class FairAICompatStartPatch
    {
        private static void Prefix() { FairAICompat.Apply(); SpiderPositionFixCompat.Apply(); NaturalSelectionCompat.Apply(); ArachnophiliaCompat.Apply(); TrueTerrorCompat.Apply(); CeilingLurkersCompat.Apply(); ArachnophiliaCompat.RoundEnd(); }
    }

    // Only turrets kill with gunshots (a Nutcracker's shotgun only damages, see WrappedNoShotPatch). The game's turret is already
    // stopped earlier, at its player check; this covers any mod that runs turret code of its own, such as Fair AI, which kills
    // outright at 50 health or less.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.KillPlayer))]
    internal static class WrappedNoGunshotKillPatch
    {
        private static bool Prefix(PlayerControllerB __instance, CauseOfDeath causeOfDeath, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            try
            {
                if (causeOfDeath == CauseOfDeath.Gunshots && Cocoon.IsCocooned(__instance))
                {
                    Plugin.Verbose("A gunshot kill reached a wrapped player's hidden body: ignored.");
                    return false;
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            return true;
        }
    }
}
