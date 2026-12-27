// The jumping spider and manticoils (and snare fleas that have come outdoors, which StarlancerAIFix allows). Every so often a calm spider picks one that is on or near the ground, creeps up on it, crouches and
// pounces where it is heading. A catch rides in its mouth (JumpingSpiderCarry.cs) while it stands and eats; a miss just means trying again
// later. The host decides everything.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.HuntRange 40'
        internal static float HuntRange = 28f;                       // how far off it notices a manticoil
        internal static float HuntRestMin = 60f, HuntRestMax = 150f; // seconds after a meal before it hunts again
        internal static float EatSeconds = 8f, CoilSeconds = 0.6f, PounceReach = 8f;
        private const float PreyHigh = 3.5f, StalkSpeed = 2.2f, GiveUpAfter = 30f;

        // the prey: a manticoil (DoublewingAI) or a snare flea (CentipedeAI); see Catchable
        private EnemyAI prey; private float huntAt, preyHighFor, nextPreyLook; private bool pouncing, caught;
        private float eatFor = EatSeconds;      // shorter for a locust (JumpingSpiderLocusts.cs)

        // its appetite (host): 0 = full, 100 = starving. It hunts manticoils from HungryAt; a catch fills it up.
        internal static float HungryAt = 50f, BirdFills = 55f, SnakeFills = 20f, FleaFills = 35f;
        private float hunger = -1f;

        private void GetHungrier()
        {
            if (hunger < 0f) hunger = UnityEngine.Random.Range(25f, 70f);      // some turn up peckish, some do not
            hunger = Mathf.Min(100f, hunger + Time.deltaTime * Plugin.JumpingSpiderHungerPerMinute.Value / 60f);
        }

        private void Feed(float amount) { if (hunger >= 0f) hunger = Mathf.Max(0f, hunger - amount); }
        private bool Hungry { get { return !Plugin.JumpingSpiderHunger.Value || hunger >= HungryAt; } }
        private Vector3 preyLast, preyVel;

        // where the bird is drawn (the animation lifts its body well above the object itself)
        private static Vector3 PreyAt(EnemyAI e)
        {
            DoublewingAI d = e as DoublewingAI;
            return d != null && d.Body != null ? d.Body.position : e.transform.position;
        }

        private static string PreyName(EnemyAI e) { return e is CentipedeAI ? "snare flea" : "manticoil"; }

        // Something it can catch, on its own side of the doors and on or near the ground. A snare flea counts only while it is loose:
        // not up on a ceiling and not on somebody's head (outdoors the game kills a flea the moment it grabs a player anyway).
        private bool Catchable(EnemyAI e)
        {
            if (e == null || e.isEnemyDead || e.isOutside != isOutside || ApiLeftAlone.Contains(e)) return false;
            CentipedeAI flea = e as CentipedeAI;
            if (flea != null) { if (flea.clingingToCeiling || flea.clingingToPlayer != null) return false; }
            else if (!(e is DoublewingAI)) return false;
            return PreyAt(e).y - transform.position.y < PreyHigh && transform.position.y - PreyAt(e).y < 6f;
        }

        private bool LookForPrey()
        {
            if (LightGameOn || !Plugin.JumpingSpiderPrey.Value || !Hungry || Time.time < huntAt || Time.time < nextPreyLook || Time.time < fleeUntil || watching != null || looking != null || stunNormalizedTimer > 0f) return false;
            nextPreyLook = Time.time + 1f;
            if (huntAt <= 0f) { huntAt = Time.time + UnityEngine.Random.Range(10f, 30f); return false; }   // not the moment it appears
            EnemyAI best = null; float bd = HuntRange;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!Catchable(e)) continue;
                float far = Vector3.Distance(PreyAt(e), transform.position);
                if (far < bd) { bd = far; best = e; }
            }
            if (best == null) return false;
            prey = best; preyLast = PreyAt(best); preyVel = Vector3.zero; preyHighFor = 0f; caught = false; hopping = false;
            SetMood(Mood.Stalk);
            Plugin.Dbg("Jumping Spider: spots a " + PreyName(best) + " " + bd.ToString("0.0") + " m away, creeps up on it.");
            return true;
        }

        private void GiveUp(string why)
        {
            string what = prey != null ? PreyName(prey) : "prey";
            prey = null; huntAt = Time.time + 20f; nextMove = 0f;
            SetMood(Mood.Calm);
            Plugin.Dbg("Jumping Spider: gives up on the " + what + " (" + why + ").");
        }

        private void FollowPrey()
        {
            Vector3 now = PreyAt(prey);
            if (Time.deltaTime > 0f)
            {
                // its speed from frame to frame, capped at 14 m/s (a jump in position is not a speed) and smoothed, for aiming the pounce
                Vector3 v = (now - preyLast) / Time.deltaTime; if (v.magnitude > 14f) v = v.normalized * 14f;
                preyVel = Vector3.Lerp(preyVel, v, 0.15f);
            }
            preyLast = now;
        }

        private void StalkUpdate()
        {
            if (LookForSnakes()) { prey = null; return; }                 // a player in trouble comes first
            if (prey == null || prey.isEnemyDead) { GiveUp("it is gone"); return; }
            FollowPrey();
            Vector3 at = PreyAt(prey), to = at - transform.position;
            preyHighFor = Catchable(prey) ? 0f : preyHighFor + Time.deltaTime;
            if (preyHighFor > 2.5f) { GiveUp("it flew off"); return; }
            if (to.magnitude > HuntRange + 15f) { GiveUp("too far"); return; }
            if (Time.time - moodAt > GiveUpAfter) { GiveUp("took too long"); return; }
            if (stunNormalizedTimer > 0f || preyHighFor > 0f) return;
            Vector3 flat = to; flat.y = 0f;
            if (to.magnitude <= PounceReach && Vector3.Angle(transform.forward, flat) < 25f && ArcClear(transform.position, Ground(at, 6f), HopArc(transform.position, at)))
            {
                if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
                moveTowardsDestination = false;
                SetMood(Mood.Coil);
            }
        }

        private void CoilUpdate()
        {
            if (prey == null || prey.isEnemyDead || stunNormalizedTimer > 0f) { GiveUp("lost the moment"); return; }
            FollowPrey();
            if (Time.time - moodAt < CoilSeconds) return;
            Vector3 from = transform.position, at = PreyAt(prey);
            // aim where it will be when the leap arrives
            Vector3 aim = at;
            for (int i = 0; i < 3; i++)
            {
                Vector3 lead = preyVel * (Mathf.Clamp(Vector3.Distance(from, aim) / 12f, 0.35f, 0.7f) * 0.9f);
                if (lead.magnitude > 4f) lead = lead.normalized * 4f;
                aim = at + lead;
            }
            leapFrom = from; leapTo = Ground(aim, 6f);
            float len = Vector3.Distance(from, leapTo);
            leapDur = Mathf.Clamp(len / 12f, 0.4f, 0.7f); leapArc = 0.7f + 0.09f * len + Mathf.Max(0f, aim.y - leapTo.y);
            caught = false; pouncing = true; moveTowardsDestination = false;
            agent.enabled = false;
            SetMood(Mood.Pounce);
            Plugin.Dbg("Jumping Spider: pounces at the " + PreyName(prey) + " (" + len.ToString("0.0") + " m).");
        }

        // in the air
        private void PounceUpdate(Vector3 at, float t)
        {
            if (caught || prey == null || prey.isEnemyDead || t < 0.55f || Vector3.Distance(at + Vector3.up * 0.6f, PreyAt(prey)) > 2.4f) return;
            caught = true;
            keepCatch = KeepsThis(prey); catchBody = null;            // (kept, not eaten: JumpingSpiderCatch.cs)
            if (!keepCatch) Feed(prey is CentipedeAI ? FleaFills : BirdFills);
            var one = new List<EnemyAI> { prey };
            Grab(one, (keepCatch ? CatchHold + 3f : EatSeconds) + LandTime + (1f - t) * leapDur);   // (a kept one stays in the mouth until its body is there)
            SpiderGift.OurCatch(prey);                                  // (its own catch leaves no body)
            try { prey.HitEnemyOnLocalClient(10, Vector3.zero, null, true); if (!prey.isEnemyDead) prey.KillEnemyOnOwnerClient(false); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the catch went wrong: " + e.Message); }
            Plugin.Dbg("Jumping Spider: catches the " + PreyName(prey) + ".");
            HungToDry.HungToDryAPI.Jumper.PreyCaught(this, prey);
        }

        // landed after a pounce: eat, or shrug it off
        private void AfterPounce()
        {
            pouncing = false; nextMove = Time.time + 0.8f;
            if (caught) { eatFor = keepCatch ? CatchHold : EatSeconds; SetMood(Mood.Eat); keptAt = moodAt; Plugin.Dbg(keepCatch ? "[HTD-CATCH] holds on to it." : "Jumping Spider: eats."); }
            else { prey = null; huntAt = Time.time + 20f; SetMood(Mood.Calm); Plugin.Dbg("Jumping Spider: missed it."); }
        }

        private void EatUpdate()
        {
            if (keepCatch && moodAt == keptAt) { CatchUpdate(); return; }   // (only the meal it was caught for)
            if (Time.time - moodAt < eatFor) return;
            // with an appetite only a moment to digest (hunger holds it back); without, the long rest
            float rest = Plugin.JumpingSpiderHunger.Value ? UnityEngine.Random.Range(15f, 30f) : UnityEngine.Random.Range(HuntRestMin, HuntRestMax);
            prey = null; huntAt = Time.time + rest; nextMove = 0f;
            SetMood(Mood.Calm);
            Plugin.Dbg("Jumping Spider: done eating (hunger " + hunger.ToString("0") + ").");
        }

        private void HuntStandStill()
        {
            moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath();
        }

        // from the AI interval; true = dealt with
        private bool HuntInterval()
        {
            if (mood == Mood.Eat)
            {
                HuntStandStill();
                base.DoAIInterval(); return true;
            }
            if (mood != Mood.Stalk || prey == null) return false;
            watching = null;
            Vector3 at = PreyAt(prey);
            if (Vector3.Distance(at, transform.position) > PounceReach - 2f) { agent.speed = StalkSpeed; SetDestinationToPosition(Ground(at, 6f), false); }
            else HuntStandStill();
            base.DoAIInterval(); return true;
        }
    }
}
