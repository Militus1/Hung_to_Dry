// Her own little wander (CompanionJumper.cs). While Bob is near she does not trail his every step: she picks a spot a few metres
// from him, strolls there, looks about, and now and then comes back up to him. A spot is only taken if a straight walk to it has
// floor all the way and no wall or low ceiling (no jumping while wandering). When he gets further off, or the ship is leaving,
// she follows his path again until she has caught up. (The game's roam points, the AI nodes, are 9 to 25 m apart: too far here.)
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class CompanionJumper
    {
        private const float WanderNear = 2f, WanderFar = 6f;          // her spots are this far from him
        private const float Leash = WanderFar + 2f;                   // further than this from him: she goes after him
        private const float Stroll = 1.4f;                            // metres a second
        private const float PauseLeast = 2f, PauseMost = 6f;          // seconds at a spot
        private const float JoinChance = 0.25f, JoinFor = 5f;         // now and then, instead of another spot: up beside him for this long

        private static bool wandering;                                // the host's word: she is on her own, making for 'spot'
        private static Vector3 spot;                                  // in the frame's terms
        private static bool spotAboard;                               // other games: whether those are the ship's terms
        private static bool going, apart, catchingUp;                 // this game's: strolling; off the path; (host) after him
        private static Vector3 heading;                               // the spot this game last set off for
        private static float nextSpot, joinUntil, lookYaw;

        private static void EndWander()
        {
            wandering = false; going = false; apart = false; catchingUp = false; joinUntil = 0f; nextSpot = Time.time + PauseLeast;
            heading = Vector3.positiveInfinity;
        }

        // host: whether she is on her own just now, and where to
        private static void Decide(Transform me, Transform on, bool ridden, Vector3 at)
        {
            Vector3 to = at - me.localPosition;
            float above = to.y; to.y = 0f;
            // gone off (or up or down to another floor): after him, and stay with it until she is there
            if (to.magnitude > Leash || above < -1.5f || above > 5f) catchingUp = true;
            else if (catchingUp && !walking && to.magnitude < Keep + Again) catchingUp = false;
            bool was = wandering;
            wandering = !(catchingUp || ridden || BobTooCold() || StartOfRound.Instance.shipIsLeaving || Time.time < joinUntil);
            if (wandering != was) nextSend = 0f;                     // tell the others at once
            if (!wandering) return;
            if (!was) { spot = me.localPosition; Pause(me); return; }
            if (going || Time.time < nextSpot) return;
            if (Random.value < JoinChance) joinUntil = Time.time + JoinFor;
            else if (PickSpot(me, on, at)) nextSend = 0f;
            Pause(me);                                               // (nowhere to go, a cramped spot: she looks another way)
        }

        // every game. True: she is on her own this frame; false: follow him
        private static bool Wander(Transform me, Transform on, bool ridden, Vector3 at)
        {
            if (Net.IsHost) Decide(me, on, ridden, at);
            // (a spot in the ship's terms means nothing to a game that has her outside, and the other way round)
            if (!wandering || (!Net.IsHost && spotAboard != (on != null)))
            {
                if (apart)
                {
                    apart = false; going = false; heading = Vector3.positiveInfinity;
                    // a straight way to him: take it (her path may be used up while he sits still). If not, his path from the
                    // newest point she can walk to; no such point: beside him, rather than through whatever is between
                    Vector3 ground, toHim = at - me.localPosition; toHim.y = 0f;
                    if (Reachable(me, on, at, out ground)) { trail.Clear(); trail.Add(ground, toHim.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toHim) : me.localRotation); }
                    else if (trail.Count > 0 && !trail.SkipTo(p => Reachable(me, on, p, out _))) { me.localPosition = Beside(on, at, me.localRotation); trail.Clear(); }
                }
                return false;
            }
            apart = true; walking = false; held = false;
            if (spot != heading)
            {
                heading = spot; going = true;
                // another game's spot with no straight way to it from where she is here: she is put there
                if (!Net.IsHost && !Reachable(me, on, spot, out _)) me.localPosition = spot;
            }
            if (!going)
            {
                me.localRotation = Quaternion.RotateTowards(me.localRotation, Quaternion.Euler(0f, lookYaw, 0f), 90f * Time.deltaTime);
                return true;
            }
            Vector3 way = spot - me.localPosition; way.y = 0f;
            if (way.magnitude > 0.1f)
            {
                me.localPosition = Vector3.MoveTowards(me.localPosition, me.localPosition + way, Stroll * Time.deltaTime);
                me.localRotation = Quaternion.Slerp(me.localRotation, Quaternion.LookRotation(way), 8f * Time.deltaTime);
                Stick(me, on);
            }
            else { going = false; Pause(me); }
            return true;
        }

        private static void Pause(Transform me)
        {
            nextSpot = Time.time + Random.Range(PauseLeast, PauseMost);
            lookYaw = me.localEulerAngles.y + Random.Range(-120f, 120f);
        }

        private static bool PickSpot(Transform me, Transform on, Vector3 at)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 local = at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(WanderNear, WanderFar);
                local.y = me.localPosition.y;
                Vector3 off = local - me.localPosition;
                Vector3 ground;
                if (off.magnitude < 0.5f || InAPlayer(on, local) || !Reachable(me, on, local, out ground)) continue;
                Vector3 world = InWorld(on, local);
                if (!FloorBy(world + (world - me.position).normalized * Overhang)) continue;   // not right on an edge
                if (CompanyNav.Barred(InWorld(on, ground))) continue;   // the Company: not by the counter, not under the yard
                spot = ground;                                        // the floor itself, so that nobody is put above it
                return true;
            }
            return false;
        }

        private static bool InAPlayer(Transform on, Vector3 local)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Present(p)) continue;
                if (TooNear(local, InFrame(on, p.transform.position), PlayerTall, PlayerGap)) return true;
            }
            return false;
        }

        // only the question: 'local' is a copy, so nothing is moved
        private static bool TooNear(Vector3 local, Vector3 foot, float tall, float gap) { return CompanionTrail.KeepOff(ref local, foot, tall, gap, Vector3.forward); }

        // a straight walk from where she is: floor under every step of it, nothing in the way at her feet or her back
        private static bool Reachable(Transform me, Transform on, Vector3 local, out Vector3 ground)
        {
            ground = local;
            Vector3 from = me.position, to = InWorld(on, local), last = from;
            Vector3 low = Vector3.up * 0.25f, high = Vector3.up * Tall(on);
            Vector3 flat = to - from; flat.y = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(flat.magnitude / 0.4f));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
                RaycastHit floor;
                if (!FloorBeside(new Vector3(p.x, last.y, p.z), out floor)) return false;
                if (Blocked(last + low, floor.point + low) || Blocked(last + high, floor.point + high)) return false;
                last = floor.point;
            }
            ground = InFrame(on, last);
            return Mathf.Abs(last.y - to.y) <= StepDown;
        }
    }
}
