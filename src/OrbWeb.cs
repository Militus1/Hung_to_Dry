// The orb weaver's big web (Militus, 15 Dec 2026: "orb weavers are known for building those big webs, any way to incorporate?").
// A vertical wheel web in a tall facility room, as wide as the room (wall to wall, 12 m at most), its top fixed to the ceiling and its
// bottom edge 2.4 m above the floor so people can walk underneath. Orb webs are lopsided (research, NOTES.md "orbweaver-plan-v2"):
// the lower half is bigger and the hub sits about 42% down from the top.
//
// The host works the webs out once (OrbWebs.PlaceAll) and sends them in one named message, so every game draws the same web
// (OrbWebs.OnWeb), and a joiner gets them when it joins (SendAllTo). Each web is ONE mesh of thin double-sided ribbons made with the
// game's own cobweb silk material (WebSilk): about 3k triangles, one draw call, switched off beyond ViewMeters. Silk-wrapped
// bundles hang in and around it (OrbWebCocoons): two more draw calls (the bundles, their threads).
// Log tag: [ORBWEB]. Test helpers: OrbWeaverTest.cs.
using System;
using System.Collections.Generic;
using DunGen;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // Settings of the orb weaver (bound from Plugin.cs, one call).
    internal static class OrbWeaverSettings
    {
        internal static BepInEx.Configuration.ConfigEntry<bool> Enabled, Slow, InCatwalkRooms, RebuildEvening, Listens;
        internal static BepInEx.Configuration.ConfigEntry<float> MinCeiling, MinWidth, MaxWidth, Clearance, Visibility, CondensationChance, HeightOverWalkway, HideSeconds, RestSeconds, StuckSeconds, DescentSpeed, QuietSeconds;
        internal static BepInEx.Configuration.ConfigEntry<int> PerInterior, EveningHour;

        internal static void Bind(BepInEx.Configuration.ConfigFile c)
        {
            Enabled = c.BindDoc("OrbWeaver", "OrbWeaverEnabled", true,
                "Orb weavers: in the tall rooms of the facility, a spider hangs head-down at the middle of a huge web and waits for anyone who is not paying attention. Off = no orb weavers and no webs.");
            PerInterior = c.BindDoc("OrbWeaver", "OrbWeaverPerInterior", 2,
                new BepInEx.Configuration.ConfigDescription("Most orb weaver webs in one facility (one per tall room).", new BepInEx.Configuration.AcceptableValueRange<int>(0, 6)));
            MinCeiling = c.BindDoc("OrbWeaver", "OrbWeaverMinCeiling", 8f,
                new BepInEx.Configuration.ConfigDescription("Metres. A room needs a ceiling this high over the spot to hold a web.", new BepInEx.Configuration.AcceptableValueRange<float>(6f, 30f)));
            MinWidth = c.BindDoc("OrbWeaver", "OrbWebMinWidth", 7f,
                new BepInEx.Configuration.ConfigDescription("Metres. A room where the web cannot be at least this wide gets none.", new BepInEx.Configuration.AcceptableValueRange<float>(4f, 20f)));
            MaxWidth = c.BindDoc("OrbWeaver", "OrbWebMaxWidth", 40f,
                new BepInEx.Configuration.ConfigDescription("Metres. The web spans the room wall to wall, but never wider than this.", new BepInEx.Configuration.AcceptableValueRange<float>(6f, 60f)));
            Clearance = c.BindDoc("OrbWeaver", "OrbWebClearance", 3f,
                new BepInEx.Configuration.ConfigDescription("Metres. How high above the floor the bottom edge of the web hangs (people walk under it; a standing player's eyes are about 2.35 m up, so less than 2.6 is rejected).", new BepInEx.Configuration.AcceptableValueRange<float>(2.6f, 6f)));
            Visibility = c.BindDoc("OrbWeaver", "OrbWebVisibility", 0.35f,
                new BepInEx.Configuration.ConfigDescription("How easy the web is to see: 1 = bright white silk with full-width strands, lower = darker, greyer, thinner silk that is easy to walk into. Each game draws its own.", new BepInEx.Configuration.AcceptableValueRange<float>(0.05f, 1f)));
            InCatwalkRooms = c.BindDoc("OrbWeaver", "OrbWebInCatwalkRooms", true,
                "The Facility's only tall rooms are its catwalk and stair rooms, so webs may go there too (only on a clear flat floor, and never through a catwalk or railing). Off = webs only in tall rooms without catwalks.");
            HeightOverWalkway = c.BindDoc("OrbWeaver", "OrbWebHeightOverWalkway", 6f,
                new BepInEx.Configuration.ConfigDescription("Metres. A web must hang at least this high above the walkways and floors players can stand on beside and under it, catwalks included; a room where it cannot gets none, unless no room in the facility can: then rooms with 4 m or more are used. Higher = fewer rooms. 0 = no limit.", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 20f)));
            HideSeconds = c.BindDoc("OrbWeaver", "OrbHideSeconds", 10f,
                new BepInEx.Configuration.ConfigDescription("Seconds the spider hides curled up on the floor after being hit or stunned, before it climbs back.", new BepInEx.Configuration.AcceptableValueRange<float>(2f, 60f)));
            RestSeconds = c.BindDoc("OrbWeaver", "OrbRestSeconds", 12f,
                new BepInEx.Configuration.ConfigDescription("Seconds the spider rests at the hub after a snatch before it will drop again.", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 120f)));
            StuckSeconds = c.BindDoc("OrbWeaver", "OrbStuckSeconds", 20f,
                new BepInEx.Configuration.ConfigDescription("Seconds a snatched player stays stuck to the sheet in their cocoon before the struggle prompt appears. Fill the bar and the cocoon drops on a silk line to just above the floor, where the crew can cut it down (the death timer starts then). The host's setting counts for everyone; if they never struggle it lets go on its own 60 seconds after the prompt.", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 120f)));
            CondensationChance = c.BindDoc("OrbWeaver", "OrbWebCondensationChance", 0.4f,
                new BepInEx.Configuration.ConfigDescription("Chance that a facility is damp. In a damp facility condensation beads on the orb weaver webs, so they glint when a torch falls on them. 0 = never, 1 = always.", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 1f)));
            RebuildEvening = c.BindDoc("OrbWeaver", "OrbRebuildEvening", true,
                "Each evening the orb weaver takes down its web and spins a fresh one (different torn gaps). While it works the web cannot be touched and the spider does not drop. Off = the web stays as it was.");
            EveningHour = c.BindDoc("OrbWeaver", "OrbEveningHour", 18,
                new BepInEx.Configuration.ConfigDescription("The hour on the in-game clock (24-hour, 18 = 6 PM) from which the orb weaver rebuilds its web, once it is idle at the hub. Landing after this hour leaves the web as it is.", new BepInEx.Configuration.AcceptableValueRange<int>(10, 23)));
            DescentSpeed = c.BindDoc("OrbWeaver", "OrbDescentSpeed", 1f,
                new BepInEx.Configuration.ConfigDescription("How fast the spider climbs down its line when it drops on a player: 1 = normal, 2 = twice as fast, 0.5 = half as fast. A slower drop gives the player more time to get away.", new BepInEx.Configuration.AcceptableValueRange<float>(0.25f, 4f)));
            Listens = c.BindDoc("OrbWeaver", "OrbWebListens", true,
                "The orb weaver hunts by sound and movement: under its web, running is caught almost at once and walking or talking soon after, while crouching or standing still in silence is safe for a while. Touching the web still sets it off. Off = it drops on anyone under the web. The host's setting counts.");
            QuietSeconds = c.BindDoc("OrbWeaver", "OrbQuietSeconds", 20f,
                new BepInEx.Configuration.ConfigDescription("With OrbWebListens on: seconds a crouching or motionless, silent player can stay under an orb web before the spider finds them anyway. 0 = staying quiet is always safe. The host's setting counts.", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 120f)));
            Slow = c.BindDoc("OrbWeaver", "OrbWebSlow", true,
                "Touching an orb web slows you by 30% for 2 seconds (it never holds you). Off = touching only sets off the spider.");
        }
    }

    internal sealed class OrbWeb
    {
        internal int Id;
        // The web is a FLAT sheet strung across the room just under the ceiling (Militus, 15 Dec: "horizontally across an expanse").
        internal Vector3 Hub, Right;          // Hub: the sheet's middle (its height is the sheet's height); Right: unit vector along the sheet, horizontal
        internal float HalfL, HalfR;          // metres from the hub to the sheet's edge along -Right / +Right
        internal float HalfB, HalfF;          // metres from the hub to the sheet's edge along -Fwd / +Fwd (Fwd = the horizontal direction across Right)
        internal float Floor;                 // world height of the floor under the hub
        internal float[] Anchor = new float[5]; // frame lines: out past the edge along +Right, -Right, +Fwd, -Fwd; and up to the ceiling
        internal int Seed;
        internal GameObject Root;
        internal int Triangles;
        internal bool Rebuilding;             // the evening rebuild is under way (OrbEvening): no touching, the spider stays put

        internal Vector3 Normal { get { return Vector3.up; } }
        internal Vector3 Fwd { get { return Vector3.Cross(Vector3.up, Right).normalized; } }
        internal float Height { get { return Hub.y - Floor; } }    // how high the sheet hangs over the floor
        internal float Width { get { return HalfL + HalfR; } }
        internal float Depth { get { return HalfB + HalfF; } }

        // The edge of the sheet in the direction of angle th (0 = +Right, 90 = +Fwd), a fuller shape than an ellipse so it reaches the corners.
        internal Vector3 Outline(float th)
        {
            float c = Mathf.Cos(th), s = Mathf.Sin(th);
            float a = c >= 0f ? HalfR : HalfL;
            float b = s >= 0f ? HalfF : HalfB;
            float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.77f);
            float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.77f);
            return Hub + Right * (x * a) + Fwd * (y * b);
        }

        // Where p lies in the sheet's own coordinates, scaled so the outline is at 1 (the same superellipse Outline draws).
        internal float Reach(Vector3 p)
        {
            Vector3 d = p - Hub;
            float x = Vector3.Dot(d, Right), y = Vector3.Dot(d, Fwd);
            float u = x / Mathf.Max(0.1f, x >= 0f ? HalfR : HalfL), v = y / Mathf.Max(0.1f, y >= 0f ? HalfF : HalfB);
            return Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 2.6f) + Mathf.Pow(Mathf.Abs(v), 2.6f), 1f / 2.6f);
        }

        // The strand layout (shared with OrbWebs.Build): radial spokes and one sticky spiral from f = 0.10 to 0.98 of the way to the edge.
        internal const int Radials = 24, PerTurn = 18, Turns = 14;

        // The point on the nearest strand (a radial spoke or the spiral) to p, on the sheet's plane. The web is a plain mesh with no collider
        // and its strands follow a formula, so this is calculated, not raycast (the torn gaps and the small sag are ignored).
        internal Vector3 NearestStrand(Vector3 p)
        {
            Vector3 d = p - Hub;
            float x = Vector3.Dot(d, Right), y = Vector3.Dot(d, Fwd);
            float u = x / Mathf.Max(0.1f, x >= 0f ? HalfR : HalfL), v = y / Mathf.Max(0.1f, y >= 0f ? HalfF : HalfB);
            float f = Mathf.Clamp(Reach(p), 0.05f, 1f);
            // the outline parameter whose ray from the hub passes through p (Outline's x = cos^0.77, y = sin^0.77)
            float th = Mathf.Atan2(Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 1f / 0.77f), Mathf.Sign(u) * Mathf.Pow(Mathf.Abs(u), 1f / 0.77f));
            if (th < 0f) th += Mathf.PI * 2f;
            Vector3 flat = new Vector3(p.x, Hub.y, p.z), best = flat; float bestD = float.MaxValue;
            // nearest spoke, at p's own distance from the hub
            float step = Mathf.PI * 2f / Radials;
            Vector3 s = Vector3.Lerp(Hub, Outline(Mathf.Round(th / step) * step), f);
            bestD = (s - flat).sqrMagnitude; best = s;
            // nearest turn of the spiral at p's own angle
            float turnsAt = th / (Mathf.PI * 2f);
            for (int j = 0; j < Turns; j++)
            {
                float fs = 0.10f + 0.88f * (turnsAt + j) / Turns;
                if (fs > 0.98f) break;
                Vector3 c = Vector3.Lerp(Hub, Outline(th), fs);
                float dd = (c - flat).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = c; }
            }
            best.y = Hub.y;
            return best;
        }
    }

    internal static class OrbWebs
    {
        internal const string Name = "HungToDry.OrbWeb";
        internal const float ViewMeters = 60f;
        internal static readonly Dictionary<int, OrbWeb> All = new Dictionary<int, OrbWeb>();
        private static int levelKey = int.MinValue;
        private static int placedKey = int.MinValue;
        // the round is over: the same moon and seed next time is a new level, not the level message arriving twice
        internal static void NewRound() { placedKey = int.MinValue; }

        internal static bool Enabled { get { return OrbWeaverSettings.Enabled != null && OrbWeaverSettings.Enabled.Value; } }

        // Vanilla's mineshaft is dungeon type 4, flow "Level3Flow" (the test kit's forced interiors keep only one flow, so the name is checked too).
        private static bool InMineshaft()
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null) return false;
            if (rm.currentDungeonType == 4) return true;
            var flow = rm.dungeonGenerator != null && rm.dungeonGenerator.Generator != null ? rm.dungeonGenerator.Generator.DungeonFlow : null;
            return flow != null && flow.name == "Level3Flow";
        }
        // ---------------- placing (host, once the level is built)
        internal static void PlaceAll()
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (!Net.IsHost || sor == null || sor.currentLevel == null) return;
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;
                if (key == placedKey) return;   // the level message reaches the host twice
                placedKey = key;
                Clear();
                levelKey = key;
                if (!Enabled || !sor.currentLevel.spawnEnemiesAndScrap) { Send(null); return; }
                if (InMineshaft())   // no orb weavers in the mineshaft (Militus, 17 Dec)
                {
                    Plugin.Log.LogInfo("[ORBWEB] mineshaft interior: no orb webs or spiders.");
                    Send(null); return;
                }
                List<OrbWeb> picked = Pick();
                int id = 1;
                foreach (OrbWeb w in picked) { w.Id = id++; w.Seed = UnityEngine.Random.Range(1, int.MaxValue); Build(w); All[w.Id] = w; }
                Send(null);
                OrbWeaverEntity.SpawnAll(picked);
                Stats.Placed("orb_web", true, picked.Count);
                if (picked.Count == 0) { Stats.Placed("orb_web", false); if (OrbWeaverSettings.PerInterior.Value > 0) CountWhyNone(); }
                foreach (OrbWeb w in picked)
                    Plugin.Log.LogInfo("[ORBWEB] web " + w.Id + " placed: hub " + w.Hub.ToString("F1") + ", " + w.Width.ToString("0.0") + " x " + w.Depth.ToString("0.0")
                        + " m flat sheet, " + w.Height.ToString("0.0") + " m over the floor (sheet y " + w.Hub.y.ToString("0.0") + ", floor y " + w.Floor.ToString("0.0") + "), " + w.Triangles + " triangles.");
                if (picked.Count == 0) Plugin.Log.LogInfo("[ORBWEB] no tall room with room for a web on this moon.");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E014] [ORBWEB] placing failed: " + e); }
        }

        internal static void Clear()
        {
            foreach (OrbWeb w in All.Values) if (w.Root != null) UnityEngine.Object.Destroy(w.Root);
            All.Clear();
            OrbEvening.Reset();
        }

        // ---------------- picking the rooms
        // Used only when no room on the landing passes OrbWebHeightOverWalkway: mansion rooms hang 4.3 to 4.8 m over their walkways, so the
        // 6 m default left mansions with no orb weavers at all (26 Dec, test logs).
        private const float BackupOverWalkway = 4f;

        // why, for the play stats. Each name is written out: make_receiver.py reads them here, and the script refuses a name it lacks.
        private static void CountWhyNone()
        {
            switch (whyNone)
            {
                case "height": Stats.Placed("orb_web_height", false); break;
                case "fit": Stats.Placed("orb_web_fit", false); break;
                case "door": Stats.Placed("orb_web_door", false); break;
                case "ceiling": Stats.Placed("orb_web_ceiling", false); break;
                default: Stats.Placed("orb_web_nothing", false); break;
            }
        }

        private static string whyNone;   // the last check a room got to before the last Pick found none
        private static List<OrbWeb> Pick()
        {
            whyNone = "nothing";
            List<OrbWeb> cands = new List<OrbWeb>(), lower = new List<OrbWeb>();
            GameObject[] nodes = RoundManager.Instance != null ? RoundManager.Instance.insideAINodes : null;
            if (nodes == null) return cands;
            float minCeil = OrbWeaverSettings.MinCeiling.Value;
            int tilesSeen = 0, tooLow = 0, nearDoor = 0, noFit = 0, tooClose = 0;
            float need = OrbWeaverSettings.HeightOverWalkway.Value;
            NavMeshTriangulation walk = NavMesh.CalculateTriangulation();
            List<string> gaps = new List<string>();   // for each room with space for a web: its highest web over the walkways beside it
            foreach (Tile t in UnityEngine.Object.FindObjectsOfType<Tile>())
            {
                if (t == null) continue;
                tilesSeen++;
                if (!OrbWeaverSettings.InCatwalkRooms.Value && IsCatwalkRoom(t)) continue;
                OrbWeb best = null, low = null; float bestScore = 0f, lowScore = 0f, roomGap = -1f;
                string roomNote = null;
                List<Vector3> walkable = null;
                foreach (GameObject node in nodes)
                {
                    if (node == null || !t.Bounds.Contains(node.transform.position)) continue;
                    NavMeshHit nh;
                    if (!NavMesh.SamplePosition(node.transform.position, out nh, 2f, NavMesh.AllAreas)) continue;
                    if (HangHeight.CeilingOver(nh.position) < minCeil) { tooLow++; continue; }
                    if (NestRooms.DoorDistance(nh.position) < Plugin.HangDoorwayMeters.Value) { nearDoor++; continue; }
                    OrbWeb w = Fit(nh.position);
                    if (w == null) { noFit++; continue; }
                    if (walkable == null) walkable = OrbWalkway.Points(walk, t.Bounds);
                    float anywhere, gap = OrbWalkway.HeightOver(walkable, w, out anywhere);
                    if (gap > roomGap) { roomGap = gap; roomNote = t.name + " " + OrbWalkway.Metres(gap) + " (" + OrbWalkway.Metres(anywhere) + " over the whole room's highest), hub " + w.Hub.ToString("F1"); }
                    float score = w.Width * w.Depth;
                    if (gap >= need) { if (score > bestScore) { best = w; bestScore = score; } }
                    else if (gap >= BackupOverWalkway && score > lowScore) { low = w; lowScore = score; }
                }
                if (best != null) { cands.Add(best); }
                else if (roomGap >= 0f) tooClose++;
                if (best == null && low != null) lower.Add(low);
                if (roomNote != null) gaps.Add(roomNote);
            }
            if (cands.Count == 0 && lower.Count > 0)
            {
                Plugin.Log.LogInfo("[ORBWEB] no room passes the " + need.ToString("0.#") + " m height check: using " + lower.Count + " lower room(s), at least " + BackupOverWalkway.ToString("0.#") + " m over the walkways.");
                cands = lower;
            }
            whyNone = tooClose > 0 ? "height" : noFit > 0 ? "fit" : nearDoor > 0 ? "door" : tooLow > 0 ? "ceiling" : "nothing";
            cands.Sort((a, b) => (b.Width * b.Depth).CompareTo(a.Width * a.Depth));
            List<OrbWeb> picked = new List<OrbWeb>();
            foreach (OrbWeb w in cands)
            {
                if (picked.Count >= OrbWeaverSettings.PerInterior.Value) break;
                bool apart = true;
                foreach (OrbWeb p in picked) if ((p.Hub - w.Hub).sqrMagnitude < 144f) apart = false;   // 12 m apart or more
                if (apart) picked.Add(w);
            }
            Plugin.Log.LogInfo("[ORBWEB] looked at " + tilesSeen + " rooms: " + cands.Count + " can hold a web; node checks: " + tooLow + " ceiling too low, " + nearDoor + " near a doorway, " + noFit + " no fit.");
            Plugin.Log.LogInfo("[ORBWEB] height check (needs " + need.ToString("0.#") + " m): " + tooClose + " of " + gaps.Count + " rooms skipped; web height over the walkways beside it, by room: " + (gaps.Count > 0 ? string.Join("; ", gaps.ToArray()) : "no rooms") + ".");
            return picked;
        }

        private static bool IsCatwalkRoom(Tile t)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                if (c.name.IndexOf("catwalk", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static float Free(Vector3 from, Vector3 dir, float max)
        {
            RaycastHit hit;
            return Physics.Raycast(from, dir, out hit, max, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore) ? hit.distance : max;
        }

        // The widest web that fits at this floor spot: tries 12 directions across the room, keeps the biggest.
        private static OrbWeb Fit(Vector3 floor)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMask;
            float minW = OrbWeaverSettings.MinWidth.Value, maxW = OrbWeaverSettings.MaxWidth.Value, clear = OrbWeaverSettings.Clearance.Value;
            OrbWeb best = null; float bestScore = 0f;
            // The sheet hangs just under the ceiling (never lower than the clearance, as high as the ceiling allows), and spans the room both ways.
            float ceil = HangHeight.CeilingOver(floor);
            if (float.IsInfinity(ceil) || ceil < clear + 1f) return null;
            float sheetY = floor.y + ceil - 0.3f;
            for (int deg = 0; deg < 90; deg += 15)
            {
                Vector3 right = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
                Vector3 fwd = Vector3.Cross(Vector3.up, right).normalized;
                Vector3 probe = new Vector3(floor.x, sheetY, floor.z);
                float l = Free(probe, -right, maxW), r = Free(probe, right, maxW), b = Free(probe, -fwd, maxW), f = Free(probe, fwd, maxW);
                float w = Mathf.Min(l + r - 0.1f, maxW), d = Mathf.Min(b + f - 0.1f, maxW);
                if (w < minW || d < minW) continue;
                Vector3 center = probe + right * ((r - l) * 0.5f) + fwd * ((f - b) * 0.5f);   // the middle of the free spans
                if (w * d <= bestScore) continue;
                Quaternion face = Quaternion.LookRotation(fwd);
                if (Physics.CheckBox(center, new Vector3(w * 0.5f - 0.2f, 0.15f, d * 0.5f - 0.2f), face, mask, QueryTriggerInteraction.Ignore)) continue;   // pipes, beams, catwalks in the way
                RaycastHit g;
                if (!Physics.Raycast(center, Vector3.down, out g, 40f, mask, QueryTriggerInteraction.Ignore)) continue;   // nothing under the middle: no
                OrbWeb web = new OrbWeb { Right = right, HalfL = w * 0.5f, HalfR = w * 0.5f, HalfB = d * 0.5f, HalfF = d * 0.5f, Hub = center, Floor = g.point.y };
                if (OrbFunnelClearance.Near(web)) continue;   // a funnel web's nest within 4 m of this web: skip it
                web.Anchor[0] = Mathf.Clamp(Free(web.Outline(0f) - right * 0.05f, right, 2f), 0.2f, 2f);
                web.Anchor[1] = Mathf.Clamp(Free(web.Outline(Mathf.PI) + right * 0.05f, -right, 2f), 0.2f, 2f);
                web.Anchor[2] = Mathf.Clamp(Free(web.Outline(Mathf.PI * 0.5f) - fwd * 0.05f, fwd, 2f), 0.2f, 2f);
                web.Anchor[3] = Mathf.Clamp(Free(web.Outline(Mathf.PI * 1.5f) + fwd * 0.05f, -fwd, 2f), 0.2f, 2f);
                web.Anchor[4] = Mathf.Clamp(Free(center, Vector3.up, 1.5f), 0.2f, 1.5f);
                best = web; bestScore = w * d;
            }
            return best;
        }

        // ---------------- drawing (every game)
        private static Material silkCache;

        // The game's cobweb silk (the bunker spider's hang rope material, made into gauze by WebSilk).
        internal static Material Silk()
        {
            if (silkCache != null) return silkCache;
            EnemyType bunker = BunkerSpiderType.Get();
            foreach (EnemyType et in bunker != null ? new[] { bunker } : System.Array.Empty<EnemyType>())
            {
                SandSpiderAI ai = et != null && et.enemyPrefab != null ? et.enemyPrefab.GetComponentInChildren<SandSpiderAI>(true) : null;
                if (ai == null) continue;
                SetLineRendererPoints rope = ai.hangBodyPhysicsPrefab != null ? ai.hangBodyPhysicsPrefab.GetComponent<SetLineRendererPoints>() : null;
                LineRenderer l = rope != null && rope.lineRenderer != null ? rope.lineRenderer : (ai.hangBodyPhysicsPrefab != null ? ai.hangBodyPhysicsPrefab.GetComponentInChildren<LineRenderer>(true) : null);
                Plugin.Log.LogInfo("[ORBWEB] silk look: type " + et.name + ", hang prefab " + (ai.hangBodyPhysicsPrefab != null) + ", rope " + (rope != null) + ", line " + (l != null)
                    + (l != null && l.sharedMaterial != null ? ", material " + l.sharedMaterial.name : ""));
                if (l != null)
                {
                    Material g = WebSilk.Gauze(l.sharedMaterial) ?? l.sharedMaterial;
                    silkCache = new Material(g) { name = "HungToDry orb web silk" };   // a copy: matt, so the big web is not a shiny wire frame
                    if (silkCache.HasProperty("_Smoothness")) silkCache.SetFloat("_Smoothness", 0.02f);
                    if (silkCache.HasProperty("_Metallic")) silkCache.SetFloat("_Metallic", 0f);
                    // darker and greyer the lower OrbWebVisibility is, so the web is not a bright white sheet in a dark room (Militus, 15 Dec: "very eye catching")
                    float k = Mathf.Lerp(0.3f, 1f, OrbWeaverSettings.Visibility.Value);
                    Color tint = new Color(0.94f * k, 0.93f * k, 0.9f * k, 1f);
                    foreach (string pn in new[] { "_BaseColor", "_Color" }) if (silkCache.HasProperty(pn)) silkCache.SetColor(pn, tint);
                    foreach (string pn in new[] { "_EmissiveColor", "_EmissionColor" }) if (silkCache.HasProperty(pn)) silkCache.SetColor(pn, Color.black);
                    break;
                }
            }
            return silkCache;
        }

        // Condensation: a wetter copy of the silk (very smooth and a little lighter), so a torch beam leaves a bright highlight on the strands.
        private static Material wetCache;
        private static Material WetSilk()
        {
            Material dry = Silk();
            if (dry == null) return null;
            if (wetCache != null) return wetCache;
            wetCache = new Material(dry) { name = "HungToDry orb web silk (wet)" };
            if (wetCache.HasProperty("_Smoothness")) wetCache.SetFloat("_Smoothness", 0.95f);
            if (wetCache.HasProperty("_Metallic")) wetCache.SetFloat("_Metallic", 0.25f);
            foreach (string pn in new[] { "_BaseColor", "_Color" })
                if (wetCache.HasProperty(pn)) wetCache.SetColor(pn, Color.Lerp(wetCache.GetColor(pn), Color.white, 0.35f));
            // a mask map would override _Smoothness in HDRP's Lit shader: logged so a test can tell if the glint does not show
            Plugin.Log.LogInfo("[ORBCOND] wet silk made: shader " + wetCache.shader.name + ", mask map " + (wetCache.HasProperty("_MaskMap") && wetCache.GetTexture("_MaskMap") != null));
            return wetCache;
        }

        // One roll per facility, seeded from the level key every game gets with the webs (the chance is the host's, by config sync).
        private static bool Damp() { return new System.Random(levelKey ^ 0x44455721).NextDouble() < OrbWeaverSettings.CondensationChance.Value; }

        // One ribbon face with its own normal, and its back with the opposite one (separate vertices: shared ones would average the two
        // normals to nothing and light one side black).
        private static void Quad(List<Vector3> v, List<Vector3> nm, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, Vector3 normal)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) nm.Add(normal);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f));
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i + 3);
            int j = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) nm.Add(-normal);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f));
            tri.Add(j + 2); tri.Add(j + 1); tri.Add(j); tri.Add(j + 3); tri.Add(j + 1); tri.Add(j + 2);
        }

        // A strand from a to b as two crossed ribbons: one lying in the web, one standing out of it, so it shows from any angle.
        private static float widthScale = 1f;   // thinner strands the lower OrbWebVisibility is
        private static void Strand(List<Vector3> v, List<Vector3> nm, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, float width, Vector3 normal)
        {
            width *= widthScale;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.01f) return;
            Vector3 side = Vector3.Cross(dir / len, normal).normalized;
            Vector3 inPlane = side * (width * 0.5f);
            Vector3 outOf = normal * (width * 0.5f);
            Quad(v, nm, uv, tri, a - inPlane, a + inPlane, b - inPlane, b + inPlane, len, normal);   // the one in the web faces along the web's normal
            Quad(v, nm, uv, tri, a - outOf, a + outOf, b - outOf, b + outOf, len, side);             // the one standing out of it faces sideways
        }

        // The cocoons' silk threads as their own mesh around the hub (OrbWebCocoons rebuilds it when bundles are hidden).
        internal static Mesh ThreadMesh(OrbWeb w, List<OrbWebCocoons.Thread> threads)
        {
            List<Vector3> v = new List<Vector3>(); List<Vector3> nm = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> tri = new List<int>();
            foreach (OrbWebCocoons.Thread t in threads)   // a ribbon needs a normal that is not along it
                Strand(v, nm, uv, tri, t.A, t.B, t.Width, Mathf.Abs((t.B - t.A).normalized.y) > 0.7f ? w.Right : w.Normal);
            for (int i = 0; i < v.Count; i++) v[i] -= w.Hub;
            Mesh mesh = new Mesh { name = "OrbWebCocoonSilk" };
            mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static void Build(OrbWeb w)
        {
            bool damp = Damp();
            Material silk = damp ? WetSilk() : Silk();
            if (silk == null) { Plugin.Log.LogWarning("[ORBWEB] the game's silk material was not found: web " + w.Id + " not drawn."); return; }
            Plugin.Log.LogInfo("[ORBCOND] web " + w.Id + ": " + (damp ? "damp facility, wet silk" : "dry facility") + " (level key " + levelKey + ")");
            widthScale = Mathf.Lerp(0.5f, 1f, OrbWeaverSettings.Visibility.Value);
            System.Random rnd = new System.Random(w.Seed);
            List<Vector3> v = new List<Vector3>(); List<Vector3> nm = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> tri = new List<int>();
            Vector3 n = w.Normal;
            const int Radials = OrbWeb.Radials, PerTurn = OrbWeb.PerTurn, Turns = OrbWeb.Turns;

            // the frame: lines from the four sides of the sheet out to the walls, and four from its corners up to the ceiling
            Vector3 fw = w.Fwd;
            Strand(v, nm, uv, tri, w.Outline(0f), w.Outline(0f) + w.Right * w.Anchor[0], 0.06f, n);
            Strand(v, nm, uv, tri, w.Outline(Mathf.PI), w.Outline(Mathf.PI) - w.Right * w.Anchor[1], 0.06f, n);
            Strand(v, nm, uv, tri, w.Outline(Mathf.PI * 0.5f), w.Outline(Mathf.PI * 0.5f) + fw * w.Anchor[2], 0.06f, n);
            Strand(v, nm, uv, tri, w.Outline(Mathf.PI * 1.5f), w.Outline(Mathf.PI * 1.5f) - fw * w.Anchor[3], 0.06f, n);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = w.Outline((45f + 90f * i) * Mathf.Deg2Rad);
                Strand(v, nm, uv, tri, p, p + Vector3.up * w.Anchor[4], 0.06f, w.Right);   // (a ribbon standing up needs a sideways normal)
            }

            // radials, from near the hub to the edge
            for (int i = 0; i < Radials; i++)
            {
                float th = Mathf.PI * 2f * i / Radials;
                Vector3 edge = w.Outline(th);
                Strand(v, nm, uv, tri, Vector3.Lerp(w.Hub, edge, 0.04f), edge, 0.032f, n);
            }

            // the sticky spiral, from the hub out, with a few torn gaps in its outer half
            int samples = Turns * PerTurn;
            bool[] torn = new bool[samples + 1];
            for (int g = 0; g < 4; g++)
            {
                int start = rnd.Next(samples / 2, samples - 12), len = 4 + rnd.Next(6);
                for (int k = start; k < start + len && k < samples; k++) torn[k] = true;
            }
            Vector3 prev = Vector3.zero; bool havePrev = false;
            for (int k = 0; k <= samples; k++)
            {
                float th = Mathf.PI * 2f * k / PerTurn;
                float f = (0.10f + 0.88f * k / samples) * (0.985f + 0.03f * (float)rnd.NextDouble());
                Vector3 p = Vector3.Lerp(w.Hub, w.Outline(th), f);
                p.y -= 0.14f * f * f * (0.4f + (float)rnd.NextDouble());   // the sticky thread sags a little under its own weight
                if (havePrev && !torn[k - 1]) Strand(v, nm, uv, tri, prev, p, 0.02f, n);
                prev = p; havePrev = true;
            }

            // a thicker patch of silk at the hub
            for (int i = 0; i < 6; i++)
            {
                float th = Mathf.PI * 2f * i / 6f;
                Strand(v, nm, uv, tri, w.Hub, Vector3.Lerp(w.Hub, w.Outline(th), 0.09f), 0.07f, n);
            }

            // silk-wrapped bundles in and around the web (OrbWebCocoons)
            Mesh cocoon; Material wrap;
            List<OrbWebCocoons.Bundle> bundles = new List<OrbWebCocoons.Bundle>();
            List<OrbWebCocoons.Thread> threads = new List<OrbWebCocoons.Thread>();
            if (OrbWebCocoons.Look(out cocoon, out wrap)) OrbWebCocoons.Plan(w, bundles, threads);

            if (w.Root != null) UnityEngine.Object.Destroy(w.Root);
            GameObject go = new GameObject("HungToDry OrbWeb " + w.Id);
            go.transform.position = w.Hub;
            for (int i = 0; i < v.Count; i++) v[i] -= w.Hub;   // the mesh is built around the hub
            Mesh mesh = new Mesh { name = "OrbWeb" };
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = silk;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            OrbWebCocoons.Attach(go, w, bundles, threads, cocoon, wrap, silk);
            go.AddComponent<OrbWebView>();
            w.Root = go;
            w.Triangles = tri.Count / 3;
        }

        // ---------------- messages
        private static void Send(ulong? only)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            using (Unity.Netcode.FastBufferWriter wr = new Unity.Netcode.FastBufferWriter(8 + 80 * 6, Unity.Collections.Allocator.Temp))
            {
                wr.WriteValueSafe(levelKey); wr.WriteValueSafe(All.Count);
                foreach (OrbWeb w in All.Values)
                {
                    wr.WriteValueSafe(w.Id); wr.WriteValueSafe(w.Hub); wr.WriteValueSafe(w.Right);
                    wr.WriteValueSafe(w.HalfL); wr.WriteValueSafe(w.HalfR); wr.WriteValueSafe(w.HalfB); wr.WriteValueSafe(w.HalfF); wr.WriteValueSafe(w.Floor);
                    for (int i = 0; i < 5; i++) wr.WriteValueSafe(w.Anchor[i]);
                    wr.WriteValueSafe(w.Seed);
                }
                if (only.HasValue) nm.CustomMessagingManager.SendNamedMessage(Name, only.Value, wr, Unity.Netcode.NetworkDelivery.ReliableFragmentedSequenced);
                else nm.CustomMessagingManager.SendNamedMessageToAll(Name, wr, Unity.Netcode.NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        internal static void SendAllTo(ulong client)
        {
            try { if (Net.IsHost && client != Unity.Netcode.NetworkManager.ServerClientId && levelKey != int.MinValue) Send(client); }
            catch (Exception e) { Plugin.Log.LogWarning("[ORBWEB] could not tell a joiner: " + e.Message); }
        }

        internal static void OnWeb(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                int key, count;
                reader.ReadValueSafe(out key); reader.ReadValueSafe(out count);
                Clear();
                levelKey = key;
                for (int n = 0; n < count; n++)
                {
                    OrbWeb w = new OrbWeb();
                    reader.ReadValueSafe(out w.Id); reader.ReadValueSafe(out w.Hub); reader.ReadValueSafe(out w.Right);
                    reader.ReadValueSafe(out w.HalfL); reader.ReadValueSafe(out w.HalfR); reader.ReadValueSafe(out w.HalfB); reader.ReadValueSafe(out w.HalfF); reader.ReadValueSafe(out w.Floor);
                    for (int i = 0; i < 5; i++) reader.ReadValueSafe(out w.Anchor[i]);
                    reader.ReadValueSafe(out w.Seed);
                    Build(w);
                    All[w.Id] = w;
                    Plugin.Log.LogInfo("[ORBWEB] web " + w.Id + " from the host: hub " + w.Hub.ToString("F1") + ", " + w.Width.ToString("0.0") + " x " + w.Depth.ToString("0.0") + " m flat sheet, " + w.Triangles + " triangles.");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ORBWEB] web message failed: " + e.Message); }
        }
    }

    // Switches the web's drawing off when the local player is far away (also keeps a web from showing from another floor's far side).
    internal sealed class OrbWebView : MonoBehaviour
    {
        private MeshRenderer[] drawn;   // the web and its cocoons
        private float next;
        private float nextTouch;

        private void Awake() { drawn = GetComponentsInChildren<MeshRenderer>(); }

        private void Update()
        {
            OrbEvening.Tick();
            if (Time.time >= nextTouch) { nextTouch = Time.time + 0.1f; OrbSlow.Tick(); }
            if (Time.time < next) return;
            next = Time.time + 0.5f;
            GameNetcodeStuff.PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null;
            if (me == null) return;
            Vector3 eye = me.isPlayerDead && me.spectatedPlayerScript != null ? me.spectatedPlayerScript.transform.position : me.transform.position;
            bool near = (eye - transform.position).sqrMagnitude < OrbWebs.ViewMeters * OrbWebs.ViewMeters;
            foreach (MeshRenderer r in drawn) r.enabled = near;
        }
    }

    // A new round: the webs of the last interior go.
    [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.DespawnPropsAtEndOfRound))]
    internal static class OrbWebsEndOfRoundPatch
    {
        private static void Postfix() { OrbWebs.Clear(); OrbWebCocoons.Reset(); OrbFunnelClearance.Clear(); OrbSlow.Reset(); }
    }
}
