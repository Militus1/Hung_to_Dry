// The jumping spider and the Company Cruiser. It can cling to the cruiser's roof and ride along: it hops up from the head of a
// player it is riding when they get in, or now and then picks the roof of a cruiser nobody is driving as a perch. It reuses the
// wall perch (Mood.Climb -> Clung -> Mood.Perch), but the spot is kept in the cruiser's own space, so every game draws it on its
// own copy of the roof (no lag or rubber-banding at speed). It gets off when the cruiser has stood still a while, catches fire,
// tips over, crashes, is destroyed, or rides off with the ship.
// The cruiser's colliders are also left out of the ordinary wall, ledge and deck perches (a fixed spot on a cruiser that then
// drives away left the spider clinging to thin air).
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.CruiserChance 1'
        internal static float CruiserChance = 0.35f;        // of a hop becoming a leap on to a cruiser roof, with one in reach that nobody drives
        internal static float CruiserReach = 10f;
        internal static float CruiserMoving = 2f;           // m/s: faster than this it is "being driven" (faces forward, never gets off by itself)
        internal static float CruiserParkedMin = 6f, CruiserParkedMax = 16f;   // seconds standing still before it gets off
        internal static float CruiserTipAngle = 60f, CruiserTipTime = 0.6f;   // the roof tipped further than this for this long: off (a bump or a jump tips it for a moment)
        internal static float CruiserCrashFrom = 12f, CruiserCrashDrop = 10f;  // going faster than this, then this much slower within half a second: a crash throws it off

        // every game: the cruiser it is leaping on to or perched on, and the spot and surface normal in the cruiser's space
        private VehicleController car;
        private bool carRide, carPending;
        private Vector3 carTo, carN = Vector3.up;
        // host: how fast the roof is going (measured, because the cruiser's own velocity reads zero on a game that does not drive it)
        private Vector3 carLast; private float carSpeed, carStill, carTipSince; private bool carHas;
        private readonly float[] carHist = new float[5]; private float carHistAt; private int carHistI;

        internal static bool IsCruiser(Collider c) { return c != null && c.GetComponentInParent<VehicleController>() != null; }

        private static bool CarUsable(VehicleController c)
        {
            return c != null && c.isActiveAndEnabled && !c.carDestroyed && c.hasBeenSpawned && c.carHP >= 3 && c.boundsCollider != null
                && Vector3.Angle(c.transform.up, Vector3.up) < CruiserTipAngle;
        }

        // the cruiser a seated player is in (the seat is part of it)
        private static VehicleController CarOf(PlayerControllerB p)
        {
            if (p == null || !p.inVehicleAnimation) return null;
            if (p.currentTriggerInAnimationWith != null) { VehicleController c = p.currentTriggerInAnimationWith.GetComponentInParent<VehicleController>(); if (c != null) return c; }
            VehicleController best = null; float bd = 5f;
            foreach (VehicleController c in Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                if (c == null) continue;
                if (c.currentDriver == p || c.currentPassenger == p) return c;
                float d = Vector3.Distance(c.transform.position, p.transform.position);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        // the highest flat spot of the cruiser's own top (in practice the top of the cargo box at the back), in the cruiser's space. Rays straight down the cruiser's
        // 'up' over its bounding box; only hits on the cruiser itself, facing up, count.
        private static bool RoofSpot(VehicleController c, out Vector3 local, out Vector3 localN)
        {
            local = Vector3.zero; localN = Vector3.up;
            BoxCollider b = c.boundsCollider; if (b == null) return false;
            Transform bt = b.transform, ct = c.transform;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            Vector3 up = ct.up; float best = float.MinValue; bool found = false;
            for (int i = -1; i <= 1; i++)
                for (int k = -3; k <= 3; k++)
                {
                    Vector3 o = bt.TransformPoint(b.center + new Vector3(i * b.size.x * 0.2f, b.size.y * 0.5f + 0.6f, k * b.size.z * 0.12f));
                    o += up * 0.6f;
                    RaycastHit[] hits = Physics.RaycastAll(o, -up, b.size.y * bt.lossyScale.y + 2f, mask, QueryTriggerInteraction.Ignore);
                    RaycastHit top = default(RaycastHit); bool any = false; float td = float.MaxValue;
                    foreach (RaycastHit h in hits) if (h.distance < td) { td = h.distance; top = h; any = true; }
                    if (!any || top.collider.GetComponentInParent<VehicleController>() != c || Vector3.Dot(top.normal, up) < 0.85f) continue;
                    float hgt = Vector3.Dot(top.point - ct.position, up) - Mathf.Abs(k) * 0.01f;   // the middle wins a tie
                    if (hgt > best) { best = hgt; local = ct.InverseTransformPoint(top.point + top.normal * WallGap); localN = ct.InverseTransformDirection(top.normal); found = true; }
                }
            return found;
        }

        // every game, each frame: the leap's end and the perch follow the cruiser
        private void CarFollow()
        {
            if (!carRide || car == null) return;
            if (mood != Mood.Climb && mood != Mood.Perch) return;
            Transform ct = car.transform;
            leapTo = ct.TransformPoint(carTo);
            clingN = ct.TransformDirection(carN).normalized;
        }

        // host: another jumper is on (or leaping on to) this cruiser's roof. There is one roof spot, so a second one would sit inside it.
        private bool RoofTaken(VehicleController c)
        {
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && a != this && !a.isEnemyDead && a.carRide && a.car == c) return true;
            return false;
        }

        // host: the leap on to the roof. fromRider: off the head of the player it rides, who has just sat down inside.
        private bool LeapOnCar(VehicleController c, bool fromRider)
        {
            if (!CarUsable(c) || RoofTaken(c)) return false;
            Vector3 lp, ln; if (!RoofSpot(c, out lp, out ln)) return false;
            Vector3 to = c.transform.TransformPoint(lp), n = c.transform.TransformDirection(ln).normalized, from = transform.position;
            if (!fromRider)
            {
                // nothing but the cruiser itself in the way
                RaycastHit h;
                if (Physics.Linecast(from + Vector3.up * 0.8f, to + n * 0.5f, out h, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<VehicleController>() != c) return false;
            }
            car = c; carTo = lp; carN = ln; carRide = true; carPending = true; carHas = false; carStill = 0f; carSpeed = 0f; carTipSince = 0f;
            for (int i = 0; i < carHist.Length; i++) carHist[i] = 0f;
            leapFrom = from; leapTo = to; clingN = n; clingR = 30f; trunkAt = GroundBelow(to, c); onWall = true;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / LeapSpeed, fromRider ? 0.35f : 0.5f, 1.1f); leapArc = fromRider ? 0.5f : 0.6f + 0.08f * len;
            if (fromRider) { ignored = victim; ignoreSince = Time.time; }
            hopping = false; watching = null; moveTowardsDestination = false;
            if (agent != null && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Climb);
            Plugin.Dbg("Jumping Spider: leaps on to the roof of the cruiser" + (fromRider ? " from " + (victim != null ? victim.playerUsername : "its rider") + "'s head" : "") + " (" + len.ToString("0.0") + " m).");
            return true;
        }

        // host, from MaybeHop: a cruiser nobody drives, in reach: perhaps up on its roof
        private bool TryCruiser()
        {
            if (!WallsOn || Random.value >= CruiserChance) return false;
            VehicleController best = null; float bd = CruiserReach;
            foreach (VehicleController c in Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                if (!CarUsable(c) || c.currentDriver != null || c.inDropshipAnimation || MeteorWatch.Unsafe(c.transform.position)) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (d < bd) { bd = d; best = c; }
            }
            return best != null && LeapOnCar(best, false);
        }

        // host, from LatchUpdate: the player it rides sat down in a cruiser. Up on the roof, or (no roof found) off.
        private void RiderInCar(PlayerControllerB p)
        {
            VehicleController c = CarOf(p);
            if (c != null && LeapOnCar(c, true)) return;
            GetOff("the player got into a vehicle");
        }

        // the ground below a spot (not the cruiser)
        private Vector3 GroundBelow(Vector3 at, VehicleController c)
        {
            foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 0.5f, Vector3.down, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<VehicleController>() == null && h.point.y < at.y) { at = h.point; break; }
            return at;
        }

        // host, every frame while perched on a cruiser (from PerchUpdate, after the stun and tulip snake checks)
        private void CarPerchUpdate()
        {
            if (car == null || !car.isActiveAndEnabled) { LeaveCar("the cruiser is gone", true); return; }
            if (car.carDestroyed) { LeaveCar("the cruiser blew up", true); return; }
            if (car.carHP < 3) { LeaveCar("the cruiser is on fire", true); return; }
            if (Vector3.Angle(car.transform.up, Vector3.up) > CruiserTipAngle)
            {
                if (carTipSince <= 0f) carTipSince = Time.time;
                else if (Time.time - carTipSince > CruiserTipTime) { LeaveCar("the cruiser tipped over", false); return; }
            }
            else carTipSince = 0f;
            StartOfRound s = StartOfRound.Instance;
            if (s != null && (s.shipIsLeaving || !s.shipHasLanded)) { LeaveCar("the ship is leaving", false); return; }

            // speed, from how far the cruiser goes each tenth of a second; much slower than the fastest of the last half second is a crash
            if (Time.time >= carHistAt)
            {
                Vector3 at = car.transform.position; float dt = Time.time - (carHistAt - 0.1f);
                if (carHas && dt > 0.01f) carSpeed = Mathf.Lerp(carSpeed, (at - carLast).magnitude / dt, 0.6f);
                carLast = at; carHas = true; carHistAt = Time.time + 0.1f;
                float top = 0f; foreach (float v in carHist) top = Mathf.Max(top, v);
                carHist[carHistI] = carSpeed; carHistI = (carHistI + 1) % carHist.Length;
                if (Time.time - moodAt > 1f && top > CruiserCrashFrom && top - carSpeed > CruiserCrashDrop) { LeaveCar("thrown off in a crash (" + top.ToString("0") + " to " + carSpeed.ToString("0") + " m/s)", false); return; }
            }

            if (carSpeed > CruiserMoving)
            {
                carStill = 0f;
                if (Mathf.Abs(perchSpinTo) > 1f) { perchSpinTo = 0f; SendMood(); }    // riding: faces the way the cruiser goes
                return;
            }
            if (carStill <= 0f) { carStill = Time.time; perchFor = Random.Range(CruiserParkedMin, CruiserParkedMax); nextSpin = Time.time + 1.5f; }
            if (Time.time >= nextSpin) PickSpin(false);                                 // parked: looks about, head to anyone near
            if (Time.time - carStill >= perchFor) LeaveCar("the cruiser stopped", false);
        }

        // host: off the roof, down beside the cruiser (not under it). 'blast': it is about to burn or blow up, so it jumps well clear.
        private void LeaveCar(string why, bool blast)
        {
            VehicleController c = car;
            Vector3 from = transform.position, to = from;
            bool found = false;
            if (c != null)
            {
                float side = (c.boundsCollider != null ? c.boundsCollider.bounds.extents.magnitude * 0.5f : 2f) + (blast ? 5f : 1.5f);
                float first = Random.value < 0.5f ? 1f : -1f;
                foreach (float sgn in new[] { first, -first })
                {
                    Vector3 off = c.transform.right * sgn; off.y = 0f;
                    Vector3 g = GroundBelow(from + off.normalized * side, c);
                    NavMeshHit h;
                    if (NavMesh.SamplePosition(g, out h, 4f, NavMesh.AllAreas) && c.boundsCollider != null && !c.boundsCollider.bounds.Contains(h.position + Vector3.up * 0.3f)) { to = h.position; found = true; break; }
                }
            }
            if (!found) to = Ground(GroundBelow(from, c), 8f);
            carRide = false; car = null;
            climbGoal = 0f; descending = false; scaling = false; onWall = false;
            leapFrom = from; leapTo = to;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / LeapSpeed, 0.5f, 1.1f); leapArc = 0.8f + 0.05f * len;
            if (blast) { blastSafeUntil = Time.time + 2f; fleeUntil = Time.time + 5f; fleeFrom = from; }
            hopping = true; nextHop = Time.time + Random.Range(HopEveryMin, HopEveryMax);
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: leaps off the cruiser's roof (" + why + "), " + len.ToString("0.0") + " m.");
        }
    }
}
