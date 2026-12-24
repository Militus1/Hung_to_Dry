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

        // Where the fingertip is held, measured on the point emote (a fixed pose): this far ahead of the body, to the player's right, and up
        // from their feet (metres). The posed hand bones were no use: read from the code they stay by the body while the picture shows
        // the arm out ahead, so the tip is worked out from the body instead. Live with the kit: 'set SpiderPointing.Ahead 0.8'.
        internal static float Ahead = 0.8f, Right = 0.3f, Up = 1.3f;

        // the way the player's body faces (flat)
        internal static Vector3 Forward(PlayerControllerB p)
        {
            Transform body = p.thisPlayerBody != null ? p.thisPlayerBody : p.transform;
            Vector3 fwd = body.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) { fwd = p.transform.forward; fwd.y = 0f; }
            return fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
        }

        internal static bool Tip(PlayerControllerB p, out Vector3 tip)
        {
            tip = Vector3.zero;
            if (p == null) return false;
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
        private bool touchReached;

        // Host, from the AI interval before the mood switch. True = the touch has the spider (walking up, reaching, or just starting).
        private bool TouchUpdate()
        {
            if (!IsOwner || !(SpiderPet.Is(this) || TouchAnyJumper)) return false;
            if (mood == Mood.Touch) return TouchRun();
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
            touchSeen = 0f; touchMissing = 0f; touchReached = false;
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
            SpiderPointing.Tip(p, out tip);                                    // p is not null here (Fair passed)
            // it stands out ahead of the pointing hand, facing the player, one stand-off beyond the fingertip
            Vector3 spot = tip + SpiderPointing.Forward(p) * TouchStand; spot.y = p.transform.position.y;
            Vector3 flat = spot - transform.position; flat.y = 0f;
            if (flat.magnitude > 0.4f)
            {
                moveTowardsDestination = true; agent.speed = 2.6f;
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

        // The spider's own interval: keep it from wandering off while it is at it.
        private bool TouchInterval()
        {
            if (mood != Mood.Touch) return false;
            base.DoAIInterval();
            return true;
        }

        // Every game, from LateUpdate: the front leg reaching for the fingertip.
        private void TouchDraw()
        {
            if (legs == null) return;
            bool on = false;
            Vector3 tip;
            if (mood == Mood.Touch && SpiderPointing.Tip(victim, out tip))      // Tip is false for no victim
            {
                Vector3 flat = tip - transform.position; flat.y = 0f;
                on = flat.magnitude < TouchStand + 0.5f;                       // up to it first
                touchAim = touchW <= 0.01f ? tip : Vector3.Lerp(touchAim, tip, 1f - Mathf.Exp(-6f * Time.deltaTime));   // smoothed: the tip moves with the player's turning
                legs.TouchTarget = touchAim;
                legs.TouchLeft = model.transform.InverseTransformPoint(tip).x >= 0f;      // the leg on the far side from the hand (Matthew: switch the leg)
                if (life != null) { life.Calm = true; life.Telling = tip.y - transform.position.y > TouchRearAbove; life.Reach = life.Telling; }     // up on its back legs for a hand too high
            }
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
