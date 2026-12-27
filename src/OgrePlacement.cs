// Where the ogre-faced spiders go (host only, once per level, from the level-generated postfix beside FunnelPlacement.PlaceAll).
// Two kinds of spot, taken in turn: above a doorway (on the ceiling just in front of the frame, not in the opening) and dark ceiling
// corners (a ceiling point above walkable floor near a wall with no light close by). Every spot needs a ceiling/lintel MinHeight-MaxHeight above the
// floor, walkable floor under it, and distance from entrances and other ogre spiders. Log tag [OGRE].
using System;
using System.Collections.Generic;
using DunGen;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class OgrePlacement
    {
        internal struct Spot
        {
            public Vector3 Anchor; public Vector3 Facing; public bool Door;
            public float Yaw { get { return Quaternion.LookRotation(Facing, Vector3.up).eulerAngles.y; } }
        }

        // the level's solid geometry (walls, floors, ceilings), or everything before a round has started
        internal static int Mask() { return StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : ~0; }

        // every doorway top and dark corner found this level (host): the places a roaming spider hides at
        internal static readonly List<Spot> Known = new List<Spot>();

        private static int lastKey = int.MinValue;
        internal static void RoundOver() { lastKey = int.MinValue; Known.Clear(); OgreHeat.Reset(); }

        internal const float MinApart = 10f, EntranceBuffer = 8f, DarkRadius = 7f;
        internal const float MinHeight = 2.8f, MaxHeight = 5.2f;
        private const int MaxNodes = 500;

        private static void Reject(Dictionary<string, int> why, string key) { int n; why.TryGetValue(key, out n); why[key] = n + 1; }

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
                if (!OgreSpiderEntity.Enabled) return;
                int want = Plugin.OgreSpidersPerMoon.Value;
                if (want <= 0) return;
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;   // the level message reaches the host twice: place once per level
                if (key == lastKey) return;
                lastKey = key;
                if (!sor.currentLevel.spawnEnemiesAndScrap) { Plugin.Log.LogInfo("[OGRE] none on " + sor.currentLevel.PlanetName + " (no monsters there)."); return; }
                RoundManager rm = RoundManager.Instance;
                GameObject[] nodes = rm != null ? rm.insideAINodes : null;
                if (nodes == null || nodes.Length == 0) { Plugin.Log.LogInfo("[OGRE] no facility on " + sor.currentLevel.PlanetName + " (no inside AI nodes)."); return; }

                Dictionary<string, int> why = new Dictionary<string, int>();
                int mask = sor.collidersAndRoomMaskAndDefault;
                EntranceTeleport[] exits = UnityEngine.Object.FindObjectsOfType<EntranceTeleport>();
                List<Spot> doors = ScanDoors(mask, exits, why);
                List<Spot> corners = ScanCorners(nodes, mask, exits, why);
                Known.Clear(); Known.AddRange(doors); Known.AddRange(corners);
                Shuffle(doors); Shuffle(corners);
                string summary = "";
                foreach (KeyValuePair<string, int> kv in why) summary += kv.Key + "=" + kv.Value + ", ";
                Plugin.Log.LogInfo("[OGRE] candidates: " + doors.Count + " doorway tops, " + corners.Count + " dark corners. Rejected: "
                    + (summary.Length > 0 ? summary : "none") + ".");

                List<Vector3> taken = new List<Vector3>();
                foreach (OgreSpiderAI a in OgreSpiderAI.All.Values) if (a != null && !a.isEnemyDead) taken.Add(a.Anchor);
                int placed = 0; int di = 0, ci = 0; bool doorTurn = true;
                while (placed < want && (di < doors.Count || ci < corners.Count))
                {
                    Spot s;
                    if ((doorTurn && di < doors.Count) || ci >= corners.Count) s = doors[di++];
                    else s = corners[ci++];
                    doorTurn = !doorTurn;
                    if (!FarFromAll(taken, s.Anchor)) continue;
                    GameObject go = UnityEngine.Object.Instantiate(OgreSpiderEntity.Type.enemyPrefab, s.Anchor, Quaternion.LookRotation(s.Facing, Vector3.up));
                    Unity.Netcode.NetworkObject no = go.GetComponent<Unity.Netcode.NetworkObject>();
                    if (no == null) { UnityEngine.Object.Destroy(go); break; }
                    no.Spawn(true);
                    OgreSpiderAI ai = go.GetComponent<OgreSpiderAI>();
                    if (ai != null)
                    {
                        ai.removedPowerLevel = true;   // never added to the moon's enemy power, so its death must not take any off
                        if (rm.SpawnedEnemies != null) rm.SpawnedEnemies.Add(ai);
                    }
                    taken.Add(s.Anchor); placed++;
                    Plugin.Log.LogInfo("[OGRE] ogre-faced spider " + placed + " of " + want + " placed " + (s.Door ? "over a doorway" : "in a dark corner") + " at " + s.Anchor.ToString("F1") + ".");
                }
                Stats.Placed("ogre_spider", true, placed);
                Stats.Placed("ogre_spider", false, want - placed);
                if (placed == 0) Plugin.Log.LogInfo("[OGRE] no spot found (" + doors.Count + " doors, " + corners.Count + " corners, " + want + " wanted).");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E011] [OGRE] placement failed: " + e); }
        }

        private static bool FarFromAll(List<Vector3> taken, Vector3 anchor)
        {
            foreach (Vector3 t in taken) if ((t - anchor).sqrMagnitude < MinApart * MinApart) return false;
            return true;
        }

        // Host: fill Known (doorway tops and dark corners) when no placement ran this level, e.g. a spider spawned by another mod.
        internal static void EnsureKnown()
        {
            if (Known.Count > 0) return;
            RoundManager rm = RoundManager.Instance; StartOfRound sor = StartOfRound.Instance;
            if (rm == null || sor == null || rm.insideAINodes == null || rm.insideAINodes.Length == 0) return;
            int mask = sor.collidersAndRoomMaskAndDefault;
            EntranceTeleport[] exits = UnityEngine.Object.FindObjectsOfType<EntranceTeleport>();
            Dictionary<string, int> why = new Dictionary<string, int>();
            Known.AddRange(ScanDoors(mask, exits, why));
            Known.AddRange(ScanCorners(rm.insideAINodes, mask, exits, why));
        }

        // the ceiling point above a floor point if it is a sensible hanging height, else false
        internal static bool CeilingPoint(Vector3 floorPoint, out Vector3 anchor)
        {
            anchor = floorPoint;
            Vector3 top;
            float h = CeilingAbove(floorPoint, Mask(), out top);
            if (h < MinHeight || h > MaxHeight + 1f) return false;
            anchor = new Vector3(floorPoint.x, top.y - 0.05f, floorPoint.z);
            return true;
        }

        // the known spot nearest to a point (no path check: the spider is moved there)
        internal static bool Nearest(Vector3 from, List<Vector3> avoid, out Spot found)
        {
            found = default(Spot); float best = float.MaxValue;
            foreach (Spot s in Known)
            {
                float d = (s.Anchor - from).sqrMagnitude;
                if (d < best && FarFromAll(avoid, s.Anchor)) { best = d; found = s; }
            }
            return best < float.MaxValue;
        }

        // A hiding place for a roaming spider: another doorway top or dark corner 6-45 m away on the same floor, clear of other ogre spiders,
        // with nothing solid on the straight line along the ceiling (it crawls there).
        internal static bool FindHide(Vector3 from, List<Vector3> avoid, out Spot found)
        {
            found = default(Spot);
            int mask = Mask();
            List<Spot> pool = new List<Spot>(Known);
            List<Spot> ok = new List<Spot>();
            foreach (Spot s in pool)
            {
                Vector3 d = s.Anchor - from;
                if (Mathf.Abs(d.y) > 2f) continue;
                float dist = d.magnitude;
                if (dist < 6f || dist > 45f || !FarFromAll(avoid, s.Anchor)) continue;
                Vector3 lift = Vector3.down * 0.4f;
                if (Physics.Linecast(from + lift, s.Anchor + lift, mask, QueryTriggerInteraction.Ignore)) continue;
                ok.Add(s);
            }
            if (ok.Count == 0) return false;
            found = OgreHeat.Pick(ok);   // odds in proportion to how likely a player is to walk under each spot
            return true;
        }

        // the ceiling or lintel straight above a floor point: its height above the floor, or -1.
        // Evidence (20 Dec, from a ceiling probe log): an open girder lattice is one big BoxCollider ("BarsOptimized", layer Default,
        // 9.3x1.4x4.4 m) that counts as wide but is not the ceiling; the room's own ceiling is a MeshCollider on layer Room
        // a metre or two higher. So the ray carries on up past every wide hit that is not on Room and takes the first wide
        // Room-layer surface. Only when there is no wide Room surface above does it fall back to the first wide hit (other interiors).
        private static float CeilingAbove(Vector3 floorPoint, int mask, out Vector3 hitPoint)
        {
            hitPoint = floorPoint;
            Vector3 from = floorPoint + Vector3.up * 0.3f;
            Vector3 firstWide = Vector3.zero;
            bool haveWide = false;
            int room = LayerMask.NameToLayer("Room");
            for (int pass = 0; pass < 8; pass++)
            {
                RaycastHit h;
                float reach = 14f - (from.y - floorPoint.y);
                if (!Physics.Raycast(from, Vector3.up, out h, reach, mask, QueryTriggerInteraction.Ignore)) break;
                if (Wide(h.point, mask))
                {
                    if (h.collider.gameObject.layer == room)
                    {
                        hitPoint = h.point;
                        return h.point.y - floorPoint.y;
                    }
                    if (!haveWide)
                    {
                        firstWide = h.point;
                        haveWide = true;
                    }
                }
                from = new Vector3(floorPoint.x, h.point.y + 0.1f, floorPoint.z);
            }
            if (!haveWide) return -1f;
            hitPoint = firstWide;
            return firstWide.y - floorPoint.y;
        }

        private static bool Wide(Vector3 p, int mask)
        {
            Vector3[] off = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            int good = 0;
            foreach (Vector3 o in off)
            {
                RaycastHit h;
                Vector3 start = p + o * 0.6f + Vector3.down * 0.4f;
                if (Physics.Raycast(start, Vector3.up, out h, 0.7f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.point.y - p.y) <= 0.3f) good++;
            }
            return good >= 3;   // (a corner may lose one side to the wall)
        }

        private static string Common(Vector3 floorPoint, float height, EntranceTeleport[] exits)
        {
            if (height < MinHeight) return "ceiling too low";
            if (height > MaxHeight) return "ceiling too high";
            foreach (EntranceTeleport e in exits)
                if (e != null && (e.transform.position - floorPoint).sqrMagnitude < EntranceBuffer * EntranceBuffer) return "near an entrance";
            NavMeshHit nh;
            if (!NavMesh.SamplePosition(floorPoint, out nh, 1.2f, NavMesh.AllAreas)) return "no walkable floor";
            return null;
        }

        private static bool Lit(Vector3 p)
        {
            foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>())
            {
                if (l == null || !l.enabled || l.type == LightType.Directional || l.intensity <= 0.01f || !l.gameObject.activeInHierarchy) continue;
                if ((l.transform.position - p).sqrMagnitude < DarkRadius * DarkRadius) return true;
            }
            return false;
        }

        // "Above a doorway" = on the ceiling just in front of the door frame (1.2 m out on either side of it), not in the opening itself.
        private static List<Spot> ScanDoors(int mask, EntranceTeleport[] exits, Dictionary<string, int> why)
        {
            List<Spot> found = new List<Spot>();
            foreach (Doorway d in UnityEngine.Object.FindObjectsOfType<Doorway>())
            {
                if (d == null || d.ConnectedDoorway == null) continue;
                Vector3 fwd = d.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                bool first = UnityEngine.Random.value < 0.5f;
                string lastBad = "door: no lintel";
                bool ok = false;
                for (int k = 0; k < 2 && !ok; k++)
                {
                    float side = (k == 0) == first ? 1f : -1f;
                    Vector3 floorPt = d.transform.position + fwd * (side * 1.2f);
                    RaycastHit fl;
                    if (!Physics.Raycast(floorPt + Vector3.up * 0.5f, Vector3.down, out fl, 3f, mask, QueryTriggerInteraction.Ignore)) { lastBad = "door: no floor beside it"; continue; }
                    floorPt = fl.point;
                    Vector3 top;
                    float height = CeilingAbove(floorPt, mask, out top);
                    if (height < 0f) { lastBad = "door: no ceiling beside it"; continue; }
                    string bad = Common(floorPt, height, exits);
                    if (bad != null) { lastBad = "door: " + bad; continue; }
                    found.Add(new Spot { Anchor = new Vector3(floorPt.x, top.y - 0.05f, floorPt.z), Facing = fwd * side, Door = true });
                    ok = true;
                }
                if (!ok) Reject(why, lastBad);
            }
            return found;
        }

        private static List<Spot> ScanCorners(GameObject[] nodes, int mask, EntranceTeleport[] exits, Dictionary<string, int> why)
        {
            List<Spot> found = new List<Spot>();
            List<GameObject> pool = new List<GameObject>(nodes);
            Shuffle(pool);
            if (pool.Count > MaxNodes) pool.RemoveRange(MaxNodes, pool.Count - MaxNodes);
            foreach (GameObject n in pool)
            {
                if (n == null) continue;
                RaycastHit fl;
                if (!Physics.Raycast(n.transform.position + Vector3.up * 0.5f, Vector3.down, out fl, 3f, mask, QueryTriggerInteraction.Ignore)) { Reject(why, "corner: node has no floor"); continue; }
                Vector3 floorPt = fl.point;
                // the nearest wall within 2 m: the spider hangs 0.8 m out from it, facing away from the wall
                float best = 2f; Vector3 wallNrm = Vector3.zero;
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward;
                    RaycastHit h;
                    if (Physics.Raycast(floorPt + Vector3.up * 1f, dir, out h, best, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.2f) { best = h.distance; wallNrm = h.normal; wallNrm.y = 0f; }
                }
                if (wallNrm == Vector3.zero) { Reject(why, "corner: no wall near"); continue; }
                wallNrm.Normalize();
                Vector3 spot = floorPt + wallNrm * 0.8f;
                Vector3 top;
                float height = CeilingAbove(spot, mask, out top);
                if (height < 0f) { Reject(why, "corner: no ceiling"); continue; }
                string bad = Common(floorPt, height, exits);
                if (bad != null) { Reject(why, "corner: " + bad); continue; }
                if (Lit(top)) { Reject(why, "corner: lit"); continue; }
                found.Add(new Spot { Anchor = new Vector3(spot.x, top.y - 0.05f, spot.z), Facing = wallNrm, Door = false });
            }
            return found;
        }
    }
}
