// Other mods' stunners vs our spiders. Their types are looked up by name (no reference to their DLLs); without them nothing here
// does anything. Setting: ZapModsSpareJumpers (jumping spiders, Bob included). A trapdoor spider hidden in its burrow needs nothing:
// both mods aim at points on its model, which sinks 2.2 m into the ground with it, so the ground blocks their line of sight (tested 9 Dec).
//   Ship Turret (lukecripwalker, daniel.lethalcompany.shipturret): every target (auto-fire, manual shots, splash, spotlight dazzle)
//     comes from one list, Host.Outdoor(): we filter it.
//   Utility Drone (achachala, achachala.utilitydrone): its zap gun turns every creature into a target through
//     DroneZapGun.Resolve (lock-on, autopilot guard, chain arcs, the beam it is holding) and DroneZapGun.FromHit (where the pilot aims):
//     for a spared creature both answer "nothing to zap".
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class ZapModsCompat
    {
        internal const string TurretGuid = "daniel.lethalcompany.shipturret";
        internal const string DroneGuid = "achachala.utilitydrone";
        private static bool tried;

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            Harmony harmony = new Harmony("Militus.HungToDry.ZapMods");
            try
            {
                Assembly a = Asm(TurretGuid);
                if (a != null)
                {
                    Type host = a.GetType("ShipTurret.Host", false);
                    MethodInfo outdoor = host != null ? AccessTools.Method(host, "Outdoor") : null;
                    if (outdoor != null && outdoor.ReturnType == typeof(IEnumerable<EnemyAI>))
                    {
                        harmony.Patch(outdoor, postfix: new HarmonyMethod(typeof(ZapModsCompat), nameof(OutdoorPostfix)));
                        Plugin.Log.LogInfo("Ship Turret found: its roof stunner leaves out the spiders our settings spare.");
                    }
                    else Plugin.Log.LogWarning("Ship Turret found, but not its target list: its roof stunner may still zap jumping spiders.");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Ship Turret patch failed: " + e.Message); Problems.Report("Ship Turret support"); }
            try
            {
                Assembly a = Asm(DroneGuid);
                if (a != null)
                {
                    Type gun = a.GetType("UtilityDrone.DroneZapGun", false);
                    MethodInfo resolve = gun != null ? AccessTools.Method(gun, "Resolve") : null;
                    MethodInfo fromHit = gun != null ? AccessTools.Method(gun, "FromHit") : null;
                    if (resolve != null && fromHit != null && resolve.ReturnType == typeof(IShockableWithGun) && fromHit.ReturnType == typeof(IShockableWithGun))
                    {
                        HarmonyMethod post = new HarmonyMethod(typeof(ZapModsCompat), nameof(ShockablePostfix));
                        if (SafeStart.Group("Utility Drone zap gun", ref PatchGroup.DroneZap, () =>
                        {
                            harmony.Patch(resolve, postfix: post);
                            harmony.Patch(fromHit, postfix: post);
                        })) Plugin.Log.LogInfo("Utility Drone found: its zap gun leaves out the spiders our settings spare.");
                    }
                    else Plugin.Log.LogWarning("Utility Drone found, but not its zap gun targeting: the drone may still zap jumping spiders.");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Utility Drone patch failed: " + e.Message); Problems.Report("Utility Drone support"); }
        }

        private static Assembly Asm(string guid)
        {
            BepInEx.PluginInfo pi;
            return BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out pi) && pi != null && pi.Instance != null ? pi.Instance.GetType().Assembly : null;
        }

        private static void OutdoorPostfix(ref IEnumerable<EnemyAI> __result)
        {
            if (__result != null) __result = Without(__result);
        }

        private static IEnumerable<EnemyAI> Without(IEnumerable<EnemyAI> all)
        {
            foreach (EnemyAI e in all)
                if (!Spared(e)) yield return e;
        }

        private static void ShockablePostfix(ref IShockableWithGun __result)
        {
            if (!PatchGroup.DroneZap) return;
            try
            {
                if (__result == null) return;
                EnemyAICollisionDetect d = __result as EnemyAICollisionDetect;
                EnemyAI e = d != null ? d.mainScript : (__result as Component)?.GetComponentInParent<EnemyAI>();
                if (e != null && Spared(e)) __result = null;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        internal static bool Spared(EnemyAI e)
        {
            return e is JumpingSpiderAI && Plugin.ZapModsSpareJumpers.Value;
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class ZapModsCompatStartPatch
    {
        private static void Prefix() { ZapModsCompat.Apply(); }
    }
}
