// The stowaway: now and then a jumping spider ends up aboard the ship (riding in on somebody's head, or hopping in through the open
// doors). It only does so while nobody is looking at it, dissolves away (the Barber's dissolve) and stays in stealth until the ship is
// back in orbit; then it dissolves back in, in a corner under the lever desk, and goes wherever the crew goes. On a later landing, once the doors are open, it hops out
// and is an ordinary jumping spider again. The game removes every creature at take-off, so aboard it is not an enemy at all but a figure
// every game draws for itself (it cannot be hurt); the host decides everything and repeats where things stand once a second, so a player
// who joins late sees it too. All positions are the ship's own, so the figure rides along with it.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class Stowaway
    {
        // tuning, live with the kit: chances and times on the host; the corner ('SpotX', 'SpotZ') on every game
        internal static float RideStayChance = 0.35f;        // walked into the ship with it on your head: the chance it stays
        internal static float DoorChance = 0.15f;            // roaming near the open doors: the chance it hops in (rolled once a minute at most)
        internal static float DoorRange = 12f;               // how near the door that is
        internal static float LeaveAfter = 8f;               // seconds the doors have been open before it hops out on a new landing
        internal static float SpotX = 8.8f, SpotY = -0.05f, SpotZ = -7.1f;   // its spot, in the ship's own terms: under the lever desk
        internal static float Size = 0.75f, Duck = 0.1f;     // under the desk: how big, and how much lower it holds its body (model units)
        internal static float Turn = 25f;                    // how far it turns toward somebody without swinging into the desk legs
        internal static float CloakOut = 0.8f, CloakIn = 1.5f; // seconds it takes to dissolve away when it boards, and to come back in orbit
        private const float HopTime = 0.7f, Reboard = 120f;

        internal const string Name = "HungToDry.JumpingSpiderStowaway";
        private enum State : byte { None, Entering, Aboard, Leaving }

        // what the host says (and every game keeps)
        private static State state = State.None;
        private static byte serial;                          // counts hops, so a game knows a new one from a repeat
        private static Vector3 a, b, c;                      // the points of the hop in or out (ship's own)
        private static int points;
        private static bool greet;
        private static bool hidden;                          // in stealth: aboard, but not drawn until the ship is back in orbit
        private static byte dance;                           // which dance it is doing (SpiderDancing)
        private static float danceFrom;                      // when that started (this game's clock)
        private static byte rider = NoRider;                 // the player it rode in on (its place in allPlayerScripts), for the dissolve on their head
        private const byte NoRider = 255;
        private static float revealFrom;                     // when it came out of stealth (this game's clock), for the dissolve back in
        internal static float DanceReach = 5f, DanceRoom = 0.6f;   // how near a dancer must be; how big its moves are under the desk

        // host only
        private static StartOfRound owner;
        private static bool flown;                           // the ship has taken off with it aboard
        private static float since, nextSend, openSince, greetUntil, greetReady, boardReadyAt;
        private static float danceReadyAt, jamReadyAt, seenDancing, danceMissing;
        private static PlayerControllerB dancer; private static BoomboxItem jamBox;
        private static Vector3 outsideAt;                    // where it will be a spider again (world)

        // drawing, every game
        private static GameObject prop;
        private static SpiderLegs legs;
        private static SpiderLife life;
        private static SkinnedMeshRenderer skin;
        private static byte drawn;
        private static float hopFrom, yaw;
        private static bool modelFailed;

        internal static bool Taken { get { return state != State.None; } }

        private static bool IsHost { get { var nm = Unity.Netcode.NetworkManager.Singleton; return nm != null && nm.IsServer; } }

        private static bool Open(StartOfRound s) { return s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && !s.hangarDoorsClosed; }

        private static Transform Ship { get { return StartOfRound.Instance != null ? StartOfRound.Instance.elevatorTransform : null; } }

        private static Vector3 DoorOutside()
        {
            HangarShipDoor d = UnityEngine.Object.FindObjectOfType<HangarShipDoor>();
            return d != null && d.outsideDoorPoint != null ? d.outsideDoorPoint.position : Vector3.zero;
        }

        // Its spot (ship's own coordinates): the floor under the lever desk. Set outright, not searched for: the desk has a solid
        // box under it for collisions, so a ray from above lands on that instead of on the floor.
        internal static Vector3 Corner() { return new Vector3(SpotX, SpotY, SpotZ); }

        // ---- getting aboard (host) ----
        private static bool CanBoard()
        {
            StartOfRound s = StartOfRound.Instance;
            return IsHost && Plugin.JumpingSpiderStowaway.Value && state == State.None && Time.time >= boardReadyAt && s != null && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && Ship != null;
        }

        // someone walked into the ship with this spider on their head
        private static float settleFrom = -1f;
        private static int settleSpider;
        // true: it stays on (it went aboard, or it is still waiting to decide)
        internal static bool TryRideIn(JumpingSpiderAI spider, PlayerControllerB p)
        {
            if (!CanBoard() || !spider.CanStow) return false;
            // On the host another player's "in the ship" flag comes at once, but their body glides to where they are over the next
            // few frames (after a teleport it is still outside): keep riding until it is there, at most a second, then decide.
            if (p != GameNetworkManager.Instance.localPlayerController && (p.transform.localPosition - p.serverPlayerPosition).sqrMagnitude > 0.25f)
            {
                int id = spider.GetInstanceID();
                if (settleSpider != id || settleFrom < 0f) { settleSpider = id; settleFrom = Time.time; }
                if (Time.time - settleFrom < 1f) return true;
            }
            settleFrom = -1f;
            if (UnityEngine.Random.value >= RideStayChance) return false;
            // where it sits: on the head (its own position is only put there later in the frame, from LateUpdate, so after a
            // teleport it would still be outside)
            Vector3 seat; Quaternion r; JumpingSpiderAI.Seat(p, out seat, out r);
            if (Watched(seat, p)) return false;     // somebody else would see it go
            Board(spider, new[] { p.transform.position + Vector3.up * 1.7f, Ship.TransformPoint(Corner()) }, "rode in on " + p.playerUsername, p);
            return true;
        }

        // a roaming spider by the open doors
        private static readonly Dictionary<int, float> Rolled = new Dictionary<int, float>();
        internal static bool TryDoor(JumpingSpiderAI spider)
        {
            if (!CanBoard() || !Open(StartOfRound.Instance) || !spider.CanStow) return false;
            Vector3 door = DoorOutside(); if (door == Vector3.zero) return false;
            Vector3 from = spider.transform.position, to = door - from;
            if (Mathf.Abs(to.y) > 6f || new Vector2(to.x, to.z).magnitude > DoorRange) return false;
            float last;
            if (Rolled.TryGetValue(spider.GetInstanceID(), out last) && Time.time - last < 60f) return false;
            if (Physics.Linecast(from + Vector3.up * 0.8f, door + Vector3.up * 0.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            if (Watched(from + Vector3.up * 0.4f, null)) return false;  // somebody would see it go: it waits (no roll used up)
            Rolled[spider.GetInstanceID()] = Time.time;
            if (UnityEngine.Random.value >= DoorChance) return false;
            HopIn(spider, door);
            return true;
        }

        internal static void HopIn(JumpingSpiderAI spider, Vector3 door)
        {
            Board(spider, new[] { spider.transform.position, Inside(door), Ship.TransformPoint(Corner()) }, "hopped in through the doors", null);
        }

        // Can any living player (other than the one it rides on) see this spot: within about 67 degrees of where they look, with
        // nothing solid in between? (The same test the stalking bunker spider uses.)
        private static bool Watched(Vector3 spot, PlayerControllerB except)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || p == except || !p.isPlayerControlled || p.isPlayerDead) continue;
                float angle;
                if (Ceiling.SeenBy(p, spot, out angle)) return true;
            }
            return false;
        }

        // just inside the doors
        private static Vector3 Inside(Vector3 door)
        {
            Vector3 mid = StartOfRound.Instance.middleOfShipNode.position;
            Vector3 p = Vector3.Lerp(door, mid, 0.55f);
            RaycastHit h;
            return Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 5f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) ? h.point : p;
        }

        private static void Board(JumpingSpiderAI spider, Vector3[] path, string how, PlayerControllerB on)
        {
            int i = on != null ? Array.IndexOf(StartOfRound.Instance.allPlayerScripts, on) : -1;
            rider = i >= 0 && i < NoRider ? (byte)i : NoRider;
            owner = StartOfRound.Instance; flown = false; openSince = 0f; greet = false; greetReady = Time.time + 3f;
            dance = SpiderDancing.None; dancer = null; jamBox = null; seenDancing = 0f; danceReadyAt = jamReadyAt = spider.SoreUntil;
            hidden = true;
            SetPath(State.Entering, path);
            spider.Stow();                                    // the creature itself goes (from the runner's tick, not mid-update)
            gone = spider;
            Plugin.Dbg("Jumping Spider: " + how + " and is stowing away.");
        }

        private static JumpingSpiderAI gone;

        private static void SetPath(State s, Vector3[] world)
        {
            Transform ship = Ship;
            points = world.Length;
            a = ship.InverseTransformPoint(world[0]);
            b = ship.InverseTransformPoint(world[world.Length > 1 ? 1 : 0]);
            c = ship.InverseTransformPoint(world[world.Length > 2 ? 2 : world.Length - 1]);
            state = s; since = Time.time; serial++; nextSend = 0f;
        }

        internal static void Clear(string why)
        {
            if (state == State.None) return;
            state = State.None; serial++; nextSend = 0f; greet = false; hidden = false; dance = SpiderDancing.None; rider = NoRider;
            Plugin.Dbg("Jumping Spider: the stowaway is gone (" + why + ").");
            if (IsHost) Send();
            Remove();
        }

        // ---- every frame (the runner) ----
        internal static void Tick()
        {
            if (gone != null)
            {
                JumpingSpiderAI g = gone; gone = null;
                if (IsHost && g.NetworkObject != null && g.NetworkObject.IsSpawned) RoundManager.Instance.DespawnEnemyOnServer(g.NetworkObject);
            }
            if (state == State.None) return;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || Unity.Netcode.NetworkManager.Singleton == null || s != owner) { state = State.None; Remove(); return; }   // another game session
            if (!IsHost) return;
            if (!Plugin.JumpingSpiderStowaway.Value) { Clear("switched off"); return; }

            if (s.shipIsLeaving || s.inShipPhase)
            {
                if (!flown) Plugin.Dbg("Jumping Spider: the stowaway leaves with the ship.");
                flown = true; openSince = 0f;
                if (state == State.Leaving) SetPath(State.Aboard, new[] { Ship.TransformPoint(Corner()) });     // caught half way out: back to its corner
                else if (state == State.Entering) { state = State.Aboard; serial++; nextSend = 0f; }
            }
            if (state == State.Entering && Time.time - since >= HopTime * (points - 1) + 0.2f) { state = State.Aboard; since = Time.time; nextSend = 0f; }

            // back in orbit (the take-off and the day's results are over): it comes out of stealth, and greets whoever is near
            if (hidden && s.inShipPhase) { hidden = false; revealFrom = Time.time; greetReady = Time.time + CloakIn + 1.5f; nextSend = 0f; Plugin.Dbg("Jumping Spider: back in orbit, the stowaway shows itself."); }

            if (state == State.Aboard)
            {
                TickDance();
                if (dance != SpiderDancing.None) greetUntil = 0f;
                bool want = Time.time < greetUntil;
                if (!want && !hidden && dance == SpiderDancing.None && Time.time >= greetReady && prop != null && Near(3.5f) != null) { greetUntil = Time.time + 7f; greetReady = Time.time + 45f; want = true; }
                if (want != greet) { greet = want; nextSend = 0f; }

                // a new moon (not the Company, where nothing lives), doors open a while: time to get out
                if (flown && Open(s) && s.currentLevel != null && s.currentLevel.spawnEnemiesAndScrap)
                {
                    if (openSince <= 0f) openSince = Time.time;
                    else if (Time.time - openSince >= LeaveAfter) Leave();
                }
                else openSince = 0f;
            }
            if (state != State.Aboard && dance != SpiderDancing.None) { dance = SpiderDancing.None; nextSend = 0f; }
            if (state == State.Leaving && Time.time - since >= HopTime * (points - 1) + 0.1f) Arrive();

            if (state != State.None && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }
        }

        // host: the same two dances aboard: with somebody dancing in the ship near it, and to a boombox playing in the ship
        private static void TickDance()
        {
            if (prop == null || hidden) return;
            Vector3 at = prop.transform.position;
            if (dance == SpiderDancing.None)
            {
                PlayerControllerB p = Time.time >= danceReadyAt ? DancerNear(at) : null;
                if (p == null) seenDancing = 0f;
                else
                {
                    if (seenDancing <= 0f) seenDancing = Time.time;
                    else if (Time.time - seenDancing >= 0.6f)
                    {
                        dancer = p; danceReadyAt = Time.time + JumpingSpiderAI.DanceCooldown; StartDance(SpiderDancing.Partner);
                        Plugin.Dbg("Jumping Spider: the stowaway dances with " + p.playerUsername + ".");
                    }
                    return;
                }
                if (Time.time < jamReadyAt) return;
                BoomboxItem b = SpiderDancing.Music(at, JumpingSpiderAI.JamRange);
                if (b == null || !InShip(b.transform.position)) return;
                jamBox = b; jamReadyAt = Time.time + JumpingSpiderAI.DanceCooldown; StartDance(SpiderDancing.Jam);
                Plugin.Dbg("Jumping Spider: the stowaway dances to the boombox.");
                return;
            }
            bool on = dance == SpiderDancing.Partner ? SpiderDancing.Dancing(dancer) && Vector3.Distance(dancer.transform.position, at) < DanceReach + 2f
                                                     : jamBox != null && jamBox.isPlayingMusic && InShip(jamBox.transform.position);
            danceMissing = on ? 0f : danceMissing + Time.deltaTime;
            if (danceMissing < 1.2f && Time.time - danceFrom < (dance == SpiderDancing.Partner ? JumpingSpiderAI.DanceSeconds : JumpingSpiderAI.JamSeconds)) return;
            dance = SpiderDancing.None; dancer = null; jamBox = null; nextSend = 0f; greetReady = Mathf.Max(greetReady, Time.time + 10f);
            Plugin.Dbg("Jumping Spider: the stowaway is done dancing.");
        }

        private static void StartDance(byte kind) { dance = kind; danceFrom = Time.time; seenDancing = 0f; danceMissing = 0f; greet = false; nextSend = 0f; }

        private static bool InShip(Vector3 at) { return StartOfRound.Instance.shipInnerRoomBounds.bounds.Contains(at); }

        private static PlayerControllerB DancerNear(Vector3 at)
        {
            PlayerControllerB best = null; float bd = DanceReach;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!SpiderDancing.Dancing(p) || !p.isInHangarShipRoom) continue;
                float d = Vector3.Distance(p.transform.position, at);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        private static PlayerControllerB Near(float range)
        {
            PlayerControllerB best = null; float bd = range;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || prop == null) continue;
                float d = Vector3.Distance(p.transform.position, prop.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        internal static void Leave()
        {
            Vector3 door = DoorOutside(); if (door == Vector3.zero || prop == null) return;
            Vector3 away = door - StartOfRound.Instance.middleOfShipNode.position; away.y = 0f; away.Normalize();
            NavMeshHit h = default(NavMeshHit); bool found = false;
            for (float d = 3.5f; d <= 14f && !found; d += 1.5f) found = NavMesh.SamplePosition(door + away * d + Vector3.down * 1.5f, out h, 3f, NavMesh.AllAreas);
            if (!found && !NavMesh.SamplePosition(door, out h, 20f, NavMesh.AllAreas)) { openSince = Time.time; Plugin.Dbg("Jumping Spider: the stowaway found no ground outside yet."); return; }
            outsideAt = h.position;
            greet = false;
            SetPath(State.Leaving, new[] { prop.transform.position, Inside(door), outsideAt });
            Plugin.Dbg("Jumping Spider: the stowaway hops out.");
        }

        private static void Arrive()
        {
            Clear("it got off");
            boardReadyAt = Time.time + Reboard;
            Vector3 face = outsideAt - StartOfRound.Instance.middleOfShipNode.position;
            JumpingSpiderEntity.SpawnArrival(outsideAt, Quaternion.LookRotation(new Vector3(face.x, 0f, face.z)).eulerAngles.y);
        }

        // ---- telling the others ----
        private static void Send()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(96, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe((byte)state); w.WriteValueSafe(serial); w.WriteValueSafe(points);
                    w.WriteValueSafe(a); w.WriteValueSafe(b); w.WriteValueSafe(c); w.WriteValueSafe(Time.time - since); w.WriteValueSafe(greet); w.WriteValueSafe(hidden);
                    w.WriteValueSafe(dance); w.WriteValueSafe(dance != SpiderDancing.None ? Time.time - danceFrom : 0f);
                    w.WriteValueSafe(rider);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider stowaway message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (IsHost) return;
                byte s, n; int count; Vector3 x, y, z; float gone_; bool g, h;
                reader.ReadValueSafe(out s); reader.ReadValueSafe(out n); reader.ReadValueSafe(out count);
                reader.ReadValueSafe(out x); reader.ReadValueSafe(out y); reader.ReadValueSafe(out z); reader.ReadValueSafe(out gone_); reader.ReadValueSafe(out g); reader.ReadValueSafe(out h);
                byte kind; float into; reader.ReadValueSafe(out kind); reader.ReadValueSafe(out into);
                byte on; reader.ReadValueSafe(out on);
                if (kind != dance) { dance = kind; danceFrom = Time.time - into; }
                owner = StartOfRound.Instance;
                if (n != serial || state == State.None) since = Time.time - gone_;
                if (hidden && !h && (State)s != State.None) revealFrom = Time.time;
                state = (State)s; serial = n; points = Mathf.Clamp(count, 1, 3); a = x; b = y; c = z; greet = g; hidden = h; rider = on;
                if (state == State.None) Remove();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider stowaway message failed: " + e.Message); }
        }

        // ---- drawing (every game, after the ship has moved) ----
        internal static void Draw()
        {
            // just boarded: it dissolves away where it was (on the head it rode in on, or by the doors), then is not drawn until orbit
            bool cloaking = hidden && state == State.Entering && Time.time - since < CloakOut && JumperModel.CanDissolve;
            if (state == State.None || (hidden && !cloaking)) { if (prop != null) Remove(); return; }
            Transform ship = Ship; if (ship == null) return;
            if (prop == null && !Make(ship)) return;
            if (cloaking) { DrawCloak(ship); return; }

            bool hopping = state == State.Entering || state == State.Leaving;
            float airT = 0f; Vector3 look;
            if (hopping && points > 1)
            {
                float t = (Time.time - since) / HopTime;
                int leg = Mathf.Clamp((int)t, 0, points - 2);
                Vector3 from = leg == 0 ? a : b, to = leg == 0 ? b : c;
                airT = Mathf.Clamp01(t - leg);
                bool desk = state == State.Entering ? leg == points - 2 : leg == 0;           // the hop under or out from the desk stays low
                prop.transform.localPosition = Vector3.Lerp(from, to, airT) + Vector3.up * (Mathf.Sin(Mathf.PI * airT) * (desk ? 0.15f : 0.6f));
                look = to - from;
                if (airT >= 1f) hopping = false;
            }
            else
            {
                Vector3 spot = state == State.Leaving ? c : points > 2 ? c : b;
                prop.transform.localPosition = spot;
                // in its corner: facing into the room, turning (within reason) to whoever is nearest
                Vector3 mid = ship.InverseTransformPoint(StartOfRound.Instance.middleOfShipNode.position);
                look = mid - spot; look.y = 0f;
                PlayerControllerB p = Near(4.5f);
                if (p != null)
                {
                    Vector3 to = ship.InverseTransformPoint(p.transform.position) - spot; to.y = 0f;
                    look = Vector3.RotateTowards(look.normalized, to.normalized, Turn * Mathf.Deg2Rad, 0f);
                }
            }
            look.y = 0f;
            // settling in: smaller and lower as it goes under, back to itself on the way out
            float under = state == State.Aboard ? 1f : state == State.Entering ? Mathf.Clamp01((Time.time - since) / HopTime - (points - 2)) : 1f - Mathf.Clamp01((Time.time - since) / HopTime);
            prop.transform.localScale = Vector3.one * Mathf.Lerp(1f, Size, under);
            if (life != null) life.Duck = Duck * under;
            if (look.sqrMagnitude > 0.001f)
            {
                float want = Quaternion.LookRotation(look).eulerAngles.y;
                yaw = drawn != serial ? want : Mathf.MoveTowardsAngle(yaw, want, 120f * Time.deltaTime);
                prop.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            drawn = serial;

            if (life != null)
            {
                life.Air = hopping; life.AirT = hopping ? airT : 0f; life.Calm = true; life.Greet = !hopping && greet; life.LandedFor = -1f;
                life.Dance = state == State.Aboard ? dance : SpiderDancing.None; life.DanceFor = Time.time - danceFrom; life.Room = DanceRoom;
                try { life.Tick(); } catch (Exception e) { life = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's idle movement stopped (" + e.Message + ")"); }
            }
            if (legs != null)
            {
                legs.FlatFloor = state == State.Aboard ? SpotY : (float?)null;
                try { legs.Tick(); } catch (Exception e) { legs = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's legs stopped (" + e.Message + ")"); }
            }
            // back in orbit: it dissolves back in
            JumperModel.SetDissolve(skin, revealFrom > 0f ? Mathf.Clamp01((Time.time - revealFrom) / CloakIn) : 1f);
        }

        // the dissolve away as it boards: where the creature was, riding on the player's head or on the ground by the doors
        private static void DrawCloak(Transform ship)
        {
            PlayerControllerB on = null;
            StartOfRound s = StartOfRound.Instance;
            if (rider != NoRider && s != null && rider < s.allPlayerScripts.Length) on = s.allPlayerScripts[rider];
            bool riding = on != null && on.isPlayerControlled && !on.isPlayerDead;
            if (riding)
            {
                Vector3 at; Quaternion rot; JumpingSpiderAI.Seat(on, out at, out rot);
                prop.transform.SetPositionAndRotation(at, rot);
            }
            else
            {
                prop.transform.localPosition = a;
                Vector3 look = b - a; look.y = 0f;
                if (look.sqrMagnitude > 0.001f) prop.transform.localRotation = Quaternion.LookRotation(look);
            }
            prop.transform.localScale = Vector3.one;
            drawn = serial;
            if (life != null)
            {
                life.Latched = riding; life.Air = false; life.AirT = 0f; life.Calm = true; life.Greet = false; life.LandedFor = -1f;
                life.Dance = SpiderDancing.None; life.Duck = 0f;
                try { life.Tick(); } catch (Exception e) { life = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's idle movement stopped (" + e.Message + ")"); }
            }
            if (legs != null)
            {
                legs.FlatFloor = null;
                legs.LatchGrip = riding && JumpingSpiderAI.GripPoints(on, legs.LatchFeet);
                try { legs.Tick(); } catch (Exception e) { legs = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's legs stopped (" + e.Message + ")"); }
            }
            JumperModel.SetDissolve(skin, 1f - Mathf.Clamp01((Time.time - since) / CloakOut));
        }

        private static bool Make(Transform ship)
        {
            if (modelFailed) return false;
            try
            {
                GameObject g = new GameObject("HungToDry_Stowaway");
                g.transform.SetParent(ship, false);
                g.transform.localPosition = a;
                GameObject model = JumperModel.WearOn(g.transform);
                if (model == null) { UnityEngine.Object.Destroy(g); modelFailed = true; return false; }
                prop = g; drawn = (byte)(serial - 1);
                skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                legs = new SpiderLegs(model.transform) { Carrier = ship };
                life = new SpiderLife(model.transform, legs, 2UL) { Carrier = ship };
                return true;
            }
            catch (Exception e) { modelFailed = true; Plugin.Log.LogWarning("Jumping Spider: could not show the stowaway (" + e.Message + ")"); return false; }
        }

        private static void Remove()
        {
            if (prop != null) UnityEngine.Object.Destroy(prop);
            prop = null; legs = null; life = null; skin = null;
        }

        internal static string Report()
        {
            return "state=" + state + " flown=" + flown + " hidden=" + hidden + " greet=" + greet + " dance=" + dance + " prop=" + (prop != null ? "local " + prop.transform.localPosition.ToString("F2") + " world " + prop.transform.position.ToString("F2") : "none");
        }
    }

    // fired, or a save started afresh: the crew's ship is emptied
    [HarmonyLib.HarmonyPatch(typeof(StartOfRound), "ResetShip")]
    internal static class StowawayResetPatch
    {
        private static void Postfix() { Stowaway.Clear("the ship was reset"); }
    }

    public partial class JumpingSpiderAI
    {
        private bool stowed;
        // free to stow away: alive, nothing in its mouth, not already on its way
        internal bool CanStow { get { return !stowed && !isEnemyDead && held.Count == 0; } }

        // host: it is aboard now; the creature does nothing more until it is removed
        internal void Stow()
        {
            stowed = true; watching = null; looking = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (agent != null) agent.enabled = false;
        }

        // host: one that has just got off the ship does not climb straight back on to a head
        internal void Arrived() { latchReadyAt = Time.time + LatchRest; }
    }
}
