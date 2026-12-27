using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // The tarantula's side of the fight with a jumping spider (JumperTarantulaFight.cs): what the fight asks about it, and how it moves
    // and looks while the fight has it. Position and facing go to the other games with its movement message as usual.
    public partial class TarantulaAI
    {
        private const float OutOfMouth = 4f, StepOutTo = 5f;    // m from home: clear of its own mound; where it steps out to when the pet comes for its catch
        private const float FightSpeedUp = 14f, FaceQuick = 10f;

        private bool InFight { get { return SpiderFight.InView(this); } }     // every game
        // owner: the fight moves it, so its own hunting waits
        private bool FightHasIt { get { SpiderFight.Bout b = SpiderFight.Of(this); return b != null && (b.P >= SpiderFight.Phase.Square || b.Turned); } }

        // Out where a jumper can meet it: not sitting in its burrow, and not aboard the ship (a fight moves it on the navmesh, and the ship has none).
        internal bool OutOfBurrow { get { return !boarded && sitW <= 0.05f && !(Now == State.Lurk && FlatSqrFromHome() < HomeWithin * HomeWithin); } }
        internal bool Busy { get { return prey != null || Phase != Attack.None || Retreating; } }
        internal bool Holds(PlayerControllerB p) { return p != null && prey == p; }
        internal PlayerControllerB Mouthed { get { return carrying ? prey : null; } }   // the one in its mouth
        internal bool After(PlayerControllerB p) { return p != null && target == p && (Now == State.Hunt || Phase != Attack.None); }
        internal bool ClearOfMouth { get { return den == null || FlatSqrFromHome() > OutOfMouth * OutOfMouth; } }

        // Owner: nothing of its own hunt carries on.
        internal void FightTakeOver()
        {
            SetPhase(Attack.None);
            CancelFeel();
            target = null; targetPlayer = null; dayCharge = false; hasGoal = false; moveTowardsDestination = false;
            if (agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
        }

        // Owner, the pet arriving: whatever it has bitten it lets go of, and it turns to the pet.
        internal void FightTurnOnPet()
        {
            if (prey != null) LetGo(SpiderPet.Name + " is at it");
            FightTakeOver();
        }

        // Owner, every frame, instead of its own walking. True = the fight has it.
        private bool FightMove(float dt)
        {
            SpiderFight.NipOverdue(this);
            if (!FightHasIt) return false;
            SpiderFight.Bout b = SpiderFight.Of(this);
            if (Time.time - b.Ticked > 1f) { SpiderFight.End(b, "the jumper stopped fighting"); return false; }
            Vector3 here = transform.position, to = b.J.transform.position - here; to.y = 0f;
            Vector3 goal = here; float pace = 0f; NavMeshHit h;
            agent.speed = 0f; agent.velocity = Vector3.zero;
            switch (b.P)
            {
                case SpiderFight.Phase.Run:
                    // it let go of its catch in the mouth of its burrow: out into the open first
                    FaceTo(to, dt);
                    if (den != null && !ClearOfMouth) { Vector3 outward = MouthAxis; outward.y = 0f; goal = home + outward.normalized * StepOutTo; pace = SpiderFight.StepSpeed; }
                    break;
                case SpiderFight.Phase.Square:
                    FaceTo(to, dt);
                    if (to.magnitude > SpiderFight.LungeMost && NavMesh.SamplePosition(b.J.transform.position - to.normalized * (SpiderFight.LungeMost - 1.5f), out h, 3f, NavMesh.AllAreas)) { goal = h.position; pace = SpiderFight.StepSpeed; }
                    break;
                case SpiderFight.Phase.Coil:
                    FaceTo(to, dt);
                    break;
                case SpiderFight.Phase.Lunge:
                    LungeFrame(b);
                    break;
                case SpiderFight.Phase.Apart:
                    // backing off: it keeps facing the way it did
                    if (NavMesh.SamplePosition(here + (to.sqrMagnitude > 0.01f ? -to.normalized : -transform.forward) * 4f, out h, 3f, NavMesh.AllAreas)) { goal = h.position; pace = SpiderFight.BackSpeed; }
                    break;
            }
            Vector3 way = goal - here; way.y = 0f;
            if (stunNormalizedTimer > 0f || way.sqrMagnitude < 0.04f) pace = 0f;
            speedNow = Mathf.MoveTowards(speedNow, pace, FightSpeedUp * dt);
            if (speedNow > 0f && way.sqrMagnitude > 0.0001f) agent.Move(way.normalized * (speedNow * dt));
            return true;
        }

        private void FaceTo(Vector3 way, float dt)
        {
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way, Vector3.up), dt * FaceQuick);
        }

        private void LungeFrame(SpiderFight.Bout b)
        {
            Vector3 dir = b.To - b.From; dir.y = 0f;
            Vector3 ground;
            SpiderFight.LungePoint(b.From, b.To, Mathf.Clamp01((Time.time - b.At) / Mathf.Max(0.05f, b.Dur)), out ground);
            NavMeshHit nh;
            if (NavMesh.SamplePosition(ground, out nh, 3f, NavMesh.AllAreas) && Mathf.Abs(nh.position.y - ground.y) < 1.5f) agent.Warp(nh.position);
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}
