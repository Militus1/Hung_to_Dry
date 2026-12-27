// The game walks a bunker spider's visible body along its own path from the body, heading for the path's second point
// (SandSpiderAI.CalculateSpiderPathToPosition). Where that leads over a step between two pieces of walkable floor, or lists a
// point twice, the body never gets on: the point is one it already stands on or has gone past, and halfway over the step no
// path is found at all, so the game puts the body back on the edge. It then stays there for good while the spider itself walks
// on; while carrying, the victim hung wherever the spider stood. Here the body heads for the first point it has not reached
// yet, and halfway over a step it is left to finish it.
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.CalculateSpiderPathToPosition))]
    internal static class SpiderStepFix
    {
        private const float At = 0.05f;    // this close to a point = standing on it
        private const float Beside = 0.35f; // this close to the next stretch of the path, level-wise, = on that stretch

        private const float Off = 0.35f;   // further than this from any walkable floor = halfway over a step
        private const float Step = 1.2f;   // a step's height; anything bigger is left to the game

        // halfway over a step: keep walking to the point already chosen (the game would put the body back on the edge)
        private static bool Prefix(SandSpiderAI __instance)
        {
            SandSpiderAI s = __instance;
            if (PlainSpider.Is(s)) return true;
            Vector3 body = s.meshContainer.position, to = s.meshContainerTarget;
            if ((to - body).sqrMagnitude <= At * At || Mathf.Abs(to.y - body.y) > Step || (to - body).sqrMagnitude > 100f) return true;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(body, out hit, Off, s.agent.areaMask)) return true;
            // only between two floors close by: a body far from any floor is lost, and the game has to fetch it
            return !(NavMesh.SamplePosition(body, out hit, 3f, s.agent.areaMask) && Mathf.Abs(hit.position.y - body.y) <= Step);
        }

        private static void Postfix(SandSpiderAI __instance, bool __runOriginal)
        {
            SandSpiderAI s = __instance;
            if (!__runOriginal || PlainSpider.Is(s) || s.path1 == null) return;
            Vector3[] corners = s.path1.corners;
            if (corners.Length < 3) return;
            Vector3 body = s.meshContainer.position;
            int i = 1;
            while (i < corners.Length - 1 && Reached(body, corners[i], corners[i + 1])) i++;
            if (i == 1) return; // the game's own choice stands
            s.meshContainerTarget = corners[i];
            if (!s.overrideSpiderLookRotation) s.SetSpiderLookAtPosition(corners[i]);
        }

        // the body stands on this point, or is already on its way from it to the next one (measured on the flat: a step drops)
        private static bool Reached(Vector3 body, Vector3 point, Vector3 next)
        {
            if ((body - point).sqrMagnitude <= At * At) return true;
            Vector3 way = next - point, gone = body - point;
            if (Mathf.Abs(gone.y) > 1f) return false;
            way.y = 0f; gone.y = 0f;
            float length = way.magnitude;
            if (length < 0.01f) return false;
            float along = Vector3.Dot(gone, way) / length;
            if (along <= At || along > length) return false;
            return (gone - way * (along / length)).sqrMagnitude <= Beside * Beside;
        }
    }
}
