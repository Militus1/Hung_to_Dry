// Bob's corner hammock (Trello "Bob's corner hammock"): after a few moons with the crew the named jumper picks a corner of the
// ship's own walls (or the bunk bed, the one piece of furniture that counts) and spins a silk hammock there. Move the bunk bed it
// hangs from and it tears, and he holds that against whoever moved it (JumpingSpiderGrudge.cs). He rests in it between landings and sulks in it
// when sad. Which corner is kept with the save; it is checked again at every landing and a new one picked if something is in the way.
// The host picks and decides; every game draws the hammock from the host's message. The trips to it are the stowaway's own "off
// round the ship" trips (Roam, in JumpingSpiderStowaway.cs), so they already reach every player.
using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class SpiderHammock
    {
        internal const string Name = "HungToDry.JumpingSpiderHammock";
        internal static ConfigEntry<int> AfterMoons;
        private const float Side = 0.85f;           // how much wall a corner must have (m); the vanilla ship has little clear wall
        private const float Span = 1.35f;           // the most the sheet reaches from the corner each way; less where a wall has a ledge in the way
        private const float Sag = 0.38f;            // how far its free edge droops
        private const float In = 0.48f;             // where he lies: this far out along both walls (the ship's corners are cut off)
        private const float MaxWall = 1.6f;         // a wall this near a floor spot counts
        private const int Rays = 16;                // the ship's walls are not all square to it, so it looks all round
        private static readonly float[] Heights = { 1.7f, 1.4f };   // above the floor; the lower one for low rooms

        // the corner, in the ship's own terms (the host picks; every game draws from it)
        internal static bool Has;
        private static Vector3 corner, u, v;        // the corner point on the walls, and the way out along each wall
        private static Vector3 foot;                // the floor spot he hops up from
        internal static float Built;                // 0 = not spun yet, 1 = done
        internal static bool OnBed;                 // host: one side of it is the bunk bed
        private static bool bedSeen;                // the last corner looked at has the bunk bed for a side
        internal static int TornAt = -1;            // host: the moons count when it was torn down by moving the bed: a new one after the next moon

        // host: moons he has been with the crew (kept with the save)
        internal static int Moons;
        private static int brought;                 // host: finds ever carried home for the den, the latest 16 of which show (kept with the save)
        private static ConfigEntry<int> trips;
        internal static int Trips { get { return AfterMoons.Value <= 0 ? 0 : trips.Value; } }
        // the number of finds so far (the den shows the latest 16): what he has brought, or with trips off a few more after every moon as before
        private static int FindCount { get { return Trips > 0 ? brought : Mathf.Min(DebrisMost, Moons * DebrisPerMoon); } }
        private static bool outToday;

        private static GameObject prop;             // the drawn hammock (every game)
        private static Vector3 drawnCorner;
        private static Transform drawnOn;
        private static float drawnBuilt = -1f;
        private static int drawnFinds;
        private static bool drawnShut;              // the den's way in is webbed shut
        private static float nextSend;
        private static bool sentOne;

        internal static void Bind(ConfigFile c)
        {
            AfterMoons = c.BindDoc("Jumping", "PetHammockAfterMoons", 3,
                new ConfigDescription("After this many moons with the crew, the named jumping spider has finished its home and rests there between landings: a funnel web under the lever desk on the plain ship, or a silk hammock in a corner with Wider Ship or 2 Story Ship (0 = never). Only the host's setting matters.", new AcceptableValueRange<int>(0, 30)));
            trips = c.BindDoc("Jumping", "PetDenTripsPerLanding", 3,
                new ConfigDescription("How many times each landing the named jumping spider carries a leaf, grass stem, twig or pebble home to the ship. On the plain ship each one is added to his den (0 = no trips; the den then gains finds by itself after each moon). Only the host's setting matters.", new AcceptableValueRange<int>(0, 10)));
        }

        // there is one to show (a host that switched it off keeps what is saved, but shows nothing)
        internal static bool Shown { get { return Has && (!Net.IsHost || AfterMoons.Value > 0); } }
        // shown and fully spun (the hammock or the den)
        internal static bool Finished { get { return Shown && Built >= 1f; } }

        internal static Vector3 Nest { get { Fit(); return corner + (u + v) * In + Vector3.down * (Drop(In / spanU, In / spanV) - 0.02f); } }   // ship's own

        // how far the sheet reaches along each wall of the corner it hangs in (the same on every machine: it only looks at the ship)
        private static float spanU = Span, spanV = Span;
        private static Vector3 spanCorner = Vector3.positiveInfinity, spanAlong;

        private static void Fit()
        {
            if (Stowaway.Ship == null || (spanCorner == corner && spanAlong == u)) return;
            spanCorner = corner; spanAlong = u;
            spanU = Reach(corner, u, v); spanV = Reach(corner, v, u);
        }

        private static float Reach(Vector3 c, Vector3 along, Vector3 other)
        {
            Transform ship = Stowaway.Ship;
            const float from = 0.45f;
            RaycastHit hit;
            return Physics.Raycast(ship.TransformPoint(c + other * 0.2f + along * from), ship.TransformDirection(along), out hit, Span - from, Mask, QueryTriggerInteraction.Ignore)
                ? from + hit.distance - 0.02f : Span;
        }

        // how far below the corner the sheet is, s of the way along one wall and t along the other
        private static float Drop(float s, float t) { return s + t > 0f ? Sag * 4f * s * t / (s + t) : 0f; }
        internal static Vector3 Foot { get { return foot; } }
        internal static Vector3 Out { get { return (u + v).normalized; } }          // from the corner into the room
        internal static bool IsNest(Vector3 local) { return Shown && (local - Nest).sqrMagnitude < 0.04f; }

        // another game session, a reset, or the spider is gone
        internal static void Reset()
        {
            Has = false; Built = 0f; Gathered = 0; OnBed = false; brought = 0; Moons = 0; TornAt = -1; outToday = false;
            Remove();
        }

        // ---- the save (beside the name; SpiderPetStore) ----
        internal static string Blob()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Moons).Append(';').Append(Has ? 1 : 0).Append(';').Append(Built >= 1f ? 1 : 0).Append(';').Append(OnBed ? 1 : 0);
            // (brought goes last, so a save from before den trips still reads)
            foreach (Vector3 p in new[] { corner, u, v, foot })
                foreach (float f in new[] { p.x, p.y, p.z }) sb.Append(';').Append(f.ToString("R", CultureInfo.InvariantCulture));
            sb.Append(';').Append(brought);
            return sb.ToString();
        }

        internal static void FromBlob(string blob)
        {
            string[] s = (blob ?? "").Split(';');
            const int Fields = 4 + 4 * 3;            // moons, has, built, on the bed, then corner/u/v/foot
            if (s.Length != Fields && s.Length != Fields + 1) return;
            var f = new float[s.Length];
            for (int k = 0; k < s.Length; k++) if (!float.TryParse(s[k], NumberStyles.Float, CultureInfo.InvariantCulture, out f[k])) return;
            Moons = (int)f[0]; Has = f[1] > 0f; Built = f[2] > 0f ? 1f : Den && f[1] > 0f ? DenSoFar(Moons) : 0f; OnBed = f[3] > 0f;
            brought = s.Length > Fields ? (int)f[Fields] : Mathf.Min(DebrisMost, Moons * DebrisPerMoon);      // an older save keeps the finds its den already had
            Gathered = FindCount;
            corner = new Vector3(f[4], f[5], f[6]); u = new Vector3(f[7], f[8], f[9]); v = new Vector3(f[10], f[11], f[12]); foot = new Vector3(f[13], f[14], f[15]);
        }

        // ---- host: counting moons, picking and checking the corner ----
        internal static void CountMoons(StartOfRound s, bool withCrew)
        {
            if (withCrew && s.shipHasLanded && !s.inShipPhase && s.currentLevel != null && s.currentLevel.spawnEnemiesAndScrap) outToday = true;
            if (outToday && s.inShipPhase)
            {
                outToday = false;
                if (withCrew) { Moons++; SpiderSchool.Moon(); Plugin.Dbg("Hammock: " + Moons + " moons with the crew."); }
            }
        }

        // host: the number of the piece he picks up next (on a full den it takes the oldest one's place)
        internal static int NextFind() { return brought; }

        internal static void Brought(int find)
        {
            brought++;
            Gathered = FindCount;
            Plugin.Dbg("Hammock: find " + find + " is home, " + brought + " brought so far.");
        }

        private static int Mask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault; } }

        internal static bool Bed(Component c)
        {
            AutoParentToShip a = c != null ? c.GetComponentInParent<AutoParentToShip>() : null;
            return a != null && a.name.StartsWith("Bunkbeds", StringComparison.Ordinal);
        }

        // a wall of the ship, or the bunk bed (no other furniture, no door), seen from 'from' going 'dir'; 'inward' is the way it faces, laid flat
        private static bool Wall(Vector3 from, Vector3 dir, float reach, out Vector3 at, out Vector3 inward)
        {
            at = inward = Vector3.zero;
            RaycastHit h;
            if (!Physics.Raycast(from, dir, out h, reach, Mask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 up = Stowaway.Ship.up;
            if (Mathf.Abs(Vector3.Dot(h.normal, up)) > 0.45f) return false;           // a floor, a ceiling or a top, not a wall
            Collider c = h.collider;
            if (Bed(c)) bedSeen = true;
            else if (c.GetComponentInParent<AutoParentToShip>() != null || c.GetComponentInParent<PlaceableShipObject>() != null || c.GetComponentInParent<HangarShipDoor>() != null) return false;
            at = h.point;
            inward = Vector3.ProjectOnPlane(h.normal, up).normalized;
            return true;
        }

        // the wall along 'along' from the corner is there: seen from a little way out, 'metres' down it
        private static bool WallAt(Vector3 corner, Vector3 along, Vector3 other, float metres)
        {
            Vector3 inward = Vector3.ProjectOnPlane(other, along).normalized, at, n;
            return Wall(corner + along * metres + inward * 0.3f, -inward, 0.55f, out at, out n);
        }

        // Is the corner (ship's own) still good: both walls there, nothing where the hammock hangs, and a way to get under it.
        // Null if so, otherwise why not. Sets bedSeen.
        internal static string Problem(Vector3 c, Vector3 alongU, Vector3 alongV, Vector3 under)
        {
            Transform ship = Stowaway.Ship;
            Vector3 w = ship.TransformPoint(c), a = ship.TransformDirection(alongU), b = ship.TransformDirection(alongV), up = ship.up;
            bedSeen = false;
            // each wall runs the hammock's whole length
            foreach (float along in new[] { 0.25f, Side - 0.15f })
                if (!WallAt(w, a, b, along) || !WallAt(w, b, a, along)) return "no wall along a side";
            Vector3 nest = ship.TransformPoint(c + (alongU + alongV) * In);
            Collider[] inWay = Physics.OverlapSphere(nest + up * 0.15f, 0.15f, Mask, QueryTriggerInteraction.Ignore);
            if (inWay.Length > 0) return "something where he lies (" + inWay[0].name + ")";
            // the sling's free edge and its middle are clear
            float lu = Reach(c, alongU, alongV), lv = Reach(c, alongV, alongU);
            Vector3 endA = w + a * (0.9f * lu) + b * (0.14f * lv) - up * 0.05f, endB = w + b * (0.9f * lv) + a * (0.14f * lu) - up * 0.05f;
            RaycastHit hit;
            if (Physics.Linecast(endA, endB, out hit, Mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(endB, endA, out hit, Mask, QueryTriggerInteraction.Ignore)
                || Physics.Linecast(nest + up * 0.1f, (endA + endB) * 0.5f, out hit, Mask, QueryTriggerInteraction.Ignore)) return "something across it (" + hit.collider.name + ")";
            if (Vector3.Distance(w, Stowaway.DoorOutside()) < 2.2f) return "by the doors";
            Vector3 below = ship.TransformPoint(under);
            if (Physics.Linecast(below + up * 0.5f, nest + up * 0.15f, out hit, Mask, QueryTriggerInteraction.Ignore)) return "no clear hop up to it (" + hit.collider.name + ")";
            if (!ShipWalk.Stands(below) || !ShipWalk.Reaches(ship.TransformPoint(Stowaway.Corner()), below)) return "he cannot walk under it";
            return null;
        }

        internal static string Problem() { return Problem(corner, u, v, foot); }

        // host: look over the whole floor for corners and take one of them
        internal static bool Pick()
        {
            Transform ship = Stowaway.Ship;
            if (ship == null || !ShipWalk.Ready()) return false;
            float began = Time.realtimeSinceStartup;
            var found = new List<Vector3[]>();
            var bed = new List<bool>();
            var why = new Dictionary<string, int>();
            var at = new List<Vector3>(); var inward = new List<Vector3>();
            Vector3 up = ship.up;
            var floors = ShipWalk.Floors();          // only from a real floor, not from the top of something he can climb on
            foreach (float height in Heights)
            {
                foreach (Vector3 spot in ShipWalk.FloorSpots())
                {
                    float y = ship.InverseTransformPoint(spot).y;
                    if (!floors.Exists(x => Mathf.Abs(x.Key - y) < 0.25f)) continue;
                    Vector3 from = spot + up * height;
                    at.Clear(); inward.Clear();
                    for (int k = 0; k < Rays; k++)
                    {
                        Vector3 p, n;
                        if (Wall(from, Quaternion.AngleAxis(k * 360f / Rays, up) * ship.forward, MaxWall, out p, out n)) { at.Add(p); inward.Add(n); }
                    }
                    for (int i = 0; i < at.Count; i++)
                        for (int j = i + 1; j < at.Count; j++)
                        {
                            // two walls meeting at 60 to 120 degrees
                            float cos = Vector3.Dot(inward[i], inward[j]);
                            if (Mathf.Abs(cos) > 0.5f) continue;
                            // where their two faces cross, at this height
                            float di = Vector3.Dot(at[i] - from, inward[i]), dj = Vector3.Dot(at[j] - from, inward[j]);
                            Vector3 w = from + (inward[i] * (di - cos * dj) + inward[j] * (dj - cos * di)) / (1f - cos * cos);
                            Vector3 c = ship.InverseTransformPoint(w);
                            if (found.Exists(x => (x[0] - c).sqrMagnitude < 0.25f)) continue;
                            // along each face, the way that leads out of the corner
                            Vector3 a = Vector3.Cross(up, inward[i]); if (Vector3.Dot(a, inward[j]) < 0f) a = -a;
                            Vector3 b = Vector3.Cross(up, inward[j]); if (Vector3.Dot(b, inward[i]) < 0f) b = -b;
                            Vector3 alongU = ship.InverseTransformDirection(a), alongV = ship.InverseTransformDirection(b), under = ship.InverseTransformPoint(spot);
                            string problem = Problem(c, alongU, alongV, under);
                            if (problem != null) { int count; why.TryGetValue(problem, out count); why[problem] = count + 1; continue; }
                            found.Add(new[] { c, alongU, alongV, under }); bed.Add(bedSeen);
                        }
                }
                if (found.Count > 0) break;             // the higher height has some: no need for the lower
            }
            if (found.Count == 0)
            {
                var reasons = new List<string>();
                foreach (var p in why) reasons.Add(p.Value + "x " + p.Key);
                Plugin.Log.LogInfo("Hammock: no free corner found (" + ShipWalk.Info + "; " + string.Join(", ", reasons.ToArray()) + ").");
                return false;
            }
            int chosen = UnityEngine.Random.Range(0, found.Count);
            Vector3[] pick = found[chosen];
            corner = pick[0]; u = pick[1]; v = pick[2]; foot = pick[3]; OnBed = bed[chosen]; Has = true; Built = 0f;
            Plugin.Log.LogInfo("Hammock: corner " + corner.ToString("F2") + (OnBed ? " on the bunk bed" : "") + " picked out of " + found.Count + " (" + ((Time.realtimeSinceStartup - began) * 1000f).ToString("0") + " ms).");
            return true;
        }

        // host: something is in the way now: take it down (a new corner is picked in orbit)
        internal static void Recheck()
        {
            if (!Has) return;
            string why = Problem();
            if (why == null) return;
            Plugin.Dbg("Hammock: corner " + corner.ToString("F2") + " is blocked (" + why + "), it comes down.");
            Has = false; Built = 0f;
        }

        // ---- telling the others ----
        internal static void Send()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null || Time.time < nextSend) return;
                if (!Shown && !sentOne) return;
                nextSend = Time.time + (Built > 0f && Built < 1f ? 0.25f : 1f);
                sentOne = Shown;
                using (var w = new Unity.Netcode.FastBufferWriter(64, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(Shown); w.WriteValueSafe(Built); w.WriteValueSafe(corner); w.WriteValueSafe(u); w.WriteValueSafe(v); w.WriteValueSafe(foot); w.WriteValueSafe(Gathered);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Hammock message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                reader.ReadValueSafe(out Has); reader.ReadValueSafe(out Built); reader.ReadValueSafe(out corner);
                reader.ReadValueSafe(out u); reader.ReadValueSafe(out v); reader.ReadValueSafe(out foot); reader.ReadValueSafe(out Gathered);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Hammock message failed: " + e.Message); }
        }

        // ---- drawing (every game) ----
        internal static void Draw()
        {
            Transform ship = Stowaway.Ship;
            if (!Shown || Built <= 0f || ship == null) { Remove(); return; }
            if (prop != null && drawnOn == ship && drawnCorner == corner && Mathf.Abs(Built - drawnBuilt) < 0.02f && drawnFinds == Gathered && drawnShut == Stowaway.DenShut && (Built < 1f || drawnBuilt >= 1f)) return;
            Remove();
            Material silk = Silk();
            if (silk == null) return;
            drawnCorner = corner; drawnOn = ship; drawnBuilt = Built; drawnFinds = Gathered; drawnShut = Stowaway.DenShut;
            prop = new GameObject("HungToDry_Hammock");
            prop.transform.SetParent(ship, false);
            if (Den)
            {
                // drawn in the ship's own axes, from his spot
                prop.transform.localPosition = Stowaway.Corner();
                DrawDen(silk, Mathf.Clamp01(Built), drawnShut);
                return;
            }
            Fit();
            prop.transform.localPosition = corner;

            // the threads first, then the sheet grows from the corner out
            int threads = Mathf.CeilToInt(Mathf.Clamp01(Built / 0.4f) * 5f);
            Vector3 endU = u * spanU, endV = v * spanV;
            Vector3 freeMid = Point(0.5f, 0.5f);
            Vector3[][] lines =
            {
                new[] { endU, Anchor(endU, -v) },
                new[] { endV, Anchor(endV, -u) },
                new[] { Vector3.up * 0.35f, Vector3.zero, freeMid },
                new[] { endU, Point(0.75f, 0.25f), freeMid },
                new[] { freeMid, Point(0.25f, 0.75f), endV },
            };
            for (int i = 0; i < threads; i++) Thread(silk, lines[i]);
            float grown = Mathf.Clamp01((Built - 0.3f) / 0.7f);
            if (grown > 0f) Sheet(silk, grown);
        }

        // a point of the sheet: s out along one wall, t along the other (both 0..1, s+t <= 1), from the corner
        private static Vector3 Point(float s, float t)
        {
            return u * (s * spanU) + v * (t * spanV) + Vector3.down * Drop(s, t);
        }

        // where the thread from a free end of the sheet is stuck: the wall beside it, else the ceiling (from the corner, ship's own)
        private static Vector3 Anchor(Vector3 end, Vector3 toWall)
        {
            Transform ship = prop.transform.parent;
            Vector3 from = ship.TransformPoint(drawnCorner + end);
            RaycastHit hit;
            foreach (Vector3 way in new[] { toWall + Vector3.up * 0.6f, Vector3.up })
                if (Physics.Raycast(from, ship.TransformDirection(way.normalized), out hit, 2.5f, Mask, QueryTriggerInteraction.Ignore))
                    return ship.InverseTransformPoint(hit.point) - drawnCorner;
            return end + Vector3.up * 0.4f;
        }

        private static void Thread(Material silk, Vector3[] points, float width = 0.12f)
        {
            GameObject g = new GameObject("HammockThread");
            g.transform.SetParent(prop.transform, false);
            LineRenderer l = g.AddComponent<LineRenderer>();
            l.useWorldSpace = false;
            l.generateLightingData = true;                      // (without it the lit silk shades black from some sides)
            l.positionCount = points.Length;
            l.SetPositions(points);
            l.sharedMaterial = silk;
            l.startWidth = l.endWidth = width;
            l.textureMode = LineTextureMode.Tile;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // the sling: two layers of fibres crossing, each seen from both sides
        private static void Sheet(Material silk, float grown)
        {
            const int N = 8;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int layer = 0; layer < 2; layer++)
                for (int side = 0; side < 2; side++)
                {
                    var index = new int[N + 1, N + 1];
                    for (int i = 0; i <= N; i++)
                        for (int j = 0; i + j <= N; j++)
                        {
                            float s = grown * i / N, t = grown * j / N;
                            index[i, j] = verts.Count;
                            verts.Add(Point(s, t) + Vector3.up * (layer * 0.012f));
                            uvs.Add(layer == 0 ? new Vector2(s * 1.6f, t * 2f) : new Vector2(t * 1.6f, s * 2f));
                        }
                    // the two sides wind opposite ways
                    for (int i = 0; i < N; i++)
                        for (int j = 0; i + j < N; j++)
                        {
                            Triangle(tris, verts, index[i, j], index[i + 1, j], index[i, j + 1], side == 0);
                            if (i + j < N - 1) Triangle(tris, verts, index[i + 1, j], index[i + 1, j + 1], index[i, j + 1], side == 0);
                        }
                }
            Hang(silk, verts, uvs, tris, "HammockSheet");
        }

        private static void Hang(Material silk, List<Vector3> verts, List<Vector2> uvs, List<int> tris, string name)
        {
            var mesh = new Mesh { name = "HungToDry_" + name };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            GameObject g = new GameObject(name);
            g.transform.SetParent(prop.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = silk;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Triangle(List<int> tris, List<Vector3> verts, int a, int b, int c, bool up)
        {
            bool facesUp = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).y > 0f;
            bool keepOrder = facesUp == up;
            tris.Add(a); tris.Add(keepOrder ? b : c); tris.Add(keepOrder ? c : b);
        }

        private static void Remove()
        {
            if (prop == null) return;
            foreach (MeshFilter f in prop.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) UnityEngine.Object.Destroy(f.sharedMesh);
            UnityEngine.Object.Destroy(prop);
            prop = null; drawnBuilt = -1f;
        }

        // the cobweb silk the spiders' ropes use, made from the game's own rope material
        private static Material silkCache;
        private static bool silkLooked;
        private static Material Silk()
        {
            if (silkCache != null || silkLooked) return silkCache;
            silkLooked = true;
            EnemyType bunker = BunkerSpiderType.Get();
            foreach (EnemyType t in bunker != null ? new[] { bunker } : System.Array.Empty<EnemyType>())
            {
                SandSpiderAI spider = t != null && t.enemyPrefab != null ? t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
                if (spider == null || spider.hangBodyPhysicsPrefab == null) continue;
                LineRenderer l = spider.hangBodyPhysicsPrefab.GetComponentInChildren<LineRenderer>(true);
                if (l != null) silkCache = WebSilk.Gauze(l.sharedMaterial) ?? l.sharedMaterial;
                break;
            }
            if (silkCache == null) { silkLooked = false; Plugin.Dbg("Hammock: the game's silk was not found yet."); }
            return silkCache;
        }
    }

    // ---- his trips to it (host) ----
    internal static partial class Stowaway
    {
        private const byte RoamHammock = 6, RoamSpin = 7;       // two more trip kinds (0-5 are the others)
        internal static float HammockStayMin = 60f, HammockStayMax = 150f, HammockAwayMin = 20f, HammockAwayMax = 45f;
        internal static float SpinTime = 8f;                    // seconds to spin it
        private const float HammockHop = 0.35f;                 // the arc of the hop up and down
        private const float SulkStay = 600f;                    // sulking, he lies there this long at a time
        private static float hammockAt;                         // when he next goes up
        private static float spinFrom;                          // how much was spun when this spinning trip began
        private static bool landedSeen;
        private static StartOfRound hammockFor;

        // for other features (the grudge): is there a finished hammock, is he in it, and send him to it
        internal static bool HasHammock { get { return !SpiderHammock.Den && SpiderHammock.Finished; } }
        // his den under the desk is made and he is at home in it
        private static bool Denned { get { return SpiderHammock.Den && SpiderHammock.Finished && state == State.Aboard; } }
        // off up to the hammock or spinning it
        private static bool OnHammockTrip { get { return state == State.Roam && (roamKind == RoamHammock || roamKind == RoamSpin); } }
        internal static bool InHammock { get { return HasHammock && prop != null && SpiderHammock.IsNest(prop.transform.localPosition); } }
        // host: go and lie in it for this long (from wherever he is aboard); false if he cannot now
        internal static bool GoToHammock(float seconds)
        {
            if (!Net.IsHost || !HasHammock || prop == null || Ship == null || hidden || dance != SpiderDancing.None || fetchDone != null) return false;
            if (state != State.Aboard && state != State.Roam) return false;
            Vector3 corner = Ship.TransformPoint(Corner()), from = state == State.Roam ? prop.transform.position : corner;
            Vector3 foot = Ship.TransformPoint(SpiderHammock.Foot), nest = Ship.TransformPoint(SpiderHammock.Nest), still = nest + Ship.up * 0.001f;
            bool there = InHammock;                  // already lying in it: just stay on
            roamKind = RoamHammock; roamWho = NoRider; greet = false;
            if (there) SetPath(State.Roam, new[] { nest, still, foot, corner }, new[] { -seconds, HammockHop, 0f });
            else SetPath(State.Roam, new[] { from, foot, nest, still, foot, corner }, new[] { 0f, HammockHop, -seconds, HammockHop, 0f });
            hammockAt = Time.time + seconds + UnityEngine.Random.Range(HammockAwayMin, HammockAwayMax);
            Plugin.Dbg("Hammock: " + SpiderPet.Name + " goes up to it for " + seconds.ToString("0") + " s.");
            return true;
        }

        // host: a player moved or stored the bunk bed. If it was one of its sides the hammock tears, and he holds it against them
        internal static void HammockBedMoved(PlayerControllerB by)
        {
            if (!SpiderHammock.Has || !SpiderHammock.OnBed || !SpiderPet.Named) return;
            if (prop != null && Ship != null)
            {
                Vector3 here = prop.transform.position, home = Ship.TransformPoint(Corner());
                if (OnHammockTrip) SetPath(State.Fetch, new[] { here, home }, new[] { 0f });
                else if (state == State.Mourn && InHammock) StartMourn(new[] { here, home }, new[] { 0f });
            }
            SpiderHammock.Has = false; SpiderHammock.Built = 0f; SpiderHammock.TornAt = SpiderHammock.Moons;
            Plugin.Log.LogInfo("Hammock: " + (by != null ? by.playerUsername : "somebody") + " moved the bunk bed, it tears.");
            SpiderGrudge.Start(by);
        }

        private static void Spin()
        {
            Vector3 corner = Ship.TransformPoint(Corner()), foot = Ship.TransformPoint(SpiderHammock.Foot);
            spinFrom = SpiderHammock.Built;
            roamKind = RoamSpin; roamWho = NoRider; greet = false;
            SetPath(State.Roam, new[] { corner, foot, foot + Ship.up * 0.001f, corner }, new[] { 0f, -Mathf.Max(1f, SpinTime * (1f - spinFrom)), 0f });
            Plugin.Dbg("Hammock: " + SpiderPet.Name + " goes to spin it.");
        }

        // ---- the den's way in and out ----
        private const float MouthOut = 1.1f;                    // where he turns round: this far out in front of his spot, clear of the web
        private const float TurnTime = 1.7f;                    // long enough to swing right round
        private const byte RoamDoorstep = 9;                    // one more trip kind: out to the mouth to greet (8 is RoamFeast)
        private const float DoorstepTime = 4f, DoorwayClear = 0.7f;
        private static Vector3 DenMouth { get { return Corner() + Vector3.left * MouthOut; } }   // ship's own
        private static bool AtDenMouth(Vector3 p) { return (p - DenMouth).sqrMagnitude < 0.01f; }

        // Host: with the den up, he goes out and in by its mouth. Coming home he stops there, turns round and backs in (turning inside,
        // his rear went through the silk; Militus, 12 Dec 2026).
        private static void DenDoor(Transform ship, ref Vector3[] world, ref float[] legArcs)
        {
            if (!SpiderHammock.Den || !SpiderHammock.Shown || SpiderHammock.Built <= 0.3f || world.Length < 2 || world.Length + 3 > MaxPoints) return;
            var w = new List<Vector3>(world); var a = new List<float>();
            for (int k = 0; k < world.Length - 1; k++) a.Add(legArcs != null && k < legArcs.Length ? legArcs[k] : 0.6f);
            Vector3 home = ship.TransformPoint(Corner()), mouth = ship.TransformPoint(DenMouth);
            Func<Vector3, bool> isHome = p => (p - home).sqrMagnitude < 0.01f;
            bool arrives = isHome(w[w.Count - 1]) && !isHome(w[w.Count - 2]) && a[a.Count - 1] >= 0f;
            if (isHome(w[0]) && !isHome(w[1]) && a[0] >= 0f) { w.Insert(1, mouth); a.Insert(0, 0f); }
            if (arrives)
            {
                w[w.Count - 1] = mouth;                                                       // the last leg now ends out here
                w.Add(ship.TransformPoint(DenMouth + Vector3.left * 0.001f)); a.Add(-TurnTime);   // round he goes
                w.Add(home); a.Add(0f);                                                       // and back in
            }
            world = w.ToArray(); legArcs = a.ToArray();
        }

        // Host: loafing in the finished den swallows his greeting, so he steps out to the mouth for it, waves, and backs in again.
        // Not with somebody standing in the doorway.
        private static void GreetAtDoor(StartOfRound s)
        {
            if (!Denned || s.shipIsLeaving || fetchDone != null) return;
            Vector3 home = Ship.TransformPoint(Corner()), mouth = Ship.TransformPoint(DenMouth);
            foreach (PlayerControllerB p in s.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && Vector3.ProjectOnPlane(p.transform.position - mouth, Ship.up).sqrMagnitude < DoorwayClear * DoorwayClear) return;
            roamKind = RoamDoorstep; roamWho = NoRider;
            SetPath(State.Roam, new[] { home, mouth, mouth + Ship.up * 0.001f, home }, new[] { 0f, -DoorstepTime, 0f });
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " steps out of the den to say hello.");
        }

        // the den's way in is webbed shut while he sulks at home
        internal static bool DenShut { get { return Denned && Sulking; } }

        // every game: while the way in is webbed shut, his prompt sits on the doorway, so looking at it says he is sulking
        private static void DoorwayPrompt()
        {
            bool shut = DenShut;
            Transform t = trigger.transform;
            if (shut) t.SetPositionAndRotation(Ship.TransformPoint(Corner() + DoorwayAt), Ship.rotation);
            else { t.localPosition = PromptAt; t.localRotation = Quaternion.identity; }
            trigger.GetComponent<BoxCollider>().size = shut ? DoorwaySize / Size : PromptSize;   // (the prop is drawn at Size under the desk)
            if (!shut) return;
            string sulking = SpiderPet.Name + " is sulking";
            trigger.hoverTip = sulking + "\n" + trigger.hoverTip;        // (petting, a gift or an apology still work from there)
            trigger.disabledHoverTip = sulking;
        }

        // Host: a way that starts up in the hammock and walks off goes by the floor under it (a hop down first), not through the air
        private static void LeaveNest(Transform ship, ref Vector3[] world, ref float[] legArcs)
        {
            if (world.Length < 2 || legArcs == null || legArcs.Length == 0 || legArcs[0] != 0f) return;
            Vector3 foot = ship.TransformPoint(SpiderHammock.Foot);
            if (!SpiderHammock.IsNest(ship.InverseTransformPoint(world[0])) || SpiderHammock.IsNest(ship.InverseTransformPoint(world[1]))) return;
            var w = new List<Vector3>(world); var a = new List<float>(legArcs);
            if ((world[1] - foot).sqrMagnitude < 0.01f) a[0] = HammockHop;
            else { w.Insert(1, foot); a.Insert(0, HammockHop); }
            world = w.ToArray(); legArcs = a.ToArray();
        }

        // the floor under the hammock if he is up in it, otherwise where he is
        private static Vector3 Grounded(Vector3 here) { return InHammock ? Ship.TransformPoint(SpiderHammock.Foot) : here; }

        // every frame, host
        private static void HammockTick(StartOfRound s)
        {
            if (s != hammockFor) { hammockFor = s; hammockAt = Time.time + 8f; landedSeen = false; }   // (a moment for a loaded ship's furniture)
            if (!SpiderPet.Named || SpiderHammock.AfterMoons.Value <= 0 || Ship == null) return;
            SpiderHammock.CountMoons(s, Taken || SpiderPet.Roamer != null);

            // the plain ship: no trips, he builds the den round himself where he sits, a bit more (and another find) after every moon
            if (SpiderHammock.Den)
            {
                if (s.inShipPhase && state == State.Aboard && !hidden) SpiderHammock.BuildDen(Time.deltaTime / Mathf.Max(1f, SpinTime));
                return;
            }

            // every landing: still up there (or off to it), he comes back to his spot, ready for the doors; then is the corner still clear
            bool landed = s.shipHasLanded && !s.inShipPhase && !s.shipIsLeaving;
            if (landed && !landedSeen)
            {
                if (OnHammockTrip && prop != null)
                    SetPath(State.Fetch, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
                SpiderHammock.Recheck();
            }
            landedSeen = landed;

            if (state == State.Roam && roamKind == RoamSpin)
            {
                float t = (Time.time - since - UntilStand()) / Mathf.Max(1f, SpinTime * (1f - spinFrom));
                SpiderHammock.Built = Mathf.Max(SpiderHammock.Built, Mathf.Lerp(spinFrom, 1f, t));
                if (SpiderHammock.Built >= 1f) hammockAt = 0f;          // done: straight up into it next
            }

            if (Arriving(s) || !s.inShipPhase) { hammockAt = Time.time + 5f; return; }  // the end of the day: he turns in soon after take-off
            // cross with somebody (JumpingSpiderGrudge.cs): straight to his hammock to sulk, and he stays there
            bool free = state == State.Aboard && !hidden && prop != null && !s.shipIsLeaving && !s.firingPlayersCutsceneRunning && dance == SpiderDancing.None && fetchDone == null && !greet;
            if (!free) return;
            if (Sulking && HasHammock && SpiderHammock.Problem() == null) { GoToHammock(SulkStay); return; }
            if (Time.time < hammockAt) return;

            if (SpiderHammock.Has) SpiderHammock.Recheck();
            else if (SpiderHammock.Moons >= SpiderHammock.AfterMoons.Value && SpiderHammock.Moons != SpiderHammock.TornAt && !SpiderHammock.Pick()) hammockAt = Time.time + 60f;
            if (!SpiderHammock.Has) return;
            if (SpiderHammock.Built < 1f) Spin();
            else GoToHammock(UnityEngine.Random.Range(HammockStayMin, HammockStayMax));
        }
    }

    // moving or storing furniture: the host hears it from the game's own server calls (each runs on the host for every player)
    [HarmonyLib.HarmonyPatch(typeof(ShipBuildModeManager))]
    internal static class HammockBedPatch
    {
        private static void Moved(Unity.Netcode.NetworkObjectReference objectRef, int by)
        {
            try
            {
                Unity.Netcode.NetworkObject no;
                StartOfRound s = StartOfRound.Instance;
                if (!Net.IsHost || s == null || by < 0 || by >= s.allPlayerScripts.Length || !objectRef.TryGet(out no) || !SpiderHammock.Bed(no)) return;
                Stowaway.HammockBedMoved(s.allPlayerScripts[by]);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: hammock bed check failed (" + e.Message + ")"); }
        }

        [HarmonyLib.HarmonyPatch(nameof(ShipBuildModeManager.PlaceShipObjectServerRpc)), HarmonyLib.HarmonyPostfix]
        private static void Placed(Unity.Netcode.NetworkObjectReference objectRef, int playerWhoMoved) { Moved(objectRef, playerWhoMoved); }

        [HarmonyLib.HarmonyPatch(nameof(ShipBuildModeManager.StoreObjectServerRpc)), HarmonyLib.HarmonyPostfix]
        private static void Stored(Unity.Netcode.NetworkObjectReference objectRef, int playerWhoStored) { Moved(objectRef, playerWhoStored); }
    }
}
