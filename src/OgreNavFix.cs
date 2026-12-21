// The ogre-faced spider hangs from a doorway top or a dark corner (off the navmesh) and never walks (agent speed 0).
// Vanilla EnemyAI.Update calls SetClientCalculatingAI(true) every frame, which sets agent.enabled = true every frame. On an agent that sits off the
// navmesh Unity then tries to create the agent again each time and logs "Failed to create agent because it is not close enough to the NavMesh"
// (confirmed 21 Dec by stack trace: 17 to 35 warnings per spawn, plus one when the spider is created). The agent is left off in the prefab
// (OgreSpiderEntity.Register) and this keeps the game from switching it on again; the rest of the call (the flag) is kept.
using HarmonyLib;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.SetClientCalculatingAI))]
    internal static class OgreNavFixPatch
    {
        private static bool Prefix(EnemyAI __instance, bool enable)
        {
            if (!(__instance is OgreSpiderAI)) return true;
            __instance.isClientCalculatingAI = enable;
            return false;
        }
    }
}
