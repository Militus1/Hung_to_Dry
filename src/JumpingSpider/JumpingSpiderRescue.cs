// Bob's tree-to-tree snake rescue (NOTES 230, 238). He keeps watch on every player outdoors, however far: how many tulip snakes are on
// them and how high they are. With RescueSnakes on them, or once carried RescueHeight up, he looks, plans a route to under
// them and hops it off trunks, walls and ledges; if they are too high to reach from the ground he climbs a tree under where they will
// come down, and leaps as soon as they are within CatchReach (with no tree he waits underneath). On their head he takes the snakes off,
// and if the fall would hurt badly he opens a web parachute for both. The host decides. The other games see it from the ordinary mood
// message plus one byte, rescueState; the game of the player being carried slows its own fall (each game moves its own player).
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host (RescueSink on the carried player's game): 'set JumpingSpiderAI.CatchReach 15'
        internal static float RescueHeight = 3f;        // carried this far up from where the snakes took hold: he goes
        internal static int RescueSnakes = 3;           // this many on a player and he sets off, even before they leave the ground
        internal static float CatchReach = 14f;         // the longest leap on to them
        internal static float FallReach = 25f;          // the longest leap at someone already falling
        internal static float ChuteFrom = 18f;          // this high when caught: the fall would hurt badly, so the parachute
        internal static float RescueSink = 6f;          // how fast the two come down under it (metres a second)
        internal static float RescueCanopy = 1.7f;      // the canopy for two is this much bigger
        internal static float RescueRun = 9f;           // on foot, when no hop brings him nearer
        internal static float RescueCrouch = 0.1f;      // between hops of a rescue he hardly pauses
        internal static float PlotLook = 0.4f;          // seconds he looks at each point of the route
        internal static float PlotAgain = 0.08f;        // the same, when he replans on the way
        internal static int RescueLegs = 5;             // hops in a route at most
        internal static float PlotNear = 8f;            // a route ending within this of the goal is near enough
        internal static string PlotInfo = "none";       // the last route plotted
        private const string RescueWhy = "rescue";
        private const float RescueGiveUp = 90f, MaxPerch = 4f, ReplanDrift = 8f;

        private List<JumpStep> plot;                    // the route he is looking over (null = not plotting)
        private int plotAt;
        private float plotUntil, plotLook = 0.4f;
        private Vector3 plotGoal, plotPoint;

        private PlayerControllerB rescueFor;            // host: who he is going after (null = nobody)
        private byte rescueState;                       // every game: 0 = no, 1 = leaping on to them or riding, 2 = under the parachute
        private float rescueAt, nextRescueLook, nextPlan, nextPluck, downFor, nextRescueLog;
        private int plans;
        private Vector3 rescueGoal;
        private GameObject rescueTree;

        internal bool Plotting { get { return plot != null; } }

        // ---- how high each snaked player has been carried (host; kept once a frame for all jumpers) ----
        private class Lifted { public float BaseY; public Vector3 Last, Vel; }
        private static readonly Dictionary<PlayerControllerB, Lifted> Lifts = new Dictionary<PlayerControllerB, Lifted>();
        private static int liftFrame = -1;

        // any tulip snake on them that he may take (no usual delay: they are being carried off)
        private static bool SnakeOn(PlayerControllerB p) { return SnakesOn(p) > 0; }

        private static int SnakesOn(PlayerControllerB p)
        {
            if (p.enemiesOnPerson <= 0 || RoundManager.Instance == null) return 0;
            int n = 0;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies) { FlowerSnakeEnemy f = e as FlowerSnakeEnemy; if (On(f, p) && !ApiLeftAlone.Contains(f)) n++; }
            return n;
        }

        // carried up (air under them too: walking uphill with a snake on is no lift)
        private static bool Carried(PlayerControllerB p, Lifted l)
        {
            Vector3 g;
            return p.transform.position.y - l.BaseY >= RescueHeight && HeightOver(p, out g) >= 1.5f;
        }

        // metres of air under a player, and the spot below them
        private static float HeightOver(PlayerControllerB p, out Vector3 ground)
        {
            RaycastHit h; Vector3 at = p.transform.position;
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out h, 400f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            { ground = h.point; return h.distance - 0.5f; }
            ground = at; return 0f;
        }

        private static void TrackLifts()
        {
            if (liftFrame == Time.frameCount || StartOfRound.Instance == null) return;
            liftFrame = Time.frameCount;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null) continue;
                Lifted l; bool known = Lifts.TryGetValue(p, out l);
                if (!Fair(p)) { if (known) Lifts.Remove(p); continue; }
                bool snaked = SnakeOn(p);
                if (!known) { if (snaked) Lifts[p] = new Lifted { BaseY = p.transform.position.y, Last = p.transform.position }; continue; }
                if (Time.deltaTime > 0f) l.Vel = Vector3.Lerp(l.Vel, (p.transform.position - l.Last) / Time.deltaTime, 0.2f);
                l.Last = p.transform.position;
                Vector3 g;
                if (!snaked && Mathf.Abs(l.Vel.y) < 2f && HeightOver(p, out g) < 1.5f) Lifts.Remove(p);    // let go and down again
            }
        }

        private bool Claimed(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && a != this && !a.isEnemyDead && (a.rescueFor == p || a.rescueState != 0 && a.victim == p)) return true;
            return false;
        }

        // free to drop what he is doing (not in the air, not hiding, not guarding a body)
        private bool CanRescue()
        {
            return !stowed && !Recalled && stunNormalizedTimer <= 0f && !InFlight && mood != Mood.Latch && mood != Mood.Ready && mood != Mood.Hide
                && mood != Mood.Hidden && mood != Mood.Unhide && mood != Mood.Guard;
        }

        private void LookForRescue()
        {
            if (Time.time < nextRescueLook) return;
            nextRescueLook = Time.time + 0.25f;
            if (!Plugin.JumpingSpiderRescue.Value) return;
            bool riding = mood == Mood.Latch;            // already on their head: nothing to plan, he only has to act
            if (riding ? rescueState != 0 : rescueFor != null) return;   // already on it
            if (!riding && !CanRescue())
            {
                if (Lifts.Count > 0 && Time.time >= nextRescueLog) { nextRescueLog = Time.time + 1f; Plugin.Dbg("[SKYRESCUE] not going: busy (" + mood + (stowed ? ", stowed" : "") + (Recalled ? ", recalled" : "") + ")."); }
                return;
            }
            PlayerControllerB best = null; float most = float.MinValue;
            foreach (KeyValuePair<PlayerControllerB, Lifted> kv in Lifts)
            {
                PlayerControllerB p = kv.Key;
                int snakes = SnakesOn(p);
                if (snakes == 0) continue;
                bool carried = Carried(p, kv.Value);
                if (riding)
                {
                    if (p != victim || !carried) continue;
                    rescueFor = p; rescueState = 1; downFor = 0f; nextPluck = 0f; SendMood();
                    Plugin.Dbg("[SKYRESCUE] " + p.playerUsername + " is carried off with him on their head.");
                    return;
                }
                if (!carried && snakes < RescueSnakes) continue;
                if (!isOutside || Claimed(p) || Ridden(p)) continue;
                float urgent = (carried ? 100f + p.transform.position.y - kv.Value.BaseY : 0f) + snakes;    // the highest first
                if (urgent > most) { most = urgent; best = p; }
            }
            if (best != null) StartRescue(best, SnakesOn(best), best.transform.position.y - Lifts[best].BaseY);
        }

        private void StartRescue(PlayerControllerB p, int snakes, float rise)
        {
            if (Jumping) CancelJumps("a rescue");
            if (fetchStep != FetchStep.None || SpiderFetch.Carrying(this)) FetchStop("a rescue", true);
            rescueFor = p; victim = p; watching = p; looking = null; helping = false; hopping = false; pouncing = false; prey = null; fleeUntil = 0f;
            rescueAt = Time.time; nextPlan = Time.time; plans = 0; plot = null; rescueTree = null; rescueGoal = p.transform.position; climbGoal = 0f; descending = false; highWatch = false;
            if (mood != Mood.Calm && mood != Mood.Perch && mood != Mood.Landed) SetMood(Mood.Calm);
            if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            Plugin.Dbg("[SKYRESCUE] sets off for " + p.playerUsername + ": " + snakes + " snake(s), " + rise.ToString("0.0") + " m up, " + Flat(p.transform.position, transform.position).ToString("0") + " m away.");
        }

        private void EndRescue(string why)
        {
            if (rescueFor == null && rescueState == 0) return;
            rescueFor = null; rescueState = 0; plot = null; rescueTree = null; climbGoal = 0f;
            if (Jumping) CancelJumps("the rescue is over");
            watching = null; nextMove = Time.time + 0.5f;
            Plugin.Dbg("[SKYRESCUE] over: " + why + ".");
            if (mood != Mood.Calm) SendMood();
        }

        // Host, every frame from AttackUpdate. True = the rescue has dealt with this frame.
        private bool RescueUpdate()
        {
            TrackLifts();
            LookForRescue();
            if (rescueFor == null || mood == Mood.Latch || InFlight) return false;          // flights and the ride: the usual code
            PlayerControllerB p = rescueFor;
            Lifted l;
            string stop = WhyStop(p, out l);
            if (stop != null) { EndRescue(stop); return false; }
            watching = p;
            if (TryCatch(p, l)) return true;
            if (Plotting) return false;                                                      // PlotUpdate, next
            Vector3 under; float over = HeightOver(p, out under);
            if (Time.time >= nextRescueLog)
            {
                nextRescueLog = Time.time + 1f;
                Plugin.Dbg("[SKYRESCUE] " + mood + (Jumping ? " (hopping)" : "") + ": " + SnakesOn(p) + " snake(s), they are " + over.ToString("0") + " m up, " + Vector3.Distance(transform.position, p.transform.position).ToString("0") + " m from him; tree " + (rescueTree != null) + ".");
            }
            if (mood == Mood.Perch) { PerchRescue(p, under); return true; }
            if (mood != Mood.Calm)
            {   // crouching or just landed: the queue and the usual code finish the move. Still on the way, but they drifted? plan afresh
                if (Jumping && mood == Mood.Landed && Flat(under, rescueGoal) > ReplanDrift) { CancelJumps("they drifted"); hopping = false; SetMood(Mood.Calm); nextPlan = Time.time; return true; }
                return false;
            }
            if (Jumping) return false;
            Approach(p, under);
            return true;
        }

        // why the rescue of p should stop (null = carry on); l = how high they have been carried
        private string WhyStop(PlayerControllerB p, out Lifted l)
        {
            l = null;
            if (!Fair(p)) return "the player is gone";
            if (stunNormalizedTimer > 0f) return "stunned";
            if (!Lifts.TryGetValue(p, out l)) return "they are down";
            if (Time.time - rescueAt > RescueGiveUp) return "took too long";
            if (SnakesOn(p) < RescueSnakes && !Carried(p, l) && Mathf.Abs(l.Vel.y) < 2f) return "too few snakes to lift them";
            return null;
        }

        // on the ground: toward the spot below them, or a tree there when they are too high to reach from the ground
        private void Approach(PlayerControllerB p, Vector3 under)
        {
            if (Time.time < nextPlan || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            nextPlan = Time.time + 0.3f;
            rescueTree = p.transform.position.y - transform.position.y > CatchReach - 3f ? PerchTree(under, p.transform.position.y - under.y) : null;
            rescueGoal = rescueTree != null ? rescueTree.transform.position : under;
            if (rescueTree != null && Flat(transform.position, rescueGoal) <= TrunkReach && Flat(transform.position, rescueGoal) > 2.5f)
            {
                QueueJumps(new[] { JumpStep.OnTree(rescueTree) }, RescueWhy);
                return;
            }
            if (Flat(transform.position, rescueGoal) < 3f) return;                            // underneath: he waits for them
            plotLook = plans == 0 ? PlotLook : PlotAgain;
            if (PlotRoute(rescueGoal, rescueTree)) { plans++; return; }
            Plugin.Dbg("[SKYRESCUE] no hop from here (" + LastJumps + "), he runs.");          // RescueInterval walks him there
        }

        // the best tree to climb: near where they will come down, and tall
        private static GameObject PerchTree(Vector3 under, float want)
        {
            if (!Plugin.JumpingSpiderTrees.Value) return null;
            GameObject best = null; float score = float.MaxValue;
            foreach (GameObject t in TreePerch.Trees())
            {
                if (t == null) continue;
                float flat = Flat(t.transform.position, under);
                if (flat > CatchReach * 0.8f) continue;
                float high = TrunkTop(t) - TopGapMin;
                if (high < MaxPerch) continue;
                float s = flat - Mathf.Min(high, want) * 0.7f;
                if (s < score) { score = s; best = t; }
            }
            return best;
        }

        // up a trunk: climb toward their height, leap when they are in reach, come down if they are coming down somewhere else
        private void PerchRescue(PlayerControllerB p, Vector3 under)
        {
            if (Time.time - moodAt < 0.1f) return;
            Lifted l; bool falling = Lifts.TryGetValue(p, out l) && l.Vel.y < -8f;      // falling: he stays put and lets them come
            if (rescueTree == null || !falling && Flat(under, trunkAt) > CatchReach * 1.15f)
            {
                if (Jumping) CancelJumps("they are elsewhere");
                nextPlan = Time.time; ComeDown("they will come down elsewhere"); return;
            }
            if (Jumping) CancelJumps("up the tree");
            float gy = TreeGround(trunkAt);
            climbGoal = Mathf.Min(gy + TrunkTop(rescueTree) - TopGapMin, p.transform.position.y - 2f); descending = false;
            if (transform.position.y < climbGoal - 0.8f && ScaleStep()) return;
            climbGoal = 0f;
        }

        // host: within reach? then leap on to their head (Mood.Mount aims at where the head is each frame, so a moving player is met)
        private bool TryCatch(PlayerControllerB p, Lifted l)
        {
            if (mood != Mood.Calm && mood != Mood.Landed && mood != Mood.Perch && mood != Mood.Aim) return false;
            if (!Carried(p, l) && l.Vel.y > -8f) return false;                                // still on their feet: he stays by them
            if (Time.time - rescueAt < PlotLook) return false;                                // he sizes it up first
            Vector3 head = p.transform.position + Vector3.up * 1.6f, from = transform.position;
            float now = Vector3.Distance(from, head), soon = Vector3.Distance(from, head + l.Vel * 0.3f);    // where they are, and will be
            bool falling = l.Vel.y < -8f;                                                     // coming down: a longer, quicker dive at them
            float reach = falling ? Mathf.Max(FallReach, CatchReach) : CatchReach;
            if (Mathf.Min(now, soon) > reach || now > reach + 3f) return false;
            Vector3 eye = from + (mood == Mood.Perch ? clingN * 0.6f : Vector3.up * 0.6f);
            if (Physics.Linecast(eye, head, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            if (Jumping) CancelJumps("within reach");
            plot = null; climbGoal = 0f; scaling = false; onWall = false; hopping = false; dislodged = false;
            victim = p; riderLast = p.transform.position; riderVel = l.Vel; riderOutside = p.transform.position; downFor = 0f; nextPluck = 0f;
            invited = false; stareAt = null; beamed = false;
            Vector3 seat; Quaternion r; Seat(p, out seat, out r);
            leapFrom = from; leapTo = seat;
            float len = Vector3.Distance(from, seat);
            leapDur = falling ? Mathf.Clamp(len / 40f, 0.4f, 0.65f) : Mathf.Clamp(len / 14f, 0.45f, 0.75f); leapArc = 0.5f + 0.03f * len;
            if (agent != null && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            rescueState = 1;
            SetMood(Mood.Mount);
            Plugin.Dbg("[SKYRESCUE] leaps for " + p.playerUsername + " (" + len.ToString("0.0") + " m, from " + from.ToString("F1") + ").");
            return true;
        }

        // the end of that leap (from Mounted)
        private void Caught()
        {
            PlayerControllerB p = victim;
            if (!Fair(p) || dislodged) { EndRescue("missed them"); GetOff("the player slipped away"); return; }
            latchLen = LatchSeconds; leanReady = false; watching = null;
            Lifted l; riderLast = p.transform.position; riderVel = Lifts.TryGetValue(p, out l) ? l.Vel : Vector3.zero;   // (not the jump since the leap began: that read as a fast fall)
            SetMood(Mood.Latch);
            int n = PluckSnakes(p, true);
            Vector3 g;
            Plugin.Dbg("[SKYRESCUE] caught " + p.playerUsername + " " + HeightOver(p, out g).ToString("0") + " m up, " + n + " snake(s) off, " + (Time.time - rescueAt).ToString("0.0") + " s after seeing it.");
        }

        // host, riding them (from LatchUpdate): he holds on whatever happens until they are down
        private void RescueRide()
        {
            PlayerControllerB p = victim;
            if (p == null || !p.isPlayerControlled || p.isPlayerDead || !Outdoors(p)) { EndRescue("the player is gone"); GetOff("the player is gone"); return; }
            if (Time.time >= nextPluck && SnakeOn(p)) { nextPluck = Time.time + 1f; PluckSnakes(p, true); }
            Vector3 g; float h = HeightOver(p, out g);
            if (rescueState == 1 && (h >= ChuteFrom || h >= 5f && riderVel.y < -22f))
            {
                rescueState = 2; SendMood();
                Plugin.Dbg("[SKYRESCUE] parachute: " + h.ToString("0") + " m up, falling " + (-riderVel.y).ToString("0") + " m/s.");
            }
            downFor = h < 1.5f && Mathf.Abs(riderVel.y) < 2f ? downFor + Time.deltaTime : 0f;
            if (downFor < 0.6f) return;
            EndRescue("they are down, unhurt as far as he can tell");
            GetOff("they are down");
        }

        // every game, from LateUpdate: under the parachute, the carried player's own game keeps the fall slow and harmless
        private void RescueSlow()
        {
            if (rescueState != 2 || mood != Mood.Latch || isEnemyDead) return;
            PlayerControllerB p = victim;
            if (p == null || p != GameNetworkManager.Instance.localPlayerController || p.isPlayerDead || p.thisController.isGrounded) return;
            if (Time.time >= nextRescueLog) { nextRescueLog = Time.time + 1f; Plugin.Dbg("[SKYRESCUE] slowing my own fall: fall speed " + p.fallValue.ToString("0") + ", height " + p.transform.position.y.ToString("0.0") + "."); }
            if (p.fallValue < -RescueSink) p.fallValue = Mathf.MoveTowards(p.fallValue, -RescueSink, 90f * Time.deltaTime);
            p.fallValueUncapped = -8f;          // the game's value while flying: no damage for what has been fallen so far
            p.takingFallDamage = false;
        }

        // every game: is the canopy for two up?
        private bool RescueChuting
        {
            get
            {
                Vector3 g;
                return rescueState == 2 && mood == Mood.Latch && victim != null && !victim.isPlayerDead && HeightOver(victim, out g) > 1.2f;
            }
        }

        // host, from the AI interval: no roaming during a rescue; on foot toward the spot when no hop goes there
        private bool RescueInterval()
        {
            if (rescueFor == null || mood != Mood.Calm || Jumping) return false;
            if (agent.enabled && agent.isOnNavMesh)
            {
                if (Flat(transform.position, rescueGoal) > 2.5f) { agent.speed = RescueRun; SetDestinationToPosition(rescueGoal, false); }
                else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            }
            base.DoAIInterval();
            return true;
        }

        // ---- the route ----
        // Host: work out a route toward 'goal' and start looking over it. Trunks, walls and ledges first (he springs off them), the
        // ground only if those give no route at all. 'tree': he ends up on that trunk. False: cannot start now, or nothing leads nearer.
        internal bool PlotRoute(Vector3 goal, GameObject tree = null)
        {
            if (!IsOwner || isEnemyDead || stowed || Jumping || Plotting) return false;
            if (mood != Mood.Calm && mood != Mood.Landed) { LastJumps = "busy (" + mood + ")"; return false; }
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) { LastJumps = "not on the ground"; return false; }
            JumpKinds perches = JumpKinds.Tree | (WallsOn ? JumpKinds.Wall | JumpKinds.Ledge : 0);
            List<JumpStep> route;
            PlanJumps(goal, RescueLegs, perches, out route, 4f);
            // the perches alone can stop well short of the goal: then a route with ground hops too, if that one gets nearer
            if (EndsFrom(route, goal) > PlotNear)
            {
                List<JumpStep> mixed;
                PlanJumps(goal, RescueLegs, perches | JumpKinds.Ground, out mixed, 4f);
                if (EndsFrom(mixed, goal) < EndsFrom(route, goal)) route = mixed;
            }
            if (route.Count == 0) return false;
            if (tree != null && EndsFrom(route, goal) <= TrunkReach && !route.Exists(j => j.Kind == JumpKind.Tree && j.Tree == tree)) route.Add(JumpStep.OnTree(tree));
            plot = route; plotAt = 0; plotGoal = goal;
            hopping = false; looking = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
            if (mood != Mood.Calm) SetMood(Mood.Calm);
            PlotInfo = string.Join(" > ", route.ConvertAll(j => j.ToString()).ToArray());
            LookAtPoint();
            return true;
        }

        // flat metres from where a route ends to the goal (no route: endlessly far)
        private static float EndsFrom(List<JumpStep> route, Vector3 goal) { return route.Count == 0 ? float.MaxValue : Flat(route[route.Count - 1].To, goal); }

        private void LookAtPoint()
        {
            plotPoint = plotAt < plot.Count ? plot[plotAt].To : plotGoal;
            plotUntil = Time.time + plotLook;
            Plugin.Dbg("[SKYPLOT] t=" + Time.time.ToString("0.00") + " looks at " + (plotAt < plot.Count ? "point " + (plotAt + 1) + " of " + plot.Count + " (" + plot[plotAt] + ")" : "the goal " + plotGoal.ToString("F1")));
        }

        // Host, every frame from AttackUpdate. True = he is still looking the route over.
        private bool PlotUpdate()
        {
            if (plot == null) return false;
            if (stunNormalizedTimer > 0f || mood != Mood.Calm) { plot = null; return false; }
            if (Time.time < plotUntil) return true;
            if (++plotAt <= plot.Count) { LookAtPoint(); return true; }       // each point, then the goal itself
            List<JumpStep> route = plot; plot = null;
            Plugin.Dbg("[SKYPLOT] t=" + Time.time.ToString("0.00") + " sets off");
            QueueJumps(route, RescueWhy);
            return true;
        }
    }
}
