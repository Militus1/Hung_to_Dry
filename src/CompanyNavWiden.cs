using System;
using System.Collections.Generic;
using HarmonyLib;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SpiderCocoon
{
    // GordionOverhaul (optional) moves the Company's wall and counter further back. NavMeshInCompanyRedux rebakes its NavMesh only
    // inside a fixed box, sized for the vanilla yard, so the new floor would be left out. While that yard is there, the box is
    // stretched to reach past the counter, before Redux's rebake (1 s after the moon loads). If the host has the rebake switched off,
    // Redux never reads the box again and nothing changes.
    internal static class CompanyNavWiden
    {
        private const float Margin = 12f;         // how far past the counter the box reaches
        private const float NodeSpacing = 5f;
        private static int doneScene;             // the Company scene already looked at
        private static float oldMinX, newMinX, atZ;
        private static float nextTry;              // when to look for walk points again if none could be made
        private static readonly List<GameObject> nodes = new List<GameObject>();

        internal static void Tick(StartOfRound s)
        {
            if (s.currentLevel == null || s.currentLevel.sceneName != "CompanyBuilding") return;
            Scene scene = SceneManager.GetSceneByName("CompanyBuilding");
            if (!scene.isLoaded || scene.handle == doneScene) return;
            doneScene = scene.handle;             // every mod's sceneLoaded has run by now
            nodes.Clear();                        // the last visit's went with its scene
            newMinX = oldMinX = 0f;
            nextTry = 0f;
            if (GameObject.Find("GordionYard") == null) return;
            DepositItemsDesk desk = UnityEngine.Object.FindObjectOfType<DepositItemsDesk>();
            if (desk == null) return;
            Vector3 counter = desk.deskObjectsContainer.transform.position;
            foreach (NavMeshSurface surface in UnityEngine.Object.FindObjectsOfType<NavMeshSurface>())
            {
                if (surface.collectObjects != CollectObjects.Volume || !surface.name.StartsWith("CompanyBuildingNavMesh")) continue;
                Vector3 local = surface.transform.InverseTransformPoint(counter);
                Vector3 min = surface.center - surface.size / 2f, max = surface.center + surface.size / 2f;
                float before = surface.transform.TransformPoint(min).x;
                min.x = Mathf.Min(min.x, local.x - Margin); max.x = Mathf.Max(max.x, local.x + Margin);
                min.z = Mathf.Min(min.z, local.z - Margin); max.z = Mathf.Max(max.z, local.z + Margin);
                surface.center = (min + max) / 2f;
                surface.size = max - min;
                oldMinX = before; newMinX = surface.transform.TransformPoint(min).x; atZ = counter.z;
                Plugin.Log.LogInfo("[GORDNAV] GordionOverhaul's yard: Company NavMesh box now reaches x " + newMinX.ToString("F1") + " (was " + before.ToString("F1") + "), counter at " + counter.ToString("F1") + ".");
            }
        }

        // Bob's places to wander to on the added floor (Redux's are all in the vanilla yard). Untagged, so only he has them.
        internal static void AddWanderPoints(JumpingSpiderAI bob)
        {
            if (!CompanyNav.AtCompany(StartOfRound.Instance) || newMinX >= oldMinX - 1f || bob.allAINodes == null || bob.agent == null || !bob.agent.enabled || !bob.agent.isOnNavMesh) return;
            if (nodes.Count == 0 && Time.time >= nextTry) { nextTry = Time.time + 5f; MakeNodes(bob); }
            if (nodes.Count == 0 || Array.IndexOf(bob.allAINodes, nodes[0]) >= 0) return;
            var all = new List<GameObject>(bob.allAINodes);
            all.AddRange(nodes);
            bob.allAINodes = all.ToArray();
        }

        private static void MakeNodes(JumpingSpiderAI bob)
        {
            DepositItemsDesk desk = UnityEngine.Object.FindObjectOfType<DepositItemsDesk>();
            if (desk == null) return;
            Vector3 counter = desk.deskObjectsContainer.transform.position;
            NavMeshPath path = new NavMeshPath();
            NavMeshHit hit;
            for (float x = newMinX; x < oldMinX; x += NodeSpacing)
                for (float z = atZ - 30f; z <= atZ + 30f; z += NodeSpacing)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, bob.transform.position.y, z), out hit, 2f, bob.agent.areaMask)) continue;
                    if (CompanyNav.Barred(hit.position)) continue;
                    if (new Vector2(hit.position.x - counter.x, hit.position.z - counter.z).magnitude < CompanyNav.DeskKeepOut + 1f) continue;
                    if (!NavMesh.CalculatePath(bob.transform.position, hit.position, bob.agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    GameObject node = new GameObject("HungToDry_CompanyNode");
                    SceneManager.MoveGameObjectToScene(node, SceneManager.GetSceneByName("CompanyBuilding"));
                    node.transform.position = hit.position;
                    nodes.Add(node);
                }
            if (nodes.Count > 0) Plugin.Log.LogInfo("[GORDNAV] " + nodes.Count + " walk points on the added floor.");
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "Update")]
    internal static class CompanyNavWidenPatch
    {
        internal static void Postfix(StartOfRound __instance)
        {
            try { CompanyNavWiden.Tick(__instance); }
            catch (Exception e) { Plugin.WarnThrottled("gordwide", "[GORDNAV] widening failed (" + e.Message + ")"); }
        }
    }

    [HarmonyPatch(typeof(JumpingSpiderAI), "DoAIInterval")]
    internal static class CompanyNavWanderPatch
    {
        internal static void Prefix(JumpingSpiderAI __instance) { CompanyNavWiden.AddWanderPoints(__instance); }
    }
}
