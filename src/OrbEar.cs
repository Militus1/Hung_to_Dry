// The orb weaver's hearing (Militus, 27 Dec: "make it react to noise and fast movement, so someone moving slower could avoid getting
// grabbed"). Being under the web is no longer enough by itself: what a player does there decides how soon the spider comes for them.
//  - running, leaping or landing: almost at once (RunSecs)
//  - walking: WalkSecs
//  - talking on the voice chat: TalkSecs
//  - crouch-moving or standing still, without talking: safe for a while, found after OrbQuietSeconds under the web (0 = never)
// Touching the web still sets it off at once (OrbWeaverAI.Look). While it runs out to drop it only keeps after a player it can still hear.
// Judged by how far they really moved: isSprinting is only set on the player's own game. isCrouching does reach the host.
// Owner side only, nothing is sent. One per spider. Log tag [ORBEAR].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class OrbEar
    {
        private const float MovingAbove = 1.2f;   // m/s: slower than this is standing still (as WebFeel and TrapdoorFootfalls)
        private const float RunningAbove = 6f;    // m/s: a joiner's walk measured 3.3 to 5.4, their sprint as low as 7 (JumpingSpiderHabits.cs)
        private const float LeapAbove = 4f;       // m/s up or down: a jump or a landing, not a stair
        private const float TeleportAbove = 25f;  // m/s
        private const float RunSecs = 0.3f, WalkSecs = 1f, TalkSecs = 3f;
        private const float ForgetSecs = 5f;      // a full alarm fades away in this long
        private const float SampleEvery = 0.1f, Stale = 0.8f;
        private const float MostPerLook = 0.2f;   // s: a hitch, or a moment out of its sight, is not all counted against them
        private const float TalkHold = 1f;        // s: the gaps between words still count as talking

        private enum Sound { Still, Sneaking, Talking, Walking, Running }

        private sealed class Player
        {
            public Vector3 Pos;
            public float At = -100f, Flat, Up, TalkedAt = -100f;
            public Sound Sound;
            public float HeardAt = -100f, Loud, Quiet;   // Loud and Quiet fill to 1
            public Sound Logged;
            public float LoggedAt;
        }

        private readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();

        // Call about every 0.1 s for each player under the sheet. True = the spider has them.
        internal bool Notices(PlayerControllerB p)
        {
            Player s = Sample(p);
            float gap = Time.time - s.HeardAt;
            if (gap < SampleEvery) return false;
            s.HeardAt = Time.time;
            if (gap > Stale)
            {
                // They have been away (or the spider was busy): the alarm has faded by that much. Counting starts again next look.
                s.Loud = Mathf.Max(0f, s.Loud - gap / ForgetSecs);
                s.Quiet = Mathf.Max(0f, s.Quiet - gap / ForgetSecs);
                return false;
            }

            float counted = Mathf.Min(gap, MostPerLook);
            float quietSecs = OrbWeaverSettings.QuietSeconds.Value;
            if (s.Sound >= Sound.Talking)
                s.Loud += counted / (s.Sound == Sound.Running ? RunSecs : s.Sound == Sound.Walking ? WalkSecs : TalkSecs);
            else
                s.Loud = Mathf.Max(0f, s.Loud - counted / ForgetSecs);
            if (quietSecs > 0f) s.Quiet += counted / quietSecs;

            if (s.Sound != s.Logged && Time.time - s.LoggedAt >= 1f)
            {
                s.Logged = s.Sound; s.LoggedAt = Time.time;
                Plugin.Log.LogInfo("[ORBEAR] player " + p.playerClientId + " under a web: " + Describe(s) + ".");
            }
            if (s.Loud < 1f && s.Quiet < 1f) return false;
            Plugin.Log.LogInfo("[ORBEAR] has player " + p.playerClientId + ": " + (s.Loud >= 1f ? Describe(s) : "too long under the web") + ".");
            s.Loud = s.Quiet = 0f;
            return true;
        }

        // Is this player giving themselves away right now? (Asked while the spider runs out to drop.)
        internal bool Hears(PlayerControllerB p)
        {
            return Sample(p).Sound >= Sound.Talking;
        }

        private static string Describe(Player s)
        {
            return s.Sound.ToString().ToLowerInvariant() + " (" + s.Flat.ToString("0.0") + " m/s along, " + s.Up.ToString("0.0") + " m/s up or down)";
        }

        private Player Sample(PlayerControllerB p)
        {
            Player s;
            if (!players.TryGetValue(p.playerClientId, out s)) players[p.playerClientId] = s = new Player();
            float dt = Time.time - s.At;
            if (dt < SampleEvery) return s;
            Vector3 now = p.transform.position, step = now - s.Pos;
            s.Pos = now; s.At = Time.time;
            if (dt > Stale || step.magnitude / dt > TeleportAbove) { s.Flat = s.Up = 0f; }
            else
            {
                // (half the old value: a joiner's position arrives in steps)
                s.Up = Mathf.Lerp(s.Up, Mathf.Abs(step.y) / dt, 0.5f);
                step.y = 0f;
                s.Flat = Mathf.Lerp(s.Flat, step.magnitude / dt, 0.5f);
            }
            bool moving = s.Flat > MovingAbove;
            if (p.voicePlayerState != null && p.voicePlayerState.IsSpeaking) s.TalkedAt = Time.time;
            if (s.Up > LeapAbove) s.Sound = Sound.Running;
            else if (moving && !p.isCrouching) s.Sound = s.Flat > RunningAbove ? Sound.Running : Sound.Walking;
            else if (Time.time - s.TalkedAt < TalkHold) s.Sound = Sound.Talking;
            else s.Sound = moving ? Sound.Sneaking : Sound.Still;
            return s;
        }
    }
}
