// TempcyGunMod (TempcyMods). Its types are looked up by name (no reference to its DLL); without it nothing here does anything.
//   RoboDog: RoboDog.HostUpdate counts every creature with isOutside near it as an attacker, and a jumping spider is an "outside"
//     creature even while it sits in the ship, so Bob wears the dog down just by being near. For that one update the jumpers
//     count as not outside; they are put back straight after.
//   Ship machine gun: a player who is wrapped while manning it stays on it (it keeps moving them and their camera, and fires).
//     ShipHmg.GunnerUpdate leaves the gun when LookUi.Busy says the player is busy, so a wrapped player counts as busy. Leaving
//     (ShipHmg.Release) switches the player's movement back on, so it is switched off again while they are still wrapped.
using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;

namespace SpiderCocoon
{
    internal static class TempcyGunCompat
    {
        internal const string Guid = "TempcyGunMod";
        private static bool tried;
        private static readonly List<EnemyAI> setAside = new List<EnemyAI>();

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
                Harmony harmony = new Harmony("Militus.HungToDry.TempcyGun");

                Type dog = a.GetType("TempcyGunMod.Ship.RoboDog", false);
                MethodInfo host = dog != null ? AccessTools.Method(dog, "HostUpdate") : null;
                if (host != null)
                {
                    harmony.Patch(host, prefix: new HarmonyMethod(typeof(TempcyGunCompat), nameof(DogPrefix)),
                                  finalizer: new HarmonyMethod(typeof(TempcyGunCompat), nameof(DogFinalizer)));
                    Plugin.Log.LogInfo("TempcyGunMod found: jumping spiders do not hurt its RoboDog.");
                }
                else Plugin.Log.LogWarning("TempcyGunMod found, but not its RoboDog update: jumping spiders may break the dog.");

                Type ui = a.GetType("TempcyGunMod.Ship.LookUi", false);
                Type hmg = a.GetType("TempcyGunMod.Ship.ShipHmg", false);
                MethodInfo busy = ui != null ? AccessTools.Method(ui, "Busy", new[] { typeof(PlayerControllerB) }) : null;
                MethodInfo release = hmg != null ? AccessTools.Method(hmg, "Release") : null;
                if (busy != null && busy.ReturnType == typeof(bool) && release != null)
                {
                    if (SafeStart.Group("TempcyGunMod ship gun", ref PatchGroup.ShipGun, () =>
                    {
                        harmony.Patch(busy, postfix: new HarmonyMethod(typeof(TempcyGunCompat), nameof(BusyPostfix)));
                        harmony.Patch(release, postfix: new HarmonyMethod(typeof(TempcyGunCompat), nameof(ReleasePostfix)));
                    })) Plugin.Log.LogInfo("TempcyGunMod found: a wrapped player is taken off its ship machine gun.");
                }
                else Plugin.Log.LogWarning("TempcyGunMod found, but not its machine gun's leave check: a wrapped gunner may stay on the gun.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("TempcyGunMod patch failed: " + e.Message); Problems.Report("TempcyGunMod support"); }
        }

        private static void DogPrefix()
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null) return;
            foreach (EnemyAI e in rm.SpawnedEnemies)
                if (e is JumpingSpiderAI && e.isOutside)
                {
                    e.isOutside = false;
                    setAside.Add(e);
                }
        }

        // a finalizer, so they are put back even if the mod's update throws
        private static void DogFinalizer()
        {
            foreach (EnemyAI e in setAside)
                if (e != null) e.isOutside = true;
            setAside.Clear();
        }

        private static void BusyPostfix(PlayerControllerB p, ref bool __result)
        {
            if (!PatchGroup.ShipGun) return;
            if (p != null && Cocoon.IsCocooned(p)) __result = true;
        }

        private static void ReleasePostfix()
        {
            if (!PatchGroup.ShipGun) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me != null && !me.isPlayerDead && Cocoon.IsCocooned(me)) me.disableMoveInput = true;
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class TempcyGunCompatStartPatch
    {
        private static void Prefix() { TempcyGunCompat.Apply(); }
    }
}
