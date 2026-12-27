using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // Coming aboard (Militus, 18 Dec 2026: "can we make it climb up the railing and into the ship?"). With the ship's doors open and a
    // lone player inside, the tarantula runs to the ground under the back railing (the stowaway's own route, Stowaway.Route), leaps
    // over the railing on to the catwalk, walks in over the ship's floor grid (ShipWalk, the same walking the stowaway uses) and goes
    // for them like on the moon. Whatever it catches it carries back out the same way, over the railing, before it heads home.
    // The ship has no navmesh, so while it is aboard the body is moved by hand: the agent stays on the moon's navmesh (updatePosition
    // off, Unity docs: the transform is then driven by script and the agent keeps its place) and takes the body back at the rail.
    // Owner only; the other games see the same positions in the movement message. Log tag [TAIBOARD].
    public partial class TarantulaAI
    {
        private struct BoardLeg { public Vector3 To; public float Arc; }
        private bool boarded, bLeaving, bEntering;
        private readonly List<BoardLeg> bLegs = new List<BoardLeg>();
        private Vector3 bFrom, bDoorIn, bCatwalk, bGround, bRail;
        private float bK, bTop, bPlanAt, bGraceAt = -1f, bNoWayAt;
        private const float BoardAt = 2.5f, BoardStop = 2f, BoardLeapSpeed = 7f, BoardLeapMin = 0.5f, BoardMargin = 0.5f, BoardGrace = 1f;
        internal bool Boarded { get { return boarded; } }

        // Inside the ship's room (doorway and floor, not the catwalk).
        private static bool InsideShip(Vector3 p) { StartOfRound s = StartOfRound.Instance; return s != null && s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(p); }

        // May it hunt a player in the ship? The doors open, or it is already in there with them (shutting the doors behind it does not let it go,
        // and it never goes through a shut door either way).
        internal bool BoardAllowed { get { return BoardOpen || (boarded && InsideShip(transform.position)); } }

        // Every game that owns a spider may board while the doors are open (the route is looked for once a second).
        private static float boardCheckAt = -10f; private static bool boardOk;
        internal static bool BoardOpen
        {
            get
            {
                if (Time.time - boardCheckAt > 1f)
                {
                    boardCheckAt = Time.time;
                    boardOk = Plugin.TarantulaBoardShip != null && Plugin.TarantulaBoardShip.Value && Stowaway.DoorsOpen && Stowaway.HomeSpot() != Vector3.zero;
                }
                return boardOk;
            }
        }

        // Owner, from Hunt: the one it wants is in the ship. Not aboard yet: run to the rail, then leap. True if this handled it.
        private bool BoardApproach()
        {
            if (!BoardOpen || StartOfRound.Instance.shipIsLeaving) return false;
            if (!Stowaway.Route(out bDoorIn, out bCatwalk, out bGround, out bRail, out bTop)) return false;
            Vector3 from = transform.position;
            Vector3 off = bGround - from; off.y = 0f;
            if (off.magnitude > BoardAt) { GoTo(bGround, Gait.Run); return true; }
            if (Now == State.Hunt && Adjusting(target)) return true;   // (never on its way to one it has bitten: that is mid-chase)
            boarded = true; bLeaving = false; bEntering = true; hasGoal = false; speedNow = 0f; CancelFeel();
            agent.ResetPath(); agent.velocity = Vector3.zero; agent.updatePosition = false;
            bGraceAt = -1f;
            StartLegs(from);
            bLegs.Add(new BoardLeg { To = bCatwalk, Arc = Stowaway.ArcOver(from, bCatwalk, bRail, bTop) + BoardMargin });
            bLegs.Add(new BoardLeg { To = bDoorIn, Arc = 0f });
            Plugin.Log.LogInfo("[TAIBOARD] at the foot of the railing " + from.ToString("F1") + ": it leaps over it on to the catwalk and goes in.");
            return true;
        }

        // A new way, from here: no legs yet.
        private void StartLegs(Vector3 from) { bLegs.Clear(); bFrom = from; bK = 0f; }

        // Adds the walk over the ship's floor grid. False (and nothing added) if there is no way.
        private bool AddShipWalk(Vector3 from, Vector3 to)
        {
            List<Vector3> way; List<float> arcs;
            if (!ShipWalk.Way(from, to, out way, out arcs)) return false;
            for (int k = 1; k < way.Count; k++) bLegs.Add(new BoardLeg { To = way[k], Arc = arcs[k - 1] });
            return true;
        }

        // Owner, about five times a second while it is aboard and after someone (hunting) or going to the one it bit: the way to them.
        private void BoardAim(PlayerControllerB who, Vector3 goal)
        {
            if (!boarded || bLeaving || bEntering || stunNormalizedTimer > 0f || who == null || Time.time < bPlanAt) return;
            bPlanAt = Time.time + 0.5f;
            Vector3 here = transform.position;
            StartLegs(here);
            if (AddShipWalk(here, goal)) return;
            if (!ShipWalk.Blocked(here, goal)) bLegs.Add(new BoardLeg { To = goal, Arc = 0f });
            else if (Time.time >= bNoWayAt) { bNoWayAt = Time.time + 5f; Plugin.Log.LogInfo("[TAIBOARD] no way across the ship to player " + who.playerClientId + " from " + here.ToString("F1") + "."); }
        }

        // Owner: who it is aboard for (null = nobody, so it leaves).
        private PlayerControllerB BoardWho()
        {
            if (!BoardAllowed || isEnemyDead) return null;
            PlayerControllerB who = Now == State.Hunt ? target : (Now == State.Fetch && !carrying ? prey : null);
            return who != null && who.isInHangarShipRoom ? who : null;
        }

        // Owner: the way out, over the ship's floor to the doorway, across the catwalk and over the railing.
        private void BoardLeave(string why)
        {
            bLeaving = true; bEntering = false;
            Vector3 here = transform.position;
            StartLegs(here);
            // (still outside, as when the doors shut as it came in: straight back along the catwalk)
            if (InsideShip(here) && !AddShipWalk(here, bDoorIn)) bLegs.Add(new BoardLeg { To = bDoorIn, Arc = 0f });
            bLegs.Add(new BoardLeg { To = bCatwalk, Arc = 0f });
            bLegs.Add(new BoardLeg { To = bGround, Arc = Stowaway.ArcOver(bCatwalk, bGround, bRail, bTop) + BoardMargin });
            Plugin.Log.LogInfo("[TAIBOARD] " + why + ": it goes back out over the railing" + (carrying ? " with player " + carriedId : "") + ".");
        }

        // Aboard: letting go leaves them safe only with itself and them over the ship's floor, and not in a leap. On the catwalk or the rail
        // it keeps them, and the rescue outside takes over once it has landed.
        private bool BoardLeaping { get { return bLegs.Count > 0 && bLegs[0].Arc > 0f && bK > 0f; } }
        private bool BoardDropSafe()
        {
            if (BoardLeaping) return false;
            Vector3 held = HeldAt();
            return InsideShip(transform.position) && InsideShip(new Vector3(held.x, transform.position.y, held.z));
        }

        private Vector3 HeldAt()
        {
            return prey.deadBody != null && prey.deadBody.bodyParts != null && prey.deadBody.bodyParts.Length > 6 ? prey.deadBody.bodyParts[6].transform.position : prey.transform.position;
        }

        // May a torch in its eyes make it let go here? Anywhere on the ground; aboard only where that is safe. Logged: where they are then.
        private float torchLogAt;
        private bool TorchDropSafe()
        {
            if (!boarded) return true;
            bool safe = BoardDropSafe();
            if (safe || Time.time >= torchLogAt)
            {
                torchLogAt = Time.time + 1f;
                Plugin.Log.LogInfo("[TORCHDROP] torch in its eyes aboard: " + (safe ? "lets go" : "holds on") + ", at " + transform.position.ToString("F1") + " (in the ship " + InsideShip(transform.position)
                    + "), player " + carriedId + " at " + HeldAt().ToString("F1") + ", leaping " + BoardLeaping + ".");
            }
            return safe;
        }

        // Aboard with someone in its mouth and the named spider there (Militus, 23 Dec, Bob steps in): he rears up where he is, it
        // lets them go and backs out the way it came. There is no fight aboard: that needs a nav mesh.
        private float bRearedAt = -1f;
        private const float BoardRearTime = 0.8f;
        private bool BoardBobSteps()
        {
            if (!carrying || prey == null) { bRearedAt = -1f; return false; }
            if (BoardLeaping) return false;      // a leap in the air comes down first
            if (bRearedAt < 0f)
            {
                if (!BoardDropSafe()) return false;
                if (!Stowaway.RearUp()) return false;
                bRearedAt = Time.time;
                Plugin.Log.LogInfo("[TAIBOARD] " + SpiderPet.Name + " rears up at it, with player " + carriedId + " in its mouth.");
            }
            speedNow = 0f;
            if (Time.time - bRearedAt < BoardRearTime) return true;
            bRearedAt = -1f;
            PlayerControllerB was = prey;
            LetGo(SpiderPet.Name + " saw it off");
            SpiderFight.Spare(was, SpiderFight.SpareFor);
            BoardLeave("seen off");
            return true;
        }

        // Owner, every frame while it is aboard: the walk, the leaps and the stops. True when this moved it (nothing else may this frame).
        private bool BoardFrame(float dt)
        {
            if (!boarded) return false;
            adjustedUntil = Time.time + AdjustLasts;
            // Take-off: the ship's floor leaves the route behind (the points are fixed in the world) and the game only removes the
            // monsters once it is well away. So it drops whoever it holds, to leave with the ship, and is back on the ground at once.
            if (StartOfRound.Instance.shipIsLeaving)
            {
                if (Phase != Attack.None) EndAttack(1f);
                if (prey != null) LetGo("the ship is leaving");
                BoardLanded();
                return true;
            }
            if (Phase != Attack.None) return false;      // rearing up, leaping at them or posing: HuntFrame's own
            if (BoardBobSteps()) return true;
            // stunned, it stays where it is; a leap already in the air still comes down
            if (stunNormalizedTimer > 0f && !BoardLeaping) { speedNow = 0f; return true; }
            Vector3 here = transform.position;
            PlayerControllerB who = BoardWho();
            // the doors shut while it was still on the catwalk: it turns back (never through a shut door). The doors are read as they
            // are now, here and at the doorway below: BoardOpen is up to a second old, longer than the whole way in (leap and walk).
            if (bEntering && !Stowaway.DoorsOpen && !InsideShip(here) && bLegs.Count > 0 && bLegs[0].Arc == 0f) BoardLeave("the doors shut");
            if (!bLeaving && !bEntering)
            {
                if (who != null)
                {
                    bGraceAt = -1f;
                    // near enough: it stands, facing them, and the hunt rears up (or bites) from here
                    Vector3 to = who.transform.position - here; to.y = 0f;
                    if (to.magnitude <= BoardStop || bLegs.Count == 0) { speedNow = 0f; if (to.sqrMagnitude > 0.01f) FaceTo(to, dt); return true; }
                }
                else if (bGraceAt < 0f) bGraceAt = Time.time;
                else if (Time.time - bGraceAt > BoardGrace) BoardLeave("nobody left aboard to go for");
            }
            if (bLegs.Count == 0)
            {
                if (bLeaving) { BoardLanded(); return true; }
                bEntering = false; speedNow = 0f; return true;
            }
            BoardLeg leg = bLegs[0];
            if (bLeaving && leg.To == bCatwalk && !Stowaway.DoorsOpen && InsideShip(here))    // shut in: it waits at the doorway for them to open
            {
                speedNow = 0f;
                if (Time.time >= bNoWayAt) { bNoWayAt = Time.time + 5f; Plugin.Log.LogInfo("[TAIBOARD] the doors are shut: it waits at the doorway."); }
                return true;
            }
            float len = Vector3.Distance(bFrom, leg.To);
            bool leap = leg.Arc > 0f;
            float speed = leap ? BoardLeapSpeed : TopSpeed(Gait.Run);
            float dur = Mathf.Max(leap ? BoardLeapMin : 0.1f, len / Mathf.Max(speed, 0.5f));
            bK += dt / dur;
            float k = Mathf.Clamp01(bK);
            Vector3 at = Vector3.Lerp(bFrom, leg.To, k);
            if (leap) at.y += Mathf.Sin(k * Mathf.PI) * leg.Arc;
            Vector3 dir = leg.To - bFrom; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                if (leap) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                else FaceTo(dir, dt);
            }
            transform.position = at;
            speedNow = leap ? 0f : speed;
            if (k >= 1f)
            {
                bFrom = leg.To; bK = 0f; bLegs.RemoveAt(0);
                if (bLegs.Count == 0 && bEntering) { bEntering = false; Plugin.Log.LogInfo("[TAIBOARD] it is aboard at " + leg.To.ToString("F1") + "."); }
            }
            return true;
        }

        // Owner: it has come down over the railing: the agent takes the body back on the moon's navmesh.
        private void BoardLanded()
        {
            NavMeshHit hit;
            Vector3 at = NavMesh.SamplePosition(transform.position, out hit, 4f, NavMesh.AllAreas) ? hit.position : bGround;
            agent.updatePosition = true; agent.Warp(at);
            boarded = false; bLeaving = false; bEntering = false; hasGoal = false; speedNow = 0f; bLegs.Clear(); bRearedAt = -1f;
            Plugin.Log.LogInfo("[TAIBOARD] back on the ground at " + at.ToString("F1") + ".");
        }

        // Its pounce, aboard or not: where the body is at this point of the leap.
        private void PounceStep(Vector3 at)
        {
            if (boarded) { transform.position = at; return; }
            NavMeshHit nh;
            if (NavMesh.SamplePosition(at, out nh, 3f, NavMesh.AllAreas)) agent.Warp(nh.position);
        }
    }
}
