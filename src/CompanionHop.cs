// The companion's leaps (CompanionJumper.cs). She walks only where there is floor: a stretch of Bob's path without it (a leap, a
// wall, a rider's head) she takes as one leap of her own once he is down: a crouch, an arc at his leap speed in his leap pose,
// and a landing on a floor spot clear of him and the crew. So she never walks or hangs in the air. Log tag: [COMPANION].
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class CompanionJumper
    {
        private const float Crouch = 0.25f, LandFor = 0.35f;          // seconds
        private static bool hopping;
        private static Vector3 hopFrom, hopTo;                        // in the frame's terms
        private static float hopAt, hopFly, hopArc, landedAt = -10f;

        private static void EndHop() { hopping = false; landedAt = -10f; }

        // false: he has not come down yet, or she was simply put somewhere (no leap to fly)
        private static bool BeginHop(Transform me, Transform on, Transform bob, bool ridden, Vector3 at)
        {
            Vector3 land; float rise;
            if (!trail.TakeLeap(me.localPosition, out land, out rise))
            {
                if (!UnderHim(me, on, at, out land)) return false;
                trail.Clear();
                Plugin.Dbg("[COMPANION] he stays up there, she goes under him.");
            }
            // where his path comes down, moved clear of him and the crew
            Vector3 spot = land, aside = me.localPosition - land;
            bool shortOfHim = false;
            // on somebody's head 'bob' is that player, who is in the list below
            if (!ridden) shortOfHim = CompanionTrail.KeepOff(ref spot, at, 0f, GapToBob(on), aside);
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Present(p)) continue;
                if (CompanionTrail.KeepOff(ref spot, InFrame(on, p.transform.position), PlayerTall, PlayerGap, aside) && p.transform == bob) shortOfHim = true;
            }
            Vector3 down;
            if (!LandingBy(on, ridden, at, land, spot, out down))
            {
                // no floor anywhere under his path: beside him instead
                me.localPosition = Beside(on, at, me.localRotation); trail.Clear();
                return false;
            }
            // short of him: she stays there until he moves, rather than trying for his spot again
            if (shortOfHim) { held = true; heldAt = at; trail.Clear(); }
            hopFrom = me.localPosition; hopTo = down;
            float far = Vector3.Distance(hopFrom, hopTo), arc = ArcFor(on, hopFrom, hopTo, Mathf.Max(0.3f, rise));
            walking = false;
            // something solid across every arc, or further than any leap of his: she appears there instead of flying through
            if (arc < 0f || far > LongestLeap) { me.localPosition = hopTo; return false; }
            hopFly = Mathf.Clamp(far / JumpingSpiderAI.LeapSpeed, 0.45f, 1.5f); hopArc = arc;
            hopping = true; hopAt = Time.time;
            Plugin.Dbg("[COMPANION] leaps " + far.ToString("0.0") + " m.");
            return true;
        }
        private const float LongestLeap = 26f;

        // he has stopped somewhere up off the floor (a wall, a perch) a long way across from her: rather than wait where he took off
        // until he comes down, the floor just her side of being under him
        private static bool UnderHim(Transform me, Transform on, Vector3 at, out Vector3 land)
        {
            land = at;
            Vector3 back = me.localPosition - at; back.y = 0f;
            if (Time.time - stillSince < Settled || back.magnitude <= Leash) return false;
            RaycastHit floor;
            if (!FloorUnder(InWorld(on, at + back.normalized * Keep) + Vector3.up * 0.3f, Drop, out floor) || CompanyNav.Barred(floor.point)) return false;
            land = InFrame(on, floor.point);
            return true;
        }

        // the floor to come down on. 'spot' is 'land' moved clear of whoever is there: of the ways round, one with no wall from
        // his landing, nobody in it and floor at that height; failing that, floor below (off a perch too small for both); failing
        // that, his own landing (StayClear then moves her)
        private static bool LandingBy(Transform on, bool ridden, Vector3 at, Vector3 land, Vector3 spot, out Vector3 down)
        {
            RaycastHit floor;
            if (spot != land)
            {
                Vector3 centre = new Vector3(at.x, spot.y, at.z), low = Vector3.up * 0.25f;
                for (int pass = 0; pass < 2; pass++)
                    foreach (float turn in Sides)
                    {
                        Vector3 side = centre + Quaternion.Euler(0f, turn, 0f) * (spot - centre);
                        if ((!ridden && TooNear(side, at, 0f, GapToBob(on) - 0.01f)) || InAPlayer(on, side)) continue;
                        Vector3 world = InWorld(on, side);
                        if (Blocked(InWorld(on, land) + low, world + low)) continue;
                        if (!(pass == 0 ? FloorBeside(world, out floor) : FloorUnder(world + Vector3.up * StepDown, Drop, out floor))) continue;
                        if (CompanyNav.Barred(floor.point)) continue;
                        down = InFrame(on, floor.point);
                        return true;
                    }
            }
            bool found = FloorUnder(InWorld(on, land) + Vector3.up * StepDown, Drop, out floor);
            down = found ? InFrame(on, floor.point) : land;
            return found;
        }

        // about her back above the floor
        private static float Tall(Transform on) { return 0.7f * Size * (on != null ? Stowaway.Size : 1f); }

        // as high as his, unless something is in the way at her height (a ceiling, a door frame): then flatter
        private static float ArcFor(Transform on, Vector3 from, Vector3 to, float arc)
        {
            float tall = Tall(on);
            foreach (float k in ArcTries)
            {
                Vector3 last = from + Vector3.up * tall;
                bool clear = true;
                for (int i = 1; i <= 8 && clear; i++)
                {
                    float t = i / 8f;
                    Vector3 next = Vector3.Lerp(from, to, t) + Vector3.up * (tall + Mathf.Sin(Mathf.PI * t) * arc * k);
                    clear = !Blocked(InWorld(on, last), InWorld(on, next));
                    last = next;
                }
                if (clear) return arc * k;
            }
            return -1f;                                               // nothing clears it
        }
        private static readonly float[] ArcTries = { 1f, 0.5f, 0.2f, 1.5f };

        // every frame: the leap and the pose that goes with it; true while she is crouched or in the air
        private static bool Hop(Transform me)
        {
            float t = Time.time - hopAt - Crouch;
            bool air = hopping && t >= 0f;
            if (hopping)
            {
                Vector3 way = hopTo - hopFrom; way.y = 0f;
                if (way.sqrMagnitude > 0.01f) me.localRotation = Quaternion.Slerp(me.localRotation, Quaternion.LookRotation(way), 14f * Time.deltaTime);
                if (air)
                {
                    float k = Mathf.Clamp01(t / hopFly);
                    me.localPosition = Vector3.Lerp(hopFrom, hopTo, k) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * hopArc);
                    if (k >= 1f) { hopping = false; air = false; landedAt = Time.time; }
                }
            }
            if (life != null)
            {
                life.Telling = hopping && !air;
                life.Air = air; life.AirT = air ? Mathf.Clamp01(t / hopFly) : 0f;
                life.LandedFor = !hopping && Time.time - landedAt < LandFor ? Time.time - landedAt : -1f;
            }
            return hopping;
        }

        // walking, her feet stay on the floor she is over
        private static void Stick(Transform me, Transform on)
        {
            RaycastHit floor;
            if (FloorBeside(me.position, out floor)) me.localPosition = InFrame(on, floor.point);
        }
    }
}
