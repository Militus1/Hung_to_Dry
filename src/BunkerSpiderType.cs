// The game's own bunker spider type. Other mods add enemies of their own that reuse the game's SandSpiderAI script with a different
// model (Wesley's Enemy Variants adds the "Infected Bunker Spider"), so "the first EnemyType whose prefab has a SandSpiderAI" can be
// one of theirs, and the mod then spawned their spider as its trapdoor spiders and as its outdoor bunker spiders. Ask DawnLib for the
// vanilla bunker spider when it is installed, else pick the type by the game's own asset name.
using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BunkerSpiderType
    {
        private const string VanillaAssetName = "SandSpider";
        private const string VanillaEnemyName = "Bunker Spider";
        private static EnemyType cached;
        private static bool warned;
        private static float nextLook;

        internal static EnemyType Get()
        {
            if (cached != null && cached.enemyPrefab != null) return cached;
            if (Time.unscaledTime < nextLook) return null; // none found a moment ago: do not search every frame
            nextLook = Time.unscaledTime + 5f;
            EnemyType found = null, byName = null, any = null;
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid))
            {
                try { found = FromDawn(); } catch (Exception) { }
            }
            if (found == null)
            {
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                {
                    if (!HasSpiderAI(t)) continue;
                    if (t.name == VanillaAssetName) { found = t; break; }
                    if (byName == null && t.enemyName == VanillaEnemyName) byName = t;
                    if (any == null) any = t;
                }
            }
            if (found == null) found = byName;
            if (found == null && any != null)
            {
                found = any;
                if (!warned) { warned = true; Plugin.Log.LogWarning("Bunker spider type: the game's own was not found; using '" + any.name + "' (" + any.enemyName + ")."); }
            }
            if (found != null && found != cached) Plugin.Log.LogInfo("Bunker spider type: '" + found.name + "' (" + found.enemyName + ").");
            cached = found;
            return found;
        }

        internal static bool HasSpiderAI(EnemyType t)
        {
            return t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() != null;
        }

        // Only called when DawnLib is loaded (its types are only touched from here).
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static EnemyType FromDawn()
        {
            if (!Dawn.LethalContent.Enemies.IsFrozen) return null;
            Dawn.DawnEnemyInfo info;
            if (!Dawn.LethalContent.Enemies.TryGetValue(Dawn.EnemyKeys.BunkerSpider, out info) || info == null) return null;
            return HasSpiderAI(info.EnemyType) ? info.EnemyType : null;
        }
    }

    // Another mod's bunker spider variant (a creature of its own that reuses the game's SandSpiderAI, such as Wesley's Infected
    // Bunker Spider): Hung to Dry leaves it exactly as the game and that mod made it. No cocoons, venom, web pull, ceiling or
    // trapdoor ambush, stalking, fading or any other change of ours. Matthew, 5 Dec: "an infected spider would lose most of its
    // hunting drive and motor functions and only be driven by a need to attack things".
    internal static class PlainSpider
    {
        internal static bool Is(SandSpiderAI s)
        {
            if (s == null || s.enemyType == null || Spiderling.Is(s)) return false;
            EnemyType v = BunkerSpiderType.Get();
            return v != null && s.enemyType != v;
        }

        internal static bool Is(EnemyAI e) { SandSpiderAI s = e as SandSpiderAI; return s != null && Is(s); }
    }
}
