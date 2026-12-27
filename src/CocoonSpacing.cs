// Cocoon spacing for decoration bodies (Arachnophilia's nest bodies, or any other mod's body that is not a player's).
// The game wraps and hangs a carried body right where the spider stands once it is within 7 m of its home node, so every
// decoration ends up in the same spot, overlapping. Before the wrap starts, if a cocoon already hangs within Spacing of the
// spider, it first walks to the nearest free spot that is still within 7 m of home, then the game wraps and hangs as usual.
// Player bodies are left to HangHeight's own carry rules.
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class CocoonSpacingPatch
    {
        private const float HomeReach = 6.5f, MaxWalkSeconds = 6f;
        private static readonly float[] Rings = { 3.2f, 4.5f, 6f };

        private class Walk { public DeadBodyInfo Body; public Vector3 To; public float Until; public bool Done; }
        private static readonly ConditionalWeakTable<SandSpiderAI, Walk> Walks = new ConditionalWeakTable<SandSpiderAI, Walk>();

        // Returns false (skips the game's interval) only while walking the spider to a free spot.
        private static bool Prefix(SandSpiderAI __instance)
        {
            try
            {
                SandSpiderAI s = __instance;
                if (!s.IsOwner || s.isEnemyDead || s.currentBehaviourStateIndex != 1 || s.lookingForWallPosition) return true;
                DeadBodyInfo held = s.currentlyHeldBody;
                if (held == null || s.spoolingPlayerBody || s.turnBodyIntoWebCoroutine != null || s.homeNode == null) return true;
                if (PlainSpider.Is(s) || HangHeight.IsPlayersBody(held)) return true;
                if (Vector3.Distance(s.transform.position, s.homeNode.position) > 7f) return true;

                Walk w = Walks.GetOrCreateValue(s);
                if (w.Body != held) { w.Body = held; w.Done = false; w.Until = 0f; }
                if (w.Done) return true;

                if (w.Until == 0f)
                {
                    DeadBodyInfo[] bodies = Object.FindObjectsOfType<DeadBodyInfo>();
                    Vector3 spot;
                    // it can hang right here, or there is nowhere better to go
                    if (HangWallReachPatch.Free(s.transform.position, bodies, held) || !FindSpot(s, bodies, held, out spot)) { w.Done = true; return true; }
                    w.To = spot;
                    w.Until = Time.time + MaxWalkSeconds;
                    if (s.patrolHomeBase != null && s.patrolHomeBase.inProgress) s.StopSearch(s.patrolHomeBase);
                    Plugin.Log.LogInfo("Spider: a cocoon already hangs here; it moves " + Vector3.Distance(s.transform.position, spot).ToString("0.0") + " m to hang this one beside it.");
                }

                if (Time.time > w.Until || Vector3.Distance(s.transform.position, w.To) < 0.8f) { w.Done = true; return true; }
                s.SetDestinationToPosition(w.To);
                if (s.agent != null && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(w.To);
                s.SyncPositionToClients();
                return false;
            }
            catch (System.Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // Nearest reachable floor point, within HomeReach of home, with no cocoon within the spacing.
        private static bool FindSpot(SandSpiderAI s, DeadBodyInfo[] bodies, DeadBodyInfo held, out Vector3 spot)
        {
            spot = Vector3.zero;
            NavMeshPath path = new NavMeshPath();
            foreach (float r in Rings)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector3 p = s.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(p, out hit, 1f, NavMesh.AllAreas)) continue;
                    if (Vector3.Distance(hit.position, s.homeNode.position) > HomeReach) continue;
                    if (!HangWallReachPatch.Free(hit.position, bodies, held)) continue;
                    if (s.agent == null || !s.agent.isOnNavMesh || !s.agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    spot = hit.position;
                    return true;
                }
            return false;
        }
    }
}
