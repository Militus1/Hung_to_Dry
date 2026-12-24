// The head carry. A crawling patient the medic has hold of lies on top of his head, facing the way he goes, legs trailing behind.
// Nothing new is sent: every game already knows who he holds, and each places that player from where it sees him, just before
// Injury Overhaul poses the body (IOCompat.PosePrefix).
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SpiderRide
    {
        internal static bool Ready;                                     // the hook that places them is in
        internal static float Ahead = 0.25f, Up = 0.45f;                // m: the player's origin from his (their hips lie 0.55 m behind it)
        internal static float LegDroop = 0.35f;                         // m below their origin that the trailing feet may hang
        private const float MountTime = 0.45f, MountHop = 0.3f, TooFar = 5f;

        private sealed class Rider
        {
            internal PlayerControllerB P; internal JumpingSpiderAI By; internal Vector3 From; internal float Since;
            internal bool Towed, Waiting; internal float Worst, NextLog; internal List<Vector3> Trail; internal GameObject Web; internal LineRenderer Strand, Wrap;
        }
        private static readonly Dictionary<int, Rider> riders = new Dictionary<int, Rider>();

        internal static bool OnHead(int slot) { Rider r; return riders.TryGetValue(slot, out r) && !r.Towed; }

        private static bool Near(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude <= TooFar * TooFar; }

        // Every game. The kidnapper fox drags by the tongue without ever setting inAnimationWithEnemy, so it is asked for by name:
        // left out, he put them back on his head every frame while it pulled.
        internal static bool Grabbed(PlayerControllerB p)
        {
            if (p.inAnimationWithEnemy != null) return true;
            if (RoundManager.Instance == null) return false;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                BushWolfEnemy fox = e as BushWolfEnemy;
                if (fox != null && !fox.isEnemyDead && fox.draggingPlayer == p) return true;
            }
            return false;
        }

        // the way he faces, on the flat
        private static Vector3 Way(JumpingSpiderAI bob)
        {
            Vector3 way = bob.transform.forward; way.y = 0f;
            return way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward;
        }

        private static Vector3 SeatOn(JumpingSpiderAI bob, Vector3 way) { return bob.transform.position + way * Ahead + Vector3.up * Up; }

        private static void Face(PlayerControllerB p, Vector3 way) { p.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f); }

        // every game, once a frame for each player: true = on his head this frame
        internal static bool Place(PlayerControllerB p, bool crawling)
        {
            int slot = (int)p.playerClientId;
            bool mine = p == GameNetworkManager.Instance.localPlayerController;
            bool grabbed = Grabbed(p);                                  // a monster has them: it keeps them
            JumpingSpiderAI bob = crawling && !Cocoon.IsCocooned(p) && !grabbed ? SpiderMedic.HeldBy(slot) : null;
            Rider r;
            riders.TryGetValue(slot, out r);
            if (r != null && r.P != p) { Unweb(r); riders.Remove(slot); r = null; }       // left over from another lobby
            if (bob == null)
            {
                if (r == null) return false;
                Unweb(r);
                if (mine && !p.isPlayerDead && !Cocoon.IsCocooned(p) && !grabbed && !SetDown(p, r.By))
                {
                    r.Waiting = true;
                    Move(p, true, p.transform.position);          // no floor to be found under them: he keeps them until there is
                    return true;
                }
                riders.Remove(slot);
                return false;
            }
            Vector3 way = Way(bob);
            // (just through a door one of the two is there before the other: wait for him, never slide them across the map)
            if (!Near(p.transform.position, SeatOn(bob, way))) return false;
            if (r == null)
            {
                riders[slot] = r = new Rider { P = p, From = p.transform.position, Since = Time.time };
                Plugin.Dbg("[HTD-RIDE] player " + slot + " climbs on at " + r.From.ToString("F1") + (mine ? " (me)." : "."));
            }
            r.By = bob; r.Waiting = false;
            if (Tow && !bob.InHop) { Drag(r, p, mine, bob, way); return true; }       // towed on the ground; on his head over a jump or drop
            if (r.Towed) { r.Towed = false; r.Trail = null; r.From = p.transform.position; r.Since = Time.time; Unweb(r); }
            Seat(r, p, mine);
            if (!hooked) { hooked = true; Application.onBeforeRender += BeforeRender; }
            return true;
        }

        private static void Seat(Rider r, PlayerControllerB p, bool mine)
        {
            Vector3 way = Way(r.By), to = SeatOn(r.By, way);
            float k = Mathf.Clamp01((Time.time - r.Since) / MountTime);
            Move(p, mine, Vector3.Lerp(r.From, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * MountHop));
            // their own game keeps its look (the body is hidden there); the others see them lie along him
            if (!mine) Face(p, way);
        }

        // He may be moved (a leap, a joiner's smoothing) after the pose placed them in the same frame, which showed them trailing him by a
        // frame: they are seated once more when everything has moved, just before the frame is drawn.
        private static bool hooked;
        private static void BeforeRender()
        {
            foreach (Rider r in riders.Values)
            {
                if (r.Towed || r.Waiting || r.P == null || r.By == null || !Near(r.P.transform.position, r.By.transform.position)) continue;
                Vector3 was = r.P.transform.position;
                Seat(r, r.P, r.P == GameNetworkManager.Instance.localPlayerController);
                // how far behind they would have been drawn, the worst of each second while he is in the air
                if (r.By.InHop) r.Worst = Mathf.Max(r.Worst, Vector3.Distance(was, r.P.transform.position));
                if (r.Worst > 0f && Time.time >= r.NextLog)
                {
                    Plugin.Log.LogInfo("[HTD-RIDE] leap: patient was " + r.Worst.ToString("F2") + " m out before the last seating.");
                    r.Worst = 0f; r.NextLog = Time.time + 1f;
                }
            }
        }

        // ---- The waist tow (the other look, for Matthew to choose from) ----
        // A web round their waist and a taut strand to him. They lie behind him and come along the very way he went (his trail), on
        // the floor, so they never cut a corner or leave the ground.
        internal static bool Tow;                                       // test switch: set on every game
        internal static float TowBehind = 2.6f, TowEase = 5f;           // m from him to their waist; m/s at most that they are moved
        private const float Waist = 0.55f, WaistUp = 0.3f;              // Injury Overhaul lays the hips this far behind and above the origin

        private static void Drag(Rider r, PlayerControllerB p, bool mine, JumpingSpiderAI bob, Vector3 way)
        {
            Vector3 lead = bob.transform.position;
            if (!r.Towed)
            {
                r.Towed = true;
                r.Trail = new List<Vector3> { lead - way * (TowBehind + 0.5f), lead };
            }
            List<Vector3> t = r.Trail;
            if (!Near(t[t.Count - 1], lead)) { t.Clear(); t.Add(lead - way * TowBehind); t.Add(lead); }   // through a door
            else if ((t[t.Count - 1] - lead).sqrMagnitude > 0.01f) t.Add(lead);
            // the point of his trail that is TowBehind back from him: where their waist belongs
            Vector3 at = t[0], from = lead;
            float left = TowBehind;
            for (int i = t.Count - 1; i >= 0; i--)
            {
                float seg = Vector3.Distance(from, t[i]);
                if (seg >= left) { at = Vector3.Lerp(from, t[i], left / Mathf.Max(seg, 0.001f)); if (i > 0) t.RemoveRange(0, i); break; }
                left -= seg; from = t[i]; at = t[i];
            }
            Vector3 toHim = lead - at; toHim.y = 0f;
            Vector3 face = toHim.sqrMagnitude > 0.01f ? toHim.normalized : way;
            Vector3 origin = at + face * Waist;
            RaycastHit hit;
            if (Physics.Raycast(origin + Vector3.up * 0.8f, Vector3.down, out hit, 3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) origin = hit.point;
            Move(p, mine, Vector3.MoveTowards(p.transform.position, origin, TowEase * Time.deltaTime));
            if (!mine) Face(p, face);
            DrawWeb(r, p.transform.position - face * Waist + Vector3.up * WaistUp, face, lead - way * 0.55f + Vector3.up * 0.35f);
        }

        private const int Turns = 3, Around = 16;
        internal static float TowGlow = 1f;
        private static Material towSilk;
        private static void DrawWeb(Rider r, Vector3 waist, Vector3 face, Vector3 him)
        {
            if (r.Web == null)
            {
                r.Web = new GameObject("HungToDry_TowWeb");
                r.Strand = OrbWeaverAI.SilkLine(r.Web);
                GameObject w = new GameObject("Wrap"); w.transform.SetParent(r.Web.transform, false);
                r.Wrap = OrbWeaverAI.SilkLine(w);
                r.Wrap.positionCount = Turns * Around + 1;
                if (towSilk == null)
                {
                    towSilk = new Material(OrbWebs.Silk()) { name = "HungToDry tow silk" };     // to be seen from 10 m, in the dark too
                    if (towSilk.HasProperty("_EmissiveColor")) towSilk.SetColor("_EmissiveColor", Color.white * TowGlow);
                }
                r.Strand.sharedMaterial = towSilk; r.Wrap.sharedMaterial = towSilk;
                r.Strand.startWidth = r.Strand.endWidth = 0.13f; r.Wrap.startWidth = r.Wrap.endWidth = 0.1f;
            }
            Vector3 side = Vector3.Cross(Vector3.up, face).normalized;
            for (int i = 0; i <= Turns * Around; i++)
            {
                float a = i * Mathf.PI * 2f / Around;
                r.Wrap.SetPosition(i, waist + side * (Mathf.Cos(a) * 0.34f) + Vector3.up * (Mathf.Sin(a) * 0.28f) + face * (0.16f * ((float)i / (Turns * Around) - 0.5f)));
            }
            Vector3 knot = waist + Vector3.up * 0.28f + face * 0.08f;
            r.Strand.SetPosition(0, him); r.Strand.SetPosition(1, knot);
        }

        private static void Unweb(Rider r) { if (r.Web != null) Object.Destroy(r.Web); r.Web = null; }

        // their own game: down on to the floor under where they lay, or under him, whichever is higher (where they lay can be past the
        // edge of a walkway he stands on). False: no floor under either while he is still there to hold them.
        private static bool SetDown(PlayerControllerB p, JumpingSpiderAI bob)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            Vector3 spot = p.transform.position;
            // (just through a door he may still be shown on the other side of it: nowhere near them, so he has no say in where they go.
            // Taking his spot then threw the patient back into the facility, 22 Dec)
            bool near = bob != null && Near(bob.transform.position, spot);
            Vector3 his = near ? bob.transform.position : spot;
            RaycastHit mine, under = default(RaycastHit);
            bool onSpot = Physics.Raycast(spot + Vector3.up * 0.3f, Vector3.down, out mine, 20f, mask, QueryTriggerInteraction.Ignore)
                && !(near && Physics.Linecast(his + Vector3.up * 0.6f, spot, mask, QueryTriggerInteraction.Ignore));       // (not behind a wall from him)
            Vector3 down = onSpot ? mine.point : spot;
            bool onHis = near && Physics.Raycast(his + Vector3.up * 0.6f, Vector3.down, out under, 20f, mask, QueryTriggerInteraction.Ignore);
            if (onHis && (!onSpot || under.point.y > down.y + 0.5f)) down = under.point;
            if (!onSpot && !onHis) return !near;          // (with him gone or far off there is nothing to hold them: let them be)
            down = OffFurniture(down, mask);
            Move(p, true, down + Vector3.up * 0.05f);
            Plugin.Dbg("[HTD-RIDE] set down off his head at " + down.ToString("F1") + ".");
            return true;
        }

        // in the ship, the first thing under them can be a table, a crate or a bunk: then the nearest clear spot beside it that is lower.
        // Measured from what is around it, so it holds on any deck (2 Story Ship's upper floor is 5 m over the lower one)
        private static Vector3 OffFurniture(Vector3 down, int mask)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s.shipInnerRoomBounds == null || !s.shipInnerRoomBounds.bounds.Contains(down + Vector3.up * 0.3f)) return down;
            Vector3 high = down + Vector3.up * 0.4f, best = down;
            for (float out_ = 0.5f; out_ <= 2f; out_ += 0.5f)
                for (int k = 0; k < 8; k++)
                {
                    Vector3 at = high + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * out_;
                    RaycastHit h;
                    if (!Physics.Linecast(high, at, mask, QueryTriggerInteraction.Ignore)
                        && Physics.Raycast(at, Vector3.down, out h, 3f, mask, QueryTriggerInteraction.Ignore)
                        && h.normal.y > 0.9f && h.point.y < best.y - 0.3f) best = h.point;
                }
            return best;
        }

        private static void Move(PlayerControllerB p, bool mine, Vector3 at)
        {
            if (!mine) { p.transform.position = at; return; }
            bool was = p.thisController.enabled;
            p.thisController.enabled = false;           // (moved as a teleport moves them: the controller does not put them back)
            p.transform.position = at;
            p.thisController.enabled = was;
            p.fallValue = 0f; p.fallValueUncapped = 0f; p.takingFallDamage = false;
        }
    }

    // With a patient on his head he does not glide over a jump, climb or drop: he leaps it. That is an ordinary hop, so the other games draw it with nothing new sent, and the rider
    // follows the spider each game draws.
    public partial class JumpingSpiderAI
    {
        internal bool InHop { get { return mood == Mood.Hop; } }
        internal static float RideLeapRise = 0.5f, RideLeapAcross = 1.2f;   // m: a link climbing or dropping more, or wider, is leapt
        private bool medicLeaping;

        // host, from MedicCarrying: true = he has left the ground for the far side of the link ahead
        private bool MedicLeap(Vector3 goal)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            OffMeshLinkData link;
            if (agent.isOnOffMeshLink) link = agent.currentOffMeshLinkData;
            else
            {
                if (agent.pathPending || !agent.hasPath || Flat(agent.destination, goal) > 3f) return false;
                link = agent.nextOffMeshLinkData;
                if (!link.valid || Vector3.Distance(transform.position, link.startPos) > MedicLinkStop) return false;
            }
            if (!link.valid) return false;
            Vector3 from = transform.position, to = link.endPos;
            // already at the far end (just landed, the agent not yet off the link): not back again
            if ((from - link.endPos).sqrMagnitude < (from - link.startPos).sqrMagnitude) return false;
            float rise = link.endPos.y - link.startPos.y;
            if (Mathf.Abs(rise) <= RideLeapRise && Flat(link.startPos, link.endPos) <= RideLeapAcross) return false;
            // never down among vain shrouds with them (JumpingSpiderShrouds.cs): he stays on this side and guards
            if (Shrouds.Near(to)) { MedicNoWay(medicFor.transform.position, "vain shrouds where the leap would land"); return true; }
            boardStep = 0; boardAloft = false; LeaveGround();
            agent.enabled = false;
            leapFrom = from; leapTo = to;
            float len = Vector3.Distance(from, to);          // a plain leap, however far down: no parachute with a patient (Matthew)
            leapDur = Mathf.Clamp(len / 6f, 0.55f, 1.3f); leapArc = 0.6f + 0.09f * len;
            SetMood(Mood.Hop);
            Plugin.Log.LogInfo("[HTD-RIDE] " + SpiderPet.Name + " leaps from " + from.ToString("F1") + " to " + to.ToString("F1") + " with them on his head.");
            return true;
        }

        // whatever else he was about is dropped
        private void LeaveGround()
        {
            medicLeaping = true; medicCarryAt = Time.time;
            hopping = false; watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false; hasGoal = false;
        }

        // host, at the end of that flight: down on the mesh and back to the carry
        private void MedicLeapLanded()
        {
            medicLeaping = false;
            if (boardStep > 0 && (leapTo - boardTo).sqrMagnitude < 0.01f) { BoardLanded(); return; }
            boardStep = 0;                                           // (a dodge took him off that way: this is its landing)
            if (medicFor == null) hopping = true;          // the rescue ended in mid-air: an ordinary hop's landing
            Land();
            if (medicLeaping) return;                                // left up on the ship: Land set him flying again (Stranded)
            if (medicFor == null) return;
            SetMood(Mood.Guard);
            medicCarryAt = Time.time; medicBestAt = Time.time; medicBest = float.MaxValue;
        }

        // ---- straight up into the ship with them (Matthew, 22 Dec) ----
        // From the ground behind the railing in front of the doors: over it on to the catwalk, a hop in through the doors, set them down,
        // and back out the same way. (The nav mesh does not reach the ship's floor, so these are plain flights.) Doors shut: they are put
        // down on the catwalk. No clear way, on any ship: the ordinary set-down beside the ship.
        private const int StepUp = 1, StepIn = 2, StepOut = 3, StepDown = 4;
        private const int StepRoof = 11, StepAcross = 12, StepOffRoof = 13;       // the way up from behind (BackWay)
        private int boardStep;                                   // the flight he is on (0: none)
        private Vector3 boardTo; private bool boardWait;          // where that flight ends; the doors shut behind him while inside

        private bool boardAloft;                                 // host: he is up on the ship, where the nav mesh does not reach

        private static bool ShipStays { get { StartOfRound s = StartOfRound.Instance; return s.shipHasLanded && !s.shipIsLeaving; } }

        // host, from Land: something took him off the way up (a dodge) and left him on the ship with nothing to walk on: down on to the
        // catwalk, and the chain goes on from there
        private bool Stranded()
        {
            if (!boardAloft) return false;
            boardAloft = false;
            // (the roof carries some nav mesh of its own, so up high counts too: left there, the patient was set down on the roof)
            NavMeshHit near;
            if (leapTo.y < boardWalk.y + 1f && NavMesh.SamplePosition(leapTo, out near, 2f, NavMesh.AllAreas)) return false;
            if (!ShipStays) return false;           // it goes up with what is on it
            transform.position = leapTo; serverPosition = leapTo;
            Vector3 way = boardWalk - leapTo; way.y = 0f;
            float arc = Stowaway.ArcOver(leapTo, boardWalk, leapTo + way * 0.7f, Mathf.Max(leapTo.y, boardWalk.y));
            while (arc < 8.5f && !FlightClear(leapTo, boardWalk, arc)) arc += 0.8f;
            SetMood(Mood.Landed); SendMove();
            Plugin.Log.LogInfo("[HTD-RIDE] left up on the ship: down to the catwalk.");
            Flight(StepOffRoof, boardWalk, arc, 0.9f);
            return true;
        }

        // host: they shut him in with the patient: out the way he came, once they open
        private bool BoardOut()
        {
            if (!boardWait) return false;
            if (!ShipStays) { boardWait = false; return false; }
            if (StartOfRound.Instance.hangarDoorsClosed) return true;
            boardWait = false; FlightOut();
            return false;
        }
        private Vector3 boardIn, boardWalk, boardGround, boardRail; private float boardTop, boardAt = -99f; private bool boardOk;

        // Coming from behind (Matthew, 22 Dec: "from the back"): up the back of the hull on to the roof, across it, and down on to the
        // catwalk. The roof is found as the roof lookout finds it (JumpingSpiderRoof.cs); no such way: round on the ground to the front.
        private bool boardBack; private float boardOver; private Vector3 boardRoof, boardBrow, boardEdge;

        private bool BackWay()
        {
            Vector3 door = Stowaway.DoorOutside(), mid = StartOfRound.Instance.middleOfShipNode.position;
            Vector3 outward = door - mid; outward.y = 0f; outward.Normalize();
            if (Vector3.Dot(transform.position - mid, outward) >= 0f) return false;             // on the doors' side already
            // the back edge of the roof: down from high up, walking back from the middle of the ship, the last flat piece of ship well
            // above the deck (the hull's back is a sheer wall with nothing to stop on: one leap, Matthew, 22 Dec)
            RaycastHit roof; bool top = false; Vector3 edge = Vector3.zero;
            for (float back = 0f; back < 10f; back += 0.25f)
                if (RoofUnder(new Vector3(mid.x, boardWalk.y + 18f, mid.z) - outward * back, 16f, out roof)) { edge = roof.point; top = true; }
            if (!top) { Plugin.Dbg("[HTD-RIDE] no way up the back: no roof found."); return false; }
            boardEdge = edge - outward * 0.2f; boardRoof = edge + outward * 0.5f;
            NavMeshHit g;
            if (!NavMesh.SamplePosition(new Vector3(edge.x, transform.position.y, edge.z) - outward * 5f, out g, 6f, NavMesh.AllAreas)) { Plugin.Dbg("[HTD-RIDE] no way up the back: no ground behind."); return false; }
            // the roof's edge over the doors: in from the catwalk until there is roof well above it
            bool brow = false;
            for (float back = 0f; back < 6f && !brow; back += 0.25f)
                if (RoofUnder(boardWalk - outward * back + Vector3.up * 14f, 12f, out roof)) { boardBrow = roof.point - outward * 0.3f; brow = true; }
            if (!brow) { Plugin.Dbg("[HTD-RIDE] no way up the back: no roof edge over the doors."); return false; }
            bool up = FlightClear(g.position, boardRoof, UpArc(g.position)), over = false, down = FlightClear(boardBrow, boardWalk, DownArc());
            // across the roof: as low as clears what stands on it (the plain ship has a hatch and a mast up there)
            for (boardOver = 0.8f; boardOver < 8.5f; boardOver += 0.8f)
            {
                over = FlightClear(boardRoof, boardBrow, boardOver);
                if (over) break;
            }
            if (!up || !over || !down) { Plugin.Dbg("[HTD-RIDE] no way up the back: something in the air (up " + up + ", over " + over + ", down " + down + "; from " + g.position.ToString("F1") + " to " + boardRoof.ToString("F1") + ")."); return false; }
            boardGround = g.position;
            return true;
        }

        // a flat piece of the ship itself, well above the deck
        private bool RoofUnder(Vector3 from, float far, out RaycastHit hit)
        {
            StartOfRound s = StartOfRound.Instance;
            return Physics.Raycast(from, Vector3.down, out hit, far, s.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                && hit.transform.IsChildOf(s.elevatorTransform) && hit.normal.y >= RoofSlope && hit.point.y > boardWalk.y + 2f;
        }

        private float UpArc(Vector3 from) { return Stowaway.ArcOver(from, boardRoof, boardEdge, boardRoof.y + 0.3f); }
        private float DownArc() { Vector3 o = boardWalk - boardBrow; o.y = 0f; return Stowaway.ArcOver(boardBrow, boardWalk, boardBrow + o.normalized * 0.6f, boardBrow.y); }

        // host: is there such a way, and can he walk to the foot of it
        private bool BoardWay()
        {
            if (Time.time - boardAt < 3f) return boardOk;
            boardAt = Time.time; boardOk = false;
            if (!ShipStays || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (!Stowaway.Route(out boardIn, out boardWalk, out boardGround, out boardRail, out boardTop)) return false;
            if (!RoomFor(boardWalk) || (!StartOfRound.Instance.hangarDoorsClosed && !FloorInside())) return false;
            boardBack = BackWay();                                       // (moves the foot of the way behind the ship)
            NavMeshPath path = new NavMeshPath();
            boardOk = NavMesh.CalculatePath(transform.position, boardGround, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;
            return boardOk;
        }

        // room just inside, on the floor itself: something standing there would have them put down on top of it
        private bool FloorInside() { return Mathf.Abs(boardIn.y - boardWalk.y) < 0.35f && RoomFor(boardIn); }

        private static bool RoomFor(Vector3 at)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            return Physics.Raycast(at + Vector3.up * 0.4f, Vector3.down, 0.8f, mask, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(at + Vector3.up * 0.75f, 0.3f, mask, QueryTriggerInteraction.Ignore);
        }

        // nothing solid on the way through the air (the ends are on floors, so they are left out)
        private static bool FlightClear(Vector3 from, Vector3 to, float arc)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            for (float t = 0.2f; t < 0.85f; t += 0.1f)
                if (Physics.CheckSphere(Vector3.Lerp(from, to, t) + Vector3.up * (arc * Mathf.Sin(t * Mathf.PI) + 0.4f), 0.2f, mask, QueryTriggerInteraction.Ignore)) return false;
            return true;
        }

        private void Flight(int step, Vector3 to, float arc, float dur)
        {
            boardStep = step; boardTo = to; boardAloft = step != StepDown; LeaveGround();
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            leapFrom = transform.position; leapTo = to; leapArc = arc; leapDur = dur;
            SetMood(Mood.Hop);
            Plugin.Log.LogInfo("[HTD-RIDE] ship flight " + step + ": " + leapFrom.ToString("F1") + " to " + to.ToString("F1") + " (arc " + arc.ToString("0.00") + " m).");
        }

        // host, at the foot of the way: up, if the air is clear
        private bool Board()
        {
            if (boardBack)
            {
                float up = UpArc(transform.position);
                if (!FlightClear(transform.position, boardRoof, up)) { boardOk = false; boardAt = Time.time + 3f; return false; }
                Flight(StepRoof, boardRoof, up, 1.2f);
                return true;
            }
            float arc = Stowaway.ArcOver(transform.position, boardWalk, boardRail, boardTop);
            if (!FlightClear(transform.position, boardWalk, arc)) { boardOk = false; boardAt = Time.time + 30f; Plugin.Log.LogInfo("[HTD-RIDE] something in the air on the way up: the ordinary way instead."); return false; }
            Flight(StepUp, boardWalk, arc, Mathf.Clamp(Vector3.Distance(transform.position, boardWalk) / 6f, 0.6f, 1.3f));
            return true;
        }

        private void FlightIn() { Flight(StepIn, boardIn, 0.1f, 0.55f); }
        private void FlightOut() { Flight(StepOut, boardWalk, 0.1f, 0.55f); }
        private void FlightDown() { Flight(StepDown, boardGround, Stowaway.ArcOver(leapTo, boardGround, boardRail, boardTop), 0.8f); }

        private void BoardLanded()
        {
            transform.position = leapTo; serverPosition = leapTo;
            int step = boardStep; boardStep = 0;
            if (step == StepDown) { boardAloft = false; Land(); return; }
            SetMood(Mood.Landed); SendMove();                    // (between two flights: every game has to see a new one begin)
            bool shut = StartOfRound.Instance.hangarDoorsClosed;
            if (!ShipStays)
            {
                // taking off: the floor inside is the safest place for them, so he still takes the last hop in; otherwise he stops here
                // (they are on the ship, and go up with it)
                if (step == StepUp && !shut && medicFor != null && FloorInside()) { FlightIn(); return; }
                boardAloft = false; MedicEnd("the ship is leaving", SpiderMedic.Cooldown.Value);
                return;
            }
            if (step == StepRoof) { Flight(StepAcross, boardBrow, boardOver, 0.8f); return; }
            if (step == StepAcross) { Flight(StepOffRoof, boardWalk, DownArc(), 0.8f); return; }
            if (step == StepOffRoof)                                     // on the catwalk: as if he had leapt up from the front,
            {                                                            // and the way down afterwards is the front one
                step = StepUp;
                Vector3 ground;
                if (Stowaway.Route(out _, out _, out ground, out _, out _)) boardGround = ground;
            }
            if (medicFor == null && step != StepOut) { FlightDown(); return; }   // the carry ended on the way up
            if (step == StepUp && !shut && FloorInside()) { FlightIn(); return; }
            if (step == StepIn)
            {
                MedicEnd("set them down in the ship", SpiderMedic.Cooldown.Value);
                if (shut) boardWait = true;                          // shut in: out when they open (BoardOut)
                else FlightOut();
                return;
            }
            if (step == StepUp) MedicEnd("the doors are shut: set them down by them", SpiderMedic.Cooldown.Value);
            FlightDown();
        }
    }
}
