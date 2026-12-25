// The named jumper follows the crew into the facility on its own. When it is outside alone and every living crew member is inside, it
// walks to the nearest outdoor door, crosses, trots after the nearest crew member in there, and comes back out once nobody is left
// inside. (Riding in on a head already works: JumpingSpiderRiding.cs.) Host only, like all the AI. Log tag: [FOLLOWIN].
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
                "The named jumping spider follows the crew into the facility on its own: when it is outside and every living crew member is inside, it walks to a door, goes in after them and keeps close, then comes back out once nobody is left inside. (Riding in on a head is separate and always on.)");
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
                UnityEngine.AI.NavMeshHit hit;
                bool ok = UnityEngine.AI.NavMesh.SamplePosition(door, out hit, reach, UnityEngine.AI.NavMesh.AllAreas);
                tried += " " + reach.ToString("0") + " m " + (ok ? hit.position.ToString("F1") : "none") + ";";
                if (ok && !found) { spot = hit.position; found = true; }
            }
            Plugin.Dbg("[HTD-EXIT] door exit " + door.ToString("F1") + ":" + tried + " used " + (found ? spot.ToString("F1") : "nothing: he stays") + ".");
            return found;
        }
    }

    public partial class JumpingSpiderAI
    {
        internal static float FollowReach = 1.8f;      // it crosses once it is this near the door
        internal static float FollowKeep = 4f;         // inside it stays about this far from the crew member it follows
        internal static float FollowRun = 12f;         // further than this behind: it runs
        internal static float FollowGiveUp = 4f;       // nobody left inside for this long: it heads out
        internal static float FollowAgain = 20f;       // rest after coming out, before it can follow in again
        internal static float FollowNear = 15f;        // a crew member goes in while it is this near: it follows, even if others are still out here
        private const float FollowWalkTimeout = 120f;  // gives up if it has not reached the door it walks to after this long

        private enum FollowStep : byte { None, ToDoor, Inside, ToExit }
        private FollowStep followStep;
        private EntranceTeleport followDoor;
        private float followStarted, followEmptySince, followRest;
        private readonly Dictionary<int, Vector3> lastOut = new Dictionary<int, Vector3>();   // per player index: last spot seen outside
        private readonly HashSet<int> wasInside = new HashSet<int>();                         // per player index: inside at the last check

        private float FollowRunSpeed { get { return ChaseSpeed * 0.8f; } }

        // host, each interval: someone just went through a door near it (where they were last seen outside, within FollowNear)?
        private bool SawSomeoneGoIn()
        {
            bool saw = false;
            PlayerControllerB[] all = StartOfRound.Instance.allPlayerScripts;
            for (int i = 0; i < all.Length; i++)
            {
                PlayerControllerB p = all[i];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) { wasInside.Remove(i); lastOut.Remove(i); continue; }
                if (!p.isInsideFactory) { lastOut[i] = p.transform.position; wasInside.Remove(i); continue; }
                if (wasInside.Add(i) && lastOut.ContainsKey(i) && Vector3.Distance(lastOut[i], transform.position) <= FollowNear) saw = true;
            }
            return saw;
        }

        // the named one is in the facility on its own feet
        internal bool FollowingInside { get { return followStep == FollowStep.Inside || followStep == FollowStep.ToExit; } }

        internal string FollowState() { return followStep + ", isOutside " + isOutside + ", at " + transform.position.ToString("F1") + ", mood " + mood; }

        // crew members: inside the facility, and alive and out here somewhere else (outdoors or in the ship)
        private static void CrewSides(out int inside, out int elsewhere, out PlayerControllerB nearestInside, Vector3 from)
        {
            inside = elsewhere = 0; nearestInside = null; float best = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                if (p.isInsideFactory)
                {
                    inside++;
                    float d = (p.transform.position - from).sqrMagnitude;
                    if (d < best) { best = d; nearestInside = p; }
                }
                else elsewhere++;
            }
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

        // host, every frame: the ship goes while the named one is in there on foot, so he is left behind (JumpingSpiderLeftBehind.cs)
        private void LeftInFacility()
        {
            if (!StartOfRound.Instance.shipIsLeaving || !SpiderPet.Is(this) || !InFacilityOnFoot) return;
            FollowStop("the ship is leaving");
            MedicEnd("the ship is leaving", 0f);
            Recalled = false;
            SpiderLeftBehind.Leave();
        }

        private void FollowStop(string why)
        {
            if (followStep == FollowStep.None) return;
            Plugin.Dbg("Jumping Spider: [FOLLOWIN] stops (" + why + ").");
            followStep = FollowStep.None; followDoor = null; followRest = Time.time + FollowAgain;
        }

        // host: through the door. 'going in' = from the outside door to the inside one
        private void FollowCross(EntranceTeleport from)
        {
            EntranceTeleport to = DoorCrossing.Pair(from);
            if (to == null) { FollowStop("no matching door"); return; }
            bool goingIn = from.isEntranceToBuilding;
            Vector3 at;
            if (!ExitSpot(to.entrancePoint.position, out at)) { FollowStop("no ground at that door"); return; }
            SetEnemyOutside(!goingIn);
            agent.enabled = false; transform.position = at; serverPosition = at; agent.enabled = true; agent.Warp(at);
            snaps.Clear(); nextMove = 0f; agent.speed = WalkSpeed;
            SendMove();
            Plugin.Dbg("Jumping Spider: [FOLLOWIN] through " + DoorCrossing.Name(from) + (goingIn ? ", in" : ", out") + ".");
        }

        // host, from AttackInterval, after fetching. True = this interval is dealt with.
        private bool FollowInInterval()
        {
            if (SpiderFollowIn.On == null || !SpiderFollowIn.On.Value || !SpiderPet.Is(this) || Guarding) { if (followStep != FollowStep.None) FollowStop("switched off or not the crew's spider"); return false; }
            StartOfRound s = StartOfRound.Instance;
            int inside, elsewhere; PlayerControllerB near;
            CrewSides(out inside, out elsewhere, out near, transform.position);
            near = NeedyInside(near);                        // whoever gets hurt most, if they are in there (JumpingSpiderNeedy.cs)
            bool sawIn = SawSomeoneGoIn();

            // in there on foot already (he got off a rider, or is done with first aid): he keeps with the crew, and leaves once nobody is in there
            if (followStep == FollowStep.None && !isOutside && transform.position.y < InsideBelow && mood == Mood.Calm && !stowed && Time.time >= followRest && fetchStep == FetchStep.None && s.shipHasLanded && !s.shipIsLeaving)
            {
                followStep = FollowStep.Inside; followEmptySince = -1f;
                Plugin.Dbg("Jumping Spider: [FOLLOWIN] already in the facility on foot (" + inside + " of the crew in there): goes on from here.");
            }

            if (followStep == FollowStep.None)
            {
                if (mood != Mood.Calm || stowed || Time.time < followRest || fetchStep != FetchStep.None) return false;
                if (!s.shipHasLanded || s.shipIsLeaving || !isOutside) return false;
                if (inside == 0 || (elsewhere > 0 && !sawIn)) return false;            // everyone is in there, or someone just went in near it
                followDoor = SpiderHabits.PreferDoor(DoorCrossing.Nearest(true, transform.position));
                if (followDoor == null) return false;
                followStep = FollowStep.ToDoor; followStarted = Time.time; watching = null;
                Plugin.Dbg("Jumping Spider: [FOLLOWIN] " + (elsewhere > 0 ? "someone went in near it" : "the crew is inside") + " (" + inside + " in there), it goes after them via " + DoorCrossing.Name(followDoor) + ".");
            }

            if (mood != Mood.Calm) { FollowStop("mood " + mood); return false; }
            if (s.shipIsLeaving) { FollowStop("the ship is leaving"); return false; }   // the named one's own ship rule takes over: it runs for the ship or cloaks aboard (JumpingSpiderPet.cs)
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;

            if (followStep == FollowStep.ToDoor)
            {
                if (inside == 0) { FollowStop("nobody is inside any more"); return false; }
                if (Time.time - followStarted > FollowWalkTimeout) { FollowStop("never reached the door"); return false; }
                FollowWalk(followDoor.entrancePoint.position, FollowRunSpeed);
                if (AtDoor(followDoor)) { FollowCross(followDoor); followStep = FollowStep.Inside; followEmptySince = -1f; followDoor = null; }
            }
            else if (followStep == FollowStep.Inside)
            {
                if (inside == 0)
                {
                    if (followEmptySince < 0f) followEmptySince = Time.time;
                    if (Time.time - followEmptySince >= FollowGiveUp)
                    {
                        followDoor = DoorCrossing.Nearest(false, transform.position);
                        if (followDoor == null) { FollowStop("no door to leave by"); return false; }
                        followStep = FollowStep.ToExit; followStarted = Time.time;
                        Plugin.Dbg("Jumping Spider: [FOLLOWIN] nobody is left inside, it heads out.");
                    }
                    else { FollowHold(); base.DoAIInterval(); return true; }
                }
                else
                {
                    followEmptySince = -1f;
                    float d = Vector3.Distance(transform.position, near.transform.position);
                    if (d > FollowKeep) FollowWalk(near.transform.position, d > FollowRun ? FollowRunSpeed : WalkSpeed * 1.3f);
                    else FollowHold();
                }
            }
            if (followStep == FollowStep.ToExit)
            {
                if (inside > 0) { followStep = FollowStep.Inside; followEmptySince = -1f; followDoor = null; Plugin.Dbg("Jumping Spider: [FOLLOWIN] someone is inside again, it stays."); base.DoAIInterval(); return true; }
                if (Time.time - followStarted > FollowWalkTimeout) { FollowStop("never reached the exit"); return false; }
                FollowWalk(followDoor.entrancePoint.position, FollowRunSpeed);
                if (AtDoor(followDoor)) { FollowCross(followDoor); FollowStop("out again"); SetMood(Mood.Calm); }
            }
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
            if (agent.speed != speed) agent.speed = speed;
            SetDestinationToPosition(to, false);
        }

        private void FollowHold()
        {
            agent.speed = 0f;
            if (agent.hasPath) agent.ResetPath();
        }
    }
}
