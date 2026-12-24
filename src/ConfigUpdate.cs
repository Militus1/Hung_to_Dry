// BepInEx keeps every value it has ever saved, so a setting whose default changed in a later version stays at the old default for anyone
// who already had a config file. This moves such a setting to the new default once, only while it still holds exactly the old one.
// (An old default that a player chose on purpose looks the same, so it moves too; choosing it again afterwards sticks.)
using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace SpiderCocoon
{
    internal static class ConfigUpdate
    {
        internal const int Current = 1;

        // section, key, the old shipped default as the .cfg file writes it
        private static readonly string[,] Moved =
        {
            { "Trapdoor", "OwnTrapdoorSpider", "false" },                          // 1.22.1; on again since 1.23.0
            { "Trapdoor", "TrapdoorNoSpawnWeather", "Rainy, Stormy, Flooded" },    // 1.10.0 to 1.15.1
            { "General", "CarryTimeoutSeconds", "30" },                            // before 1.12.0
            { "Testing", "DebugSpawnKey", "F6" },                                  // the four test keys: before 1.9.0
            { "Testing", "DebugSpawnBrackenKey", "F8" },
            { "Testing", "DebugSpawnLootBugKey", "F10" },
            { "Testing", "DebugClearEnemiesKey", "F11" },
        };

        // Call once at start-up, after every setting is bound. A first install already has the new defaults.
        internal static void Apply(ConfigFile cfg, ConfigEntry<int> marker, bool freshInstall, Action<string> log)
        {
            if (marker.Value >= Current) return;
            if (!freshInstall)
            {
                IDictionary<ConfigDefinition, ConfigEntryBase> entries = cfg;
                for (int i = 0; i < Moved.GetLength(0); i++)
                {
                    string section = Moved[i, 0], key = Moved[i, 1], oldDefault = Moved[i, 2];
                    ConfigEntryBase e;
                    if (!entries.TryGetValue(new ConfigDefinition(section, key), out e) || e.GetSerializedValue() != oldDefault) continue;
                    e.BoxedValue = e.DefaultValue;
                    log("[Config] " + section + "/" + key + " was still at its old default \"" + oldDefault + "\": now \"" + e.GetSerializedValue() + "\". This is done once; change it back and it stays.");
                }
            }
            marker.Value = Current;
        }
    }
}
