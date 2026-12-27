using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // Night hunting: the tarantula does not run straight at whoever it notices. It creeps round to the far side of them, out of their
    // view and behind cover where it can, and charges the moment a player looks at it (Militus, 16 Dec 2026). Owner only.
    // [TAIFLANK] in the log.
    public partial class TarantulaAI
    {
        private const float SpotAngle = 40f, SpotRange = 35f, SpotHold = 0.3f;   // degrees either side of where they face; metres; seconds
        private const float FlankRePlan = 0.8f, FlankMinRing = 7f, FlankMaxRing = 14f, BehindAngle = 110f, StraightIn = 3f;
        private bool charging, haveFlank, straightLogged;
        private float spottedSince = -1f, flankPlanAt;
        private Vector3 flankPoint;
        private static readonly float[] FlankSteps = { 30f, 50f, 70f };   // degrees further round per stop it weighs

        // Posture (Militus, 16 Dec 2026): on patrol it stands tall on its legs; stalking it drops low to the ground and creeps, its steps much quieter.
        // The owner's state goes out in the movement message (bits 0x10 patrol, 0x20 stalk) so every game poses it alike.
        internal static float PatrolUp = 0.15f, StalkDown = 0.3f, StalkStepVolume = 0.2f, PostureSmooth = 3f;   // model units; share of the step volume left; how fast it changes
        private byte postureRemote;
        private float postureNow, stalkW;
        internal bool Patrolling { get { return IsOwner ? Now == State.Hunt && target == null && !dayCharge : (postureRemote & 0x10) != 0; } }
        internal bool Stalking { get { return IsOwner ? Now == State.Hunt && (target != null || Time.time < slinkUntil) && !dayCharge && !charging && Phase == Attack.None : (postureRemote & 0x20) != 0; } }
        private byte PostureBits() { return (byte)((Patrolling ? 0x10 : 0) | (Stalking ? 0x20 : 0)); }

        // Every frame, every game: how far the body is carried above or below its normal standing height.
        private float Posture(float dt)
        {
            bool stalk = Stalking;
            float want = 0f;
            if (stalk) want = -StalkDown;
            else if (Patrolling) want = PatrolUp;
            float k = 1f - Mathf.Exp(-PostureSmooth * dt);
            postureNow = Mathf.Lerp(postureNow, want, k);
            stalkW = Mathf.Lerp(stalkW, stalk ? 1f : 0f, k);
            return postureNow;
        }

        // The tell before a pounce (Militus, 16 Dec 2026, from a Grounded orb weaver clip): reared up it sways from side to side, rocks back and
        // crouches low, then lunges (the old leap). The roar at the start stays: it is the player's warning. Every game poses it from
        // the time the phase began.
        internal static float TellSeconds = 1.5f, TellBackAt = 0.5f, SwayRoll = 9f, SwayCycles = 1.5f, BackPitch = 12f, CrouchDip = 0.22f, TellSmooth = 14f;
        private float tellRoll, tellPitch, tellDip;
        internal static float SkidDip = 0.16f, SkidDipTime = 0.45f;   // the body dips as it pulls up from a run (model units, seconds)
        private float skidSeen = -1f, skidShare;                      // every game: how fast it was going as the rear-up began (0..1)

        private void TellPose(float dt)
        {
            float roll = 0f, pitch = 0f, dip = 0f;
            if (Phase == Attack.Tell)
            {
                float t = Time.time - phaseAt, swayEnd = Mathf.Max(0.1f, TellSeconds - TellBackAt);
                if (skidSeen != phaseAt) { skidSeen = phaseAt; skidShare = Mathf.Clamp01(wSpeed / Mathf.Max(RunSpeed, 0.1f)); }
                if (t < SkidDipTime) dip = -SkidDip * skidShare * Mathf.Sin(t / SkidDipTime * Mathf.PI);
                if (t < swayEnd) roll = SwayRoll * Mathf.Sin(t / swayEnd * SwayCycles * 2f * Mathf.PI);
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - swayEnd) / TellBackAt));
                    pitch = -BackPitch * u; dip = -CrouchDip * u;   // nose up and rocked back, belly down
                }
            }
            float k = 1f - Mathf.Exp(-TellSmooth * dt);
            tellRoll = Mathf.Lerp(tellRoll, roll, k); tellPitch = Mathf.Lerp(tellPitch, pitch, k); tellDip = Mathf.Lerp(tellDip, dip, k);
        }

        private void ResetStalk() { frozeSince = -1f; charging = false; straightLogged = false; haveFlank = false; spottedSince = -1f; }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // Could this player see something standing at "at"? In front of them (not behind) and a clear line.
        private static bool SeenFrom(PlayerControllerB p, Vector3 at)
        {
            Vector3 to = Flat(at - p.transform.position);
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(Flat(p.transform.forward), to) > SpotAngle) return false;
            Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
            return !Physics.Linecast(head, at + Vector3.up * 0.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // Called from Hunt() for the player it is after. Sets where to go and how fast; once somebody has looked at it, it leaves them alone.
        private void Stalk(PlayerControllerB best, ref Vector3 goal, ref Gait pace)
        {
            if (dayCharge || charging) return;
            PlayerControllerB spotter = null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p) || TarantulaVenom.Busy(p)) continue;
                if (Vector3.Distance(p.transform.position, transform.position) <= SpotRange && SeenFrom(p, transform.position)) { spotter = p; break; }
            }
            if (spotter != null)
            {
                if (spottedSince < 0f) spottedSince = Time.time;
                if (Time.time - spottedSince >= SpotHold)
                {
                    // Militus, 18 Dec 2026: it charges from a blind spot, not head on. Seen from far off it freezes where it is and waits to be
                    // looked away from; seen close up the ambush is blown and it charges; watched too long it gives up on them for a while.
                    if (Flat(best.transform.position - transform.position).magnitude <= CloseCharge)
                    {
                        charging = true;
                        Plugin.Log.LogInfo("[TAIFLANK] player " + spotter.playerClientId + " looked at it close up: it charges.");
                        return;
                    }
                    if (frozeSince < 0f) { frozeSince = Time.time; Plugin.Log.LogInfo("[TAIFLANK] player " + spotter.playerClientId + " is looking at it: it freezes."); }
                    if (Time.time - frozeSince > FrozenGiveUp) { Wary(best, "kept watching it"); frozeSince = -1f; return; }
                    goal = transform.position; pace = Gait.Stand;
                    return;
                }
            }
            else { spottedSince = -1f; frozeSince = -1f; }

            Vector3 P = best.transform.position, off = Flat(transform.position - P);
            float away = off.magnitude;
            bool behind = off.sqrMagnitude > 0.01f && Vector3.Angle(Flat(best.transform.forward), off) >= BehindAngle;
            if (behind && away <= FlankMaxRing + StraightIn)
            {
                // round the back of them: straight in, slowly
                goal = P; pace = Gait.Creep; haveFlank = false;
                if (!straightLogged) { straightLogged = true; Plugin.Log.LogInfo("[TAIFLANK] round the back of player " + best.playerClientId + ": creeping in."); }
                return;
            }
            if (!haveFlank || Time.time >= flankPlanAt || (flankPoint - transform.position).sqrMagnitude < 1.5f * 1.5f) PlanFlank(best);
            goal = flankPoint;
            pace = away < 15f ? Gait.Creep : Gait.Walk;
        }

        // The next stop on the way round them: a point on a ring about them, a step further round towards their back, on whichever side it is
        // already. Stepping round the ring (not cutting across) keeps it out of their view; of a few steps and two ring sizes it takes the one
        // that is seen least on the way (walls and poles in the line count as cover) and is shortest.
        private void PlanFlank(PlayerControllerB best)
        {
            flankPlanAt = Time.time + FlankRePlan;
            Vector3 P = best.transform.position, V = Flat(best.transform.forward), off = Flat(transform.position - P);
            if (V.sqrMagnitude < 0.01f) V = Vector3.forward;
            V.Normalize();
            float ang = off.sqrMagnitude > 0.01f ? Vector3.SignedAngle(V, off, Vector3.up) : 180f, side = ang >= 0f ? 1f : -1f;
            float r = Mathf.Clamp(off.magnitude, FlankMinRing, FlankMaxRing);
            float bestCost = float.MaxValue;
            Vector3 pick = P;
            foreach (float step in FlankSteps)
                foreach (float ring in new[] { r, r + 4f })
                {
                    Vector3 dir = Quaternion.Euler(0f, side * Mathf.Min(180f, Mathf.Abs(ang) + step), 0f) * V;
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(P + dir * ring, out hit, 3f, NavMesh.AllAreas)) continue;
                    float cost = Vector3.Distance(transform.position, hit.position);
                    for (int s = 1; s <= 4; s++)
                        if (SeenFrom(best, Vector3.Lerp(transform.position, hit.position, s * 0.25f))) cost += 12f;
                    if (cost < bestCost) { bestCost = cost; pick = hit.position; }
                }
            if (!haveFlank || (pick - flankPoint).sqrMagnitude > 4f)
                Plugin.Log.LogInfo("[TAIFLANK] flanking player " + best.playerClientId + " from " + ang.ToString("0") + " deg: next stop " + Vector3.Distance(transform.position, pick).ToString("0") + " m away.");
            flankPoint = pick; haveFlank = true;
        }
    }
}
