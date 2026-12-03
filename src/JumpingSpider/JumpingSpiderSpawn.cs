// Where jumping spiders come from in a normal game: the game's own spawning. The spider is in every moon's daytime list and the game
// picks it like any other creature, by weight, through the day. Because some moons have nothing else in that list (which would mean a
// spider there every single day), the host also rolls once per landing whether the spider can turn up at all.
using System;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class JumpingSpiderSpawn
    {
        private static int lastLevelKey = int.MinValue;
        private static bool warned;

        // Host only, from the level-generation patch: sets today's chances before anything has spawned.
        internal static void NewDay()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound sor = StartOfRound.Instance;
                if (nm == null || !nm.IsServer || sor == null || sor.currentLevel == null) return;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(JumpingSpiderEntity.LibGuid))
                {
                    if (!warned) { warned = true; Plugin.Log.LogWarning("Jumping spiders need LethalLib, which is not installed: none will appear."); }
                    return;
                }
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;
                if (key == lastLevelKey) return;
                lastLevelKey = key;
                JumpingSpiderAI.ForgetTrees();

                int most = Plugin.JumpingSpiders.Value;
                bool today = most > 0 && Plugin.JumpingSpiderRarity.Value > 0 && UnityEngine.Random.value * 100f < Plugin.JumpingSpiderChance.Value;
                int weight = today ? Plugin.JumpingSpiderRarity.Value : 0;
                if (!JumpingSpiderEntity.SetForLevel(sor.currentLevel, weight, most)) return;
                Plugin.Dbg("Jumping spiders on " + sor.currentLevel.PlanetName + ": " + (today ? "can turn up today (weight " + weight + ", at most " + most + ")" : "not today") + ".");
            }
            catch (Exception e) { Plugin.Log.LogError("Jumping spiders failed: " + e); }
        }
    }
}
