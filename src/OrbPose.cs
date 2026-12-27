// Smoothing of the orb weaver's animation (24 Dec). All of it is what is SHOWN: the snatch rule, the grab check and what players hit
// use the unblended positions.
using UnityEngine;

namespace SpiderCocoon
{
    // The body's place and turn are worked out from the phase and the time, so they can jump when the stage changes. At a change the
    // difference between what was shown and the new pose is kept and faded away, so the spider still follows the new pose at once.
    internal sealed class OrbBlend
    {
        private const float NoTurnSecs = 0.2f, HalfTurnSecs = 0.35f;   // a half turn needs a little longer than a small one
        private int stage;
        private bool shown;
        private Vector3 off, lastPos;
        private Quaternion turn, lastRot;
        private float since, secs;

        internal void Reset() { shown = false; secs = 0f; }

        internal void Apply(int now, ref Vector3 pos, ref Quaternion rot)
        {
            if (shown && now != stage)
            {
                off = lastPos - pos;
                turn = lastRot * Quaternion.Inverse(rot);
                since = Time.time;
                secs = Mathf.Lerp(NoTurnSecs, HalfTurnSecs, Quaternion.Angle(lastRot, rot) / 180f);
            }
            stage = now; shown = true;
            float elapsed = Time.time - since;
            if (secs > 0f && elapsed < secs)
            {
                float w = 1f - OrbWeaverAI.Ease(elapsed / secs);
                pos += off * w;
                rot = Quaternion.Slerp(Quaternion.identity, turn, w) * rot;
            }
            lastPos = pos; lastRot = rot;
        }
    }

    // The tug of war: the spider hauls and shifts, with a jerk each time the victim's struggling loosens the grip.
    internal sealed class OrbTug
    {
        private float lastGrip = -1f;
        internal float Kick { get; private set; }   // 1 at a pull from the victim, fading

        internal void Apply(ulong spider, float t, Vector3 across, ref Vector3 pos, ref Quaternion rot)
        {
            float grip = TrapdoorGrip.GripOf(spider);
            if (grip >= 0f && lastGrip >= 0f && grip < lastGrip - 0.01f) Kick = 1f;
            lastGrip = grip;
            Kick = Mathf.MoveTowards(Kick, 0f, Time.deltaTime * 4f);
            float fade = Mathf.Clamp01(t / 0.4f);
            pos += (Vector3.up * (0.05f * Mathf.Sin(t * 7f) + 0.14f * Kick) + across * (0.05f * Mathf.Sin(t * 4.3f))) * fade;
            rot = Quaternion.AngleAxis((4f * Mathf.Sin(t * 5.5f) + 8f * Kick) * fade, across) * rot;
        }

        internal void Reset() { lastGrip = -1f; Kick = 0f; }
    }
}
