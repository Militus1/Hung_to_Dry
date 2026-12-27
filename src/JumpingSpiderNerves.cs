// Bob's nerves at the Company (Militus, 25 Dec 2026). When the thing behind the counter stirs (its warning rumble, or an attack) the named
// jumping spider gets behind its favourite, away from the counter, and keeps low; riding a head, it ducks down behind the head.
// The host moves it (it walks on CompanyNav.cs's NavMesh). The keeping low and the duck are worked out on every game from the game's own
// warning and attack, which every game gets, so nothing is sent. Log tag: [BOBNERVE].
using System;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SpiderNerves
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetHidesFromCompany", true,
                "At the Company, when the thing behind the counter stirs, the named jumping spider hides behind its favourite crewmate, or ducks down if it is riding a head.");
        }

        internal static float Lasts = 6f;            // s he stays nervous after a warning rumble or an attack
        private static float until, nextLook;
        private static DepositItemsDesk desk;

        internal static DepositItemsDesk Desk
        {
            get
            {
                if (desk == null && (Time.time >= nextLook || Time.time < nextLook - 2f))
                {
                    nextLook = Time.time + 2f;
                    desk = UnityEngine.Object.FindObjectOfType<DepositItemsDesk>();
                }
                return desk;
            }
        }

        // (there is only a counter at the Company)
        internal static bool Stirring
        {
            get
            {
                if (On == null || !On.Value || !CompanyNav.AtCompany(StartOfRound.Instance) || Desk == null) return false;
                if (desk.attacking) until = Time.time + Lasts;
                return Time.time < until;
            }
        }

        internal static void Heard()
        {
            if (Time.time >= until) Plugin.Dbg("Jumping Spider: [BOBNERVE] the counter stirs.");
            until = Time.time + Lasts;
        }
    }

    [HarmonyPatch(typeof(DepositItemsDesk), "MakeWarningNoiseClientRpc")]
    internal static class SpiderNervesPatch
    {
        private static void Postfix()
        {
            try { SpiderNerves.Heard(); }
            catch (Exception e) { Plugin.WarnThrottled("bobnerve", "[BOBNERVE] failed (" + e.Message + ")"); }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal static float NerveBehind = 1.2f;          // m behind the favourite, seen from the counter
        internal static float NerveClear = 11.2f;          // never nearer the counter than this (CompanyNav stops about 11 m out)
        internal static float NerveReach = 40f;            // how far off a crewmate can be for him to run behind them
        internal static float NerveBack = 0.14f, NerveDown = 0.08f;   // riding: how far back and down he ducks on the head, m
        private Vector3 nerveLast;
        private float nerveMoved, nerveDuck;

        // every game, once a frame: is he keeping low
        private bool NerveLow
        {
            get
            {
                if ((transform.position - nerveLast).sqrMagnitude > 0.0001f) nerveMoved = Time.time;
                nerveLast = transform.position;
                return !isEnemyDead && SpiderPet.Is(this) && SpiderNerves.Stirring && (mood == Mood.Latch || (mood == Mood.Calm && fetchStep == FetchStep.None && Time.time - nerveMoved > 0.3f));
            }
        }

        // every game, riding: down behind the head while it stirs
        private void NerveSeat(ref Vector3 at, Quaternion rot)
        {
            nerveDuck = Mathf.MoveTowards(nerveDuck, SpiderPet.Is(this) && SpiderNerves.Stirring ? 1f : 0f, Time.deltaTime * 5f);
            at -= rot * new Vector3(0f, NerveDown, NerveBack) * nerveDuck;
        }

        // host, from the AI interval, after everything that matters more. True = he is getting behind somebody, or is there
        private bool NerveInterval()
        {
            if (fetchStep != FetchStep.None || SpiderFetch.Carrying(this) || mood != Mood.Calm || !SpiderPet.Is(this) || Recalled || DangerStands || Time.time < fleeUntil || !SpiderNerves.Stirring) return false;
            PlayerControllerB behind = NerveWho();
            if (behind == null) return false;
            Vector3 from = SpiderNerves.Desk.deskObjectsContainer.transform.position, away = behind.transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return false;
            Vector3 spot = from + away.normalized * Mathf.Max(away.magnitude + NerveBehind, NerveClear);
            spot.y = behind.transform.position.y;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(spot, out hit, 4f, agent.areaMask)) return false;
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if ((hit.position - transform.position).sqrMagnitude < 0.25f) FollowHold();
            else FollowWalk(hit.position, RunMost);
            base.DoAIInterval();
            return true;
        }

        // his favourite if they are out there; if not, the nearest crewmate who is
        private PlayerControllerB NerveWho()
        {
            PlayerControllerB fav = SpiderFavourite.Player;
            if (NerveOut(fav)) return fav;
            PlayerControllerB best = null; float bd = NerveReach;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!NerveOut(p)) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        private bool NerveOut(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isInHangarShipRoom && Vector3.Distance(transform.position, p.transform.position) < NerveReach;
        }
    }
}
