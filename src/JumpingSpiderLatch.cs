// The jumping spider riding on a player. Sometimes, after greeting someone, it crouches, hops up on to their head and sits there for a
// while, turning and tipping with their head and doing no harm. Then it jumps off: at a manticoil if there is one to catch, otherwise to
// a spot by an outdoor AI node. A hit, the ship, the facility or a stun make it get off at once. The host decides; every game places it on
// its own drawn copy of the player.
// A player crouching in front of it invites it up: it is much likelier to come, and the named one stays longer (longest on its favourite).
// Crouching and looking down while it rides tells it to hop off.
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
        internal static float InviteChance = 0.8f, InviteRange = 4f, InviteHold = 1f;   // crouch this close, facing it, this long: it may hop on
        internal static float InviteStay = 2.5f, InviteStayFavourite = 4f;              // the named one, invited: its ride is this many times longer
        internal static float LeanPitch = 40f, LeanHold = 0.6f;                         // crouched, looking down this far (degrees), this long: off it hops
        private PlayerControllerB asker; private float askedAt;    // host: who is crouching in front of it, and since when (below 0: answered)
        private bool invited, leanReady; private float leanSince;  // host: this ride was asked for; the rider has looked up since it landed

        private float latchReadyAt, latchLen; private bool dislodged;
        private float airAt = -99f, hunker;    // when the player it rides was last in the air (host); how far it leans and presses down (each game)
        private Vector3 riderLast, riderVel;   // host: the rider's speed, from where they are each frame
        private float blastSafeUntil;          // host: it leapt clear of a jetpack about to blow: the blast misses it till then
        internal static float BailFall = 30f, BailRamSpeed = 12f, BailRamReach = 6f, BailDistance = 8f;   // see JetDanger
        private Vector3 riderOutside;          // host: where the player it is on (or hopping to) last was outdoors

        private static bool Outdoors(PlayerControllerB p) { return p != null && !p.isInsideFactory && !p.isInHangarShipRoom; }

        private static bool InPlay(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead; }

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
        // A crawling player lies flat, so there it sits on their back instead, facing the way their body does (never the camera).
        internal static float BackUp = 0.35f, BackBehind = 0.25f;   // metres above and behind their feet-level origin
        internal static void Seat(PlayerControllerB p, out Vector3 at, out Quaternion rot, float hunker = 0f)
        {
            if (MedicWebs.Crawling(p))
            {
                Vector3 along = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
                rot = Quaternion.LookRotation(along, Vector3.up);
                at = p.transform.position + Vector3.up * BackUp - along * BackBehind;
                return;
            }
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
            foreach (JumpingSpiderAI a in All.Values)
            {
                if (a != null && a != this && !a.isEnemyDead && a.victim == p && (a.mood == Mood.Ready || a.mood == Mood.Mount || a.mood == Mood.Latch)) return true;
            }
            return false;
        }

        // No ride on someone who is down (crawling, with Injury Overhaul; their own game reports it). The named one still sits there
        // while a web spider threatens them: that keeps it off them (the medic then decides when to get down, JumpingSpiderMedic.cs).
        // host: what their own game last reported (the host's copy of their body can lag behind them getting up)
        private static bool ReportsCrawling(PlayerControllerB p) { SpiderMedic.Report r = SpiderMedic.Fresh(p); return r != null && r.Crawling; }

        private bool TooDownToRide(PlayerControllerB p)
        {
            return ReportsCrawling(p) && !(SpiderPet.Is(this) && Ward.Threatened(p));
        }

        // host, as a greeting ends (or someone crouches for it): perhaps hop on
        private bool MaybeLatch(PlayerControllerB p)
        {
            if (!Plugin.JumpingSpiderLatch.Value || Time.time < latchReadyAt || !Fair(p) || TooDownToRide(p) || Ridden(p) || held.Count > 0) return false;
            if (UnityEngine.Random.value >= (Inviting(p) ? InviteChance : LatchChance)) return false;
            return BeginLatch(p);
        }

        // crouched close by, facing it, and in front of it
        private bool Inviting(PlayerControllerB p)
        {
            if (!p.isCrouching) return false;
            Vector3 to = transform.position - p.transform.position;
            if (Mathf.Abs(to.y) > 1.5f) return false;
            to.y = 0f;
            return to.magnitude < InviteRange && Vector3.Angle(p.transform.forward, to) < 60f && Vector3.Angle(transform.forward, -to) < 90f;
        }

        // host, while calm or greeting: someone crouching in front of it asks it up. One answer for each time they crouch.
        private bool LookForInvite()
        {
            PlayerControllerB p = mood == Mood.Greet ? victim : Nearest(InviteRange);
            if (p == null || !Fair(p) || !Inviting(p) || Avoiding(p)) { asker = null; return false; }
            if (p != asker) { asker = p; askedAt = Time.time; return false; }
            if (askedAt < 0f || Time.time - askedAt < InviteHold) return false;
            askedAt = -1f;
            bool up = MaybeLatch(p);
            Plugin.Dbg("Jumping Spider: " + p.playerUsername + " crouches for it" + (up ? "." : "; it stays down."));
            return up;
        }

        // host, riding: crouched and looking down (once they have looked up since it landed, so asking it up does not throw it off)
        private bool LeanedOff(PlayerControllerB p)
        {
            bool lean = p.isCrouching && !ReportsCrawling(p) && p.gameplayCamera != null && p.gameplayCamera.transform.forward.y < -Mathf.Sin(LeanPitch * Mathf.Deg2Rad);
            if (!lean) { leanReady = true; leanSince = Time.time; return false; }
            return leanReady && Time.time - leanSince >= LeanHold;
        }

        private bool BeginLatch(PlayerControllerB p)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || Ridden(p) || Avoiding(p) || p.inVehicleAnimation) return false;   // not on someone sitting in a cruiser
            if (Vector3.Distance(p.transform.position, transform.position) > LeapReach + 1f || !Clear(p)) return false;
            StartLatch(p);
            return true;
        }

        // turn to them and crouch, ready to hop up
        private void StartLatch(PlayerControllerB p)
        {
            forcedRide = false; coldRide = false;                          // (a cold climb sets it again: JumpingSpiderSnowRain.cs)
            victim = p; watching = p; looking = null; hopping = false; dislodged = false; riderOutside = p.transform.position;
            riderLast = p.transform.position; riderVel = Vector3.zero; airAt = -99f;
            invited = Inviting(p); stareAt = null; beamed = false; beamingAt = -99f;
            agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; moveTowardsDestination = false;
            SetMood(Mood.Ready);
        }

        private void ReadyUpdate()
        {
            // (a ward remount inside the facility: Fair() is false for a rider in there, which dropped him back to Calm every time - 22 Dec round 8)
            bool ok = Fair(victim) || ((Time.time < wardRemountUntil || forcedRide) && StaysOnInside(victim));
            if (!ok || TooDownToRide(victim) || stunNormalizedTimer > 0f || Vector3.Distance(victim.transform.position, transform.position) > LeapReach + 2f)
            {
                if (Time.time < wardRemountUntil) Plugin.Dbg("[BOBWARD] remount given up (fair " + ok + ", " + Vector3.Distance(victim.transform.position, transform.position).ToString("0.0") + " m).");
                watching = null; SetMood(Mood.Calm); return;
            }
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
            if (rescueState != 0) { Caught(); return; }                        // (JumpingSpiderRescue.cs)
            if (guardFor != null && !GuardMounted()) return;
            if ((Fair(victim) || StaysOnInside(victim)) && !dislodged && !TooDownToRide(victim))
            {
                latchLen = LatchSeconds * UnityEngine.Random.Range(0.5f, 1f);
                if (invited && SpiderPet.Is(this)) latchLen *= SpiderFavourite.Player == victim ? InviteStayFavourite : InviteStay;
                if (forcedRide) latchLen = 1000000f;
                leanReady = false;
                watching = null;
                SetMood(Mood.Latch);
                Plugin.Dbg("Jumping Spider: is riding on " + victim.playerUsername + " for " + latchLen.ToString("0") + " s.");
            }
            else GetOff("the player slipped away, or is down");
        }

        private void LatchUpdate()
        {
            PlayerControllerB p = victim;
            if (Outdoors(p)) riderOutside = p.transform.position;
            if (InPlay(p) && Time.deltaTime > 0f) { riderVel = Vector3.Lerp(riderVel, (p.transform.position - riderLast) / Time.deltaTime, 0.3f); riderLast = p.transform.position; }
            // carried in or out on a head, no door crossing of its own runs: it is outside or not as its rider is (only the named one
            // stays on inside; the others get off still outside)
            if (InPlay(p) && isOutside == p.isInsideFactory && (!p.isInsideFactory || StaysOnInside(p))) SetEnemyOutside(!p.isInsideFactory);
            if (rescueState != 0) { RescueRide(); return; }                    // on the head of someone he is rescuing: he holds on until they are down
            bool air = !beamed && InPlay(p) && Outdoors(p) && Airborne(p);   // beamed aboard: the host's copy of them may hang off the ship
            if (air) airAt = Time.time;
            // braced on a flying jetpack: if the player dies up there the game blows the jetpack up that same moment, before it can jump
            // (on the host's own player). So while flying it shrugs off a blast, and leaps clear just after (below).
            if (air && JetOn(p)) blastSafeUntil = Mathf.Max(blastSafeUntil, Time.time + 0.5f);
            if (InPlay(p)) { TrackBeam(p); WatchBack(p); }   // (JumpingSpiderRiding.cs)
            // the named one's rider died in the facility: it stays with the body (JumpingSpiderGuard.cs)
            if (p != null && p.isPlayerDead && p == rodeInside) { StartGuard(p); return; }
            if (p != null && !p.isPlayerDead) rodeInside = StaysOnInside(p) ? p : null;
            // Flying: it holds on tight and waits till they land, unless the jetpack looks about to blow (or they died up there)
            if (p != null && p.isPlayerDead && Time.time - airAt < 0.6f) { Bail("the player died in the air"); return; }
            if (air) { string danger = JetDanger(p); if (danger != null) Bail(danger); return; }
            if (Time.time - airAt < 0.7f && InPlay(p)) return;   // just landed: a moment to steady itself
            if (!InPlay(p))
            {
                if (!(beamed && Stowaway.BackToCorner(this, riderOutside))) GetOff("the player is gone");
            }
            else if (p.inVehicleAnimation) RiderInCar(p);                     // sat down in a cruiser: up on its roof (JumpingSpiderCruiser.cs)
            else if (Cocoon.IsCocooned(p)) GetOff("the player is wrapped");
            else if (!beamed && !p.isInHangarShipRoom && TooDownToRide(p)) GetOff("the player is down");     // (not aboard: getting off there is the ship's business, below)
            else if (StaysOnInside(p))
            {
                if (StartOfRound.Instance.shipIsLeaving) { SpiderLeftBehind.Leave(); GetOff("the ship is leaving"); }
                else InsideRide();
            }
            else if (beamed)
            {
                if (!StartOfRound.Instance.shipIsLeaving && !LeanedOff(p)) HoldOn();
                else if (!Stowaway.TryRideIn(this, p)) GetOff("they leaned forward, or the ship is leaving");
            }
            else if (p.isInHangarShipRoom && !p.isInsideFactory && Stowaway.TryRideIn(this, p)) return;
            else if (p.isInsideFactory || p.isInHangarShipRoom) GetOff("the player went inside");
            else if (stunNormalizedTimer > 0f) GetOff("it was stunned");
            else if (dislodged) GetOff("it was hit");
            else if (LeanedOff(p)) GetOff("they leaned forward");
            else if (Time.time - moodAt >= latchLen) JumpOff();
        }

        // off at once: a short drop behind the player
        private void GetOff(string why)
        {
            if (StaysOnInside(victim)) { GetOffInside(why); return; }
            Vector3 from = transform.position, pp = victim != null ? victim.transform.position : from;
            // gone into the facility or the ship (which moves them at once): get off where they were, not where they are now
            if (victim != null && !Outdoors(victim)) { pp = riderOutside; from = riderOutside + Vector3.up * 1.7f; transform.position = from; }
            Vector3 back = victim != null ? -victim.transform.forward : -transform.forward; back.y = 0f;
            Vector3 to = BelowRider(pp + back.normalized * 1.8f), riderMesh;
            if (RiderMesh(pp, out riderMesh) && !Joined(to, riderMesh))
            {
                to = BesideRider(pp, riderMesh, back);
                Plugin.Dbg("Jumping Spider: the spot behind them is cut off from where they stand, so it gets off beside them at " + to.ToString("F1") + ".");
            }
            StartExit(from, to, 0.5f, 0.6f);
            if (dislodged) { fleeUntil = Time.time + 5f; fleeFrom = pp; }
            Plugin.Dbg("Jumping Spider: gets off (" + why + ").");
        }

        // The named one with its rider in the facility: it hops down where they stand, and is in there from now on. (Below, it would be put
        // where they were last outdoors while the game still has it inside.)
        private void GetOffInside(string why)
        {
            Vector3 at = victim.isPlayerControlled && !victim.isPlayerDead ? victim.transform.position : riderLast;
            SetEnemyOutside(false);
            StartExit(transform.position, ByTheBody(at), 0.5f, 0.6f);
            Plugin.Dbg("Jumping Spider: [GETOFFIN] gets off in the facility (" + why + "), down to " + leapTo.ToString("F1") + ", they are at " + at.ToString("F1") + ".");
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
            Vector3 to = Vector3.zero, riderMesh; bool found = false; float best = -1f;
            bool onMesh = RiderMesh(pp, out riderMesh); int joinChecks = 0;      // (a rider on no mesh: nothing to join, as before)
            if (allAINodes != null && allAINodes.Length > 0)
                for (int tries = 0; tries < 60; tries++)
                {
                    GameObject n = allAINodes[UnityEngine.Random.Range(0, allAINodes.Length)];
                    if (n == null) continue;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(n.transform.position, out h, 3f, NavMesh.AllAreas)) continue;
                    float d = Vector3.Distance(from, h.position);
                    if (d < 5f || d > 13f || Vector3.Distance(pp, h.position) < 3f || !ArcClear(from, h.position, 1.8f + 0.18f * d)) continue;
                    float score = UnityEngine.Random.value;
                    if (score <= best) continue;
                    // only a spot that would win is checked, and only so many nodes: a walking-way search each is not free
                    if (onMesh && joinChecks++ >= MaxJoinChecks) break;
                    if (onMesh && !Joined(h.position, riderMesh)) continue;
                    best = score; to = h.position; found = true;
                }
            bool landed = found;
            for (int tries = 0; tries < 5 && !landed; tries++)
            {
                to = BelowRider(pp + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 6f);
                landed = !onMesh || Joined(to, riderMesh);
            }
            if (!landed) to = BesideRider(pp, riderMesh, -victim.transform.forward);
            to = CompanyNav.OutOfRing(to);                                    // (CompanyNav.cs)
            float len = Vector3.Distance(from, to);
            StartExit(from, to, Mathf.Clamp(len / LeapSpeed, 0.6f, 1.1f), 1.8f + 0.18f * len);     // pushes off high and comes down on the spot
            string where;
            if (found) where = "an AI node";
            else if (!landed) where = "beside them (nowhere else joins where they stand)";
            else where = "the ground";
            Plugin.Dbg("Jumping Spider: jumps off to " + where + " " + len.ToString("0.0") + " m away.");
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

        // Getting off must not strand it: a landing spot has to join, by a walking way, the ground its rider stands on (it once came down
        // beside a raised walkway with no way back up, and could not reach them when they were hurt).
        private const int MaxJoinChecks = 8;
        private static NavMeshPath joinPath;

        // the walkable ground the rider stands on, if any
        private bool RiderMesh(Vector3 rider, out Vector3 on)
        {
            NavMeshHit h; bool found = NavMesh.SamplePosition(rider, out h, 2f, agent.areaMask);
            on = found ? h.position : rider;
            return found;
        }

        private bool Joined(Vector3 spot, Vector3 riderMesh)
        {
            NavMeshHit h;
            if (joinPath == null) joinPath = new NavMeshPath();
            return NavMesh.SamplePosition(spot, out h, 2f, agent.areaMask) && NavMesh.CalculatePath(h.position, riderMesh, agent.areaMask, joinPath)
                && joinPath.status == NavMeshPathStatus.PathComplete;
        }

        // 1.8 m from the rider on their own ground: 'toward' first, then round the compass; failing all, at their feet
        private Vector3 BesideRider(Vector3 rider, Vector3 riderMesh, Vector3 toward)
        {
            toward.y = 0f; toward = toward.sqrMagnitude > 0.001f ? toward.normalized : Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                NavMeshHit h;
                if (NavMesh.SamplePosition(rider + Quaternion.Euler(0f, 45f * i, 0f) * toward * 1.8f, out h, 1f, agent.areaMask) && Joined(h.position, riderMesh)) return h.position;
            }
            return riderMesh;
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
            RescueSlow();
            Lasso.Tick();
            SafetyLine.Tick();
            SlackThread();   // (both JumpingSpiderSafetyLine.cs)
            SpiderMedic.Tick();
            ChuteDraw();
            if (legs != null) legs.ShoulderKnees = false;   // ShoulderSit says so again while it holds
            if (mood != Mood.Latch || isEnemyDead || victim == null || victim.isPlayerDead || !(Outdoors(victim) || SpiderPet.Is(this)))
            {
                stareW = 0f;
                if (legs != null) legs.LatchGrip = false;
                SpiderManners.VisorGone(NetworkObjectId);
                return;
            }
            hunker = Mathf.MoveTowards(hunker, JetOn(victim) ? 1f : 0f, Time.deltaTime * 2.5f);
            Vector3 at; Quaternion rot; Seat(victim, out at, out rot, hunker); NerveSeat(ref at, rot);
            float tense = EdgeNerves(victim); EdgeSeat(tense, ref at, ref rot);   // a deadly edge near (JumpingSpiderSafetyLine.cs)
            Swivel(ref at, ref rot);
            float held = SpiderPet.Is(this) ? SpiderManners.LegsHeld(NetworkObjectId, victim) : 0f;
            transform.SetPositionAndRotation(at, rot);
            if (IsOwner) serverPosition = at;
            if (legs != null) legs.LatchGrip = stareW < 0.5f && !MedicWebs.Crawling(victim) && GripPoints(victim, legs.LatchFeet, Mathf.Max(hunker, tense));   // swivelled: the feet hug in its own terms
            if (legs != null && legs.LatchGrip)
            {
                if (tense > 0f && victim.gameplayCamera != null)
                {
                    Vector3 ahead = victim.gameplayCamera.transform.forward * (0.12f * tense);
                    legs.LatchFeet[0] += ahead; legs.LatchFeet[4] += ahead;
                }
                if (held > 0f) SpiderManners.HeldFeet(NetworkObjectId, victim, legs.LatchFeet, held);
                else if (SpiderPet.Is(this)) SpiderManners.Feet(NetworkObjectId, victim, legs.LatchFeet);   // a leg across their view, or a drum (JumpingSpiderManners.cs)
            }
            ShoulderSit();                                                  // Bob on a snowy moon (JumpingSpiderSnowRain.cs)
        }

        // Where each foot grips the player (world), taken from their own bones so the feet follow their animation: the front pair on the
        // sides of the helmet, the second pair on the sides of the neck, the third on top of the shoulders, the back pair braced against the
        // oxygen tank on their back, taking its weight.
        // Left legs 0-3, right legs 4-7, leg 1 first. (Player rig: spine.004 = playerGlobalHead at the neck, spine.003 the chest,
        // arm.L_upper / arm.R_upper about 0.35 m out at shoulder height.) Metres; live with the kit: 'set JumpingSpiderAI.GripHelmetUp 0.3'.
        internal static float GripHelmet = 0.17f, GripHelmetUp = 0.22f, GripNeck = 0.19f, GripShoulderUp = 0.1f;
        internal static float GripTankBack = 0.34f, GripTankDown = 0.32f, GripTankSide = 0.12f;   // the tank's face, from the chest bone (spine.003)
        internal static float CrouchSide = 0.3f, CrouchUp = 0.05f, CrouchBack = 0.2f, CrouchNeck = 0.42f;   // the two front pairs, on a crouched rider's own screen
        // Player-model bones for GripPoints: reading .bones and each bone's .name makes new garbage on every call.
        private sealed class GripBones { public Transform Root, Chest, ArmL, ArmR; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SkinnedMeshRenderer, GripBones> gripBones
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SkinnedMeshRenderer, GripBones>();

        private static GripBones BonesOf(SkinnedMeshRenderer model)
        {
            GripBones g = gripBones.GetOrCreateValue(model);
            if (g.Chest != null && g.ArmL != null && g.ArmR != null && g.Root == model.rootBone) return g;
            g.Root = model.rootBone; g.Chest = null; g.ArmL = null; g.ArmR = null;
            Transform[] bones = model.bones;
            if (bones != null)
                foreach (Transform b in bones)
                {
                    if (b == null) continue;
                    string n = b.name;
                    if (n == "spine.003") g.Chest = b; else if (n == "arm.L_upper") g.ArmL = b; else if (n == "arm.R_upper") g.ArmR = b;
                }
            return g;
        }

        // where their right shoulder's bone is (world); false without a player model to read it from
        private static bool RightShoulder(PlayerControllerB p, out Vector3 at)
        {
            Transform arm = p != null && p.thisPlayerModel != null ? BonesOf(p.thisPlayerModel).ArmR : null;
            at = arm != null ? arm.position : Vector3.zero;
            return arm != null;
        }

        internal static bool GripPoints(PlayerControllerB p, Vector3[] into, float hunker = 0f)
        {
            if (p == null || p.thisPlayerModel == null || into == null || into.Length < 8) return false;
            GripBones gb = BonesOf(p.thisPlayerModel);
            Transform head = p.playerGlobalHead, chest = gb.Chest, armL = gb.ArmL, armR = gb.ArmR;
            if (head == null || chest == null || armL == null || armR == null) return false;
            Vector3 right = p.transform.right, fwd = p.transform.forward, up = p.transform.up;
            float hug = 1f - HunkerGrip * hunker;   // flying: the feet in tight
            // crouched, the two front pairs hang across the rider's own view: on their screen they hold on wider and further back
            bool lowView = p.isCrouching && p == GameNetworkManager.Instance.localPlayerController;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f; int o = s * 4;
                into[o] = lowView ? head.position + right * (side * CrouchSide) + up * CrouchUp - fwd * CrouchBack
                                  : head.position + right * (side * GripHelmet * hug) + up * GripHelmetUp * hug;
                into[o + 1] = head.position + right * (side * (lowView ? CrouchNeck : GripNeck * hug)) + up * 0.02f - fwd * 0.04f;
                into[o + 2] = (s == 0 ? armL : armR).position + up * GripShoulderUp;
                into[o + 3] = chest.position + right * (side * GripTankSide) - fwd * GripTankBack - up * GripTankDown;
            }
            return true;
        }

    }
}
