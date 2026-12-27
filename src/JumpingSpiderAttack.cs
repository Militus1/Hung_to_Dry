// What the jumping spider does with its leap. It is a neutral creature: it does not hunt players. Hit it and it warns you off: it creeps
// round to face you, rears up and lunges, stopping short, then backs away. And it picks tulip snakes off players: bring one near enough
// with a snake on you and it rears up for a moment, leaps at you, takes every snake off, drops back to the ground and carries on. The host
// decides everything and announces each change once (with the leap's start, end, time and height); every game draws it from that.
using System;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // Sent over the network as a byte (its place in this list): add new moods at the end only, never reorder or remove one,
        // or games on different builds read each other's moods wrongly.
        internal enum Mood : byte { Calm, Annoyed, Tell, Air, Landed, Greet, Help, Drop, Aim, Hop, Stalk, Coil, Pounce, Eat, Ready, Mount, Latch, Climb, Perch, Dance, Jam, Hide, Hidden, Unhide, Threat, Guard, Jig, Droop, Lurk, Boo, Touch, Ward, Court, Warn }
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.SnakeRange 20'
        internal static float TellTime = 0.85f;      // the rearing-up warning
        internal static float HelpTell = 0.35f;      // the shorter one before it goes for a tulip snake
        internal static float LeapReach = 7f, NoticeRange = 12f, WarnShort = 1.6f;   // a warning lunge stops this far short of the player
        internal static float SnakeRange = 7f;       // how near (and in plain sight) a player with a tulip snake on them must come for it to help
        internal const string MoodName = "HungToDry.JumpingSpiderMood";
        internal const float LeapSpeed = 9f;         // m/s: a leap takes its length / 9 seconds (each kind of leap clamps that to its own range)
        private const float LandTime = 0.45f;

        private Mood mood = Mood.Calm;
        private float moodAt, fleeUntil, nextTry, nextSnakeLook;
        private bool helping, plucked;
        private Vector3 leapFrom, leapTo, fleeFrom; private float leapDur = 0.6f, leapArc = 1.4f;
        private PlayerControllerB victim;

        private static bool Fair(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isInsideFactory && !p.isInHangarShipRoom && !Cocoon.IsCocooned(p);
        }

        private PlayerControllerB Nearest(float range)
        {
            PlayerControllerB best = null; float bd = range;
            if (StartOfRound.Instance != null)
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (!Fair(p)) continue;
                    float d = Vector3.Distance(p.transform.position, transform.position);
                    if (d < bd) { bd = d; best = p; }
                }
            return best;
        }

        private static bool Flying(Mood m) { return m == Mood.Air || m == Mood.Drop || m == Mood.Hop || m == Mood.Pounce || m == Mood.Mount || m == Mood.Climb; }
        private bool InFlight { get { return Flying(mood); } }
        private bool Acting { get { return mood == Mood.Tell || mood == Mood.Aim || mood == Mood.Coil || mood == Mood.Ready || mood == Mood.Latch || Posed || InFlight || mood == Mood.Landed; } }

        // ---- tulip snakes ----
        private static bool On(FlowerSnakeEnemy f, PlayerControllerB p) { return f != null && !f.isEnemyDead && f.clingingToPlayer == p; }

        // when each tulip snake got on to whoever it is on (host). A snake that has only just landed is left alone for a while.
        private static readonly System.Collections.Generic.Dictionary<int, float> ClungSince = new System.Collections.Generic.Dictionary<int, float>();
        internal static void ForgetSnakes() { ClungSince.Clear(); }      // a new moon: last moon's tulip snakes are gone
        internal static void NoteCling(FlowerSnakeEnemy f) { if (f != null) ClungSince[f.GetInstanceID()] = Time.time; }

        private static bool Ripe(FlowerSnakeEnemy f)
        {
            if (ApiLeftAlone.Contains(f)) return false;
            float since;
            if (!ClungSince.TryGetValue(f.GetInstanceID(), out since)) { NoteCling(f); since = Time.time; }
            return Time.time - since >= Plugin.JumpingSpiderSnakeDelay.Value;
        }

        // does this player still have a snake it would take?
        private static bool HasSnake(PlayerControllerB p)
        {
            if (RoundManager.Instance != null)
                foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies) { FlowerSnakeEnemy f = e as FlowerSnakeEnemy; if (On(f, p) && Ripe(f)) return true; }
            return false;
        }

        // the nearest player it can see, close by, who has had a tulip snake on them long enough
        private PlayerControllerB Snaked()
        {
            PlayerControllerB best = null; float bd = SnakeRange;
            if (RoundManager.Instance == null) return null;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                FlowerSnakeEnemy f = e as FlowerSnakeEnemy;
                if (f == null || f.isEnemyDead || !Fair(f.clingingToPlayer) || !Ripe(f)) continue;
                Vector3 to = f.clingingToPlayer.transform.position - transform.position;
                if (to.y > 7f || to.y < -5f) continue;
                if (to.magnitude < bd && Clear(f.clingingToPlayer)) { bd = to.magnitude; best = f.clingingToPlayer; }
            }
            return best;
        }

        private bool LookForSnakes()
        {
            if (Time.time < nextSnakeLook || Time.time < nextTry || stunNormalizedTimer > 0f) return false;
            nextSnakeLook = Time.time + 0.4f;
            PlayerControllerB p = Snaked();
            if (p == null) return false;
            victim = p; watching = p; helping = true; looking = null; fleeUntil = 0f;
            SetMood(Mood.Help);
            Plugin.Dbg("Jumping Spider: sees a tulip snake on " + p.playerUsername + ", goes to help.");
            return true;
        }

        private int PluckSnakes(PlayerControllerB p, bool all = false)     // all: a rescue does not wait the usual delay
        {
            var list = new System.Collections.Generic.List<FlowerSnakeEnemy>();
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies) { FlowerSnakeEnemy f = e as FlowerSnakeEnemy; if (On(f, p) && (all ? !ApiLeftAlone.Contains(f) : Ripe(f))) list.Add(f); }
            Feed(SnakeFills * list.Count);
            Grab(list.ConvertAll(x => (EnemyAI)x), HoldFor);   // into the mouth (JumpingSpiderCarry.cs); the bite kills them
            foreach (FlowerSnakeEnemy f in list)
            {
                SpiderGift.OurCatch(f);
                try { f.HitEnemyOnLocalClient(1, Vector3.zero, null, true); }
                catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider: could not take a tulip snake off: " + x.Message); }
                HungToDry.HungToDryAPI.Jumper.PreyCaught(this, f);
            }
            return list.Count;
        }

        // Every jump (hops, lunges, pounces, climbs, getting on and off a player) is this many times quicker than the time worked out
        // where it starts. Live with the kit on the host: 'set JumpingSpiderAI.JumpSpeed 1'.
        internal static float JumpSpeed = 1.6f;

        private void SetMood(Mood m)
        {
            if (Flying(m) && JumpSpeed > 0f) leapDur /= JumpSpeed;   // every flight sets leapDur just before this
            TakeFacing(m);                                             // a leap that keeps facing something (JumpingSpiderSideways.cs)
            if (!(m == Mood.Perch || (m == Mood.Climb && carPending))) { carRide = false; car = null; }   // only the roof leap and the perch after it ride a cruiser (JumpingSpiderCruiser.cs)
            carPending = false;
            if (m != Mood.Mount && m != Mood.Latch) rescueState = 0;           // off their head: no more slow fall (JumpingSpiderRescue.cs)
            if (m != Mood.Ready && m != Mood.Mount && m != Mood.Latch) forcedRide = false;   // that ride is over: a later one is timed again (JumpingSpiderRideKey.cs)
            mood = m; moodAt = Time.time;
            SendMood();
        }

        private float nextMoodSend;
        // Host -> every other game: the mood and the leap that goes with it (from, to, seconds, arc), the victim, the trunk or wall
        // normal and trunk radius, the perch turn, then the cruiser it rides (0 = none) with the spot and normal in its space. OnMood
        // reads them in this order; the perch turn and the cruiser last, read only if they are there (so a shorter message from an
        // older build still reads). Last of all the facing of a sideways leap (NaN = the way it goes; JumpingSpiderSideways.cs).
        // Sent on each change and again once a second while not Calm, so a game that missed one catches up.
        private void SendMood()
        {
            nextMoodSend = Time.time + 1f;
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(160, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe((byte)mood);
                    w.WriteValueSafe(leapFrom); w.WriteValueSafe(leapTo); w.WriteValueSafe(leapDur); w.WriteValueSafe(leapArc); w.WriteValueSafe(victim != null ? (int)victim.playerClientId : -1); w.WriteValueSafe(clingN); w.WriteValueSafe(clingR); w.WriteValueSafe(perchSpinTo);
                    w.WriteValueSafe(carRide && car != null ? car.NetworkObjectId : 0UL); w.WriteValueSafe(carTo); w.WriteValueSafe(carN);
                    w.WriteValueSafe(leapFace);
                    w.WriteValueSafe(greetWave);
                    w.WriteValueSafe(stareAt != null ? stareAt.NetworkObjectId : 0UL);
                    w.WriteValueSafe(guardFor != null ? (int)guardFor.playerClientId : -1); w.WriteValueSafe(guardFlags); w.WriteValueSafe(guardHiss);
                    w.WriteValueSafe(rescueState);
                    w.WriteValueSafe(coldRide);                                 // (JumpingSpiderSnowRain.cs)
                    nm.CustomMessagingManager.SendNamedMessageToAll(MoodName, w);
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        internal static void OnMood(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte m; Vector3 f, t; float dur, arc;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out m); reader.ReadValueSafe(out f); reader.ReadValueSafe(out t); reader.ReadValueSafe(out dur); reader.ReadValueSafe(out arc);
                int who; reader.ReadValueSafe(out who);
                Vector3 cn; reader.ReadValueSafe(out cn); float cr; reader.ReadValueSafe(out cr);
                float spin = 0f; if (reader.Position < reader.Length) reader.ReadValueSafe(out spin);
                ulong carId = 0UL; Vector3 cto = Vector3.zero, cnl = Vector3.up;
                if (reader.Position < reader.Length) { reader.ReadValueSafe(out carId); reader.ReadValueSafe(out cto); reader.ReadValueSafe(out cnl); }
                float face = float.NaN; if (reader.Position < reader.Length) reader.ReadValueSafe(out face);
                bool wave = true; if (reader.Position < reader.Length) reader.ReadValueSafe(out wave);
                ulong stareId = 0UL; if (reader.Position < reader.Length) reader.ReadValueSafe(out stareId);
                int body = -1; byte flags = 0, hiss = 0; if (reader.Position < reader.Length) { reader.ReadValueSafe(out body); reader.ReadValueSafe(out flags); reader.ReadValueSafe(out hiss); }
                byte rescue = 0; if (reader.Position < reader.Length) reader.ReadValueSafe(out rescue);
                bool cold = false; if (reader.Position < reader.Length) reader.ReadValueSafe(out cold);
                JumpingSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner) return;
                a.perchSpinTo = spin; a.greetWave = wave;
                a.guardFor = body >= 0 && body < StartOfRound.Instance.allPlayerScripts.Length ? StartOfRound.Instance.allPlayerScripts[body] : null;
                a.guardFlags = flags; a.guardHiss = hiss; a.rescueState = rescue; a.coldRide = cold;
                VehicleController rc = carId != 0UL && ((Mood)m == Mood.Climb || (Mood)m == Mood.Perch) ? Net.Find<VehicleController>(carId, true) : null;
                a.car = rc; a.carRide = rc != null; a.carTo = cto; a.carN = cnl;
                a.stareAt = stareId != 0UL ? Net.Find<EnemyAI>(stareId, true) : null;
                if (a.mood == (Mood)m) return;
                if ((Mood)m == Mood.Perch && a.mood != Mood.Perch) a.perchSpin = spin * 0.5f;
                a.clingN = cn; a.clingR = cr; a.leapFrom = f; a.leapTo = t; a.leapDur = Mathf.Max(0.1f, dur); a.leapArc = arc; a.leapFace = face;
                bool was = a.InFlight, will = Flying((Mood)m);
                if (was && !will) { a.snaps.Clear(); a.serverPosition = t; a.transform.position = t; }
                if (will) { a.snaps.Clear(); a.serverPosition = t; }       // so nothing older pulls it back
                a.victim = who >= 0 && who < StartOfRound.Instance.allPlayerScripts.Length ? StartOfRound.Instance.allPlayerScripts[who] : null;
                if (a.mood == Mood.Latch && !will) { a.snaps.Clear(); a.transform.rotation = Quaternion.Euler(0f, a.transform.eulerAngles.y, 0f); }
                a.mood = (Mood)m; a.moodAt = Time.time;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider mood message failed: " + e.Message); }
        }

        private Vector3 ArcAt(float t)
        {
            if (leapArc < 0f) return ChuteAt(t);     // a web parachute (JumpingSpiderChute.cs)
            return Vector3.Lerp(leapFrom, leapTo, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * leapArc);
        }

        // ---- being friendly (host) ----
        // A calm spider greets (stops and looks up at) a player who comes up to it, but only once in a while: after a greeting it will not
        // greet again for GreetCooldown seconds. Someone who comes up during that time just gets a look, and it goes on its way.
        internal static float GreetCooldown = 60f;       // 1 minute
        internal static float GreetSeconds = 9f, LookSeconds = 2.5f, SocialRange = 6f;
        private float greetReadyAt, lookUntil, greetGone, ignoreSince;
        private float plushReadyAt;                       // after greeting a plushie holder early it will not do so again for this long
        internal const float PlushCooldown = 45f;
        private PlayerControllerB looking, ignored;
        // Only the named pet waves; a wild one just looks up. The host decides; the mood message carries it (greetWave, last field).
        private bool greetWave = true;

        // From the calm part of the AI interval: whom to stand and look at now (null = carry on roaming).
        private PlayerControllerB SocialWatch()
        {
            if (ignored != null && (!Fair(ignored) || Vector3.Distance(ignored.transform.position, transform.position) > SocialRange + 3f || Time.time - ignoreSince > 40f)) ignored = null;
            if (mood == Mood.Greet) return victim;
            if (looking != null)
            {
                if (Time.time < lookUntil && Fair(looking) && Vector3.Distance(looking.transform.position, transform.position) < SocialRange + 2f) return looking;
                ignored = looking; ignoreSince = Time.time; looking = null; nextMove = 0f;     // had its look: off it goes
                return null;
            }
            PlayerControllerB p = Nearest(SocialRange);
            if (SpiderPet.Is(this)) { PlayerControllerB f = SpiderFavourite.Near(transform.position, SocialRange); if (f != null && f != ignored && Fair(f)) p = f; }   // the named one: its favourite first
            PlayerControllerB plush = Plushie.HolderNear(transform.position, SocialRange);       // someone holding a plush of it: it stops for them, whatever the cooldown
            bool plushGreet = plush != null && plush != ignored && Fair(plush) && !Avoiding(plush) && Time.time >= plushReadyAt;
            if (plushGreet) p = plush;
            if (p == null || p == ignored || Avoiding(p)) return null;
            if (plushGreet || Time.time >= greetReadyAt)
            {
                greetWave = SpiderPet.Is(this); thankUntil = 0f;
                if (plushGreet) plushReadyAt = Time.time + PlushCooldown;
                victim = p; greetGone = 0f; SetMood(Mood.Greet);
                Plugin.Dbg("Jumping Spider: greets " + p.playerUsername + (greetWave ? " (waves)." : " (looks, no wave)."));
            }
            else
            {
                looking = p; lookUntil = Time.time + LookSeconds;
                Plugin.Dbg("Jumping Spider: looks at " + p.playerUsername + " (greeted too recently, " + (greetReadyAt - Time.time).ToString("0") + " s to go).");
            }
            return p;
        }

        private float thankUntil;      // waving back for a pet (MedicThank): whoever it is may stand in the ship, where Fair says no

        private void GreetUpdate()
        {
            bool fine = Time.time < thankUntil ? victim != null && victim.isPlayerControlled && !victim.isPlayerDead : Fair(victim);
            bool there = fine && Vector3.Distance(victim.transform.position, transform.position) < SocialRange + 2f;
            greetGone = there ? 0f : greetGone + Time.deltaTime;
            watching = victim;
            if (LookForInvite()) { greetReadyAt = Time.time + GreetCooldown; return; }
            if (Time.time - moodAt < GreetSeconds && greetGone < 1.2f) return;
            greetReadyAt = Time.time + GreetCooldown;
            if (there && MaybeLatch(victim)) return;
            ignored = victim; ignoreSince = Time.time; watching = null; nextMove = 0f;
            SetMood(Mood.Calm);
            Plugin.Dbg("Jumping Spider: done greeting; not again for " + GreetCooldown.ToString("0") + " s.");
        }

        // ---- hopping about (host) ----
        // Now and then, while roaming, it picks a spot near one of the moon's outdoor AI nodes, turns to it, crouches and jumps there.
        internal static float HopEveryMin = 10f, HopEveryMax = 25f;   // seconds between hops
        internal static float HopNear = 3f, HopFar = 24f;             // how far one goes (at most; see HopNodes)
        internal static int HopNodes = 2;                             // it hops to one of this many nearest AI nodes (not the one it is by)
        internal static float HopAt = 5f;                             // within this of a node (flat) it counts as standing by it
        private const float AimLeast = 0.45f, AimMost = 1.6f;         // crouching: at least / at most this long
        private float nextHop, wetCheckAt; private bool hopping; private Vector3 hopTo;

        private void MaybeHop()
        {
            if (NerveHolds) return;                                       // (CompanyNav.cs)
            if (Time.time < fleeUntil || watching != null || looking != null || stunNormalizedTimer > 0f || CatLooking) return;      // (CatLooking: JumpingSpiderCats.cs)
            if (nextHop <= 0f) { nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax); return; }
            // flood water over its feet: it does not wait for the next hop
            if (Time.time < nextHop && Time.time >= wetCheckAt) { wetCheckAt = Time.time + 2f; if (StowWeather.Wet(transform.position)) { nextHop = Time.time; Plugin.Dbg("Jumping Spider: the flood water is at its feet, it hops to higher ground."); } }
            if (Time.time < nextHop || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (SeekByJumps()) return;                                   // flood or eclipse: a chain of leaps toward the ship (JumpingSpiderWeather.cs)
            Vector3 to;
            bool again = hopOnward != Vector3.zero;                      // a follow-up hop (JumpingSpiderChains.cs): on the way it was going, or not at all
            bool spot = HopSpot(out to); hopOnward = Vector3.zero;
            if (!spot) { nextHop = Time.time + (again ? UnityEngine.Random.Range(HopEveryMin, HopEveryMax) : 3f); return; }
            nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            if (PickIdleMove()) return;                                  // cruiser roof, ship roof, roaming chain, wall/ceiling, tree: scored picks (JumpingSpiderUtility.cs)
            hopTo = to; hopping = true; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
            PlainHopStarts(to);
            SetMood(Mood.Aim);
        }

        // a random spot to jump to: by an AI node in range, walkable from here (so it cannot strand itself), nobody standing there,
        // and nothing in the way of the arc
        private bool HopSpot(out Vector3 spot)
        {
            spot = Vector3.zero;
            if (allAINodes == null) return false;
            Vector3 from = transform.position;
            var found = new System.Collections.Generic.List<Vector3>();
            bool seek = StowWeather.Seeks(this);               // flood or eclipse: it makes for the ship
            Vector3 door = seek ? Stowaway.DoorOutside() : Vector3.zero; if (door == Vector3.zero) seek = false;
            // seeking: every node in reach counts (it picks the one nearest the doors); a follow-up hop: every node, too (the one most onward)
            int take = seek || hopOnward != Vector3.zero ? int.MaxValue : HopNodes;
            // the nodes in reach (and the spots on the way to the doors, JumpingSpiderEntrances.cs), nearest first; only the first
            // HopNodes of them that have a free spot count (up to two nodes away)
            var near = new System.Collections.Generic.List<Vector3>();
            foreach (Vector3 n in EntranceSpots.RoamPoints(allAINodes))
            {
                Vector3 to = n - from;
                if (to.magnitude > HopFar + 2f) continue;
                near.Add(n);
            }
            near.Sort((a, b) => (a - from).sqrMagnitude.CompareTo((b - from).sqrMagnitude));
            // the node it is standing by does not count (outdoor nodes are about 9-25 m apart)
            if (near.Count > 0 && Flat(near[0], from) < HopAt) near.RemoveAt(0);
            // places it has not been to yet come first, nearest first (JumpingSpiderVisits.cs)
            if (!seek) { var fresh = near.FindAll(p1 => !Visited(p1)); if (fresh.Count > 0) { fresh.AddRange(near.FindAll(p1 => Visited(p1))); near = fresh; } }
            foreach (Vector3 n in near)
            {
                if (found.Count >= take) break;
                // not onto the node itself every time: somewhere around it
                Vector2 r = UnityEngine.Random.insideUnitCircle * 2f;
                NavMeshHit h;
                if (!NavMesh.SamplePosition(n + new Vector3(r.x, 0f, r.y), out h, 2.5f, NavMesh.AllAreas)) continue;
                if (StowWeather.Wet(h.position)) continue;      // under the flood water (it may leap over water, never into it)
                if (MeteorWatch.Unsafe(h.position)) continue;   // where a meteor is about to come down (JumpingSpiderMeteors.cs)
                if (CompanyNav.Barred(h.position)) continue;
                Vector3 d = h.position - from; float flat = new Vector2(d.x, d.z).magnitude;
                if (flat < HopNear || d.magnitude > HopFar || d.y > 4f || d.y < -6f) continue;
                PlayerControllerB p = Nearest(40f);
                if (p != null && Vector3.Distance(p.transform.position, h.position) < 2.5f) continue;
                found.Add(h.position);
            }
            // seeking the ship: also spots straight toward the doors, not only by AI nodes (some moons have few nodes outside, and the
            // last stretch to the ship has none)
            if (seek)
            {
                Vector3 way = door - from; way.y = 0f; float left = way.magnitude;
                if (left > 1f)
                    foreach (float step in new[] { HopFar, HopFar * 0.75f, HopFar * 0.5f, HopFar * 0.3f })
                    {
                        float go = Mathf.Min(step, left - 3f); if (go < HopNear) continue;
                        NavMeshHit h;
                        if (!NavMesh.SamplePosition(from + way / left * go, out h, 2.5f, NavMesh.AllAreas)) { StowWeather.Note("direct " + go.ToString("F0") + ": no navmesh"); continue; }
                        if (StowWeather.Wet(h.position)) { StowWeather.Note("direct " + go.ToString("F0") + ": wet at " + h.position.ToString("F1")); continue; }
                        Vector3 d = h.position - from;
                        if (d.magnitude > HopFar || d.y > 4f || d.y < -6f) { StowWeather.Note("direct " + go.ToString("F0") + ": too far/high " + d.ToString("F1")); continue; }
                        found.Add(h.position);
                    }
            }
            if (!seek) OnwardOnly(found, from);
            NavMeshPath path = new NavMeshPath();
            // seeking the ship: the spot nearest the doors first (then the next), not at random
            // (only spots that bring it nearer; none: it hops wherever, as on any day)
            if (seek)
            {
                float now = StowWeather.Cost(from, door);
                var nearer = found.FindAll(p1 => StowWeather.Cost(p1, door) < now - 2f);
                if (nearer.Count > 0) { found = nearer; found.Sort((p1, p2) => StowWeather.Cost(p1, door).CompareTo(StowWeather.Cost(p2, door))); }
                else if (now < Stowaway.DoorRange) return false;   // by the doors already: it stays there
                else { StowWeather.Note("no spot nearer the doors among " + found.Count); seek = false; }
            }
            for (int tries = 0; tries < 8 && found.Count > 0; tries++)
            {
                int i = seek ? 0 : PickHop(found, from);
                Vector3 to = found[i]; found.RemoveAt(i);
                if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { if (seek) StowWeather.Note("to " + to.ToString("F1") + ": no full path"); continue; }
                if (!ArcClear(from, to, HopArc(from, to))) { if (seek) StowWeather.Note("to " + to.ToString("F1") + ": arc blocked"); continue; }
                spot = to;
                if (seek) Plugin.Dbg("Jumping Spider: " + StowWeather.Why + ", it hops toward the ship (" + Vector3.Distance(to, door).ToString("F0") + " m from the doors).");
                return true;
            }
            return false;
        }

        // how high a hop from the ground arcs: 0.8 m, plus 0.12 m per metre of leap, plus half of any climb
        private static float HopArc(Vector3 from, Vector3 to) { return 0.8f + 0.12f * Vector3.Distance(from, to) + Mathf.Max(0f, to.y - from.y) * 0.5f; }

        // a hop from the ground: the same arc test, lifted 0.6 m off the ground at both ends
        private static bool ArcClear(Vector3 from, Vector3 to, float arc) { return !CompanyNav.Barred(to) && !HungToDry.HungToDryAPI.Jumper.NoLanding(to) && ArcFree(from + Vector3.up * 0.6f, to + Vector3.up * 0.6f, arc); }

        // crouched: turn to the spot, then go
        private void AimUpdate()
        {
            if (stunNormalizedTimer > 0f) { hopping = false; SetMood(Mood.Calm); return; }
            Vector3 to = hopTo - transform.position; to.y = 0f;
            float held = Time.time - moodAt;
            bool urgent = rescueFor != null;                                          // chasing someone carried off: no crouching about
            if (held < (urgent ? RescueCrouch : AimLeast) || (held < (urgent ? RescueCrouch * 2f : AimMost) && Vector3.Angle(transform.forward, to) > 8f)) return;
            leapFrom = transform.position; leapTo = hopTo;
            float len = Vector3.Distance(leapFrom, leapTo);
            leapDur = Mathf.Clamp(len / LeapSpeed, 0.45f, 1.5f); leapArc = HopArc(leapFrom, leapTo);
            agent.enabled = false;
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: hops " + len.ToString("0.0") + " m to " + leapTo.ToString("F1") + ".");
        }

        // A leap can end where there is no ground to walk on (no navigation mesh near the target). Left like that it would hang there for
        // good, so after a moment off the mesh it hops down to the nearest ground outside.
        private float strandedSince;
        private bool Rescued()
        {
            if (HoistOff || Acting || agent == null || (agent.enabled && agent.isOnNavMesh)) { strandedSince = 0f; return false; }   // (HoistOff: the hoist has him off the mesh on purpose)
            if (strandedSince <= 0f) { strandedSince = Time.time; return false; }
            if (Time.time - strandedSince < 2f) return false;
            strandedSince = Time.time;                                   // (try again in a moment if nothing is found)
            NavMeshHit h;
            if (!NavMesh.SamplePosition(transform.position, out h, 40f, NavMesh.AllAreas) || h.position.y < -100f) return false;
            leapFrom = transform.position; leapTo = h.position;
            float len = Vector3.Distance(leapFrom, leapTo);
            leapDur = Mathf.Clamp(len / LeapSpeed, 0.45f, 1.1f); leapArc = 0.6f;
            hopping = true; helping = false; pouncing = false; prey = null; watching = null;
            agent.enabled = false;
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: was off the ground, hops down to " + leapTo.ToString("F1") + ".");
            return true;
        }

        // Host, every frame.
        private void AttackUpdate()
        {
            if (!IsOwner) { HoistNotHost(); return; }
            SafetyWatch();   // (JumpingSpiderSafetyLine.cs)
            HoistWatch();    // (JumpingSpiderPitHoist.cs)
            LassoWatch();   // (before anything that takes the frame: a silk line he was taken away from ends here)
            if (isEnemyDead || stowed) { if (Jumping) EndJumps(false, isEnemyDead ? "died" : "stowed away"); return; }   // (JumpQueueUpdate below no longer runs: close the queue here, so whoever queued it hears back)
            if (mood != Mood.Calm && Time.time >= nextMoodSend) SendMood();   // the once-a-second resend
            LeftInFacility();                                               // before anything can take the frame (JumpingSpiderFollowIn.cs)
            StudyTick();                                                    // studying the crew carry scrap: head tilted (JumpingSpiderFetch.cs)
            SpiderThreat.Tick();                                            // how fast each player is going, for the threat display (JumpingSpiderThreat.cs)
            AvoidTick();                                                    // a player who ignored its warning: it keeps away from them (JumpingSpiderThreat.cs)
            if (Rescued()) return;
            if (HoistUpdate()) return;                                      // hauling a body out of a pit: nothing else moves him (JumpingSpiderPitHoist.cs)
            if (SafetyUpdate()) return;                                     // holding someone over a pit (JumpingSpiderSafetyLine.cs)
            if (WardTick()) return;                                         // leapt off to ward a web spider off its rider (JumpingSpiderWard.cs)
            if (guardFor != null && StartOfRound.Instance.shipIsLeaving)
            {
                if (!GuardCatchesShip && SpiderPet.Is(this)) SpiderLeftBehind.Leave();
                EndGuard("the ship is leaving", GuardCatchesShip);   // (catching: the named one has already gone, in LeftInFacility)
            }
            TripGuard();                                                    // a den trip he cannot go on with (JumpingSpiderDenTrip.cs)
            if (HornUpdate()) return;                                       // the ship's horn calls him home (JumpingSpiderHorn.cs)
            if (DoorUpdate()) return;                                       // after whoever he is with, through a door (JumpingSpiderDoorFollow.cs)
            if (RoofUpdate()) return;                                       // sitting on the ship's roof (JumpingSpiderRoof.cs)
            if (AmbushUpdate()) return;                                      // the named one's door ambush (JumpingSpiderAmbush.cs)
            if (Recalled && MooseUpdate()) return;
            if (Recalled && MineUpdate()) return;                           // running home: it still leaps clear of a mine or a meteor (JumpingSpiderMines.cs)
            if (RecallUpdate()) return;                                     // the crew's named spider, running back to the ship (JumpingSpiderPet.cs)
            FetchGuard();                                                   // busy with something else: it drops what it was fetching (JumpingSpiderFetch.cs)
            GetHungrier();
            if (QuakeUpdate()) return;                                      // an earth leviathan close: it leaps clear (JumpingSpiderHide.cs)
            if (MooseUpdate()) return;                                      // a moose ramming or charging its way (MooseCompat.cs)
            if (MineUpdate()) return;                                       // a mine beeping close: it leaps clear (JumpingSpiderMines.cs)
            MimicWatch();                                                   // a mimic door close: it hisses at it (JumpingSpiderMimics.cs)
            DamselAirTick();                                                // a webbed damselfly pulled down, the fuse (JumpingSpiderDamsel.cs)
            if (WebUpdate()) return;                                        // a hoarding bug or snare flea going for the crew: a web shot (JumpingSpiderDamsel.cs)
            if (GuardUpdate()) return;                                      // guarding its rider's body in the facility (JumpingSpiderGuard.cs)
            if (HideUpdate()) return;                                       // a forest keeper, puma, dog... about: it hides
            if (BugUpdate()) return;                                        // a hoarding bug close: it hops out of its way (JumpingSpiderHide.cs)
            if (CurlUpdate()) return;                                       // Bob curled up with the cold (JumpingSpiderSnowRain.cs)
            if (FightUpdate()) return;                                      // squaring up to a tarantula (JumperTarantulaFight.cs)
            if (LassoUpdate()) return;                                      // someone drowning near the named spider: a silk line pulls them out (JumpingSpiderLasso.cs)
            if (RescueUpdate()) return;                                     // someone carried off by tulip snakes (JumpingSpiderRescue.cs)
            if (DigUpdate()) return;                                        // someone dragged under: the named one digs them out (JumpingSpiderDig.cs)
            if (MedicUpdate()) return;                                      // someone hurt and alone: web first aid and the carry out (JumpingSpiderMedic.cs)
            if (NetUpdate()) return;                                        // a net thrown over a monster going for the crew (JumpingSpiderNet.cs)
            if (HoistLook()) return;                                        // a crewmate's body down a pit (JumpingSpiderPitHoist.cs)
            if (PlotUpdate()) return;                                       // looking over a rescue route (JumpingSpiderRescue.cs)
            if (JumpQueueUpdate()) return;                                  // a queue of jumps under way (JumpingSpiderJumps.cs)
            if (WarnUpdate()) return;                                       // a feiopar stalking their favourite: stare and hiss (JumpingSpiderWarn.cs)
            if (DangerUpdate()) return;                                     // someone close to where one of the crew died: rears up (JumpingSpiderDanger.cs)
            if (ShelterUpdate()) return;                                    // a storm: it shelters under the ship or something else (JumpingSpiderWeather.cs)
            if (FetchUpdate()) return;                                      // the named spider fetching scrap for the crew (JumpingSpiderFetch.cs)
            if (TripUpdate()) return;                                       // the named spider carrying something home for his den (JumpingSpiderDenTrip.cs)
            if (TouchUpdate()) return;                                      // the named spider touching a pointing player's fingertip (JumpingSpiderTouch.cs)
            if (SnowRainUpdate()) return;                                   // Bob in snow and rain (JumpingSpiderSnowRain.cs)
            switch (mood)
            {
                case Mood.Calm:
                    if (!LookForSnakes() && !LookForThreat() && !LookForAmbush() && !LookForThrower() && !LookForInvite() && !LookForDance() && !LookForDamselflies() && !LookForPrey() && !LookForLocusts() && !Stowaway.TryDoor(this) && !LookSkitterUpdate()) MaybeHop();
                    break;
                case Mood.Stalk:
                    StalkUpdate();
                    break;
                case Mood.Coil:
                    CoilUpdate();
                    break;
                case Mood.Eat:
                    EatUpdate();
                    break;
                case Mood.Ready:
                    ReadyUpdate();
                    break;
                case Mood.Latch:
                    LatchUpdate();
                    break;
                case Mood.Perch:
                    PerchUpdate();
                    break;
                case Mood.Aim:
                    AimUpdate();
                    break;
                case Mood.Greet:
                    if (!LookForSnakes() && !LookForThreat() && !LookForDance()) GreetUpdate();
                    break;
                case Mood.Threat:
                    ThreatUpdate();                                                                  // the threat display (JumpingSpiderThreat.cs)
                    break;
                case Mood.Dance:
                case Mood.Jam:
                case Mood.Court:
                    if (!LookForSnakes()) DanceUpdate();
                    break;
                case Mood.Annoyed:
                case Mood.Help:
                    AnnoyedUpdate();
                    break;
                case Mood.Tell:
                    TellUpdate();
                    break;
                case Mood.Air:
                case Mood.Drop:
                case Mood.Hop:
                case Mood.Pounce:
                case Mood.Mount:
                case Mood.Climb:
                    FlightUpdate();
                    break;
                case Mood.Landed:
                    LandedUpdate();
                    break;
            }
        }

        // annoyed or out to help: waits to be near enough and facing them, then rears up
        private void AnnoyedUpdate()
        {
            PlayerControllerB p = victim;
            float limit = mood == Mood.Help ? SnakeRange + 5f : NoticeRange;
            if (!Fair(p) || Vector3.Distance(p.transform.position, transform.position) > limit || Time.time - moodAt > 25f
                || (mood == Mood.Help && !HasSnake(p))) { helping = false; watching = null; nextTry = Time.time + 1f; SetMood(Mood.Calm); return; }
            watching = p;
            if (Time.time < nextTry || stunNormalizedTimer > 0f) return;
            float d = Vector3.Distance(p.transform.position, transform.position);
            Vector3 face = p.transform.position - transform.position; face.y = 0f;
            if (d <= LeapReach && Vector3.Angle(transform.forward, face) < 25f && Clear(p))
            {
                if (MaybeSkitter(p)) return;                                                   // sizing them up: a side-step first
                helping = mood == Mood.Help; SetMood(Mood.Tell);
                if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
                Plugin.Dbg("Jumping Spider: rears up " + (helping ? "to get the snake off " : "to warn off ") + p.playerUsername + " (" + d.ToString("0.0") + " m).");
            }
        }

        // rearing up: then it leaps, unless they got away
        private void TellUpdate()
        {
            watching = victim;
            if (stunNormalizedTimer > 0f || !Fair(victim) || Vector3.Distance(victim.transform.position, transform.position) > LeapReach + 2.5f)
            { helping = false; nextTry = Time.time + 1.5f; SetMood(Mood.Calm); return; }
            if (Time.time - moodAt >= (helping ? HelpTell : TellTime)) Leap();
        }

        // in the air: along the arc, and what happens on arriving
        private void FlightUpdate()
        {
            float t = Mathf.Clamp01((Time.time - moodAt) / leapDur);
            if (mood == Mood.Mount)                                                            // they move: aim at where they are
            {
                bool outdoors = Outdoors(victim);
                if (outdoors) riderOutside = victim.transform.position;
                if (outdoors || SpiderPet.Is(this)) { Quaternion r; Seat(victim, out leapTo, out r); }
            }
            CarFollow();                                                                       // a leap on to a cruiser roof: aim at where the roof is now
            Vector3 pos = ArcAt(t);
            transform.position = pos;
            FlightTurn();                                                                      // the way it goes, or the facing of a sideways leap
            if (mood == Mood.Air && helping && !plucked && t > 0.8f && Fair(victim) && Vector3.Distance(pos, victim.transform.position + Vector3.up * 1.2f) < 3.2f)
            {
                plucked = true;
                int n = PluckSnakes(victim);
                Plugin.Dbg("Jumping Spider: takes " + n + " tulip snake(s) off " + victim.playerUsername + ".");
            }
            if (mood == Mood.Pounce) PounceUpdate(pos, t);
            if (mood == Mood.Hop && throughSwarm) SwarmFlight(pos, t);
            if (t < 1f) return;
            if (mood == Mood.Climb) Clung(); else if (mood == Mood.Mount) Mounted(); else if (mood == Mood.Air && helping) Fall(); else if (medicLeaping) MedicLeapLanded(); else Land();
        }

        // just landed: a moment, then on to whatever comes after that kind of leap
        private void LandedUpdate()
        {
            if (Time.time - moodAt < LandTime) return;
            if (pouncing) { AfterPounce(); return; }
            if (SkitterLanded()) return;                                                        // back from a side-step (JumpingSpiderSideways.cs)
            if (hopping) { hopping = false; nextMove = Time.time + 0.8f; HopLanded(); SetMood(Mood.Calm); return; }
            if (helping) { nextTry = Time.time + 1.5f; }
            else { fleeUntil = Time.time + 4f; fleeFrom = victim != null ? victim.transform.position : transform.position; nextTry = Time.time + 6f; }
            helping = false; watching = null; ignored = victim; ignoreSince = Time.time;
            SetMood(Mood.Calm);
        }

        private bool Clear(PlayerControllerB p)
        {
            Vector3 a = transform.position + Vector3.up * 0.9f, b = p.transform.position + Vector3.up * 1.2f;
            return !Physics.Linecast(a, b, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        private Vector3 Ground(Vector3 at, float within)
        {
            NavMeshHit h; return NavMesh.SamplePosition(at, out h, within, NavMesh.AllAreas) ? h.position : at;
        }

        private void Leap()
        {
            Vector3 from = transform.position, pp = victim.transform.position;
            Vector3 go = pp - from; go.y = 0f; float d = go.magnitude; go = d > 0.01f ? go / d : transform.forward;
            // to help: right up at them; to warn: a lunge that stops well short
            Vector3 to = helping ? pp + Vector3.up * 1.15f - go * 0.35f : Ground(from + go * Mathf.Max(0.8f, d - WarnShort), 3f);
            leapFrom = from; leapTo = to;
            float len = Vector3.Distance(from, to);
            leapDur = Mathf.Clamp(len / (helping ? 10f : 8f), 0.4f, 0.75f); leapArc = (helping ? 0.7f : 0.9f) + 0.09f * len;
            plucked = false; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.enabled = false;
            SetMood(Mood.Air);
            Plugin.Dbg("Jumping Spider: " + (helping ? "leaps at the snake on " : "lunges at ") + victim.playerUsername + " (" + len.ToString("0.0") + " m).");
        }

        // after taking the snakes: back off the player and down to the ground
        private void Fall()
        {
            Vector3 from = transform.position, pp = Outdoors(victim) ? victim.transform.position : leapTo - Vector3.up * 1.15f;
            Vector3 back = leapFrom - leapTo; back.y = 0f; back = back.sqrMagnitude > 0.01f ? back.normalized : -transform.forward;
            leapFrom = from; leapTo = Ground(pp + back * 1.7f, 6f);
            leapDur = 0.45f; leapArc = 0.55f;
            SetMood(Mood.Drop);
        }

        private void Land()
        {
            if (Stranded()) return;                                   // (JumpingSpiderRide.cs)
            transform.position = leapTo; serverPosition = leapTo;
            agent.enabled = true; if (!agent.Warp(leapTo)) transform.position = leapTo;
            snaps.Clear();
            SetMood(Mood.Landed); SendMove();
            string how = pouncing ? " from a pounce." : hopping ? " from a hop." : helping ? (plucked ? " after taking the snake off." : " without reaching the snake.") : " short, as a warning.";
            Plugin.Dbg("Jumping Spider: lands" + how);
        }

        // Host, from the AI interval. True = the attack has dealt with this interval.
        private bool AttackInterval()
        {
            if (isEnemyDead) return false;
            if (Acting || stowed || Plotting) return true;                  // rearing up, or in the air: nothing else
            if (HoistInterval()) return true;                               // (JumpingSpiderPitHoist.cs)
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (GuardInterval()) return true;
            if (DigInterval()) return true;                                 // (JumpingSpiderDig.cs)
            if (MedicInterval()) return true;                               // the named one tending someone hurt, or a wild one helping it drag (JumpingSpiderMedic.cs)
            if (SafetyInterval()) return true;
            if (LassoInterval()) return true;
            if (RescueInterval()) return true;
            if (FightInterval()) return true;                               // the pet running in to its favourite's rescue (JumperTarantulaFight.cs)
            if (CutOffInterval()) return true;                              // at the Company, on a patch with no way off: first, or the horn would hold him on it (CompanyNav.cs)
            if (HornBound && !Saving) return HornInterval();
            if (DoorBound && !Saving) return FollowInInterval();             // a door to get through comes before everything below
            if (NerveInterval()) return true;                               // the counter stirs: behind its favourite (JumpingSpiderNerves.cs)
            if (mood == Mood.Threat || mood == Mood.Ward || mood == Mood.Warn || DangerStands) return StandInterval();   // the threat display: it stands its ground (JumpingSpiderThreat.cs)
            if (AmbushInterval()) return true;
            if (RecallInterval()) return true;
            if (HideInterval()) return true;
            if (ColdInterval()) return true;                                // too cold: on his way to shelter, or curled up (JumpingSpiderSnowRain.cs)
            if (FetchInterval()) return true;
            if (WaitInterval()) return true;                                // the named one sitting by a crewmate who throws the toy (JumpingSpiderWaits.cs)
            if (ListenInterval()) return true;                              // something stirring that nobody can see (JumpingSpiderListen.cs)
            if (LightPlayInterval()) return true;                           // chasing a torch or laser spot (JumpingSpiderLightPlay.cs)
            if (FollowInInterval()) return true;                            // the named one following the crew into the facility (JumpingSpiderFollowIn.cs)
            if (TripInterval()) return true;                                // a den trip (after waiting and follow-in: those end it)
            if (NeedyInterval()) return true;                               // staying near whoever gets hurt most (JumpingSpiderNeedy.cs)
            if (TouchInterval()) return true;                               // (JumpingSpiderTouch.cs)
            if (InDance) return StandInterval();                            // dancing: it stays where it is
            if (CatInterval()) return true;                                 // a cat meowed close by: look, head tilt, move off (JumpingSpiderCats.cs)
            if (HuntInterval()) return true;
            if (DamselInterval()) return true;
            if (LocustInterval()) return true;
            if (Time.time < fleeUntil)
            {
                watching = null; agent.speed = avoiding ? AvoidSpeed : 4f;
                if (allAINodes != null && allAINodes.Length > 0 && (Vector3.Distance(destination, fleeFrom) < 10f || !moveTowardsDestination))
                    for (int i = 0; i < 25; i++)
                    {
                        GameObject n = allAINodes[UnityEngine.Random.Range(0, allAINodes.Length)];
                        if (n != null && Vector3.Distance(n.transform.position, fleeFrom) > 10f && Vector3.Distance(n.transform.position, transform.position) < 30f && SetDestinationToPosition(n.transform.position, true)) break;
                    }
                base.DoAIInterval();
                return true;
            }
            if ((mood != Mood.Annoyed && mood != Mood.Help) || victim == null) return false;
            watching = victim;
            float d = Vector3.Distance(victim.transform.position, transform.position);
            if (d > LeapReach - 1.5f) { agent.speed = mood == Mood.Help ? 3.6f : 2f; SetDestinationToPosition(victim.transform.position, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // an AI interval spent standing where it is
        private bool StandInterval()
        {
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; if (agent.hasPath) agent.ResetPath();
            base.DoAIInterval();
            return true;
        }

        // Every game, from LateUpdate: the arc on the other games, and what the body and legs should be doing.
        private void AttackDraw()
        {
            CarFollow();      // on (or leaping on to) a cruiser roof: the spot moves with it (JumpingSpiderCruiser.cs)
            if (!IsOwner && !isEnemyDead && InFlight)
            {
                float t = Mathf.Clamp01((Time.time - moodAt) / leapDur);
                if (mood == Mood.Mount && (Outdoors(victim) || SpiderPet.Is(this))) { Quaternion r; Seat(victim, out leapTo, out r); }
                transform.position = ArcAt(t);
                FlightTurn();
            }
            LatchDraw();
            PerchDraw();
            HideDraw();
            HissDraw(); BooDraw();                                                     // the hiss at the start of a threat display (JumpingSpiderHiss.cs)
            GuardDraw();                                                    // guarding a body: the hiss, and dragging it (JumpingSpiderGuard.cs)
            if (life != null)
            {
                life.Latched = mood == Mood.Latch; life.On = victim; life.OnBack = mood == Mood.Latch && MedicWebs.Crawling(victim);
                life.Joy = SpiderHeadPet.Wiggling(NetworkObjectId);
                life.Perched = mood == Mood.Perch || mood == Mood.Lurk || OnBark; life.TrunkRadius = clingR;
                life.Calm = mood == Mood.Calm || InDance || mood == Mood.Jig || mood == Mood.Droop || mood == Mood.Greet || mood == Mood.Help || mood == Mood.Stalk || mood == Mood.Eat;
                life.Greet = mood == Mood.Greet;
                life.NoWave = mood == Mood.Greet && !greetWave;
                life.Dance = KindOfDance;
                life.DanceFor = InDance || mood == Mood.Jig ? Time.time - moodAt : 0f;
                life.Sad = mood == Mood.Droop;
                life.Telling = mood == Mood.Tell;
                life.Threat = mood == Mood.Threat || mood == Mood.Boo || mood == Mood.Ward || (mood == Mood.Latch && stareAt != null && !(stareAt is PumaAI))
                    || DangerShown || (WarnedOf != null && !SpiderWarn.InShip(transform.position));                                // (in the ship he points instead)
                life.Aiming = mood == Mood.Aim || mood == Mood.Coil || mood == Mood.Ready;
                life.AirDir = AirDir();
                life.Air = InFlight; life.AirT = InFlight ? Mathf.Clamp01((Time.time - moodAt) / leapDur) : 0f;
                life.LandedFor = mood == Mood.Landed ? Time.time - moodAt : -1f;
                life.Tend = TendPart();
                life.Curl = !isEnemyDead && (stunNormalizedTimer > 0f || Time.time - hitAt < FlinchFor);
            }
            TouchDraw();                                                    // a front leg reaching for a fingertip (JumpingSpiderTouch.cs)
        }

        internal static float FlinchFor = 0.2f;
        private float hitAt = -10f;                                    // every game: when it was last hit
        private Transform tendBone; private PlayerControllerB tendWho; private int tendOn = -1;

        // every game: the part of the patient he is examining or wrapping, or null
        private Transform TendPart()
        {
            PlayerControllerB p = medicFor;
            if (p == null || p.isPlayerDead || isEnemyDead || mood != Mood.Guard
                || (medicStage != MedicObserve && medicStage != MedicTreat && medicStage != MedicWeave)
                || (p.transform.position - transform.position).sqrMagnitude > (MedicFar + 0.5f) * (MedicFar + 0.5f)) return null;   // (as far as he treats from)
            if (tendWho != p || tendOn != medicPart) { tendWho = p; tendOn = medicPart; tendBone = MedicVisuals.PartBone(p, medicPart); }
            return tendBone;
        }

        // hit: it turns to warn whoever is nearest off
        private void Provoke()
        {
            if (!IsOwner || isEnemyDead || Acting || mood == Mood.Annoyed) return;
            PlayerControllerB p = Nearest(NoticeRange);
            if (p == null) return;
            if (mood == Mood.Greet) greetReadyAt = Time.time + GreetCooldown;
            victim = p; helping = false; looking = null; fleeUntil = 0f; nextTry = 0f; skitters = 0;
            SetMood(Mood.Annoyed);
            Plugin.Dbg("Jumping Spider: was hit, turns on " + p.playerUsername + ".");
        }

        // stay = it goes limp where it is (the ragdoll falls from there), instead of being put on the ground at once
        private void StopAttack(bool stay = false)
        {
            if (!stay && InFlight)
            {
                NavMeshHit h; Vector3 down = NavMesh.SamplePosition(new Vector3(transform.position.x, leapTo.y, transform.position.z), out h, 4f, NavMesh.AllAreas) ? h.position : leapTo;
                transform.position = down;
            }
            if (!stay && (mood == Mood.Latch || Posed || mood == Mood.Climb)) { transform.position = Ground(transform.position, 8f); transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); }
            highWatch = false; rescueFor = null; rescueState = 0; plot = null;
            EndGuard("killed", false); LetBodyGo(); rodeInside = null;
            mood = Mood.Calm; moodAt = Time.time; helping = false; hopping = false; pouncing = false; prey = null; dancer = null; jamBox = null;
        }

    }
}
