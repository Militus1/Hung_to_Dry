using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // Stage 2 of the tarantula's own AI: it waits where it lives, watches, charges, rears up and pounces. The numbers and the
    // rules are the old tarantula's (TarantulaHunt, TarantulaSit), so it plays the same.
    public partial class TarantulaAI
    {
        internal enum Attack : byte { None, Tell, Pounce, Threat, Flick, Sink, Drum, Strike }
        internal Attack Phase { get; private set; }
        private float phaseAt;                              // when this game saw the phase start

        private const float RearAngle = 18f, HomeWithin = 1.5f, BiteCool = 3f, DazzleStep = 4f;
        private float homeYaw, coolUntil, alert, lastLook, nextLook, chargeAt, lostAt = -1f, litSince = -1f, litLast, boldUntil;
        private float retreatUntil, nextHeal, healTick;
        private bool dayCharge;
        private PlayerControllerB target;
        private Vector3 pounceFrom, pounceTo;
        internal static bool TestPose;   // test only (threat pose shots)
        private float rearW, fightTellW;     // (the front legs up: before its own leap; at a jumping spider)

        // The one it has bitten: it fetches them, drags them home and holds them (TarantulaVenom does their side of it).
        private const float ReachBody = 2.5f, ReachHigh = 3f, FetchGiveUp = 20f, BackOffFor = 15f, BackOffDistance = 8f;
        private const int HitsToLetGo = 3;
        private const float PullClear = 1.6f;               // m in front of the middle of the burrow, before the pull's own step
        private const byte Nobody = 255;
        private PlayerControllerB prey;
        private bool carrying;                              // the body is in its mouth (else it is still going to them)
        private float fetchSince;
        private int hitsTaken;
        private byte carriedId = Nobody, attachedId = Nobody;       // whose body every game puts in its mouth; whose it has put there
        private DeadBodyInfo attached;
        private Transform mouth;

        // Eating them (Militus, 13 Dec 2026): it has them by the head, a pedipalp on each side of it. For the last moments of the timer
        // the pedipalps walk the head into its mouth, it dips over it and bites it off with a crunch; the game's own headless body is
        // what is left.
        internal static float ChompSeconds = 2.5f, ChewDip = 16f, SnapDip = 14f;   // seconds; degrees the front goes down, and more at the bite
        private const float SnapTime = 0.5f, InMouthBy = 0.6f;                     // the head is in its mouth this long before the bite
        // where their head is, in the model's own units (one is about 1.9 m): between the pedipalp tips, then back at the fangs
        internal static Vector3 HoldAt = new Vector3(0f, 0.22f, 0.86f), BiteAt = new Vector3(0f, 0.24f, 0.52f);
        private float chewW, guideW, snappedAt = -10f;
        private static AudioClip crunch;
        // The Thumper's roar as it breaks from its burrow after somebody and as it rears up to leap (Militus, 14 Dec 2026). The owner
        // counts them up and the count goes out with its movement, so every game plays the same one.
        private const float RoarGap = 4f, RoarHeardTo = 45f;     // not twice on top of itself; metres it carries
        private byte roarCount, roarHeard;
        private float roarAt = -10f;
        private static AudioClip[] roars;

        internal bool Retreating { get { return Time.time < retreatUntil; } }
        // gone home to mend and settled there: down the hole where it has one (bleeding stops then, BeastBleedCompat.cs)
        internal bool SettledToMend { get { return Retreating && (den != null ? Phase == Attack.Sink : Now == State.Lurk && FlatSqrFromHome() < HomeWithin * HomeWithin); } }
        internal float Alert { get { return alert; } }

        private void SetPhase(Attack p)
        {
            if (p == Phase) return;
            Phase = p; phaseAt = Time.time;
            if (p == Attack.Threat) Hiss();
        }

        // Owner, about five times a second, while lurking or hunting.
        private void HuntInterval(bool arrived)
        {
            if (Phase == Attack.Threat) { HoldGround(); return; }
            if (Phase == Attack.Sink) { if (!SinkFromGroup()) Lurk(arrived); return; }
            if (Phase != Attack.None) return;
            // carrying someone aboard, a torch in its eyes still frees them (Hold goes no further aboard)
            if (boarded && Now == State.Hold) { Hold(arrived); return; }
            // aboard the ship (TarantulaAI.Board.cs): only the hunt and the fetch go on in here; the way out is BoardFrame's
            if (boarded && (bLeaving || (Now != State.Hunt && Now != State.Fetch))) { hasGoal = false; return; }
            if (Now == State.Lurk) Lurk(arrived);
            else if (Now == State.Hunt)
            {
                // It has got where it was going (a wander spot, or where it last had someone): it rests, then picks somewhere new.
                if (arrived) { hasGoal = false; felt.Clear(); restUntil = Time.time + Random.Range(RoamRestMin, RoamRestMax); }
                Hunt();
            }
            else if (Now == State.Fetch) Fetch();
            else Hold(arrived);
        }

        private void Lurk(bool arrived)
        {
            if (arrived) hasGoal = false;
            if (Retreating && FlickInTheWay()) return;
            Vector3 off = home - transform.position; off.y = 0f;
            if (off.magnitude > HomeWithin)
            {
                if (!hasGoal) GoTo(home, Retreating ? Gait.Run : Gait.Walk);
                return;
            }
            hasGoal = false;
            if (Retreating) { if (den != null) SinkFromGroup(); return; }   // (hotfix 1.23.1, Militus 21 Dec: mending, it sinks down the tunnel out of sight and reach)
            if (Time.time < coolUntil) return;
            if (StartStandoff()) return;
            if (!TarantulaHunt.Night() && den != null && SinkFromGroup()) return;
            if (TarantulaHunt.Night()) { StartHunt(false, "night has come"); return; }
            Vector3 eye = transform.position + Vector3.up * 1.0f + transform.forward * 1.5f, look = transform.forward;
            if (den != null) { eye = MouthCentre + MouthAxis * 0.4f; look = den.transform.forward; }
            PlayerControllerB seen = TarantulaSit.Watch(this, eye, look, ref alert, ref lastLook, ref nextLook);
            if (seen != null) DrumThenCharge(seen, "it saw player " + seen.playerClientId);
            else if ((seen = FeltAtHome()) != null) DrumThenCharge(seen, "it felt player " + seen.playerClientId + " walking nearby");
        }

        private void StartHunt(bool charge, string why)
        {
            Now = State.Hunt; dayCharge = charge; chargeAt = Time.time; lostAt = -1f; target = null; hasGoal = false; ResetStalk();
            Plugin.Log.LogInfo("[TAIHUNT] " + why + ": it leaves home to hunt.");
        }

        // What it notices (Militus, 15 Dec 2026: tarantulas see very poorly and rely on body hairs and vibrations).
        // - Vibration, its main sense: footsteps felt through the ground out to TarantulaFeelRange (walk 1x, sprint 2x, crouch 0.2x,
        //   still 0). Walls do not matter.
        // - Voice: someone talking on the mic, out to TarantulaHearVoice, through walls.
        // - Sight: short range and needs a clear line. A still player in the dark close up, a moving one a little further, a lit torch
        //   or helmet lamp at night furthest.
        // Once it has someone it keeps them out to TarantulaKeepRange, and for NoticeKeep seconds after it last sensed them.
        // [TAISENSE] in the log.
        private const float NoticeKeep = 5f, LoudKeep = 1.5f, MoveSpeed = 1.2f;
        private readonly Dictionary<ulong, Vector3> lastPos = new Dictionary<ulong, Vector3>();
        private readonly Dictionary<ulong, float> lastSample = new Dictionary<ulong, float>(), speedOf = new Dictionary<ulong, float>(), lastSensed = new Dictionary<ulong, float>(), lastLoud = new Dictionary<ulong, float>();

        private float SpeedOf(PlayerControllerB p)
        {
            ulong id = p.playerClientId;
            Vector3 now = p.transform.position;
            float speed = 0f, t0, prev;
            if (lastSample.TryGetValue(id, out t0) && lastPos.ContainsKey(id))
            {
                float dt = Time.time - t0;
                if (dt < 0.1f) return speedOf.TryGetValue(id, out prev) ? prev : 0f;   // sample about ten times a second at most
                // an old sample (it was not watching this player: they were aboard, inside, or the spider was busy) says nothing about
                // their pace now: a long gap over a long walk or a teleport would read as slow footsteps. Start again from here.
                if (dt > 0.8f) { lastPos[id] = now; lastSample[id] = Time.time; speedOf[id] = 0f; return 0f; }
                Vector3 step = now - lastPos[id];
                step.y = 0f;
                float raw = step.magnitude / dt;
                PlayerRun.Sample("tarantula", p, raw, 25f);
                if (raw > 25f) raw = 0f;   // faster than any run is a teleport (ramp, fire exit, test kit), not footsteps
                speed = speedOf.TryGetValue(id, out prev) ? Mathf.Lerp(prev, raw, 0.5f) : raw;
            }
            lastPos[id] = now;
            lastSample[id] = Time.time;
            speedOf[id] = speed;
            return speed;
        }

        private static bool Lit(PlayerControllerB p)
        {
            if (p.helmetLight != null && p.helmetLight.enabled) return true;
            if (p.ItemSlots != null)
                foreach (GrabbableObject g in p.ItemSlots)
                {
                    FlashlightItem f = g as FlashlightItem;
                    if (f != null && f.isBeingUsed) return true;
                }
            FlashlightItem u = p.ItemOnlySlot as FlashlightItem;
            return u != null && u.isBeingUsed;
        }

        // Is this player speaking on the voice chat right now (Dissonance's VoicePlayerState)? TestTalker (test kit only) makes one
        // player id count as speaking.
        internal static int TestTalker = -1;
        private static bool Talking(PlayerControllerB p)
        {
            if ((int)p.playerClientId == TestTalker) return true;
            return p.voicePlayerState != null && p.voicePlayerState.IsSpeaking;
        }

        // How far a sense reaches for this player's gait, as a multiple of the walking range.
        private static float GaitScale(PlayerControllerB p, float sprint, float crouch)
        {
            if (PlayerRun.IsRunning(p)) return sprint;
            if (p.isCrouching) return crouch;
            return 1f;
        }

        private bool InSight(PlayerControllerB p)
        {
            Vector3 eye = transform.position + Vector3.up * 0.8f;
            Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
            return !Physics.Linecast(eye, head, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        private bool Notices(PlayerControllerB p, float d)
        {
            ulong id = p.playerClientId;
            float speed = SpeedOf(p);
            bool moving = speed > MoveSpeed, lit = Lit(p), lamp = lit && TarantulaHunt.Night(), talking = Talking(p);

            // A motionless, silent player is scenery (a rock, a small tree) only while someone else is moving or making noise: while it is
            // after a player it sensed that way a moment ago, they are never a new target. Alone, the normal short sight still finds them.
            float loud;
            bool scenery = !moving && !lit && !talking;
            if (scenery && target != null && target != p && !target.isPlayerDead && lastLoud.TryGetValue(target.playerClientId, out loud) && Time.time - loud <= LoudKeep) return false;

            float sightRange = moving ? Plugin.TarantulaSeeMoving.Value * GaitScale(p, 1.3f, 0.5f) : Plugin.TarantulaSeeStill.Value;
            if (lamp) sightRange = Mathf.Max(sightRange, Plugin.TarantulaSeeLight.Value);

            string how = null;
            if (d <= sightRange && InSight(p))
            {
                if (lamp && d > Plugin.TarantulaSeeMoving.Value) how = "light";
                else how = moving ? "motion" : "sight";
            }
            else if (talking && d <= Plugin.TarantulaHearVoice.Value) how = "voice";   // like the Eyeless Dog: someone speaking on the mic carries through walls
            else if (moving && d <= FootstepReach(p)) how = "vibration";   // footsteps through the ground: walls do not matter

            float was;
            bool sensedLately = lastSensed.TryGetValue(id, out was) && Time.time - was <= NoticeKeep;
            if (how != null)
            {
                if (!sensedLately)
                    Plugin.Log.LogInfo("[TAISENSE] player " + id + " noticed by " + how + " at " + d.ToString("0") + " m (speed " + speed.ToString("0.0") + ", lit " + lit + ").");
                lastSensed[id] = Time.time;
                if (how != "sight") lastLoud[id] = Time.time;   // seen moving, lit, felt or heard: not just a still player in plain view
                return true;
            }
            return p == target && (d <= Plugin.TarantulaKeepRange.Value || sensedLately);
        }

        private void GoHome(string why)
        {
            Now = State.Lurk; target = null; hasGoal = false; dayCharge = false;
            Plugin.Log.LogInfo("[TAIHUNT] " + why + ": it goes home.");
        }

        private void GoTo(Vector3 to, Gait pace)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(to, out hit, 6f, NavMesh.AllAreas)) return;
            Pace = pace; hasGoal = true;
            SetDestinationToPosition(hit.position);
        }

        private void Hunt()
        {
            if (Time.time < coolUntil) { hasGoal = false; return; }
            bool night = TarantulaHunt.Night();
            if (night) dayCharge = false;                       // night fell during a charge: it stays out

            PlayerControllerB menace = Menaced();
            if (menace != null) { BeginThreat(menace); return; }
            PlayerControllerB best, slinkFrom; float bd;
            PickPrey(out best, out bd, out slinkFrom);
            if (dayCharge)
            {
                if (best != null) lostAt = -1f; else if (lostAt < 0f) lostAt = Time.time;
                if (lostAt >= 0f && Time.time - lostAt > TarantulaSit.LoseAfter) { GoHome("nobody left near its home"); return; }
                if (Time.time - chargeAt > TarantulaSit.ChargeMax) { GoHome("it could not catch them"); return; }
            }
            if (Dazzled()) return;
            if (best != target)
            {
                ResetStalk();   // (no roar leaving the burrow any more: it hunts quietly, Militus 16 Dec 2026)
                target = best;
                if (best != null) Plugin.Log.LogInfo("[TAIHUNT] hunting player " + best.playerClientId + " (" + bd.ToString("0") + " m away).");
            }
            if (best == null) { NobodyToHunt(slinkFrom, night); return; }
            AdjustNote(best);
            bool aboard = best.isInHangarShipRoom && !boarded;  // not over the railing (or not allowed): only ever as far as the doors, it reaches in
            if (aboard && BoardApproach()) return;              // (TarantulaAI.Board.cs: to the foot of the railing, then over it)
            Vector3 goal = aboard ? Stowaway.DoorOutside() : best.transform.position;
            Gait pace = Gait.Run;
            if (boarded) BoardAim(best, goal);                        // aboard: it walks the ship's floor by hand
            else
            {
                if (!aboard) Stalk(best, ref goal, ref pace);
                GoTo(goal, pace);
            }

            Vector3 to = best.transform.position - transform.position; float dy = Mathf.Abs(to.y); to.y = 0f;
            if (to.magnitude > (aboard ? TarantulaHunt.ShipReach + 1.5f : TarantulaHunt.PounceRange) || dy > 3f) return;
            if (aboard) { Vector3 door = goal - transform.position; door.y = 0f; if (door.magnitude > 2f) return; }
            if (Physics.Linecast(transform.position + Vector3.up * 0.8f, best.transform.position + Vector3.up, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return;
            if (Tired) { if (Time.time >= tiredLogAt) { tiredLogAt = Time.time + 3f; Plugin.Log.LogInfo("[TAITIRED] in range of player " + best.playerClientId + " but too tired to pounce."); } return; }   // worn out: it follows, but will not pounce
            skidSpeed = boarded ? 0f : speedNow; skidWay = Flat(transform.forward).normalized;
            hasGoal = false; speedNow = 0f; CancelFeel();
            SetPhase(Attack.Tell); Roar();
            Plugin.Log.LogInfo("[TAIHUNT] rears up at player " + best.playerClientId + " (" + to.magnitude.ToString("0.0") + " m).");
        }

        // The nearest player it has noticed and may go for ('best', 'bd' m away), and the nearest one it noticed but holds off from.
        private void PickPrey(out PlayerControllerB best, out float bd, out PlayerControllerB slinkFrom)
        {
            best = null; slinkFrom = null; bd = float.MaxValue;
            float sd = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p) || TarantulaVenom.Busy(p) || Cocoon.IsImmune(p)) continue;   // (the bite refuses the immune)
                if (dayCharge && Vector3.Distance(p.transform.position, home) > TarantulaSit.Leash) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d >= bd && d >= sd) continue;
                if (!Notices(p, d)) continue;
                if (Fair(p)) { if (d < bd) { bd = d; best = p; } }
                else if (d < sd) { sd = d; slinkFrom = p; }   // noticed, but a group or someone it is wary of
            }
        }

        private void NobodyToHunt(PlayerControllerB slinkFrom, bool night)
        {
            if (slinkFrom != null && (night || dayCharge)) { Slink(slinkFrom); return; }
            // nobody to hunt: at night it wanders round its home
            if (night && !hasGoal && Time.time >= restUntil && RoundManager.Instance != null)
            {
                Vector3 wander = RoundManager.Instance.GetRandomNavMeshPositionInRadius(home, TarantulaHunt.RoamRadius);
                Plugin.Log.LogInfo("[TAIHUNT] nobody to hunt: it wanders to " + wander.ToString("F1") + ".");
                GoTo(wander, Gait.Walk);
            }
            else if (!night && !dayCharge) GoHome("day");
            else if (dayCharge) hasGoal = false;
        }

        // Owner, while it rears up: it does not stop dead from a run but slides on a little, slowing. The agent's Move keeps it on the
        // navmesh, and it never comes nearer to them than the pin range (that would turn the leap into a bite where it stands).
        internal static float SkidTime = 0.35f;
        private const float SkidMargin = 0.15f;
        private float skidSpeed; private Vector3 skidWay;
        private void Skid(float dt)
        {
            float left = 1f - (Time.time - phaseAt) / Mathf.Max(SkidTime, 0.01f);
            if (left <= 0f || skidSpeed <= 0f || boarded || agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isOnOffMeshLink) return;
            float room = Flat(target.transform.position - transform.position).magnitude - TarantulaHunt.PinRange - SkidMargin;
            if (room > 0f) agent.Move(skidWay * Mathf.Min(skidSpeed * left * dt, room));
        }

        // Owner.
        private void Roar()
        {
            if (Time.time - roarAt < RoarGap) return;
            roarAt = Time.time; roarCount++;
            HearRoar(roarCount);
        }

        // Every game.
        private void HearRoar(byte count)
        {
            if (count == roarHeard) return;
            roarHeard = count;
            if (roars == null || roars.Length == 0) FindRoars();
            AudioClip clip = roars != null && roars.Length > 0 ? roars[count % roars.Length] : null;
            Plugin.Log.LogInfo("[TAIHUNT] roars (sound " + (clip != null ? clip.name : "none") + ").");
            if (clip == null || creatureVoice == null) return;
            creatureVoice.maxDistance = RoarHeardTo;
            creatureVoice.PlayOneShot(clip);
            WalkieTalkie.TransmitOneShotAudio(creatureVoice, clip);
        }

        private static void FindRoars()
        {
            foreach (CrawlerAI thumper in Resources.FindObjectsOfTypeAll<CrawlerAI>())
                if (thumper.longRoarSFX != null && thumper.longRoarSFX.Length > 0) { roars = thumper.longRoarSFX; break; }
        }

        // A lit torch in its eyes at night or by day: it backs off, until it has had enough.
        private bool Dazzled()
        {
            PlayerControllerB shiner;
            if (Time.time >= boldUntil && TarantulaHunt.InTorchBeam(transform.position + Vector3.up * 0.6f, out shiner))
            {
                litLast = Time.time; Shade(ShadeKeep);
                if (litSince < 0f) { litSince = Time.time; Plugin.Log.LogInfo("[TAIHUNT] dazzled by player " + shiner.playerClientId + "'s torch."); }
                if (Time.time - litSince > TarantulaHunt.DazzleMax) { boldUntil = Time.time + TarantulaHunt.BoldFor; litSince = -1f; return false; }
                Vector3 away = transform.position - shiner.transform.position; away.y = 0f;
                GoTo(transform.position + DirectionAway(away) * DazzleStep, Gait.Walk);
                return true;
            }
            if (litSince >= 0f && Time.time - litLast > TarantulaHunt.DazzleForget) litSince = -1f;
            return false;
        }

        // 'away' as a direction; straight back if there is hardly any of it.
        private Vector3 DirectionAway(Vector3 away)
        {
            return away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
        }

        // Owner, every frame: the rear-up and the leap, and the mending.
        private void HuntFrame(float dt)
        {
            FaceThreat(dt);
            BristleCheck();
            if (Retreating && enemyHP < TarantulaHunt.FullHP && Time.time >= nextHeal)
            {
                nextHeal = Time.time + healTick; enemyHP++;
                Plugin.Log.LogInfo("[TAIHUNT] mending (" + enemyHP + " of " + TarantulaHunt.FullHP + ").");
            }
            AdjustFace(dt);
            if (BoardFrame(dt)) return;                     // aboard the ship and walking, leaping or standing (TarantulaAI.Board.cs)
            if (Phase == Attack.None || Phase == Attack.Threat || Phase == Attack.Sink) return;
            if (Phase == Attack.Flick) { FlickFrame(dt); return; }
            if (Phase == Attack.Drum) { DrumFrame(dt); return; }
            if (Phase == Attack.Strike) { if (Time.time - phaseAt >= StrikeTime) SetPhase(Attack.None); return; }   // (before the target check: the bite has already cleared it)
            if (stunNormalizedTimer > 0f || target == null || !TarantulaHunt.Prey(this, target)) { EndAttack(1f); return; }
            if (Phase == Attack.Tell) TellFrame(dt);
            else PounceFrame();
        }

        // Owner, rearing up: it turns to face them, then leaps at where they are standing THEN, so a sidestep makes it miss
        private void TellFrame(float dt)
        {
            Skid(dt);
            Vector3 look = target.transform.position - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), dt * 12f);
            if (Time.time - phaseAt < TellSeconds) return;
            pounceFrom = transform.position;
            Vector3 to = target.transform.position - pounceFrom; to.y = 0f;
            float far = to.magnitude; Vector3 dir = far > 0.01f ? to / far : transform.forward;
            // Never a dive at point blank (Militus, 14 Dec 2026): already near enough to pin them, it strikes from where it stands.
            bool reachIn = target.isInHangarShipRoom && !boarded;   // a player in the ship, and it is not: it reaches in from the ramp
            if (!reachIn && far <= TarantulaHunt.PinRange) { Plugin.Log.LogInfo("[TAIHUNT] no leap, player " + target.playerClientId + " is at point blank (" + far.ToString("0.0") + " m)."); Stats.CloseBite(); Bite(target); return; }
            pounceTo = reachIn ? pounceFrom + dir * Mathf.Min(1.2f, far) : target.transform.position - dir * (0.9f * TarantulaHunt.K);
            // never through a wall or a hillside: it lands a step short of anything solid
            Vector3 up = Vector3.up * 1.5f; RaycastHit wall;
            if (Physics.Linecast(pounceFrom + up, pounceTo + up, out wall, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 stop = wall.point - dir; stop.y = pounceTo.y;
                pounceTo = Vector3.Dot(stop - pounceFrom, dir) < 0f ? pounceFrom : stop;
            }
            if (TarantulaHunt.TestMiss) pounceTo = pounceFrom - dir * 6f;     // test only: leaps away so it lands well clear
            SetPhase(Attack.Pounce);
            Plugin.Log.LogInfo("[TAIHUNT] pounces on player " + target.playerClientId + " from " + far.ToString("0.0") + " m.");
        }

        // Owner, in the leap; when it lands it has them or it has missed.
        private void PounceFrame()
        {
            float k = Mathf.Clamp01((Time.time - phaseAt) / TarantulaHunt.PounceTime);
            PounceStep(Vector3.Lerp(pounceFrom, pounceTo, k));
            if (k < 1f) return;
            Vector3 gap = target.transform.position - transform.position; gap.y = 0f;
            bool aboard = target.isInHangarShipRoom && !boarded;
            if (TarantulaHunt.TestMiss || gap.magnitude > (aboard ? TarantulaHunt.ShipReach + 1.2f : TarantulaHunt.PinRange))
            {
                Plugin.Log.LogInfo("[TAIHUNT] its pounce missed player " + target.playerClientId + " (" + gap.magnitude.ToString("0.0") + " m off).");
                CountLeap(false);
                EndAttack(TarantulaHunt.MissRecover);
                return;
            }
            CountLeap(true);
            Bite(target);
        }

        // Tiring: owner counts leaps and decides; the others read the flag from the movement message.
        private int leaps; private float tiredLogAt, lastLeapAt, tiredUntil; private bool tiredRemote; private float tiredW;
        internal bool Tired { get { return IsOwner ? Time.time < tiredUntil : tiredRemote; } }

        // Owner: a leap has just landed (hit or miss).
        private void CountLeap(bool caught)
        {
            Stats.Pounce(caught);
            if (Time.time - lastLeapAt > TarantulaHunt.LeapForget) leaps = 0;
            lastLeapAt = Time.time; leaps++;
            if (caught) { leaps = 0; return; }       // it has its prey: the dragging is its rest
            Plugin.Log.LogInfo("[TAITIRED] leap " + leaps + " of " + TarantulaHunt.LeapLimit + ".");
            if (leaps < TarantulaHunt.LeapLimit) return;
            leaps = 0; tiredUntil = Time.time + TarantulaHunt.TiredFor;
            Plugin.Log.LogInfo("[TAITIRED] worn out: no pouncing for " + TarantulaHunt.TiredFor.ToString("0") + " s, slow and low.");
        }

        // Every game, every frame: the sag eases in and out.
        private float TiredWeight(float dt)
        {
            tiredW = Mathf.MoveTowards(tiredW, Tired ? 1f : 0f, TarantulaHunt.TiredSmooth * dt);
            return tiredW;
        }

        private void EndAttack(float cool)
        {
            SetPhase(Attack.None);
            coolUntil = Time.time + cool;
        }

        private void Bite(PlayerControllerB victim)
        {
            EndAttack(BiteCool);
            if (!TarantulaVenom.Bite(victim)) return;
            SetPhase(Attack.Strike);
            Plugin.Log.LogInfo("[TAIHUNT] bites player " + victim.playerClientId + ".");
            prey = victim; carrying = false; fetchSince = Time.time; hitsTaken = 0; coolUntil = 0f; litSince = -1f;
            Now = State.Fetch; target = null; dayCharge = false; hasGoal = false;
        }

        // Every game: the front legs flick up and are struck down as it bites.
        private const float StrikeRaise = 0.1f, StrikeDown = 0.12f, StrikeTime = 0.45f;
        private float strikeW, strikeK;
        private void StrikePose(float dt)
        {
            bool on = Phase == Attack.Strike;
            float since = Time.time - phaseAt;
            if (on) strikeK = Mathf.Clamp01((since - StrikeRaise) / StrikeDown);       // (kept afterwards, so the legs ease out from where they struck)
            strikeW = Mathf.MoveTowards(strikeW, on && since < StrikeTime ? 1f : 0f, dt / StrikeRaise);
            legs.StrikeW = strikeW; legs.StrikeK = strikeK;                             // (a fight with a jumping spider sets its own after this)
        }

        private static bool HasPart(DeadBodyInfo body, int index)
        {
            return body.bodyParts != null && body.bodyParts.Length > index;
        }

        // Going to the one it bit: they stagger for a few seconds, then drop, and it picks them up.
        private void Fetch()
        {
            if (prey == null || !TarantulaVenom.Busy(prey)) { LetGo("they are gone"); return; }
            // aboard the ship it only ever goes as far as the doors (as in the hunt), and reaches in from there
            bool aboard = prey.isInHangarShipRoom && !boarded;
            // Once they are down it goes to the body itself: their hidden player can be left higher up than where the body fell.
            DeadBodyInfo lying = TarantulaVenom.Down(prey) ? prey.deadBody : null;
            Vector3 at = lying != null && HasPart(lying, 6) ? lying.bodyParts[6].transform.position : prey.transform.position;
            Vector3 goal = aboard ? Stowaway.DoorOutside() : at;
            Vector3 gap = goal - transform.position; float up = Mathf.Abs(gap.y); gap.y = 0f;
            bool there = aboard ? gap.magnitude <= 2f : gap.magnitude <= ReachBody && up <= ReachHigh;   // never up or down through a floor
            if (!TarantulaVenom.Down(prey) || !there || (aboard && !TarantulaHunt.ShipReachable(prey)))
            {
                if (Time.time - fetchSince > FetchGiveUp) { LetGo("it cannot get to them"); return; }
                if (there) hasGoal = false;
                else if (boarded) BoardAim(prey, goal);
                else GoTo(goal, Gait.Run);
                return;
            }
            carrying = true; carriedId = (byte)prey.playerClientId; Now = State.Hold; hasGoal = false;
            if (!boarded) GoTo(home, Gait.Walk);        // (aboard: BoardFrame takes it out over the railing first)
            Plugin.Log.LogInfo("[TAIHUNT] has player " + carriedId + " in its mouth and drags them home.");
        }

        // Dragging them home, then holding them in the mouth of its home while the timer runs.
        private bool holding;
        private void Hold(bool arrived)
        {
            if (prey == null || !TarantulaVenom.Busy(prey)) { LetGo("they are gone"); return; }
            PlayerControllerB shiner;
            if (TarantulaHunt.Night() && TarantulaHunt.InTorchBeam(transform.position + Vector3.up * 0.6f, out shiner) && TorchDropSafe()) { LetGo("player " + shiner.playerClientId + " shone a torch in its eyes"); return; }
            ShadeHeld();
            if (holding || boarded) return;
            Vector3 off = home - transform.position; off.y = 0f;
            if (off.magnitude > HomeWithin && !arrived) { if (!hasGoal) GoTo(home, Gait.Walk); return; }
            hasGoal = false; holding = true;
            Vector3 face = Quaternion.Euler(0f, homeYaw, 0f) * Vector3.forward;
            // (a pull moves them PullOut on from this spot: far enough to set them down clear of the rim)
            bool atHome = off.magnitude <= HomeWithin;          // not so when its way home is cut off: it holds them where it stopped
            Vector3 holdAt = transform.position;
            if (atHome) holdAt = den != null ? home + face * PullClear : home;
            TarantulaVenom.StartHold(prey, holdAt, face);
            Plugin.Log.LogInfo("[TAIHUNT] holds player " + prey.playerClientId + (atHome ? " at home." : " where it stopped, short of home."));
        }

        // Driven off, or it cannot have them: it drops them where they are and backs away for a while.
        private void LetGo(string why)
        {
            PlayerControllerB was = prey;
            prey = null; carrying = false; holding = false; carriedId = Nobody; hasGoal = false;
            Now = State.Lurk; coolUntil = Time.time + BackOffFor;
            Plugin.Log.LogInfo("[TAIHUNT] " + why + ": it lets go.");
            if (was == null || !TarantulaVenom.Busy(was)) return;
            Transform limb = was.deadBody != null && HasPart(was.deadBody, 6) ? was.deadBody.bodyParts[6].transform : was.transform;
            Vector3 away = transform.position - limb.position; away.y = 0f;
            TarantulaVenom.Release(was);
            if (!Retreating && !isEnemyDead) GoTo(transform.position + DirectionAway(away) * BackOffDistance, Gait.Run);
        }

        // Two pulling together have torn them out of its jaws.
        private void OnTornFree(PlayerControllerB who)
        {
            if (IsOwner && who == prey && prey != null) LetGo("torn out of its jaws");
        }

        // The tug of war: the grip moves their head in and out of its mouth, so everybody watching sees who is winning.
        internal static Vector3 PullAt = new Vector3(0f, 0.22f, 1.02f);    // the head drawn right out, all but free
        private bool tugged;

        // Just cured: no tarantula goes for them for as long as a freed player is protected (ImmunitySeconds), unless they hit it.
        private static readonly Dictionary<ulong, float> sparedUntil = new Dictionary<ulong, float>();
        internal static bool Spared(PlayerControllerB p)
        {
            float until;
            return p != null && sparedUntil.TryGetValue(p.playerClientId, out until) && Time.time < until;
        }
        private static void Spare(PlayerControllerB p)
        {
            float seconds = Hard.ImmunitySeconds;
            sparedUntil[p.playerClientId] = Time.time + seconds;
            Plugin.Log.LogInfo("[TAIHUNT] player " + p.playerClientId + " was cured: no tarantula goes for them for " + seconds.ToString("0") + " s.");
        }

        // Eaten, pulled out, died or gone: whatever ended it, the spider has nobody now.
        private void OnVenomEnded(PlayerControllerB who)
        {
            if (!IsOwner || who != prey || prey == null) return;
            // Alive and not yet picked up: the antidote (or something else that took them out of the bite) ended it.
            if (Now == State.Fetch && !carrying && !who.isPlayerDead && who.isPlayerControlled) Spare(who);
            prey = null; carrying = false; holding = false; carriedId = Nobody; hasGoal = false;
            if (!isEnemyDead) Now = State.Lurk;
        }

        // Every game: the carried one's body in its mouth.
        private void CarryBody()
        {
            if (carriedId != Nobody && !isEnemyDead)
            {
                TarantulaVenom.Carried(carriedId);
                StartOfRound sor = StartOfRound.Instance;
                DeadBodyInfo body = sor != null && carriedId < sor.allPlayerScripts.Length ? sor.allPlayerScripts[carriedId].deadBody : null;
                if (body == null || !HasPart(body, 5)) return;
                if (model == null) return;
                if (mouth == null)
                {
                    mouth = new GameObject("Mouth").transform;
                    mouth.SetParent(model.transform, false);
                }
                float left = TarantulaVenom.SecondsLeft(carriedId);
                bool chewing = left >= 0f && left <= ChompSeconds;
                if (chewing && chewW <= 0f) Plugin.Log.LogInfo("[TAIHUNT] takes player " + carriedId + "'s head (" + body.bodyParts[0].name + ") into its mouth.");
                bool tugging = TarantulaVenom.Tugging(carriedId);
                if (tugging && !tugged && IsOwner) Roar();
                tugged = tugging;
                chewW = Mathf.MoveTowards(chewW, chewing ? 1f : 0f, Time.deltaTime * 3f);
                float guide = chewing ? Mathf.SmoothStep(0f, 1f, (ChompSeconds - left) / (ChompSeconds - InMouthBy)) : 0f;
                // while the tug lasts the grip says where the head is; the last moment, if it was not won, goes all the way in
                if (tugging) guide = left > InMouthBy ? TarantulaVenom.Grip(carriedId) : 1f;
                guideW = Mathf.MoveTowards(guideW, guide, Time.deltaTime * (tugging ? 4f : 2f));
                mouth.localPosition = Vector3.Lerp(tugging ? PullAt : HoldAt, BiteAt, guideW);
                if (!tugging) mouth.localPosition += (PullAt - HoldAt) * (ShadeSlipOut * shadeW * (1f - guideW));
                DrawIn(body.bodyParts[0].transform);
                body.attachedTo = mouth; body.attachedLimb = body.bodyParts[0]; body.matchPositionExactly = true;
                attached = body; attachedId = carriedId;
                TarantulaPalps palps = model.GetComponent<TarantulaPalps>();
                if (palps != null) { palps.Grip = mouth; palps.Guiding = chewing || tugging ? 1f : 0f; }
            }
            else if (attachedId != Nobody)
            {
                if (attached != null && attached.attachedTo == mouth) { attached.attachedTo = null; attached.attachedLimb = null; attached.matchPositionExactly = false; }
                attached = null; attachedId = Nobody; chewW = 0f; guideW = 0f;
                TarantulaPalps palps = model != null ? model.GetComponent<TarantulaPalps>() : null;
                if (palps != null) palps.Grip = null;
            }
        }

        // The game puts a held limb straight on to what holds it, up to a couple of metres in one frame. So the mouth point starts
        // where their head is and comes in to its place over DrawTime. Call before attaching.
        private const float DrawTime = 0.5f;
        private Vector3 drawFrom;
        private Quaternion drawFromTurn;
        private float drawAt;
        private void DrawIn(Transform head)
        {
            if (attachedId != carriedId) { drawFrom = head.position; drawFromTurn = head.rotation; drawAt = Time.time; }
            mouth.localRotation = Quaternion.identity;
            float t = (Time.time - drawAt) / DrawTime;
            if (t >= 1f) return;
            float s = Mathf.SmoothStep(0f, 1f, t);
            mouth.position = Vector3.Lerp(drawFrom, mouth.position, s);
            mouth.rotation = Quaternion.Slerp(drawFromTurn, mouth.rotation, s);
        }

        // Owner, after a hit: enough of them while it has someone and it lets go; badly hurt, it gives up and goes home to mend.
        private void Wounded(PlayerControllerB by)
        {
            bool hurt = !Retreating && enemyHP <= TarantulaHunt.RetreatAtHP;
            if (prey != null && (++hitsTaken >= HitsToLetGo || hurt)) LetGo("hit " + hitsTaken + " times");
            if (!hurt) return;
            Retreat();
            if (!FightHasIt) StartFlick(by);
        }

        // Owner: bleeding (BeastBleedCompat.cs) has just taken health; badly hurt it goes home, as after a blow.
        internal void BledDown()
        {
            if (!IsOwner || isEnemyDead || Retreating || enemyHP <= 0 || enemyHP > TarantulaHunt.RetreatAtHP) return;
            if (prey != null) LetGo("bleeding");
            Retreat();
        }

        private void Retreat()
        {
            float stay = TarantulaHunt.StayDown(enemyHP);
            retreatUntil = Time.time + stay;
            healTick = TarantulaHunt.HealTickFor(enemyHP, stay);
            nextHeal = Time.time + healTick;
            SetPhase(Attack.None); CancelFeel();
            GoHome("wounded (" + enemyHP + " health left, stays " + stay.ToString("0") + " s)");
        }

        // Every game, at the moment they die: the bite itself.
        private void OnChomped(PlayerControllerB who)
        {
            if (attachedId == Nobody || (int)who.playerClientId != attachedId || isEnemyDead) return;
            snappedAt = Time.time;
            StartCoroutine(CorpseToGrip(who));
            if (crunch == null) FindCrunch();
            if (creatureSFX != null && crunch != null)
            {
                creatureSFX.PlayOneShot(crunch);
                WalkieTalkie.TransmitOneShotAudio(creatureSFX, crunch);
            }
            Plugin.Log.LogInfo("[TAIHUNT] bites player " + attachedId + "'s head off (sound " + (crunch != null ? crunch.name : "none") + ").");
        }

        private static void FindCrunch()
        {
            foreach (CrawlerAI thumper in Resources.FindObjectsOfTypeAll<CrawlerAI>())
                if (thumper.bitePlayerSFX != null) { crunch = thumper.bitePlayerSFX; break; }
            if (crunch == null) crunch = StartOfRound.Instance.playerCrushDeath;
        }

        // The game drops the headless body where each game has the player at that moment. Only the victim's own game has moved
        // them into its mouth by then (Cocoon.Kill), so on every other game it fell where they were bitten. Every game puts it
        // where the held one was.
        private System.Collections.IEnumerator CorpseToGrip(PlayerControllerB who)
        {
            DeadBodyInfo held = who.deadBody;
            if (held == null || !HasPart(held, 5)) yield break;
            Vector3 hip = held.bodyParts[5].transform.position;
            float until = Time.time + 3f;
            while (who.deadBody == held || who.deadBody == null)
            {
                if (held != null) hip = held.bodyParts[5].transform.position;
                if (Time.time > until) yield break;
                yield return null;
            }
            DeadBodyInfo body = who.deadBody;
            if (!HasPart(body, 5)) yield break;
            Vector3 off = hip - body.bodyParts[5].transform.position;
            float was = off.magnitude;
            // moved frozen and let go at rest: shifting a live ragdoll snaps its joints and flings it (Plugin.SurfaceBody)
            List<Rigidbody> parts = new List<Rigidbody>(body.GetComponentsInChildren<Rigidbody>());
            List<Rigidbody> frozen = parts.FindAll(rb => !rb.isKinematic);
            foreach (Rigidbody rb in frozen) rb.isKinematic = true;
            Dictionary<Rigidbody, Vector3> to = new Dictionary<Rigidbody, Vector3>();
            foreach (Rigidbody rb in parts) to[rb] = rb.transform.position + off;
            foreach (Rigidbody rb in parts) { rb.transform.position = to[rb]; rb.position = to[rb]; }
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            foreach (Rigidbody rb in frozen) if (rb != null) { rb.isKinematic = false; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            yield return new WaitForSeconds(2.5f);
            if (body != null) Plugin.Log.LogInfo("[TAIHUNT] headless body dropped " + was.ToString("0.0") + " m from its grip, now lies " + Vector3.Distance(body.bodyParts[5].transform.position, transform.position).ToString("0.0") + " m from the spider.");
        }

        // Degrees its front is down: while it has their head, and the jerk of the bite.
        private float ChewPose()
        {
            float since = Time.time - snappedAt;
            float snap = since < SnapTime ? Mathf.Sin(since / SnapTime * Mathf.PI) * SnapDip : 0f;
            return chewW * ChewDip + snap;
        }

        // Every game: the front of it comes up before a leap, and the leap rises and falls.
        private float AttackPose(float dt)
        {
            rearW = Mathf.MoveTowards(rearW, Phase == Attack.Tell || Phase == Attack.Threat ? 1f : 0f, dt * 6f);
            threatW = Mathf.MoveTowards(threatW, Phase == Attack.Threat ? 1f : 0f, dt * 3f);
            // reared right up, as against a jumping spider: the second pair of legs comes up too
            if (legs != null && (threatW > 0f || threatPosed)) { legs.RearUp = threatW; threatPosed = threatW > 0f; }
            fightTellW = Mathf.MoveTowards(fightTellW, SpiderFight.Rearing(this) ? 1f : 0f, dt * 6f);
            if (legs != null)
            {
                legs.TellW = Mathf.Max(rearW, fightTellW);
                if (TestPose) { legs.RearUp = 1f; legs.TellW = 1f; }   // test only: hold the full threat pose
                legs.AirW = Mathf.MoveTowards(legs.AirW, Phase == Attack.Pounce || SpiderFight.Lunging(this) || inAir ? 1f : 0f, dt * 8f);
                StrikePose(dt);
            }
            FlickLegs(dt);
            DrumLegs(dt);
            BristleLegs(dt);
            TellPose(dt);
            if (Phase != Attack.Pounce)
            {
                // a leap cut short (hit, stunned, lost them) comes down over a moment instead of in one frame
                leapUp = Mathf.MoveTowards(leapUp, 0f, dt * TarantulaHunt.PounceHigh / LeapFallTime);
                return SpiderFight.LungeHeight(this, IsOwner ? 0f : PlayBehind) + tellDip + leapUp;
            }
            leapUp = Mathf.Sin(Mathf.Clamp01((Time.time - phaseAt) / TarantulaHunt.PounceTime) * Mathf.PI) * TarantulaHunt.PounceHigh;
            return leapUp;
        }
        private const float LeapFallTime = 0.2f;   // seconds to fall from the top of a leap
        private float leapUp;
    }
}
