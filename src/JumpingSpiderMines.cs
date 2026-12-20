// Mines about to go off: the jumper hears the beep and leaps clear (host).
// The game's landmine beeps when a player steps on it (PressMineClientRpc, every game) and blows when they step off. Wesley's
// Weathers' Minefield mines (WesleysInteriorTools.ProximityBomb, from Wesley's Shenanigans) count players inside their trigger on
// the host and blow 1.7 s later, blinking and beeping faster. Neither counts creatures, so a jumper never sets one off, but the
// blast (Landmine.SpawnExplosion) hurts creatures within 4.5 m. A jumper within DangerRange of a primed mine leaps to a spot at
// least SafeFrom away (the earth leviathan leap, QuakeUpdate); one riding on a player's head leaps off away from it (the jetpack bail).
// A meteor about to land (JumpingSpiderMeteors.cs) is dodged the same way, but clear of its own, wider kill zone (its size in metres).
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

        internal static float[] MineRings = { 6f, 8f, 10f, 13f };
        internal static float[] MeteorRings = { 6f, 9f, 12f, 15f, 18f };   // a big meteor's kill zone is wider than a mine's blast

        // A primed mine within r of p (flat), or p inside the kill zone of a meteor about to land (its own size: r is not used).
        // safe = how far from 'at' a spot must be.
        private static bool Danger(Vector3 p, float r, out Vector3 at, out string what, out float safe, bool flies = true)
        {
            what = "hears a mine beep"; safe = MineSafe;
            if (MineWatch.Near(p, r, out at, flies)) { if (MineWatch.LastWasFly) what = "sees a damselfly diving at someone"; return true; }
            if (!MeteorWatch.Near(p, out at, out safe)) return false;
            what = "sees " + MeteorWatch.LastWhat + " coming down";
            return true;
        }

        // Host, every frame, from AttackUpdate. True = it has leapt.
        private bool MineUpdate()
        {
            LandingHold();                                                       // (JumpingSpiderLanding.cs)
            if (Time.time < nextMineLook || Time.time < mineRest) return false;
            nextMineLook = Time.time + 0.15f;
            bool mines = MineWatch.Any(), meteors = MeteorWatch.Any();           // (both looked at: each keeps its own list)
            bool flies = !(Bob && Plugin.JumpingSpiderDamselflies.Value);        // Bob hunts them (JumpingSpiderDamsel.cs); the others keep clear
            if (!(mines || meteors) || InFlight || stunNormalizedTimer > 0f) return false;
            Vector3 from = transform.position, mine; string what; float safe;
            // eating (8 s on the spot): only a meteor coming down on it makes it leave the meal (a mine it lets be, as before)
            if (mood == Mood.Eat && !(meteors && MeteorWatch.Near(from, out mine, out safe))) return false;
            bool wasEating = mood == Mood.Eat;
            if (mood == Mood.Perch)
            {   // on a wall, trunk or ledge in a meteor's way: down first, then (next look, on the ground) the leap clear
                if (!meteors || !MeteorWatch.Near(from, out mine, out safe)) return false;
                ComeDown(MeteorWatch.LastWhat + " is coming down " + Flat(from, mine).ToString("0.0") + " m away");
                onHull = hullHas = shelterHas = shelterIn = false;           // (as RecallUpdate does: its spot is free for others)
                mineRest = Time.time + 0.2f;
                return true;
            }
            if (mood == Mood.Latch)
            {
                if (victim == null || victim.isInsideFactory || !Danger(victim.transform.position, MineDanger, out mine, out what, out safe, flies)) return false;
                Vector3 away = victim.transform.position - mine; away.y = 0f;
                if (away.sqrMagnitude < 0.25f) { away = -victim.transform.forward; away.y = 0f; }
                Vector3 land = BelowRider(victim.transform.position + away.normalized * Mathf.Max(MineSafe, safe - Flat(victim.transform.position, mine)));
                fleeUntil = Time.time + 4f; fleeFrom = mine;
                StartExit(from, land, 0.6f, 1.2f);
                mineRest = Time.time + 2f;
                Plugin.Dbg("Jumping Spider: " + what + " by " + victim.playerUsername + " and leaps off their head, " + Vector3.Distance(from, land).ToString("0.0") + " m clear.");
                return true;
            }
            if (!Danger(from, MineDanger, out mine, out what, out safe, flies)) return false;
            bool meteor = !MineWatch.Near(from, MineDanger, out _, flies);        // (Danger looks at mines first)
            float[] rings = meteor ? MeteorRings : MineRings;
            Vector3 best = from, far = from; float bestLen = float.MaxValue, farD = Flat(from, mine);
            for (int r = 0; r < rings.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 30f * Mathf.Deg2Rad;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(from + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rings[r], out h, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 d = h.position - from;
                    if (d.y > 4f || d.y < -6f) continue;
                    float len = d.magnitude;
                    if (Flat(h.position, mine) < MineSafe || Danger(h.position, MineSafe, out _, out _, out _, flies))
                    {
                        // a meteor too big to clear in one leap: the spot farthest from it, and again from there
                        if (meteor && Flat(h.position, mine) > farD + 2f && ArcClear(from, h.position, HopArc(from, h.position))) { far = h.position; farD = Flat(h.position, mine); }
                        continue;
                    }
                    if (len >= bestLen || !ArcClear(from, h.position, HopArc(from, h.position))) continue;
                    best = h.position; bestLen = len;
                }
            if (bestLen == float.MaxValue)
            {
                if (far == from) return false;                    // nowhere better in reach: look again in a moment
                best = far; bestLen = Vector3.Distance(from, far); what += " (not clear yet)";
            }
            helping = false; pouncing = false; prey = null; dancer = null; jamBox = null; watching = null; looking = null;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (wasEating) { huntAt = Time.time + UnityEngine.Random.Range(15f, 30f); what += " (leaving its meal)"; }   // (as when a meal ends: a rest before the next hunt)
            if (meteor) shelterHas = shelterIn = hullHas = false;   // its shelter may be in the way too: it picks one again, clear of the meteor (JumpingSpiderWeather.cs)
            leapFrom = from; leapTo = best;
            leapDur = Mathf.Clamp(bestLen / LeapSpeed, 0.45f, 1.1f); leapArc = HopArc(leapFrom, leapTo);
            hopping = true;
            if (agent != null) agent.enabled = false;
            if (FaceDangers) FaceWhileLeaping(mine);             // it keeps its eyes on it: a leap backwards or sideways (JumpingSpiderSideways.cs)
            SetMood(Mood.Hop);
            mineRest = Time.time + (meteor ? 0.2f : 1.5f);           // a meteor: straight on with the next leap if it is still not clear
            Plugin.Dbg("Jumping Spider: " + what + " " + Flat(from, mine).ToString("0.0") + " m away and leaps " + bestLen.ToString("0.0") + " m" + (meteor ? " (its kill zone reaches " + safe.ToString("0.0") + " m)." : " clear."));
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
        internal static float OnMineRange = 1.2f;        // ...and the game tells nobody they are still on it: a living player this near (flat) keeps it primed

        // a living player standing on (or right by) a game mine that has beeped: it will go off when they step off, however long that takes
        private static bool SomeoneOn(Vector3 mine)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null) return false;
            foreach (GameNetcodeStuff.PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                Vector3 d = p.transform.position - mine;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                if (d.sqrMagnitude < OnMineRange * OnMineRange) return true;
            }
            return false;
        }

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
            EnemyAI fly = c as EnemyAI;                                   // a damselfly (Poll): gone when it dies
            if (fly != null) return fly.isEnemyDead;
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
            DamselPoll();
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

        // a damselfly (AlterKI's mod) diving at someone is "primed" like a mine, for as long as it keeps chasing: 11 m is its blast, the jumper only
        // needs to be out of its 4.5 m for enemies, and it is not chasing the jumper anyway
        private static void DamselPoll()
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null || !Plugin.JumpingSpiderDamselflies.Value || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) return;
            foreach (EnemyAI e in rm.SpawnedEnemies)
                if (WebShot.IsDamselfly(e) && !e.isEnemyDead && e.currentBehaviourStateIndex == 1 && e.stunNormalizedTimer <= 0f) Prime(e, 0.5f, "a damselfly");
        }

        internal static bool LastWasFly;

        internal static bool Any()
        {
            Poll();
            for (int k = primed.Count - 1; k >= 0; k--)
            {
                if (Time.time > primedUntil[k] && !Gone(primed[k]) && primed[k] is Landmine && SomeoneOn(primed[k].transform.position)) primedUntil[k] = Time.time + 1f;
                if (Time.time > primedUntil[k] || Gone(primed[k])) { primed.RemoveAt(k); primedUntil.RemoveAt(k); }
            }
            return primed.Count > 0;
        }

        // the nearest primed mine within r (flat, and not far above or below)
        internal static bool Near(Vector3 p, float r, out Vector3 mine, bool flies = true)
        {
            mine = Vector3.zero; float bd = r * r; bool found = false; LastWasFly = false;
            for (int k = 0; k < primed.Count; k++)
            {
                Component c = primed[k];
                if (c == null || (!flies && c is EnemyAI)) continue;
                Vector3 m = c.transform.position, d = m - p;
                if (Mathf.Abs(d.y) > 5f) continue;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; mine = m; found = true; LastWasFly = c is EnemyAI; }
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
