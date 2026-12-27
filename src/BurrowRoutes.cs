// Where burrows turn up (Militus, 25 Dec 2026: "might need to randomise the trapdoor spider burrow locations ... the ones that spawn behind
// the warehouse are pretty useless"). Burrow spots are taken from beside the ways players walk: the NavMesh paths from the landed ship to
// each entrance, and from the main entrance to the fire exits, with a spread to either side. So modded moons work too. Hand-picked spots
// join the draw when a route passes near them. Spots used in the last few landings on a moon are kept back. A moon with no usable route,
// or no free spot beside one, is placed the old way. Host only. Setting TrapdoorRouteSpots. Log tag [BURROUTE].
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class BurrowRoutes
    {
        private const float Step = 3f;                       // a route is remembered as a point every this many metres
        private const float SideMin = 2f, SideMax = 12f;     // how far to the side of the path a spot may be
        internal const float NearRoute = 14f;                // "a route passes near"
        private const float FromDoor = 12f, FromLadder = 8f; // never on a doorstep or at a ladder (the silk reaches about 5 m)
        private const float FromShip = 40f;
        private const float RecentApart = 12f;               // this close to a recent landing's burrow counts as the same place
        private const int Remember = 4;                      // landings per moon
        private const int WantSpots = 30, MostTries = 200;

        private static int builtFor = int.MinValue, landing = -1;
        private static readonly List<Vector3> route = new List<Vector3>();
        private static readonly List<Vector3> doors = new List<Vector3>(), ladders = new List<Vector3>();
        private static Vector3 ship;
        private static List<Vector3> beside;                 // this landing's new spots, worked out once
        private static Dictionary<string, List<Entry>> history;
        private struct Entry { internal int Landing; internal Vector3 At; }

        internal static bool On { get { return Plugin.TrapdoorRouteSpots.Value; } }
        internal static IList<Vector3> Route { get { return route; } }
        internal static IList<Vector3> Doors { get { return doors; } }
        internal static Vector3 Ship { get { return ship; } }

        private static void Log(string s) { Plugin.Log.LogInfo("[BURROUTE] " + s); }

        // Once per landing: the routes, the doors and the ladders of this moon.
        internal static void Ready()
        {
            StartOfRound sor = StartOfRound.Instance;
            int key = sor.randomMapSeed * 31 + sor.currentLevelID;
            if (key == builtFor) return;
            builtFor = key; beside = null; route.Clear(); doors.Clear(); ladders.Clear();
            NewLanding();
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // the ship is still on its way down while burrows are placed, so go by where it will stand
                ship = sor.shipLandingPosition != null ? sor.shipLandingPosition.position : sor.elevatorTransform.position;
                Vector3 main = Vector3.zero; bool haveMain = false;
                List<Vector3> exits = new List<Vector3>();
                foreach (EntranceTeleport e in UnityEngine.Object.FindObjectsOfType<EntranceTeleport>())
                {
                    if (e == null || !e.isEntranceToBuilding) continue;
                    Vector3 at = e.entrancePoint != null ? e.entrancePoint.position : e.transform.position;
                    doors.Add(at);
                    if (e.entranceId == 0) { main = at; haveMain = true; } else exits.Add(at);
                }
                foreach (InteractTrigger t in UnityEngine.Object.FindObjectsOfType<InteractTrigger>())
                {
                    if (t == null || !t.isLadder) continue;
                    ladders.Add(t.transform.position);
                    if (t.bottomOfLadderPosition != null) ladders.Add(t.bottomOfLadderPosition.position);
                    if (t.topOfLadderPosition != null) ladders.Add(t.topOfLadderPosition.position);
                }
                foreach (Vector3 door in doors) AddRoute(ship, door);
                if (haveMain) foreach (Vector3 exit in exits) AddRoute(main, exit);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow routes: could not work them out: " + e); }
            Log(doors.Count + " entrance(s), " + ladders.Count + " ladder point(s), " + route.Count + " route point(s), ship at " + ship.ToString("F1") + " (" + clock.ElapsedMilliseconds + " ms).");
        }

        private static void AddRoute(Vector3 from, Vector3 to)
        {
            NavMeshHit a, b;
            if (!NavMesh.SamplePosition(from, out a, 15f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out b, 6f, NavMesh.AllAreas)) return;
            NavMeshPath p = new NavMeshPath();
            // (a partial path still shows the way as far as it goes)
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p)) return;
            Vector3[] c = p.corners;
            for (int i = 1; i < c.Length; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(c[i - 1], c[i]) / Step));
                for (int k = 0; k < steps; k++) route.Add(Vector3.Lerp(c[i - 1], c[i], k / (float)steps));
            }
        }

        // Does a route pass near this spot?
        internal static bool Near(Vector3 p)
        {
            foreach (Vector3 r in route)
                if (Mathf.Abs(r.y - p.y) < 8f && (r.x - p.x) * (r.x - p.x) + (r.z - p.z) * (r.z - p.z) <= NearRoute * NearRoute) return true;
            return false;
        }

        // Would a burrow here be on a doorstep or at a ladder?
        internal static bool Blocks(Vector3 p)
        {
            foreach (Vector3 d in doors) if (Vector3.Distance(d, p) < FromDoor) return true;
            foreach (Vector3 l in ladders) if (Vector3.Distance(l, p) < FromLadder) return true;
            return false;
        }

        // Spots to try, best first: ones no recent landing used, in random order, then the rest.
        internal static List<Vector3> Pool(List<Vector3> marked)
        {
            Ready();
            List<Vector3> pool = new List<Vector3>();
            if (route.Count == 0) return pool;
            if (beside == null) beside = FindSpots();
            if (marked != null)
                foreach (Vector3 m in marked) if (Near(m) && !Blocks(m)) pool.Add(m);
            int hand = pool.Count;
            pool.AddRange(beside);
            Shuffle(pool);
            List<Vector3> fresh = new List<Vector3>(), used = new List<Vector3>();
            foreach (Vector3 p in pool) (Recent(p) ? used : fresh).Add(p);
            Log("spots to choose from: " + beside.Count + " new beside the routes and " + hand + " hand-picked, " + used.Count + " of them used lately.");
            fresh.AddRange(used);
            return fresh;
        }

        // New spots beside the routes that are far enough from the ship and doors, flat, natural and walkable.
        private static List<Vector3> FindSpots()
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            List<Vector3> spots = new List<Vector3>();
            NavMeshPath path = new NavMeshPath();
            int roofed = NaturalGround.Roofed;
            for (int k = 0; k < MostTries && spots.Count < WantSpots; k++)
            {
                int i = UnityEngine.Random.Range(0, route.Count);
                Vector3 along = route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)];
                Vector3 side = Vector3.Cross(Vector3.up, new Vector3(along.x, 0f, along.z).normalized);
                if (side.sqrMagnitude < 0.5f) side = Vector3.right;
                float far = UnityEngine.Random.Range(SideMin, SideMax) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                NavMeshHit nh;
                if (!NavMesh.SamplePosition(route[i] + side * far, out nh, 2f, NavMesh.AllAreas)) continue;
                Vector3 p = nh.position;
                if (Vector3.Distance(p, ship) < FromShip || Blocks(p)) continue;
                string built;
                if (!NaturalGround.At(p, out built) || !TrapdoorSpiderAI.FlatEnough(p)) continue;
                // walkable from the route without a long way round: not on a roof or the far side of a wall
                NavMeshHit on;
                if (!NavMesh.SamplePosition(route[i], out on, 2f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(on.position, p, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete
                    || Length(path.corners) > Vector3.Distance(on.position, p) * 1.8f + 3f) continue;
                spots.Add(p);
            }
            Log("[OPENSKY] " + (NaturalGround.Roofed - roofed) + " turned down for a roof overhead.");
            Log(spots.Count + " new spot(s) found beside the routes (" + clock.ElapsedMilliseconds + " ms).");
            return spots;
        }

        private static float Length(Vector3[] c)
        {
            float sum = 0f;
            for (int i = 1; i < c.Length; i++) sum += Vector3.Distance(c[i - 1], c[i]);
            return sum;
        }

        private static void Shuffle(List<Vector3> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); Vector3 t = l[i]; l[i] = l[j]; l[j] = t; }
        }

        // ---------------------------------------------------------------- what the last landings used (kept between sessions)

        private static string FilePath() { return System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "Militus.HungToDry.BurrowHistory.txt"); }

        // a coordinate as the history file holds it, the same whatever the computer's language
        private static string Write(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        private static bool TryRead(string s, out float v) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        private static List<Entry> Moon()
        {
            if (history == null) Load();
            return Of(BurrowSpots.MoonKey() ?? "");
        }

        private static List<Entry> Of(string moon)
        {
            List<Entry> l;
            if (!history.TryGetValue(moon, out l)) history[moon] = l = new List<Entry>();
            return l;
        }

        internal static void NewLanding()
        {
            List<Entry> l = Moon();
            landing = 0;
            foreach (Entry e in l) landing = Mathf.Max(landing, e.Landing + 1);
            l.RemoveAll(e => e.Landing <= landing - 1 - Remember);
        }

        internal static bool Recent(Vector3 p)
        {
            foreach (Entry e in Moon())
                if (e.Landing != landing && Vector3.Distance(e.At, p) < RecentApart) return true;
            return false;
        }

        internal static void Used(Vector3 p)
        {
            Moon().Add(new Entry { Landing = landing, At = p });
            try
            {
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, List<Entry>> kv in history)
                    foreach (Entry e in kv.Value)
                        lines.Add(string.Join(";", kv.Key, e.Landing.ToString(), Write(e.At.x), Write(e.At.y), Write(e.At.z)));
                System.IO.File.WriteAllLines(FilePath(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow routes: could not save the history: " + e.Message); }
        }

        private static void Load()
        {
            history = new Dictionary<string, List<Entry>>();
            try
            {
                if (!System.IO.File.Exists(FilePath())) return;
                foreach (string line in System.IO.File.ReadAllLines(FilePath()))
                {
                    string[] f = line.Split(';');
                    int n; float x, y, z;
                    if (f.Length < 5 || !int.TryParse(f[1], out n) || !TryRead(f[2], out x) || !TryRead(f[3], out y) || !TryRead(f[4], out z)) continue;
                    Of(f[0]).Add(new Entry { Landing = n, At = new Vector3(x, y, z) });
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow routes: could not read the history: " + e.Message); }
        }
    }
}
