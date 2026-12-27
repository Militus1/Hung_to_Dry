// The jumping spider's threat display. A player who comes at it too fast (faster than a walk, from close by, in plain sight) gets
// the display a real jumping spider gives: it rears up, front legs thrown up high and wide, pedipalps raised and fangs spread, and
// sways from side to side, facing them. If they stop or back off it calms down; if they keep coming it gives its usual warning lunge
// (stops short, harmless) and backs away. Rushed with other crew close by, it does not stand its ground: it leaps up somewhere high
// (a tall trunk, a pole, a wall or a ledge top) and watches them from there until they have gone. The named spider never does it.
// The host decides; the mood message (JumpingSpiderAttack.cs) carries it to the other games, which draw the pose themselves.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderThreat
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "JumpingSpiderThreatDisplay", true,
                "A jumping spider rushed by a lone player rears up in a threat display (front legs high and spread, fangs out). If they back off it calms down; if they keep coming it lunges at them as a warning (it stops short). Rushed with other crew close by, it leaps up somewhere high and watches them instead. The named spider never does it. Only the host's setting matters.");
        }
        internal static bool Enabled { get { return On == null || On.Value; } }

        // ---- how fast each player is moving (host; shared by every spider) ----
        // From their position frame to frame, smoothed over about a tenth of a second. Faster than anyone can run (a teleport, going
        // through a door, the game putting them back on the ground) reads as standing still, for a moment after it too.
        internal static float MostSpeed = 15f;             // m/s: faster than this between two frames is not running (a sprint tops out about 12)
        private sealed class Track { public Vector3 Last, Vel; public float At, Still; }
        private static readonly Dictionary<PlayerControllerB, Track> tracks = new Dictionary<PlayerControllerB, Track>();
        private static int tickedFrame = -1;

        internal static void Tick()
        {
            if (tickedFrame == Time.frameCount || StartOfRound.Instance == null) return;
            tickedFrame = Time.frameCount;
            float now = Time.time;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null) continue;
                Vector3 pos = p.transform.position;
                Track t;
                if (!tracks.TryGetValue(p, out t)) { tracks[p] = new Track { Last = pos, At = now }; continue; }
                float dt = now - t.At;
                if (dt <= 0f) continue;
                Vector3 step = pos - t.Last; step.y = 0f;
                if (dt > 0.3f || step.magnitude > 3f || step.magnitude / dt > MostSpeed) { t.Vel = Vector3.zero; t.Still = now + 0.3f; }   // not looked at for a while, or moved there at once
                else if (now < t.Still) t.Vel = Vector3.zero;
                else t.Vel = Vector3.Lerp(t.Vel, step / dt, 1f - Mathf.Exp(-10f * dt));
                t.Last = pos; t.At = now;
            }
        }

        internal static Vector3 Velocity(PlayerControllerB p) { Track t; return p != null && tracks.TryGetValue(p, out t) ? t.Vel : Vector3.zero; }

        // how fast p is coming toward 'at' (flat, m/s; negative = going away)
        internal static float Closing(PlayerControllerB p, Vector3 at)
        {
            Vector3 to = at - p.transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return 0f;
            return Vector3.Dot(Velocity(p), to.normalized);
        }

        internal static void Forget() { tracks.Clear(); }
    }

    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.ThreatSpeed 6'
        internal static float ThreatSpeed = 6f;            // m/s: coming at it faster than this counts as rushing it (measured in game: walking 4.6, sprinting up to 10-12)
        internal static float RushRange = 8f;            // m: only this near
        internal static float CrowdRange = 10f;            // m: another crewmate this near the spider: it is not one player alone, it goes up high
        internal static float ThreatMin = 1.2f;            // s: it holds the display at least this long
        internal static float ThreatMax = 6f;              // s: and gives up on it after this long if they neither leave nor come closer
        internal static float ThreatClose = 2.5f;          // m: still coming this close after ThreatMin: the warning lunge
        internal static float ThreatCalm = 1f;             // s: they have stopped coming at it this long: it calms down
        internal static float ThreatAgain = 30f;           // s: the same player does not set it off again for this long
        internal static float HighReach = 24f;             // m: how far it looks for somewhere high (a hop goes up to 24 m)
        internal static float HighLeast = 2.5f;            // m: a perch at least this far above the ground it stands on counts as high
        internal static float HighWatch = 30f;             // s: the longest it stays up there watching
        internal static float HighGone = 25f;              // m: everybody this far away (for 3 s): it stops watching (it may have leapt HighReach from them)

        internal static float RechargeWindow = 12f;       // s: after its warning lunge, the same player rushing it again within this long: it gives up on them
        internal static float AvoidFor = 60f;             // s: and then keeps away from that player this long
        internal static float AvoidRange = 12f;           // m: while avoiding someone, they come this near: it moves off
        internal static float AvoidSpeed = 5.5f;          // m/s: how fast it moves off (it walks at about 2-4)

        private readonly Dictionary<ulong, float> threatReady = new Dictionary<ulong, float>();   // host: per player, when they can set it off again
        private readonly Dictionary<ulong, float> lungedAt = new Dictionary<ulong, float>();      // host: per player, when it last gave them the warning lunge
        private readonly Dictionary<ulong, float> avoidUntil = new Dictionary<ulong, float>();    // host: per player, keeping away from them until then
        private bool avoiding;                             // host: moving off from someone it is avoiding (faster than a plain flee)
        internal static float FollowFor = 4f;             // s: the one it avoids has stayed within AvoidRange this long (in all): they are following it, it leaps up high
        private float followFor;                           // host: how long they have been following it (falls back while nobody it avoids is near)
        private float threatSlowFor;                       // host: how long the one it is threatening has not been coming at it
        private bool highWatch;                            // host: up somewhere high, watching the crew who rushed it
        private float highUntil, highClearFor;
        internal static string LastThreat = "none";

        private bool ThreatAllowed()
        {
            return SpiderThreat.Enabled && !SpiderPet.Is(this) && !stowed && !Jumping && stunNormalizedTimer <= 0f
                && agent != null && agent.enabled && agent.isOnNavMesh;
        }

        // Host, from the calm and greeting part of the update. True = it has started a display (or gone up high).
        private bool LookForThreat()
        {
            SpiderThreat.Tick();
            if (!ThreatAllowed() || StartOfRound.Instance == null) return false;
            Vector3 me = transform.position;
            PlayerControllerB rusher = null; float best = ThreatSpeed;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Fair(p)) continue;
                Vector3 to = p.transform.position - me;
                if (to.magnitude > RushRange || to.y > 4f || to.y < -4f) continue;
                float ready; if (threatReady.TryGetValue(p.playerClientId, out ready) && Time.time < ready) continue;
                if (Avoiding(p)) continue;
                float c = SpiderThreat.Closing(p, me);
                if (c > best && Clear(p)) { best = c; rusher = p; }
            }
            if (rusher == null) return false;
            threatReady[rusher.playerClientId] = Time.time + ThreatAgain;
            if (mood == Mood.Greet) greetReadyAt = Time.time + GreetCooldown;
            PlayerControllerB other = Crowd(rusher);
            if (other != null)
            {
                LastThreat = rusher.playerUsername + " rushed it at " + best.ToString("0.0") + " m/s with " + other.playerUsername + " near";
                return GoHigh(rusher);
            }
            victim = rusher; watching = rusher; looking = null; helping = false; threatSlowFor = 0f; skitters = 0;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
            SetMood(Mood.Threat);
            LastThreat = rusher.playerUsername + " rushed it alone at " + best.ToString("0.0") + " m/s from " + Vector3.Distance(rusher.transform.position, me).ToString("0.0") + " m: threat display";
            Plugin.Dbg("Jumping Spider: " + LastThreat + ".");
            return true;
        }

        // another crewmate (not the one rushing it) close to the spider, or null
        private PlayerControllerB Crowd(PlayerControllerB rusher)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != rusher && Fair(p) && Vector3.Distance(p.transform.position, transform.position) <= CrowdRange) return p;
            return null;
        }

        // Host, every frame while it displays.
        private void ThreatUpdate()
        {
            SpiderThreat.Tick();
            watching = victim;
            if (stunNormalizedTimer > 0f || !Fair(victim)) { EndThreat("the player is gone"); return; }
            float d = Vector3.Distance(victim.transform.position, transform.position);
            if (d > RushRange + 4f) { EndThreat("the player went away"); return; }
            PlayerControllerB other = Crowd(victim);
            if (other != null && GoHigh(victim)) { LastThreat = "more crew came (" + other.playerUsername + "): up high"; return; }
            float held = Time.time - moodAt;
            threatSlowFor = SpiderThreat.Closing(victim, transform.position) < 1f ? threatSlowFor + Time.deltaTime : 0f;
            if (held < ThreatMin) return;
            Vector3 face = victim.transform.position - transform.position; face.y = 0f;
            if (d <= ThreatClose && Vector3.Angle(transform.forward, face) < 25f && Clear(victim))
            {
                helping = false;
                LastThreat = victim.playerUsername + " kept coming (" + d.ToString("0.0") + " m): warning lunge";
                lungedAt[victim.playerClientId] = Time.time;
                Plugin.Dbg("Jumping Spider: " + LastThreat + ".");
                Leap();                                       // the warning lunge; after it lands it backs away (Mood.Landed)
                return;
            }
            if (threatSlowFor >= ThreatCalm && d > ThreatClose) { EndThreat("the player stopped coming at it"); return; }
            if (held >= ThreatMax) EndThreat("held it long enough");
        }

        internal bool Avoiding(PlayerControllerB p)
        {
            if (SpiderPet.Is(this) && SpiderGrudge.Against(p)) return true;      // the named one and someone who hit it (JumpingSpiderGrudge.cs)
            float until; return p != null && avoidUntil.TryGetValue(p.playerClientId, out until) && Time.time < until;
        }

        // ---- the warning did not work: it backs off and keeps away from that player for a minute ----
        // Host, every frame. A player it gave the warning lunge to who rushes it again within RechargeWindow (any speed over ThreatSpeed,
        // within RushRange, in sight; the 30 s display cooldown does not stop this) makes it give up: it moves off from them and for
        // AvoidFor seconds keeps away whenever they come within AvoidRange. It does not greet them or display at them meanwhile.
        private void AvoidTick()
        {
            avoiding = false;
            bool followed = false;
            if (StartOfRound.Instance == null || isEnemyDead || stowed) return;
            bool pet = SpiderPet.Is(this);                              // the named one only avoids those it holds a grudge against
            if (pet ? !SpiderGrudge.Any : lungedAt.Count == 0 && avoidUntil.Count == 0) return;
            bool free = mood == Mood.Calm || mood == Mood.Greet || mood == Mood.Landed || mood == Mood.Threat;
            Vector3 me = transform.position;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Fair(p)) continue;
                ulong id = p.playerClientId;
                float d = Vector3.Distance(p.transform.position, me);
                float at;
                if (!Avoiding(p) && lungedAt.TryGetValue(id, out at) && Time.time - at < RechargeWindow && Time.time - at > 0.3f
                    && d <= RushRange && SpiderThreat.Closing(p, me) > ThreatSpeed && Clear(p))
                {
                    avoidUntil[id] = Time.time + AvoidFor; lungedAt.Remove(id);
                    LastThreat = p.playerUsername + " rushed it again after its warning: it backs off and avoids them for " + AvoidFor.ToString("0") + " s";
                    Plugin.Dbg("Jumping Spider: " + LastThreat + ".");
                }
                if (!free || !Avoiding(p) || d > AvoidRange) continue;
                if ((mood == Mood.Greet || mood == Mood.Threat) && victim == p) { watching = null; SetMood(Mood.Calm); }
                if (looking == p) looking = null;
                if (watching == p) watching = null;
                ignored = p; ignoreSince = Time.time;
                followed = true;
                if (!pet && followFor >= FollowFor && agent != null && agent.enabled && agent.isOnNavMesh && !InFlight)
                {
                    followFor = 0f;
                    LastThreat = p.playerUsername + " kept following it: up high";
                    Plugin.Dbg("Jumping Spider: " + LastThreat + ".");
                    fleeUntil = 0f;
                    if (GoHigh(p)) return;
                }
                fleeUntil = Mathf.Max(fleeUntil, Time.time + 2.5f); fleeFrom = p.transform.position; nextTry = Mathf.Max(nextTry, Time.time + 3f);
                avoiding = true;
            }
            followFor = followed ? followFor + Time.deltaTime : Mathf.Max(0f, followFor - 0.5f * Time.deltaTime);
        }

        private void EndThreat(string why)
        {
            if (victim != null) { ignored = victim; ignoreSince = Time.time; }
            watching = null; nextMove = Time.time + 0.8f;
            LastThreat = "display over: " + why;
            Plugin.Dbg("Jumping Spider: lowers its legs (" + why + ").");
            SetMood(Mood.Calm);
        }

        // ---- rushed by a crowd: somewhere high, to watch from ----
        // A tall trunk first (it climbs toward the top), then the highest wall, pole or ledge top in reach that it can leap to, then any
        // wall; with nothing in reach it runs off.
        private bool GoHigh(PlayerControllerB from)
        {
            if (NerveHolds) return false;                                     // (CompanyNav.cs: no jumps of his own while the counter stirs)
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (mood != Mood.Calm) SetMood(Mood.Calm);
            watching = null; looking = null; helping = false; highWatch = true; highUntil = Time.time + HighWatch; highClearFor = 0f;
            if (UpATree() || UpAPerch() || TryWall(false, false))
            {
                Plugin.Dbg("Jumping Spider: goes up high to watch " + from.playerUsername + " (" + LastThreat + ").");
                return true;
            }
            highWatch = false;
            fleeUntil = Time.time + 5f; fleeFrom = from.transform.position; nextTry = Time.time + 6f;
            Plugin.Dbg("Jumping Spider: rushed by the crew, nowhere high in reach: it runs off.");
            return true;
        }

        private bool UpATree()
        {
            if (!Plugin.JumpingSpiderTrees.Value) return false;
            return TryClimb();                                // Clung -> PickGoal climbs toward the top while highWatch is set
        }

        private bool UpAPerch()
        {
            if (!WallsOn) return false;
            Vector3 from = transform.position, start = from + Vector3.up * 0.6f;
            var list = PerchesNear(from, HighReach);
            list.Sort((a, b) => b.Pos.y.CompareTo(a.Pos.y));         // highest first
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            foreach (Perch p in list)
            {
                if (p.Pos.y - from.y < HighLeast) break;
                Vector3 n = p.Wall ? p.Normal : Vector3.up, to = p.Pos + n * 0.03f;
                if (Vector3.Distance(from, to) > ChainLegMax) continue;
                if (AvoidAt(p.Wall ? to + Vector3.down * 0.6f : to) || MeteorWatch.Unsafe(to)) continue;
                if (Physics.Linecast(start, to + n * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (QueueJumps(new List<JumpStep> { StepFor(p) }, "up out of reach of the crew", null)) return true;
            }
            return false;
        }

        // Host, from PerchUpdate while it watches from up high. True = it stays.
        private bool HighWatchUpdate()
        {
            if (!highWatch) return false;
            bool near = false;
            if (StartOfRound.Instance != null)
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (Fair(p) && Vector3.Distance(p.transform.position, transform.position) < HighGone) { near = true; break; }
            highClearFor = near ? 0f : highClearFor + Time.deltaTime;
            if (Time.time < highUntil && highClearFor < 3f) return climbGoal <= 0f;     // (still climbing toward the top: PerchUpdate goes on with that)
            highWatch = false;
            perchFor = Mathf.Min(perchFor, Time.time - moodAt + 1f);
            Plugin.Dbg("Jumping Spider: stops watching from up high (" + (highClearFor >= 3f ? "the crew has gone" : "watched long enough") + ").");
            return false;
        }
    }
}
