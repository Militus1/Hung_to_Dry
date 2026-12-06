// The jumping spider riding on a player. Sometimes, after greeting someone, it crouches, hops up on to their head and sits there for a
// while, turning and tipping with their head and doing no harm. Then it jumps off: at a manticoil if there is one to catch, otherwise to
// a spot by an outdoor AI node. A hit, the ship, the facility or a stun make it get off at once. The host decides; every game places it on
// its own drawn copy of the player.
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit: chance and times on the host, the fit ('LatchUp', 'LatchBack') on each game
        internal static float LatchChance = 0.4f;                    // after a greeting
        internal static float LatchSeconds = 12f, LatchRest = 180f;  // the longest ride (it stays half to all of it); rest before the next
        internal static float LatchUp = -0.08f, LatchBack = 0.38f;   // where its feet-level origin sits from the head: up and back, metres
        private const float ReadySeconds = 0.6f;

        private float latchReadyAt, latchLen; private bool dislodged;
        private float airAt = -99f, hunker;    // when the player it rides was last in the air (host); how far it leans and presses down (each game)
        private Vector3 riderLast, riderVel;   // host: the rider's speed, from where they are each frame
        private float blastSafeUntil;          // host: it leapt clear of a jetpack about to blow: the blast misses it till then
        internal static float BailFall = 30f, BailRamSpeed = 12f, BailRamReach = 6f, BailDistance = 8f;   // see JetDanger
        private Vector3 riderOutside;          // host: where the player it is on (or hopping to) last was outdoors

        private static bool Outdoors(PlayerControllerB p) { return p != null && !p.isInsideFactory && !p.isInHangarShipRoom; }

        private static Vector3 HeadOf(PlayerControllerB p)
        {
            if (p == GameNetworkManager.Instance.localPlayerController && p.gameplayCamera != null) return p.gameplayCamera.transform.position;
            return p.playerGlobalHead != null ? p.playerGlobalHead.position : p.transform.position + Vector3.up * 1.6f;
        }

        // On the player's head, looking where they look, up or down (limited, so it never flips over). (The camera's forward carries the
        // player's yaw and pitch also on another player's game; the body's does not.)
        // 'hunker' (0-1): flying on a jetpack. It leans with the player's whole body (which tips over as they bank) instead of staying
        // level, and presses down flat on the helmet.
        internal static float HunkerDown = 0.06f, HunkerGrip = 0.18f;   // metres lower; how much closer the feet grip (share)
        internal static void Seat(PlayerControllerB p, out Vector3 at, out Quaternion rot, float hunker = 0f)
        {
            Vector3 up = hunker > 0f ? Vector3.Slerp(Vector3.up, p.transform.up, hunker).normalized : Vector3.up;
            Vector3 fwd = p.gameplayCamera != null ? p.gameplayCamera.transform.forward : p.transform.forward;
            Vector3 flat = Vector3.ProjectOnPlane(fwd, up);
            flat = flat.sqrMagnitude < 0.01f ? Vector3.ProjectOnPlane(p.transform.forward, up).normalized : flat.normalized;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(Vector3.Dot(fwd, up), -1f, 1f)) * Mathf.Rad2Deg, -45f, 45f);
            rot = Quaternion.AngleAxis(pitch, Vector3.Cross(up, flat).normalized) * Quaternion.LookRotation(flat, up);
            at = HeadOf(p) + rot * Vector3.up * (LatchUp - HunkerDown * hunker) - flat * LatchBack;
        }

        // In the air with the player (a jetpack, or a long drop): every game can tell a jetpack is on; the host also checks the ground.
        private static bool JetOn(PlayerControllerB p) { return p != null && (p.jetpackControls || p.disablingJetpackControls); }
        private static bool Airborne(PlayerControllerB p)
        {
            if (JetOn(p)) return true;
            return !Physics.Raycast(p.transform.position + Vector3.up * 0.3f, Vector3.down, 2.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        private bool Ridden(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in All.Values) if (a != null && a != this && !a.isEnemyDead && a.victim == p && (a.mood == Mood.Ready || a.mood == Mood.Mount || a.mood == Mood.Latch)) return true;
            return false;
        }

        // host, as a greeting ends: perhaps hop on
        private bool MaybeLatch(PlayerControllerB p)
        {
            if (!Plugin.JumpingSpiderLatch.Value || Time.time < latchReadyAt || !Fair(p) || Ridden(p) || held.Count > 0 || UnityEngine.Random.value >= LatchChance) return false;
            return BeginLatch(p);
        }

        private bool BeginLatch(PlayerControllerB p)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || Ridden(p) || p.inVehicleAnimation) return false;   // not on someone sitting in a cruiser
            if (Vector3.Distance(p.transform.position, transform.position) > LeapReach + 1f || !Clear(p)) return false;
            victim = p; watching = p; looking = null; hopping = false; dislodged = false; riderOutside = p.transform.position;
            riderLast = p.transform.position; riderVel = Vector3.zero; airAt = -99f;
            agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; moveTowardsDestination = false;
            SetMood(Mood.Ready);
            return true;
        }

        private void ReadyUpdate()
        {
            if (!Fair(victim) || stunNormalizedTimer > 0f || Vector3.Distance(victim.transform.position, transform.position) > LeapReach + 2f) { watching = null; SetMood(Mood.Calm); return; }
            Vector3 to = victim.transform.position - transform.position; to.y = 0f;
            // wait at least ReadySeconds; then leap once it faces the player (within 12 degrees), or at 2 s whichever way it faces
            if (Time.time - moodAt < ReadySeconds || (Time.time - moodAt < 2f && Vector3.Angle(transform.forward, to) > 12f)) return;
            Vector3 seat; Quaternion r; Seat(victim, out seat, out r);
            leapFrom = transform.position; leapTo = seat;
            float len = Vector3.Distance(leapFrom, leapTo);
            leapDur = Mathf.Clamp(len / LeapSpeed, 0.45f, 0.8f); leapArc = 0.7f + 0.09f * len;
            agent.enabled = false; latchReadyAt = Time.time + LatchRest;
            SetMood(Mood.Mount);
            Plugin.Dbg("Jumping Spider: hops on to " + victim.playerUsername + " (" + len.ToString("0.0") + " m).");
        }

        // the end of the hop up
        private void Mounted()
        {
            if (Fair(victim) && !dislodged)
            {
                latchLen = LatchSeconds * UnityEngine.Random.Range(0.5f, 1f);
                watching = null;
                SetMood(Mood.Latch);
                Plugin.Dbg("Jumping Spider: is riding on " + victim.playerUsername + " for " + latchLen.ToString("0") + " s.");
            }
            else GetOff("the player slipped away");
        }

        private void LatchUpdate()
        {
            PlayerControllerB p = victim;
            if (Outdoors(p)) riderOutside = p.transform.position;
            if (p != null && p.isPlayerControlled && !p.isPlayerDead && Time.deltaTime > 0f) { riderVel = Vector3.Lerp(riderVel, (p.transform.position - riderLast) / Time.deltaTime, 0.3f); riderLast = p.transform.position; }
            bool air = p != null && p.isPlayerControlled && !p.isPlayerDead && Outdoors(p) && Airborne(p);
            if (air) airAt = Time.time;
            // braced on a flying jetpack: if the player dies up there the game blows the jetpack up that same moment, before it can jump
            // (on the host's own player). So while flying it shrugs off a blast, and leaps clear just after (below).
            if (air && JetOn(p)) blastSafeUntil = Mathf.Max(blastSafeUntil, Time.time + 0.5f);
            // Flying: it holds on tight and waits till they land, unless the jetpack looks about to blow (or they died up there)
            if (p != null && p.isPlayerDead && Time.time - airAt < 0.6f) { Bail("the player died in the air"); return; }
            if (air) { string danger = JetDanger(p); if (danger != null) Bail(danger); return; }
            if (Time.time - airAt < 0.7f && p != null && p.isPlayerControlled && !p.isPlayerDead) return;   // just landed: a moment to steady itself
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) GetOff("the player is gone");
            else if (p.inVehicleAnimation) RiderInCar(p);                     // sat down in a cruiser: up on its roof (JumpingSpiderCruiser.cs)
            else if (Cocoon.IsCocooned(p)) GetOff("the player is wrapped");
            else if (p.isInHangarShipRoom && !p.isInsideFactory && Stowaway.TryRideIn(this, p)) return;
            else if (p.isInsideFactory || p.isInHangarShipRoom) GetOff("the player went inside");
            else if (stunNormalizedTimer > 0f) GetOff("it was stunned");
            else if (dislodged) GetOff("it was hit");
            else if (Time.time - moodAt >= latchLen) JumpOff();
        }

        // off at once: a short drop behind the player
        private void GetOff(string why)
        {
            Vector3 from = transform.position, pp = victim != null ? victim.transform.position : from;
            // gone into the facility or the ship (which moves them at once): get off where they were, not where they are now
            if (victim != null && !Outdoors(victim)) { pp = riderOutside; from = riderOutside + Vector3.up * 1.7f; transform.position = from; }
            Vector3 back = victim != null ? -victim.transform.forward : -transform.forward; back.y = 0f;
            Vector3 to = BelowRider(pp + back.normalized * 1.8f);
            StartExit(from, to, 0.5f, 0.6f);
            if (dislodged) { fleeUntil = Time.time + 5f; fleeFrom = pp; }
            Plugin.Dbg("Jumping Spider: gets off (" + why + ").");
        }

        // Time to go. In order: spring at a manticoil within 16 m if it is hungry (catching it), maybe leap into a tree (ClimbChance),
        // else land on a random AI node 5-13 m away and at least 3 m from the player, with a clear arc; failing all that, 6 m off
        // in a random direction. Whoever it rode is ignored afterwards (up to 40 s, see Attack).
        private void JumpOff()
        {
            Vector3 from = transform.position, pp = victim.transform.position;
            EnemyAI bird = null; float bd = 16f;
            foreach (EnemyAI d in RoundManager.Instance.SpawnedEnemies)
            {
                if (!Plugin.JumpingSpiderPrey.Value || !Hungry || !Catchable(d)) continue;
                float far = Vector3.Distance(PreyAt(d), from);
                if (far < bd && far > 3f && ArcClear(from, Ground(PreyAt(d), 6f), 1.8f)) { bd = far; bird = d; }
            }
            if (bird != null)
            {
                ignored = victim; ignoreSince = Time.time;
                prey = bird; preyLast = PreyAt(bird); preyVel = Vector3.zero; caught = false; pouncing = true;
                leapFrom = from; leapTo = Ground(PreyAt(bird), 6f);
                leapDur = Mathf.Clamp(bd / 10f, 0.5f, 1.1f); leapArc = 1.8f + 0.12f * bd;
                SetMood(Mood.Pounce);
                Plugin.Dbg("Jumping Spider: springs off at a " + PreyName(bird) + " (" + bd.ToString("0.0") + " m).");
                return;
            }
            ignored = victim; ignoreSince = Time.time;
            if (UnityEngine.Random.value < ClimbChance && TryClimb()) { Plugin.Dbg("Jumping Spider: jumps off the player into a tree."); return; }
            Vector3 to = Vector3.zero; bool found = false; float best = -1f;
            if (allAINodes != null)
                for (int tries = 0; tries < 60; tries++)
                {
                    GameObject n = allAINodes[UnityEngine.Random.Range(0, allAINodes.Length)];
                    if (n == null) continue;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(n.transform.position, out h, 3f, NavMesh.AllAreas)) continue;
                    float d = Vector3.Distance(from, h.position);
                    if (d < 5f || d > 13f || Vector3.Distance(pp, h.position) < 3f || !ArcClear(from, h.position, 1.8f + 0.18f * d)) continue;
                    float score = UnityEngine.Random.value;
                    if (score > best) { best = score; to = h.position; found = true; }
                }
            if (!found) to = BelowRider(pp + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 6f);
            float len = Vector3.Distance(from, to);
            StartExit(from, to, Mathf.Clamp(len / LeapSpeed, 0.6f, 1.1f), 1.8f + 0.18f * len);     // pushes off high and comes down on the spot
            Plugin.Dbg("Jumping Spider: jumps off to " + (found ? "an AI node" : "the ground") + " " + len.ToString("0.0") + " m away.");
        }

        // Host, while flying with a jetpack on: is the player about to crash (and the jetpack to blow up with them)? The game kills a jetpack
        // flyer who rams something along the way the jetpack pushes, or who hits the ground falling fast; dying with it on sets it off.
        private string JetDanger(PlayerControllerB p)
        {
            if (!JetOn(p)) return null;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            Vector3 at = p.transform.position + p.transform.up * 1f;
            if (riderVel.y < -BailFall && Physics.Raycast(p.transform.position + Vector3.up * 0.3f, Vector3.down, -riderVel.y * 0.7f, mask, QueryTriggerInteraction.Ignore)) return "falling too fast";
            if (riderVel.magnitude > BailRamSpeed && Vector3.Dot(riderVel, p.transform.up) > 0f && Physics.Raycast(at, p.transform.up, BailRamReach, mask, QueryTriggerInteraction.Ignore)) return "about to crash";
            return null;
        }

        // leap well clear: back the way they came, down to the ground
        private void Bail(string why)
        {
            Vector3 from = transform.position, pp = riderLast;     // (where they were alive: a dead player's body is moved elsewhere)
            Vector3 away = -riderVel; away.y = 0f;
            if (away.sqrMagnitude < 1f) { away = victim != null ? -victim.transform.forward : -transform.forward; away.y = 0f; }
            Vector3 to = BelowRider(pp + away.normalized * BailDistance);
            blastSafeUntil = Time.time + 1.5f;
            fleeUntil = Time.time + 6f; fleeFrom = pp;
            StartExit(from, to, 0.6f, 1f);
            Plugin.Dbg("Jumping Spider: leaps to safety off a jetpack (" + why + "), " + Vector3.Distance(from, to).ToString("0.0") + " m.");
        }

        // Ground below a spot by the player, who may be high up (a jetpack): straight down to what is there, then the nearest walkable
        // ground to that. (Looking for the navigation mesh only near the player found nothing high up, and it landed on thin air.)
        private Vector3 BelowRider(Vector3 at)
        {
            RaycastHit h;
            if (Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out h, 400f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) at = h.point;
            return Ground(at, 8f);
        }

        private void StartExit(Vector3 from, Vector3 to, float dur, float arc)
        {
            if (MaybeChute(from, to)) return;  // a long way down (off a flying player): it floats down on a web parachute
            float drop = from.y - to.y;        // (a few metres: as long as a fall takes, and no big push up first)
            if (drop > 3f) { dur = Mathf.Max(dur, Mathf.Min(3f, Mathf.Sqrt(2f * drop / 9.81f))); arc = Mathf.Min(arc, 1f); }
            ignored = victim; ignoreSince = Time.time; watching = null;
            leapFrom = from; leapTo = to; leapDur = dur; leapArc = arc; hopping = true;
            SetMood(Mood.Hop);
        }

        // every game, from LateUpdate: keep it on the head, the feet gripping the player
        private void LatchDraw()
        {
            ChuteDraw();
            if (mood != Mood.Latch || isEnemyDead || victim == null || victim.isPlayerDead || !Outdoors(victim)) { if (legs != null) legs.LatchGrip = false; return; }
            hunker = Mathf.MoveTowards(hunker, JetOn(victim) ? 1f : 0f, Time.deltaTime * 2.5f);
            Vector3 at; Quaternion rot; Seat(victim, out at, out rot, hunker);
            transform.SetPositionAndRotation(at, rot);
            if (IsOwner) serverPosition = at;
            if (legs != null) legs.LatchGrip = GripPoints(victim, legs.LatchFeet, hunker);
        }

        // Where each foot grips the player (world), taken from their own bones so the feet follow their animation: the front pair on the
        // sides of the helmet, the second pair on the sides of the neck, the third on top of the shoulders, the back pair braced against the
        // oxygen tank on their back, taking its weight.
        // Left legs 0-3, right legs 4-7, leg 1 first. (Player rig: spine.004 = playerGlobalHead at the neck, spine.003 the chest,
        // arm.L_upper / arm.R_upper about 0.35 m out at shoulder height.) Metres; live with the kit: 'set JumpingSpiderAI.GripHelmetUp 0.3'.
        internal static float GripHelmet = 0.17f, GripHelmetUp = 0.22f, GripNeck = 0.19f, GripShoulderUp = 0.1f;
        internal static float GripTankBack = 0.34f, GripTankDown = 0.32f, GripTankSide = 0.12f;   // the tank's face, from the chest bone (spine.003)
        internal static bool GripPoints(PlayerControllerB p, Vector3[] into, float hunker = 0f)
        {
            if (p == null || p.thisPlayerModel == null || into == null || into.Length < 8) return false;
            Transform head = p.playerGlobalHead, chest = null, armL = null, armR = null;
            Transform[] bones = p.thisPlayerModel.bones;
            if (bones != null)
                foreach (Transform b in bones)
                {
                    if (b == null) continue;
                    if (b.name == "spine.003") chest = b; else if (b.name == "arm.L_upper") armL = b; else if (b.name == "arm.R_upper") armR = b;
                }
            if (head == null || chest == null || armL == null || armR == null) return false;
            Vector3 right = p.transform.right, fwd = p.transform.forward, up = p.transform.up;
            float hug = 1f - HunkerGrip * hunker;   // flying: the feet in tight
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f; int o = s * 4;
                into[o] = head.position + right * (side * GripHelmet * hug) + up * GripHelmetUp * hug;
                into[o + 1] = head.position + right * (side * GripNeck * hug) + up * 0.02f - fwd * 0.04f;
                into[o + 2] = (s == 0 ? armL : armR).position + up * GripShoulderUp;
                into[o + 3] = chest.position + right * (side * GripTankSide) - fwd * GripTankBack - up * GripTankDown;
            }
            return true;
        }

    }
}
