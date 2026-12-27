// "Which spiders are ours?" in the log. Every SandSpiderAI creature is logged once when it first runs, with its type names and what
// this mod does with it, and each other-mod spider type that is left alone says so once. When someone reports "that modded spider
// got cocoons" or "did not", the log answers whether the type match, BehaviouralOverride or OverrideSpiders decided it.
// Log tag: [SPIDERMAP]. Reads only; changes nothing in the game.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace SpiderCocoon
{
    internal static class SpiderMap
    {
        private static readonly ConditionalWeakTable<SandSpiderAI, object> Seen = new ConditionalWeakTable<SandSpiderAI, object>();
        private static readonly HashSet<int> TypesTold = new HashSet<int>();

        internal static void Note(SandSpiderAI s)
        {
            if (s == null || s.enemyType == null) return;
            object ignore;
            if (Seen.TryGetValue(s, out ignore)) return;
            Seen.Add(s, null);

            string kind;
            bool leftAlone = false;
            EnemyType v = BunkerSpiderType.Get();
            if (Spiderling.Is(s)) kind = "a hatchling";
            else if (TarantulaSpider.Is(s)) kind = "this mod's tarantula";
            else if (v == null) { kind = "left as the game made it (the game's own bunker spider type is not known)"; leftAlone = true; }
            else if (s.enemyType == v) kind = "the game's bunker spider: this mod's spider";
            else if (OverrideLatch.On) kind = "another mod's spider: gets this mod's behaviour (BehaviouralOverride is on)";
            else if (OverrideLatch.Listed(s.enemyType)) kind = "another mod's spider: gets this mod's behaviour (named in OverrideSpiders)";
            else { kind = "another mod's spider: left as that mod made it (BehaviouralOverride is off)"; leftAlone = true; }

            Plugin.Log.LogInfo("[SPIDERMAP] spider " + s.GetInstanceID() + " '" + s.enemyType.enemyName + "' (type " + s.enemyType.name + ") -> " + kind + ".");
            if (leftAlone && v != null && TypesTold.Add(s.enemyType.GetInstanceID()))
                Plugin.Log.LogInfo("[SPIDERMAP] '" + s.enemyType.enemyName + "' is left as its own mod made it. To give it this mod's behaviour, add its name to Spider/OverrideSpiders, or turn on Spider/BehaviouralOverride for all of them.");
        }
    }

    // guardcheck: ok - read-only: only logs
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderMapPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { SpiderMap.Note(__instance); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }
}
