// Bob chases a torch or laser pointer spot: a player standing still and moving the light about near him while he is idle, and he
// walks after the spot and pounces on it, until he tires of it. Host only; the walking and the leaps reach the other games the
// usual way. Anything that matters more (every interval before this one in AttackInterval, the ship leaving, the horn, following
// through a door) ends the game. Log tag: [LIGHTPLAY].
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SpiderLightPlay
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetChasesLight", true,
                "Shine a torch or laser pointer spot on the floor or a wall near your named jumping spider, stand still and move it about: it chases the spot and pounces on it until it tires.");
        }
    }

    public partial class JumpingSpiderAI
    {
        private const float LightNear = 7f;          // a spot this near him can catch his eye
        private const float LightReach = 20f;        // how far a beam is followed to its spot
        private const float LightMoved = 0.4f, LightJumped = 6f;   // the spot moved this much since the last look (and not further: that is a new spot)
        private const float LightStood = 0.3f;       // the one holding it moved less than this: it is being waved, not carried along
        private const float LightPlayFor = 15f, LightBored = 2.5f, LightLost = 1f;
        private const float LightRest = 40f, LightShortRest = 8f;
        private const int LightPounces = 4;
        private const float ClaimStale = 0.8f;       // the game has not had an AI interval this long: something else has him

        private PlayerControllerB lightBy;           // whose spot he is after (null: no game on)
        private Vector3 lightDot;
        private struct LightWatch { public Vector3 Spot, By; public int Stirs; }   // a holder at the last look
        private readonly System.Collections.Generic.Dictionary<PlayerControllerB, LightWatch> lightSeen = new System.Collections.Generic.Dictionary<PlayerControllerB, LightWatch>();
        private int lightLeaps;
        private float lightLookAt, lightUntil, lightStillSince, lightSeenAt, lightLeapAt, lightRestUntil, lightBeat;

        // the torch or laser pointer this player has on: any item slot, then the utility slot
        private static FlashlightItem LitTorch(PlayerControllerB p)
        {
            if (p.ItemSlots != null)
                foreach (GrabbableObject g in p.ItemSlots) { FlashlightItem f = g as FlashlightItem; if (f != null && f.isBeingUsed) return f; }
            FlashlightItem u = p.ItemOnlySlot as FlashlightItem;
            return u != null && u.isBeingUsed ? u : null;
        }

        // where this player's light lands, if it is on and on something near him (not on him)
        private bool LightSpot(PlayerControllerB p, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInHangarShipRoom || p.gameplayCamera == null || p.isInsideFactory == isOutside) return false;
            FlashlightItem torch = LitTorch(p);
            if (torch == null || torch.flashlightBulb == null) return false;
            // the beam goes the way the player looks (as TarantulaSpider.InTorchBeam found: the bulb's own forward does not)
            Transform eyes = p.gameplayCamera.transform;
            RaycastHit hit;
            if (!Physics.Raycast(eyes.position, eyes.forward, out hit, Mathf.Min(torch.flashlightBulb.range, LightReach), StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            if (Vector3.Distance(hit.point, transform.position) > LightNear || Mathf.Abs(hit.point.y - transform.position.y) > 2.5f) return false;
            Vector3 toMe = transform.position + Vector3.up * 0.3f - eyes.position;
            if (lightBy == null && toMe.magnitude < hit.distance + 0.5f && Vector3.Angle(eyes.forward, toMe) < 8f) return false;     // shone on him, not beside him (to start; he walks into it later)
            spot = hit.point;
            return true;
        }

        private bool LightPlaying { get { return lightBy != null && mood == Mood.Calm && Time.time - lightBeat < ClaimStale; } }   // (Update turns him to the spot)

        // a game is under way, pounces included: calm-time errands wait for it (danger and helping the crew do not)
        internal bool LightGameOn { get { return lightBy != null && Time.time < lightUntil; } }

        private bool LightCalm() { return NoticeCalm() && !RunUrgent; }

        // free for one of these reactions; what counts as hurry or danger is each one's own
        private bool NoticeCalm()
        {
            return SpiderPet.Is(this) && CatCalm() && !StartOfRound.Instance.shipIsLeaving && !HornBound && !DoorBound && Time.time >= fleeUntil
                && tripStep == TripStep.None
                && followStep != FollowStep.ToDoor && followStep != FollowStep.ToExit;
        }

        private void LightStop(string why, float rest)
        {
            if (lightBy == null) return;
            Plugin.Dbg("[LIGHTPLAY] over (" + why + "), after " + lightLeaps + " pounces.");
            lightBy = null; lightSeen.Clear(); lightRestUntil = Time.time + rest;
        }

        // host, every AI interval (AttackInterval). True = it has dealt with this interval itself.
        private bool LightPlayInterval()
        {
            if (SpiderLightPlay.On == null || !SpiderLightPlay.On.Value) { LightStop("switched off", 0f); return false; }
            // half way through a leap of the game: it goes on
            if (Jumping || InFlight || mood == Mood.Aim || mood == Mood.Landed) return lightBy != null;   // (claimed, or following through a door would drop)
            if (!LightCalm()) { LightStop("something else", LightShortRest); return false; }
            if (lightBy == null) { LightLook(); if (lightBy == null) return false; }
            // back from a pounce (or anything else): the spot gets its time again
            if (Time.time - lightBeat > ClaimStale) lightSeenAt = lightStillSince = Time.time;
            lightBeat = Time.time;

            Vector3 spot;
            if (LightSpot(lightBy, out spot))
            {
                if ((spot - lightDot).sqrMagnitude > LightMoved * LightMoved) { lightDot = spot; lightStillSince = Time.time; }
                lightSeenAt = Time.time;
            }
            if (Time.time >= lightUntil || lightLeaps >= LightPounces) { LightStop("tired", LightRest); return false; }
            if (Time.time - lightSeenAt > LightLost) { LightStop("the spot is gone", LightShortRest); return false; }
            if (Time.time - lightStillSince > LightBored) { LightStop("the spot stopped moving", LightShortRest); return false; }

            watching = null; looking = null; movingTowardsTargetPlayer = false;
            nextHop = Time.time + 5f;                                   // no idle hop away in the middle of it
            float far = Vector3.Distance(transform.position, lightDot);
            NavMeshHit ground;
            if (far > 1.2f && far < 4.5f && Time.time >= lightLeapAt)
            {
                lightLeapAt = Time.time + 1.5f;                          // a blocked arc is not tried again at once
                if (NavMesh.SamplePosition(lightDot, out ground, 1.5f, NavMesh.AllAreas) && QueueJumps(new[] { JumpStep.Ground(ground.position) }, "pounces on the light"))
                {
                    lightLeaps++; lightLeapAt = Time.time + 2.5f;
                    lightBeat = 0f;                                      // (mid-leap: grace again when he lands)
                    return true;
                }
            }
            if (far > 1f) { if (agent.speed <= 0f) agent.speed = WalkSpeed; SetDestinationToPosition(lightDot, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // no game on: has somebody started waving a spot near him? Every holder is followed on their own, so a still torch
        // does not stand in the way of somebody else's.
        private void LightLook()
        {
            if (Time.time < lightRestUntil || Time.time < lightLookAt) return;
            lightLookAt = Time.time + 0.4f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                Vector3 spot;
                if (!LightSpot(p, out spot)) { if (p != null) lightSeen.Remove(p); continue; }
                LightWatch was;
                bool stirred = false;
                if (lightSeen.TryGetValue(p, out was))
                {
                    float moved = Vector3.Distance(spot, was.Spot);
                    stirred = moved > LightMoved && moved < LightJumped && Vector3.Distance(p.transform.position, was.By) < LightStood;
                }
                int stirs = stirred ? was.Stirs + 1 : 0;
                lightSeen[p] = new LightWatch { Spot = spot, By = p.transform.position, Stirs = stirs };
                if (stirs < 2) continue;                                // twice running: no passing sweep
                LightStart(p, spot);
                return;
            }
        }

        private void LightStart(PlayerControllerB p, Vector3 spot)
        {
            lightBy = p; lightDot = spot; lightLeaps = 0; lightSeen.Clear();
            lightUntil = Time.time + LightPlayFor; lightStillSince = lightSeenAt = Time.time; lightLeapAt = Time.time + 0.6f;
            Plugin.Dbg("[LIGHTPLAY] " + SpiderPet.Name + " is after " + p.playerUsername + "'s " + LitTorch(p).itemProperties.itemName + " spot.");
        }
    }
}
