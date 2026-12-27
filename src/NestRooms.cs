// Rooms a bunker spider should not nest in or hang a victim in, because the cocoon would end up out of reach:
// - a spot under a ceiling higher than HangMaxCeilingMeters (as before, HangHeight.cs),
// - a room (DunGen tile) that is mostly taller than that,
// - a room with catwalks: found by name (any part of the tile called "...catwalk...", as in the Facility's catwalk rooms),
//   or, for interiors that name things differently, by layout (many of its AI nodes stand next to a drop of 4 m or more).
// The spider's home spot (homeNode, where it patrols, lays webs and takes its catch) is moved to the nearest good room;
// if there is none close by it keeps the one the game gave it.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DunGen;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class NestRooms
    {
        private sealed class Room
        {
            public Tile Tile;
            public Bounds Bounds;
            public bool Judged;
            public string Why;   // null = fine
        }

        private sealed class Home
        {
            public Transform Checked;   // the home spot last looked at
            public float FirstSeen = -1f; // when this spider was first looked at (about when it spawned)
        }

        private static readonly List<Room> Rooms = new List<Room>();
        private static readonly List<Vector3> Doors = new List<Vector3>();   // doorways between rooms, and the inside of the main entrances
        private static readonly Dictionary<Transform, string> NodeVerdicts = new Dictionary<Transform, string>();
        private static readonly ConditionalWeakTable<SandSpiderAI, Home> Homes = new ConditionalWeakTable<SandSpiderAI, Home>();
        private const float DropMeters = 4f;      // a fall at least this deep next to a spot counts as a drop (catwalk, balcony)
        private const float DropProbe = 2.5f;     // how far out from the spot it looks for one
        private const float RehomeMeters = 60f;   // how far (straight line) a spider looks for a better home
        private const float RehomePath = 90f;     // and how far it will walk to get there
        private const float FreshSeconds = 60f, FreshRehomeMeters = 25f, FreshRehomePath = 40f; // a spider that has only just appeared stays near where it spawned

        internal static bool CeilingLimit { get { return Plugin.HangMaxCeilingMeters.Value > 0f; } }
        internal static bool Active { get { return CeilingLimit || Plugin.AvoidBadNestRooms.Value; } }

        // Why a spot on the floor is no place to hang a victim; null when it is fine.
        internal static string WhyBad(Vector3 floorSpot)
        {
            if (CeilingLimit)
            {
                float c = HangHeight.CeilingOver(floorSpot);
                if (c > Plugin.HangMaxCeilingMeters.Value)
                    return "ceiling " + (float.IsInfinity(c) ? "over 30" : c.ToString("0.0")) + " m up";
            }
            if (!Plugin.AvoidBadNestRooms.Value) return null;
            Room r = RoomAt(floorSpot);
            if (r == null) return null;
            if (!r.Judged) Judge(r);
            return r.Why;
        }

        // Why a spot is no place to hang a victim: a bad room or ceiling (WhyBad), or too close to a doorway, where the crew could
        // cut the victim down without stepping into the room (HangDoorwayMeters).
        internal static string WhyBadHang(Vector3 floorSpot)
        {
            return WhyBad(floorSpot) ?? NearDoor(floorSpot);
        }

        internal static string NearDoor(Vector3 spot)
        {
            float min = Plugin.HangDoorwayMeters.Value;
            if (min <= 0f) return null;
            Refresh();
            foreach (Vector3 d in Doors)
            {
                if (Mathf.Abs(d.y - spot.y) > 3f) continue;
                float flat = Vector2.Distance(new Vector2(d.x, d.z), new Vector2(spot.x, spot.z));
                if (flat < min) return flat.ToString("0.0") + " m from a doorway";
            }
            return null;
        }

        // Distance (flat) to the nearest doorway on about the same level; for logs and tests.
        internal static float DoorDistance(Vector3 spot)
        {
            Refresh();
            float best = float.PositiveInfinity;
            foreach (Vector3 d in Doors)
                if (Mathf.Abs(d.y - spot.y) <= 3f) best = Mathf.Min(best, Vector2.Distance(new Vector2(d.x, d.z), new Vector2(spot.x, spot.z)));
            return best;
        }

        // Same, for an AI node (remembered for the rest of the moon visit).
        internal static string WhyBad(Transform node)
        {
            if (node == null) return null;
            string why;
            if (NodeVerdicts.TryGetValue(node, out why)) return why;
            why = WhyBad(OnFloor(node.position));
            // While no rooms are known (interior not built yet, or none to find) the room check said "fine" for lack of rooms: do not keep that.
            if (Rooms.Count > 0 || !Plugin.AvoidBadNestRooms.Value) NodeVerdicts[node] = why;
            return why;
        }

        private static Vector3 OnFloor(Vector3 p)
        {
            NavMeshHit nh;
            return NavMesh.SamplePosition(p, out nh, 2f, NavMesh.AllAreas) ? nh.position : p;
        }

        private static float nextLook;   // no rooms found: the earliest time to look again

        // First look this moon visit (the tiles of the last interior are gone): list the rooms and doorways of this one.
        private static void Refresh()
        {
            if (Rooms.Count > 0 && Rooms[0].Tile != null) return;
            // Nothing found last time (an interior without Tile objects, or not built yet): look again only now and then, not on
            // every call (each node the home search judges comes here, and each look is three scans of the whole level).
            if (Rooms.Count == 0 && Time.time < nextLook) return;
            Rooms.Clear();
            Doors.Clear();
            NodeVerdicts.Clear();
            foreach (Tile t in Object.FindObjectsOfType<Tile>())
                if (t != null) Rooms.Add(new Room { Tile = t, Bounds = t.Bounds });
            foreach (Doorway d in Object.FindObjectsOfType<Doorway>())
                if (d != null && d.ConnectedDoorway != null) Doors.Add(d.transform.position); // a used doorway (an open gap or a door)
            foreach (EntranceTeleport e in Object.FindObjectsOfType<EntranceTeleport>())
                if (e != null && !e.isEntranceToBuilding) Doors.Add(e.transform.position); // the main entrance and fire exits, inside
            if (Rooms.Count > 0) Plugin.Log.LogInfo("Nest rooms: " + Rooms.Count + " rooms, " + Doors.Count + " doorways in this interior.");
            else nextLook = Time.time + 10f;
        }

        private static Room RoomAt(Vector3 p)
        {
            Refresh();
            if (Rooms.Count == 0) return null;
            Room best = null;
            float bestVol = float.MaxValue;
            foreach (Room r in Rooms)
            {
                if (r.Tile == null || !r.Bounds.Contains(p)) continue;
                float vol = r.Bounds.size.x * r.Bounds.size.y * r.Bounds.size.z;
                if (vol < bestVol) { best = r; bestVol = vol; } // rooms overlap a little at doorways: the smaller one is the one you stand in
            }
            return best;
        }

        private static void Judge(Room r)
        {
            r.Judged = true;
            string name = r.Tile.gameObject.name.Replace("(Clone)", "");
            foreach (Transform t in r.Tile.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("catwalk", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.Why = "catwalk room " + name;
                    Plugin.Log.LogInfo("Nest rooms: " + name + " is no place for a nest (it has catwalks: '" + t.name + "').");
                    return;
                }
            int nodes = 0, tall = 0, drops = 0;
            float max = Plugin.HangMaxCeilingMeters.Value;
            GameObject[] all = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (all != null)
                foreach (GameObject n in all)
                {
                    if (n == null || !r.Bounds.Contains(n.transform.position)) continue;
                    Vector3 spot = OnFloor(n.transform.position);
                    nodes++;
                    if (max > 0f && HangHeight.CeilingOver(spot) > max) tall++;
                    if (NextToDrop(spot)) drops++;
                }
            if (nodes == 0) return;
            if (max > 0f && tall * 2 >= nodes) r.Why = "tall room " + name;
            else if (drops * 3 >= nodes) r.Why = "room with drops " + name;
            Plugin.Log.LogInfo("Nest rooms: " + name + ": " + nodes + " spots, " + tall + " under a tall ceiling, " + drops + " next to a drop -> "
                + (r.Why == null ? "fine" : "no place for a nest"));
        }

        // A spot with a deep fall within DropProbe metres in at least 2 of 8 directions (a catwalk, a balcony, a ledge over a pit).
        private static bool NextToDrop(Vector3 spot)
        {
            int found = 0;
            Vector3 eye = spot + Vector3.up * 1.5f; // above a railing
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (Physics.Raycast(eye, dir, DropProbe, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue; // a wall
                RaycastHit down;
                bool floor = Physics.Raycast(eye + dir * DropProbe, Vector3.down, out down, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                if (!floor || down.point.y < spot.y - DropMeters) found++;
                if (found >= 2) return true;
            }
            return false;
        }

        // After the game's own AI step (owner only): if the spider's home spot is in a bad room, move it to the nearest good one.
        internal static void CheckHome(SandSpiderAI s)
        {
            if (s == null || !s.IsOwner || s.isEnemyDead || s.homeNode == null || !Active) return;
            if (PlainSpider.Is(s) || Spiderling.Is(s) || Cocoon.SpiderOutdoors(s) || HangHeight.Carrying(s)) return;
            if (s.currentBehaviourStateIndex == 2) return; // chasing: no need to decide now
            Home h = Homes.GetOrCreateValue(s);
            if (h.Checked == s.homeNode) return;
            if (h.FirstSeen < 0f) h.FirstSeen = Time.time;
            Plugin.Log.LogInfo("Spider nest: home spot at " + s.homeNode.position.ToString("F1") + ", spider at " + s.transform.position.ToString("F1") + " (" + Vector3.Distance(s.homeNode.position, s.transform.position).ToString("0") + " m away).");
            h.Checked = s.homeNode;
            string why = WhyBad(s.homeNode);
            if (why == null) return;
            float len;
            bool fresh = Time.time - h.FirstSeen < FreshSeconds;
            Transform good = FindGood(s, s.homeNode.position, fresh ? FreshRehomeMeters : RehomeMeters, fresh ? FreshRehomePath : RehomePath, false, out len);
            if (good == null)
            {
                Plugin.Log.LogInfo("Nest rooms: this spider's home is no good (" + why + ") but there is no better room within reach, so it stays.");
                return;
            }
            s.homeNode = good;
            h.Checked = good;
            if (s.patrolHomeBase != null && s.patrolHomeBase.inProgress) s.StopSearch(s.patrolHomeBase); // the game starts a new one round the new home
            Plugin.Log.LogInfo("Nest rooms: this spider's home is no good (" + why + "); it moves its nest " + len.ToString("0") + " m away, to "
                + good.position.ToString("F1") + ".");
        }

        // The AI node with the shortest walk from the spider that is a good place for a nest (or, with hang, to hang a victim:
        // also away from doorways), of the 20 nearest to 'around'.
        internal static Transform FindGood(SandSpiderAI s, Vector3 around, float search, float maxPath, bool hang, out float pathLen)
        {
            pathLen = 0f;
            if (s.allAINodes == null || s.agent == null) return null;
            Vector3 from = s.transform.position;
            List<GameObject> near = new List<GameObject>();
            foreach (GameObject n in s.allAINodes)
                if (n != null && Vector3.Distance(n.transform.position, around) <= search) near.Add(n);
            near.Sort((a, b) => Vector3.Distance(a.transform.position, around).CompareTo(Vector3.Distance(b.transform.position, around)));
            NavMeshPath path = new NavMeshPath();
            int tried = 0;
            Transform best = null;
            float bestLen = maxPath;
            foreach (GameObject n in near)
            {
                if (WhyBad(n.transform) != null) continue;
                Vector3 spot = OnFloor(n.transform.position);
                if (HangHeight.CeilingOver(spot) < HangHeight.MinRoom) continue;
                if (hang && NearDoor(spot) != null) continue;
                if (++tried > 20) break; // path checks cost a little: look at the 20 nearest good-looking spots at most
                if (!NavMesh.CalculatePath(from, spot, s.agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float len = 0f;
                for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (len >= bestLen) continue;
                // The spider walks to the node itself, not to the floor spot checked above. A node just off the walkable mesh fails the
                // game's own walk check, which then swaps the spider's home for a node beside it: it paces there and never arrives.
                if (s.PathIsIntersectedByLineOfSight(n.transform.position, false, false)) continue;
                best = n.transform; bestLen = len;
            }
            pathLen = bestLen;
            return best;
        }
    }

    // Owner only, after the game's own AI step: keep the spider's home out of tall and catwalk rooms (NestRooms.CheckHome).
    // guardcheck: ok - NestRooms.CheckHome guards with PlainSpider.Is
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class NestRoomsHomePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { NestRooms.CheckHome(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("[HTD-E010] NestRoomsHomePatch failed: " + e); }
        }
    }
}
