// Crew bite, second half (part of [Venom] VenomByCrew): a venom bite with another player close by does not end the attack. The
// spider goes straight for that second player with damage bites while the venom works on the first, then goes back and wraps them.
// The host picks the second player and says when the hunt ends, so every game agrees; whichever game owns the spider steers it.
// The second player's own game gives the bites (SpiderAttackPatch), as every bite is given by the bitten player's game.
using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class CrewFollowUp
    {
        private const float MaxSeconds = 20f;        // a hunt never lasts longer than this
        private const float SecondAwayMeters = 20f;  // the second player this far from the spider has got away
        private const float FirstAwayMeters = 25f;   // the spider never strays this far from the first (it must be able to walk back)
        private const int HurtEnough = 2;            // health the spider loses in the hunt before it gives it up
        private const float ReturnSeconds = 40f;     // how long the second player's body is watched for after the hunt

        private sealed class Hunt
        {
            internal int First, Second, StartHp;
            internal float Began;
            internal bool Over;                      // no more bites; the spider is on its way back to the first
        }

        private static readonly Dictionary<SandSpiderAI, Hunt> Hunts = new Dictionary<SandSpiderAI, Hunt>();

        // When each spider last gave one of these damage bites on this game (the bitten player's).
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, System.Runtime.CompilerServices.StrongBox<float>> DamageBites
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, System.Runtime.CompilerServices.StrongBox<float>>();

        // For a damage bite in a hunt, or while another player waits to be wrapped: false if the last one was under
        // CrewBiteGapSeconds ago, else true and the time is taken as this bite's.
        internal static bool TakeBiteGap(SandSpiderAI s)
        {
            System.Runtime.CompilerServices.StrongBox<float> last = DamageBites.GetValue(s, k => new System.Runtime.CompilerServices.StrongBox<float>(float.NegativeInfinity));
            if (Time.time - last.Value < Plugin.CrewBiteGapSeconds.Value) return false;
            last.Value = Time.time;
            return true;
        }

        // True while this spider is after a second player: it must not be steered to, or grab, the first one meanwhile.
        internal static bool Hunting(SandSpiderAI s)
        {
            Hunt h;
            return s != null && Hunts.TryGetValue(s, out h) && !h.Over;
        }

        // Every game, at a venom bite (SpiderHitSyncPatch). Only the host does anything: it picks the second player, if any.
        internal static void OnVenomBite(SandSpiderAI s, PlayerControllerB first)
        {
            try
            {
                if (!Net.IsHost || !CrewBite.Applies(s) || Plugin.VenomSeconds.Value < 0.5f || Hunting(s) || !Cocoon.IsVenomed(first)) return;
                // not during a stalking grab (the chase would break it), and not while it still owes someone else a visit
                if (Ceiling.Grabbing(s) || Cocoon.HasAnotherToFetch(s, first)) return;
                PlayerControllerB second = null;
                float best = Plugin.VenomCrewMeters.Value;
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (p == first || !CanBeHunted(s, p)) continue;
                    float d = Vector3.Distance(p.transform.position, s.transform.position);
                    if (d > best || !Cocoon.SpiderCanWalkTo(s, p.transform.position)) continue;
                    best = d; second = p;
                }
                if (second != null) SpiderVenomStore.SendFollowUp(s, (int)second.playerClientId, (int)first.playerClientId);
            }
            catch (Exception e) { CaughtLog.Once(e, "crew follow-up start"); }
        }

        private static bool CanBeHunted(SandSpiderAI s, PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && !Cocoon.IsCocooned(p) && !Cocoon.IsVenomed(p) && !Cocoon.IsImmune(p)
                && !Cocoon.IsDormant(p) && Cocoon.PositionOutdoors(p.transform.position) == Cocoon.SpiderOutdoors(s);
        }

        // Every game, from the host's message.
        internal static void Start(SandSpiderAI s, int second, int first)
        {
            if (s == null) return;
            bool running = Hunts.ContainsKey(s);
            Hunts[s] = new Hunt { First = first, Second = second, StartHp = s.enemyHP, Began = Time.time };
            SpiderAvoidWeaponPatch.Release(s);
            Plugin.Log.LogInfo("[HTD-CREW2] player " + first + " is venomed; the spider goes for player " + second + ".");
            if (!running) CocoonRunner.Run(Run(s));
        }

        // Every game, from the host's message.
        internal static void End(SandSpiderAI s, int why)
        {
            Hunt h;
            if (s == null || !Hunts.TryGetValue(s, out h) || h.Over) return;
            h.Over = true;
            Plugin.Log.LogInfo("[HTD-CREW2] hunt of player " + h.Second + " over (" + Why(why) + "); back to player " + h.First + ".");
            if (!s.IsOwner || s.isEnemyDead) return;
            PlayerControllerB first = Net.Player(h.First);
            if (first == null || first.isPlayerDead) return;
            if (Cocoon.IsCocooned(first)) Cocoon.WalkToCollapsed(h.First);
            else if (Cocoon.IsVenomed(first)) Chase(s, first);
        }

        private const int WhyDead = 1, WhyAway = 2, WhyHurt = 3, WhyTime = 4, WhyFirstGone = 5, WhyCaught = 6;

        private static string Why(int why)
        {
            return why == WhyDead ? "second player dead" : why == WhyAway ? "got away" : why == WhyHurt ? "the spider was hurt"
                : why == WhyTime ? "out of time" : why == WhyFirstGone ? "first player freed or gone" : "second player caught or gone";
        }

        // Host: why the hunt should end now, or 0.
        private static int EndReason(SandSpiderAI s, Hunt h)
        {
            PlayerControllerB first = Net.Player(h.First), second = Net.Player(h.Second);
            if (first == null || first.isPlayerDead || !first.isPlayerControlled || (!Cocoon.IsVenomed(first) && !Cocoon.IsCocooned(first))) return WhyFirstGone;
            if (second != null && second.isPlayerDead) return WhyDead;
            if (!CanBeHunted(s, second)) return WhyCaught;
            if (Vector3.Distance(s.transform.position, second.transform.position) > SecondAwayMeters
                || Vector3.Distance(s.transform.position, first.transform.position) > FirstAwayMeters) return WhyAway;
            if (h.StartHp - s.enemyHP >= HurtEnough) return WhyHurt;
            return Time.time - h.Began > MaxSeconds ? WhyTime : 0;
        }

        private static IEnumerator Run(SandSpiderAI s)
        {
            WaitForSeconds wait = new WaitForSeconds(0.2f);
            Hunt h;
            while (s != null && !s.isEnemyDead && Hunts.TryGetValue(s, out h) && Time.time - h.Began < MaxSeconds + ReturnSeconds)
            {
                try { Tick(s, h); }
                catch (Exception e) { CaughtLog.Once(e, "crew follow-up"); }
                yield return wait;
            }
            Hunts.Remove(s);
        }

        private static void Tick(SandSpiderAI s, Hunt h)
        {
            // The game picks up the body of the player a spider was chasing when they die. This one stays where it fell,
            // so the spider's mouth is free for the first player.
            PlayerControllerB second = Net.Player(h.Second);
            if (second != null && second.isPlayerDead && s.currentlyHeldBody != null && s.currentlyHeldBody == second.deadBody)
            {
                s.CancelSpoolingBody();
                s.turnBodyIntoWebCoroutine = null;
                SpiderVenomStore.LetGoOfCorpse(s, ref s.currentlyHeldBody);
            }
            if (h.Over) return;
            if (Net.IsHost)
            {
                int why = EndReason(s, h);
                if (why != 0) { SpiderVenomStore.SendFollowUpEnd(s, why); return; }
            }
            else if (Time.time - h.Began > MaxSeconds + 2f) { End(s, WhyTime); return; }   // the host's message got lost
            if (s.IsOwner && s.stunNormalizedTimer <= 0f && second != null && !second.isPlayerDead) Chase(s, second);
        }

        private static void Chase(SandSpiderAI s, PlayerControllerB who)
        {
            if (s.currentBehaviourStateIndex != 2) s.SwitchToBehaviourState(2);
            s.targetPlayer = who;
            s.watchFromDistance = false;
            s.chaseTimer = Plugin.GameChaseSeconds;
        }

        // The bitten player's own game (SpiderAttackPatch). True = this touch is the hunt's business: the second player
        // is bitten for damage, past the bite cooldown that still keeps everyone else safe.
        internal static bool TryBite(SandSpiderAI s, Collider other, ref float sinceHit, bool spooling)
        {
            Hunt h;
            if (s == null || !Hunts.TryGetValue(s, out h) || h.Over) return false;
            PlayerControllerB p = s.MeetsStandardPlayerCollisionConditions(other, spooling);
            if (p == null) return false;
            // anyone else is left alone until the hunt is over, so no third player collapses with nobody coming for them
            if ((int)p.playerClientId != h.Second || Cocoon.IsCocooned(p) || Cocoon.IsVenomed(p) || Cocoon.IsImmune(p)) return true;
            if (sinceHit <= 1f || !TakeBiteGap(s)) return true;
            sinceHit = 0f;
            int damage = Plugin.HardMode.Value && SpiderVenomStore.Spent(s) ? Mathf.Max(Plugin.CrewBiteDamage.Value, SpiderVenomStore.SpentBiteDamage) : Plugin.CrewBiteDamage.Value;
            Plugin.Log.LogInfo("[HTD-CREW2] follow-up bite on player " + h.Second + " for " + damage + ".");
            SpiderVenomStore.OrdinaryBite(s, p, damage);
            return true;
        }
    }

    internal static partial class Cocoon
    {
        // True while this spider has this unhung cocoon to fetch or is carrying it. A dropped one counts for as long as the cocoon
        // lasts (it may wait while the spider is busy with someone else; the safety release ends it), unless the spider has given
        // it up for good. The Drop message tells every game that.
        private static bool StillToFetch(SandSpiderAI s, CocoonState st)
        {
            if (st.Player == null || st.Player.isPlayerDead) return false;
            if (!st.Dropped || !st.NoRegrab) return true;
            return st.Player.deadBody != null && s.currentlyHeldBody == st.Player.deadBody;
        }

        // This spider has a player other than 'first' who is venomed, or wrapped and not hung yet.
        internal static bool HasAnotherToFetch(SandSpiderAI s, PlayerControllerB first)
        {
            int firstId = (int)first.playerClientId;
            foreach (KeyValuePair<int, SandSpiderAI> kv in VenomSpider)
                if (kv.Value == s && kv.Key != firstId && Venomed.Contains(kv.Key)) return true;
            foreach (KeyValuePair<int, CocoonState> kv in Active)
                if (kv.Value.Spider == s && kv.Key != firstId && !kv.Value.Hung && StillToFetch(s, kv.Value)) return true;
            return false;
        }

        // Spider owner: go and fetch a player who collapsed while the spider was busy with someone else.
        internal static void WalkToCollapsed(int victimId)
        {
            CocoonState st;
            if (!Active.TryGetValue(victimId, out st) || st == null || st.Hung || st.Spider == null || st.Player == null || st.Player.deadBody == null) return;
            if (st.Spider.currentlyHeldBody == st.Player.deadBody) return;
            CocoonRunner.Run(SpiderApproach(st));
        }
    }
}
