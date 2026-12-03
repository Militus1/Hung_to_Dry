// Where jumping spiders come from in a normal game. The host puts 'JumpingSpiders' of them outside on every moon once the ship is down,
// by the outdoor AI nodes: away from the ship, apart from each other, and only where they can walk about (not on a cut-off ledge).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static partial class JumpingSpiderSpawn
    {
        private const float FromShip = 35f, Apart = 30f;
        private static int lastLevelKey = int.MinValue;
        private static bool warned;

        // Host only, from the level-generation patch.
        internal static void PlaceAll()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound sor = StartOfRound.Instance;
                if (nm == null || !nm.IsServer || sor == null || sor.currentLevel == null) return;
                int want = Plugin.JumpingSpiders.Value;
                if (want <= 0 || !sor.currentLevel.spawnEnemiesAndScrap) return;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(JumpingSpiderEntity.LibGuid))
                {
                    if (!warned) { warned = true; Plugin.Log.LogWarning("Jumping spiders need LethalLib, which is not installed: none are placed."); }
                    return;
                }
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;
                if (key == lastLevelKey) return;
                lastLevelKey = key;
                JumpingSpiderAI.ForgetTrees();
                CocoonRunner.Run(WhenDown(key, want));
            }
            catch (Exception e) { Plugin.Log.LogError("Jumping spiders failed: " + e); }
        }

        // the moon's navigation and node lists are certainly ready once the ship is down
        private static IEnumerator WhenDown(int key, int want)
        {
            float until = Time.time + 120f;
            while (StartOfRound.Instance != null && !StartOfRound.Instance.shipHasLanded && Time.time < until) yield return new WaitForSeconds(0.5f);
            yield return new WaitForSeconds(2f);
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.inShipPhase || !sor.shipHasLanded || sor.shipIsLeaving || key != lastLevelKey) yield break;
            try { Place(want); }
            catch (Exception e) { Plugin.Log.LogError("Jumping spiders failed: " + e); }
        }

        private static void Place(int want)
        {
            StartOfRound sor = StartOfRound.Instance;
            Vector3 ship = sor.elevatorTransform != null ? sor.elevatorTransform.position : Vector3.zero;
            var nodes = new List<Vector3>();
            foreach (GameObject n in GameObject.FindGameObjectsWithTag("OutsideAINode"))
            {
                NavMeshHit h;
                if (n != null && NavMesh.SamplePosition(n.transform.position, out h, 3f, NavMesh.AllAreas)) nodes.Add(h.position);
            }
            for (int i = nodes.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); Vector3 t = nodes[i]; nodes[i] = nodes[j]; nodes[j] = t; }
            var taken = new List<Vector3>();
            // first spread well apart; if the moon has too few such spots, closer together
            for (int pass = 0; pass < 2 && taken.Count < want; pass++)
                foreach (Vector3 at in nodes)
                {
                    if (taken.Count >= want) break;
                    if (Vector3.Distance(at, ship) < FromShip) continue;
                    bool close = false;
                    foreach (Vector3 q in taken) if (Vector3.Distance(q, at) < (pass == 0 ? Apart : 6f)) { close = true; break; }
                    if (close || !CanRoam(at, nodes)) continue;
                    if (!JumpingSpiderEntity.SpawnAt(at)) { Plugin.Log.LogWarning("Jumping spiders: the enemy is not registered."); return; }
                    taken.Add(at);
                    Plugin.Log.LogInfo("Jumping spider " + taken.Count + " of " + want + " placed at " + at.ToString("F1") + " (" + Vector3.Distance(at, ship).ToString("0") + " m from the ship).");
                }
            if (taken.Count < want) Plugin.Log.LogInfo("Jumping spiders: only found room for " + taken.Count + " of " + want + " (" + nodes.Count + " outdoor spots).");
        }

        // can it walk from here to a good part of the moon?
        private static bool CanRoam(Vector3 from, List<Vector3> nodes)
        {
            NavMeshPath path = new NavMeshPath();
            int tried = 0, reached = 0;
            for (int k = 0; k < 12 && nodes.Count > 1; k++)
            {
                Vector3 to = nodes[UnityEngine.Random.Range(0, nodes.Count)];
                if ((to - from).sqrMagnitude < 4f) continue;
                tried++;
                if (NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) reached++;
            }
            return tried > 0 && reached * 2 >= tried;
        }
    }
}
