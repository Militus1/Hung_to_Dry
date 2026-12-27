// The legs closing round the prey before the whip (Militus, 26 Dec: "fully wrap its legs around the player before yoinking them").
// Pure maths, so it can be checked outside the game against the model's real joints (handoff_orbhug\hugcheck). Each leg is laid out in
// rings round the player's upright axis: every joint is a set distance out from it and further round than the one before, so a leg goes
// round the player and never through them. The spider hangs head down at their back.
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OrbHug
    {
        internal const float FootSpan = 3f;           // the spider's span, as OrbWeaverAI.FootSpan
        internal const float Secs = 1.0f, ReachSecs = 0.35f, CloseSecs = 0.4f;   // the whole embrace; getting into place; shutting (then held shut)
        private const float StandingEye = 2.35f;      // a standing player's eyes above their feet
        private const float BodyHeight = 1.75f;       // the spider's model origin above the player's feet
        private static readonly float[] Heights = { 0.75f, 1.1f, 1.45f, 1.8f };   // where each pair closes, front pair (lowest) first
        private static readonly float[] Closed = { 0.78f, 0.62f, 0.48f };          // knee, ankle, toe: metres out from the player's axis
        private static readonly float[] Open = { 1.0f, 1.45f, 1.9f };              // the same with the legs held wide

        // How much of a standing player's height they are now (crouched = lower).
        internal static float Size(float eye) { return Mathf.Clamp(eye / StandingEye, 0.55f, 1f); }

        // Where the spider's model origin goes. 'back' = the level way from the player to the spider.
        internal static Vector3 BodyAt(Vector3 feet, Vector3 back, float size) { return feet + Vector3.up * (BodyHeight * size); }

        // One leg's joints in the world. 'close' 0 = held wide, 1 = shut round them. Bone lengths are kept exactly.
        internal static void Leg(Vector3 hip, float l1, float l2, float l3, Vector3 feet, Vector3 back, int pair, float size, float close,
            out Vector3 knee, out Vector3 ankle, out Vector3 toe)
        {
            Vector3 across = Vector3.Cross(Vector3.up, back), from = hip - feet;
            float side = Vector3.Dot(from, across) < 0f ? -1f : 1f;
            float x = Vector3.Dot(from, across) * side, z = Vector3.Dot(from, back);
            float r = Mathf.Max(0.05f, Mathf.Sqrt(x * x + z * z)), turn = Mathf.Atan2(x, z);
            float level = feet.y + Heights[pair - 1] * size + side * 0.07f, y = hip.y;   // left and right a little apart: they overlap in front without meeting
            knee = Next(Mathf.Lerp(hip.y, level, 0.3f), l1, 0);
            ankle = Next(level, l2, 1);
            toe = Next(level, l3, 2);

            Vector3 Next(float want, float length, int k)
            {
                float rise = Mathf.Clamp(want - y, -0.95f * length, 0.95f * length), chord = Mathf.Sqrt(length * length - rise * rise);
                float next = Mathf.Clamp(Mathf.Lerp(Open[k], Closed[k], close), Mathf.Abs(r - chord) + 0.001f, r + chord - 0.001f);
                turn += Mathf.Acos(Mathf.Clamp((r * r + next * next - chord * chord) / (2f * r * next), -1f, 1f));
                r = next; y += rise;
                return new Vector3(feet.x, y, feet.z) + across * (side * r * Mathf.Sin(turn)) + back * (r * Mathf.Cos(turn));
            }
        }
    }
}
