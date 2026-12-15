using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // Badly hurt, it clears a space to get away (Matthew, 14 Dec 2026): the front legs come in level in front of it, then flick
    // out, and whoever they catch is sent flying (TarantulaFlick.cs). Once as it turns to flee, and again while it is mending if
    // somebody gets in front of it.
    public partial class TarantulaAI
    {
        internal const float FlickRaise = 0.3f, FlickCurl = 0.35f;                        // seconds: legs up level, curled in
        internal const float FlickTell = 0.75f, FlickSnap = 0.12f, FlickAfter = 0.45f;    // seconds: the whole wind-up, the flick, held out
        private const float FlickCool = 6f, FlickHalfArc = 75f, FlickHigh = 2.5f;
        private const float FlickOut = 2.8f, FlickOutReach = 1.5f;     // m: how far out of its burrow it comes to flick, and the reach that adds
        private static float FlickReach { get { return 3.1f * TarantulaHunt.K; } }         // about 4 m at 6 m across

        // The body behind it (Matthew, 14 Dec 2026: "needs to put more weight behind it"): it sits back, nose up, as the legs curl in,
        // then lurches forward as they are let loose. Its feet stay planted.
        private const float LeanBack = 11f, LeanIn = 9f, SitBack = 0.45f, Lurch = 0.8f;      // degrees nose up, nose down; m back, m forward
        private float flickPitch, flickPush;

        private float flickReady, flickYaw;
        private bool struck;

        internal void StartFlick(PlayerControllerB at)
        {
            Vector3 look = at != null ? at.transform.position - transform.position : transform.forward; look.y = 0f;
            flickYaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : transform.eulerAngles.y;
            struck = false; hasGoal = false; speedNow = 0f; CancelFeel();
            if (AtDen) flickYaw = homeYaw;      // at its burrow it can only flick out of the mouth: behind it is its own mound
            flickReady = Time.time + FlickCool;
            SetPhase(Attack.Flick); Roar();
            Plugin.Log.LogInfo("[TAFLICK] draws its front legs in" + (at != null ? " at player " + at.playerClientId : "") + ".");
        }

        // Owner, every frame while the flick is on.
        private void FlickFrame(float dt)
        {
            if (stunNormalizedTimer > 0f) { EndAttack(0f); return; }
            float t = Time.time - phaseAt;
            if (!struck)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, flickYaw, 0f), dt * 12f);
                if (t >= FlickTell)
                {
                    struck = true;
                    int hit = 0;
                    foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    {
                        if (!InFlick(p)) continue;
                        TarantulaFlick.Knock(p, p.transform.position - transform.position);
                        hit++;
                    }
                    Plugin.Log.LogInfo("[TAFLICK] flicks: " + hit + " caught.");
                }
            }
            if (t >= FlickTell + FlickSnap + FlickAfter) EndAttack(0f);
        }

        private bool AtDen { get { return den != null && FlatSqrFromHome() < SitWithin * SitWithin; } }

        // In front of it, close enough, and nothing solid between.
        private bool InFlick(PlayerControllerB p)
        {
            if (!TarantulaHunt.Prey(this, p) || TarantulaVenom.Busy(p) || Cocoon.IsImmune(p) || p.isInHangarShipRoom) return false;
            Vector3 to = p.transform.position - transform.position; float dy = Mathf.Abs(to.y); to.y = 0f;
            bool atDen = AtDen;
            Vector3 ahead = atDen ? Quaternion.Euler(0f, homeYaw, 0f) * Vector3.forward : transform.forward;
            float reach = atDen ? FlickReach + FlickOutReach : FlickReach;
            if (dy > FlickHigh || to.magnitude > reach || Vector3.Angle(ahead, to) > FlickHalfArc) return false;
            return !Walled(transform.position + Vector3.up * 0.8f, p.transform.position + Vector3.up);
        }

        // Its own burrow does not count: it stands in the mouth of it, and the inside of the mouth is solid.
        private bool Walled(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            foreach (RaycastHit hit in Physics.RaycastAll(from, way.normalized, way.magnitude, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                if (den == null || !hit.collider.transform.IsChildOf(den.transform)) return true;
            return false;
        }

        // Owner, while it is fleeing or mending: somebody in front of it is flicked out of the way.
        private bool FlickInTheWay()
        {
            if (Time.time < flickReady || FightHasIt) return false;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (InFlick(p)) { StartFlick(p); return true; }
            return false;
        }

        // Every game: how far the front legs are into the flick.
        private void FlickLegs(float dt)
        {
            bool on = Phase == Attack.Flick;
            float t = Time.time - phaseAt;
            float back = on ? Mathf.SmoothStep(0f, 1f, (t - 0.15f) / (FlickTell - 0.25f)) : 0f;
            float go = on ? Mathf.Clamp01((t - FlickTell) / FlickSnap) : 0f;
            float quick = 1f - Mathf.Exp(-(on ? 30f : 6f) * dt);      // sharp while it strikes, easing back afterwards
            flickPitch = Mathf.Lerp(flickPitch, Mathf.Lerp(-LeanBack * back, LeanIn, go), quick);
            flickPush = Mathf.Lerp(flickPush, Mathf.Lerp(-SitBack * back, Lurch, go), quick);
            if (legs == null) return;
            legs.FlickW = Mathf.MoveTowards(legs.FlickW, on ? 1f : 0f, dt * (on ? 4f : 3f));
            if (on) legs.FlickT = Time.time - phaseAt;
        }
    }
}
