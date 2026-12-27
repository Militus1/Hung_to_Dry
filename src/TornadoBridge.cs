// Tornado Watch (MadHacker_999, 1.0.0 read 20 Dec 2026). Its tornado is not a game weather type: it has its own forecast and
// storm, so none of our weather rules see it. Militus (20 Dec): "have bob and jumpers shelter where they can, have trapdoor ignore
// any push forces and have the tarantula retreat all the way down into its burrow."
//   - jumpers: an active tornado counts as a hazard like a storm (JumpingSpiderWeather.cs: StowWeather.Hazard), shelter spots keep
//     clear of the funnel, and a jumper in its shelter is left out of the tornado's push (below);
//   - trapdoor spiders: never pushed (below);
//   - the tarantula goes home and sinks down its tunnel for as long as the tornado is up (TarantulaAI.Tornado.cs).
// No reference to its DLL: the public Api class is found by name (Active, Position, CoreRadius), so without the mod nothing
// here does anything. The push is its Creatures.HostTick (internal): every 0.2 s it moves each outside monster the game of this
// player owns, and in the core stuns and hits it. HostTick skips an enemy whose isOutside is false, so for the length of that
// one call (synchronous) a spared spider says it is not outside: no push, no stun, no hit. [TORNADO] in the log.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TornadoBridge
    {
        internal const string Guid = "MadHacker_999.TornadoWatch";
        internal static bool Enabled = true;                 // tuning: false = the tornado changes nothing for our spiders
        internal const float OuterPerCore = 5.5f;            // its Storm.Outer = Core * 5.5 (where the wind is felt)
        internal const float ShelterMargin = 15f;            // a shelter spot this much further out than that is clear of it

        private static Func<bool> active;
        private static Func<Vector3> position;
        private static Func<float> core;
        private static bool tried;

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply(Harmony harmony)
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Assembly a = pi.Instance.GetType().Assembly;
                Type api = a.GetType("TornadoWatch.Api", false);
                if (api == null) { Plugin.Log.LogWarning("[TORNADO] Tornado Watch found, but not its Api class: our spiders ignore its tornado."); return; }
                active = Getter<bool>(api, "Active");
                position = Getter<Vector3>(api, "Position");
                core = Getter<float>(api, "CoreRadius");
                if (active == null || position == null || core == null) { active = null; Plugin.Log.LogWarning("[TORNADO] Tornado Watch's Api changed (Active/Position/CoreRadius): our spiders ignore its tornado."); return; }
                Type creatures = a.GetType("TornadoWatch.Creatures", false);
                MethodInfo tick = creatures != null ? AccessTools.DeclaredMethod(creatures, "HostTick") : null;
                if (tick != null)
                {
                    harmony.Patch(tick, prefix: new HarmonyMethod(typeof(TornadoBridge), nameof(SpareBefore)),
                        finalizer: new HarmonyMethod(typeof(TornadoBridge), nameof(SpareFinal)));
                    Plugin.Log.LogInfo("[TORNADO] Tornado Watch found: jumpers shelter from its tornado, trapdoor spiders and sunk tarantulas are left out of its push.");
                }
                else Plugin.Log.LogWarning("[TORNADO] Tornado Watch found, but not its monster push (Creatures.HostTick): trapdoor spiders and the tarantula may be pushed.");
            }
            catch (Exception e) { active = null; Plugin.Log.LogWarning("[TORNADO] Tornado Watch patch failed: " + e.Message); Problems.Report("Tornado Watch support"); }
        }

        private static Func<T> Getter<T>(Type t, string name)
        {
            MethodInfo m = t.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
            return m != null ? (Func<T>)Delegate.CreateDelegate(typeof(Func<T>), m) : null;
        }

        // A tornado is up (brewing, down or roping out): it exists for every game, so every game agrees.
        internal static bool Active
        {
            get
            {
                if (!Enabled || active == null) return false;
                try { return active(); } catch (Exception swallowed) { CaughtLog.Once(swallowed); return false; }
            }
        }

        // Flat distance from the funnel, beyond which its wind is not felt (Core * 5.5).
        internal static float Reach { get { try { return core() * OuterPerCore; } catch (Exception swallowed) { CaughtLog.Once(swallowed); return 0f; } } }

        // p is where the tornado is, or soon may be: a shelter there is no shelter.
        internal static bool Unsafe(Vector3 p)
        {
            if (!Active) return false;
            try
            {
                Vector3 d = p - position(); d.y = 0f;
                float r = Reach + ShelterMargin;
                return d.sqrMagnitude < r * r;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return false; }
        }

        // ---- the spared: every outside creature of ours that must not be moved, stunned or hit by it ----
        // A trapdoor spider (either kind) is anchored to its burrow. A jumper in its shelter is under a roof or on the hull. The
        // tarantula is spared once it is sunk down its tunnel (its entity stays at the mouth, only the body goes down).
        internal static bool Spared(EnemyAI e)
        {
            if (e == null || e.isEnemyDead) return false;
            if (e is TrapdoorSpiderAI) return true;
            TarantulaAI t = e as TarantulaAI;
            if (t != null) return t.TornadoSunk;
            JumpingSpiderAI j = e as JumpingSpiderAI;
            if (j != null) return j.InShelter;
            SandSpiderAI s = e as SandSpiderAI;
            return s != null && Trapdoor.Get(s, false) != null;
        }

        private static readonly List<EnemyAI> swapped = new List<EnemyAI>();

        private static void SpareBefore()
        {
            if (!Active) return;
            RoundManager rm = RoundManager.Instance;
            if (rm == null || rm.SpawnedEnemies == null) return;
            try
            {
                foreach (EnemyAI e in rm.SpawnedEnemies)
                    if (e != null && e.isOutside && Spared(e)) { e.isOutside = false; swapped.Add(e); }
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[TORNADO] sparing failed: " + ex.Message); }
        }

        // A finalizer runs after HostTick whether it returned or threw.
        private static void SpareFinal()
        {
            if (swapped.Count == 0) return;
            foreach (EnemyAI e in swapped) if (e != null) e.isOutside = true;
            swapped.Clear();
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class TornadoBridgeStartPatch
    {
        private static void Prefix() { TornadoBridge.Apply(new Harmony("Militus.HungToDry.TornadoWatch")); }
    }
}
