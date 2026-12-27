// The named jumper goes through the doors after whoever he is with (JumpingSpiderDoorFollow.cs decides when) and keeps near them
// inside. This file: the doors themselves, the walk and the crossing. (Riding in on a head already works: JumpingSpiderRiding.cs.)
// Host only, like all the AI. Log tag: [FOLLOWIN].
// DoorCrossing is shared: anything that has to move a creature through an entrance (the medic carry, say) calls Cross.
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SpiderFollowIn
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetFollowsIntoFacility", true,
                "The named jumping spider goes through the main entrance or a fire exit after whoever it is with, both ways, whatever it is doing (only helping someone in danger, hauling a body up out of a pit or guarding it, the ship's horn or running home to the ship comes first; a curled-up one, or one gone in alone to get warm, stays where it is), and keeps close inside. (Riding in on a head is separate and always on.)");
        }
    }

    // Moving a creature through an entrance: the two ends of a door are two EntranceTeleports with the same id.
    internal static class DoorCrossing
    {
        private static EntranceTeleport[] doors = new EntranceTeleport[0];
        private static float doorsAt = -99f;

        // every door in the level. Searching the whole scene is too dear to do every frame, so the result is kept for a second
        // (or until one of them is destroyed, as when a level is unloaded)
        internal static EntranceTeleport[] Doors()
        {
            bool stale = Time.time - doorsAt >= 1f || Time.time < doorsAt;
            foreach (EntranceTeleport e in doors) if (e == null) stale = true;
            if (stale) { doors = Object.FindObjectsOfType<EntranceTeleport>(); doorsAt = Time.time; }
            return doors;
        }

        // the nearest door of a kind to a point: 'fromOutside' = the door on the moon's surface (leads in), else the one inside (leads out)
        internal static EntranceTeleport Nearest(bool fromOutside, Vector3 near)
        {
            EntranceTeleport best = null; float bestD = float.MaxValue;
            foreach (EntranceTeleport e in Doors())
            {
                if (e == null || e.entrancePoint == null || e.isEntranceToBuilding != fromOutside) continue;
                float d = (e.entrancePoint.position - near).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        // the other end of that door (same id, opposite side)
        internal static EntranceTeleport Pair(EntranceTeleport e)
        {
            if (e == null) return null;
            foreach (EntranceTeleport o in Doors())
                if (o != null && o != e && o.entranceId == e.entranceId && o.isEntranceToBuilding != e.isEntranceToBuilding && o.entrancePoint != null) return o;
            return null;
        }

        // door name for log lines
        internal static string Name(EntranceTeleport e)
        {
            return e.entranceId == 0 ? "the main entrance" : "fire exit " + e.entranceId;
        }
    }

    public partial class JumpingSpiderAI
    {
        // Where he stands after a door. SamplePosition looks straight down (and up) before it looks sideways, so a wide search can pick the
        // ground under a walkway over the walkway itself a step to one side (main entrance, 22 Dec): near first, wide only if that finds nothing.
        // False: no nav mesh anywhere near that door, so he does not go through (there is nowhere to put him).
        private static bool ExitSpot(Vector3 door, out Vector3 spot)
        {
            string tried = "";
            spot = door; bool found = false;
            foreach (float reach in new[] { 1f, 2f, 6f, 15f })
            {
                NavMeshHit hit;
                bool ok = NavMesh.SamplePosition(door, out hit, reach, NavMesh.AllAreas);
                tried += " " + reach.ToString("0") + " m " + (ok ? hit.position.ToString("F1") : "none") + ";";
                if (ok && !found) { spot = hit.position; found = true; }
            }
            Plugin.Dbg("[HTD-EXIT] door exit " + door.ToString("F1") + ":" + tried + " used " + (found ? spot.ToString("F1") : "nothing: he stays") + ".");
            return found;
        }

        internal static float FollowReach = 1.8f;      // it crosses once it is this near the door
        internal static float FollowKeep = 4f;         // inside it stays about this far from the crew member it follows
        internal static float FollowRun = 12f;         // further than this behind: it runs

        private enum FollowStep : byte { None, ToDoor, Inside, ToExit }
        private FollowStep followStep;
        private EntranceTeleport followDoor;

        private float FollowRunSpeed { get { return ChaseSpeed * 0.8f; } }

        internal string FollowState() { return followStep + ", isOutside " + isOutside + ", at " + transform.position.ToString("F1") + ", mood " + mood; }

        private static PlayerControllerB NearestInside(Vector3 from)
        {
            PlayerControllerB best = null; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Living(p) || !p.isInsideFactory) continue;
                float d = (p.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // In the facility other than on a ride (the ride has its own rule, JumpingSpiderLatch.cs): he followed the crew in, is tending
        // or guarding there, or has hopped off a rider's head in there to ward something off. Only the host knows; it tells the
        // other games with the movement (the lever may be pulled by any of them).
        private bool onFootInsideTold;
        internal bool InFacilityOnFoot
        {
            get
            {
                if (!IsOwner) return onFootInsideTold;
                if (mood == Mood.Latch) return false;
                return !isOutside || (wardStage != 0 && wardFor != null && wardFor.isInsideFactory);
            }
        }

        // Would he be left in the facility if the ship went now? Not with a body (he slips out) or gone in to get warm (he runs for
        // it), and only the host knows of a haul or a warm-up. So the host works it out and sends the answer at the end of the movement
        // message (JumpingSpiderEnemy.cs), and the ship lever reads it on whichever game pulls it. (Militus)
        private bool leftToldIfShipGoes;
        internal bool LeftIfShipGoes
        {
            get { return IsOwner ? InFacilityOnFoot && !(GuardCatchesShip && (Guarding || Hoisting)) && !warmingInside : leftToldIfShipGoes; }
        }

        // host, every frame: the ship goes while the named one is in there on foot, so he is left behind (JumpingSpiderLeftBehind.cs).
        // With a body (guarding it, or hauling it up) he is not: he slips out, and the run for the ship takes him aboard.
        private void LeftInFacility()
        {
            if (!StartOfRound.Instance.shipIsLeaving || !SpiderPet.Is(this) || !InFacilityOnFoot || warmingInside) return;   // (gone in alone to get warm: he runs for it)
            FollowStop("the ship is leaving");
            MedicEnd("the ship is leaving", 0f);
            if (GuardCatchesShip && (Guarding || Hoisting))
            {
                Plugin.Dbg("Jumping Spider: [BOBGUARD] the ship is leaving while he has a body, he slips out to catch it.");
                HoistSnap("the ship is leaving");
                if (Guarding) EndGuard("the ship is leaving", true); else SlipOut();
                return;
            }
            Recalled = false;
            SpiderLeftBehind.Leave();
        }

        private void FollowStop(string why)
        {
            if (followStep == FollowStep.None) return;
            Plugin.Dbg("Jumping Spider: [FOLLOWIN] stops (" + why + ").");
            followStep = FollowStep.None;
        }

        // host: through the door. 'going in' = from the outside door to the inside one
        private bool FollowCross(EntranceTeleport from)
        {
            EntranceTeleport to = DoorCrossing.Pair(from);
            if (to == null) { FollowStop("no matching door"); return false; }
            bool goingIn = from.isEntranceToBuilding;
            Vector3 at;
            if (!ExitSpot(to.entrancePoint.position, out at)) { FollowStop("no ground at that door"); return false; }
            SetEnemyOutside(!goingIn);
            agent.enabled = false; transform.position = at; serverPosition = at; agent.enabled = true; agent.Warp(at);
            snaps.Clear(); nextMove = 0f; agent.speed = WalkSpeed;
            SendMove();
            Plugin.Dbg("Jumping Spider: [FOLLOWIN] through " + DoorCrossing.Name(from) + (goingIn ? ", in" : ", out") + ".");
            return true;
        }

        // host, from AttackInterval. True = this interval is dealt with.
        private bool FollowInInterval()
        {
            if (SpiderFollowIn.On == null || !SpiderFollowIn.On.Value || !SpiderPet.Is(this) || Guarding) { FollowStop("switched off or not the crew's spider"); return false; }
            StartOfRound s = StartOfRound.Instance;
            if (!s.shipHasLanded) { FollowStop("the ship is not down"); return false; }
            if (s.shipIsLeaving) { FollowStop("the ship is leaving"); return false; }   // the named one's own ship rule takes over: it runs for the ship or cloaks aboard (JumpingSpiderPet.cs)

            if (DoorBound)
            {
                if (followDoor == null) { FollowStop("no door"); return false; }
                FollowStep step = isOutside ? FollowStep.ToDoor : FollowStep.ToExit;
                if (followStep != step) Plugin.Dbg("Jumping Spider: [FOLLOWIN] after them " + (isOutside ? "in" : "out") + " by " + DoorCrossing.Name(followDoor) + ".");
                followStep = step;
                watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                FollowWalk(followDoor.entrancePoint.position, DoorSpeed);
                if (AtDoor(followDoor) && !FollowCross(followDoor)) doorRetry = Time.time + 20f;
                base.DoAIInterval();
                return true;
            }

            // in there on foot: he keeps with them
            if (isOutside || transform.position.y >= InsideBelow) { FollowStop("outside"); return false; }
            if (mood != Mood.Calm || stowed || fetchStep != FetchStep.None) { FollowStop("busy, mood " + mood); return false; }
            followStep = FollowStep.Inside;
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            PlayerControllerB[] all = s.allPlayerScripts;
            PlayerControllerB mine = withWho >= 0 && withWho < all.Length && Living(all[withWho]) ? all[withWho] : null;
            bool goneOut = mine != null && !mine.isInsideFactory;    // DoorTick is about to send him after them: they stay the one
            PlayerControllerB near = mine != null && !goneOut ? mine : NearestInside(transform.position);
            near = NeedyInside(near);                        // whoever gets hurt most, if they are in there (JumpingSpiderNeedy.cs)
            if (near == null) { FollowHold(); base.DoAIInterval(); return true; }
            if (!goneOut) withWho = System.Array.IndexOf(all, near);
            PlayerControllerB with = RunPick(near);
            float d = Vector3.Distance(transform.position, with.transform.position);
            // running together he keeps going while they do, instead of stopping and starting at his calm distance
            if (d > (RunUrgent ? RunKeep : FollowKeep) || (RunUrgent && runWhoSpeed > 1.5f)) FollowWalk(with.transform.position, d > FollowRun ? FollowRunSpeed : WalkSpeed * 1.3f);
            else FollowHold();
            base.DoAIInterval();
            return true;
        }

        // near the door by the ground plane: Experimentation's door stands on a platform 2.7 m up, and the ground it can reach
        // (the terrain beside it) can be that far below the door point, which a 3D distance never gets within FollowReach of
        private bool AtDoor(EntranceTeleport d)
        {
            Vector3 a = transform.position, b = d.entrancePoint.position;
            return Mathf.Abs(a.y - b.y) < 4f && new Vector2(a.x - b.x, a.z - b.z).magnitude < FollowReach + 0.7f;
        }

        private void FollowWalk(Vector3 to, float speed)
        {
            runBase = speed; runDroveAt = Time.time;
            if (runPace < WalkSpeed) runPace = WalkSpeed;
            agent.speed = RunUrgent ? Mathf.Max(runPace, speed) : speed;
            SetDestinationToPosition(to, false);
        }

        private void FollowHold()
        {
            runBase = runPace = 0f; runDroveAt = Time.time;
            agent.speed = 0f;
            if (agent.hasPath) agent.ResetPath();
        }
    }
}
