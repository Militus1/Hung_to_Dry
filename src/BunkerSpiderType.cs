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
    // Bunker Spider or Boom Variants' Wangerd): by default Hung to Dry leaves it exactly as the game and that mod made it. No cocoons,
    // venom, web pull, ceiling or trapdoor ambush, stalking, fading or any other change of ours. Matthew, 5 Dec: "an infected spider
    // would lose most of its hunting drive and motor functions and only be driven by a need to attack things". With the
    // BehaviouralOverride setting on (Matthew, 6 Dec, after seeing how many variant mods there are) no spider counts as plain,
    // so every one of our spider changes applies to them too. Spiders with their own AI class (Boom's VelvetAI family) are not a
    // SandSpiderAI and are never touched either way.
    internal static class PlainSpider
    {
        internal static bool Is(SandSpiderAI s)
        {
            if (s == null || s.enemyType == null || Spiderling.Is(s)) return false;
            if (OverrideLatch.On) return false;
            if (TarantulaSpider.Is(s)) return false;   // the tarantula is a copy of the bunker spider with its own type: this mod's own creature
            EnemyType v = BunkerSpiderType.Get();
            return v != null && s.enemyType != v;
        }

        internal static bool Is(EnemyAI e) { SandSpiderAI s = e as SandSpiderAI; return s != null && Is(s); }
    }

    // BehaviouralOverride as it stands for this round. A change made on a moon (an in-game config editor, or the host's change
    // arriving) waits for orbit: switched mid-round, a variant spider part-way through a catch, hanging from a ceiling or buried in
    // a burrow would drop it all at once and be left as the game's plain spider (its cocoon looked after by nothing, its body
    // lowered or upside down). Read afresh in orbit, in a new game session, and when the host's full settings list arrives (a
    // player who joins mid-round takes the host's value straight away).
    internal static class OverrideLatch
    {
        private static bool value, have, told;
        private static StartOfRound seenFor;

        internal static bool On
        {
            get
            {
                if (Plugin.BehaviouralOverride == null) return false;
                bool now = Plugin.BehaviouralOverride.Value;
                StartOfRound s = StartOfRound.Instance;
                if (!have || s == null || s != seenFor || s.inShipPhase)
                {
                    value = now; have = true; seenFor = s; told = false;
                }
                else if (now != value && !told)
                {
                    told = true;
                    Plugin.Log.LogInfo("BehaviouralOverride changed to " + now + " during the round: other mods' spiders keep their behaviour until the ship is back in orbit.");
                }
                return value;
            }
        }

        // the host's full settings list has just been taken (ConfigSync.Apply)
        internal static void Reset() { have = false; }
    }
}
