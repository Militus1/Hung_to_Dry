// Den trips: a few times each landing the named jumping spider gathers a bit for his den (dry leaf, grass stem, twig, pebble), carries it
// home in his mouth and puts it down there; on the plain ship that very piece is added to the funnel den (JumpingSpiderDen.cs), with Wider
// Ship or 2 Story Ship he brings it to under his hammock. The way in and out is the fetch visit (Stowaway.Visit). The host decides; every
// game draws the piece from its number. It sits below first aid, guarding, rescues and shelter in the AI's order, so those come first.
using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class DenCarry
    {
        internal const string Name = "HungToDry.JumpingSpiderDenTrip";
        internal static int Done;                                // host: trips finished this landing
        internal static float NextAt;                            // host: not before (0: not set for this landing yet)

        private static bool on, atProp;                          // a piece is being carried: by the creature 'carrier', or by the figure aboard
        private static ulong carrier;
        private static int number;                               // which find it is (JumpingSpiderDen.cs draws it from this)
        private static GameObject piece;
        private static float nextSend;

        internal static bool OnProp { get { return on && atProp; } }
        internal static int Number { get { return number; } }

        internal static void Hold(ulong who, bool figure, int find) { on = true; carrier = who; atProp = figure; number = find; Send(); }
        internal static void Clear() { if (!on) return; on = false; Remove(); Send(); }

        // host: it is home: on to the den
        internal static void Deliver()
        {
            if (!on) return;
            on = false; Remove(); Done++;
            SpiderHammock.Brought(number);
            Send();
        }

        internal static void Reset() { on = false; Done = 0; NextAt = 0f; Remove(); }

        // every game, every frame
        internal static void Tick()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null) return;
            if (Net.IsHost)
            {
                if (on && atProp && !Stowaway.Visiting) Deliver();       // the visit was cut short (take-off): he is aboard with it all the same
                if (s.inShipPhase) { Done = 0; NextAt = 0f; }           // (after the delivery: a new landing starts from none)
                if (on && Time.time >= nextSend) Send();
            }
            if (!on) { Remove(); return; }
            Transform body = null;
            if (atProp) body = Stowaway.PropBody();
            else { JumpingSpiderAI a = JumpingSpiderAI.Find(carrier); if (a != null) body = a.MouthBone(); }
            if (body == null) { Remove(); return; }
            if (piece != null && piece.transform.parent == body) return;
            Remove();
            piece = SpiderHammock.MouthPiece(number, body);
        }

        private static void Remove()
        {
            if (piece == null) return;
            foreach (MeshFilter f in piece.GetComponentsInChildren<MeshFilter>(true)) UnityEngine.Object.Destroy(f.sharedMesh);
            UnityEngine.Object.Destroy(piece);
            piece = null;
        }

        private static void Send()
        {
            try
            {
                nextSend = Time.time + 1f;
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new FastBufferWriter(24, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(on); w.WriteValueSafe(atProp); w.WriteValueSafe(carrier); w.WriteValueSafe(number);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Den trip message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != NetworkManager.ServerClientId) return;
                bool was = on; int before = number;
                reader.ReadValueSafe(out on); reader.ReadValueSafe(out atProp); reader.ReadValueSafe(out carrier); reader.ReadValueSafe(out number);
                if (was != on || before != number) Remove();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Den trip message failed: " + e.Message); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Start))]
    internal static class DenCarryResetPatch { private static void Postfix() { DenCarry.Reset(); } }

    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit (seconds, metres)
        internal static float TripFirstMin = 45f, TripFirstMax = 90f, TripGapMin = 90f, TripGapMax = 150f, TripGiveUp = 120f, TripPick = 1.5f;

        private enum TripStep : byte { None, ToSpot, Pick, Home }
        private TripStep tripStep;
        private Vector3 tripSpot;
        private float tripSince, tripSeen;
        private const string HomeLeapWhy = "the way home";
        private Vector3 homeLeapTo;
        private float homeLeapAt, homeLook;

        private bool TripAllowed()
        {
            StartOfRound s = StartOfRound.Instance;
            return SpiderPet.Is(this) && s != null && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && s.currentLevel != null && s.currentLevel.spawnEnemiesAndScrap
                && !isEnemyDead && !stowed && !Recalled && isOutside && mood == Mood.Calm && !(stunNormalizedTimer > 0f) && followStep == FollowStep.None
                && medicFor == null && medicBoss == null && guardFor == null && rescueFor == null && foe == null && waitFor == null    // somebody needs him, or he sits by a thrower
                && !SpiderFetch.Carrying(this) && !Stowaway.Taken && !StowWeather.Seeks(this) && agent != null && agent.enabled && agent.isOnNavMesh;
        }

        private void TripStop(string why)
        {
            if (tripStep == TripStep.None) return;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " gives up the den trip (" + why + ").");
            tripStep = TripStep.None;
            DenCarry.Clear();
            DenCarry.NextAt = Time.time + UnityEngine.Random.Range(30f, 60f);
        }

        // Host, every frame, before anything else can take over: if something more important has had him, he lets the piece go.
        private void TripGuard()
        {
            if (tripStep == TripStep.None) return;
            if (LeapingHome) tripSeen = Time.time;          // (his leap back toward home is part of the trip)
            else if (!TripAllowed()) TripStop("something else came up");
            else if (Time.time - tripSeen > 2f) TripStop("he was busy");
        }

        // Host, every frame, from AttackUpdate (calm, nothing else under way). True = the trip has dealt with this frame.
        private bool TripUpdate()
        {
            tripSeen = Time.time;
            if (LeapingHome) return false;                  // crouched, in the air or landing: the usual code flies it
            if (tripStep == TripStep.None)
            {
                if (!TripAllowed() || SpiderHammock.Trips <= 0 || LightGameOn) return false;
                if (DenCarry.NextAt <= 0f) DenCarry.NextAt = Time.time + UnityEngine.Random.Range(TripFirstMin, TripFirstMax);
                if (Time.time < DenCarry.NextAt) return false;
                Vector3 way = Stowaway.HomeSpot();
                if (!Stowaway.DoorsOpen || way == Vector3.zero) { DenCarry.NextAt = Time.time + 10f; return false; }
                // cut off from home already (also with this landing's trips done): no trip, he leaps back on to ground that leads there
                if (!WayHome(transform.position, way)) { DenCarry.NextAt = Time.time + 10f; return HomeLeap(way, false); }
                if (DenCarry.Done >= SpiderHammock.Trips || !TripFind()) { DenCarry.NextAt = Time.time + 10f; return false; }
                tripStep = TripStep.ToSpot; tripSince = Time.time;
                Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " goes looking for something for his den at " + tripSpot.ToString("F1") + ".");
            }
            switch (tripStep)
            {
                case TripStep.ToSpot:
                    if (Flat(transform.position, tripSpot) < 1.2f)
                    {
                        tripStep = TripStep.Pick; tripSince = Time.time;
                        agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
                    }
                    else if (Time.time - tripSince > 20f) TripStop("could not get to it");
                    break;
                case TripStep.Pick:
                    if (Time.time - tripSince < TripPick) break;
                    tripStep = TripStep.Home; tripSince = Time.time;
                    DenCarry.Hold(NetworkObjectId, false, SpiderHammock.NextFind());
                    break;
                case TripStep.Home:
                    Vector3 home = Stowaway.HomeSpot();
                    if (home != Vector3.zero && Flat(transform.position, home) < SpiderPet.BoardRange && Mathf.Abs(home.y - transform.position.y) < 2f && Stowaway.Visit(this, true))
                    {
                        tripStep = TripStep.None;
                        DenCarry.NextAt = Time.time + UnityEngine.Random.Range(TripGapMin, TripGapMax);
                    }
                    else if (Time.time - tripSince > TripGiveUp) TripStop("could not get home");
                    else if (home != Vector3.zero && Time.time >= homeLook)
                    {
                        homeLook = Time.time + 2f;
                        if (!WayHome(transform.position, home) && HomeLeap(home, true)) tripSince = Time.time;
                    }
                    break;
            }
            return tripStep != TripStep.None || stowed;
        }

        // somewhere a few metres off that he can walk to
        private bool TripFind()
        {
            for (int tries = 0; tries < 10; tries++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 8f);
                NavMeshHit hit;
                // a whole path to it: SetDestinationToPosition also takes one that stops short, and the spot may be on another piece of mesh
                if (NavMesh.SamplePosition(transform.position + new Vector3(r.x, 0f, r.y), out hit, 2f, NavMesh.AllAreas) && Walkable(transform.position, hit.position, new NavMeshPath()) && SetDestinationToPosition(hit.position, true))
                { tripSpot = hit.position; return true; }
            }
            return false;
        }

        // a walk from 'from' ends where the trip counts him home (the same reach as the arrival test in TripUpdate)
        private bool WayHome(Vector3 from, Vector3 home)
        {
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, home, agent.areaMask, path) || path.corners.Length == 0) return false;
            if (path.status == NavMeshPathStatus.PathComplete) return true;
            Vector3 end = path.corners[path.corners.Length - 1];
            return Flat(end, home) < SpiderPet.BoardRange && Mathf.Abs(home.y - end.y) < 2f;
        }

        // walking gets him no nearer: the path home stops short right where he stands
        private bool WalkedOut(Vector3 home)
        {
            if (!agent.isOnNavMesh || WayHome(transform.position, home)) return false;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(transform.position, home, agent.areaMask, path) || path.corners.Length == 0) return true;
            return Flat(transform.position, path.corners[path.corners.Length - 1]) < 1.5f;
        }

        // the leap (or chain of leaps) HomeLeap started is still under way
        private bool LeapingHome
        {
            get
            {
                if (Jumping) return jumpWhy == HomeLeapWhy;
                if (!hopping) return false;
                if (mood == Mood.Aim) return hopTo == homeLeapTo;
                return (mood == Mood.Hop || mood == Mood.Landed) && leapTo == homeLeapTo;
            }
        }

        // host: no walk home from here (a piece of mesh joined to nothing). He leaps, in plain sight like any hop, to the nearest ground
        // that does lead home; with none in one leap, by a chain of them. Empty-mouthed, he stays if somebody he can walk to is with him.
        private bool HomeLeap(Vector3 home, bool carrying)
        {
            if (NerveHolds || Time.time < homeLeapAt) return false;
            homeLeapAt = Time.time + 8f;
            StartOfRound s = StartOfRound.Instance;
            Vector3 from = transform.position;
            if (!carrying && CrewWithinWalk(s, from)) return false;
            if (HopToWayHome(s, from, home)) return true;
            List<JumpStep> plan;
            PlanJumps(home, 6, JumpKinds.Ground, out plan, SpiderPet.BoardRange);
            if (plan.Count > 0 && WayHome(plan[plan.Count - 1].To, home) && QueueJumps(plan, HomeLeapWhy)) return true;
            Plugin.Dbg("Jumping Spider: no way home on foot or by leaping from " + from.ToString("F1") + ".");
            return false;
        }

        // a living crewmate he can walk to
        private bool CrewWithinWalk(StartOfRound s, Vector3 from)
        {
            NavMeshHit h;
            foreach (var p in s.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && NavMesh.SamplePosition(p.transform.position, out h, 2f, agent.areaMask) && Walkable(from, h.position, new NavMeshPath())) return true;
            return false;
        }

        // one leap to the nearest ground that leads home. True = he is aiming it.
        private bool HopToWayHome(StartOfRound s, Vector3 from, Vector3 home)
        {
            NavMeshHit h;
            for (float r = 2f; r <= HopFar; r += 2f)
                for (int i = 0; i < 16; i++)
                {
                    if (!NavMesh.SamplePosition(from + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * r, out h, 1.5f, agent.areaMask)) continue;
                    Vector3 to = h.position;
                    float up = to.y - from.y;
                    if (up > 4f || up < -6f || StowWeather.Wet(to) || MeteorWatch.Unsafe(to) || !WayHome(to, home) || !ArcClear(from, to, HopArc(from, to))) continue;
                    if (System.Array.Exists(s.allPlayerScripts, p => Fair(p) && Vector3.Distance(p.transform.position, to) < 2.5f)) continue;
                    hopTo = homeLeapTo = to; hopping = true; watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                    agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
                    SetMood(Mood.Aim);
                    Plugin.Dbg("Jumping Spider: no way home on foot from " + from.ToString("F1") + ", it leaps to " + to.ToString("F1") + ".");
                    return true;
                }
            return false;
        }

        // Host, from the AI interval: walking to the spot, standing over it, carrying it home.
        private bool TripInterval()
        {
            if (tripStep == TripStep.None || !SpiderPet.Is(this) || mood != Mood.Calm) return false;
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (tripStep == TripStep.Pick) { agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            else
            {
                Vector3 to = tripStep == TripStep.ToSpot ? tripSpot : Stowaway.HomeSpot();
                if (to != Vector3.zero) { if (agent.speed <= 0f) agent.speed = WalkSpeed; SetDestinationToPosition(to, false); }
            }
            base.DoAIInterval();
            return true;
        }
    }
}
