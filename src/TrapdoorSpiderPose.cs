// Poses the trapdoor spider's own model (TrapdoorSpiderModel) for every phase: hidden head-up under the lid with its legs folded, rising
// head first, leaning out over its prey, gripping it, drawing back abdomen first, and slumped dead in the mouth of its burrow.
//
// The body follows one path through the hole: 'rise' 0 = hidden, about 0.5 = the front half out. It never comes all the way out, dead or alive.
// The path was checked on the model's own vertices so that nothing passes through the ground outside the lid.
//
// A leg is an azimuth and three elevations (thigh, shin, foot; degrees above the body's own level). Blending those numbers, instead of
// the joints' rotations, keeps every knee and ankle bending the natural way in between two poses: each segment points lower than the last.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class TrapdoorSpiderPose
    {
        private struct LegAngles
        {
            public float Az, Thigh, Shin, Foot;
            public LegAngles(float az, float thigh, float shin, float foot) { Az = az; Thigh = thigh; Shin = shin; Foot = foot; }
            public static LegAngles Lerp(LegAngles a, LegAngles b, float t)
            {
                return new LegAngles(Mathf.LerpAngle(a.Az, b.Az, t), Mathf.Lerp(a.Thigh, b.Thigh, t), Mathf.Lerp(a.Shin, b.Shin, t), Mathf.Lerp(a.Foot, b.Foot, t));
            }
        }

        private sealed class Leg
        {
            public int Number; public float Side;              // 0 the palps, 1 (front legs) to 4 (back); +1 right, -1 left
            public Vector3 Hip, RestTip;
            public readonly Transform[] Joints = new Transform[3];
            public readonly float[] Length = new float[3];
            public readonly Quaternion[] FromRest = new Quaternion[3];   // undoes the direction each segment was modelled in
        }

        // ---- poses (right legs; a left leg mirrors the azimuth), by leg number ----
        private static readonly LegAngles[] Folded = { default(LegAngles),
            new LegAngles(16f, 60f, -83f, -156f), new LegAngles(26f, 88f, -68f, -141f), new LegAngles(128f, 110f, -50f, -122f), new LegAngles(147f, 107f, -7f, -79f) };
        private static readonly LegAngles FlungWide = new LegAngles(32f, 50f, -8f, -38f);        // the front legs during the throw
        private static readonly float[] UnfoldsAt = { 0.22f, 0.28f, 0.42f, 0.60f, 0.66f };          // the rise at which each pair is clear of the rim
        // Dead: slumped forward in the hole (back half and back legs still down it), the two front pairs limp over the rim.
        private const float DeadPitch = 44f;
        private static readonly Vector3 DeadSlice = new Vector3(0f, 0.34f, 0.5f);                 // model units, as 'slice'
        private static readonly Vector2[] DeadFoot = { default(Vector2), new Vector2(0.7f, 2.5f), new Vector2(1.9f, 1.5f) };   // metres: sideways, ahead
        // The palps (the short feelers beside the fangs) are rigged like legs: tucked while hidden, thrown forward in the lunge, tapping at
        // a catch, working with the legs in the wrap, drooped when dead.
        private static readonly LegAngles PalpFolded = new LegAngles(12f, 55f, -70f, -140f), PalpFlung = new LegAngles(20f, 30f, -10f, -35f);
        private static readonly LegAngles PalpTap = new LegAngles(14f, 28f, -25f, -62f), PalpDead = new LegAngles(14f, 15f, -55f, -95f);

        // ---- the body's path, in model units (the hole's middle on the ground against the body) ----
        private const float NoseUpDeg = 82f, LeanDeg = 40f, OutDeg = 14f;
        private const float HiddenAt = 1.34f, HiddenBack = 0.38f, LeanBack = 0.44f;
        private const float FullReach = 1.2f, OutLift = 0.05f;                                   // metres: where the body stands at rise 1
        private static readonly Vector3 Jaws = new Vector3(0f, 0.04f, 0.88f);

        private const float FootUp = 0.045f;   // the foot's own thickness under its tip, model units
        private const float PlantAnkle = 15f, GripAnkle = 25f;
        // Where the gripping feet go, from the prey's feet (metres; x mirrored for the left leg, z towards away from the hole). Each foot
        // stays on its own side, wider apart than the legs are thick, so the pair never passes through each other.
        private static readonly Vector3 FrontGrip = new Vector3(0.5f, 1.2f, 0.25f);    // pair 1, round the shoulders
        private static readonly Vector3 SecondGrip = new Vector3(0.45f, 0.1f, -0.35f); // pair 2, round the shins once it is pulled in
        private const float SecondFrom = 2.0f, SecondAll = 1.5f;                       // prey's distance from the hole: pair 2 starts, holds fully
        private const float SecondLift = 0.3f;                                         // it swings up and over, not along the ground

        private readonly List<Leg> legs = new List<Leg>();
        private readonly float scale;          // metres per model unit
        private Vector3 slice;                 // the point of the body that is in the middle of the hole, level with the ground
        private Quaternion turn;               // the body against the strike direction
        private Vector3 offset;                // the body's origin from the hole's middle, along the strike direction, metres

        internal TrapdoorSpiderPose(Dictionary<string, Transform> made, Dictionary<string, Vector3[]> legPoints, float metresPerUnit)
        {
            scale = metresPerUnit;
            string[] segments = { "femur", "shin", "foot" };
            foreach (KeyValuePair<string, Vector3[]> e in legPoints)   // "leg1_L_" -> hip, knee, ankle, tip
            {
                Vector3[] at = e.Value;
                Leg leg = new Leg { Number = e.Key.StartsWith("palp") ? 0 : e.Key[3] - '0', Side = e.Key[5] == 'L' ? -1f : 1f, Hip = at[0], RestTip = at[3] };
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = at[i + 1] - at[i];
                    leg.Joints[i] = made[e.Key + segments[i]]; leg.Length[i] = d.magnitude;
                    leg.FromRest[i] = Quaternion.Inverse(Aim(Azimuth(d), Elevation(d)));
                }
                legs.Add(leg);
            }
        }

        private static float Azimuth(Vector3 d) { return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        private static float Elevation(Vector3 d) { return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; }
        private static Quaternion Aim(float az, float el) { return Quaternion.Euler(-el, az, 0f); }
        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        // An offset given for a right leg, mirrored on x for this leg's side.
        private static Vector3 OnSide(Vector3 v, Leg leg) { return new Vector3(v.x * leg.Side, v.y, v.z); }
        private static float GroundUnder(Leg leg, float[] groundUnder) { return groundUnder[leg.Side < 0f ? 0 : 1]; }
        // How far a pair that comes out to take hold is opened at this rise.
        private static float OpenToHold(float rise, float riseOut) { return Ease((rise - 0.2f) / (Mathf.Max(riseOut, 0.4f) - 0.2f)); }

        private void PlaceBody(float rise)
        {
            Vector3 rootOut = new Vector3(0f, OutLift, FullReach) / scale;
            Vector3 sliceOut = Quaternion.Inverse(Quaternion.Euler(-OutDeg, 0f, 0f)) * -rootOut;
            float last = Ease((rise - 0.68f) / 0.32f);
            float pitch = NoseUpDeg - LeanDeg * Ease((rise - 0.40f) / 0.36f) - (NoseUpDeg - LeanDeg - OutDeg) * last;
            float back = Mathf.Lerp(HiddenBack, LeanBack, Ease((rise - 0.3f) / 0.3f));
            slice = new Vector3(0f, Mathf.Lerp(back, sliceOut.y, last), Mathf.Lerp(HiddenAt, sliceOut.z, Mathf.Min(1f, rise / 0.74f)));
            turn = Quaternion.Euler(-pitch, 0f, 0f);
            offset = turn * -slice * scale;
        }

        private Vector3 ToStrike(Vector3 model) { return offset + turn * (model * scale); }          // model units -> metres from the hole, along the strike
        private Vector3 ToModel(Vector3 strike) { return Quaternion.Inverse(turn) * (strike - offset) / scale; }

        // The farthest the jaws get from the hole's middle with the body fully out.
        internal float MaxAhead { get { PlaceBody(0.64f); return ToStrike(Jaws).z; } }

        // How far out it must come for its jaws to be 'ahead' metres from the hole's middle.
        internal float RiseFor(float ahead)
        {
            float lo = 0.32f, hi = 0.64f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) * 0.5f;
                PlaceBody(mid);
                if (ToStrike(Jaws).z < ahead) lo = mid; else hi = mid;
            }
            return lo;
        }

        // Angles that put the tip of the foot on 'tip' (model units, body space). Shin and foot count as one bent link, so neither the
        // knee nor the ankle can come out bent backwards; a spot out of reach is pointed at instead.
        private static LegAngles Reach(Leg leg, Vector3 tip, float ankle)
        {
            Vector3 d = tip - leg.Hip;
            float flex = ankle * Mathf.Deg2Rad, thigh = leg.Length[0];
            float x = leg.Length[1] + leg.Length[2] * Mathf.Cos(flex), y = leg.Length[2] * Mathf.Sin(flex);
            float lower = Mathf.Sqrt(x * x + y * y), bow = Mathf.Atan2(y, x);
            float ahead = new Vector2(d.x, d.z).magnitude;
            // The longest reach is with the knee straight, not with thigh and the shin-foot chord in one line: there the shin alone would
            // be turned up by 'bow' from the thigh, a knee bent backwards (seen on the palps: -6 degrees, wrap).
            float stretched = thigh + leg.Length[1] + leg.Length[2] * Mathf.Cos(flex);
            float straight = Mathf.Sqrt(stretched * stretched + y * y);
            float far = Mathf.Clamp(Mathf.Sqrt(ahead * ahead + d.y * d.y), Mathf.Abs(thigh - lower) + 0.02f, Mathf.Min(thigh + lower - 0.002f, straight - 0.002f));
            float to = Mathf.Atan2(d.y, ahead);
            float hip = to + Mathf.Acos(Mathf.Clamp((thigh * thigh + far * far - lower * lower) / (2f * thigh * far), -1f, 1f));
            float shin = Mathf.Atan2(far * Mathf.Sin(to) - thigh * Mathf.Sin(hip), far * Mathf.Cos(to) - thigh * Mathf.Cos(hip)) + bow;
            float hipDeg = hip * Mathf.Rad2Deg, shinDeg = hipDeg - 90f + Mathf.DeltaAngle(hipDeg - 90f, shin * Mathf.Rad2Deg);
            return new LegAngles(Azimuth(d), hipDeg, shinDeg, shinDeg - ankle);
        }

        // Where a standing foot goes, metres from the hole along the strike: close to the rim while only the front half is out.
        private Vector3 Foothold(Leg leg, float full, float[] groundUnder)
        {
            Vector3 p = new Vector3(leg.RestTip.x * scale, 0f, leg.RestTip.z * scale + FullReach);
            if (leg.Number == 2) p = Vector3.Lerp(FrontFoothold(leg.Side), p, full);
            else if (leg.Number == 3) p = Vector3.Lerp(new Vector3(2.15f * leg.Side, 0f, -0.35f), p, full);
            p.y = FootUp * scale + (leg.Number == 2 ? GroundUnder(leg, groundUnder) : 0f);
            return p;
        }

        // Where foot 2 stands (metres from the hole along the strike, side -1 / +1) while the front half is out: for measuring the ground there.
        internal static Vector3 FrontFoothold(float side) { return new Vector3(2.0f * side, 0f, 1.35f); }

        // Which of the bunker spider's leg pairs each pair (1..4) takes its wrapping motion from, and where the two working pairs hold the
        // body from (metres from its middle; x mirrored for the left leg).
        private static readonly string[] SpoolPair = { null, "Tall", "Front", "Side", "Back" };
        private static readonly Vector3 WrapFront = new Vector3(0.8f, 0.05f, 0.15f), WrapSecond = new Vector3(0.95f, -0.2f, -0.2f);
        private const float WrapOwnSide = 0.3f;   // no foot is carried nearer the middle than this, so the legs do not cross

        // rise: how far out it is now; riseOut: how far out this strike goes; grip 0..1: the front pair (and, close in, the second pair) round 'prey' (metres from the hole
        // along the strike, its feet); dead 0..1: slumped with its legs curled. 'face' looks along the strike.
        internal void Apply(Transform body, Vector3 hole, Quaternion face, float rise, float riseOut, float grip, Vector3 prey, float dead, float[] groundUnder, float wrapAt)
        {
            // wrapAt: seconds into the wrap, below 0 when not wrapping. The pairs ease into the holds and out again.
            // (dying mid-wrap, wrapAt stands still and the hold fades out as it slumps)
            float wrap = wrapAt < 0f ? 0f : Ease(wrapAt / 0.3f) * Ease((SpoolBake.Length - wrapAt) / 0.3f) * (1f - dead);
            PlaceBody(rise);
            if (dead > 0f)
            {
                // tipped over about the point in the hole, not slid across: sliding dragged the folded back legs through the ground
                turn = Quaternion.Slerp(turn, Quaternion.Euler(-DeadPitch, 0f, 0f), dead);
                slice = Vector3.Lerp(slice, DeadSlice, dead);
                offset = turn * -slice * scale;
            }
            body.SetPositionAndRotation(hole + face * offset, face * turn);

            float full = Mathf.Clamp01((riseOut - 0.5f) / 0.5f);
            foreach (Leg leg in legs)
            {
                LegAngles folded = leg.Number == 0 ? PalpFolded : Folded[leg.Number], a;
                folded.Az *= leg.Side;
                float start = UnfoldsAt[leg.Number], end = leg.Number == 4 ? 1f : Mathf.Max(riseOut, start + 0.1f);
                float open = Ease((rise - start) / (end - start));
                if (leg.Number == 3) open *= Ease((riseOut - 0.64f) / 0.1f);   // leaning out it keeps its back half, and these legs, in the burrow
                if (leg.Number == 0) a = Palp(leg, grip, wrap, wrapAt);
                else if (leg.Number == 1)
                {
                    a = FlungWide; a.Az *= leg.Side;
                    if (grip > 0f)
                    {
                        Vector3 at = prey + OnSide(FrontGrip, leg);
                        if (wrap > 0f) at = Vector3.Lerp(at, WrapFoot(leg, WrapFront, wrapAt), wrap);
                        a = LegAngles.Lerp(a, Reach(leg, ToModel(at), GripAnkle), grip);
                    }
                }
                else
                {
                    Vector3 foot = Foothold(leg, full, groundUnder);
                    float w = leg.Number == 2 ? grip * Ease((SecondFrom - new Vector2(prey.x, prey.z).magnitude) / (SecondFrom - SecondAll)) : 0f;
                    if (w > 0f)
                    {
                        // (the foot's position is blended, not the joint angles: half-way angles can put it under the ground)
                        foot = Vector3.Lerp(foot, prey + OnSide(SecondGrip, leg), w);
                        foot.y += SecondLift * Mathf.Sin(Mathf.PI * w);
                        // the prey can be so close that this pair would still be folded in the burrow: it comes out to take hold
                        open = Mathf.Lerp(open, OpenToHold(rise, riseOut), w);
                    }
                    float ankle = Mathf.Lerp(PlantAnkle, GripAnkle, w);
                    if (wrap > 0f && leg.Number == 2)
                    {
                        // the second pair joins the work however far out the catch was taken
                        foot = Vector3.Lerp(foot, WrapFoot(leg, WrapSecond, wrapAt), wrap);
                        open = Mathf.Lerp(open, OpenToHold(rise, riseOut), wrap);
                        ankle = Mathf.Lerp(ankle, GripAnkle, wrap);
                    }
                    else if (wrap > 0f) foot += SpoolBake.Moved(SpoolPair[leg.Number], leg.Side, wrapAt) * wrap;
                    a = Reach(leg, ToModel(foot), ankle);
                }
                a = LegAngles.Lerp(folded, a, open);
                if (dead > 0f)
                {
                    LegAngles limp = folded;
                    if (leg.Number == 0) { limp = PalpDead; limp.Az *= leg.Side; }
                    else if (leg.Number <= 2) limp = Reach(leg, ToModel(new Vector3(DeadFoot[leg.Number].x * leg.Side, FootUp * scale, DeadFoot[leg.Number].y)), GripAnkle);
                    a = LegAngles.Lerp(a, limp, dead);
                }
                if (leg.Number <= 2) a = OnGround(leg, a, GroundUnder(leg, groundUnder));
                Set(leg, a);
            }
        }

        // The middle of the body being wrapped, as TrapdoorCatch holds it: just under the jaws.
        private Vector3 Held { get { return JawPoint + Vector3.down * 0.3f; } }

        private Vector3 WrapFoot(Leg leg, Vector3 hold, float u)
        {
            Vector3 p = Held + OnSide(hold, leg) + SpoolBake.Moved(SpoolPair[leg.Number], leg.Side, u);
            p.x = leg.Side * Mathf.Max(WrapOwnSide, p.x * leg.Side);
            return p;
        }

        // An open palp: flung forward in the lunge, feeling at the catch while it is held (the two taking turns), and in the wrap moving as
        // the bunker spider's front pair does.
        private LegAngles Palp(Leg leg, float grip, float wrap, float wrapAt)
        {
            LegAngles a = LegAngles.Lerp(PalpFlung, PalpTap, grip);
            float tap = grip * (1f - wrap) * Mathf.Sin(Time.time * 9f + (leg.Side < 0f ? 0f : Mathf.PI));
            a.Thigh += 9f * tap; a.Shin += 14f * tap; a.Foot += 18f * tap;
            a.Az *= leg.Side;
            if (wrap <= 0f) return a;
            Vector3 tip = ToStrike(Tip(leg, a)) + SpoolBake.Moved("Front", leg.Side, wrapAt) * (0.6f * wrap);
            return Reach(leg, ToModel(tip), a.Shin - a.Foot);
        }

        // Where the end of the foot is with these angles, model units, body space.
        private static Vector3 Tip(Leg leg, LegAngles a)
        {
            return leg.Hip + Aim(a.Az, a.Thigh) * Vector3.forward * leg.Length[0]
                + Aim(a.Az, a.Shin) * Vector3.forward * leg.Length[1] + Aim(a.Az, a.Foot) * Vector3.forward * leg.Length[2];
        }

        // The two front pairs never put a foot under the ground outside the burrow, however the pose was arrived at: half-way joint angles
        // can dip there, and so can a grip on a catch that hangs low. (The back pairs stay folded down the hole.)
        private LegAngles OnGround(Leg leg, LegAngles a, float ground)
        {
            Vector3 tip = ToStrike(Tip(leg, a));
            float floor = FootUp * scale + Mathf.Min(0f, ground);
            if (tip.y >= floor || new Vector2(tip.x, tip.z).magnitude < TrapdoorSpiderAI.LidRadius - 0.25f) return a;
            tip.y = floor;
            return Reach(leg, ToModel(tip), a.Shin - a.Foot);
        }

        // (the body and the coxae have no rotation of their own in the model, so a thigh's parent space is the body's)
        private static void Set(Leg leg, LegAngles a)
        {
            Quaternion thigh = Aim(a.Az, a.Thigh) * leg.FromRest[0], shin = Aim(a.Az, a.Shin) * leg.FromRest[1], foot = Aim(a.Az, a.Foot) * leg.FromRest[2];
            leg.Joints[0].localRotation = thigh;
            leg.Joints[1].localRotation = Quaternion.Inverse(thigh) * shin;
            leg.Joints[2].localRotation = Quaternion.Inverse(shin) * foot;
        }

        // ---- points on the posed body, metres from the hole along the strike (after Apply) ----
        internal Vector3 JawPoint { get { return ToStrike(Jaws); } }
        internal Vector3 EyePoint { get { return ToStrike(new Vector3(0f, 0.3f, 0.75f)); } }
        // the middle of the part that is above the ground: what players can hit
        internal Vector3 HitPoint { get { return ToStrike(new Vector3(0f, 0.15f, Mathf.Clamp(slice.z + 0.3f, 0f, 0.5f))); } }
    }
}
