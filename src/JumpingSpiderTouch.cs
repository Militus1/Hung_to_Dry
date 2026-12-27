// The named jumping spider (Bob) touches a pointing player's fingertip. A player doing the point emote (standing; the game does not
// allow emotes while crouching) within a few metres makes it walk up and reach one front leg up to the tip of their pointing hand,
// like the 'finger touch' picture. The host decides and announces it as a mood (Mood.Touch, the victim = the pointer); every game
// finds the fingertip on its own copy of that player and bends the front leg to it (JumpingSpiderLegs.cs: TouchW / TouchTarget).
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // Who is doing the point emote, and where their fingertip is
    internal static class SpiderPointing
    {
        // Like the dance (JumpingSpiderDance.cs): the game tells the other players that somebody is emoting but not which emote, so each
        // game tells the host while its own player is pointing.
        internal const string Name = "HungToDry.JumpingSpiderPointer";
        private static readonly Dictionary<ulong, float> Told = new Dictionary<ulong, float>();
        private static float nextTell; private static bool telling;

        private static bool OwnPoint(PlayerControllerB p)
        {
            return p.performingEmote && p.playerBodyAnimator != null && p.playerBodyAnimator.GetInteger("emoteNumber") == 2;       // 1 = dance, 2 = pointing
        }

        internal static bool Pointing(PlayerControllerB p)
        {
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) return false;
            if (GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController) return OwnPoint(p);
            float when;
            return p.performingEmote && Told.TryGetValue(p.actualClientId, out when) && Time.time - when < 1.5f && Time.time >= when;
        }

        internal static void Tick()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.IsServer || !nm.IsConnectedClient || nm.CustomMessagingManager == null) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool now = me != null && me.isPlayerControlled && !me.isPlayerDead && OwnPoint(me);
            if (now == telling && (!now || Time.time < nextTell)) return;
            telling = now; nextTell = Time.time + 0.4f;
            using (var w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(now);
                nm.CustomMessagingManager.SendNamedMessage(Name, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        internal static void OnPointer(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                bool now; reader.ReadValueSafe(out now);
                if (now) Told[sender] = Time.time; else Told.Remove(sender);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Jumping Spider pointer message failed: " + e.Message); }
        }

        // The point emote holds the LEFT arm out ahead. The fingertip is read off the posed hand on this game's copy of that player: a
        // player sees their own first-person arms, everyone else the body model. Looking down swings the own arms back towards the
        // player (0.38 m ahead instead of 1.1), so where to stand is worked out from the body model on every game. These offsets
        // (metres: ahead, to the player's right, up from their feet; the body model looking level, 25 Dec) are only for a missing bone.
        internal static float Ahead = 1.1f, Right = -0.29f, Up = 2.01f;
        private static readonly Dictionary<PlayerControllerB, Transform> BodyFingers = new Dictionary<PlayerControllerB, Transform>(),
            ArmFingers = new Dictionary<PlayerControllerB, Transform>();

        private static Transform Finger(PlayerControllerB p, bool own)
        {
            var cache = own ? ArmFingers : BodyFingers;
            Transform found;
            if (cache.TryGetValue(p, out found) && found != null) return found;
            foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "finger2.L.001_end") continue;                    // the pointing finger's tip
                if (InOwnArms(t, p.transform) == own) return cache[p] = t;
            }
            return null;
        }

        // is this bone part of the first-person arms rather than the body model?
        private static bool InOwnArms(Transform bone, Transform player)
        {
            for (Transform u = bone.parent; u != null && u != player; u = u.parent)
                if (u.name == "ScavengerModelArmsOnly") return true;
            return false;
        }

        // the way the player's body faces (flat)
        internal static Vector3 Forward(PlayerControllerB p)
        {
            Transform body = p.thisPlayerBody != null ? p.thisPlayerBody : p.transform;
            Vector3 fwd = body.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) { fwd = p.transform.forward; fwd.y = 0f; }
            return fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
        }

        // asSeen: where this game draws the hand (your own arms, for yourself); false: the body model, the same on every game
        internal static bool Tip(PlayerControllerB p, out Vector3 tip, bool asSeen = true)
        {
            tip = Vector3.zero;
            if (p == null) return false;
            Transform finger = Finger(p, asSeen && GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController);
            if (finger != null && Pointing(p)) { tip = finger.position; return true; }
            Vector3 fwd = Forward(p);
            tip = p.transform.position + fwd * Ahead + Vector3.Cross(Vector3.up, fwd) * Right + Vector3.up * Up;
            return true;
        }
    }

    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.TouchCooldown 5'
        internal static float TouchCooldown = 30f, TouchRange = 9f, TouchStand = 0.15f, TouchHoldSeconds = 2.6f, TouchGiveUp = 14f;
        internal static float TouchRearAbove = 0.8f;                           // a fingertip higher than this above its feet: it rears up
        internal static bool TouchAnyJumper = false;                         // false: only the named one (Bob); true for tests with a wild jumper
        private float touchReadyAt, touchSeen, touchMissing, touchReachedAt;
        private float touchW; private Vector3 touchAim;
        private bool touchReached, touchNoStop;
        private int touchSide; private bool touchPicked;       // host: the fingertip is to be on its right (1) or left (-1), 0 = no room for either
        private Vector3 touchWas; private float touchYaw, touchStill;     // every game: how long it has stood and not turned

        // Host, from the AI interval before the mood switch. True = the touch has the spider (walking up, reaching, or just starting).
        private bool TouchUpdate()
        {
            if (!IsOwner || !(SpiderPet.Is(this) || TouchAnyJumper)) return false;
            if (mood == Mood.Touch) return TouchRun();
            if (touchNoStop && agent != null) { agent.stoppingDistance = 0.3f; touchNoStop = false; }   // as it was (JumpingSpiderEnemy.cs)
            bool free = (mood == Mood.Calm || mood == Mood.Greet) && Time.time >= touchReadyAt && Time.time >= fleeUntil && stunNormalizedTimer <= 0f
                && agent != null && agent.enabled && agent.isOnNavMesh;
            if (!free) { touchSeen = 0f; return false; }
            PlayerControllerB best = null; float bd = TouchRange;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!SpiderPointing.Pointing(p) || !Fair(p) || Avoiding(p)) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < bd && Mathf.Abs(p.transform.position.y - transform.position.y) < 3f && Clear(p)) { bd = d; best = p; }
            }
            if (best == null) { touchSeen = 0f; return false; }
            if (touchSeen <= 0f) { touchSeen = Time.time; return false; }
            if (Time.time - touchSeen < 0.4f) return false;                      // pointing for a moment first
            touchSeen = 0f; touchMissing = 0f; touchReached = false; touchPicked = false; touchSide = 0;
            victim = best; watching = best; looking = null; hopping = false;
            touchReadyAt = Time.time + TouchCooldown;
            if (mood == Mood.Greet) greetReadyAt = Time.time + GreetCooldown;
            SetMood(Mood.Touch);
            Plugin.Dbg("Jumping Spider: reaches to touch " + best.playerUsername + "'s pointing hand.");
            return true;
        }

        private bool TouchRun()
        {
            PlayerControllerB p = victim;
            touchMissing = SpiderPointing.Pointing(p) ? 0f : touchMissing + Time.deltaTime;
            float t = Time.time - moodAt;
            bool done = !Fair(p) || stunNormalizedTimer > 0f || touchMissing > 1.2f || t > TouchGiveUp || Time.time < fleeUntil
                || Vector3.Distance(p.transform.position, transform.position) > TouchRange + 3f
                || (touchReached && Time.time - touchReachedAt > TouchHoldSeconds);
            if (done)
            {
                ignored = p; ignoreSince = Time.time; watching = null; nextMove = 0f; touchReached = false;
                SetMood(Mood.Calm);
                Plugin.Dbg("Jumping Spider: done touching.");
                return false;
            }
            watching = p;
            Vector3 tip;
            SpiderPointing.Tip(p, out tip, false);                             // p is not null here (Fair passed)
            // The raised leg goes out to its own side (TouchDraw), so it stands with the fingertip out on that side, facing the player.
            // It picks the side as it arrives: the hand on its right if there is room (Militus's leg), else on its left, but it stays
            // where it is if it is already well placed. With no room on either it stands square on and only poses.
            Vector3 ahead = tip + SpiderPointing.Forward(p) * TouchStand; ahead.y = p.transform.position.y;
            if (!touchPicked && Flat(ahead - transform.position) < 1.8f) PickTouchSide(p, tip);
            Vector3 spot = touchSide != 0 ? TouchSpot(p, tip, touchSide) : ahead;
            bool there = Flat(spot - transform.position) <= (touchSide != 0 ? 0.15f : 0.4f) || WellPlaced(p, tip, touchReached ? 0.3f : 0.18f);
            if (!there)
            {
                moveTowardsDestination = true; agent.speed = 2.6f; agent.stoppingDistance = 0.05f; touchNoStop = true;
                SetDestinationToPosition(spot, false);
                touchReached = false;
            }
            else
            {
                moveTowardsDestination = false; movingTowardsTargetPlayer = false; agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
                if (!touchReached) { touchReached = true; touchReachedAt = Time.time; }
            }
            return true;
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // how far to the side of its middle the fingertip has to be for the raised foot to meet it (world)
        private float TouchReach { get { return TouchBeside * (model != null ? model.transform.lossyScale.x : 0.84f); } }

        // where to stand, facing the player, so that the fingertip is TouchReach to that side and TouchForward ahead
        private Vector3 TouchSpot(PlayerControllerB p, Vector3 tip, int side)
        {
            Vector3 at = tip + SpiderPointing.Forward(p) * TouchForward;
            for (int i = 0; i < 8; i++)                                 // which way it faces depends on where it stands: settle it
            {
                Vector3 f = p.transform.position - at; f.y = 0f; f.Normalize();
                at = tip - Vector3.Cross(Vector3.up, f) * (side * TouchReach) - f * TouchForward;
            }
            at.y = p.transform.position.y;
            return at;
        }

        // is the fingertip already to one side of it (or the picked side) about where the foot goes?
        private bool WellPlaced(PlayerControllerB p, Vector3 tip, float slack)
        {
            if (touchPicked && touchSide == 0) return false;
            Vector3 f = p.transform.position - transform.position; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) return false;
            f.Normalize();
            Vector3 to = tip - transform.position; to.y = 0f;
            float right = Vector3.Dot(to, Vector3.Cross(Vector3.up, f));
            return Mathf.Abs(Vector3.Dot(to, f) - TouchForward) < slack
                && (touchSide != 0 ? Mathf.Abs(right * touchSide - TouchReach) : Mathf.Abs(Mathf.Abs(right) - TouchReach)) < slack;
        }

        private void PickTouchSide(PlayerControllerB p, Vector3 tip)
        {
            int first = 1;
            if (WellPlaced(p, tip, 0.18f))              // already standing with it out on the left: leave it there
            {
                Vector3 f = p.transform.position - transform.position; f.y = 0f;
                if (Vector3.Dot(tip - transform.position, Vector3.Cross(Vector3.up, f)) < 0f) first = -1;
            }
            touchPicked = true; touchSide = 0;
            for (int side = first, tried = 0; tried < 2 && touchSide == 0; side = -side, tried++)
                if (CanStandAt(TouchSpot(p, tip, side), tip)) touchSide = side;
            string where;
            if (touchSide == 0) where = "ahead (no room either side).";
            else if (touchSide > 0) where = "on its right.";
            else where = "on its left.";
            Plugin.Dbg("Jumping Spider: touch stands with the fingertip " + where);
        }

        // on the floor mesh there, a straight walk to it, and nothing between it and the fingertip
        private bool CanStandAt(Vector3 at, Vector3 tip)
        {
            UnityEngine.AI.NavMeshHit hit;
            return UnityEngine.AI.NavMesh.SamplePosition(at, out hit, 0.6f, agent.areaMask) && Flat(hit.position - at) <= 0.15f
                && !UnityEngine.AI.NavMesh.Raycast(transform.position, hit.position, out hit, agent.areaMask)
                && !Physics.Linecast(at + Vector3.up * 0.5f, tip, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // The spider's own interval: keep it from wandering off while it is at it.
        private bool TouchInterval()
        {
            if (mood != Mood.Touch) return false;
            base.DoAIInterval();
            return true;
        }

        internal static float TouchNear = 0.45f;          // model units: a fingertip further left than this gets the left leg
        internal static float TouchForward = 0.3f;        // metres the fingertip is ahead of it when it stands to one side
        internal static float TouchBeside = 0.7f;         // model units to one side of the fingertip that it stands
        internal static float TouchOut = 0.5f;            // model units out from the middle that the raised foot goes, at least

        // Every game, from LateUpdate: the front leg reaching for the fingertip.
        private void TouchDraw()
        {
            if (legs == null) return;
            bool on = false;
            if (life != null && mood != Mood.Touch) life.Reach = false;          // or a later rear-up would be this tall one
            Vector3 tip;
            if (mood == Mood.Touch && SpiderPointing.Tip(victim, out tip))      // Tip is false for no victim
            {
                Vector3 body; SpiderPointing.Tip(victim, out body, false);      // near enough and which leg: from the body model, the same on every game
                Vector3 flat = body - transform.position; flat.y = 0f;
                Vector3 step = transform.position - touchWas; step.y = 0f;
                // (turning counts too: a joiner that picked the leg while it was still swinging round picked the wrong one, then swapped)
                bool settled = step.magnitude < 0.4f * Time.deltaTime && Mathf.Abs(Mathf.DeltaAngle(touchYaw, transform.eulerAngles.y)) < 40f * Time.deltaTime;
                touchStill = settled ? touchStill + Time.deltaTime : 0f;
                on = flat.magnitude < TouchStand + 1.0f && (touchStill > 0.2f || touchW > 0.01f);   // up to it and standing first
                touchAim = touchW <= 0.01f ? tip : Vector3.Lerp(touchAim, tip, 1f - Mathf.Exp(-6f * Time.deltaTime));   // smoothed: the tip moves with the player's turning
                float side = model.transform.InverseTransformPoint(body).x;                // model x: below 0 = its own left
                if (touchW <= 0.01f)
                {
                    legs.TouchLeft = side < -TouchNear;     // a hand near the middle gets the right leg on every game: each works the side out for itself
                    if (on) Plugin.Dbg("Jumping Spider: touch leg " + (legs.TouchLeft ? "left" : "right") + ", fingertip x " + side.ToString("0.00") + ".");
                }
                else if (Mathf.Abs(side) > TouchNear && legs.TouchLeft != (side < 0f)) on = false;   // crossed well over: this leg comes down first, then the other goes up
                // the leg goes up out to its own side, never across its face (Militus, 25 Dec)
                Vector3 aim = model.transform.InverseTransformPoint(touchAim);
                aim.x = (legs.TouchLeft ? -1f : 1f) * Mathf.Max(Mathf.Abs(aim.x), TouchOut);
                legs.TouchTarget = model.transform.TransformPoint(aim);
                if (life != null) { life.Calm = true; life.Telling = tip.y - transform.position.y > TouchRearAbove; life.Reach = life.Telling; }     // up on its back legs for a hand too high
            }
            touchWas = transform.position; touchYaw = transform.eulerAngles.y;
            Vector3 puma; bool left;
            if (mood != Mood.Touch && PointDraw(out puma, out left))           // in the ship, pointing at a feiopar (JumpingSpiderWarn.cs)
            {
                on = true;
                touchAim = touchW <= 0.01f ? puma : Vector3.Lerp(touchAim, puma, 1f - Mathf.Exp(-10f * Time.deltaTime));
                legs.TouchTarget = touchAim; legs.TouchLeft = left;
            }
            touchW = Mathf.MoveTowards(touchW, on ? 1f : 0f, 2.2f * Time.deltaTime);
            legs.TouchW = touchW * touchW * (3f - 2f * touchW);
        }
    }
}
