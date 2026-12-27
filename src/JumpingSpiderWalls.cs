// Walls, ledges and poles. Now and then a roaming jumper leaps on to a wall, the underside of a walkway or a power pole instead of
// hopping along the ground, clings there a while (turning about now and then, its head to anyone near), and comes down again.
// It reuses the tree perch (Mood.Climb -> Clung -> Mood.Perch -> PerchUpdate -> ComeDown) and its mood message; what is new is the
// spot finding: rays against the level's colliders for a flat, steep (or overhead) patch with room round it.
// On a flooded moon the same spots (scanned once per level round the ship) are stepping stones: a spider that wants the ship and
// cannot walk there dry plans a chain of leaps over the water (ground, walls, poles, ledge tops) and hands it to the jump queue.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning (host). The chance of a hop becoming a wall perch is the [Jumping] JumpingSpiderWallChance setting.
        internal static float WallReach = 10f, WallMinH = 1.2f, WallMaxH = 3.6f, CeilMax = 6f, WallGap = 0.03f;
        internal static float CeilingShare = 0.25f;                     // of wall perches, how many go for a ceiling (under a walkway)
        internal static float WallRoom = 0.95f;                         // clear wall round the spot (it turns about on it; legs reach ~0.9 m)
        internal static float WallPerchMin = 6f, WallPerchMax = 16f;    // seconds on a wall before the next move
        internal static float WallAgain = 0.35f;                        // done on a wall: of leaping to another wall spot rather than down
        internal static string LastWall = "none";
        private bool onWall;                                            // host: this perch is a wall, ceiling, ledge or pole, not a tree

        internal static bool WallsOn { get { return Plugin.JumpingSpiderWalls.Value; } }

        // the perch pose: up = away from the surface; head up a wall, or (on a ceiling or ledge) the way it leapt; on a flat surface
        // turned about the normal by perchSpin
        private Quaternion PerchRot()
        {
            Quaternion r = PerchBase();
            return clingR > 5f ? Quaternion.AngleAxis(perchSpin, clingN) * r : r;
        }

        private Quaternion PerchBase()
        {
            Vector3 n = clingN;
            Vector3 f = carRide && car != null ? Vector3.ProjectOnPlane(car.transform.forward, n)      // on a cruiser roof: turned from the way it faces
                : Mathf.Abs(n.y) < 0.85f ? Vector3.ProjectOnPlane(Vector3.up, n) : Vector3.ProjectOnPlane(leapTo - leapFrom, n);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(Vector3.forward, n);
            return Quaternion.LookRotation(f.normalized, n);
        }

        // ---- turning on the wall ----
        // perchSpinTo is the host's choice (sent with the mood message); every game turns perchSpin toward it.
        internal static float SpinRate = 90f, SpinEveryMin = 2.5f, SpinEveryMax = 7f, SpinWatch = 10f;
        private float perchSpin, perchSpinTo, nextSpin;

        // host: a new heading. Someone near: it turns its head to them (along the wall); otherwise anywhere, a bit at a time.
        private void PickSpin(bool first)
        {
            nextSpin = Time.time + Random.Range(SpinEveryMin, SpinEveryMax);
            PlayerControllerB p = Nearest(highWatch ? HighGone : SpinWatch);     // up to watch the crew who rushed it: them, further off (JumpingSpiderThreat.cs)
            Vector3 to = p != null ? Vector3.ProjectOnPlane(p.transform.position + Vector3.up * 1.4f - transform.position, clingN) : Vector3.zero;
            if (to.sqrMagnitude > 0.01f) perchSpinTo = Vector3.SignedAngle(PerchBase() * Vector3.forward, to, clingN);
            else perchSpinTo = first ? Random.Range(-150f, 150f) : Mathf.Clamp(perchSpinTo + Random.Range(-100f, 100f), -170f, 170f);
            if (first) perchSpin = perchSpinTo * 0.5f;
            SendMood();
        }

        // every game, each frame while perched or leaping on
        private void SpinTick() { perchSpin = Mathf.MoveTowardsAngle(perchSpin, perchSpinTo, SpinRate * Time.deltaTime); }

        // ---- is this a spot for it ----
        // the surface is flat round p (normal n) for a spider-sized patch, with room for the body off it
        internal static bool FlatPatch(Vector3 p, Vector3 n, int mask, float size = 0.45f)
        {
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward).normalized, b = Vector3.Cross(n, a);
            Vector3[] offs = { a * size, -a * size, b * size, -b * size, (a + b) * size * 0.7f, (a - b) * size * 0.7f, (-a + b) * size * 0.7f, (-a - b) * size * 0.7f };
            foreach (Vector3 o in offs)
            {
                RaycastHit h;
                if (!Physics.Raycast(p + n * 0.3f + o, -n, out h, 0.6f, mask, QueryTriggerInteraction.Ignore)) return false;
                if (Vector3.Angle(h.normal, n) > 15f || Mathf.Abs(Vector3.Dot(h.point - p, n)) > 0.1f) return false;
            }
            return !Physics.CheckSphere(p + n * 0.55f, 0.35f, mask, QueryTriggerInteraction.Ignore);
        }

        // nothing sticking out of the surface within 'room' of p (a corner, a pipe, a beam, a screen): it turns about on the spot and
        // its legs reach about 0.9 m, so in a cramped spot they would go through things
        internal static bool Roomy(Vector3 p, Vector3 n, int mask, float room)
        {
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 o = p + n * 0.22f;
            for (int k = 0; k < 8; k++)
            {
                Vector3 d = Quaternion.AngleAxis(k * 45f, n) * a;
                if (Physics.Raycast(o, d, room, mask, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        internal static bool GoodSpot(Vector3 p, Vector3 n, int mask, float size = 0.45f) { return FlatPatch(p, n, mask, size) && Roomy(p, n, mask, WallRoom); }

        // ---- the natural wall perch (host, from MaybeHop and PerchUpdate) ----
        private bool TryWall(bool ceiling, bool force, bool dry = false, Vector3? at = null)
        {
            if (!force && !WallsOn) return false;
            StartOfRound s = StartOfRound.Instance; if (s == null || agent == null) return false;
            int mask = s.collidersAndRoomMaskAndDefault;
            Transform ship = s.elevatorTransform;
            Vector3 from = at ?? transform.position, p = Vector3.zero, n = Vector3.up, ground = from; bool found = false; string what = "";
            if (ceiling)
            {
                for (int k = 0; k < 16 && !found; k++)
                {
                    Vector2 r = Random.insideUnitCircle * 5f;
                    Vector3 o = from + new Vector3(r.x, 0.8f, r.y);
                    if (Physics.Linecast(from + Vector3.up * 0.8f, o, mask, QueryTriggerInteraction.Ignore)) continue;
                    RaycastHit h;
                    if (!Physics.Raycast(o, Vector3.up, out h, CeilMax, mask, QueryTriggerInteraction.Ignore) || h.normal.y > -0.85f) continue;
                    if (ship != null && h.transform.IsChildOf(ship)) continue;             // the ship flies off: not something to sit on outside
                    if (IsCruiser(h.collider)) continue;                                  // nor a cruiser, which drives off (it has its own roof perch)
                    if (!GoodSpot(h.point, h.normal, mask)) continue;
                    p = h.point; n = h.normal; ground = o - Vector3.up * 0.8f; what = h.collider.name; found = true;
                }
            }
            else
            {
                if (!force && !dry && Reel.On(this) && Random.value < Reel.Share && TryReelWall(from)) return true;   // now and then a wall too high to leap on: by a silk line (JumpingSpiderReel.cs)
                float start = Random.value * 360f;
                for (int k = 0; k < 16 && !found; k++)
                {
                    Vector3 dir = Quaternion.Euler(0f, start + k * 22.5f, 0f) * Vector3.forward;
                    float hgt = Random.Range(WallMinH, WallMaxH);
                    RaycastHit h;
                    if (!Physics.Raycast(from + Vector3.up * hgt, dir, out h, WallReach, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(h.normal.y) > 0.3f || h.distance < 1.2f) continue;
                    if (ship != null && h.transform.IsChildOf(ship)) continue;
                    if (IsCruiser(h.collider)) continue;
                    if (!GoodSpot(h.point, h.normal, mask)) continue;
                    // ground at the foot of the wall, so it comes down where it can walk
                    RaycastHit g; Vector3 foot = h.point + h.normal * 0.6f;
                    if (!Physics.Raycast(foot, Vector3.down, out g, hgt + 3f, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (foot.y - g.point.y < 0.9f) continue;                                // too low to count as climbing
                    if (IsWet(h.point + Vector3.down * 0.6f)) continue;
                    p = h.point; n = h.normal; ground = g.point; what = h.collider.name; found = true;
                }
            }
            if (!found) { LastWall = (ceiling ? "ceiling" : "wall") + ": nothing found"; return false; }
            Vector3 to = p + n * WallGap;
            Vector3 start0 = mood == Mood.Perch ? from + clingN * 0.6f : from + Vector3.up * 0.8f;
            if (Physics.Linecast(start0, to + n * 0.4f, mask, QueryTriggerInteraction.Ignore)) { LastWall = "blocked"; return false; }
            if (MeteorWatch.Unsafe(to)) { LastWall = "a meteor is about to come down there"; return false; }   // (JumpingSpiderMeteors.cs)
            if (CompanyNav.Barred(to)) { LastWall = "too near the counter"; return false; }
            if (dry) { LastWall = (ceiling ? "ceiling " : "wall ") + what + " at " + to.ToString("F1") + " from " + from.ToString("F1"); return true; }
            float len = Vector3.Distance(from, to);
            LeapOnTo(to, n, ground, ceiling ? 0.3f : 0.5f + 0.08f * len, (ceiling ? "a ceiling " : "a wall ") + what);
            return true;
        }

        // host: the leap on to a wall/ceiling/ledge spot (Mood.Climb; Clung makes it a perch)
        private void LeapOnTo(Vector3 to, Vector3 n, Vector3 ground, float arc, string what, float radius = 30f)
        {
            Vector3 from = transform.position;
            leapFrom = from; leapTo = to; clingN = n; clingR = radius; trunkAt = ground; onWall = true;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / LeapSpeed, 0.5f, 1.2f); leapArc = arc;
            hopping = false; watching = null; moveTowardsDestination = false;
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Climb);
            LastWall = what + " at " + to.ToString("F1") + " (" + len.ToString("0.0") + " m, " + (to.y - ground.y).ToString("0.0") + " m up)";
            Plugin.Dbg("Jumping Spider: leaps on to " + LastWall + ".");
        }

        // ---- the flood: where it may not land ----
        private static bool IsWet(Vector3 p) { return StowWeather.Wet(p) || StowWeather.OnShipTop(p); }   // deep water, or up on the ship

        // from PerchUpdate: a spider that seeks the ship (flood, eclipse) moves on from its perch toward it. True = it has moved on.
        private bool PerchTowardGoal()
        {
            if (!StowWeather.Seeks(this)) return false;
            if (Stowaway.TryDoor(this)) return true;
            return SeekByJumps() && Jumping;
        }

        // ---- a per-level list of perches round the ship, for routing ----
        internal struct Perch { public Vector3 Pos, Normal; public bool Wall; public string What; public float Radius; }   // Radius: a pole's (clings round it like a trunk); 0 = flat
        private static readonly List<Perch> perches = new List<Perch>();
        private static int perchKey = int.MinValue;
        internal static float ScanRadius = 90f, ScanStep = 5f;
        internal static string ScanInfo = "not scanned";

        // host: the perches (wall spots, pole spots, ledge and deck tops off the navmesh) within reach of 'from'. Scanned once per
        // landing, round the ship (about 0.1 s on Experimentation), the first time something asks.
        internal static List<Perch> PerchesNear(Vector3 from, float reach)
        {
            var r = new List<Perch>();
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !s.shipHasLanded) return r;
            int key = s.randomMapSeed * 31 + s.currentLevelID;
            if (key != perchKey) { perchKey = key; ScanPerches(); }
            foreach (Perch p in perches) if (Vector3.Distance(p.Pos, from) <= reach) r.Add(p);
            return r;
        }

        internal static void Rescan() { perchKey = int.MinValue; }

        // One key per 2 m cube (x and z with two primes, then y), so a spot already found from another ray isn't added twice.
        // Pole heights (cell * 13 + y) and ledge tops (cell * 7 + 3) get their own key made from the cell's, so they don't clash
        // with the wall spot in the same cube.
        private static long CellKey(Vector3 p) { return ((long)Mathf.RoundToInt(p.x / 2f) * 100003L + Mathf.RoundToInt(p.z / 2f)) * 1009L + Mathf.RoundToInt(p.y / 2f); }

        private static void ScanPerches()
        {
            perches.Clear();
            StartOfRound s = StartOfRound.Instance; if (s == null) return;
            float t0 = Time.realtimeSinceStartup;
            int mask = s.collidersAndRoomMaskAndDefault; Transform ship = s.elevatorTransform;
            Vector3 c = ship != null ? ship.position : Vector3.zero;
            var seen = new HashSet<long>();
            int rays = 0;
            for (float x = -ScanRadius; x <= ScanRadius; x += ScanStep)
                for (float z = -ScanRadius; z <= ScanRadius; z += ScanStep)
                {
                    NavMeshHit nh; if (!NavMesh.SamplePosition(c + new Vector3(x, 0f, z), out nh, ScanStep, NavMesh.AllAreas)) continue;
                    Vector3 o = nh.position;
                    for (int d = 0; d < 8; d++)
                        foreach (float hgt in new[] { 1.5f, 3.2f })
                        {
                            rays++;
                            Vector3 dir = Quaternion.Euler(0f, d * 45f + x * 7f, 0f) * Vector3.forward;   // 8 directions, turned a little more per column
                            RaycastHit h;
                            if (!Physics.Raycast(o + Vector3.up * hgt, dir, out h, 6f, mask, QueryTriggerInteraction.Ignore)) continue;
                            if (Mathf.Abs(h.normal.y) > 0.3f || (ship != null && h.transform.IsChildOf(ship)) || IsCruiser(h.collider)) continue;
                            long cell = CellKey(h.point);
                            if (!seen.Add(cell)) continue;
                            if (GoodSpot(h.point, h.normal, mask)) perches.Add(new Perch { Pos = h.point + h.normal * WallGap, Normal = h.normal, Wall = true, What = h.collider.name });
                            else
                            {
                                Perch pole; if (PoleAt(h, out pole))
                                {
                                    perches.Add(pole);
                                    // higher up the same pole, every 1.5 m, below where the crossarms and wires start
                                    float topY = h.collider.bounds.max.y - 4f;
                                    for (float y = pole.Pos.y + 1.5f; y < topY && y < pole.Pos.y + 9f; y += 1.5f)
                                    {
                                        long pc = cell * 13L + Mathf.RoundToInt(y);
                                        if (seen.Add(pc)) { Perch up = pole; up.Pos = new Vector3(pole.Pos.x, y, pole.Pos.z); perches.Add(up); }
                                    }
                                }
                            }
                            // the top of it, if it is low enough to be a ledge
                            RaycastHit t; Vector3 above = h.point - h.normal * 0.6f + Vector3.up * 3f;
                            if (!Physics.CheckSphere(above, 0.2f, mask, QueryTriggerInteraction.Ignore)
                                && Physics.Raycast(above, Vector3.down, out t, 3.2f, mask, QueryTriggerInteraction.Ignore) && t.normal.y > 0.85f && t.point.y > h.point.y - 0.1f && !IsCruiser(t.collider)
                                && !Physics.CheckSphere(t.point + Vector3.up * 0.6f, 0.4f, mask, QueryTriggerInteraction.Ignore)
                                && !NavMesh.SamplePosition(t.point, out nh, 0.5f, NavMesh.AllAreas))
                            {
                                long tc = cell * 7L + 3L;
                                if (seen.Add(tc)) perches.Add(new Perch { Pos = t.point, Normal = Vector3.up, Wall = false, What = t.collider.name + " (top)" });
                            }
                        }
                }
            // decks: flat tops off the navmesh, seen from above (catwalks, platforms, silo tops, the tops of big rocks)
            for (float x = -ScanRadius; x <= ScanRadius; x += ScanStep * 0.6f)
                for (float z = -ScanRadius; z <= ScanRadius; z += ScanStep * 0.6f)
                {
                    rays++;
                    Vector3 top = c + new Vector3(x, 60f, z); RaycastHit t;
                    if (!Physics.SphereCast(top, 0.3f, Vector3.down, out t, 120f, mask, QueryTriggerInteraction.Ignore) || t.normal.y < 0.85f) continue;
                    if (ship != null && t.transform.IsChildOf(ship)) continue;
                    if (IsCruiser(t.collider)) continue;
                    NavMeshHit nh2; if (NavMesh.SamplePosition(t.point, out nh2, 0.6f, NavMesh.AllAreas)) continue;   // walkable already
                    if (Physics.CheckSphere(t.point + Vector3.up * 0.7f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (!FlatPatch(t.point, Vector3.up, mask, 0.35f)) continue;
                    long cell = CellKey(t.point);
                    if (!seen.Add(cell * 7L + 3L)) continue;
                    perches.Add(new Perch { Pos = t.point, Normal = Vector3.up, Wall = false, What = t.collider.name + " (deck)" });
                }
            int walls = 0, poles = 0; foreach (Perch p in perches) { if (p.Radius > 0f) poles++; else if (p.Wall) walls++; }
            ScanInfo = perches.Count + " perches (" + walls + " wall, " + poles + " pole, " + (perches.Count - walls - poles) + " tops) from " + rays + " rays in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms";
            Plugin.Dbg("Jumping Spider: perch scan round the ship: " + ScanInfo + ".");
        }

        // a thin upright collider (a power pole, a lamp post, a pipe stack): it clings round it like a trunk
        private static bool PoleAt(RaycastHit h, out Perch pole)
        {
            pole = default(Perch);
            Bounds b = h.collider.bounds;
            float w = Mathf.Max(b.size.x, b.size.z);
            if (w > 2.0f || b.size.y < 3f || h.collider is TerrainCollider) return false;
            Vector3 axis = new Vector3(b.center.x, h.point.y, b.center.z);
            Vector3 n = h.point - axis; n.y = 0f; if (n.sqrMagnitude < 1e-4f) return false; n.Normalize();
            float r = Mathf.Clamp(Vector3.Distance(new Vector3(h.point.x, 0f, h.point.z), new Vector3(axis.x, 0f, axis.z)), 0.1f, 0.7f);
            pole = new Perch { Pos = h.point + n * 0.02f, Normal = n, Wall = true, What = h.collider.name + " (pole)", Radius = r };
            return true;
        }

        internal static JumpStep StepFor(Perch p) { return p.Wall ? JumpStep.Wall(p.Pos, p.Normal, 0f, p.Radius) : JumpStep.Ledge(p.Pos); }

        // the jump queue's hook: the scanned perches as extra places to leap to (the weather code keeps it out of the water)
        internal static void InstallWallHooks()
        {
            ExtraJumpSpots = (spider, from, reach) =>
            {
                if (!WallsOn) return null;
                var l = new List<JumpStep>();
                foreach (Perch p in PerchesNear(from, reach)) l.Add(StepFor(p));
                return l;
            };
        }

        // ---- a route of leaps to the ship over the flood water ----
        internal static float RouteGrid = 3f, RouteEvery = 12f;
        internal static int RouteMaxLegs = 8;
        internal static string RouteInfo = "none";
        private float nextRoute;

        private struct Node { public Vector3 At, N; public bool Ground; public Perch P; }

        // Host, from SeekByJumps when the greedy plan stops short: the fewest-leaps route from here (ground or perch) to dry ground
        // by the doors, or null. Flooded moons only, and not more often than every RouteEvery seconds (it is the dearer search).
        internal List<JumpStep> FloodRouteSteps(bool force = false)
        {
            if (!force && (!WallsOn || !StowWeather.Flooded || Time.time < nextRoute)) return null;
            nextRoute = Time.time + RouteEvery;
            Vector3 door = Stowaway.DoorOutside(); if (door == Vector3.zero) return null;
            bool perched = mood == Mood.Perch;
            return PlanRoute(transform.position, perched ? clingN : Vector3.up, !perched, door);
        }

        // Fewest leaps (A*, a leg at most HopFar) from here to dry ground within reach of the doors, over dry ground points, the scanned
        // perches and the ground by the doors; each leg checked as the jump queue will check it when it starts.
        internal List<JumpStep> PlanRoute(Vector3 from, Vector3 fromN, bool fromGround, Vector3 door)
        {
            float t0 = Time.realtimeSinceStartup;
            float reach = Mathf.Min(HopFar, ChainLegMax), arrive = Stowaway.DoorRange * 0.75f;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            var nodes = new List<Node>();
            Collider room = StartOfRound.Instance.shipInnerRoomBounds;
            nodes.Add(new Node { At = from, N = fromN, Ground = fromGround });
            Vector3 mid = (from + door) * 0.5f; float span = Flat(from, door) * 0.5f + reach * 0.5f;
            for (float x = -span; x <= span; x += RouteGrid) for (float z = -span; z <= span; z += RouteGrid)
            {
                NavMeshHit h; if (!NavMesh.SamplePosition(new Vector3(mid.x + x, mid.y, mid.z + z), out h, RouteGrid, NavMesh.AllAreas)) continue;
                if (IsWet(h.position) || (room != null && room.bounds.Contains(h.position))) continue;
                nodes.Add(new Node { At = h.position, N = Vector3.up, Ground = true });
            }
            int groundNodes = nodes.Count;
            foreach (Perch p in PerchesNear(mid, span + reach))
                if (!IsWet(p.Pos + (p.Wall ? Vector3.down * 0.6f : Vector3.zero))) nodes.Add(new Node { At = p.Pos, N = p.Normal, Ground = false, P = p });
            int n = nodes.Count;
            var legs = new int[n]; var prev = new int[n]; var done = new bool[n];
            for (int i = 0; i < n; i++) { legs[i] = int.MaxValue; prev[i] = -1; }
            legs[0] = 0;
            var open = new List<int> { 0 };
            int end = -1, expanded = 0, nearDoor = 0;
            // A* score: legs so far, plus the straight distance left in legs (distance / the longest leg). It never guesses too high,
            // so the route found has the fewest leaps.
            Func<int, float> score = i => legs[i] + Flat(nodes[i].At, door) / reach;
            while (open.Count > 0)
            {
                int bi = 0; for (int k = 1; k < open.Count; k++) if (score(open[k]) < score(open[bi])) bi = k;
                int i = open[bi]; open.RemoveAt(bi);
                if (done[i]) continue; done[i] = true; expanded++;
                Node a = nodes[i];
                if (i > 0 && a.Ground && Flat(a.At, door) <= arrive)
                {
                    nearDoor++;
                    if (!Physics.Linecast(a.At + Vector3.up * 0.8f, door + Vector3.up * 0.8f, mask, QueryTriggerInteraction.Ignore)) { end = i; break; }
                }
                if (legs[i] >= RouteMaxLegs) continue;
                Vector3 start = a.At + a.N * (a.Ground ? 0.6f : 0.5f);
                for (int j = 1; j < n; j++)
                {
                    if (done[j] || legs[j] <= legs[i] + 1) continue;
                    Node b = nodes[j]; float d = Vector3.Distance(a.At, b.At);
                    if (d > reach || d < 2f) continue;
                    float up = b.At.y - a.At.y;
                    if (b.Ground ? (a.Ground && (up > MaxHopUp || up < -MaxHopDown)) : up > 8f) continue;
                    bool clear;
                    if (b.Ground) clear = ArcFree(start, b.At + Vector3.up * 0.6f, a.Ground ? HopArc(a.At, b.At) : PerchArc(d));
                    else
                    {
                        Vector3 bn = b.P.Wall ? b.N : Vector3.up;
                        clear = !Physics.Linecast(start, b.At + bn * 0.03f + bn * 0.4f, mask, QueryTriggerInteraction.Ignore);
                    }
                    if (!clear) continue;
                    legs[j] = legs[i] + 1; prev[j] = i; open.Add(j);
                }
            }
            string took = ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms";
            if (end < 0) { int nearAll = 0; for (int k = 1; k < groundNodes; k++) if (Flat(nodes[k].At, door) <= arrive) nearAll++;
                RouteInfo = "no route (" + groundNodes + " dry ground points (" + nearAll + " by the doors, " + nearDoor + " reached), " + (n - groundNodes) + " dry perches, " + expanded + " looked at, " + took + ")"; Plugin.Dbg("Jumping Spider: flooded moon, " + RouteInfo + "."); return null; }
            var path = new List<int>(); for (int i = end; i > 0; i = prev[i]) path.Insert(0, i);
            var steps = new List<JumpStep>();
            RouteInfo = path.Count + " leaps (" + took + "):";
            foreach (int i in path)
            {
                Node b = nodes[i];
                steps.Add(b.Ground ? JumpStep.Ground(b.At) : StepFor(b.P));
                RouteInfo += " " + (b.Ground ? "ground" : b.P.Radius > 0f ? "pole " + b.P.What : b.P.Wall ? "wall " + b.P.What : "top " + b.P.What) + " " + b.At.ToString("F1") + ";";
            }
            Plugin.Dbg("Jumping Spider: flooded moon, a way over the water to the ship: " + RouteInfo);
            return steps;
        }
    }
}
