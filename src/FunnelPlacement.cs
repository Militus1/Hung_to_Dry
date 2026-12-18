// Where the funnel web spiders go (host only, once per level, from the level-generated postfix beside TrapdoorMinimum.PlaceAll).
// It scans the facility's AI nodes for flat, clear stretches of wall that can hold a nest (FunnelWebSpiderAI: a tunnel stub Depth deep,
// Width wide, Height tall, with a free zone in front) away from entrances, doorways, bad rooms and other funnels, then spawns
// FunnelWebsPerMoon spiders there. The spawn position is the middle of the nest's front plane and the rotation is "out into the room",
// which the network spawn carries to every game (FunnelWebSpiderAI.Start reads them). Log tag [FUNNEL]; the summary counts why spots were
// rejected and how thick the wall behind each candidate is (stage 1: measuring whether a hole IN the wall (variant A) would ever fit).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class FunnelPlacement
    {
        private struct Spot { public Vector3 Wall, Front, Fwd; public float Thick; }

        private static int lastKey = int.MinValue;
        internal static void RoundOver() { lastKey = int.MinValue; }

        internal const float MinApart = 12f;       // between two funnels
        internal const float EntranceBuffer = 8f;  // from a main or fire exit
        internal const float DoorBuffer = 4f;      // from a doorway
        private const int MaxNodes = 500;

        private static void Reject(Dictionary<string, int> why, string key)
        {
            int n; why.TryGetValue(key, out n); why[key] = n + 1;
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); T t = list[i]; list[i] = list[j]; list[j] = t; }
        }

        internal static void PlaceAll()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound sor = StartOfRound.Instance;
                if (nm == null || !nm.IsServer || sor == null || sor.currentLevel == null) return;
                if (!FunnelEntity.Enabled) return;
                int want = Plugin.FunnelWebsPerMoon.Value;
                if (want <= 0) return;
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;   // the level message reaches the host twice: place once per level
                if (key == lastKey) return;
                lastKey = key;
                if (!sor.currentLevel.spawnEnemiesAndScrap) { Plugin.Log.LogInfo("[FUNNEL] none on " + sor.currentLevel.PlanetName + " (no monsters there)."); return; }
                RoundManager rm = RoundManager.Instance;
                GameObject[] nodes = rm != null ? rm.insideAINodes : null;
                if (nodes == null || nodes.Length == 0) { Plugin.Log.LogInfo("[FUNNEL] no facility on " + sor.currentLevel.PlanetName + " (no inside AI nodes)."); return; }

                List<Spot> cands = Scan(nodes);
                Shuffle(cands);
                List<Vector3> taken = new List<Vector3>();
                foreach (FunnelWebSpiderAI a in FunnelWebSpiderAI.All.Values) if (a != null && !a.isEnemyDead) taken.Add(a.Home);
                int placed = 0;
                foreach (Spot s in cands)
                {
                    if (taken.Count >= want) break;
                    bool far = true;
                    foreach (Vector3 t in taken) if ((t - s.Front).sqrMagnitude < MinApart * MinApart) { far = false; break; }
                    if (!far) continue;
                    GameObject go = UnityEngine.Object.Instantiate(FunnelEntity.Type.enemyPrefab, s.Front, Quaternion.LookRotation(s.Fwd, Vector3.up));
                    Unity.Netcode.NetworkObject no = go.GetComponent<Unity.Netcode.NetworkObject>();
                    if (no == null) { UnityEngine.Object.Destroy(go); break; }
                    no.Spawn(true);
                    FunnelWebSpiderAI ai = go.GetComponent<FunnelWebSpiderAI>();
                    if (ai != null)
                    {
                        ai.removedPowerLevel = true;   // never added to the moon's enemy power, so its death must not take any off
                        if (rm.SpawnedEnemies != null) rm.SpawnedEnemies.Add(ai);
                    }
                    taken.Add(s.Front); placed++;
                    Plugin.Log.LogInfo("[FUNNEL] funnel web " + taken.Count + " of " + want + " placed at " + s.Front.ToString("F1") + " facing " + s.Fwd.ToString("F2")
                        + "; wall behind it is " + (s.Thick >= 8f ? "over 8" : s.Thick.ToString("0.0")) + " m thick.");
                }
                Stats.Placed("funnel_web", true, placed);
                Stats.Placed("funnel_web", false, want - placed);
                if (placed == 0) Plugin.Log.LogInfo("[FUNNEL] no free wall spot found (" + cands.Count + " candidates, " + want + " wanted).");
            }
            catch (Exception e) { Plugin.Log.LogError("[FUNNEL] placement failed: " + e); }
        }

        private static List<Spot> Scan(GameObject[] nodes)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            List<Spot> found = new List<Spot>();
            Dictionary<string, int> why = new Dictionary<string, int>();
            List<GameObject> pool = new List<GameObject>(nodes);
            Shuffle(pool);
            if (pool.Count > MaxNodes) pool.RemoveRange(MaxNodes, pool.Count - MaxNodes);
            EntranceTeleport[] exits = UnityEngine.Object.FindObjectsOfType<EntranceTeleport>();
            int walls = 0, thick = 0;
            foreach (GameObject n in pool)
            {
                if (n == null) continue;
                RaycastHit fl;
                if (!Physics.Raycast(n.transform.position + Vector3.up * 0.5f, Vector3.down, out fl, 3f, mask, QueryTriggerInteraction.Ignore)) { Reject(why, "node has no floor"); continue; }
                float floorY = fl.point.y;
                Vector3 o = new Vector3(n.transform.position.x, floorY + 1f, n.transform.position.z);
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward;
                    RaycastHit hit;
                    if (!Physics.Raycast(o, dir, out hit, 6f, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.normal.y) > 0.2f) { Reject(why, "not a wall"); continue; }
                    Vector3 nrm = hit.normal; nrm.y = 0f; nrm.Normalize();
                    if (Vector3.Angle(nrm, -dir) > 35f) { Reject(why, "wall at an angle"); continue; }
                    walls++;
                    Vector3 w = hit.point; w.y = floorY;
                    string bad = Judge(w, nrm, floorY, mask, exits);
                    if (bad != null) { Reject(why, bad); continue; }
                    Spot sp;
                    if (!MakeSpot(w, nrm, floorY, mask, out sp, why)) continue;
                    bool dup = false;
                    foreach (Spot f in found) if ((f.Front - sp.Front).sqrMagnitude < 2.5f * 2.5f) { dup = true; break; }
                    if (dup) { Reject(why, "next to another candidate"); continue; }
                    found.Add(sp);
                    if (sp.Thick >= 1.5f) thick++;
                }
            }
            string summary = "";
            foreach (KeyValuePair<string, int> kv in why) summary += kv.Key + "=" + kv.Value + ", ";
            Plugin.Log.LogInfo("[FUNNEL] scanned " + pool.Count + " of " + nodes.Length + " facility nodes: " + walls + " wall hits, " + found.Count + " candidate spots ("
                + thick + " with a wall 1.5 m or thicker behind). Rejected: " + (summary.Length > 0 ? summary : "none") + ".");
            return found;
        }

        // Wall checks that need only the wall point: flat over the nest's width, clear volume, away from exits and doorways, not a bad room.
        private static string Judge(Vector3 w, Vector3 nrm, float floorY, int mask, EntranceTeleport[] exits)
        {
            Vector3 t = Vector3.Cross(Vector3.up, nrm);
            float half = FunnelWebSpiderAI.Width * 0.5f;
            foreach (float off in new float[] { -half, half })
                foreach (float y in new float[] { 0.5f, 2.0f })
                {
                    Vector3 from = w + nrm * 0.5f + t * off; from.y = floorY + y;
                    RaycastHit h;
                    if (!Physics.Raycast(from, -nrm, out h, 0.9f, mask, QueryTriggerInteraction.Ignore) || h.distance < 0.38f || h.distance > 0.62f) return "wall not flat over the nest's width";
                }
            float len = FunnelWebSpiderAI.Depth + 1.0f - 0.05f;
            Vector3 mid = w + nrm * (0.05f + len * 0.5f); mid.y = floorY + 1.35f;
            if (Physics.CheckBox(mid, new Vector3(half + 0.1f, 1.1f, len * 0.5f), Quaternion.LookRotation(nrm, Vector3.up), mask, QueryTriggerInteraction.Ignore)) return "something in the way";
            foreach (EntranceTeleport e in exits)
                if (e != null && (e.transform.position - w).sqrMagnitude < EntranceBuffer * EntranceBuffer) return "near an entrance";
            Vector3 front = w + nrm * FunnelWebSpiderAI.Depth;
            if (NestRooms.DoorDistance(front) < DoorBuffer) return "near a doorway";
            string room = NestRooms.WhyBad(front);
            if (room != null) return "bad room (" + room + ")";
            return null;
        }

        private static bool MakeSpot(Vector3 w, Vector3 nrm, float floorY, int mask, out Spot spot, Dictionary<string, int> why)
        {
            spot = default(Spot);
            Vector3 front = w + nrm * FunnelWebSpiderAI.Depth;
            RaycastHit fl;
            if (!Physics.Raycast(front + Vector3.up * 1f, Vector3.down, out fl, 2.5f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(fl.point.y - floorY) > 0.3f || fl.normal.y < 0.9f)
            { Reject(why, "uneven floor in front"); return false; }
            NavMeshHit nh;
            if (!NavMesh.SamplePosition(fl.point, out nh, 0.4f, NavMesh.AllAreas)) { Reject(why, "no navmesh at the front plane"); return false; }
            RaycastHit th;
            float thickness = Physics.Raycast(w - nrm * 0.05f + Vector3.up, -nrm, out th, 8f, mask, QueryTriggerInteraction.Ignore) ? th.distance : 8f;
            spot = new Spot { Wall = w, Front = nh.position, Fwd = nrm, Thick = thickness };
            return true;
        }
    }
}
