// The named spider and roaming locust swarms (the game's DocileLocustBeesAI). It spots one outside, trots closer and leaps through it
// like a playful pounce: the swarm scatters for a few seconds, then gathers again. Now and then it comes out with a locust in its mouth
// and eats it (a single locust is only a particle in the game, so the one it holds is a little model of ours). The host decides
// everything; the other games see the leap and the eating through the mood messages, the scatter through the game's own swarm state,
// and get one message of ours for the locust in the mouth.
using System;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.LocustCatchChance 1'
        internal static float LocustNotice = 18f;                          // how far off it notices a swarm
        internal static float LocustRestMin = 45f, LocustRestMax = 90f;    // seconds between two leaps
        internal static float LocustCatchChance = 0.35f, LocustEatSeconds = 4f, LocustFills = 8f;
        private const float LocustLeapFrom = 7f, LocustPast = 5f, LocustScatterFor = 4f, LocustChaseFor = 8f, LocustThrough = 2.5f;
        internal const string LocustName = "HungToDry.JumpingSpiderLocust";

        // host: the swarm it is after, and the leap through it
        private DocileLocustBeesAI swarm;
        private float locustAt, nextSwarmLook, swarmSince;
        private bool throughSwarm, scattered, gotLocust;
        // every game: the locust in its mouth
        private GameObject locust;
        private float locustUntil;

        // host: the swarm kept scattered for a moment (there is one named spider, so one swarm)
        private static DocileLocustBeesAI apart;
        private static float apartUntil;
        internal static bool HeldApart(DocileLocustBeesAI s) { return s == apart && Time.time < apartUntil && !s.daytimeEnemyLeaving; }

        private static bool Together(DocileLocustBeesAI s)
        {
            return s != null && !s.isEnemyDead && !s.daytimeEnemyLeaving && s.currentBehaviourStateIndex == 0;
        }

        // Host, every frame while calm. True = it is after a swarm (no ordinary hops meanwhile).
        private bool LookForLocusts()
        {
            if (swarm == null) return SpotSwarm();
            if (Recalled || stunNormalizedTimer > 0f || !Together(swarm) || Time.time - swarmSince > LocustChaseFor) { LeaveSwarm(); return false; }
            Vector3 at = swarm.transform.position;
            if (Flat(at, transform.position) <= LocustLeapFrom) LeapThrough(at);
            return true;
        }

        private bool SpotSwarm()
        {
            if (Time.time < nextSwarmLook || Time.time < locustAt || LightGameOn) return false;
            nextSwarmLook = Time.time + 1f;
            if (!isOutside || !SpiderPet.Is(this) || Recalled || Time.time < fleeUntil || watching != null || looking != null || stunNormalizedTimer > 0f) return false;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                DocileLocustBeesAI s = e as DocileLocustBeesAI;
                if (!Together(s) || Flat(s.transform.position, transform.position) > LocustNotice || Mathf.Abs(s.transform.position.y - transform.position.y) > 4f) continue;
                swarm = s; swarmSince = Time.time; hopping = false;
                Plugin.Dbg("Jumping Spider: spots a locust swarm " + Flat(s.transform.position, transform.position).ToString("0.0") + " m away.");
                return true;
            }
            return false;
        }

        private void LeaveSwarm()
        {
            swarm = null; nextMove = 0f;
            locustAt = Time.time + 10f;
        }

        // one leg of the jump queue, landing on the far side of the swarm
        private void LeapThrough(Vector3 at)
        {
            Vector3 dir = at - transform.position; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.25f ? dir.normalized : transform.forward;
            Vector3 far = Ground(at + dir * LocustPast, 4f);
            DocileLocustBeesAI s = swarm;
            throughSwarm = true; scattered = false; gotLocust = false;
            if (!QueueJumps(new[] { JumpStep.Ground(far) }, "through a locust swarm", AfterSwarm))
            {
                Plugin.Dbg("Jumping Spider: cannot leap through the swarm (" + LastJumps + ").");
                throughSwarm = false; LeaveSwarm();
                return;
            }
            swarm = s;      // a queue this one replaced may have ended in AfterSwarm, which clears it: keep the target for the flight
        }

        // in the air (a Hop): scatter them as it goes through, and see whether it gets one
        private void SwarmFlight(Vector3 at, float t)
        {
            if (scattered || swarm == null || (Flat(at, swarm.transform.position) > LocustThrough && t < 0.6f)) return;
            scattered = true;
            apart = swarm; apartUntil = Time.time + LocustScatterFor;
            swarm.SwitchToBehaviourState(1);
            Plugin.Dbg("Jumping Spider: leaps through the locusts, they scatter.");
            if (!Plugin.JumpingSpiderPrey.Value || UnityEngine.Random.value >= LocustCatchChance) return;
            gotLocust = true;
            Feed(LocustFills);
            float time = (1f - t) * leapDur + LandTime + LocustEatSeconds;
            HoldLocust(time);
            TellLocust(time);
            Plugin.Dbg("Jumping Spider: catches a locust.");
        }

        // the leg is down, or was cut short
        private void AfterSwarm(JumpingSpiderAI spider, bool landed)
        {
            throughSwarm = false; swarm = null;
            locustAt = Time.time + UnityEngine.Random.Range(LocustRestMin, LocustRestMax);
            if (!landed || !gotLocust) return;
            hopping = false; nextMove = Time.time + 0.8f;
            eatFor = LocustEatSeconds;
            SetMood(Mood.Eat);
            Plugin.Dbg("Jumping Spider: eats the locust.");
        }

        // from the AI interval, while closing in
        private bool LocustInterval()
        {
            if (mood != Mood.Calm || swarm == null) return false;
            watching = null; agent.speed = 4f;
            SetDestinationToPosition(Ground(swarm.transform.position, 6f), false);
            base.DoAIInterval();
            return true;
        }

        private void TellLocust(float time)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(time);
                    nm.CustomMessagingManager.SendNamedMessageToAll(LocustName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: could not tell the others about the locust: " + e.Message); }
        }

        internal static void OnLocust(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; float time;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out time);
                JumpingSpiderAI a;
                if (All.TryGetValue(id, out a) && a != null && !a.IsOwner) a.HoldLocust(Mathf.Clamp(time, 0.5f, 30f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider locust message failed: " + e.Message); }
        }

        private void HoldLocust(float time)
        {
            locustUntil = Time.time + time;
            if (locust != null) return;
            Material m = HatModels.Solid(); Mesh lm = HatModels.Locust();
            if (m == null || lm == null) return;
            locust = new GameObject("HungToDry_locust");
            locust.AddComponent<MeshFilter>().sharedMesh = lm;
            locust.AddComponent<MeshRenderer>().sharedMaterial = m;
            locust.transform.localScale = Vector3.one * 1.3f;      // big enough to make out in its fangs
            locust.transform.SetParent(transform, true);       // goes when the spider goes; its size stays its own
        }

        // every game, from CarryDraw: crosswise in the fangs, legs still kicking
        private void LocustDraw()
        {
            if (locust == null) return;
            Transform b = Jaw();
            if (isEnemyDead || b == null || Time.time >= locustUntil) { Destroy(locust); locust = null; return; }
            locust.transform.position = b.TransformPoint(new Vector3(0f, -GripDown, GripAhead));
            locust.transform.rotation = b.rotation * Quaternion.Euler(0f, GripYaw, Mathf.Sin(Time.time * 23f) * 9f);
        }
    }

    // while the leap has them scattered, the swarm does not gather again (the game would at once: it only stays apart while a player is near)
    [HarmonyPatch(typeof(DocileLocustBeesAI), nameof(DocileLocustBeesAI.DoAIInterval))]
    internal static class LocustScatterPatch
    {
        private static bool Prefix(DocileLocustBeesAI __instance)
        {
            if (!JumpingSpiderAI.HeldApart(__instance)) return true;
            __instance.SyncPositionToClients();      // the one thing of the interval the others still need
            return false;
        }
    }
}
