// A tarantula charges while the medic has a patient on his head (Militus's order): 1) he leaps away with them, again and again while it
// is still on them; 2) a wild jumper near by steps in and wards it off while he carries on; 3) with nowhere left to leap he puts them
// down behind him and fights (JumperTarantulaFight.cs), and takes them up again after. He never fights with them on his head.
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host
        internal static float FleeRange = 10f;      // m: a tarantula after the patient this near sets him leaping
        internal static float FleeGain = 2.5f;      // m: a leap must put this much more ground between them
        internal static float FleeRest = 0.35f;     // s: on his feet between two leaps
        internal static float WardRange = 15f;      // m: a wild jumper this near him steps in
        internal static float CornerMost = 3f;      // s: cornered this long with no fight starting, he carries on with them
        internal static float CornerRest = 5f;      // s: and does not stop for it again this long (he still leaps if he can)
        private float medicCornerSince, medicCornerOff;

        internal static float AvoidLeap = 9f;       // m: carrying, a big monster this near makes him leap away
        internal static float AvoidWait = 18f;      // m: and one this near, between him and where he is going, makes him wait
        internal static float AvoidMost = 20f;      // s: of leaping and waiting over monsters, then he goes on all the same (it may never move)
        internal static int AvoidLeaps = 4;         // or this many leaps from them
        internal static float AvoidRest = 30f;      // s: and does not mind them again this long, so the patient gets there
        private float medicAvoidSince, medicAvoidSeen = -99f, medicAvoidOff; private int medicAvoidLeapt;

        private float nextFleeLeap, medicCorneredUntil;
        private static readonly float[] fleeTurns = { 0f, 35f, -35f, 70f, -70f, 105f, -105f };
        private static readonly float[] fleeFar = { 8f, 6f, 4.5f };

        // host, from MedicCarrying with them on his head: true = the tarantula has this frame
        private bool MedicFlee(PlayerControllerB p, Vector3 goal)
        {
            TarantulaAI t = SpiderFight.Charging(p, transform.position, FleeRange);
            // asked for a few seconds, not only while it is this near him: one leap takes him out of FleeRange, and the first time he
            // asks it may not be out of its burrow yet
            if (t != null) { fleeWardFrom = t; fleeWardUntil = Time.time + WardAskFor; }
            if (fleeWardFrom != null && Time.time < fleeWardUntil && fleeWardFrom.After(p)) CallWard(fleeWardFrom, p);
            if (t == null) return false;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (Time.time < nextFleeLeap) return Time.time < medicCorneredUntil;   // (cornered: he stays facing it)
            medicBest = float.MaxValue; medicBestAt = Time.time;          // getting away is not getting stuck
            Vector3 spot;
            if (FleeSpot(SpiderFight.At(t), goal, out spot)) { FleeLeap(spot); return true; }
            // cornered. With fights switched off, or another jumper already on its way, he just carries on
            if (!SpiderFight.Enabled || SpiderFight.Of(t) != null || Time.time < medicCornerOff) return false;
            if (Time.time >= medicCorneredUntil) { medicCornerSince = Time.time; Plugin.Log.LogInfo("[HTD-FLEE] " + SpiderPet.Name + " is cornered at " + transform.position.ToString("F1") + ": he will put " + p.playerUsername + " down and fight."); }
            // no fight came of it (something bars it): never stand there while it has them
            if (Time.time - medicCornerSince > CornerMost)
            {
                medicCorneredUntil = 0f; medicCornerOff = Time.time + CornerRest; nextFleeLeap = Time.time + 0.5f;
                Plugin.Log.LogInfo("[HTD-FLEE] no fight started: " + SpiderPet.Name + " carries on with them.");
                return false;
            }
            medicCorneredUntil = Time.time + 1.5f;                        // FightLook may start the fight while this stands
            nextFleeLeap = Time.time + 0.5f;                              // (looking for a way out costs paths: twice a second)
            Vector3 face = SpiderFight.At(t) - transform.position; face.y = 0f;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face);   // so they end up behind him
            moveTowardsDestination = false; hasGoal = false; agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
            return true;
        }

        // host: a monster has taken them off him (the fox's tongue, a grab): he lets go and stays put, and fetches them if they get free
        private void MedicSnatched(PlayerControllerB p)
        {
            if (medicHolding) { medicHolding = false; medicPace = 0f; MedicSend(); Plugin.Log.LogInfo("[HTD-FLEE] " + p.playerUsername + " is taken off " + SpiderPet.Name + ": he lets go."); }
            medicOnHead = false; medicBest = float.MaxValue; medicBestAt = Time.time;
            MedicHalt();
        }

        private void MedicHalt()
        {
            moveTowardsDestination = false; hasGoal = false;
            if (agent != null && agent.enabled) { agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath(); }
        }

        // the ones he keeps them from: everything he hides from (JumpingSpiderHide.cs), and what else would have them off his head
        private static bool SnatchRisk(EnemyAI e)
        {
            return e != null && !e.isEnemyDead && (IsThreat(e) || e is BaboonBirdAI || e is SandSpiderAI || e is TarantulaAI || e is OgreSpiderAI);
        }

        // host, carrying on his head: true = a monster has this frame
        private bool MedicAvoid(Vector3 goal)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || RoundManager.Instance == null || Time.time < medicAvoidOff) return false;
            Vector3 me = transform.position, way = goal - me; way.y = 0f;
            EnemyAI near = null, ahead = null; float nd = AvoidLeap, ad = AvoidWait;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!SnatchRisk(e) || e.isOutside != isOutside || Mathf.Abs(e.transform.position.y - me.y) > 6f) continue;
                Vector3 to = e.transform.position - me; to.y = 0f;
                float d = to.magnitude;
                if (d < nd) { nd = d; near = e; }
                // between him and where he is going: within 50 degrees of that way, and no further off than the goal
                if (d < ad && d < way.magnitude && Vector3.Angle(way, to) < 50f) { ad = d; ahead = e; }
            }
            if (near == null && ahead == null) return false;
            // one brush with monsters lasts until none has troubled him for 10 s, and it is capped: a sitting one must not keep him to and fro
            if (Time.time - medicAvoidSeen > 10f) { medicAvoidSince = Time.time; medicAvoidLeapt = 0; }
            medicAvoidSeen = Time.time;
            if (Time.time - medicAvoidSince > AvoidMost || medicAvoidLeapt >= AvoidLeaps)
            {
                medicAvoidOff = Time.time + AvoidRest; medicAvoidSeen = -99f;
                Plugin.Log.LogInfo("[HTD-FLEE] " + SpiderPet.Name + " has kept clear long enough (" + medicAvoidLeapt + " leaps): he carries on with them.");
                return false;
            }
            if (near != null)
            {
                if (Time.time < nextFleeLeap) return false;
                Vector3 spot;
                if (FleeSpot(near.transform.position, goal, out spot)) { medicBest = float.MaxValue; medicBestAt = Time.time; FleeLeap(spot); medicAvoidLeapt++; return true; }
                nextFleeLeap = Time.time + 0.5f;
                return false;                                               // nowhere to leap: keeping on is the best left
            }
            if (hasGoal) Plugin.Log.LogInfo("[HTD-FLEE] " + SpiderPet.Name + " waits: a " + ahead.GetType().Name + " is " + ad.ToString("0") + " m ahead.");
            medicBest = float.MaxValue; medicBestAt = Time.time;
            if (medicPace > 0f) { medicPace = 0f; MedicSend(); }
            MedicHalt();
            return true;
        }

        // host: the best place to leap to: further from the tarantula, and by preference nearer where he is taking them
        private bool FleeSpot(Vector3 threat, Vector3 goal, out Vector3 spot)
        {
            spot = Vector3.zero;
            Vector3 me = transform.position, away = me - threat; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            float now = Flat(me, threat), left = RouteLeft(me, goal), best = float.MinValue;
            NavMeshPath path = new NavMeshPath();
            foreach (float far in fleeFar)
                foreach (float turn in fleeTurns)
                {
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(me + Quaternion.Euler(0f, turn, 0f) * away * far, out h, 1.5f, NavMesh.AllAreas)) continue;
                    Vector3 to = h.position;
                    float gain = Flat(to, threat) - now;
                    if (gain < FleeGain || Mathf.Abs(to.y - me.y) > 2.5f) continue;
                    if (StowWeather.Wet(to) || AvoidAt(to) || Shrouds.Near(to) || !FlightClear(me, to, FleeArc(me, to))) continue;
                    // only somewhere walking also reaches: never a roof, a ledge or the far side of a wall he cannot carry on from
                    if (!NavMesh.CalculatePath(me, to, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float score = gain + 0.5f * (left - RouteLeft(to, goal));
                    if (score > best) { best = score; spot = to; }
                }
            return best > float.MinValue;
        }

        private static float FleeArc(Vector3 from, Vector3 to) { return 0.6f + 0.09f * Vector3.Distance(from, to); }

        private void FleeLeap(Vector3 to)
        {
            Vector3 from = transform.position;
            boardStep = 0; boardAloft = false; LeaveGround();             // lands through MedicLeapLanded, back into the carry
            agent.enabled = false;
            leapFrom = from; leapTo = to; leapArc = FleeArc(from, to);
            leapDur = Mathf.Clamp(Vector3.Distance(from, to) / 9f, 0.45f, 0.9f);
            SetMood(Mood.Hop);
            nextFleeLeap = Time.time + leapDur + FleeRest;                // (SetMood has applied JumpSpeed to leapDur)
            Plugin.Log.LogInfo("[HTD-FLEE] " + SpiderPet.Name + " leaps away with them: " + from.ToString("F1") + " to " + to.ToString("F1") + ".");
        }

        private const float WardAskFor = 5f;        // s
        private TarantulaAI fleeWardFrom; private float fleeWardUntil, nextFleeWardLog;

        // host: one wild jumper near by takes the tarantula on, if one is free to
        private void CallWard(TarantulaAI t, PlayerControllerB p)
        {
            if (!SpiderFight.Enabled || SpiderFight.Of(t) != null) return;
            foreach (JumpingSpiderAI j in All.Values)
                if (j != null && j != this && Vector3.Distance(j.transform.position, transform.position) <= WardRange && j.WardOff(t, p)) return;
            if (Time.time < nextFleeWardLog) return;
            nextFleeWardLog = Time.time + 2f;
            string near = "";
            foreach (JumpingSpiderAI j in All.Values)
                if (j != null && j != this && Vector3.Distance(j.transform.position, transform.position) <= WardRange)
                    near += " [mood " + j.mood + ", helper " + (j.medicBoss != null) + ", settled " + j.Settled + ", just fought it " + SpiderFight.Apart(j, t) + "]";
            Plugin.Dbg("[HTD-FLEE] no wild jumper can ward it off yet (it is out of its burrow " + t.OutOfBurrow + "):" + (near.Length > 0 ? near : " none near."));
        }
    }
}
