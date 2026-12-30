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
        internal const int Current = 3;

        // section, key, the old shipped default as the .cfg file writes it, the marker number that moves it (each is done once)
        private static readonly string[,] Moved =
        {
            { "Trapdoor", "OwnTrapdoorSpider", "false", "1" },                          // 1.22.1; on again since 1.23.0
            { "Trapdoor", "TrapdoorNoSpawnWeather", "Rainy, Stormy, Flooded", "1" },    // 1.10.0 to 1.15.1
            { "General", "CarryTimeoutSeconds", "30", "1" },                            // before 1.12.0
            { "Testing", "DebugSpawnKey", "F6", "1" },                                  // the four test keys: before 1.9.0
            { "Testing", "DebugSpawnBrackenKey", "F8", "1" },
            { "Testing", "DebugSpawnLootBugKey", "F10", "1" },
            { "Testing", "DebugClearEnemiesKey", "F11", "1" },
            { "Venom", "VenomReachMeters", "15", "2" },                            // 1.25.0: 40
            { "Venom", "VenomSpiderSlowPercent", "50", "2" },                      // 1.25.0: 20
            { "Venom", "VenomByCrew", "false", "2" },                              // 1.25.0: on (only test builds saved it off)
            { "Venom", "VenomBuildUp", "false", "3" },                             // on by default after 1.25.2
        };

        // Call once at start-up, after every setting is bound. A first install already has the new defaults.
        internal static void Apply(ConfigFile cfg, ConfigEntry<int> marker, bool freshInstall, Action<string> log)
        {
            if (marker.Value >= Current) return;
            if (!freshInstall)
            {
                IDictionary<ConfigDefinition, ConfigEntryBase> entries = cfg;
                // Up to marker 2 one slowdown setting covered the tarantula too. A number the player chose stays on the tarantula;
                // the untouched 50 is already its own setting's default.
                ConfigEntryBase shared, tarantula;
                if (marker.Value < 2 && entries.TryGetValue(new ConfigDefinition("Venom", "VenomSpiderSlowPercent"), out shared) && shared.GetSerializedValue() != "50"
                    && entries.TryGetValue(new ConfigDefinition("Venom", "TarantulaVenomSlowPercent"), out tarantula))
                    tarantula.BoxedValue = shared.BoxedValue;
                for (int i = 0; i < Moved.GetLength(0); i++)
                {
                    string section = Moved[i, 0], key = Moved[i, 1], oldDefault = Moved[i, 2];
                    ConfigEntryBase e;
                    if (int.Parse(Moved[i, 3]) <= marker.Value) continue;
                    if (!entries.TryGetValue(new ConfigDefinition(section, key), out e) || e.GetSerializedValue() != oldDefault) continue;
                    e.BoxedValue = e.DefaultValue;
                    log("[Config] " + section + "/" + key + " was still at its old default \"" + oldDefault + "\": now \"" + e.GetSerializedValue() + "\". This is done once; change it back and it stays.");
                }
            }
            marker.Value = Current;
        }
    }
}
