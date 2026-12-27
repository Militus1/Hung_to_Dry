// The named jumper guarding the body of the crew member it was riding, when they die inside the facility. It hops off and stays by the
// body until someone takes it out. With nobody else in the facility it drags the body slowly toward the main entrance; when someone
// comes in (or it gets the body there) it lets go and hides, on the ceiling or in a corner, and leaps on to whoever picks the body up,
// riding out with them. It hisses now and then so it can be found. He stays in with the body when the crew leaves;
// the ship's horn calls him out, and at takeoff he slips out and catches the ship.
// If the rider is brought back to life (a revive mod), it leaps back on to them.
// The host decides. The mood message carries whose body it is, whether it is dragging or hiding, and the hiss count, so every game
// drags its own copy of the body from its own drawn spider.
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.DragSpeed 1.5'
        internal static float DragSpeed = 1.2f, ChaseSpeed = 6f, CornerSpeed = 3f;
        internal static float EntranceClose = 4f;                    // the body this near the main entrance: far enough
        internal static float GuardPounceReach = 9f;                 // it leaps at whoever has the body from this near
        internal static float HissEveryMin = 10f, HissEveryMax = 22f;
        internal static float DragPull = 12f, DragFastest = 5f;      // how hard the body follows the fangs (each game)
        private const float InsideBelow = -100f;                     // facility interiors are far below this height
        private const byte GuardDragging = 1, GuardHiding = 2;
        // THE SWITCH for "a guarding (or hauling) Bob slips out and catches the ship at takeoff". Not yet decided by Militus.
        // false = takeoff as before: the lever warns, and he is left behind. (The CHANGELOG, SETTINGS and
        // PetFollowsIntoFacility texts describe the true case.) The host's build decides.
        internal const bool GuardCatchesShip = true;
        private const int BodyPart = 5;                              // the body part it watches, measures from and drags by

        private PlayerControllerB rodeInside;                        // host: the rider it is on inside the facility
        private PlayerControllerB guardFor;                          // every game: whose body it guards (null = it is not guarding)
        private byte guardFlags, guardHiss, hissHeard;               // every game
        private float guardAt, companyAt, nextGuardHiss, stillSince, guardBackAt;
        private Vector3 guardGoal, gaveUpAt; private bool hasGoal, triedHiding, gaveUp;
        private float guardPace, doorSpeedBefore;
        private Transform grip; private DeadBodyInfo dragged;        // every game: what is in its fangs
        private bool grabbedBackBefore; private float pullBefore, fastestBefore;

        internal bool Guarding { get { return guardFor != null; } }
        private bool GuardIsDragging { get { return (guardFlags & GuardDragging) != 0; } }
        private bool GuardIsHiding { get { return (guardFlags & GuardHiding) != 0; } }

        // the named one would be left in the facility (riding there, or on foot without a body): the ship lever asks first
        internal static bool PetStillInside()
        {
            foreach (JumpingSpiderAI a in All.Values)
            {
                if (a == null || a.isEnemyDead || !SpiderPet.Is(a)) continue;
                bool leftGuarding = a.Guarding && !GuardCatchesShip;
                if (leftGuarding || a.LeftIfShipGoes) return true;
                if (a.mood == Mood.Latch && a.victim != null && a.victim.isInsideFactory) return true;
            }
            return false;
        }

        private static Vector3 MainEntrance(bool outside, Vector3 orElse)
        {
            foreach (EntranceTeleport e in DoorCrossing.Doors())
                if (e != null && e.entranceId == 0 && e.isEntranceToBuilding == outside && e.entrancePoint != null) return e.entrancePoint.position;
            return orElse;
        }

        internal static Vector3 OutsideMainEntrance()
        {
            Vector3 at = MainEntrance(true, StartOfRound.Instance.middleOfShipNode.position);
            NavMeshHit h; return NavMesh.SamplePosition(at, out h, 8f, NavMesh.AllAreas) ? h.position : at;
        }

        // host, from LatchUpdate: the player it was riding in the facility has died
        private void StartGuard(PlayerControllerB p)
        {
            Vector3 from = transform.position, to = ByTheBody(riderLast);
            rodeInside = null; guardFor = p; guardFlags = 0; guardBackAt = 0f; guardAt = companyAt = Time.time; gaveUp = triedHiding = hasGoal = false;
            nextGuardHiss = Time.time + Random.Range(HissEveryMin, HissEveryMax);
            doorSpeedBefore = openDoorSpeedMultiplier; openDoorSpeedMultiplier = 0.6f;
            SetEnemyOutside(false);
            watching = null; ignored = null;
            leapFrom = from; leapTo = to; leapDur = 0.5f; leapArc = 0.6f; hopping = true;
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: " + p.playerUsername + " died in the facility, it hops off to guard the body.");
        }

        // where it hops down to: the floor where they stood. Not a ray straight down (BelowRider, for a rider high in the air): inside, one
        // went past the floor underfoot and put it 16 m below the body. That is kept for a death with no floor near.
        private Vector3 ByTheBody(Vector3 at)
        {
            NavMeshHit h; return NavMesh.SamplePosition(at, out h, 2f, NavMesh.AllAreas) ? h.position : BelowRider(at);
        }

        // host: stop guarding. 'leave': it slips out of the facility unseen, to just outside the main entrance
        private void EndGuard(string why, bool leave)
        {
            if (guardFor == null || !Net.IsHost) return;       // (a kill is run in every game)
            guardFor = null; guardFlags = 0; hasGoal = false; onWall = false; hopping = false;
            openDoorSpeedMultiplier = doorSpeedBefore;
            if (leave) SlipOut();
            else { SetEnemyOutside(true); SendMood(); }
            Plugin.Dbg("Jumping Spider: stops guarding (" + why + ").");
        }

        // host: out of the facility unseen, to just outside the main entrance
        private void SlipOut()
        {
            SetEnemyOutside(true);
            Vector3 to = Ground(MainEntrance(true, riderOutside), 8f);
            agent.enabled = false; transform.position = to; serverPosition = to; agent.enabled = true; agent.Warp(to);
            snaps.Clear(); nextMove = 0f; agent.speed = WalkSpeed;
            SetMood(Mood.Calm); SendMove();
        }

        internal static PlayerControllerB Holder(DeadBodyInfo body)
        {
            GrabbableObject g = body.grabBodyObject;
            return g != null && g.isHeld && g.playerHeldBy != null && !g.playerHeldBy.isPlayerDead ? g.playerHeldBy : null;
        }

        private static bool CompanyInside()
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory) return true;
            return false;
        }

        // Host, every frame, from AttackUpdate. True = guarding has dealt with this frame.
        private bool GuardUpdate()
        {
            if (guardFor == null) return false;
            if (!SpiderPet.Is(this)) { EndGuard("no longer the crew's spider", true); return false; }
            if (InFlight || mood == Mood.Landed) return false;        // a leap finishes
            if (guardFor.isPlayerControlled && !guardFor.isPlayerDead) { GuardRevived(); return true; }
            guardBackAt = 0f;
            DeadBodyInfo body = guardFor.deadBody;
            if (!guardFor.isPlayerDead || body == null || body.deactivated)
            {
                if (Time.time - guardAt < 3f) return true;            // the body is not there yet
                EndGuard("there is no body to guard", true); return true;
            }
            Vector3 at = body.bodyParts[BodyPart].position;
            PlayerControllerB holder = Holder(body);
            if (at.y > InsideBelow || (holder != null && !holder.isInsideFactory)) { EndGuard("the body is out of the facility", true); return true; }
            if (Time.time >= nextGuardHiss && mood != Mood.Climb)
            {
                nextGuardHiss = Time.time + Random.Range(HissEveryMin, HissEveryMax);
                guardHiss++; SendMood();
            }
            if (mood == Mood.Calm) SetMood(Mood.Guard);
            if (holder != null)
            {
                if (SpiderGrudge.Against(holder)) GuardHide(at); else GuardPounce(holder, "has the body");     // not on to someone it holds a grudge against
                return true;
            }
            if (HoistedStay(body) || HoistLook()) return true;    // a body down a pit is hauled up first (JumpingSpiderPitHoist.cs)
            if (CompanyInside()) companyAt = Time.time;
            if (gaveUp && Vector3.Distance(at, gaveUpAt) > 2f) gaveUp = false;
            bool there = Vector3.Distance(at, MainEntrance(false, Vector3.one * 1e5f)) < EntranceClose;
            if (Time.time - companyAt < 2f || there || gaveUp) GuardHide(at);
            else GuardDrag(at);
            return true;
        }

        private void SetGuardFlags(byte f) { if (guardFlags != f) { guardFlags = f; SendMood(); } }

        private void GoTo(Vector3 where, float pace) { if (!hasGoal) stillSince = Time.time; guardGoal = where; guardPace = pace; hasGoal = true; }

        // not getting anywhere for a few seconds
        private bool Stalled()
        {
            if (!hasGoal || agent.velocity.sqrMagnitude > 0.02f) stillSince = Time.time;
            return Time.time - stillSince > 4f;
        }

        // alone with it: walk to the body, take hold, and back away toward the entrance
        private void GuardDrag(Vector3 at)
        {
            if (mood == Mood.Perch) { ComeDown("nobody else is in here"); return; }
            triedHiding = false;
            float d = Vector3.Distance(transform.position, at);
            bool dragging = d < (GuardIsDragging ? 3.5f : 2.2f);      // once holding, it lets go only a bit further off
            SetGuardFlags(dragging ? GuardDragging : (byte)0);
            if (dragging) GoTo(MainEntrance(false, transform.position), DragSpeed);
            else GoTo(at, CornerSpeed);
            if (Stalled()) { gaveUp = true; gaveUpAt = at; Plugin.Dbg("Jumping Spider: cannot get the body any further."); }
        }

        // company, or the body is at the entrance: up on the ceiling, or into a corner, and wait
        private void GuardHide(Vector3 at)
        {
            if (mood == Mood.Perch) { hasGoal = false; return; }
            if (!triedHiding)
            {
                triedHiding = true; hasGoal = false; SetGuardFlags(0);
                if (TryWall(true, true)) return;
                GoTo(Corner(at, out Vector3 spot) ? spot : transform.position, CornerSpeed);
            }
            if (hasGoal && (Vector3.Distance(transform.position, guardGoal) < 0.6f || Stalled())) hasGoal = false;
            SetGuardFlags(hasGoal ? (byte)0 : GuardHiding);
        }

        // a walkable spot near the body with walls on at least two sides of it
        private bool Corner(Vector3 near, out Vector3 spot)
        {
            spot = transform.position;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            float best = 0f;
            NavMeshPath path = new NavMeshPath();
            foreach (float r in new[] { 2.5f, 4f, 6f })
                for (int k = 0; k < 16; k++)
                {
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(near + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * r, out h, 1.5f, NavMesh.AllAreas) || Mathf.Abs(h.position.y - near.y) > 2f) continue;
                    int walls = WallsAround(h.position, mask);
                    float score = walls - 0.1f * r;
                    if (walls < 3 || score <= best || !NavMesh.CalculatePath(transform.position, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    best = score; spot = h.position;
                }
            return best > 0f;
        }

        // how many of the eight directions from this floor spot have something close
        private static int WallsAround(Vector3 floor, int mask)
        {
            int walls = 0;
            for (int w = 0; w < 8; w++)
                if (Physics.Raycast(floor + Vector3.up * 0.5f, Quaternion.Euler(0f, w * 45f, 0f) * Vector3.forward, 1.4f, mask, QueryTriggerInteraction.Ignore)) walls++;
            return walls;
        }

        // its rider is alive again: back on to their head, or out of the facility if they are not in it
        private void GuardRevived()
        {
            SetGuardFlags(0);
            if (guardBackAt <= 0f) { guardBackAt = Time.time + SpiderFavourite.ReviveSettle; hasGoal = false; }
            if (Time.time < guardBackAt) return;
            if (guardFor.transform.position.y > InsideBelow || SpiderGrudge.Against(guardFor)) EndGuard(guardFor.playerUsername + " is alive again", true);
            else GuardPounce(guardFor, "is alive again");
        }

        // somebody has the body (or its rider is back): on to their head
        private void GuardPounce(PlayerControllerB p, string why)
        {
            SetGuardFlags(0); triedHiding = false;
            Vector3 eye = transform.position + (mood == Mood.Perch ? clingN * 0.6f : Vector3.up * 0.8f);
            if (Vector3.Distance(transform.position, p.transform.position) > GuardPounceReach
                || Physics.Linecast(eye, HeadOf(p), StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (mood == Mood.Perch) ComeDown("after the body");
                else GoTo(p.transform.position, ChaseSpeed);
                return;
            }
            victim = p; hasGoal = false; onWall = false; hopping = false; dislodged = false;
            riderOutside = MainEntrance(true, riderOutside); riderLast = p.transform.position; riderVel = Vector3.zero; airAt = -99f;
            invited = false; stareAt = null; beamed = false; beamingAt = -99f;
            Vector3 seat; Quaternion r; Seat(p, out seat, out r);
            leapFrom = transform.position; leapTo = seat;
            leapDur = Mathf.Clamp(Vector3.Distance(leapFrom, leapTo) / LeapSpeed, 0.45f, 0.8f); leapArc = 0.3f;
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Mount);
            Plugin.Dbg("Jumping Spider: " + p.playerUsername + " " + why + ", it leaps on to them.");
        }

        // host, from Mounted: true = on their head (the guard is over); false = they slipped away, it drops back down and guards on
        private bool GuardMounted()
        {
            if (victim != null && victim.isPlayerControlled && !victim.isPlayerDead && !dislodged) { EndGuard("riding out with " + victim.playerUsername, false); return true; }
            leapFrom = transform.position; leapTo = Ground(transform.position, 8f); leapDur = 0.45f; leapArc = 0.3f; hopping = true; dislodged = false;
            SetMood(Mood.Hop);
            return false;
        }

        // Host, from the AI interval. True = guarding has dealt with this interval.
        private bool GuardInterval()
        {
            if (guardFor == null) return false;
            watching = null; movingTowardsTargetPlayer = false;
            if (hasGoal) { agent.speed = guardPace; SetDestinationToPosition(guardGoal, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // host, from Update: which way it faces while guarding (dragging, it walks backwards)
        private Vector3 GuardFacing()
        {
            if (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f) return GuardIsDragging ? -agent.velocity : agent.velocity;
            if (guardFor == null || guardFor.deadBody == null || GuardIsHiding) return Vector3.zero;
            return guardFor.deadBody.bodyParts[BodyPart].position - transform.position;
        }

        // every game, from LateUpdate: the hiss, and the body held in its fangs
        private void GuardDraw()
        {
            if (guardHiss != hissHeard) { hissHeard = guardHiss; if (!isEnemyDead) SpiderHiss.Play(creatureVoice); }
            DeadBodyInfo body = guardFor != null && !isEnemyDead && mood == Mood.Guard && GuardIsDragging ? guardFor.deadBody : null;
            if (body != null && (body.deactivated || Holder(body) != null)) body = null;
            if (body != dragged) LetBodyGo();
            if (body == null) return;
            if (grip == null) MakeGrip();
            if (dragged == null) TakeHold(body);
            body.attachedTo = grip; body.attachedLimb = body.bodyParts[BodyPart]; body.matchPositionExactly = false; body.lerpBeforeMatchingPosition = false;
            body.canBeGrabbedBackByPlayers = true; body.speedMultiplier = DragPull; body.maxVelocity = DragFastest;
        }

        private void MakeGrip()
        {
            grip = new GameObject("BodyGrip").transform;
            grip.SetParent(transform, false);
            grip.localPosition = new Vector3(0f, 0.3f, 0.8f);
        }

        // remember how the body was, for LetBodyGo
        private void TakeHold(DeadBodyInfo body)
        {
            dragged = body;
            body.SetBodyPartsKinematic(false);
            grabbedBackBefore = body.canBeGrabbedBackByPlayers; pullBefore = body.speedMultiplier; fastestBefore = body.maxVelocity;
        }

        private void LetBodyGo()
        {
            if (dragged == null) return;
            // only what is still ours: a player picking it up has already taken it over
            if (dragged.attachedTo == grip) { dragged.attachedTo = null; dragged.attachedLimb = null; }
            dragged.canBeGrabbedBackByPlayers = grabbedBackBefore; dragged.speedMultiplier = pullBefore; dragged.maxVelocity = fastestBefore;
            dragged = null;
        }
    }

    // the ship lever while the named one is still in the facility: the first pull only warns; pulling again soon after leaves anyway
    [HarmonyPatch(typeof(StartMatchLever), nameof(StartMatchLever.LeverAnimation))]
    internal static class BobStillInsidePatch
    {
        internal static float AskAgainAfter = 30f;
        private static float warnedAt = -999f;
        // a press runs LeverAnimation at once and PullLever when the pull animation ends (1.67 s): the warned press must lose both
        internal static bool Held;

        private static bool Prefix(StartMatchLever __instance)
        {
            Held = false;
            PlayerControllerB me = GameNetworkManager.Instance.localPlayerController;
            StartOfRound s = __instance.playersManager;
            if (me == null || me.isPlayerDead || s == null || !s.shipHasLanded || s.shipIsLeaving) return true;
            if (Time.time - warnedAt < AskAgainAfter || !JumpingSpiderAI.PetStillInside()) return true;
            warnedAt = Time.time;
            Held = true;
            HUDManager.Instance.DisplayTip("Still in the facility", SpiderPet.Name + " is inside. Pull the lever again to leave without " + SpiderPet.Name + ".", true);   // (a long title wraps over the text)
            Plugin.Dbg("Jumping Spider: the lever was pulled with " + SpiderPet.Name + " still inside; warned.");
            return false;
        }
    }

    [HarmonyPatch(typeof(StartMatchLever), nameof(StartMatchLever.PullLever))]
    internal static class BobStillInsidePullPatch
    {
        private static bool Prefix()
        {
            if (!BobStillInsidePatch.Held) return true;
            BobStillInsidePatch.Held = false;
            return false;
        }
    }
}
