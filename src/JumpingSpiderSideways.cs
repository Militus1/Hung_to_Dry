// Leaps at any angle: sideways, or backwards. Most leaps face the way they go. A leap can instead keep the spider's eyes on
// something (a mine about to go off, a meteor coming down, an earth leviathan, a player it is sizing up): the host sets the facing
// just before the leap (FaceWhileLeaping), and it goes out with the mood message as one more number at the end (older builds stop
// reading before it and draw the leap facing forward, as before). Every game turns the body to that facing during the flight and
// leans the body and legs the way it goes (JumpingSpiderLife.cs, JumpingSpiderLegs.cs: AirDir).
//
// Skitter hops: an annoyed jumper sometimes side-steps once or twice, a short low hop across the player's front, before it rears up;
// and one that stops for a look at a player now and then hops a step to the side, watching them.
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.SkitterChance 1'
        internal static bool FaceDangers = true;          // dodges (mines, meteors, earth leviathan) keep facing the danger
        internal static float SkitterChance = 0.5f;       // annoyed: chance of a side-step before each rear-up
        internal static int SkitterMax = 2;               // side-steps at most, each time it is annoyed
        internal static float LookSkitter = 0.3f;         // stopping for a look at a player: chance of one side-step
        internal static float SkitterMin = 1.4f, SkitterFar = 2.6f;   // how far a side-step goes
        internal static float FaceTurn = 900f;            // degrees per second the body turns to the facing in the air

        private float faceNext = float.NaN;               // the facing (yaw, degrees) for the next leap; NaN = the way it goes
        private float leapFace = float.NaN;               // the facing of the leap under way (sent with the mood)
        private int skitters; private Mood skitterBack = Mood.Calm; private Vector3 skitterTo; private float skitterLookAt;

        // Host: the next leap (the next SetMood into a flight) keeps the spider facing 'at'.
        private void FaceWhileLeaping(Vector3 at)
        {
            Vector3 d = at - transform.position; d.y = 0f;
            faceNext = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d, Vector3.up).eulerAngles.y : float.NaN;
        }

        // SetMood: a new flight takes the facing set for it (or none); anything else drops one set and not used
        private void TakeFacing(Mood m)
        {
            if (Flying(m)) leapFace = (m == Mood.Hop || m == Mood.Air || m == Mood.Drop) ? faceNext : float.NaN;   // (climbs, mounts and pounces keep their own facing)
            faceNext = float.NaN;
        }

        // Every game, each frame of a flight: turn to the facing (quickly, from where it was), or face the way it goes as always.
        // The take-off pose (on a wall, trunk, hull or ceiling: tipped or upside down) is blended out over TakeOffBlend, not dropped at once.
        internal static float TakeOffBlend = 0.15f;
        private float flightOf = -1f; private Quaternion takeOff, upright;
        private void FlightTurn()
        {
            if (flightOf != moodAt) { flightOf = moodAt; takeOff = transform.rotation; upright = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); }
            if (!float.IsNaN(leapFace))
                upright = Quaternion.RotateTowards(upright, Quaternion.Euler(0f, leapFace, 0f), FaceTurn * Time.deltaTime);
            else
            {
                Vector3 go = leapTo - leapFrom; go.y = 0f;
                if (go.sqrMagnitude > 0.01f) upright = Quaternion.LookRotation(go, Vector3.up);
            }
            float k = TakeOffBlend > 0f ? Mathf.Clamp01((Time.time - moodAt) / TakeOffBlend) : 1f;
            transform.rotation = k < 1f ? Quaternion.Slerp(takeOff, upright, k * k * (3f - 2f * k)) : upright;
        }

        // the way the leap goes, in the body's own terms: x = right, y = forward (0,1 = straight ahead)
        private Vector2 AirDir()
        {
            if (!InFlight) return new Vector2(0f, 1f);
            Vector3 go = leapTo - leapFrom; go.y = 0f;
            if (go.sqrMagnitude < 0.01f) return new Vector2(0f, 1f);
            Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * go.normalized;
            return new Vector2(l.x, l.z);
        }

        // Host: a short, low hop to one side of 'watch', facing it. False if neither side has room.
        private bool SideHop(Vector3 watch, Mood back)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || stunNormalizedTimer > 0f) return false;
            Vector3 from = transform.position, to = watch - from; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return false;
            Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
            float first = Random.value < 0.5f ? 1f : -1f;
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? first : -first, len = Random.Range(SkitterMin, SkitterFar);
                NavMeshHit h, hit;
                if (!NavMesh.SamplePosition(from + side * s * len, out h, 1f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(h.position.y - from.y) > 1.2f || Flat(h.position, from) < SkitterMin * 0.7f) continue;
                if (NavMesh.Raycast(from, h.position, out hit, NavMesh.AllAreas)) continue;       // a wall or an edge in between
                if (StowWeather.Wet(h.position) || AvoidAt(h.position)) continue;
                float d = Vector3.Distance(from, h.position);
                if (!ArcClear(from, h.position, 0.35f + 0.1f * d)) continue;
                leapFrom = from; leapTo = h.position;
                leapDur = Mathf.Clamp(d / LeapSpeed, 0.3f, 0.5f); leapArc = 0.35f + 0.1f * d;
                hopping = true; skitterBack = back; skitterTo = leapTo; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); agent.enabled = false;
                FaceWhileLeaping(watch);
                SetMood(Mood.Hop);
                Plugin.Dbg("Jumping Spider: side-steps " + d.ToString("0.0") + " m " + (s > 0f ? "right" : "left") + ", watching " + (back == Mood.Annoyed ? "the player who hit it" : "a player") + ".");
                return true;
            }
            return false;
        }

        // Host, from the annoyed loop, when it is about to rear up: maybe a side-step first. True = it is hopping.
        private bool MaybeSkitter(GameNetcodeStuff.PlayerControllerB p)
        {
            if (mood != Mood.Annoyed || p == null || skitters >= SkitterMax || Random.value >= SkitterChance) return false;
            skitters++;
            return SideHop(p.transform.position, Mood.Annoyed);
        }

        // Host, from the calm part of the update: stopped for a look at a player, now and then a side-step. True = it is hopping.
        private bool LookSkitterUpdate()
        {
            if (looking == null) { skitterLookAt = 0f; return false; }
            if (skitterLookAt == 0f) { skitterLookAt = Random.value < LookSkitter ? Time.time + Random.Range(0.4f, 1.2f) : -1f; return false; }
            if (skitterLookAt < 0f || Time.time < skitterLookAt) return false;
            skitterLookAt = -1f;
            return SideHop(looking.transform.position, Mood.Calm);
        }

        // Host, landed from a hop: back to what it was doing before a side-step. True = handled.
        private bool SkitterLanded()
        {
            Mood back = skitterBack; skitterBack = Mood.Calm;
            if (back == Mood.Calm || (leapTo - skitterTo).sqrMagnitude > 0.01f) return false;     // (another leap took over from the side-step)
            hopping = false;
            if (back == Mood.Annoyed && Fair(victim)) { watching = victim; nextTry = Time.time + 0.3f; SetMood(Mood.Annoyed); return true; }
            nextMove = Time.time + 0.8f; SetMood(Mood.Calm);
            return true;
        }
    }
}
