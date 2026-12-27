// Upstairs. A ship with a floor above the one the desk is on (2 Story Ship's upper floor, or any ship mod's) gives the stowaway three
// more things to do, on top of the trips off round the ship (Roam, in JumpingSpiderStowaway.cs; the way there and back, leaps between
// floors included, is ShipWalk.cs's):
//   - a lookout: it goes up to the edge of the upper floor, where it drops away to the floor below, and sits there watching the crew;
//   - a window: it goes up to a window (upstairs first) and sits looking out of it;
//   - a big entrance: when its favourite comes aboard, it goes up to an edge over them and leaps down to greet them.
// Nothing here knows about any ship mod: the floors come from ShipWalk.Floors, the edges from rays, a window from its collider's name.
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Stowaway
    {
        private const byte RoamLookout = 3, RoamWindow = 4;            // two more trip kinds (RoamLook, RoamNap, RoamPeek are 0-2)

        // tuning (host)
        internal static float UpShare = 0.5f;                          // of the trips with an upper floor to go to, how many go up there
        internal static float LookoutMin = 10f, LookoutMax = 25f;      // seconds at the edge
        internal static float WindowMin = 12f, WindowMax = 30f;        // seconds at a window
        internal static float LookoutSee = 15f;                        // at the edge it watches anyone this close
        internal static float UpperFrom = 2f;                          // a floor this much over the desk's floor is "upstairs" (m)
        internal static float EdgeDrop = 2f;                           // an edge: the floor beside it drops at least this far
        internal static float EntranceEvery = 120f;                    // seconds between big entrances
        internal static float EntranceReach = 9f;                      // how far out (flat) from the edge it leaps to its favourite
        internal static float EntrancePause = 0.8f;                     // seconds at the edge, eyeing them, before the leap
        internal static string LastUp = "none";

        // ---- the floors ----
        // the ship's own height of the floor above the desk's that is nearest it (NaN: no upper floor)
        private static float UpperY()
        {
            float desk = Corner().y, best = float.NaN;
            foreach (KeyValuePair<float, int> f in ShipWalk.Floors())
                if (f.Key > desk + UpperFrom && (float.IsNaN(best) || f.Key < best)) best = f.Key;
            return best;
        }

        private static bool Upstairs(Vector3 world, float upperY) { return !float.IsNaN(upperY) && Mathf.Abs(Ship.InverseTransformPoint(world).y - upperY) < 0.6f; }
        // inside the ship's room (a drop out of a window, to the catwalk outside, does not count)
        private static bool InRoom(Vector3 world) { StartOfRound s = StartOfRound.Instance; return s != null && s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(world); }

        // on the upper floor or on something up there (the railing round its open middle)
        private static bool UpLevel(Vector3 world, float upperY) { float y = float.IsNaN(upperY) ? 0f : Ship.InverseTransformPoint(world).y - upperY; return !float.IsNaN(upperY) && y > -0.6f && y < 1.5f; }

        // A spot on the upper floor right at an edge, and the way out over it (world, flat). False if none of 'tries' random spots is one.
        internal static string EdgeWhy = "", WindowWhy = "";
        private static bool EdgeSpot(Vector3 from, float upperY, int tries, out Vector3 spot, out Vector3 over)
        {
            spot = over = Vector3.zero; int none = 0, down = 0, walled = 0, flat = 0; bool found = false;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault; Vector3 up = Ship.up;
            Bounds rb = StartOfRound.Instance.shipInnerRoomBounds.bounds;
            for (int k = 0; k < tries * 4; k++)
            {
                // a random spot up there, straight down from over the room
                Vector3 top = Ship.TransformPoint(new Vector3(0f, upperY + 2.5f, 0f)); RaycastHit g;
                top.x = UnityEngine.Random.Range(rb.min.x, rb.max.x); top.z = UnityEngine.Random.Range(rb.min.z, rb.max.z);
                if (!Physics.Raycast(top, -up, out g, 3.5f, mask, QueryTriggerInteraction.Ignore) || Vector3.Dot(g.normal, up) < 0.75f) { none++; continue; }
                Vector3 p = g.point;
                if (!UpLevel(p, upperY) || Physics.CheckCapsule(p + up * 0.35f, p + up * 0.7f, 0.25f, mask, QueryTriggerInteraction.Ignore)) { down++; continue; }
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = Quaternion.AngleAxis(d * 45f, up) * Ship.forward;
                    if (Physics.Linecast(p + up * 1.4f, p + dir * 1.2f + up * 1.4f, mask, QueryTriggerInteraction.Ignore)) { walled++; continue; }   // a wall, not an edge (a low rail is fine)
                    flat++;
                    foreach (float out_ in new[] { 0.6f, 0.95f })
                    {
                        RaycastHit h; Vector3 beside;
                        if (!OpenOver(p, dir, out_, mask, out beside)) continue;   // a wall or a window sill there, not open air
                        if (!Physics.Raycast(beside, -up, out h, 12f, mask, QueryTriggerInteraction.Ignore) || Vector3.Dot(p - h.point, up) < EdgeDrop || !InRoom(h.point + up * 0.3f)) continue;   // no drop there (inside the ship)
                        if (found && !(Ship.InverseTransformPoint(p).y > upperY + 0.5f && Ship.InverseTransformPoint(spot).y <= upperY + 0.5f)) break;   // on the rail beats behind it
                        if (!ShipWalk.Reaches(from, p)) break;                     // it cannot get there
                        spot = p; over = dir; found = true;
                        break;
                    }
                    if (found && Ship.InverseTransformPoint(spot).y > upperY + 0.5f) return true;
                }
            }
            if (found) return true;
            EdgeWhy = "spots: none " + none + ", not upstairs " + down + "; ways out: walled " + walled + ", no drop " + flat;
            return false;
        }

        // Open air 'out' metres from 'p' that way, low down or over a railing (up to about a metre high), reached in a straight line
        private static bool OpenOver(Vector3 p, Vector3 dir, float out_, int mask, out Vector3 at)
        {
            Vector3 up = Ship.up;
            foreach (float high in new[] { 0.3f, 1.3f })
            {
                at = p + dir * out_ + up * high;
                if (Physics.CheckSphere(at, 0.12f, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(p + up * high, at, mask, QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
            at = Vector3.zero; return false;
        }

        // A floor spot by a window (upstairs first), and the way out of it (world, flat). A window: anything drawn in the ship whose
        // name (or a parent's) says "window", standing up in a wall (not one in a floor or a roof); the spot is just inside it, on the
        // floor under it, where it can walk to.
        private static bool WindowSpot(Vector3 from, float upperY, int tries, out Vector3 spot, out Vector3 outward)
        {
            spot = outward = Vector3.zero; Vector3 best = Vector3.zero, bestDir = Vector3.zero;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault; Vector3 up = Ship.up, mid = StartOfRound.Instance.middleOfShipNode.position;
            var wins = new List<Renderer>();
            foreach (Renderer r in Ship.GetComponentsInChildren<Renderer>(false)) if (r.enabled && Window(r.transform)) wins.Add(r);
            int noFloor = 0, height = 0, unreached = 0;
            for (int k = 0; k < tries && wins.Count > 0; k++)
            {
                Bounds wb = wins[UnityEngine.Random.Range(0, wins.Count)].bounds;
                Vector3 c = wb.center, inward = mid - c; inward -= up * Vector3.Dot(inward, up);
                if (inward.sqrMagnitude < 0.01f) continue;
                inward.Normalize();
                Vector3 along = Vector3.Cross(up, inward);                                     // along the wall, for a long row of windows
                float reach = Mathf.Abs(Vector3.Dot(wb.extents, Absolute(along)));
                Vector3 at = c + along * UnityEngine.Random.Range(-0.7f, 0.7f) * reach
                    + up * UnityEngine.Random.Range(-0.7f, 0.7f) * Vector3.Dot(wb.extents, Absolute(up))
                    + inward * 0.7f;
                RaycastHit h;
                if (!Physics.Raycast(at, -up, out h, 3f, mask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.8f) { noFloor++; continue; }
                float under = Vector3.Dot(at - h.point, up);
                if (under < 0.4f || under > 2.5f) { height++; continue; }
                if (!ShipWalk.Reaches(from, h.point)) { unreached++; continue; }   // a window to look out of, from its floor
                if (Upstairs(h.point, upperY)) { spot = h.point; outward = -inward; return true; }
                if (best == Vector3.zero) { best = h.point; bestDir = -inward; }
            }
            string names = ""; foreach (Renderer r in wins) if (names.Length < 400) names += " " + r.name + " c" + Ship.InverseTransformPoint(r.bounds.center).ToString("F1") + " e" + r.bounds.extents.ToString("F1");
            WindowWhy = wins.Count + " windows (" + names + "); no floor " + noFloor + ", too high/low " + height + ", out of reach " + unreached;
            if (best == Vector3.zero) return false;
            spot = best; outward = bestDir; return true;
        }

        private static Vector3 Absolute(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

        private static bool Window(Transform t)
        {
            for (Transform k = t; k != null && k != Ship; k = k.parent)
            {
                string n = k.name.ToLowerInvariant();
                if (n.Contains("floorwindow") || n.Contains("roofwindow")) return false;
                if (n.Contains("window")) return true;
            }
            return false;
        }

        // ---- the two trips (from RoamTick) ----
        internal static string UpNow(int kind) { return RoamUp(kind == RoamLookout || kind == RoamWindow ? (byte)kind : (byte)255, true) ?? LastUp; }

        // Host: a lookout or window trip ('kind' 255: either). Null if there is nothing upstairs for it (LastUp says why).
        private static string RoamUp(byte kind, bool test)
        {
            if (!test && !RoamFree) { LastUp = "cannot now"; return null; }
            if (test && (!Net.IsHost || state != State.Aboard || hidden || prop == null || Ship == null)) { LastUp = "cannot now (state " + state + ", hidden " + hidden + ")"; return null; }
            if (!ShipWalk.Ready()) { LastUp = "no floor grid"; return null; }
            float upperY = UpperY();
            Vector3 corner = Ship.TransformPoint(Corner()), spot = Vector3.zero, dir = Vector3.zero;
            if (kind == 255) kind = !float.IsNaN(upperY) && UnityEngine.Random.value < 0.5f ? RoamLookout : RoamWindow;
            bool found = kind == RoamLookout ? !float.IsNaN(upperY) && EdgeSpot(corner, upperY, 25, out spot, out dir) : WindowSpot(corner, upperY, 25, out spot, out dir);
            if (!found) { LastUp = kind == RoamLookout ? (float.IsNaN(upperY) ? "no upper floor" : "no edge upstairs") : "no window"; return null; }
            float stay = kind == RoamLookout ? UnityEngine.Random.Range(LookoutMin, LookoutMax) : UnityEngine.Random.Range(WindowMin, WindowMax);
            roamKind = kind; roamWho = NoRider; greet = false;
            // the stand leg points the way it faces: over the edge, or out of the window
            SetPath(State.Roam, new[] { corner, spot, spot + dir * 0.01f, corner }, new[] { 0f, -stay, 0f });   // (Draw faces a still leg its flat way)
            LastRoam = LastUp = (kind == RoamLookout ? "a lookout over the edge" : "a look out of the window") + (Upstairs(spot, upperY) ? " upstairs" : "")
                + " at " + Ship.InverseTransformPoint(spot).ToString("F1") + " for " + stay.ToString("0") + " s (" + pts.Length + " points)";
            Plugin.Dbg("Jumping Spider: the stowaway goes off round the ship: " + LastRoam + ".");
            return LastRoam;
        }

        // ---- the big entrance ----
        private static bool favWasIn, entrance;
        private static PlayerControllerB favSeen;
        private static int entranceGreetLeg = -1;
        private static float entranceNext;
        private const byte RoamEntrance = 5;                           // (roamKind, on a Fetch way: the big entrance)

        // host, every tick
        private static void EntranceTick(StartOfRound s)
        {
            PlayerControllerB fav = SpiderFavourite.Player;
            bool inNow = fav != null && fav.isPlayerControlled && !fav.isPlayerDead && fav.isInHangarShipRoom;
            bool came = inNow && !favWasIn && fav == favSeen;              // a new favourite (or a fresh load) is not a boarding
            favWasIn = inNow; favSeen = fav;
            if (entrance)
            {   // greeting only once down beside them (the last still leg), not on the way
                if (state != State.Fetch) { entrance = false; entranceGreetLeg = -1; }
                else { float into; bool want = LegAt(Time.time - since, out into) == entranceGreetLeg; if (want != greet) { greet = want; nextSend = 0f; } }
            }
            if (!came || Time.time < entranceNext || s.shipIsLeaving || !(s.inShipPhase || s.shipHasLanded)) return;
            string r = BigEntrance(fav);
            if (r.StartsWith("leaps")) entranceNext = Time.time + EntranceEvery;
        }

        internal static string EntranceWhy = "";

        internal static string EntranceNow()
        {
            PlayerControllerB p = SpiderFavourite.Player;
            if (p == null && StartOfRound.Instance != null) foreach (PlayerControllerB q in StartOfRound.Instance.allPlayerScripts) if (q != null && q.isPlayerControlled && !q.isPlayerDead) { p = q; break; }
            return BigEntrance(p);
        }

        // Host: up to an edge over its favourite, and down beside them to greet them; then back to its spot. Says what it did.
        private static string BigEntrance(PlayerControllerB fav)
        {
            if (!Net.IsHost || fav == null || Ship == null || prop == null || hidden || dance != SpiderDancing.None || fetchDone != null) return LastUp = "cannot now";
            bool upTrip = state == State.Roam && (roamKind == RoamLookout || roamKind == RoamWindow || roamKind == RoamRadar);
            if (state != State.Aboard && !upTrip) return LastUp = "cannot now (state " + state + ")";
            if (!ShipWalk.Ready()) return LastUp = "no floor grid";
            float upperY = UpperY(); if (float.IsNaN(upperY)) return LastUp = "no upper floor";
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault; Vector3 up = Ship.up;
            Vector3 here = state == State.Aboard ? Ship.TransformPoint(Corner()) : prop.transform.position, favAt = fav.transform.position;
            if (Upstairs(favAt, upperY)) return LastUp = "its favourite is upstairs";
            if (!fav.isInHangarShipRoom || !InRoom(favAt + up * 0.5f)) return LastUp = "its favourite is not in the ship";
            // the edge spot nearest them with a clear leap down to beside them
            leapNoLip = leapHopHit = leapDropHit = 0;
            Vector3 bestEdge = Vector3.zero, bestMeet = Vector3.zero, bestOut = Vector3.zero; float bd = 1e9f, bestHop = 0f; int notUp = 0, low = 0, hit = 0, unreached = 0;
            // the nearest spot up there over them (rings round them, nearest first) that it can get to, with a clear leap down beside them
            float upWorld = Ship.TransformPoint(new Vector3(0f, upperY, 0f)).y;
            for (float ring = 1.5f; ring <= EntranceReach && bd > 1e8f; ring += 0.75f)
                for (int d = 0; d < 16; d++)
                {
                    Vector3 dir = Quaternion.AngleAxis(d * 22.5f, up) * Ship.forward, top = favAt + dir * ring; top.y = upWorld + 2.5f;
                    RaycastHit h;
                    if (!Physics.Raycast(top, -up, out h, 3.5f, mask, QueryTriggerInteraction.Ignore) || !UpLevel(h.point, upperY) || Vector3.Dot(h.normal, up) < 0.75f) { notUp++; continue; }
                    Vector3 edge = h.point, meet = FloorAt(favAt + dir * 0.9f);
                    if (!InRoom(meet + up * 0.3f)) { low++; continue; }
                    if (Vector3.Dot(edge - meet, up) < EdgeDrop) { low++; continue; }
                    Vector3 outAt; float hop;
                    if (!LeapOut(edge, meet, mask, out outAt, out hop)) { hit++; continue; }
                    if (!ShipWalk.Reaches(here, edge) || !ShipWalk.Reaches(meet, Ship.TransformPoint(Corner()))) { unreached++; continue; }
                    bd = ring; bestEdge = edge; bestMeet = meet; bestOut = outAt; bestHop = hop; break;
                }
            EntranceWhy = "spots round them: not up there " + notUp + ", no drop " + low + ", leap blocked " + hit + ", out of reach " + unreached + " (leaps: no edge " + leapNoLip + ", hop out blocked " + leapHopHit + ", drop blocked " + leapDropHit + " by " + leapDropBy + ")";
            if (bd > 1e8f) return LastUp = "no edge with a clear leap down to " + fav.playerUsername;
            Vector3 corner = Ship.TransformPoint(Corner()), see = favAt - bestEdge, meetFace = favAt - bestMeet;
            see -= up * Vector3.Dot(see, up); meetFace -= up * Vector3.Dot(meetFace, up);
            roamKind = RoamEntrance; roamWho = NoRider; greet = false;
            // walk up there, a moment at the edge eyeing them, a hop out over it, the drop down beside them, greeting, then home
            SetPath(State.Fetch, new[] { here, bestEdge, bestEdge + see.normalized * 0.01f, bestOut, bestMeet, bestMeet + meetFace.normalized * 0.01f, corner },
                new[] { 0f, -EntrancePause, bestHop, Fall, -SpiderFavourite.CheerFor, 0f });
            entranceGreetLeg = -1; for (int k = 0; k < arcs.Length; k++) if (arcs[k] < 0f) entranceGreetLeg = k;   // the walk up may have gained points
            entrance = true; greetUntil = 0f; greetReady = Time.time + 20f; entranceNext = Time.time + 10f;
            LastUp = "leaps down from " + Ship.InverseTransformPoint(bestEdge).ToString("F1") + " to greet " + fav.playerUsername + " (" + bd.ToString("0.0") + " m out, " + pts.Length + " points)";
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " makes a big entrance: " + LastUp + ".");
            return LastUp;
        }

        private static int leapNoLip, leapHopHit, leapDropHit; private static string leapDropBy = "";
        private const float Fall = 0.01f;                              // a leg's arc for a straight drop (a hop, so it is drawn in the air)

        // From a spot up there towards 'meet' below: the point just out past the edge, a little over the spot's height, and the arc of
        // the hop out to it (low, or high over a railing). False if neither hop, or the drop from there to 'meet', is clear.
        private static bool LeapOut(Vector3 edge, Vector3 meet, int mask, out Vector3 outAt, out float hop)
        {
            outAt = Vector3.zero; hop = 0f; Vector3 up = Ship.up, dir = meet - edge; dir -= up * Vector3.Dot(dir, up);
            float flat = dir.magnitude; if (flat < 0.3f) return false;
            dir /= flat;
            for (float d = 0.25f; d < flat - 0.3f; d += 0.25f)
            {
                RaycastHit h; Vector3 p = edge + dir * d + up * 0.3f;
                if (!InRoom(p) || Physics.CheckSphere(p, 0.12f, mask, QueryTriggerInteraction.Ignore)) return false;   // out through a window, or into a wall
                if (Physics.Raycast(p, -up, out h, 12f, mask, QueryTriggerInteraction.Ignore) && Vector3.Dot(edge - h.point, up) < EdgeDrop) continue;   // still over the floor (or a rail)
                outAt = edge + dir * Mathf.Min(d + 0.35f, flat - 0.3f) + up * 0.3f;
                break;
            }
            if (outAt == Vector3.zero) { leapNoLip++; return false; }
            if (ArcClear(edge, outAt, 0.35f, mask)) hop = 0.35f;
            else if (ArcClear(edge, outAt, 1.3f, mask)) hop = 1.3f;     // over the railing
            else { leapHopHit++; return false; }
            RaycastHit c;
            if (Physics.Linecast(outAt + up * 0.3f, meet + up * 0.3f, out c, mask, QueryTriggerInteraction.Ignore)) { leapDropHit++; leapDropBy = c.collider.name; return false; }
            return true;
        }

        // the leap's sine arc (as Draw flies it) is clear of the ship
        private static bool ArcClear(Vector3 a, Vector3 b, float arc, int mask)
        {
            Vector3 up = Ship.up, last = a + up * 0.3f;
            for (int i = 1; i <= 10; i++)
            {
                float t = i / 10f;
                Vector3 next = Vector3.Lerp(a, b, t) + up * (0.3f + Mathf.Sin(Mathf.PI * t) * arc);
                if (Physics.Linecast(last, next, mask, QueryTriggerInteraction.Ignore)) return false;
                last = next;
            }
            return true;
        }
    }
}
