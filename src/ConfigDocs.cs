// Binds a setting the same way as ConfigFile.Bind, but marks two things in its description, at bind time (a description cannot be
// changed afterwards, and reaching into BepInEx's private fields is against the Thunderstore rules):
//  - "Host setting." in front of every setting the host sends to joiners (ConfigSync), so a player reading the .cfg file or the
//    LethalConfig menu can tell it apart from a personal one that stays their own;
//  - the BepInEx "Advanced" tag on the settings AdvancedHider keeps out of the LethalConfig menu, so the ConfigurationManager
//    (F1) menu files them under its "Advanced settings" switch too.
// The values, defaults and ranges are exactly what Bind would have made.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace SpiderCocoon
{
    internal static class ConfigDocs
    {
        internal const string HostPrefix = "Host setting. ";
        internal const string AdvancedTag = "Advanced";   // the tag ConfigurationManager looks for
        private const string AdvancedStart = "Advanced. ";

        // The one rule for "advanced": testing keys and descriptions that start with "Advanced. " (or say "Testing only").
        internal static bool LooksAdvanced(string section, string description)
        {
            string d = description ?? "";
            if (d.StartsWith(HostPrefix, StringComparison.Ordinal)) d = d.Substring(HostPrefix.Length);
            return section == "Testing" || d.StartsWith(AdvancedStart, StringComparison.Ordinal) || d.Contains("Testing only");
        }

        internal static ConfigEntry<T> BindDoc<T>(this ConfigFile cfg, string section, string key, T defaultValue, string description)
        {
            return cfg.BindDoc(section, key, defaultValue, new ConfigDescription(description));
        }

        internal static ConfigEntry<T> BindDoc<T>(this ConfigFile cfg, string section, string key, T defaultValue, ConfigDescription description)
        {
            string text = description.Description ?? "";
            List<object> tags = new List<object>(description.Tags ?? new object[0]);
            if (LooksAdvanced(section, text) && !tags.Contains(AdvancedTag)) tags.Add(AdvancedTag);
            if (!ConfigSync.IsLocalOnly(section, key, typeof(T)) && !text.StartsWith(HostPrefix, StringComparison.Ordinal)) text = HostPrefix + text;
            return cfg.Bind(new ConfigDefinition(section, key), defaultValue, new ConfigDescription(text, description.AcceptableValues, tags.ToArray()));
        }
    }
}
