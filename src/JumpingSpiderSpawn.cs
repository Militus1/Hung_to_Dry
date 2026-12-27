// Where jumping spiders come from in a normal game: the game's own spawning. The spider is in every moon's daytime list and the game
// picks it like any other creature, by weight, through the day. Because some moons have nothing else in that list (which would mean a
// spider there every single day), the host also rolls once per landing whether the spider can turn up at all.
// With LunarConfig installed, a weight or Max Count changed there wins over this mod's own settings (see NewDay).
using System;

namespace SpiderCocoon
{
    internal static class JumpingSpiderSpawn
    {
        internal const string LunarConfigGuid = "Crafty.LunarConfig";
        private static bool warned;
        private static int loadedMax = -1;   // the spider's Max Count as the game loaded it, before this class first wrote it

        // Host only, after RoundManager.RefreshEnemiesList (once per level load): sets today's chances before anything has spawned.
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
                JumpingSpiderAI.ForgetTrees();

                int most = Plugin.JumpingSpiders.Value;
                int theirs = 0;
                bool lunarWeight = false;
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(LunarConfigGuid))
                {
                    // LunarConfig sets Max Count once, as the game loads. Kept here, because SetForLevel writes over it.
                    if (loadedMax < 0) loadedMax = JumpingSpiderEntity.MaxCountNow;
                    if (!JumpingSpiderEntity.IsDefaultMax(loadedMax)) most = loadedMax;
                    // DawnLib has just written LunarConfig's weight for this moon, weather and interior into the list
                    theirs = JumpingSpiderEntity.WeightOn(sor.currentLevel);
                    lunarWeight = !JumpingSpiderEntity.IsDefaultWeight(theirs);
                }
                // their weight is used as it stands: no daily roll on top, like every other monster they set there
                bool today = most > 0 && (lunarWeight ? theirs > 0
                    : Plugin.JumpingSpiderRarity.Value > 0 && UnityEngine.Random.value * 100f < Plugin.JumpingSpiderChance.Value);
                int weight = !today ? 0 : lunarWeight ? theirs : Plugin.JumpingSpiderRarity.Value;
                if (!JumpingSpiderEntity.SetForLevel(sor.currentLevel, weight, most)) return;
                Plugin.Dbg("Jumping spiders on " + sor.currentLevel.PlanetName + ": " + (today ? "can turn up today (weight " + weight + ", at most " + most + ")" : "not today") + (lunarWeight ? ", weight from LunarConfig." : "."));
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E009] Jumping spiders failed: " + e); }
        }
    }
}
