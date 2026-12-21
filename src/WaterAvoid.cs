using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // The game's own water. Only DEEP water is the "Water" NavMesh area (land-only enemies keep off it); a shallow pond or a lake's edge is ordinary
    // walkable ground inside a water volume (a QuicksandTrigger with isWater), so a jumping spider waded straight through it. These volumes are
    // what the player's swim check uses. A spot is wet when it is inside one and more than StowWeather.DeepWater below its surface.
    internal static class WildWater
    {
        private static readonly List<Collider> volumes = new List<Collider>();
        private static float refreshAt;
        internal const float RouteDepth = 0.05f;   // a route or goal with more than this much water over it is refused (a wade-out starts at DeepWater)

        private static void Refresh()
        {
            if (Time.time < refreshAt) return;
            refreshAt = Time.time + 10f;
            volumes.Clear();
            foreach (QuicksandTrigger q in Object.FindObjectsOfType<QuicksandTrigger>())
            {
                if (!q.isWater) continue;
                Collider c = q.GetComponent<Collider>();
                if (c != null) volumes.Add(c);
            }
        }

        internal static bool Wet(Vector3 p) { return Wet(p, StowWeather.DeepWater); }

        // wet = this much water or more over the spot
        internal static bool Wet(Vector3 p, float depth)
        {
            Refresh();
            for (int i = 0; i < volumes.Count; i++)
            {
                Collider c = volumes[i];
                if (c == null || !c.enabled) continue;
                Bounds b = c.bounds;
                if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z && p.y > b.min.y && b.max.y - p.y > depth) return true;
            }
            return false;
        }

        // is any stretch of this route wet? (a point every half metre along its corners)
        internal static bool RouteWet(NavMeshPath path)
        {
            Vector3[] c = path.corners;
            if (c.Length < 2) return false;
            Vector3 start = c[0];
            for (int i = 1; i < c.Length; i++)
            {
                float len = Vector3.Distance(c[i - 1], c[i]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len * 2f));
                for (int k = 1; k <= steps; k++)
                {
                    Vector3 p = Vector3.Lerp(c[i - 1], c[i], k / (float)steps);
                    if (NavMesh.SamplePosition(p, out NavMeshHit g, 2f, NavMesh.AllAreas)) p = g.position;     // corners are far apart: take the ground height at each sample
                    if ((p - start).sqrMagnitude > 1f && Wet(p, RouteDepth)) return true;   // the first metre is let off: it may stand at the water's edge already
                }
            }
            return false;
        }

        // the jumping spider this patch looks after, or null when it is not one or is not walking on the NavMesh
        internal static JumpingSpiderAI WalkingSpider(EnemyAI enemy)
        {
            JumpingSpiderAI s = enemy as JumpingSpiderAI;
            if (s == null || s.agent == null || !s.agent.enabled || !s.agent.isOnNavMesh) return null;
            return s;
        }

        // is the ground one and two metres ahead, in this direction, wet? The height is the NavMesh's there, not the walker's own: a bank slopes down into the water
        internal static bool AheadWet(Vector3 from, Vector3 dir)
        {
            for (float d = 1f; d <= 2f; d += 1f)
            {
                Vector3 p = from + dir * d;
                if (NavMesh.SamplePosition(p, out NavMeshHit h, 2.5f, NavMesh.AllAreas)) p = h.position;
                if (Wet(p, RouteDepth)) return true;
            }
            return false;
        }

        // the nearest walkable dry spot to walk to when standing in water; zero when none is found within 30 m
        internal static Vector3 DryGround(Vector3 from)
        {
            for (float r = 2f; r <= 30f; r += 2f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    Vector3 at = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (NavMesh.SamplePosition(at, out NavMeshHit h, 3f, NavMesh.AllAreas) && !Wet(h.position)) return h.position;
                }
            return Vector3.zero;
        }
    }

    // every walk of a jumping spider goes through SetDestinationToPosition: refuse a goal or a route in water, and when it is already in water
    // walk out of it first
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.SetDestinationToPosition))]
    internal static class WaterWalkPatch
    {
        internal static bool Diag = false;   // [HTD-WATER] log lines; the test hooks (WaterDiagTest.cs) log regardless
        private static readonly NavMeshPath path = new NavMeshPath();
        private static readonly Dictionary<int, KeyValuePair<Vector3, float>> lastVeto = new Dictionary<int, KeyValuePair<Vector3, float>>();
        private static readonly Dictionary<int, KeyValuePair<Vector3, float>> lastExit = new Dictionary<int, KeyValuePair<Vector3, float>>();

        static bool Prefix(EnemyAI __instance, ref Vector3 position, ref bool __result)
        {
            try
            {
                JumpingSpiderAI s = WildWater.WalkingSpider(__instance);
                if (s == null) return true;
                int id = s.GetInstanceID();
                Vector3 here = s.transform.position;
                if (WildWater.Wet(here))
                {
                    if (!lastExit.TryGetValue(id, out KeyValuePair<Vector3, float> e) || Time.time > e.Value + 2f)   // the exit is re-picked at most every 2 s
                    {
                        e = new KeyValuePair<Vector3, float>(WildWater.DryGround(here), Time.time);
                        lastExit[id] = e;
                    }
                    if (e.Key != Vector3.zero) position = e.Key;
                    if (Diag) Plugin.Log.LogInfo("[HTD-WATER] wet at " + here.ToString("F1") + ": walks out to " + e.Key.ToString("F1") + " " + s.TestMoodName);
                    return true;
                }
                if (lastVeto.TryGetValue(id, out KeyValuePair<Vector3, float> v) && Time.time < v.Value && (v.Key - position).sqrMagnitude < 4f)
                {
                    __result = false;   // the same goal was refused moments ago
                    return false;
                }
                bool wet = WildWater.Wet(position, WildWater.RouteDepth) || (NavMesh.CalculatePath(here, position, s.agent.areaMask, path) && WildWater.RouteWet(path));
                if (!wet) return true;
                lastVeto[id] = new KeyValuePair<Vector3, float>(position, Time.time + 1.5f);
                if (Diag) Plugin.Log.LogInfo("[HTD-WATER] refused a walk from " + here.ToString("F1") + " to " + position.ToString("F1") + " " + s.TestMoodName);
                s.agent.ResetPath();
                __result = false;
                return false;
            }
            catch (System.Exception ex) { Plugin.WarnThrottled("waterwalk", "Water walk check failed: " + ex.Message); return true; }
        }
    }

    // two safety nets that do not depend on who set the destination, checked every few frames for each jumping spider on its own feet:
    //  - walking toward water (the ground one or two metres ahead on its route is wet): it stops at the edge
    //  - standing in water with nothing to do (spawned or landed there): it walks out, checked once a second
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.SyncPositionToClients))]
    internal static class WaterWadeOutPatch
    {
        private static readonly Dictionary<int, float> next = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> nextAhead = new Dictionary<int, float>();

        static void Postfix(EnemyAI __instance)
        {
            try
            {
                JumpingSpiderAI s = WildWater.WalkingSpider(__instance);
                if (s == null || !s.Settled) return;
                int id = s.GetInstanceID();
                Vector3 here = s.transform.position;
                bool inWater = WildWater.Wet(here);
                if (!inWater && s.agent.hasPath && (!nextAhead.TryGetValue(id, out float aheadAt) || Time.time >= aheadAt))
                {
                    nextAhead[id] = Time.time + 0.1f;
                    Vector3 way = s.agent.steeringTarget - here; way.y = 0f;
                    if (way.sqrMagnitude > 0.01f && WildWater.AheadWet(here, way.normalized))
                    {
                        if (WaterWalkPatch.Diag) Plugin.Log.LogInfo("[HTD-WATER] stopped at the water's edge " + here.ToString("F1") + " " + s.TestMoodName);
                        s.agent.ResetPath();
                        return;
                    }
                }
                if (next.TryGetValue(id, out float checkAt) && Time.time < checkAt) return;
                next[id] = Time.time + 1f;
                if (!inWater || (s.agent.hasPath && s.agent.remainingDistance > 1f)) return;     // dry, or already on its way somewhere
                s.SetDestinationToPosition(here, false);                                         // the walk patch turns this into "walk to dry ground"
            }
            catch (System.Exception ex) { Plugin.WarnThrottled("waterwade", "Water wade-out failed: " + ex.Message); }
        }
    }
}
