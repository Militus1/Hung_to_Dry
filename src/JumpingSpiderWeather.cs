// The weather and the stowaway. On a flooded moon the rising water drives a jumping spider toward the ship (and it keeps out of deep
// water on the way); in an eclipse the moon fills with monsters and it is no fighter, so it looks for the ship's safety too. While it
// seeks the ship its hops lean toward the doors, it notices the open doors from further off, and the chance it slips aboard is higher.
// Flood water, as the game has it (decompiled FloodWeather / TimeOfDay): a FloodWeather object (with the water and its QuicksandTrigger
// isWater collider) rises from currentWeatherVariable by currentWeatherVariable2 per 1080 s of the day; the game also lays a fixed "Water"
// NavMesh area at the morning level (FloodWeatherNavArea), which land-only enemies keep off. That area does not rise, so the live water
// surface is measured from the trigger collider.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // ---- a storm: wild jumpers outside shelter (under the ship, a catwalk, pipes, an overhang, a tree...) until it passes ----
        private Vector3 shelterAt; private bool shelterHas, shelterIn; private float shelterLookAt;

        private bool AgentOnNavMesh { get { return agent != null && agent.enabled && agent.isOnNavMesh; } }

        // Host, every frame (calm only). True: sheltering has dealt with this frame (no hops, no hunting, no wandering).
        private bool ShelterUpdate()
        {
            if (onHull) { if (mood == Mood.Perch) return HullPerch(); if (mood != Mood.Climb) onHull = false; }
            if (shelterHas && mood == Mood.Calm && StowWeather.Charged(transform.position) && Time.time >= boltLookAt) return Bolt();
            if (!StowWeather.Sheltering(this))
            {
                if (shelterHas)
                {
                    shelterHas = shelterIn = hullHas = false;
                    if (AgentOnNavMesh) agent.speed = WalkSpeed;
                    Plugin.Dbg("Jumping Spider: the storm is over, it comes out from shelter.");
                }
                return false;
            }
            if (mood != Mood.Calm) return false;
            if (!shelterHas)
            {
                if (Time.time < shelterLookAt) return false;
                shelterLookAt = Time.time + 5f;
                hullHas = StowWeather.HullSpot(this, out shelterAt, out hullAt, out hullN);
                if (!hullHas && !StowWeather.Shelter(this, out shelterAt)) { Plugin.Dbg("Jumping Spider: " + StowWeather.HazardName + ", but no shelter it can walk to."); return false; }
                shelterHas = true; shelterIn = false;
                watching = null; looking = null; hopping = false; movingTowardsTargetPlayer = false;
                if (AgentOnNavMesh) { agent.speed = ShelterSpeed; SetDestinationToPosition(shelterAt, false); }
                string place;
                if (hullHas) place = " (to cling under the ship's hull, " + (hullAt.y - shelterAt.y).ToString("0.0") + " m up).";
                else if (StowWeather.UnderShip(shelterAt)) place = " (under the ship).";
                else place = ".";
                Plugin.Dbg("Jumping Spider: " + StowWeather.HazardName + ", it runs for shelter " + Vector3.Distance(shelterAt, transform.position).ToString("0") + " m away" + place);
                return true;
            }
            if (!shelterIn)
            {
                if (Flat(transform.position, shelterAt) < 1.2f)
                {
                    shelterIn = true;
                    if (AgentOnNavMesh) { agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); }
                    moveTowardsDestination = false;
                    if (hullHas)
                    {   // under its spot on the hull: it leaps up and clings there upside down (the wall perch's leap and pose)
                        int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
                        if (agent != null) agent.speed = WalkSpeed;
                        if (!Physics.Linecast(transform.position + Vector3.up * 0.8f, hullAt + hullN * 0.4f, mask, QueryTriggerInteraction.Ignore) && StowWeather.HullFree(this, hullAt) && !StowWeather.Endangered(hullAt))
                        {
                            onHull = true;
                            LeapOnTo(hullAt + hullN * WallGap, hullN, transform.position, 0.3f, "the ship's underside (sheltering from " + StowWeather.HazardName + ")");
                            return true;
                        }
                        hullHas = false;                                // blocked or taken: it stays on the ground under there
                    }
                    RaycastHit roof;
                    bool under = Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.up, out roof, StowWeather.ShelterRoof, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                    Plugin.Dbg("Jumping Spider: sheltering from " + StowWeather.HazardName + " at " + shelterAt.ToString("F1") + (under ? " under " + roof.collider.name + " (" + roof.distance.ToString("0.0") + " m up)." : "."));
                }
                else if (StowWeather.Endangered(shelterAt) || (hullHas && StowWeather.Endangered(hullAt)))
                {   // a meteor (or the tornado) is about to come down on the spot it is running to: it gives that one up and picks another, clear of it
                    shelterHas = hullHas = false; shelterLookAt = 0f;
                    Plugin.Dbg("Jumping Spider: a meteor is about to come down by its shelter, it looks for another.");
                    return true;
                }
                else if (AgentOnNavMesh && Time.time >= shelterLookAt) { shelterLookAt = Time.time + 2f; agent.speed = ShelterSpeed; SetDestinationToPosition(shelterAt, false); }
            }
            return true;
        }
        internal bool InShelter { get { return shelterHas || onHull; } }
        // running for shelter: flat out in a meteor shower (as fast as the named spider runs home), the hiding run in a storm
        private static float ShelterSpeed { get { return StowWeather.MeteorShelter && StowWeather.Meteors ? SpiderPet.RecallSpeed : HideSpeed; } }
        private bool ShelterRun { get { return shelterHas && !shelterIn && !onHull; } }

        // ---- lightning: a static charge on metal close to its hiding place (the game's ~10 s warning before a targeted strike) ----
        // It gives up that spot and goes for another away from the metal; none it can walk to: it runs straight away from it.
        private float boltLookAt;
        private bool Bolt()
        {
            boltLookAt = Time.time + 1.5f;
            Vector3 at = transform.position, m = StowWeather.ChargeNear(at);
            shelterHas = shelterIn = hullHas = false; shelterLookAt = 0f;
            Vector3 to;
            hullHas = StowWeather.HullSpot(this, out to, out hullAt, out hullN);
            if (hullHas || StowWeather.Shelter(this, out to)) { shelterAt = to; shelterHas = true; }
            else
            {   // nowhere hidden away from it: run 12 m straight away (the strike hurts within 4.5 m)
                Vector3 d = at - m; d.y = 0f; if (d.sqrMagnitude < 0.01f) d = transform.forward;
                NavMeshHit h; to = at + d.normalized * 12f;
                if (NavMesh.SamplePosition(to, out h, 4f, agent != null ? agent.areaMask : NavMesh.AllAreas)) to = h.position;
                shelterLookAt = Time.time + 8f;                                 // no new shelter search while it runs
            }
            if (AgentOnNavMesh) { agent.speed = HideSpeed; SetDestinationToPosition(to, false); }
            moveTowardsDestination = true;
            string goingTo;
            if (!shelterHas) goingTo = "open ground ";
            else if (hullHas) goingTo = "another spot under the hull ";
            else goingTo = "another shelter ";
            Plugin.Dbg("Jumping Spider: static charge on metal " + Vector3.Distance(at, m).ToString("0.0") + " m away, it leaves its shelter for " + goingTo + Vector3.Distance(at, to).ToString("0") + " m off.");
            return true;
        }

        // ---- clinging under the ship's hull ----
        private bool hullHas, onHull; private Vector3 hullAt, hullN;
        internal bool ShelterClaim(out Vector3 at) { at = shelterAt; return shelterHas && !hullHas && !onHull; }
        internal bool HullClaim(out Vector3 at) { at = hullAt; return hullHas || onHull; }

        // host, every frame while it clings under the hull: it stays (turning about now and then) until the storm passes, it is
        // stunned, or the ship takes off (the ship flies off with whatever is on it, so it always comes down first)
        private bool HullPerch()
        {
            string why = HullLeaveReason();
            if (why != null)
            {
                ComeDown(why);                                                  // logs "leaps down from under the ship's hull"
                onHull = hullHas = shelterHas = shelterIn = false;
                return true;
            }
            if (clingR > 5f && Time.time >= nextSpin) PickSpin(false);
            return true;
        }

        // why it has to come down from the hull now (null: it may stay)
        private string HullLeaveReason()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.shipIsLeaving || !s.shipHasLanded || s.inShipPhase) return "the ship is taking off";
            if (stunNormalizedTimer > 0f) return "stunned";
            if (!StowWeather.Sheltering(this)) return "the storm (or meteor shower) is over";
            if (StowWeather.Charged(transform.position)) return "a static charge on metal close by: lightning is coming";
            return null;
        }

        // Called from its wandering walk too (every few seconds): a chain that goes all the way beats the long walk round, so it
        // leaps as soon as one exists (planned at most every 8 s). True: a chain is under way.
        private float leapPlannedAt = -100f;
        internal bool LeapAllTheWay()
        {
            if (Time.time - leapPlannedAt < 8f || Jumping || mood != Mood.Calm || !AgentOnNavMesh) return false;
            if (Time.time < fleeUntil || watching != null || looking != null || stunNormalizedTimer > 0f) return false;
            return SeekByJumps(true);
        }

        // Seeking the ship (flood or eclipse), when its next hop is due: plan a chain of leaps to the doors with the jump queue
        // (JumpingSpiderJumps.cs: ground spots, trunks, and wall perches when something offers them), never landing in deep water;
        // at the end of the chain it tries the doors at once. True: a chain is under way. False: none nearer, it hops as usual.
        private bool SeekByJumps(bool onlyAllTheWay = false)
        {
            leapPlannedAt = Time.time;
            if (!StowWeather.Seeks(this)) return false;
            if (onlyAllTheWay && !StowWeather.Flooded) return false;            // (no flood: walking gets there, no need to plan)
            Vector3 door = Stowaway.DoorOutside(); if (door == Vector3.zero) return false;
            if (StowWeather.Cost(transform.position, door) < Stowaway.DoorRange) return false;     // there: HopSpot keeps it by the doors
            StowWeather.Hook();
            // aim at the ground by the doors (clear line to them), not the doors' own point: aimed there, the planner (flat distances)
            // happily lands it on the ship's roof
            Vector3 goal;
            if (!StowWeather.DoorGround(this, door, out goal, false)) goal = door;
            List<JumpStep> plan;
            bool reached = PlanJumps(goal, StowWeather.ChainSteps, JumpKinds.All, out plan, StowWeather.ChainArrive);
            // the greedy plan stops short (deep water, the way round a wall): the wall perches' own route finder (fewest leaps, over
            // dry ground, walls, poles and ledge tops) may still find a way (JumpingSpiderWalls.cs)
            if (!reached) { List<JumpStep> route = FloodRouteSteps(); if (route != null) { plan = route; reached = true; } }
            // leaps that only get it to the water's edge would fight the long walk round: while it has a dry walk to the doors it walks,
            // and leaps only when the chain goes all the way
            if (!reached && onlyAllTheWay) return false;
            if (!reached && StowWeather.WalkingRound(this)) { nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax); return true; }
            if (plan.Count == 0) return false;
            if (!QueueJumps(plan, StowWeather.Why + ": to the ship", (sp, ok) => { if (ok) Stowaway.TryDoor(sp); })) return false;
            nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            Plugin.Dbg("Jumping Spider: " + StowWeather.Why + ", it leaps toward the ship in " + plan.Count + (reached ? " jumps, all the way." : " jumps, as near as it can."));
            return true;
        }
    }

    // The weather's parts. WeatherTweaks / Combined Weathers Toolkit weathers print as "Stormy + Flooded" (combined) or "None > Stormy"
    // (progressing: A first, then B later in the day), or have a name of their own ("The Great Flood", "Forsaken Storm"). So the plain
    // weather values are not enough: the name is split on '+' and '>' (cached per weather value, no allocations per call), and the game's
    // own switched-on weather effects (TimeOfDay.effects: "stormy", "flooded", "eclipsed", "Hurricane"...) tell what is really running,
    // whatever the weather is called. Effects are read at most twice a second.
    internal static class WeatherParts
    {
        private static readonly Dictionary<int, string[][]> stages = new Dictionary<int, string[][]>();
        private static readonly HashSet<string> on = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static float readAt = -10f; private static int readFrame = -1;

        // the name split into stages ('>') of parts ('+'), trimmed
        internal static string[][] Stages(LevelWeatherType w)
        {
            string[][] r;
            if (stages.TryGetValue((int)w, out r)) return r;
            string[] st = w.ToString().Split('>');
            r = new string[st.Length][];
            for (int i = 0; i < st.Length; i++)
            {
                string[] ps = st[i].Split('+');
                for (int k = 0; k < ps.Length; k++) ps[k] = ps[k].Trim();
                r[i] = ps;
            }
            stages[(int)w] = r;
            return r;
        }

        // is name one of the parts? Only the first stage of a progressing weather counts (what is on at landing)
        internal static bool Has(LevelWeatherType w, string name)
        {
            foreach (string p in Stages(w)[0]) if (string.Equals(p, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        internal static bool HasAny(LevelWeatherType w, string[] names)
        {
            if (names == null) return false;
            foreach (string n in names) if (Has(w, n)) return true;
            return false;
        }
        // the plain weather, a part of a combined one, or the game's effect of that name on ("The Great Flood" runs flooded)
        internal static bool Running(LevelWeatherType w, LevelWeatherType type, string name)
        {
            return w == type || Has(w, name) || EffectOn(name);
        }

        // is the game's weather effect of that name switched on now? (names of effects: stormy, rainy, flooded, eclipsed, and modded ones)
        internal static bool EffectOn(string name)
        {
            Refresh();
            return on.Contains(name);
        }
        internal static bool EffectOnAny(string[] names)
        {
            if (names == null) return false;
            Refresh();
            foreach (string n in names) if (on.Contains(n)) return true;
            return false;
        }
        // the weather's own effect (TimeOfDay.effects[weather value], e.g. "The Great Flood") is switched on: the game has applied the weather
        internal static bool OwnEffectOn()
        {
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null || t.effects == null) return false;
            int i = (int)t.currentLevelWeather;
            return i >= 0 && i < t.effects.Length && t.effects[i] != null && t.effects[i].effectEnabled;
        }
        // a modded or combined weather (value past the game's own) whose effects are not on yet, and the answer so far is "spiders as usual"
        internal static bool EffectsPending(bool alreadyStops)
        {
            TimeOfDay t = TimeOfDay.Instance;
            return !alreadyStops && t != null && (int)t.currentLevelWeather > (int)LevelWeatherType.Eclipsed && !OwnEffectOn();
        }
        internal static void ReadAgain() { readAt = -10f; readFrame = -1; }
        internal static string EffectsOn() { Refresh(); return string.Join("|", on); }

        private static void Refresh()
        {
            if (readFrame == Time.frameCount || Time.realtimeSinceStartup - readAt < 0.5f) return;
            readFrame = Time.frameCount; readAt = Time.realtimeSinceStartup;
            on.Clear();
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null || t.effects == null) return;
            for (int i = 0; i < t.effects.Length; i++)
            {
                WeatherEffect e = t.effects[i];
                if (e != null && e.effectEnabled && !string.IsNullOrEmpty(e.name)) on.Add(e.name);
            }
        }
    }

    internal static class StowWeather
    {
        internal static int ChainSteps = 6;                             // most leaps it plans toward the ship at once
        internal static float ChainArrive = 6f;                         // the chain is "there" this near the doors (flat)

        // the jump queue never lands it in deep flood water (set once; other features may chain their own test after it)
        internal static void Hook()
        {
            if (hooked) return; hooked = true;
            Func<Vector3, bool> before = JumpingSpiderAI.AvoidLanding;
            JumpingSpiderAI.AvoidLanding = p => Wet(p) || OnShipTop(p) || (before != null && before(p));
        }

        // up on the ship (its roof, the top of the lever-room hull): somewhere a spider seeking the doors must not land
        internal static bool OnShipTop(Vector3 p)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.shipBounds == null) return false;
            Bounds b = s.shipBounds.bounds; b.Expand(new Vector3(2f, 8f, 2f));
            return b.Contains(p) && p.y > s.shipBounds.bounds.min.y + 2.5f;
        }
        private static bool hooked;

        // tuning (host): how much likelier it stows away, by weather
        // flooded: from the first figure as the ship lands to the second as the water reaches its highest (it rises all day)
        internal static float FloodedDoorLow = 1.5f, FloodedDoorHigh = 3f;    // times Stowaway.DoorChance (hops in through the open doors)
        internal static float FloodedRideLow = 1.3f, FloodedRideHigh = 2.2f;  // times Stowaway.RideStayChance (rode in on somebody's head)
        internal static float EclipsedDoor = 2f, EclipsedRide = 1.6f;
        internal static float SeekRange = 1.5f;                         // times Stowaway.DoorRange: how far off it notices the open doors
        internal static float DeepWater = 0.15f;                        // water deeper than this over a spot: it will not hop there

        private static LevelWeatherType Now
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                bool hasLevel = s != null && s.currentLevel != null;
                // while the next moon loads (host), the clock still has the last weather: read the moon's
                if (hasLevel && s.beganLoadingNewLevel) return s.currentLevel.currentWeather;
                if (TimeOfDay.Instance != null) return TimeOfDay.Instance.currentLevelWeather;
                return hasLevel ? s.currentLevel.currentWeather : LevelWeatherType.None;
            }
        }

        // Modded weathers (WeatherRegistry: Wesley's Weathers and others) have LevelWeatherType values past the game's own, with no
        // name in the enum; WeatherRegistry hooks Enum.ToString so they print as their own names ("Hurricane"). None of Wesley's
        // five uses the game's storm, flood or eclipse objects, so these lists say which of them count as which (names, any case):
        internal static string[] StormLike = { "Hurricane" };        // strong wind and heavy rain: a storm (stay aboard, shelter, run home)
        internal static string[] EclipseLike = { "Forsaken" };       // the haunting: like an eclipse, it makes for the ship
        private static LevelWeatherType namedType = (LevelWeatherType)int.MinValue;
        private static string namedAs = "";
        // the weather's name, worked out once a weather (ToString on a modded weather goes through WeatherRegistry's dictionary)
        internal static string Name(LevelWeatherType w)
        {
            if (w != namedType) { namedType = w; namedAs = w.ToString(); }
            return namedAs;
        }
        private static bool Named(LevelWeatherType w, string[] names)
        {
            if ((int)w <= (int)LevelWeatherType.Eclipsed) return false;     // the game's own weathers are matched by type
            string n = Name(w);
            foreach (string x in names) if (string.Equals(x, n, StringComparison.OrdinalIgnoreCase)) return true;
            return WeatherParts.HasAny(w, names) || WeatherParts.EffectOnAny(names);   // a combined weather: "Hurricane + Rainy", or Hurricane's effect on
        }

        // Flooded / eclipsed: the plain weather, a part of a combined weather ("Stormy + Flooded"), or the game's flood / eclipse effect
        // switched on (a combined weather with a name of its own: "The Great Flood", "Hallowed Eclipse")
        internal static bool Flooded { get { return WeatherParts.Running(Now, LevelWeatherType.Flooded, "Flooded"); } }
        internal static bool Eclipsed { get { LevelWeatherType w = Now; return WeatherParts.Running(w, LevelWeatherType.Eclipsed, "Eclipsed") || Named(w, EclipseLike); } }

        internal static string Why
        {
            get
            {
                LevelWeatherType w = Now;
                if (Flooded) return "flooded moon";
                if (Eclipsed) return "eclipse";
                return "weather " + Name(w);
            }
        }
        internal static float DoorScale
        {
            get
            {
                if (Flooded) return Mathf.Lerp(FloodedDoorLow, FloodedDoorHigh, Risen);
                return Eclipsed ? EclipsedDoor : 1f;
            }
        }
        internal static float RideScale
        {
            get
            {
                if (Flooded) return Mathf.Lerp(FloodedRideLow, FloodedRideHigh, Risen);
                return Eclipsed ? EclipsedRide : 1f;
            }
        }

        // how far the flood has risen, 0 (as it was at landing) to 1 (its highest): the game raises it by
        // Clamp(globalTime / 1080, 0, 100) * currentWeatherVariable2 (FloodWeather.OnGlobalTimeSync), so this is the same share of the day
        internal static float Risen { get { return TimeOfDay.Instance != null && Flooded ? Mathf.Clamp01(TimeOfDay.Instance.globalTime / 1080f) : 0f; } }
        internal static float Chance(float baseChance, float scale) { return Mathf.Clamp(baseChance * scale, 0f, 0.95f); }

        // A stowaway aboard stays in the ship on a stormy moon (lightning outside): it does not walk out when the ship lands.
        // Logged once a landing.
        // Stormy = the vanilla Stormy weather, a modded weather in StormLike (Hurricane), or any weather that has the game's lightning in it: the StormyWeather component (random
        // and targeted strikes) is on the weather's permanent object, which the game switches on for the whole landing when it lands
        // in that weather (StartOfRound: effectPermanentObject.SetActive) and off as the ship leaves; being inside the facility does not
        // touch it. A weather mod that brings lightning into its own weather, or forces it mid-day, switches the same component on.
        // Looked up every 2 s, so if a mod switches the lightning off again the spiders go back to their day.
        internal static bool Stormy
        {
            get
            {
                LevelWeatherType now = Now;
                if (WeatherParts.Running(now, LevelWeatherType.Stormy, "Stormy") || Named(now, StormLike)) return true;
                StartOfRound s = StartOfRound.Instance;
                if (s == null || s.inShipPhase) { lightning = false; return false; }
                if (Time.time >= lightningLookAt)
                {
                    lightningLookAt = Time.time + 2f;
                    StormyWeather w = UnityEngine.Object.FindObjectOfType<StormyWeather>();
                    lightning = w != null && w.isActiveAndEnabled;
                    if (lightning && lightningLogged != s.randomMapSeed)
                    {
                        lightningLogged = s.randomMapSeed;
                        Plugin.Dbg("Jumping Spider: lightning on " + (s.currentLevel != null ? s.currentLevel.PlanetName : "?") + " (weather " + Now + ", from " + w.gameObject.name + "): it counts as a storm.");
                    }
                }
                return lightning;
            }
        }
        private static bool lightning;
        private static int lightningLogged = -1;
        private static float lightningLookAt;

        internal static bool Storms = true;                              // tuning: false = it goes out in storms as on any day
        internal static bool MeteorShelter = true;                       // tuning: false = a meteor shower changes nothing (they still leap clear of one landing)
        // A meteor shower going on (every game: the game switches meteorsEnabled on for everyone when it starts, off at the day's end)
        internal static bool Meteors { get { return MeteorWatch.Showering; } }
        // something outside to keep out of: a storm, or a meteor shower (the same staying in, sheltering and running home)
        internal static bool Hazard { get { return (Storms && Stormy) || (MeteorShelter && Meteors) || TornadoBridge.Active; } }   // (a Tornado Watch tornado: TornadoBridge.cs)
        internal static string HazardName { get { return Storms && Stormy ? "a storm" : TornadoBridge.Active ? "a tornado" : "a meteor shower"; } }
        private static int stormLogged = -1;
        internal static bool StaysAboard(StartOfRound s)
        {
            if (!Hazard) return false;
            if (stormLogged != s.randomMapSeed) { stormLogged = s.randomMapSeed; Plugin.Dbg("Jumping Spider: " + HazardName + " on " + s.currentLevel.PlanetName + ", the stowaway stays in the ship."); }
            return true;
        }

        // a wild jumper outside on a stormy moon (not the stowaway that got off: that one runs back aboard)
        internal static bool Sheltering(JumpingSpiderAI spider)
        {
            if (!Hazard || spider == null || spider.isEnemyDead || spider.Recalled || spider == former) return false;
            StartOfRound s = StartOfRound.Instance;
            return s != null && s.shipHasLanded && !s.inShipPhase && !spider.isInsidePlayerShip;
        }

        internal static float ShelterRoof = 8f;          // something solid within this height overhead counts as shelter
        internal static float ShelterReach = 45f;        // how far it looks (and under the ship, wherever that is, if it can walk there)
        private static readonly NavMeshPath shelterPath = new NavMeshPath();
        private static readonly List<Vector3> shelterSpots = new List<Vector3>();

        internal static bool UnderShip(Vector3 p)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.shipBounds == null) return false;
            Bounds b = s.shipBounds.bounds;
            return p.x > b.min.x - 1f && p.x < b.max.x + 1f && p.z > b.min.z - 1f && p.z < b.max.z + 1f && p.y < b.min.y;
        }

        private static bool Roofed(Vector3 p, int mask)
        {
            return Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, ShelterRoof, mask, QueryTriggerInteraction.Ignore);
        }

        // ---- lightning and metal ----
        // The game's targeted strike (StormyWeather): it picks a conductive item outside near a player, shows static on it for ~10 s
        // (SetStaticElectricityWarning, on every game), then strikes there; the blast hurts creatures within 4.5 m, through the ship.
        internal static float MetalAvoid = 5f;           // it will not hide this close to metal scrap lying outside
        internal static float ChargeRange = 7f;          // a static charge this close: it leaves
        private static readonly List<GrabbableObject> charged = new List<GrabbableObject>();
        private static readonly List<float> chargedUntil = new List<float>();
        private static readonly List<GrabbableObject> metal = new List<GrabbableObject>();
        private static float metalAt = -10f;

        internal static void Charge(GrabbableObject g, float secs)
        {
            if (g == null) return;
            int k = charged.IndexOf(g); float until = Time.time + Mathf.Max(secs, 1f) + 2f;
            if (k >= 0) chargedUntil[k] = until; else { charged.Add(g); chargedUntil.Add(until); }
            Plugin.Dbg("Jumping Spider: static charge on " + (g.itemProperties != null ? g.itemProperties.itemName : g.name) + " at " + g.transform.position.ToString("F1") + " (" + secs.ToString("0.0") + " s): jumpers hiding near it will move.");
        }

        // where the nearest live static charge within ChargeRange of p is (Vector3.zero: none)
        internal static Vector3 ChargeNear(Vector3 p)
        {
            Vector3 best = Vector3.zero; float bd = ChargeRange * ChargeRange;
            for (int k = charged.Count - 1; k >= 0; k--)
            {
                if (charged[k] == null || Time.time > chargedUntil[k]) { charged.RemoveAt(k); chargedUntil.RemoveAt(k); continue; }
                float d = (charged[k].transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = charged[k].transform.position; }
            }
            return best;
        }
        internal static bool Charged(Vector3 p) { return charged.Count > 0 && ChargeNear(p) != Vector3.zero; }

        // metal scrap lying outside (the kind the lightning goes for), or a live charge, close to p
        internal static bool NearMetal(Vector3 p, float r)
        {
            if (Charged(p)) return true;
            if (Time.time - metalAt > 3f)
            {
                metalAt = Time.time; metal.Clear();
                foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
                    if (g != null && g.itemProperties != null && g.itemProperties.isConductiveMetal && !g.isInFactory && !g.isInShipRoom && !g.isHeld) metal.Add(g);
            }
            foreach (GrabbableObject g in metal) if (g != null && !g.isHeld && (g.transform.position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        // ---- the ship's underside ----
        internal static bool HullCling = true;           // wild jumpers in a storm cling under the ship's hull when there is a free spot
        internal static float HullSpace = 1.7f;          // apart from each other on the hull (their legs reach ~0.9 m)
        internal static float ShelterSpace = 1.5f;       // apart from each other on the ground
        internal static float HullMaxUp = 5f;            // the hull no higher than this over the ground below it (a leap up)
        internal static string HullInfo = "not looked";

        // another spider has (or is going for) a spot within 'space' of p
        private static bool Taken(JumpingSpiderAI me, Vector3 p, float space, bool hull)
        {
            foreach (JumpingSpiderAI o in JumpingSpiderAI.All.Values)
            {
                if (o == null || o == me || o.isEnemyDead) continue;
                Vector3 at;
                if (hull ? o.HullClaim(out at) : o.ShelterClaim(out at)) { if ((at - p).sqrMagnitude < space * space) return true; }
            }
            return false;
        }
        internal static bool HullFree(JumpingSpiderAI me, Vector3 p) { return !Taken(me, p, HullSpace, true); }

        // a meteor, or the tornado, about to come down on p
        internal static bool Endangered(Vector3 p) { return MeteorWatch.Unsafe(p) || TornadoBridge.Unsafe(p); }

        // a free spot under the ship's hull, the nearest it can walk to: from ground under the ship, straight up to the ship's own
        // collider facing down (a flat, roomy patch: the wall thread's FlatPatch/Roomy). ground = where it leaps up from.
        internal static bool HullSpot(JumpingSpiderAI spider, out Vector3 ground, out Vector3 at, out Vector3 n)
        {
            ground = at = Vector3.zero; n = Vector3.down;
            StartOfRound s = StartOfRound.Instance;
            if (!HullCling || s == null || s.shipBounds == null || s.elevatorTransform == null) { HullInfo = "off"; return false; }
            int mask = s.collidersAndRoomMaskAndDefault;
            int nav = spider.agent != null ? spider.agent.areaMask : NavMesh.AllAreas;
            Vector3 from = spider.transform.position;
            Bounds b = s.shipBounds.bounds; RaycastHit g, up; NavMeshHit h;
            var found = new List<KeyValuePair<Vector3, Vector3>>(); var grounds = new List<Vector3>();
            int looked = 0, hull = 0;
            for (float x = b.min.x - 2f; x <= b.max.x + 2f; x += 1.25f)
                for (float z = b.min.z - 2f; z <= b.max.z + 2f; z += 1.25f)
                {
                    looked++;
                    if (!Physics.Raycast(new Vector3(x, b.min.y - 0.4f, z), Vector3.down, out g, 20f, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (g.transform.IsChildOf(s.elevatorTransform)) continue;               // a step or rail of the ship, not the ground
                    if (!Physics.Raycast(g.point + Vector3.up * 0.4f, Vector3.up, out up, HullMaxUp, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (!up.transform.IsChildOf(s.elevatorTransform) || up.normal.y > -0.85f) continue;
                    hull++;
                    if (!JumpingSpiderAI.GoodSpot(up.point, up.normal, mask)) continue;
                    if (Wet(g.point) || !NavMesh.SamplePosition(g.point, out h, 1.5f, nav)) continue;
                    if (Taken(spider, up.point, HullSpace, true)) continue;
                    if (NearMetal(up.point, MetalAvoid) || NearMetal(g.point, MetalAvoid)) continue;   // the lightning goes for metal
                    if (Endangered(up.point) || Endangered(g.point)) continue;       // a meteor about to come down there (JumpingSpiderMeteors.cs)
                    found.Add(new KeyValuePair<Vector3, Vector3>(up.point, up.normal)); grounds.Add(h.position);
                }
            var order = new List<int>(); for (int k = 0; k < found.Count; k++) order.Add(k);
            order.Sort((i, j) => (grounds[i] - from).sqrMagnitude.CompareTo((grounds[j] - from).sqrMagnitude));
            int paths = 0;
            foreach (int k in order)
            {
                if (++paths > 8) break;
                if (NavMesh.CalculatePath(from, grounds[k], nav, shelterPath) && shelterPath.status == NavMeshPathStatus.PathComplete)
                { ground = grounds[k]; at = found[k].Key; n = found[k].Value; HullInfo = "looked " + looked + ", hull over " + hull + ", spots " + found.Count + ", took " + at.ToString("F1"); return true; }
            }
            HullInfo = "looked " + looked + ", hull over " + hull + ", spots " + found.Count + ", none it can walk under";
            return false;
        }

        // the nearest dry spot with something solid overhead that it can walk to: rings round it, and the ground under the ship
        internal static bool Shelter(JumpingSpiderAI spider, out Vector3 best)
        {
            best = Vector3.zero; shelterSpots.Clear();
            StartOfRound s = StartOfRound.Instance;
            int mask = s.collidersAndRoomMaskAndDefault;        // includes trees (the game's tree layer)
            int nav = spider.agent != null ? spider.agent.areaMask : NavMesh.AllAreas;
            Vector3 from = spider.transform.position;
            NavMeshHit h;
            if (Roofed(from, mask) && !Wet(from) && !Taken(spider, from, ShelterSpace, false) && !NearMetal(from, MetalAvoid) && !Endangered(from)) { best = from; return true; }   // under something already
            float[] rings = { 2f, 4f, 7f, 11f, 16f, 22f, 30f, 38f, 45f };
            foreach (float r in rings)
            {
                if (r > ShelterReach) break;
                int n = Mathf.Clamp(Mathf.RoundToInt(r * 1.5f), 8, 48);
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n;
                    Vector3 p = from + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (NavMesh.SamplePosition(p, out h, 2f, nav)) shelterSpots.Add(h.position);
                }
            }
            // under the ship: the ground below its hull (found from below the floor down)
            if (s.shipBounds != null)
            {
                Bounds b = s.shipBounds.bounds; RaycastHit rh;
                for (float x = b.min.x + 1f; x < b.max.x; x += 2f)
                    for (float z = b.min.z + 1f; z < b.max.z; z += 2f)
                        if (Physics.Raycast(new Vector3(x, b.min.y - 0.6f, z), Vector3.down, out rh, 20f, s.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                            && NavMesh.SamplePosition(rh.point, out h, 1.5f, nav)) shelterSpots.Add(h.position);
            }
            shelterSpots.Sort((p1, p2) => (p1 - from).sqrMagnitude.CompareTo((p2 - from).sqrMagnitude));
            int paths = 0;
            foreach (Vector3 q in shelterSpots)
            {
                if (Wet(q) || (s.shipBounds != null && s.shipBounds.bounds.Contains(q)) || !Roofed(q, mask)) continue;
                if (Taken(spider, q, ShelterSpace, false)) continue;           // another jumper is there (or going there)
                if (NearMetal(q, MetalAvoid)) continue;                        // the lightning goes for metal
                if (Endangered(q)) continue;                                    // a meteor about to come down there (JumpingSpiderMeteors.cs)
                if (++paths > 12) break;                                   // paths are the dear part
                if (NavMesh.CalculatePath(from, q, nav, shelterPath) && shelterPath.status == NavMeshPathStatus.PathComplete) { best = q; return true; }
            }
            return false;
        }

        // ---- a storm that comes on later (a weather mod, a forced change): the weather is read live, so it is seen at once ----
        private static JumpingSpiderAI former;                           // host: the last stowaway that got off (named or not)
        private static StartOfRound formerFor;
        internal static void GotOff(JumpingSpiderAI spider) { former = spider; formerFor = StartOfRound.Instance; }

        // the stowaway that got off, out on a stormy moon: it runs back to the ship (the same run as for the ship leaving)
        internal static bool CallsHome(JumpingSpiderAI spider)
        {
            if (spider == null || spider.isEnemyDead || spider != former || !Hazard) return false;
            // in the facility the weather cannot reach him, and there is no path to the ship from there: he is called once he is out
            if (!spider.isOutside) return false;
            StartOfRound s = StartOfRound.Instance;
            return s != null && s == formerFor && s.shipHasLanded && !s.inShipPhase && Stowaway.CanTakeBack;
        }

        private static bool calling;
        internal static void StormTick(StartOfRound s)
        {
            if (s == null) return;
            if (former != null && (former.isEnemyDead || s != formerFor || s.inShipPhase)) { former = null; calling = false; }
            if (!Hazard) { if (calling && former != null && !SpiderPet.Is(former)) former.Recalled = false; calling = false; return; }
            Stowaway.StayIn();                                           // at the doorway: back in
            if (former == null) return;
            bool want = CallsHome(former);
            if (!SpiderPet.Is(former)) former.Recalled = want;           // (the named one is set by SpiderPet.Tick)
            if (want && !calling) Plugin.Dbg("Jumping Spider: " + HazardName + " on " + s.currentLevel.PlanetName + ", the stowaway that got off runs back to the ship (" + Vector3.Distance(former.transform.position, Stowaway.DoorOutside()).ToString("0") + " m from the doors).");
            calling = want;
        }

        // this weather sends it toward the ship (and the ship is there for it: the stowaway option on, nobody aboard already)
        internal static bool Seeks(JumpingSpiderAI spider)
        {
            if (!Flooded && !Eclipsed) return false;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !s.shipHasLanded || s.shipIsLeaving || s.inShipPhase || !Plugin.JumpingSpiderStowaway.Value || Stowaway.Taken) return false;
            if (SpiderPet.Named && !SpiderPet.Is(spider)) return false;
            return true;
        }

        // Its wandering walk, while it seeks the ship: to an AI node 6-30 m off that is nearer the doors than it is (dry, on a flooded moon),
        // or to the doors themselves once they are that close; nothing nearer it can walk to: it stays put (its hops lean the same way).
        // False: it does not seek the ship, and wanders as on any day.
        internal static bool WalkToShip(JumpingSpiderAI spider)
        {
            if (spider.InShelter) return true;                         // a storm: it stays in (or on its way to) its shelter, no wandering
            if (!Seeks(spider)) return false;
            Vector3 door = Stowaway.DoorOutside(); if (door == Vector3.zero) return false;
            Vector3 at = spider.transform.position;
            float now = Cost(at, door);
            if (now < Stowaway.DoorRange * 0.5f) return true;             // there already: it waits by the doors (no wandering off)
            // first choice: dry ground by the doors that it can walk to, however far round that is (on Experimentation in a flood the
            // way is round the south of the basin)
            if (spider.LeapAllTheWay()) return true;                     // a chain of leaps that gets there beats the walk round
            Vector3 g;
            if (DoorGround(spider, door, out g) && Cost(g, door) < now - 2f && spider.SetDestinationToPosition(g, true)) { walking[spider.GetInstanceID()] = Time.time; Log("walks round to the ground by the ship's doors", now); return true; }
            var nodes = new List<Vector3>();
            foreach (GameObject n in spider.allAINodes)
            {
                if (n == null) continue;
                Vector3 p = n.transform.position; float d = Vector3.Distance(p, at);
                if (d < 6f || d > 30f || Cost(p, door) >= now - 3f || Wet(p)) continue;
                nodes.Add(p);
            }
            nodes.Sort((p1, p2) => Cost(p1, door).CompareTo(Cost(p2, door)));
            for (int k = 0; k < nodes.Count && k < 6; k++)
                if (spider.SetDestinationToPosition(nodes[k], true)) { Log("walks toward the ship", Vector3.Distance(nodes[k], door)); return true; }
            // nothing nearer it can walk to (on a flooded moon the water may cut the way): it stays put and waits to leap across,
            // rather than wander off (now and then it does wander, so it cannot sit stuck all day)
            if (UnityEngine.Random.value < 0.3f) return false;
            Log("can walk no nearer the ship and waits to leap", now);
            return true;
        }

        // Ground by the doors (outside the ship: the doors' own point is on the ship's NavMesh, which no path from outside reaches):
        // rings 5-17 m round the doors, dry, with a clear line to the doors (so it can hop in from there) and a whole walk from where
        // the spider is, on the NavMesh it may walk (the game keeps land creatures out of its Water area). The one nearest the doors.
        private static readonly NavMeshPath ringPath = new NavMeshPath();
        private static readonly List<Vector3> spots = new List<Vector3>();
        internal static bool DoorGround(JumpingSpiderAI spider, Vector3 door, out Vector3 best, bool walk = true)
        {
            best = Vector3.zero; spots.Clear();
            int mask = spider.agent != null ? spider.agent.areaMask : Areas();
            Vector3 from = spider.transform.position;
            StartOfRound s = StartOfRound.Instance;
            for (float r = 5f; r <= 17f; r += 4f)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector3 p = door + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(p, out h, 4f, mask)) continue;
                    Vector3 q = h.position;
                    if (Wet(q) || Mathf.Abs(q.y - door.y) > 6f || OnShipTop(q)) continue;
                    if (s != null && s.shipBounds != null && s.shipBounds.bounds.Contains(q)) continue;
                    if (Physics.Linecast(q + Vector3.up * 0.8f, door + Vector3.up * 0.8f, s.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                    spots.Add(q);
                }
            // nearest the doors first; the first it can walk to (paths are the dear part, so as few as that takes)
            spots.Sort((p1, p2) => Cost(p1, door).CompareTo(Cost(p2, door)));
            foreach (Vector3 q in spots)
                if (!walk || (NavMesh.CalculatePath(from, q, mask, ringPath) && ringPath.status == NavMeshPathStatus.PathComplete)) { best = q; break; }
            if (best == Vector3.zero && walk) Note("no dry ground by the doors that it can walk to");
            return best != Vector3.zero;
        }

        // it has a dry walk round to the doors (found in the last 15 s)
        private static readonly Dictionary<int, float> walking = new Dictionary<int, float>();
        internal static void ForgetWalks() { walking.Clear(); }         // a new moon: last moon's jumpers are gone
        internal static bool WalkingRound(JumpingSpiderAI spider) { float t; return walking.TryGetValue(spider.GetInstanceID(), out t) && Time.time - t < 15f; }

        internal static bool Diag = false;   // test only: why a hop toward the ship was turned down
        internal static void Note(string why) { if (Diag) Plugin.Dbg("Jumping Spider (weather diag): " + why); }

        private static float loggedAt = -100f;
        private static void Log(string what, float metres)
        {
            if (Time.time - loggedAt < 10f) return;
            loggedAt = Time.time;
            Plugin.Dbg("Jumping Spider: " + Why + ", it " + what + " (" + metres.ToString("F0") + " m from the doors).");
        }

        // how far a spot is from the doors, for seeking: height counts double, so under the ship (below the doors) is not "there"
        internal static float Cost(Vector3 p, Vector3 door)
        {
            Vector3 d = p - door; return new Vector2(d.x, d.z).magnitude + 2f * Mathf.Abs(d.y);
        }

        // ---- the flood water ----
        private static FloodWeather flood;
        private static Collider water;
        private static float lookedAt = -10f;
        private static string logged = "";

        // the water's surface now (world height), or NaN when nothing is flooded
        internal static float WaterY()
        {
            if (!Flooded) return float.NaN;
            if (flood == null || !flood.isActiveAndEnabled)
            {
                if (Time.time - lookedAt < 5f) return float.NaN;
                lookedAt = Time.time;
                flood = UnityEngine.Object.FindObjectOfType<FloodWeather>();
                water = null;
                if (flood == null) return float.NaN;
                foreach (QuicksandTrigger q in flood.GetComponentsInChildren<QuicksandTrigger>(true))
                    if (q != null && q.isWater) { water = q.GetComponent<Collider>(); if (water != null) break; }
            }
            float y = water != null && water.enabled ? water.bounds.max.y : flood.transform.position.y;
            string key = (water != null ? "trigger" : "object") + (StartOfRound.Instance != null ? StartOfRound.Instance.randomMapSeed : 0);
            if (key != logged) { logged = key; Plugin.Dbg("Jumping Spider: flood water found (" + (water != null ? "water trigger top " + y.ToString("F2") : "no water trigger, object height " + y.ToString("F2")) + "; flood object at " + flood.transform.position.y.ToString("F2") + ")."); }
            return y;
        }

        // deep water over this spot?
        internal static bool Wet(Vector3 spot)
        {
            float y = WaterY();
            return (!float.IsNaN(y) && y - spot.y > DeepWater) || WildWater.Wet(spot);   // flood water, or any of the game's own water (ponds, lakes)
        }

        // the NavMesh areas it may use: all, less the game's "Water" area on a flooded moon
        internal static int Areas()
        {
            if (!Flooded) return NavMesh.AllAreas;
            int w = NavMesh.GetAreaFromName("Water");
            return w < 0 ? NavMesh.AllAreas : NavMesh.AllAreas & ~(1 << w);
        }

    }

    // every game: the static warning before a targeted lightning strike (the host's jumpers use it)
    [HarmonyLib.HarmonyPatch(typeof(StormyWeather), nameof(StormyWeather.SetStaticElectricityWarning))]
    internal static class StaticWarningPatch
    {
        static void Postfix(Unity.Netcode.NetworkObject warningObject, float particleTime)
        {
            try { if (warningObject != null) StowWeather.Charge(warningObject.GetComponent<GrabbableObject>(), particleTime); }
            catch (Exception e) { CaughtLog.Once(e, "Jumping Spider: static warning hook"); }
        }
    }
}
