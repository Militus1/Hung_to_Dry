// Natural Selection (fandovec03.NaturalSelection) compatibility.
// Its bunker spiders (every SandSpiderAI, so also ours) attack other enemies, and its webs slow them. It keeps a size and
// web speed table per enemy, filled at game start; an enemy missing from it throws KeyNotFoundException on every spider
// update (issue #1). Our jumping spider is its own enemy, so its spiders would also hunt it.
// So, if Natural Selection is installed, we add our jumping spider to its spider, web, bee, slime and leviathan blacklists, set its size to
// undefined (its leviathans only hunt sizes 2 to 5) and give it a web speed entry.
// Its fields are found by name (no reference to its DLL); without it nothing happens.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace SpiderCocoon
{
    internal static class NaturalSelectionCompat
    {
        internal const string Guid = "fandovec03.NaturalSelection";
        private const string TableClass = "NaturalSelection.Generics.InitializeGamePatch";
        // Its lists of enemies that a creature ignores: spiders, spider webs, circuit bees, slimes (hygrodere) and leviathans.
        private static readonly string[] Blacklists = { "spiderBlacklist", "spiderWebBlacklist", "beeBlacklist", "blobBlacklist", "sandwormBlacklist" };
        private const int SizeUndefined = 0;        // its CustomEnemySize.Undefined: never picked as prey by its size filter
        private static bool tried;

        // Called once, as the ship scene starts: every plugin has loaded and its tables were filled at game start.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo pi) || pi == null || pi.Instance == null) return;
                Type t = pi.Instance.GetType().Assembly.GetType(TableClass, false);
                if (t == null)
                {
                    Plugin.Log.LogWarning("Natural Selection found, but not its enemy tables: its spiders may attack the jumping spider.");
                    return;
                }
                string name = JumpingSpiderEntity.EnemyName;
                int done = 0;
                foreach (string list in Blacklists) done += AddToList(t, list, name);
                done += SetInDictionary(t, "customSizeOverrideListDictionary", name, SizeUndefined, true);   // also hides it from its leviathans
                done += SetInDictionary(t, "speedModifierDictionay", name, 1f, false);   // (sic) its field name
                Plugin.Log.LogInfo("Natural Selection found: " + done + " of " + (Blacklists.Length + 2) + " entries set so its spiders, webs, bees, slimes and leviathans leave the " + name + " alone.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Natural Selection compatibility failed: " + e.Message); }
        }

        private static int AddToList(Type t, string field, string name)
        {
            IList list = Field(t, field) as IList;
            if (list == null) { Plugin.Log.LogWarning("Natural Selection: list '" + field + "' not found, left as is."); return 0; }
            if (!list.Contains(name)) list.Add(name);
            return 1;
        }

        private static int SetInDictionary<V>(Type t, string field, string name, V value, bool overwrite)
        {
            Dictionary<string, V> dict = Field(t, field) as Dictionary<string, V>;
            if (dict == null) { Plugin.Log.LogWarning("Natural Selection: table '" + field + "' not found, left as is."); return 0; }
            if (overwrite || !dict.ContainsKey(name)) dict[name] = value;
            return 1;
        }

        private static object Field(Type t, string name)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return f == null ? null : f.GetValue(null);
        }
    }
}
