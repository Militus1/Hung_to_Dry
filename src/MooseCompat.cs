// LethalMoose (scugkpandred, lethalmoose.bullmoose), 1.3.0 read 14 Dec 2026. Its bull moose picks players from its own list and its
// ram hurts creatures, so (Militus, 14 Dec):
//   - a wrapped, paralysed or just-freed player is not picked, chased or rammed (its four player checks go through Free);
//   - a ridden moose's ram passes over the crew's named spider;
//   - a jumper leaps out of the way of a ridden moose's ram, and of a wild moose charging its way (host).
// Its types are looked up by name (no reference to its DLL); without the mod nothing here does anything.
using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using OpCodes = System.Reflection.Emit.OpCodes;

namespace SpiderCocoon
{
    internal static class MooseCompat
    {
        internal const string Guid = "lethalmoose.bullmoose";
        internal static Type Moose;                       // null without the mod
        internal const float DefaultScale = 1.4f;          // its own default, used when its Scale can't be read
        private static PropertyInfo scale;
        private static bool tried;
        private static int changed;                       // player checks the last PlayerChecks run changed

        private static readonly FieldInfo Controlled = AccessTools.Field(typeof(PlayerControllerB), nameof(PlayerControllerB.isPlayerControlled));

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                Assembly a = pi.Instance.GetType().Assembly;
                Moose = a.GetType("LethalMoose.MooseAI", false);
                scale = a.GetType("LethalMoose.Plugin", false)?.GetProperty("Scale", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (Moose == null) { Plugin.Log.LogWarning("LethalMoose found, but not its moose: it may ram wrapped players and the named spider."); return; }
                Harmony harmony = new Harmony("Militus.HungToDry.LethalMoose");
                int checks = 0;
                foreach (string name in new[] { "FindApproachingPlayer", "NearestTarget", "ValidTarget", "CheckLocalPlayerHit" })
                {
                    MethodInfo m = AccessTools.DeclaredMethod(Moose, name);
                    if (m == null) { Plugin.Log.LogWarning("LethalMoose: " + name + " not found, a wrapped player may still be rammed."); continue; }
                    changed = 0;
                    harmony.Patch(m, transpiler: new HarmonyMethod(typeof(MooseCompat), nameof(PlayerChecks)));
                    if (changed == 1) checks++;
                    else Plugin.Log.LogWarning("LethalMoose: " + name + ": expected 1 player check, changed " + changed + ".");
                }
                MethodInfo ram = AccessTools.DeclaredMethod(Moose, "HitEnemiesInFront");
                if (ram != null) harmony.Patch(ram, prefix: new HarmonyMethod(typeof(MooseCompat), nameof(SparePet)));
                else Plugin.Log.LogWarning("LethalMoose: its mounted ram not found, it may hit the named spider.");
                Plugin.Log.LogInfo("LethalMoose found: " + checks + "/4 player checks leave out wrapped players, ridden ram " + (ram != null ? "spares" : "does NOT spare") + " the named spider.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("LethalMoose patch failed: " + e.Message); Problems.Report("LethalMoose support"); }
        }

        internal static float Scale
        {
            get
            {
                try { return scale != null ? (float)scale.GetValue(null, null) : DefaultScale; }
                catch (Exception swallowed) { CaughtLog.Once(swallowed); return DefaultScale; }
            }
        }

        // in the moose's player checks, "is this player controlled?" becomes "...and fair game?"
        internal static bool Free(PlayerControllerB p)
        {
            if (!p.isPlayerControlled) return false;
            try { return !(Cocoon.IsCocooned(p) || Cocoon.IsImmune(p)); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        private static IEnumerable<CodeInstruction> PlayerChecks(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            changed = 0;
            foreach (CodeInstruction i in list)
                if (i.LoadsField(Controlled))
                {
                    i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(MooseCompat), nameof(Free));
                    changed++;
                }
            return list;
        }

        // Runs on the rider's game. The moose skips whoever is already in its "hit this ram" list.
        private static void SparePet(HashSet<EnemyAI> ___hitEnemies)
        {
            try
            {
                if (___hitEnemies == null || RoundManager.Instance == null) return;
                foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                    if (SpiderPet.Is(e as JumpingSpiderAI)) ___hitEnemies.Add(e);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class MooseCompatStartPatch
    {
        private static void Prefix() { MooseCompat.Apply(); }
    }

    public partial class JumpingSpiderAI
    {
        // the moose's states (MooseAI)
        private const int MooseCharge = 1, MooseRam = 2, MooseMountedRam = 4;
        private float mooseRest;

        // Flat distance from p to the moose's danger line. Ridden: where its ram can reach, its hit sphere carried forward by the lunge.
        // Charging: its way ahead (the next 10 m).
        private static float FromMoose(Vector3 p, Transform moose, bool ridden, float s)
        {
            Vector3 f = Flatten(moose.forward).normalized, at = Flatten(moose.position);
            if (ridden) return FromLine(p, at + f * (2.7f * s), f, 0f, 1.4f * s);
            return FromLine(p, at, f, -1f, 10f);
        }

        // Flat distance from p to the line from start along f, from min to max metres.
        private static float FromLine(Vector3 p, Vector3 start, Vector3 f, float min, float max)
        {
            Vector3 flat = Flatten(p);
            return Vector3.Distance(flat, start + f * Mathf.Clamp(Vector3.Dot(flat - start, f), min, max));
        }

        private static Vector3 Flatten(Vector3 v) { v.y = 0f; return v; }

        // Host, every frame, from AttackUpdate. True = it has leapt.
        private bool MooseUpdate()
        {
            if (MooseCompat.Moose == null || Time.time < mooseRest || !isOutside || InFlight || stunNormalizedTimer > 0f) return false;
            if (mood == Mood.Latch || mood == Mood.Perch || RoundManager.Instance == null) return false;
            Transform moose = null; bool ridden = false; float s = MooseCompat.DefaultScale, safe = 0f;
            Vector3 from = transform.position;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (e == null || e.isEnemyDead || e.GetType() != MooseCompat.Moose || Mathf.Abs(e.transform.position.y - from.y) > 4f) continue;
                int state = e.currentBehaviourStateIndex;
                if (state != MooseCharge && state != MooseRam && state != MooseMountedRam) continue;
                s = MooseCompat.Scale;
                ridden = state == MooseMountedRam;
                float reach = ridden ? 2.3f * s + 1f : 2f * s;       // the antlers, plus half a jumper
                if (FromMoose(from, e.transform, ridden, s) >= reach) continue;
                moose = e.transform; safe = reach + 0.8f;
                break;
            }
            if (moose == null) return false;
            Vector3 best = from; float bestLen = float.MaxValue;
            float[] rings = { 4f, 6f, 8f, 10f };
            for (int r = 0; r < rings.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 30f * Mathf.Deg2Rad;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(from + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rings[r], out h, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 d = h.position - from;
                    if (d.y > 4f || d.y < -6f) continue;
                    if (FromMoose(h.position, moose, ridden, s) < safe) continue;
                    float len = d.magnitude;
                    if (len >= bestLen || !ArcClear(from, h.position, HopArc(from, h.position))) continue;
                    best = h.position; bestLen = len;
                }
            if (bestLen == float.MaxValue) return false;          // nowhere clear in reach: look again next frame
            helping = false; pouncing = false; prey = null; dancer = null; jamBox = null; watching = null; looking = null;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            leapFrom = from; leapTo = best;
            leapDur = Mathf.Clamp(bestLen / LeapSpeed, 0.45f, 0.7f); leapArc = HopArc(leapFrom, leapTo);   // quick: the ram lands 0.55 s after it starts
            hopping = true;
            if (agent != null) agent.enabled = false;
            if (FaceDangers) FaceWhileLeaping(moose.position);
            SetMood(Mood.Hop);
            mooseRest = Time.time + (ridden ? 2f : 1.2f);          // a ram moves the moose on: one leap is enough
            Plugin.Dbg("Jumping Spider: [MOOSE] leaps " + bestLen.ToString("0.0") + " m clear of " + (ridden ? "a ridden moose's ram." : "a charging moose."));
            return true;
        }
    }
}
