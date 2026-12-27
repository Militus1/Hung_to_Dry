// Sounding the ship's loud horn calls Bob home (Militus, 25 Dec 2026: "if players sound the ship horn bob should come running").
// From wherever he is, the facility included, he drops what he is doing and runs for the ship. Only helping someone whose life may be
// on it comes first (a body he is hauling out of a pit he gives up: he climbs out, then goes), and on a head he does not answer (unless he
// climbed on there for the cold: then he gets off and goes, JumpingSpiderSnowRain.cs). Curled up with the cold he ignores it, and
// forgets it: picked up afterwards he does not set off for a blast he lay through, nor for one still sounding as he is picked up. He waits aboard a while, then goes back out. Wild jumpers ignore it.
// Host only: the game sets the cord's hornBlaring on every game, so a joiner's pull is heard too. Log tag: [BOBHORN].
using BepInEx.Configuration;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderHorn
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetAnswersShipHorn", true,
                "Sounding the ship's loud horn calls the named jumping spider back to the ship from wherever it is (only helping someone in danger comes first; if it is hauling a body up out of a pit, it gives that up, climbs out and then goes; it does not answer while riding on a head, unless it climbed on there for the cold; a curled-up one ignores the horn). It waits aboard a while, then goes out again.");
        }

        private static ShipAlarmCord cord;
        private static float nextLook;

        // the horn is one the crew buys, so there may be none; searching the scene is too dear to do every frame
        internal static bool Sounding
        {
            get
            {
                if (cord == null && (Time.time >= nextLook || Time.time < nextLook - 2f))
                {
                    nextLook = Time.time + 2f;
                    cord = Object.FindObjectOfType<ShipAlarmCord>();
                }
                return cord != null && cord.hornBlaring;
            }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal static float HornAnswerFor = 90f;    // s after the last blast that he keeps trying to get home
        internal static float HornLook = 0.6f;        // s he stops and turns to the ship before he sets off

        private float hornUntil, hornLookUntil, hornIgnoredUntil;
        private bool hornDeaf;                        // picked up with the horn going: not for him until it stops

        // host: on his way home because of the horn
        private bool HornBound
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                return Time.time < hornUntil && SpiderPet.Is(this) && !stowed && !curled && !(stunNormalizedTimer > 0f) && mood != Mood.Latch
                    && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && Stowaway.CanTakeBack;
            }
        }

        private bool HornLooking { get { return Time.time < hornLookUntil; } }
        internal bool HornCalled { get { return Time.time < hornUntil; } }

        private float hornTraceUntil, hornTraceNext;

        // host, logging only: with DebugLogging on, what he is doing for 150 s after a blast, every 3 s. Log tag: [HORNSTILL].
        private void HornTrace()
        {
            if (Time.time >= hornTraceUntil || Time.time < hornTraceNext || !SpiderPet.Is(this) || !Plugin.DebugLogging.Value) return;
            hornTraceNext = Time.time + 3f;
            StartOfRound s = StartOfRound.Instance;
            Vector3 home = Stowaway.HomeSpot();
            string nav = "no agent";
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                UnityEngine.AI.NavMeshPath whole = new UnityEngine.AI.NavMeshPath();
                agent.CalculatePath(home, whole);
                Vector3 end = whole.corners.Length > 0 ? whole.corners[whole.corners.Length - 1] : Vector3.zero;
                nav = "speed " + agent.speed.ToString("0.0") + ", moving " + agent.velocity.magnitude.ToString("0.0") + ", stopped " + agent.isStopped
                    + ", path " + (agent.hasPath ? agent.pathStatus.ToString() : "none") + (agent.pathPending ? " (pending)" : "")
                    + ", to " + agent.destination.ToString("F1") + ", left " + agent.remainingDistance.ToString("0.0")
                    + ", fresh path home " + whole.status + " ending " + end.ToString("F1");
            }
            Plugin.Dbg("Jumping Spider: [HORNSTILL] at " + transform.position.ToString("F1") + ", home " + home.ToString("F1")
                + ", bound " + HornBound + " (left " + Mathf.Max(0f, hornUntil - Time.time).ToString("0") + " s, sounding " + SpiderHorn.Sounding
                + ", can board " + Stowaway.CanTakeBack + ", landed " + s.shipHasLanded + ", saving " + Saving + "), outside " + isOutside
                + ", mood " + mood + ", door bound " + DoorBound + ", stun " + stunNormalizedTimer.ToString("0.0") + ", " + nav + ".");
        }

        private void HornListen()
        {
            HornTrace();
            if (hornDeaf && !SpiderHorn.Sounding) hornDeaf = false;
            if (mood == Mood.Latch) { hornUntil = 0f; return; }      // riding: he stays where he is
            if (curled) hornUntil = 0f;                              // curled up: nothing is kept for later
            if (hornDeaf || SpiderHorn.On == null || !SpiderHorn.On.Value || !SpiderPet.Is(this) || !SpiderHorn.Sounding) return;
            if (curled)
            {
                if (Time.time >= hornIgnoredUntil) Plugin.Dbg("Jumping Spider: [BOBHORN] heard the horn curled up with the cold, ignored.");
                hornIgnoredUntil = Time.time + 5f;                   // one line for a run of blasts
                return;
            }
            if (Time.time >= hornUntil)
            {
                hornLookUntil = Time.time + HornLook;
                doorSince = Time.time;
                Plugin.Dbg("Jumping Spider: [BOBHORN] heard the horn, " + (isOutside ? "outside" : "in the facility") + ", "
                    + Vector3.Distance(transform.position, Stowaway.DoorOutside()).ToString("0") + " m from the doors, mood " + mood + (Saving ? ", helping someone first" : "") + ".");
            }
            hornUntil = Time.time + HornAnswerFor;
            hornTraceUntil = Time.time + 150f;
        }

        // the way out that makes the shortest trip: to the door in here, then from its other end to the ship
        private EntranceTeleport DoorHome()
        {
            EntranceTeleport best = null; float bestD = float.MaxValue;
            Vector3 ship = Stowaway.DoorOutside();
            foreach (EntranceTeleport e in DoorCrossing.Doors())
            {
                if (e == null || e.entrancePoint == null || e.isEntranceToBuilding) continue;
                EntranceTeleport other = DoorCrossing.Pair(e);
                if (other == null) continue;
                float d = Vector3.Distance(transform.position, e.entrancePoint.position) + Vector3.Distance(other.entrancePoint.position, ship);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        // Host, every frame, from AttackUpdate. True = the horn has dealt with this frame.
        private bool HornUpdate()
        {
            HornListen();
            // (a leap, or helping someone, finishes first. The crouch of a leap toward home counts: DropForDoor would stand him up)
            if (!HornBound || Saving || InFlight || mood == Mood.Landed || LeapingHome) return false;
            if (Guarding) { EndGuard("the ship's horn", true); return true; }
            if (DropForDoor()) return true;
            // someone drowning, carried off, dragged under or badly hurt still gets him first
            if (LassoUpdate() || RescueUpdate() || DigUpdate() || MedicUpdate()) return true;
            if (QuakeUpdate() || MooseUpdate() || MineUpdate()) return true;
            if (!isOutside) { CatchUp(); return true; }
            return RecallUpdate();
        }

        // Host, from the AI interval, in the facility: run for the door. (Outside, RecallInterval runs him to the ship.)
        private bool HornInterval()
        {
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (HornLooking) { FollowHold(); base.DoAIInterval(); return true; }
            if (isOutside) { FollowStop("the horn"); return RecallInterval(); }
            if (followStep != FollowStep.ToExit) { followStep = FollowStep.ToExit; doorSince = Time.time; followDoor = DoorHome(); }
            if (followDoor == null) followDoor = DoorHome();
            if (followDoor == null) return false;
            FollowWalk(followDoor.entrancePoint.position, RunMost);
            agent.speed = RunMost;
            if (AtDoor(followDoor)) FollowCross(followDoor);
            base.DoAIInterval();
            return true;
        }
    }
}
