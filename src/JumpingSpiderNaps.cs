// Bob's naps (Militus, 26 Dec 2026: "add napping to bobs list of behaviours ... he could even use the bunk bed"; 27 Dec: the spots are
// the bunk bed, under the desk in his den, and on top of the cupboard). Built on the
// stowaway's trips round the ship (JumpingSpiderStowaway.cs): a nap is a RoamNap trip and waking is a RoamWake trip, so every game,
// late joiners too, gets them with the rest of his movement. Host decides. Log tag: [NAPS].
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Stowaway
    {
        private const byte RoamWake = 15;                  // one more trip kind: a stretch, then home (13 and 14 are the radar watch)
        internal static float NapMin = 60f, NapMax = 180f;             // s asleep
        internal static float NapGapMin = 300f, NapGapMax = 480f;      // s from one nap to the next
        private const float FirstNapMin = 120f, FirstNapMax = 240f;
        private const int NapBunk = 1, NapCupboard = 2, NapDesk = 3; // where he lies
        private static int napForce = 0;                            // test kit: only this one (0: any)
        private const float NapHop = 0.35f, LowHop = 0.051f;            // the arc of the hop on to the bunk and off it; under a bunk
        private static float napHop = NapHop;              // host: which of the two this nap uses
        private const float StretchTime = 1.6f;
        private const float NoiseNear = 2f, NoiseSpeed = 6f;           // talking or running (walking is 3.3 to 5.4 m/s) this near wakes him

        private static StartOfRound napsFor;
        private static float nextNap, napUntil, napCheckAt, heardAt;
        private static bool asleep;                        // host: a nap is running
        private static bool napOnBed;                      // host: up on furniture (bunk or cupboard): napSpot on it, napFoot the floor
        private static string napWhat;                     // host: which, for the log
        private static Vector3 napSpot, napFoot, napLip;   // ship's own; the lip: just off the mattress's side, a little over it
        private const float BunkHalf = 0.72f, LipUp = 0.12f;                 // half the bunk's width; the lip's height over the mattress
        private static Transform napBed;
        private static Vector3 napBedAt;                   // ship's own
        private static Quaternion napBedTurn;
        private static readonly HashSet<Collider> napAround = new HashSet<Collider>();   // what was there when he lay down
        private static readonly Vector3[] heard = new Vector3[64];                       // where each player was at the last look

        private static bool Napping { get { return state == State.Roam && roamKind == RoamNap; } }

        // every game: lying still on the nap trip
        private static bool LyingAsleep
        {
            get
            {
                if (!Napping) return false;
                float into; int leg = LegAt(Time.time - since, out into);
                return leg >= 0 && leg < arcs.Length && arcs[leg] < 0f;
            }
        }

        // host, every tick
        private static void NapTick(StartOfRound s)
        {
            if (s != napsFor) { napsFor = s; asleep = false; napOnBed = false; nextNap = Time.time + Random.Range(FirstNapMin, FirstNapMax); }
            if (asleep && !Napping)
            {
                asleep = false;
                Plugin.Log.LogInfo("[NAPS] the nap is over (" + (state == State.Aboard ? "back in his corner" : "something else to do: " + state) + ").");
            }
            if (Time.time < napCheckAt) return;
            napCheckAt = Time.time + 0.2f;
            bool noise = Noise(s);                          // (sampled all the time: running is told from the last look)
            if (Napping)
            {
                nextNap = Time.time + Random.Range(NapGapMin, NapGapMax);
                string why = WakeReason(s, noise);
                if (why != null) Wake(why);
                return;
            }
            if (Time.time < nextNap || noise || !NapFree(s)) return;
            if (StartNap(s, false) == null) nextNap = Time.time + 60f;      // nowhere to lie just now
        }

        private static bool NapFree(StartOfRound s)
        {
            if (state != State.Aboard || Time.time - since < 20f || hidden || prop == null || Ship == null || !SpiderPet.Named || Sulking) return false;
            if (dance != SpiderDancing.None || fetchDone != null || greet || warnId != 0UL || SpiderFetch.OnProp) return false;
            if (s.shipIsLeaving || s.beganLoadingNewLevel || s.firingPlayersCutsceneRunning || hornStayUntil > 0f || goingOut) return false;
            // about to go out to the doors: no time for a nap
            if (flown && Arriving(s) && s.currentLevel != null && (s.currentLevel.spawnEnemiesAndScrap || CompanyNav.Ready) && !StowWeather.StaysAboard(s)) return false;
            return !MonsterAboard();
        }

        private static string WakeReason(StartOfRound s, bool noise)
        {
            if (s.shipIsLeaving) return "the ship is leaving";
            if (SpiderHorn.On != null && SpiderHorn.On.Value && SpiderHorn.Sounding) return "the horn";
            if (Sulking) return "cross with somebody";
            if (dance != SpiderDancing.None || warnId != 0UL || MonsterAboard()) return "danger";
            if (napOnBed && BedMoved()) return napWhat + " was moved or stored";
            foreach (Collider c in Around(napSpot))
                if (!napAround.Contains(c)) return "something was put where he lies (" + c.name + ")";
            if (noise && LyingAsleep) return "noise beside him";
            if (LyingAsleep && Time.time >= napUntil) return "slept enough";
            return null;
        }

        // every game: a low hop on to or off the furniture (told by its arc), made with the legs folded: the leaping pose reaches
        // about 1.5 m ahead, through the mattress above or into the cupboard
        private static bool Gathered(float arc) { return Mathf.Abs(arc - LowHop) < 0.0001f; }

        // host: off a nap: a stretch where he lies, then back to his corner (no stretch if he had not lain down yet, or if the
        // bunk has gone from under him: then straight down to the floor, not stretching in the air where it was)
        private static void Wake(string why)
        {
            if (prop == null || Ship == null) return;
            bool gone = napOnBed && BedMoved();
            bool lying = LyingAsleep && !gone;
            Vector3 here = prop.transform.position, home = Ship.TransformPoint(Corner());
            bool up = napOnBed && Ship.InverseTransformPoint(here).y > napFoot.y + 0.1f;       // on the bunk, or mid-hop
            asleep = false; roamKind = RoamWake; roamWho = NoRider; greet = false;
            if (lying) SetPath(State.Roam, new[] { here, here + (napWhat == "under the desk" ? DeskStep() : Ship.up * 0.001f), home }, new[] { -StretchTime, 0f });
            else if (up && !gone) SetPath(State.Roam, new[] { here, Ship.TransformPoint(napLip), Ship.TransformPoint(napFoot), home }, new[] { napHop, napHop, 0f });
            else if (up) SetPath(State.Roam, new[] { here, Ship.TransformPoint(napFoot), home }, new[] { napHop, 0f });
            else SetPath(State.Roam, new[] { here, home }, new[] { 0f });
            Plugin.Log.LogInfo("[NAPS] woken: " + why + ".");
        }

        // host: lie down somewhere. The bunk if it is there and clear (favoured with the ship empty), else a spot by a wall.
        // Null if there is nowhere; otherwise where, for the test kit.
        private static string StartNap(StartOfRound s, bool test)
        {
            Vector3 corner = Ship.TransformPoint(Corner()), spot = Vector3.zero, foot = Vector3.zero, lip = Vector3.zero, along = Vector3.zero;
            // any of the three, in a random order; the desk is always there, so it ends the search
            var order = new List<int> { NapBunk, NapCupboard, NapDesk };
            for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
            int want = napForce != 0 ? napForce : test ? NapBunk : 0;
            if (want != 0) order = new List<int> { want };
            int picked = 0;
            foreach (int k in order)
            {
                if (k == NapBunk && BedSpot(corner, out spot, out foot)) BunkWay(spot, foot, out lip, out along);
                else if (k == NapCupboard && CupboardSpot(corner, out spot, out foot, out lip, out along)) { }
                else if (k == NapDesk) spot = corner;
                else continue;
                picked = k;
                break;
            }
            if (picked == 0) return null;
            napOnBed = picked != NapDesk;
            napWhat = picked == NapBunk ? "the bunk bed" : picked == NapCupboard ? "the cupboard" : "under the desk";
            float stay = Random.Range(NapMin, NapMax);
            napSpot = Ship.InverseTransformPoint(spot);
            napFoot = Ship.InverseTransformPoint(foot);
            napAround.Clear();
            foreach (Collider c in Around(napSpot)) napAround.Add(c);
            roamKind = RoamNap; roamWho = NoRider; greet = false;
            napHop = picked == NapCupboard || (picked == NapBunk && UnderBunk(spot)) ? LowHop : NapHop;   // (low over the cupboard: the ceiling)
            // (the still leg is longer than the nap: the host wakes him, with a stretch)
            if (napOnBed)
            {
                napLip = Ship.InverseTransformPoint(lip);
                SetPath(State.Roam, new[] { corner, foot, lip, spot, spot + along * 0.01f, lip, foot, corner },
                    new[] { 0f, napHop, napHop, -(stay + 10f), napHop, napHop, 0f });
            }
            else SetPath(State.Roam, new[] { corner, corner + DeskStep(), corner }, new[] { -(stay + 10f), 0f });   // where he sits: no walk
            asleep = true;
            napUntil = Time.time + UntilStand() + stay;
            nextNap = Time.time + Random.Range(NapGapMin, NapGapMax);
            string where = (napOnBed ? "on " : "") + napWhat + " at " + napSpot.ToString("F2") + " for " + stay.ToString("0") + " s";
            Plugin.Log.LogInfo("[NAPS] lies down " + where + ".");
            return "a nap " + where;
        }

        // under the desk: a centimetre toward the room, so that the still leg has a facing (a game that joins mid-nap has none yet);
        // too short to turn him on the way back
        private static Vector3 DeskStep()
        {
            return Vector3.ProjectOnPlane(StartOfRound.Instance.middleOfShipNode.position - Ship.TransformPoint(Corner()), Ship.up).normalized * 0.01f;
        }

        // host, from SetPath: a way that starts up on the bunk and walks off hops down to the floor first, not through the air
        private static void LeaveBed(Transform ship, ref Vector3[] world, ref float[] legArcs)
        {
            if (!napOnBed || legArcs == null) return;
            Vector3 up = ship.TransformPoint(napSpot), down = ship.TransformPoint(napFoot), lip = ship.TransformPoint(napLip);
            for (int k = 0; k < world.Length - 1 && k < legArcs.Length; k++)
            {
                if (legArcs[k] != 0f || (world[k] - up).sqrMagnitude > 0.01f || (world[k + 1] - up).sqrMagnitude <= 0.01f) continue;
                var w = new List<Vector3>(world); var a = new List<float>(legArcs);
                if ((world[k + 1] - down).sqrMagnitude < 0.01f) a[k] = napHop;
                else { w.Insert(k + 1, down); a.Insert(k, napHop); }
                w.Insert(k + 1, lip); a.Insert(k, napHop);
                world = w.ToArray(); legArcs = a.ToArray();
                return;
            }
        }

        // ---- the bunk bed (looked for each time: the crew may move it or store it) ----
        private static bool BedSpot(Vector3 corner, out Vector3 spot, out Vector3 foot)
        {
            spot = foot = Vector3.zero; napBed = null;
            StartOfRound s = StartOfRound.Instance;
            if (s.shipInnerRoomBounds == null) return false;
            Bounds room = s.shipInnerRoomBounds.bounds; room.Expand(2f);       // (the bed stands against a wall: its own point may be on the edge)
            var found = new List<Vector3>(); var on = new List<Transform>();
            foreach (AutoParentToShip bed in Object.FindObjectsOfType<AutoParentToShip>())
            {
                if (!SpiderHammock.Bed(bed) || !room.Contains(bed.transform.position + Vector3.up * 0.5f)) continue;
                AddBunkSpots(bed.transform, found, on);
            }
            Plugin.Dbg("[NAPS] bunk spots that pass: " + string.Join(" ", found.ConvertAll(f => Ship.InverseTransformPoint(f).ToString("F2")).ToArray()));
            while (found.Count > 0)
            {
                int i = Random.Range(0, found.Count);
                string whyNot;
                Vector3 at = found[i];
                bool ok = FootFor(corner, at, out foot, out whyNot);
                if (!ok)
                {
                    // no hop up to the spot moved toward his face: the middle of the length (the same flat level) has had one
                    Vector3 mid = at - Vector3.ProjectOnPlane(on[i].right, Vector3.up).normalized * TowardFace;
                    string midWhy = "in the way there";
                    ok = Around(Ship.InverseTransformPoint(mid)).Length == 0 && FootFor(corner, mid, out foot, out midWhy);
                    if (ok) at = mid;
                    else whyNot += "; mid-length: " + midWhy;
                }
                if (ok)
                {
                    spot = at; napBed = on[i];
                    napBedAt = Ship.InverseTransformPoint(napBed.position);
                    napBedTurn = Quaternion.Inverse(Ship.rotation) * napBed.rotation;
                    return true;
                }
                Plugin.Dbg("[NAPS] bunk spot " + Ship.InverseTransformPoint(found[i]).ToString("F2") + " refused: " + whyNot + ".");
                found.RemoveAt(i); on.RemoveAt(i);
            }
            Plugin.Dbg("[NAPS] no bunk bed to lie on.");
            return false;
        }

        // by way of the lip: a hop straight from the floor to the middle of the mattress goes through it
        private static void BunkWay(Vector3 spot, Vector3 foot, out Vector3 lip, out Vector3 along)
        {
            along = Vector3.ProjectOnPlane(napBed.right, Ship.up).normalized;
            Vector3 across = Vector3.Cross(Ship.up, along);
            float off = Vector3.Dot(foot - spot, across);
            lip = spot + across * (Mathf.Sign(off) * Mathf.Clamp(Mathf.Abs(off), BunkHalf + 0.05f, BunkHalf + 0.25f)) + Ship.up * LipUp;
        }

        // ---- the top of the ship's cupboard (measured each time: it may be moved, turned or stored) ----
        private const float CupHead = 1.05f;                                  // room over the top: he lands standing, about 1 m tall
        private const float CupLipUp = 0.2f, CupLipOut = 1.25f;       // out past his body: 0.77 m of it ahead, 1.19 m behind
        private static readonly Vector3 CupBody = new Vector3(0.36f, 0.45f, 0.98f);   // half the box he takes up lying folded
        private const float CupBodyBack = 0.21f;                              // that box's middle is this far behind where he stands

        private static bool CupboardSpot(Vector3 corner, out Vector3 spot, out Vector3 foot, out Vector3 lip, out Vector3 along)
        {
            spot = foot = lip = along = Vector3.zero;
            StartOfRound s = StartOfRound.Instance;
            AnimatedObjectTrigger door = s.closetLeftDoor;
            if (door == null || s.shipInnerRoomBounds == null) return CupNo("there is no cupboard");
            Component moved = door.GetComponentInParent<AutoParentToShip>();
            if (moved == null) moved = door.GetComponentInParent<NetworkObject>();
            if (moved == null) return CupNo("the cupboard's object is not found");
            Transform cup = moved.transform, ship = Ship;
            Bounds room = s.shipInnerRoomBounds.bounds; room.Expand(2f);
            if (!cup.gameObject.activeInHierarchy || !room.Contains(cup.position + Vector3.up * 0.5f)) return CupNo("it is stored or outside the ship room");
            var solid = new List<Collider>(); Bounds b = new Bounds();
            foreach (Collider c in cup.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled || c.GetComponentInParent<GrabbableObject>() != null) continue;   // (not what is left on it)
                if (solid.Count == 0) b = c.bounds; else b.Encapsulate(c.bounds);
                solid.Add(c);
            }
            if (solid.Count == 0) return CupNo("it has no solid parts");
            float top = float.MinValue;
            foreach (Collider c in solid)
            {
                RaycastHit hit;
                if (c.Raycast(new Ray(new Vector3(b.center.x, b.max.y + 0.3f, b.center.z), Vector3.down), out hit, b.size.y + 0.4f) && hit.point.y > top) top = hit.point.y;
            }
            if (top == float.MinValue) return CupNo("no top under its middle");
            Vector3 mid = new Vector3(b.center.x, top, b.center.z);
            // the two ways along the top: its own two most level axes
            var axes = new List<Vector3> { cup.right, cup.up, cup.forward };
            axes.Sort((p, q) => Mathf.Abs(p.y).CompareTo(Mathf.Abs(q.y)));
            Vector3 u = Vector3.ProjectOnPlane(axes[0], Vector3.up).normalized, v = Vector3.Cross(Vector3.up, u);
            float u1 = TopReach(solid, mid, u), u0 = TopReach(solid, mid, -u), v1 = TopReach(solid, mid, v), v0 = TopReach(solid, mid, -v);
            mid += u * ((u1 - u0) * 0.5f) + v * ((v1 - v0) * 0.5f);
            float halfLong = (u1 + u0) * 0.5f, halfShort = (v1 + v0) * 0.5f;
            if (halfShort > halfLong) { Vector3 t = u; u = v; v = t; float h = halfShort; halfShort = halfLong; halfLong = h; }
            float head = 3f;
            foreach (RaycastHit hit in Physics.RaycastAll(mid + Vector3.up * 0.05f, Vector3.up, 3f, Mask, QueryTriggerInteraction.Ignore))
                if (!OwnPart(hit.collider, cup)) head = Mathf.Min(head, hit.distance + 0.05f);
            Plugin.Dbg("[NAPS] cupboard " + cup.name + ": top at " + ship.InverseTransformPoint(mid).ToString("F2") + ", " + (halfLong * 2f).ToString("0.00") + " x " + (halfShort * 2f).ToString("0.00") + " m, " + head.ToString("0.00") + " m over it.");
            if (halfShort < 0.2f) return CupNo("the top is too narrow");
            if (head < CupHead) return CupNo("not enough room over it");
            // somewhere on it with room for him: facing either way along it, a little off the middle if a wall is close
            bool room1 = false; string inWay = "";
            foreach (float facing in new[] { 1f, -1f })
                foreach (float side in new[] { 0f, 0.1f, -0.1f, 0.2f, -0.2f })
                    foreach (float ahead in new[] { 0f, 0.2f, -0.2f })
                    {
                        if (room1) break;
                        Vector3 way = u * facing, at = mid + way * (CupBodyBack + ahead) + v * side;
                        Vector3 centre = at - way * CupBodyBack + Vector3.up * (CupBody.y + 0.05f);
                        bool clear = true;
                        foreach (Collider c in Physics.OverlapBox(centre, CupBody, Quaternion.LookRotation(way, Vector3.up), Mask, QueryTriggerInteraction.Ignore))
                            if (!OwnPart(c, cup)) { clear = false; inWay = c.name; break; }
                        if (clear) { room1 = true; spot = at; along = way; }
                    }
            if (!room1) return CupNo("no room for him (in the way: " + inWay + ")");
            if (!CupFoot(corner, spot, mid, u, halfLong, v, halfShort, out foot, out lip)) return CupNo("no floor spot to hop up from");
            napBed = cup;
            napBedAt = ship.InverseTransformPoint(cup.position);
            napBedTurn = Quaternion.Inverse(ship.rotation) * cup.rotation;
            return true;
        }

        private static bool OwnPart(Collider c, Transform cup) { return c.transform.IsChildOf(cup) && c.GetComponentInParent<GrabbableObject>() == null; }

        private static bool CupNo(string why) { Plugin.Dbg("[NAPS] cupboard refused: " + why + "."); return false; }

        // how far the flat top goes that way from there
        private static float TopReach(List<Collider> solid, Vector3 mid, Vector3 way)
        {
            float reach = 0f;
            for (float d = 0.05f; d <= 1.5f; d += 0.05f)
            {
                bool there = false;
                foreach (Collider c in solid)
                {
                    RaycastHit hit;
                    if (c.Raycast(new Ray(mid + way * d + Vector3.up * 0.2f, Vector3.down), out hit, 0.28f)) { there = true; break; }
                }
                if (!there) break;
                reach = d;
            }
            return reach;
        }

        // a floor spot he can walk to, out beyond one side of the cupboard, and the point just off that side's top edge: the hop goes
        // floor -> lip outside the cupboard's footprint, so never through it
        private static bool CupFoot(Vector3 corner, Vector3 spot, Vector3 mid, Vector3 u, float halfLong, Vector3 v, float halfShort, out Vector3 foot, out Vector3 lip)
        {
            foot = lip = Vector3.zero;
            var floors = ShipWalk.Floors();
            var near = new List<Vector3>();
            foreach (Vector3 f in ShipWalk.FloorSpots())
            {
                float up = spot.y - f.y, away = new Vector2(spot.x - f.x, spot.z - f.z).magnitude, y = Ship.InverseTransformPoint(f).y;
                if (up >= 0.2f && up <= 3.2f && away <= 2.7f && floors.Exists(x => Mathf.Abs(x.Key - y) < 0.25f)) near.Add(f);
            }
            near.Sort((p, q) => (p - spot).sqrMagnitude.CompareTo((q - spot).sqrMagnitude));
            int tried = 0;
            foreach (Vector3 f in near)
            {
                bool outFar = false;                                                  // (only these count toward the limit)
                foreach (Vector3 side in new[] { v, -v, u, -u })
                {
                    bool end = Mathf.Abs(Vector3.Dot(side, u)) > 0.5f;
                    float edge = end ? halfLong : halfShort;
                    if (Vector3.Dot(f - mid, side) < edge + CupLipOut + 0.1f) continue;        // not out beyond that side
                    outFar = true;
                    Vector3 at = spot + side * (edge + CupLipOut - Vector3.Dot(spot - mid, side)) + Vector3.up * CupLipUp;
                    if (InWay(f + Vector3.up * 0.3f, at) || InWay(at, spot + Vector3.up * 0.25f) || InWay(at, at + Vector3.up * 0.8f)) continue;
                    if (Physics.CheckBox(at + side * CupBodyBack + Vector3.up * (CupBody.y + 0.05f), CupBody, Quaternion.LookRotation(-side, Vector3.up), Mask, QueryTriggerInteraction.Ignore)) continue;   // (room for him there, facing in)
                    if (!ShipWalk.Reaches(corner, f)) continue;
                    foot = f; lip = at;
                    return true;
                }
                if (outFar && ++tried >= 40) break;
            }
            Plugin.Dbg("[NAPS] cupboard: " + near.Count + " floor spots near, none of the nearest " + tried + " will do (last blocker " + blocker + ").");
            return false;
        }

        // the places on this bunk bed where he could lie (world), added to 'found', with the bed for each in 'on'
        private static void AddBunkSpots(Transform bed, List<Vector3> found, List<Transform> on)
        {
            var solid = new List<Collider>(); Bounds b = new Bounds();
            foreach (Collider c in bed.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || (Mask & (1 << c.gameObject.layer)) == 0) continue;
                if (solid.Count == 0) b = c.bounds; else b.Encapsulate(c.bounds);
                solid.Add(c);
                Plugin.Dbg("[NAPS] bunk part " + c.name + ": middle " + Ship.InverseTransformPoint(c.bounds.center).ToString("F2") + ", size " + c.bounds.size.ToString("F2") + ".");
            }
            // only the middle of the bunk's length, a little toward where he faces (his rear is the long part): nearer an end it
            // went through the end panel. A few places across its width.
            Vector3 along = Vector3.ProjectOnPlane(bed.right, Vector3.up).normalized, across = Vector3.Cross(Vector3.up, along);
            foreach (Collider c in solid)
                foreach (float height in new[] { c.bounds.max.y + 0.3f, c.bounds.center.y })       // the top, and a bunk below it
                    foreach (float side in Across)
                    {
                        Vector3 from = b.center + along * TowardFace + across * side;
                        from.y = height;
                        RaycastHit hit;
                        if (!c.Raycast(new Ray(from, Vector3.down), out hit, height - b.min.y + 0.1f)) { Refused(c, side, from, "the ray down from here misses it"); continue; }
                        if (hit.normal.y < 0.9f) { Refused(c, side, hit.point, "too steep"); continue; }
                        if (found.Exists(f => (f - hit.point).sqrMagnitude < 0.09f)) { Refused(c, side, hit.point, "same place as a spot already taken"); continue; }
                        if (!Flat(c, hit.point, height)) { Refused(c, side, hit.point, "not flat 0.2 m all round"); continue; }
                        Collider[] there = Around(Ship.InverseTransformPoint(hit.point));
                        if (there.Length > 0) { Refused(c, side, hit.point, "in the way: " + string.Join(", ", System.Array.ConvertAll(there, x => x.name))); continue; }
                        found.Add(hit.point); on.Add(bed);
                    }
        }

        private static void Refused(Collider c, float side, Vector3 at, string why)
        {
            Plugin.Dbg("[NAPS] bunk spot " + Ship.InverseTransformPoint(at).ToString("F2") + " (" + c.name + ", " + side.ToString("0.00") + " across) refused: " + why + ".");
        }

        private static readonly float[] Across = { 0f, -0.25f, 0.25f };               // m from the middle of the bunk's width
        private const float TowardFace = 0.15f;

        // every game: a bunk is just over this spot (world), so he has to keep low there
        private static bool UnderBunk(Vector3 at)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 1.3f, Vector3.down, 1f, Mask, QueryTriggerInteraction.Ignore))
                if (SpiderHammock.Bed(hit.collider)) return true;
            return false;
        }

        // flat all round him (a mattress, not a rail or a post)
        private static bool Flat(Collider c, Vector3 at, float height)
        {
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                Vector3 from = at + side * 0.2f; from.y = Mathf.Max(height, at.y + 0.05f);
                RaycastHit hit;
                if (!c.Raycast(new Ray(from, Vector3.down), out hit, from.y - at.y + 0.1f) || Mathf.Abs(hit.point.y - at.y) > 0.08f) return false;
            }
            return true;
        }

        // the nearest floor spot beside it that he can walk to and hop up from
        private static bool FootFor(Vector3 corner, Vector3 at, out Vector3 foot, out string whyNot)
        {
            foot = Vector3.zero;
            int hopBlocked = 0, noWalk = 0;
            string by = null;
            var floors = ShipWalk.Floors();
            var near = new List<Vector3>();
            foreach (Vector3 f in ShipWalk.FloorSpots())
            {
                float up = at.y - f.y, away = new Vector2(at.x - f.x, at.z - f.z).magnitude, y = Ship.InverseTransformPoint(f).y;
                if (up >= 0.2f && up <= 2.4f && away >= 0.3f && away <= 1.4f && floors.Exists(x => Mathf.Abs(x.Key - y) < 0.25f)) near.Add(f);
            }
            near.Sort((a, b) => (a - at).sqrMagnitude.CompareTo((b - at).sqrMagnitude));
            for (int i = 0; i < near.Count && i < 8; i++)
            {
                Vector3 high = new Vector3(near[i].x, at.y + 0.25f, near[i].z);
                if (InWay(near[i] + Vector3.up * 0.3f, high) || InWay(high, at + Vector3.up * 0.25f)) { hopBlocked++; by = blocker; continue; }
                if (!ShipWalk.Reaches(corner, near[i])) { noWalk++; continue; }
                foot = near[i];
                whyNot = null;
                return true;
            }
            whyNot = "no floor spot to hop up from (" + near.Count + " near enough; of the first 8, hop blocked " + hopBlocked + ", no walk there " + noWalk + (by != null ? ", last blocker " + by : "") + ")";
            return false;
        }

        // something other than the bunk itself between the two
        private static bool InWay(Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            foreach (RaycastHit hit in Physics.RaycastAll(a, way.normalized, way.magnitude, Mask, QueryTriggerInteraction.Ignore))
                if (!SpiderHammock.Bed(hit.collider)) { blocker = hit.collider.name; return true; }
            return false;
        }
        private static string blocker;                     // what InWay last met (for the log)

        private static int Mask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault; } }

        // what is in the space he takes up, lying at this spot (ship's own)
        private static Collider[] Around(Vector3 spot)
        {
            return Physics.OverlapSphere(Ship.TransformPoint(spot) + Ship.up * 0.3f, 0.22f, Mask, QueryTriggerInteraction.Ignore);
        }

        private static bool BedMoved()
        {
            return napBed == null || !napBed.gameObject.activeInHierarchy || (Ship.InverseTransformPoint(napBed.position) - napBedAt).sqrMagnitude > 0.0025f
                || Quaternion.Angle(Quaternion.Inverse(Ship.rotation) * napBed.rotation, napBedTurn) > 3f;
        }

        private static bool MonsterAboard()
        {
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (e != null && !e.isEnemyDead && !(e is JumpingSpiderAI) && SpiderWarn.InShip(e.transform.position)) return true;
            return false;
        }

        // somebody talking or running close by him
        private static bool Noise(StartOfRound s)
        {
            if (prop == null || Ship == null) return false;
            float sinceLook = Time.time - heardAt;
            heardAt = Time.time;
            bool noise = false;
            for (int i = 0; i < s.allPlayerScripts.Length && i < heard.Length; i++)
            {
                PlayerControllerB p = s.allPlayerScripts[i];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                Vector3 now = Ship.InverseTransformPoint(p.transform.position);
                bool running = sinceLook < 0.5f && (now - heard[i]).magnitude > NoiseSpeed * sinceLook;
                heard[i] = now;
                if ((running || (p.voicePlayerState != null && p.voicePlayerState.IsSpeaking)) && Vector3.Distance(p.transform.position, prop.transform.position) < NoiseNear) noise = true;
            }
            return noise;
        }
    }
}
