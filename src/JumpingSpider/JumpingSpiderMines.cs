// Mines about to go off: the jumper hears the beep and leaps clear (host).
// The game's landmine beeps when a player steps on it (PressMineClientRpc, every game) and blows when they step off. Wesley's
// Weathers' Minefield mines (WesleysInteriorTools.ProximityBomb, from Wesley's Shenanigans) count players inside their trigger on
// the host and blow 1.7 s later, blinking and beeping faster. Neither counts creatures, so a jumper never sets one off, but the
// blast (Landmine.SpawnExplosion) hurts creatures within 4.5 m. A jumper within DangerRange of a primed mine leaps to a spot at
// least SafeFrom away (the earth leviathan leap, QuakeUpdate); one riding on a player's head leaps off away from it (the jetpack bail).
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        internal static float MineDanger = 7f;      // a primed mine this near (flat): it leaps
        internal static float MineSafe = 9f;        // to a spot at least this far from it (the blast reaches 4.5 m)
        private float nextMineLook, mineRest;

        // Host, every frame, from AttackUpdate. True = it has leapt.
        private bool MineUpdate()
        {
            if (Time.time < nextMineLook || Time.time < mineRest) return false;
            nextMineLook = Time.time + 0.15f;
            if (!MineWatch.Any() || InFlight || mood == Mood.Perch || mood == Mood.Eat || stunNormalizedTimer > 0f) return false;
            Vector3 from = transform.position, mine;
            if (mood == Mood.Latch)
            {
                if (victim == null || !MineWatch.Near(victim.transform.position, MineDanger, out mine)) return false;
                Vector3 away = victim.transform.position - mine; away.y = 0f;
                if (away.sqrMagnitude < 0.25f) { away = -victim.transform.forward; away.y = 0f; }
                Vector3 land = BelowRider(victim.transform.position + away.normalized * MineSafe);
                fleeUntil = Time.time + 4f; fleeFrom = mine;
                StartExit(from, land, 0.6f, 1.2f);
                mineRest = Time.time + 2f;
                Plugin.Dbg("Jumping Spider: hears a mine beep under " + victim.playerUsername + " and leaps off their head, " + Vector3.Distance(from, land).ToString("0.0") + " m clear.");
                return true;
            }
            if (!MineWatch.Near(from, MineDanger, out mine)) return false;
            Vector3 best = from; float bestLen = float.MaxValue;
            float[] rings = { 6f, 8f, 10f, 13f };
            for (int r = 0; r < rings.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 30f * Mathf.Deg2Rad;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(from + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rings[r], out h, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 d = h.position - from;
                    if (d.y > 4f || d.y < -6f || Flat(h.position, mine) < MineSafe || MineWatch.Near(h.position, MineSafe, out _)) continue;
                    float len = d.magnitude;
                    if (len >= bestLen || !ArcClear(from, h.position, HopArc(from, h.position))) continue;
                    best = h.position; bestLen = len;
                }
            if (bestLen == float.MaxValue) return false;          // nowhere clear in reach: look again in a moment
            helping = false; pouncing = false; prey = null; dancer = null; jamBox = null; watching = null; looking = null;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            leapFrom = from; leapTo = best;
            leapDur = Mathf.Clamp(bestLen / LeapSpeed, 0.45f, 1.1f); leapArc = HopArc(leapFrom, leapTo);
            hopping = true;
            if (agent != null) agent.enabled = false;
            SetMood(Mood.Hop);
            mineRest = Time.time + 1.5f;
            Plugin.Dbg("Jumping Spider: hears a mine beep " + Flat(from, mine).ToString("0.0") + " m away and leaps " + bestLen.ToString("0.0") + " m clear.");
            return true;
        }
    }

    // Host: which mines are about to go off.
    internal static class MineWatch
    {
        // Wesley's proximity mine type, looked up only in his own DLL and only when his plugin is loaded (AccessTools.TypeByName
        // would scan every loaded assembly and fill the log of anyone without his mods with HarmonyX type-load warnings)
        internal static Type WesleyMineType()
        {
            BepInEx.PluginInfo pi;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("MagicWesley.WesleysInteriorTools", out pi) || pi == null || pi.Instance == null) return null;
            return pi.Instance.GetType().Assembly.GetType("WesleysInteriorTools.Features.ProximityBomb", false);
        }

        private static readonly List<Component> primed = new List<Component>();
        private static readonly List<float> primedUntil = new List<float>();
        internal static float LandminePrimed = 10f;      // the game's mine: after the beep it waits for the player to step off

        // Wesley's mines (looked up by name; none without that mod)
        private static Type bombType;
        private static bool bombLooked;
        private static AccessTools.FieldRef<object, int> bombNear;
        private static AccessTools.FieldRef<object, bool> bombExploded;
        private static readonly List<Component> bombs = new List<Component>();
        private static float bombsListedAt = -100f, bombsLookedAt = -100f;

        internal static void Prime(Component mine, float secs, string what)
        {
            if (mine == null) return;
            int k = primed.IndexOf(mine); float until = Time.time + secs;
            if (k >= 0) { primedUntil[k] = Mathf.Max(primedUntil[k], until); return; }
            primed.Add(mine); primedUntil.Add(until);
            Plugin.Dbg("Jumping Spider: " + what + " beeps at " + mine.transform.position.ToString("F1") + ": jumpers near it leap clear.");
        }

        private static bool Gone(Component c)
        {
            if (c == null) return true;
            Landmine l = c as Landmine;
            if (l != null) return l.hasExploded;
            return bombExploded != null && bombExploded(c);
        }

        // Wesley's mines with a player in them, looked at 6 times a second at most
        private static void Poll()
        {
            if (Time.time - bombsLookedAt < 0.15f) return;
            bombsLookedAt = Time.time;
            if (!bombLooked)
            {
                bombLooked = true;
                bombType = MineWatch.WesleyMineType();
                if (bombType != null)
                {
                    try { bombNear = AccessTools.FieldRefAccess<int>(bombType, "PlayersNear"); bombExploded = AccessTools.FieldRefAccess<bool>(bombType, "Exploded"); }
                    catch (Exception e) { bombType = null; Plugin.Dbg("Jumping Spider: Wesley's mines not readable: " + e.Message); }
                }
            }
            if (bombType == null) return;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.inShipPhase) { bombs.Clear(); return; }
            if (Time.time - bombsListedAt > 5f)
            {
                bombsListedAt = Time.time; bombs.Clear();
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(bombType)) { Component c = o as Component; if (c != null) bombs.Add(c); }
            }
            foreach (Component c in bombs)
                if (c != null && !bombExploded(c) && bombNear(c) > 0) Prime(c, 0.6f, "a Minefield mine");
        }

        internal static bool Any()
        {
            Poll();
            for (int k = primed.Count - 1; k >= 0; k--)
                if (Time.time > primedUntil[k] || Gone(primed[k])) { primed.RemoveAt(k); primedUntil.RemoveAt(k); }
            return primed.Count > 0;
        }

        // the nearest primed mine within r (flat, and not far above or below)
        internal static bool Near(Vector3 p, float r, out Vector3 mine)
        {
            mine = Vector3.zero; float bd = r * r; bool found = false;
            for (int k = 0; k < primed.Count; k++)
            {
                Component c = primed[k];
                if (c == null) continue;
                Vector3 m = c.transform.position, d = m - p;
                if (Mathf.Abs(d.y) > 5f) continue;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; mine = m; found = true; }
            }
            return found;
        }
    }

    // every game: the game's landmine beeps (a player stepped on it); the host's jumpers use it
    [HarmonyPatch(typeof(Landmine), nameof(Landmine.PressMineClientRpc))]
    internal static class LandminePressPatch
    {
        static void Postfix(Landmine __instance)
        {
            try { if (__instance != null && !__instance.hasExploded && Net.IsHost) MineWatch.Prime(__instance, MineWatch.LandminePrimed, "a landmine"); }
            catch (Exception e) { Plugin.Dbg("Jumping Spider: landmine press hook: " + e.Message); }
        }
    }
}
