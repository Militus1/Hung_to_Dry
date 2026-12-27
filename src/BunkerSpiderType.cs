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
            EnemyType found = null;
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid))
            {
                try { found = FromDawn(); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            }
            if (found == null) found = FromLoadedTypes();
            // No guess beyond this: picking "any" SandSpiderAI type could pick another mod's variant as the game's own, and then the
            // real bunker spider would be left plain while the variant got cocoons. With none found, PlainSpider.Is treats every spider as
            // plain (left alone) and the features that need the type say so in the log.
            if (found == null && !warned) { warned = true; Plugin.Log.LogWarning("Bunker spider type: the game's own was not found ('" + VanillaAssetName + "' / '" + VanillaEnemyName + "'). Spiders are left as the game made them until it is found."); }
            if (found != null && found != cached) Plugin.Log.LogInfo("Bunker spider type: '" + found.name + "' (" + found.enemyName + ").");
            cached = found;
            return found;
        }

        // The type with the game's own asset name, else the first one with the game's own enemy name, else null.
        private static EnemyType FromLoadedTypes()
        {
            EnemyType byName = null;
            foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
            {
                if (!HasSpiderAI(t)) continue;
                if (t.name == VanillaAssetName) return t;
                if (byName == null && t.enemyName == VanillaEnemyName) byName = t;
            }
            return byName;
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
    // venom, web pull, ceiling or trapdoor ambush, stalking, fading or any other change of ours. Militus, 5 Dec: "an infected spider
    // would lose most of its hunting drive and motor functions and only be driven by a need to attack things". With the
    // BehaviouralOverride setting on (Militus, 6 Dec, after seeing how many variant mods there are) no spider counts as plain,
    // so every one of our spider changes applies to them too. Spiders with their own AI class (Boom's VelvetAI family) are not a
    // SandSpiderAI and are never touched either way.
    internal static class PlainSpider
    {
        internal static bool Is(SandSpiderAI s)
        {
            if (s == null || s.enemyType == null || Spiderling.Is(s)) return false;
            if (OverrideLatch.On) return false;
            if (TarantulaSpider.Is(s)) return false;   // the tarantula is a copy of the bunker spider with its own type: this mod's own creature
            if (OverrideLatch.Listed(s.enemyType)) return false;   // named in OverrideSpiders: this one gets our behaviour (the latch was just read above)
            EnemyType v = BunkerSpiderType.Get();
            if (v == null) return true;   // the game's own type is not known (yet): leave every spider as it is rather than guess
            return s.enemyType != v;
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
        private static string namesRaw = "";
        private static string[] names = new string[0];
        private static readonly System.Collections.Generic.Dictionary<EnemyType, bool> listed = new System.Collections.Generic.Dictionary<EnemyType, bool>();
        private static StartOfRound seenFor;

        internal static bool On
        {
            get
            {
                if (Plugin.BehaviouralOverride == null) return false;
                bool now = Plugin.BehaviouralOverride.Value;
                string nowNames = Plugin.OverrideSpiders != null ? Plugin.OverrideSpiders.Value ?? "" : "";
                StartOfRound s = StartOfRound.Instance;
                if (!have || s == null || s != seenFor || s.inShipPhase)
                {
                    bool changed = !have || value != now || nowNames != namesRaw;
                    value = now; have = true; seenFor = s; told = false;
                    if (nowNames != namesRaw || names == null) SetNames(nowNames);
                    if (changed) Plugin.Log.LogInfo("[SPIDERMAP] latched (" + (s != null && s.inShipPhase ? "ship in orbit" : "first read") + "): BehaviouralOverride=" + now + ", OverrideSpiders='" + nowNames + "'.");
                }
                else if ((now != value || nowNames != namesRaw) && !told)
                {
                    told = true;
                    Plugin.Log.LogInfo("BehaviouralOverride / OverrideSpiders changed during the round: other mods' spiders keep their behaviour until the ship is back in orbit.");
                }
                return value;
            }
        }

        // Every frame (Plugin tick). While the ship is in orbit there are no spiders, so nothing else reads the latch and a change made
        // there (the settings menu, or the host's value arriving on a joiner) was never taken up: the next round started with the old
        // value. Reading it here takes the change up in orbit; it freezes again the moment the ship leaves orbit.
        internal static void Tick()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s != null && s.inShipPhase) { bool ignore = On; }
        }

        private static void SetNames(string raw)
        {
            namesRaw = raw;
            listed.Clear();
            System.Collections.Generic.List<string> l = new System.Collections.Generic.List<string>();
            foreach (string part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string n = part.Trim();
                if (n.Length > 0) l.Add(n);
            }
            names = l.ToArray();
        }

        // Is this spider type named in OverrideSpiders (the enemy's name or its asset name, any case)? Uses the list latched by the
        // last read of On, so it is only called right after On (PlainSpider.Is); a type is looked up once per latch.
        internal static bool Listed(EnemyType t)
        {
            if (t == null || names.Length == 0) return false;
            bool hit;
            if (listed.TryGetValue(t, out hit)) return hit;
            hit = false;
            for (int i = 0; i < names.Length && !hit; i++)
                hit = string.Equals(names[i], t.enemyName, StringComparison.OrdinalIgnoreCase) || string.Equals(names[i], t.name, StringComparison.OrdinalIgnoreCase);
            listed[t] = hit;
            if (hit) Plugin.Log.LogInfo("[SPIDERMAP] OverrideSpiders names '" + t.enemyName + "' (" + t.name + "): it gets this mod's spider behaviour.");
            return hit;
        }

        // the host's full settings list has just been taken (ConfigSync.Apply)
        internal static void Reset() { have = false; }
    }
}
