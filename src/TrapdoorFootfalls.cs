// Trip-line silk strikes on footsteps (Trello "Trip-line silk strikes on footsteps"). The trapdoor spider's silk lines reach out to the
// feeler webs (TrapdoorSpiderAI.TouchBand); this decides how much of that reach a player's feet carry: walking or running is felt all the
// way out, sneaking (crouched and moving) only half way, and standing still only on the lid's own edge. Same stillness rule as the bunker
// spider's WebFeel (a speed under MovingAbove is standing still). Owner side only, nothing is sent. Log tag [TRIPSTRIKE].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrapdoorFootfalls
    {
        private const float MovingAbove = 1.2f;   // m/s: slower than this is standing still (WebFeel uses the same)
        private const float StillBand = 0.45f;    // a foot on the lid's edge is felt even by a still player (the old edge band)
        private const float SneakShare = 0.5f;    // of the silk's reach, how far a sneaking player is felt
        private const float TeleportAbove = 25f;  // m/s: a faster jump than any run is a teleport
        private const float RunningAbove = 8f;    // m/s: walking is 4.6, sprinting 10 to 12 (isSprinting is only set on the player's own game, so the host judges by position)

        private struct Sample
        {
            internal Vector3 Pos;
            internal float Time, Speed;
        }

        private static readonly Dictionary<ulong, Sample> LastSample = new Dictionary<ulong, Sample>();

        // How far from the burrow's middle this player is felt (metres, flat).
        internal static float Reach(PlayerControllerB p, float lidRadius, float silkBand)
        {
            if (!Plugin.TrapdoorFootfalls.Value) return lidRadius + silkBand;
            if (SpeedOf(p) <= MovingAbove) return lidRadius + Mathf.Min(silkBand, StillBand);
            return lidRadius + (p.isCrouching ? silkBand * SneakShare : silkBand);
        }

        // For the log line when a strike starts: how the player was moving.
        internal static string Describe(PlayerControllerB p)
        {
            if (!Plugin.TrapdoorFootfalls.Value) return "footfalls off";
            if (SpeedOf(p) <= MovingAbove) return "standing still (" + SpeedOf(p).ToString("0.0") + " m/s)";
            if (p.isCrouching) return "sneaking";   // (isCrouching on a joiner is unconfirmed: the log shows it)
            return (SpeedOf(p) > RunningAbove ? "running" : "walking") + " (" + SpeedOf(p).ToString("0.0") + " m/s)";
        }

        private static float SpeedOf(PlayerControllerB p)
        {
            ulong id = p.playerClientId;
            Vector3 pos = p.transform.position;
            float time = Time.time, speed = 0f;
            if (LastSample.TryGetValue(id, out Sample last))
            {
                float dt = time - last.Time;
                if (dt < 0.1f) return last.Speed;
                if (dt < 0.8f)
                {
                    Vector3 step = pos - last.Pos;
                    step.y = 0f;
                    speed = step.magnitude / dt;
                    if (speed > TeleportAbove) speed = 0f;   // a teleport, not a step (sprinting is 10 to 12 m/s, measured in game)
                }
            }
            LastSample[id] = new Sample { Pos = pos, Time = time, Speed = speed };
            return speed;
        }
    }
}
