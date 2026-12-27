// The orb weaver stunned or knocked off its web (25 Dec, Militus: "stun pose needs work"): it drops on its line, lands on its belly and lies
// with its legs drawn up round it, knees up and toes curled in, each leg its own way. Only what is SHOWN: the phase times and the point that
// players hit and scan are unchanged. The unevenness is seeded from the network id, so every game shows the same pose.
using UnityEngine;

namespace SpiderCocoon
{
    // Where the body is drawn while it is down: a fall under gravity from wherever it was, a small bounce, then belly on the floor.
    internal sealed class OrbStunPose
    {
        private const float Gravity = 14f, BounceSecs = 0.3f, BounceHeight = 0.07f, CurlSecs = 0.6f, StandSecs = 0.8f;
        private bool on;
        private Vector3 start;
        private float since, fallSecs;

        internal void Reset() { on = false; }
        internal float Curl01 { get { return OrbWeaverAI.Ease((Time.time - since) / CurlSecs); } }

        // Getting up: the climb starts from a point above the floor, so the body is eased up to it from where it lay. 't' is the time since
        // the climb began; the climb itself takes as long as before.
        internal static float StandUp(float floorY, float climbStartY, float scale, float t)
        {
            return (floorY - OrbWeaverModel.BellyHeight * scale + 0.01f - climbStartY) * (1f - OrbWeaverAI.Ease(t / StandSecs));
        }

        // 'shown': where it was drawn last frame; 'floor': the floor point under it; 'landed': first seen already hiding, so no fall.
        internal Vector3 Place(Vector3 shown, Vector3 floor, float scale, bool landed)
        {
            float rest = floor.y - OrbWeaverModel.BellyHeight * scale + 0.01f;   // the model's origin is below its belly: the lowest part of the body touches the floor
            if (!on)
            {
                on = true;
                since = Time.time - (landed ? 10f : 0f);
                start = landed || shown == Vector3.zero ? new Vector3(floor.x, rest, floor.z) : shown;
                fallSecs = Mathf.Sqrt(2f * Mathf.Max(0f, start.y - rest) / Gravity);
            }
            float t = Time.time - since;
            float u = fallSecs > 0f ? Mathf.Clamp01(t / fallSecs) : 1f;
            float y = t < fallSecs ? start.y - 0.5f * Gravity * t * t
                    : rest + BounceHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - fallSecs) / BounceSecs));
            return new Vector3(Mathf.Lerp(start.x, floor.x, u), y, Mathf.Lerp(start.z, floor.z, u));
        }
    }

    internal sealed partial class OrbLegs
    {
        private static float Roll(ulong seed, int leg, int k)
        {
            float v = Mathf.Sin((seed % 997UL) * 12.9898f + leg * 78.233f + k * 37.719f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        // The stunned pose, 'amount' 0..1 from the rest pose. Heights are measured from the underside of the body, so it looks the same in the
        // air and on the floor.
        internal void Stun(float amount, ulong seed)
        {
            foreach (Leg g in legs) { g.Femur.localRotation = Quaternion.identity; g.Shin.localRotation = Quaternion.identity; g.Foot.localRotation = Quaternion.identity; }
            if (amount <= 0f) return;
            Vector3 up = spiderRoot.up, centre = spiderRoot.position;
            for (int i = 0; i < legs.Count; i++)
            {
                Leg g = legs[i];
                float s = g.Femur.lossyScale.x, a = Mathf.Clamp01(amount * 1.35f - Roll(seed, i, 0) * 0.35f);   // not all at once
                a = a * a * (3f - 2f * a);
                Vector3 hip = g.Femur.position, restKnee = g.Shin.position, restAnkle = g.Foot.position, restFoot = g.Foot.TransformPoint(g.End) - restAnkle;
                Vector3 outward = restAnkle - centre; outward -= up * Vector3.Dot(outward, up);
                outward = Quaternion.AngleAxis((Roll(seed, i, 1) - 0.5f) * 22f, up) * outward.normalized;   // keeps the fan of the legs
                bool sprawled = Roll(seed, i, 2) > 0.75f;                                                    // a leg or two left lying further out
                float reach = Mathf.Lerp(0.5f, 0.82f, Roll(seed, i, 3)) + (sprawled ? 0.35f : 0f);
                float height = sprawled ? 0.09f : Mathf.Lerp(0.13f, 0.26f, Roll(seed, i, 4));                // the ankle above the floor, model units
                float over = Vector3.Dot(hip - centre, up) - OrbWeaverModel.BellyHeight * s;                 // the hip above the floor, metres
                Vector3 ankle = hip + up * (height * s - over) + outward * (reach * s);
                // the toe curls back in under the knee, down to the floor
                float length = restFoot.magnitude, down = Mathf.Clamp((height - 0.04f) * s, 0f, length * 0.9f);
                Vector3 inward = Quaternion.AngleAxis((Roll(seed, i, 5) - 0.5f) * (sprawled ? 140f : 70f), up) * -outward;
                Vector3 curled = inward * Mathf.Sqrt(length * length - down * down) - up * down;
                float twitch = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 2.1f + Roll(seed, i, 6) * 6.28f)), 40f) * a;   // now and then one leg jerks
                curled = Vector3.Slerp(curled, up * length, twitch * 0.12f);

                Vector3 restPole = restKnee - (hip + restAnkle) * 0.5f, pole = (up + outward * 0.35f).normalized;
                Bend(g, Vector3.Lerp(restAnkle, ankle, a), Vector3.Slerp(restPole.normalized, pole, a), Vector3.Slerp(restFoot, curled, a));
            }
        }

        // Two-bone solve from the rest pose: the ankle to 'ankle', the knee bending towards 'pole', the foot pointing along 'foot'.
        private static void Bend(Leg g, Vector3 ankle, Vector3 pole, Vector3 foot)
        {
            Vector3 hip = g.Femur.position, restKnee = g.Shin.position;
            float l1 = (restKnee - hip).magnitude, l2 = (g.Foot.position - restKnee).magnitude;
            Vector3 reach = ankle - hip; float d = Mathf.Clamp(reach.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f);
            Vector3 axis = reach.normalized;
            pole -= axis * Vector3.Dot(pole, axis);
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            Vector3 knee = hip + axis * a + pole.normalized * h;
            g.Femur.rotation = Quaternion.FromToRotation(restKnee - hip, knee - hip) * g.Femur.rotation;
            g.Shin.rotation = Quaternion.FromToRotation(g.Foot.position - g.Shin.position, hip + axis * d - g.Shin.position) * g.Shin.rotation;
            g.Foot.rotation = Quaternion.FromToRotation(g.Foot.TransformPoint(g.End) - g.Foot.position, foot) * g.Foot.rotation;
        }
    }
}
