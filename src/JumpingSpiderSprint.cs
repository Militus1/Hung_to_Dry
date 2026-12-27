// The named jumper keeps up with the crew in the facility (Militus, 25 Dec 2026: "if there's danger he can book it with the players").
// While he follows them in there, his pace follows the player he is with: the usual pace when things are calm, and up to about a
// sprint when a creature he would hide from is near or that player is running, easing back afterwards. The host decides; the other
// games see it in the movement, and their legs work out the running gait from that (JumpingSpiderLegs.cs). Log tag: [BOBRUN].
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.RunMost 10'
        internal static float RunMost = 11f;        // m/s: his top speed (players sprint at 10 to 12; the legs ignore anything over 12)
        internal static float RunFloor = 7f;        // m/s: with danger about he closes up at least this fast
        internal static float RunDanger = 20f;      // m: a creature this near him counts as danger
        internal static float RunCalmAfter = 4f;    // s: after the last danger he eases back
        internal static float PlayerRuns = 6f;      // m/s: the player he is with counts as running above this (walking is 4.6)
        internal static float RunKeep = 2.5f;       // m: how close he stays while running (FollowKeep otherwise)
        internal static float RunCatch = 1.5f;      // extra m/s for every metre he is behind that

        private PlayerControllerB runWho; private Vector3 runWhoAt;
        private float runWhoSpeed, runBase, runPace, runUntil, nextRunLook, nextRunLog;
        private float runDroveAt = -9f;     // when the follow rule last set his walk: fetching and the like take him over while followStep stays

        private float RunWhoGap { get { return Vector3.Distance(runWho.transform.position, transform.position); } }   // only with runWho set

        private bool RunDriving { get { return followStep != FollowStep.None && Time.time - runDroveAt < 0.5f; } }

        private bool RunDangerNear { get { return Time.time < runUntil; } }
        private bool RunUrgent { get { return RunDangerNear || runWhoSpeed > PlayerRuns; } }

        // host: on his way with the crew, so he runs from it with them rather than cloaking (JumpingSpiderHide.cs)
        private bool RunsWithCrew
        {
            get { return (followStep == FollowStep.Inside && runWhoSpeed > 1.5f) || followStep == FollowStep.ToExit; }
        }

        private void RunWith(PlayerControllerB p)
        {
            if (p == runWho) return;
            runWho = p; runWhoSpeed = 0f;
            if (p != null) runWhoAt = p.transform.position;
        }

        // the one to keep up with: whoever he is already running with, else the one the follow rule picked
        private PlayerControllerB RunPick(PlayerControllerB near)
        {
            if (runWho != null && RunUrgent && runWho.isPlayerControlled && !runWho.isPlayerDead && runWho.isInsideFactory && runWhoSpeed > 1.5f
                && RunWhoGap < 30f) return runWho;
            RunWith(near);
            return near;
        }

        // host, every frame: how fast he should be going
        private void SprintTick()
        {
            float dt = Time.deltaTime;
            if (followStep == FollowStep.None || dt <= 0f) { runWho = null; runWhoSpeed = runBase = runPace = runUntil = 0f; return; }
            if (followStep != FollowStep.Inside) RunWith(null);
            if (runWho != null)
            {
                Vector3 at = runWho.transform.position, step = at - runWhoAt; step.y = 0f;
                runWhoAt = at;
                float speed = step.magnitude < 3f ? step.magnitude / dt : 0f;      // further than that in one frame: moved there, not run
                runWhoSpeed = Mathf.Lerp(runWhoSpeed, speed, 1f - Mathf.Exp(-6f * dt));
            }
            if (Time.time >= nextRunLook && !isOutside)
            {
                nextRunLook = Time.time + 0.5f;
                if (NearestThreat(RunDanger) != null) runUntil = Time.time + RunCalmAfter;
            }
            float want = runBase;
            if (RunUrgent)
            {
                float behind = runWho != null ? RunWhoGap - RunKeep : 1f;
                float go = behind > 0f || runWhoSpeed > 1.5f ? Mathf.Max(runWhoSpeed, RunFloor) + behind * RunCatch : 0f;
                want = runBase > 0f || go > 0f ? Mathf.Clamp(go, runBase, RunMost) : 0f;
            }
            // quick off the mark, slower to ease back
            runPace = Mathf.MoveTowards(runPace, want, (want > runPace ? 25f : 6f) * dt);
            if (RunUrgent && Time.time >= nextRunLog)
            {
                nextRunLog = Time.time + 1f;
                float moving = agent != null ? agent.velocity.magnitude : 0f;
                string with = runWho != null ? runWho.playerUsername + " at " + runWhoSpeed.ToString("0.0") + " m/s, " + RunWhoGap.ToString("0.0") + " m off" : "nobody";
                Plugin.Dbg("[BOBRUN] pace " + runPace.ToString("0.0") + " (moving " + moving.ToString("0.0") + "), " + with + (RunDangerNear ? ", danger near." : "."));
            }
        }
    }
}
