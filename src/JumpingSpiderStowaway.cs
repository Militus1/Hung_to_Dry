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
    internal static partial class Stowaway
    {
        // tuning, live with the kit: chances and times on the host; the corner ('SpotX', 'SpotZ') on every game
        internal static float RideStayChance = 0.35f;        // walked into the ship with it on your head: the chance it stays
        internal static float DoorChance = 0.15f;            // roaming near the open doors: the chance it hops in (rolled once a minute at most)
        internal static float DoorRange = 12f;               // how near the door that is
        internal static float LeaveAfter = 3f;               // seconds the doors have been open (it waiting in the doorway) before it goes out
        internal static float SpotX = 8.8f, SpotY = -0.05f, SpotZ = -7.1f;   // its spot, in the ship's own terms: under the lever desk
        internal static float Size = 0.75f, Duck = 0.1f;     // under the desk: how big, and how much lower it holds its body (model units)
        internal static float Turn = 25f;                    // how far it turns toward somebody without swinging into the desk legs
        internal static float CloakOut = 0.8f, CloakIn = 1.5f; // seconds it takes to dissolve away when it boards, and to come back in orbit
        private const float HopLeast = 0.45f, Reboard = 120f;   // the shortest hop (s, before JumpSpeed); after getting off, no new stowaway for 120 s

        internal const string Name = "HungToDry.JumpingSpiderStowaway";
        private enum State : byte { None, Entering, Aboard, Leaving, ToDoor, Fetch, Perch, Visit, Mourn, Ride, Roam }   // Roam: in orbit, off round the ship (a look round, a nap tucked away, a peek through a beam wall) and back; ToDoor: bound for a moon, it goes to the doorway and waits there for the doors; Fetch: across the floor to fetch something and back; Perch: on the ship wall (JumpingSpiderStowaway perch); Visit: the named one in from the moon with something in its mouth, and straight back out

        // what the host says (and every game keeps)
        private static State state = State.None;
        private static byte serial;                          // counts hops, so a game knows a new one from a repeat
        private static Vector3 a, b, c;                      // the points of the hop in or out (ship's own)
        private static int points;
        private static Vector3[] pts = new Vector3[1];       // the whole way in or out (ship's own); a, b, c are its first, second and last
        private static float[] arcs = new float[0];          // each leg: 0 = a walk, otherwise a hop this high
        internal static float WalkPace = 2.2f;               // its walk across the ship and the catwalk, metres a second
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
        // courtship: its favourite comes back aboard after a while away, and it dances for them (the same dance as at another jumping spider)
        internal static float CourtAwayMin = 25f, CourtWindow = 6f, CourtReach = 14f;
        private static float courtReadyAt, courtAt, favGone = float.PositiveInfinity;   // (no dance until the favourite has been out once)
        private static bool favWas;
        private static PlayerControllerB dancer; private static BoomboxItem jamBox;
        private static Vector3 outsideAt;                    // where it will be a spider again (world)

        // drawing, every game
        private static GameObject prop;
        private static SpiderLegs legs;
        private static SpiderLife life;
        private static SkinnedMeshRenderer skin;
        private static byte drawn;
        private static float yaw;
        private static bool yawFresh;                        // the stand-in was just made: it takes its facing at once, every later turn is turned
        private static bool modelFailed;

        internal static bool Taken { get { return state != State.None; } }
        // for the festive hats (JumpingSpiderHats.cs): what it is doing, and the figure drawn in the ship
        internal static string StateName { get { return state.ToString(); } }
        internal static bool Hidden { get { return hidden; } }
        internal static GameObject Prop { get { return prop; } }
        internal static SkinnedMeshRenderer Skin { get { return skin; } }

        // bound for a moon or on it: from the lever pull (the level seed is chosen; inShipPhase stays true until the level has loaded) to take-off
        // (beganLoadingNewLevel is only set on the host). After take-off the game clears shipIsLeaving a while before it sets inShipPhase again,
        // with the other flags as on the way down, so 'departed' remembers the take-off (host)
        private static bool departed;
        private static bool Arriving(StartOfRound s) { return !s.shipIsLeaving && (s.beganLoadingNewLevel || (!s.inShipPhase && !departed)); }
        private static bool Open(StartOfRound s) { return s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && !s.hangarDoorsClosed; }

        // the ship (the festive hats use it too)
        internal static Transform Ship { get { return StartOfRound.Instance != null ? StartOfRound.Instance.elevatorTransform : null; } }

        // just outside the ship's doors (where a stowaway gets on and off); zero if there is no ship door
        internal static Vector3 DoorOutside()
        {
            HangarShipDoor d = UnityEngine.Object.FindObjectOfType<HangarShipDoor>();
            return d != null && d.outsideDoorPoint != null ? d.outsideDoorPoint.position : Vector3.zero;
        }

        // Its spot (ship's own coordinates): the floor under the lever desk. Set outright, not searched for: the desk has a solid
        // box under it for collisions, so a ray from above lands on that instead of on the floor.
        internal static Vector3 Corner() { return new Vector3(SpotX, SpotY, SpotZ); }
        private static Vector3 CornerWorld() { return Ship.TransformPoint(Corner()); }
        private static void SettleAtDesk() { SetPath(State.Aboard, new[] { CornerWorld() }); }

        internal static bool DoorsOpen { get { StartOfRound s = StartOfRound.Instance; return s != null && Open(s); } }

        // the figure's body (every game; null while it is not drawn), for what it carries in its mouth
        private static Transform propBody;
        internal static Transform PropBody()
        {
            if (prop == null) { propBody = null; return null; }
            if (propBody == null) foreach (Transform k in prop.GetComponentsInChildren<Transform>(true)) if (k.name == "body") { propBody = k; break; }
            return propBody;
        }

        // ---- a visit (JumpingSpiderFetch.cs) ----
        internal static float VisitPause = 7f;       // how long it stands by what it put down, waiting to be petted for it
        internal static float HappyFor = 3.2f;       // petted: how long its happy dance goes on before it heads back out
        internal const string PetName = "HungToDry.JumpingSpiderPetIt";

        // every game: it has put down what it brought and waits by it (the first walk of a visit, at the long pause)
        internal static bool WantsPetting
        {
            get
            {
                if (state == State.Mourn) return pts.Length > 1 && Time.time - since >= WayTime();      // sad, sitting by the body (or the doors): it can be comforted
                if (LyingAsleep) return true;                                                           // napping: petting him wakes him
                // A fetch visit is the 8-point path set in Visit (from, catwalk, door, drop, lift, door, catwalk, ground); leg 3 (drop to lift)
                // is the long pause by what it brought, the only time it can be petted for it.
                if (state != State.Visit || pts.Length != 8 || arcs.Length != 7) return false;
                float into; return LegAt(Time.time - since, out into) == 3;
            }
        }

        // every game: at rest, where someone it holds a grudge against can say sorry
        private static bool CanApologise { get { return (state == State.Aboard && !hidden) || WantsPetting; } }
        internal static float SorryHold = 1.5f;             // s E is held to apologise

        private static PlayerControllerB LocalPlayer() { return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null; }

        // every game: pressed E on it (petting it, or held to apologise); the host decides
        private static void PetPressed()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                PlayerControllerB me = LocalPlayer();
                if (nm == null || me == null) return;
                if (nm.IsServer) { PetBy(me); return; }
                using (var w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                    nm.CustomMessagingManager.SendNamedMessage(PetName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: petting failed (" + e.Message + ")"); }
        }

        internal static void OnPet(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            if (!Net.IsHost) return;
            PlayerControllerB by = null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && p.actualClientId == sender) { by = p; break; }
            PetBy(by);
        }

        // host: petted for what it brought: a happy little dance on the spot, then back out as before
        private static void PetBy(PlayerControllerB by)
        {
            if (!Net.IsHost || Ship == null) return;
            if (SpiderGrudge.Against(by)) { if (CanApologise) SpiderGrudge.Apologise(by); return; }     // no petting until it forgives them
            if (!WantsPetting) return;
            if (Napping) { Wake("petted"); return; }
            string who = by != null ? by.playerUsername : "Someone";
            if (state == State.Mourn)
            {
                // sad: it lets itself be comforted (it counts toward its favourite), but it stays where it is. Once each, per sad spell.
                if (!comforted.Add(by != null ? SpiderFavourite.KeyOf(by) : "")) return;
                SpiderFavourite.Petted(by, true);
                Net.Chat(who + " comforts " + SpiderPet.Name + ".");
                return;
            }
            Vector3 doorIn, catwalk, ground, rail; float top;
            if (!Route(out doorIn, out catwalk, out ground, out rail, out top)) return;
            Vector3 here = Ship.TransformPoint(pts[3]);
            outsideAt = ground;
            dance = SpiderDancing.Partner; danceFrom = Time.time; greet = false;
            SetPath(State.Visit, new[] { here, here + Vector3.up * 0.001f, doorIn, catwalk, ground }, new[] { -HappyFor, 0f, 0f, ArcOver(catwalk, ground, rail, top) });
            if (!visitCatch) SpiderFetch.Praised(who);      // (a catch is nothing to teach fetching by)
            SpiderFavourite.Petted(by, false);
            Net.Chat(who + " petted " + SpiderPet.Name + ". Good spider!");
        }
        private static bool visitDropped, visitCatch;      // (visitCatch, host: in with its own catch)
        private static readonly HashSet<string> comforted = new HashSet<string>();   // host: who has comforted it this sad spell

        // where it leaves what it brought (world): beside its spot under the desk, toward the room
        internal static Vector3 DropSpot()
        {
            Vector3 home = CornerWorld(), mid = StartOfRound.Instance.middleOfShipNode.position;
            Vector3 d = mid - home; d.y = 0f;
            Vector2 r = UnityEngine.Random.insideUnitCircle * SpiderFetch.Spread;
            return Floor(home + (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.left) * SpiderFetch.Aside + new Vector3(r.x, 0f, r.y), StartOfRound.Instance.collidersAndRoomMaskAndDefault);
        }

        // Host: the named one, below the railing with something in its mouth: over the railing, in through the doors, the thing put
        // down beside its spot, and back out the same way (where it is a creature on the moon again). False if it cannot go now.
        // (den: with a bit for his den in its mouth, JumpingSpiderDenTrip.cs; that path has one more point, so it is not one to pet him on)
        internal static bool Visit(JumpingSpiderAI spider, bool den = false)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!Net.IsHost || state != State.None || Ship == null || s == null || !Open(s) || spider == null || !spider.CanStow || !Plugin.JumpingSpiderStowaway.Value) return false;
            Vector3 doorIn, catwalk, ground, rail; float top;
            if (!Route(out doorIn, out catwalk, out ground, out rail, out top)) return false;
            Vector3 from = spider.transform.position, drop = den ? DenSpot() : DropSpot(), lift = drop + Vector3.up * 0.001f;
            owner = s; flown = false; openSince = 0f; greet = false; greetReady = Time.time + 3f; hidden = false; revealFrom = 0f; rider = NoRider;
            DropDance(); seenDancing = 0f; danceReadyAt = jamReadyAt = courtReadyAt = spider.SoreUntil;
            outsideAt = ground; visitDropped = false;
            visitCatch = !den && SpiderFetch.Carrying(spider) && SpiderGift.OwnBody(SpiderFetch.Item);
            if (visitCatch)
            {
                Vector3 store, to;
                TryStorePoint(out store);                      // its own catch goes to the store: it stops just short of it
                to = store - doorIn; to.y = 0f;
                drop = FloorAt(store - to.normalized * 0.35f); lift = drop + Vector3.up * 0.001f;
            }
            if (den) DenCarry.Hold(0, true, DenCarry.Number); else SpiderFetch.ToProp(spider, false);
            SpiderPet.Boarded();
            if (den)
                SetPath(State.Visit, new[] { from, catwalk, doorIn, drop, lift, drop, doorIn, catwalk, ground },
                        new[] { ArcOver(from, catwalk, rail, top), 0f, 0f, -DenPause, 0f, 0f, 0f, ArcOver(catwalk, ground, rail, top) });
            else
                SetPath(State.Visit, new[] { from, catwalk, doorIn, drop, lift, doorIn, catwalk, ground },
                        new[] { ArcOver(from, catwalk, rail, top), 0f, 0f, -VisitPause, 0f, 0f, ArcOver(catwalk, ground, rail, top) });
            spider.Stow();
            gone = spider;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " comes in through the doors with " + (den ? "something for his den." : "something in its mouth."));
            return true;
        }
        internal static bool Visiting { get { return state == State.Visit; } }
        internal static float DenPause = 2f;       // seconds he fusses with what he has brought

        // where he takes it (world): the den's way in, or under his hammock
        private static Vector3 DenSpot()
        {
            if (!SpiderHammock.Den && SpiderHammock.Finished) return Ship.TransformPoint(SpiderHammock.Foot);
            if (SpiderHammock.Den) return Floor(Ship.TransformPoint(Corner() + new Vector3(-0.85f, 0f, 0f)), StartOfRound.Instance.collidersAndRoomMaskAndDefault);
            return DropSpot();
        }

        internal static void SendSoon() { nextSend = 0f; }
        internal static void SendNow() { if (Net.IsHost) Send(); }      // the name went while nobody is aboard: the 1 s resend only runs while it has one

        // ---- the crew is fired (the quota was not met): it leaps on to its favourite's head and goes out of the airlock with them ----
        internal static float RideAfter = 8.5f;      // seconds into the firing when it leaps (the alarm rings at 5, the doors open at 14.4)
        private static float firingSince; private static bool rideTried;

        // Host: on to this player's head, and it holds on
        internal static bool RideOut(PlayerControllerB p)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!Net.IsHost || prop == null || Ship == null || p == null || s == null || state == State.None || state == State.Ride || hidden) return false;
            int i = Array.IndexOf(s.allPlayerScripts, p); if (i < 0 || i >= NoRider) return false;
            if (SpiderFetch.OnProp) SpiderFetch.DropHere(prop.transform.position);
            rider = (byte)i; greet = false; DropDance(); fetchDone = null; mopeUntil = 0f;
            Vector3 at; Quaternion r; JumpingSpiderAI.Seat(p, out at, out r);
            SetPath(State.Ride, new[] { prop.transform.position, at }, new[] { Mathf.Clamp(Vector3.Distance(prop.transform.position, at) * 0.18f, 0.6f, 1.4f) });
            return true;
        }

        // host, every tick
        private static void FiringTick(StartOfRound s)
        {
            if (!s.firingPlayersCutsceneRunning) { firingSince = 0f; rideTried = false; return; }
            if (firingSince <= 0f) firingSince = Time.time;
            if (rideTried || Time.time - firingSince < RideAfter || state == State.None || state == State.Ride || hidden || prop == null) return;
            rideTried = true;
            PlayerControllerB p = SpiderFavourite.RideTarget(prop.transform.position);
            if (p != null && RideOut(p)) Plugin.Dbg("Jumping Spider: the crew is fired; " + (SpiderPet.Named ? SpiderPet.Name : "the stowaway") + " leaps on to " + p.playerUsername + "'s head" + (SpiderFavourite.Has && SpiderFavourite.KeyOf(p) == SpiderFavourite.Key ? " (its favourite)" : "") + ".");
            else Plugin.Dbg("Jumping Spider: the crew is fired; the stowaway has nobody to hold on to.");
        }

        private static PlayerControllerB RiderPlayer(StartOfRound s) { return rider != NoRider && s != null && rider < s.allPlayerScripts.Length ? s.allPlayerScripts[rider] : null; }
        private static bool IsLiving(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead; }

        // every game: leaping on to the head, then riding it (wherever the player goes, out into space included)
        private static void DrawRide(Transform ship)
        {
            StartOfRound s = StartOfRound.Instance;
            PlayerControllerB on = RiderPlayer(s);
            bool there = IsLiving(on);
            Vector3 seatAt = ship.TransformPoint(pts[pts.Length - 1]); Quaternion seatRot = prop.transform.rotation;
            if (there) JumpingSpiderAI.Seat(on, out seatAt, out seatRot);
            float hop = pts.Length > 1 ? LegTime(0) : 0f, k = hop > 0f ? Mathf.Clamp01((Time.time - since) / hop) : 1f;
            bool air = k < 1f;
            wasUp = false; downAt = -9f;
            if (air)
            {
                Vector3 from = ship.TransformPoint(pts[0]), look = seatAt - from; look.y = 0f;
                prop.transform.position = Vector3.Lerp(from, seatAt, k) + Vector3.up * Mathf.Sin(Mathf.PI * k) * arcs[0];
                if (look.sqrMagnitude > 0.001f) prop.transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(look), seatRot, k * k);
            }
            else prop.transform.SetPositionAndRotation(seatAt, seatRot);
            prop.transform.localScale = Vector3.one;
            drawn = serial; yaw = prop.transform.localEulerAngles.y; yawFresh = false;   // (off the head again, it turns from the way it faced there)
            ScanText();
            if (life != null)
            {
                life.Joy = SpiderHeadPet.Wiggling(0UL); life.Latched = !air && there; life.On = on; life.OnBack = !air && there && MedicWebs.Crawling(on); life.Air = air; life.AirT = air ? k : 0f; life.Calm = true; life.Greet = false; life.LandedFor = -1f;
                life.Dance = SpiderDancing.None; life.Duck = 0f; life.Tuck = false; life.Sad = false; life.Perched = false; life.Holding = false; life.Loaf = false;
                TickLife();
            }
            if (legs != null)
            {
                legs.FlatFloor = null;
                legs.LatchGrip = !air && there && JumpingSpiderAI.GripPoints(on, legs.LatchFeet);
                TickLegs();
            }
            JumperModel.SetDissolve(skin, revealFrom > 0f ? Mathf.Clamp01((Time.time - revealFrom) / CloakIn) : 1f);
        }

        // ---- missing its favourite (JumpingSpiderFavourite.cs) ----
        private static float mopeUntil;              // host: waiting by the doors until then (0 = sitting by the body)
        internal static bool Mourning { get { return state == State.Mourn; } }
        internal static bool Moping { get { return state == State.Mourn && mopeUntil > 0f; } }
        internal static Vector3 FloorAt(Vector3 at) { StartOfRound s = StartOfRound.Instance; return s != null ? Floor(at, s.collidersAndRoomMaskAndDefault) : at; }

        private static void StartMourn(Vector3[] path, float[] legArcs)
        {
            if (state != State.Mourn) comforted.Clear();                     // a new sad spell (a shift or a walk home is the same one)
            greet = false; DropDance(); seenDancing = 0f; fetchDone = null;
            SetPath(State.Mourn, path, legArcs);
        }

        // Host: from its spot under the desk (or the doorway, where it waits to get out) to beside the body (world).
        // False if it is not in one of those now.
        internal static bool MournAboard(Vector3 beside)
        {
            if (!Net.IsHost || (state != State.Aboard && state != State.Roam && !(state == State.ToDoor && Time.time - since >= WayTime())) || hidden || prop == null || Ship == null) return false;
            mopeUntil = 0f;
            StartMourn(new[] { state == State.Aboard ? CornerWorld() : prop.transform.position, beside }, new[] { 0f });
            return true;
        }

        // Host: the named one out on the moon, this near the doors: over the railing, in through the doors, and to beside the body
        internal static bool MournFrom(JumpingSpiderAI spider, Vector3 beside, float range)
        {
            StartOfRound s = StartOfRound.Instance;
            if (!Net.IsHost || state != State.None || Ship == null || s == null || !Open(s) || spider == null || !spider.CanStow || !spider.isOutside || !Plugin.JumpingSpiderStowaway.Value) return false;
            if (Vector3.Distance(spider.transform.position, DoorOutside()) > range) return false;
            if (!spider.Settled) return false;                                 // mid-leap, perched or riding a head: asked again next tick, once it is down
            Vector3 doorIn, catwalk, ground, rail; float top;
            if (!Route(out doorIn, out catwalk, out ground, out rail, out top)) return false;
            SpiderFetch.LetGo(spider, "its favourite is dead");
            owner = s; flown = false; openSince = 0f; greetReady = Time.time + 3f; hidden = false; revealFrom = 0f; rider = NoRider;
            danceReadyAt = jamReadyAt = courtReadyAt = spider.SoreUntil; outsideAt = ground; mopeUntil = 0f;
            SpiderPet.Boarded();
            StartMourn(new[] { spider.transform.position, catwalk, doorIn, beside }, new[] { ArcOver(spider.transform.position, catwalk, rail, top), 0f, 0f });
            spider.Stow();
            gone = spider;
            return true;
        }

        // every game: sat down (not walking there), and where (world)
        internal static float FloorY { get { return Ship != null ? CornerWorld().y : 0f; } }   // the ship's floor (world height)
        internal static bool MournSettled { get { return state == State.Mourn && mopeUntil <= 0f && pts.Length > 1 && Time.time - since >= WayTime(); } }
        internal static Vector3 MournSpot { get { return Ship != null && pts.Length > 0 ? Ship.TransformPoint(pts[pts.Length - 1]) : Vector3.zero; } }

        // Host: the body has rolled or been moved: over to a clear spot beside it
        internal static void MournShift(Vector3 beside)
        {
            if (!Net.IsHost || state != State.Mourn || prop == null || Ship == null) return;
            StartMourn(new[] { prop.transform.position, beside }, new[] { 0f });
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " shifts over, clear of the body.");
        }

        // Host: the body was taken away: back to its spot, still sad
        internal static void MournHome()
        {
            if (!Net.IsHost || state != State.Mourn || prop == null || Ship == null) return;
            Vector3 home = CornerWorld();
            if ((Ship.InverseTransformPoint(home) - pts[pts.Length - 1]).sqrMagnitude < 0.01f) return;
            StartMourn(new[] { prop.transform.position, home }, new[] { 0f });
        }

        // Host, in orbit: the favourite died and never came back: across to the doors, waits there drooped, then cheers up by itself
        internal static bool Mope(float seconds)
        {
            if (!Net.IsHost || (state != State.Aboard && state != State.Roam) || hidden || prop == null || Ship == null) return false;
            StartOfRound s = StartOfRound.Instance; Vector3 door = DoorOutside();
            if (door == Vector3.zero || s == null) return false;
            Vector3 outward = door - s.middleOfShipNode.position; outward.y = 0f; outward.Normalize();
            mopeUntil = Time.time + seconds;
            Vector3 from = state == State.Roam ? prop.transform.position : CornerWorld();
            if (InHammock) StartMourn(new[] { from, from }, new[] { 0f });                        // he sulks where he lies
            else if (HasHammock) StartMourn(new[] { from, Ship.TransformPoint(SpiderHammock.Foot), Ship.TransformPoint(SpiderHammock.Nest) }, new[] { 0f, HammockHop });
            else StartMourn(new[] { from, FloorAt(door - outward * 1.6f) }, new[] { 0f });
            return true;
        }

        // Host, in orbit: cheered up: over to the favourite for a greeting, then back to its spot (or straight back if they are not here)
        internal static void Cheer(PlayerControllerB fav)
        {
            if (!Net.IsHost || state != State.Mourn || prop == null || Ship == null) return;
            mopeUntil = 0f;
            Vector3 here = prop.transform.position, home = CornerWorld();
            if (fav == null || fav.isPlayerDead || !fav.isInHangarShipRoom) { SetPath(State.Fetch, new[] { here, home }, new[] { 0f }); return; }
            Vector3 to = fav.transform.position - here; to.y = 0f;
            Vector3 meet = to.magnitude > 1.1f ? FloorAt(fav.transform.position - to.normalized * 0.9f) : Grounded(here);
            SetPath(State.Fetch, new[] { here, meet, meet + Vector3.up * 0.001f, home }, new[] { 0f, -SpiderFavourite.CheerFor, 0f });
            greet = true; greetUntil = Time.time + SpiderFavourite.CheerFor + 4f; greetReady = Time.time + 20f;
        }

        // aboard and showing itself: the crew can name it (every game)
        internal static bool CanTakeBack { get { return state == State.None && Plugin.JumpingSpiderStowaway.Value && Ship != null; } }   // nobody aboard: one may run in
        internal static bool CanName { get { return state == State.Aboard && !hidden && Ship != null; } }

        // ---- the way through the doorway: the ship's floor, the catwalk outside the doors, and over the back railing to the ground ----
        // (world positions; false if the doors cannot be found)
        internal static bool Route(out Vector3 doorIn, out Vector3 catwalk, out Vector3 ground, out Vector3 rail, out float railTop)
        {
            doorIn = catwalk = ground = rail = Vector3.zero; railTop = 0f;
            Vector3 door = DoorOutside(); StartOfRound s = StartOfRound.Instance;
            if (door == Vector3.zero || s == null) return false;
            int mask = s.collidersAndRoomMaskAndDefault;
            Vector3 outward = Outward(door);
            catwalk = Floor(door + outward * 0.2f, mask);
            doorIn = DoorIn(door);
            RaycastHit h;
            float d = Physics.Raycast(catwalk + Vector3.up * 0.4f, outward, out h, 4f, mask, QueryTriggerInteraction.Ignore) ? h.distance : 1.6f;
            rail = catwalk + outward * (d + 0.05f);
            railTop = Physics.Raycast(rail + Vector3.up * 3f, Vector3.down, out h, 4f, mask, QueryTriggerInteraction.Ignore) ? h.point.y : catwalk.y + 1.1f;
            NavMeshHit n = default(NavMeshHit); bool found = false;
            for (float k = d + 2.5f; k <= d + 12f && !found; k += 1f)
                found = NavMesh.SamplePosition(catwalk + outward * k + Vector3.down * 2f, out n, 2.5f, NavMesh.AllAreas) && n.position.y < catwalk.y - 0.8f;
            if (!found && !NavMesh.SamplePosition(door, out n, 20f, NavMesh.AllAreas)) return false;
            ground = n.position;
            return true;
        }

        // level, from the middle of the ship out through the doors
        private static Vector3 Outward(Vector3 door)
        {
            Vector3 v = door - StartOfRound.Instance.middleOfShipNode.position; v.y = 0f;
            return v.normalized;
        }

        // on the ship's floor just inside the doorway, where it waits for the doors
        private static Vector3 DoorIn(Vector3 door) { return Floor(door - Outward(door) * 1.9f, StartOfRound.Instance.collidersAndRoomMaskAndDefault); }

        private static Vector3 Floor(Vector3 at, int mask)
        {
            RaycastHit h;
            return Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out h, 3f, mask, QueryTriggerInteraction.Ignore) ? h.point : at;
        }

        // how high a hop from 'from' to 'to' must go to clear the railing (its sine arc, as Draw flies it)
        internal static float ArcOver(Vector3 from, Vector3 to, Vector3 rail, float railTop)
        {
            Vector2 f = new Vector2(from.x, from.z), t = new Vector2(to.x, to.z), r = new Vector2(rail.x, rail.z);
            float len = (t - f).magnitude; if (len < 0.1f) return 0.8f;
            float at = Mathf.Clamp(Vector2.Dot(r - f, (t - f) / len) / len, 0.1f, 0.9f);
            float need = railTop + 0.45f - Mathf.Lerp(from.y, to.y, at);
            return Mathf.Max(0.8f, need / Mathf.Sin(Mathf.PI * at));
        }

        // where it waits below the railing to come home (host; zero if there is none)
        internal static Vector3 HomeSpot()
        {
            Vector3 i, c, g, r; float top;
            return Route(out i, out c, out g, out r, out top) ? g : Vector3.zero;
        }

        // from out on the moon: over the railing on to the catwalk, through the doorway, across to the desk
        private static bool WayIn(Vector3 from, out Vector3[] path, out float[] legArcs)
        {
            Vector3 doorIn, catwalk, ground, rail; float top;
            path = null; legArcs = null;
            if (!Route(out doorIn, out catwalk, out ground, out rail, out top)) return false;
            path = new[] { from, catwalk, doorIn, CornerWorld() };
            legArcs = new[] { ArcOver(from, catwalk, rail, top), 0f, 0f };
            return true;
        }

        // ---- fetching (for the festive hats) ----
        // true while it sits in its spot under the desk (every game)
        internal static bool Home { get { return state == State.Aboard && !hidden; } }

        private static Action fetchDone;
        internal static float FetchPause = 0.8f;     // how long it stands at the spot (picking the thing up) before it walks back

        // Host: walk from under the desk to a spot on the ship's floor, call pickedUp() there, then walk back. False if it cannot go now.
        internal static bool Fetch(Vector3 worldSpot, Action pickedUp)
        {
            if (!Net.IsHost || (state != State.Aboard && state != State.Roam) || (state == State.Roam && roamKind == RoamFeast) || hidden || dance != SpiderDancing.None || Ship == null || pickedUp == null) return false;   // (not away from a meal)
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.shipIsLeaving) return false;
            Vector3 spot = Floor(worldSpot, s.collidersAndRoomMaskAndDefault), corner = CornerWorld();
            Vector3 lift = spot + Vector3.up * 0.001f;               // a still leg: the same spot, timed as a short walk
            Vector3 start = state == State.Roam && prop != null ? prop.transform.position : corner;   // off round the ship: from where it is
            greet = false; fetchDone = pickedUp;
            SetPath(State.Fetch, new[] { start, spot, lift, corner }, new[] { 0f, -FetchPause, 0f });   // a negative arc: stand still this long
            Plugin.Dbg("Jumping Spider: the stowaway walks over to fetch something (" + Vector3.Distance(corner, spot).ToString("0.0") + " m).");
            return true;
        }

        // ---- a perch on the ship's wall or ceiling (in the ship's own terms, so it rides along while the ship flies) ----
        // Now and then, sitting aboard, it leaps on to a clear patch of the ship's wall (sometimes the ceiling), clings there a while
        // turning about (to look at whoever is near), and leaps back to its corner.
        internal static float PerchHoldMin = 8f, PerchHoldMax = 20f;    // seconds on the wall
        internal static float PerchEveryMin = 60f, PerchEveryMax = 180f, PerchChance = 0.5f, PerchCeiling = 0.25f;
        internal static float ShipRoom = 0.8f;                         // clear wall round the spot (the ship is full of screens and pipes)
        private static Vector3 perchN = Vector3.up;                    // the surface's normal, ship's own
        private static Vector3 perchAt;                                // the spot, ship's own
        private static float spinTo, spin, nextSpin, nextPerch;        // its heading on the wall, about the normal (host picks, all turn)
        internal static string LastPerch = "none";

        // every game: the named one holds a grudge (JumpingSpiderGrudge.cs): it sulks at its spot, drooped, and does not wander,
        // dance or greet
        private static bool Sulking { get { return SpiderPet.Named && SpiderGrudge.Any; } }
        internal static float SulkTurn = 70f;                // how far it turns its back on someone it is cross with
        private static PlayerControllerB CrossNear(float range)
        {
            PlayerControllerB best = null; float bd = range;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !SpiderGrudge.Against(p)) continue;
                float d = Vector3.Distance(p.transform.position, prop.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // host: may it go up the wall now
        private static bool PerchFree { get { return Net.IsHost && state == State.Aboard && !hidden && Ship != null && dance == SpiderDancing.None && fetchDone == null && !Sulking && JumpingSpiderAI.WallsOn; } }

        internal static string PerchAboard(bool ceiling) { return PerchAboard(ceiling, false); }
        internal static string TestShipSpot(bool ceiling) { string r = PerchAboard(ceiling, true); return r.StartsWith("found") ? r : null; }
        internal static void TestPerchSoon() { nextPerch = Time.time; PerchChance = 1f; }
        private static string PerchAboard(bool ceiling, bool dry)
        {
            if (!dry && !PerchFree) return "cannot now (state " + state + ", hidden " + hidden + ")";
            if (Ship == null || state == State.None) return "no stowaway";
            StartOfRound s = StartOfRound.Instance; int mask = s.collidersAndRoomMaskAndDefault;
            Vector3 corner = CornerWorld(), mid = s.middleOfShipNode.position;
            Bounds room = s.shipInnerRoomBounds.bounds;
            Vector3 floorMid = Floor(mid, mask);
            bool bigger = ShipWalk.Bigger;                       // only a ship made bigger by a mod: the vanilla ship perches as before
            for (int k = 0; k < 40; k++)
            {
                RaycastHit h; Vector3 o, dir;
                // every other try from somewhere else on the ship's floor (a side room, another floor: ShipWalk.cs), so those walls count too
                Vector3 from = floorMid, launch = corner; bool away = false;
                if (k % 2 == 1 && bigger) { Vector3 f2 = ShipWalk.Spot(corner, k % 4 == 1, false, 2f); if (f2 != Vector3.zero) { from = launch = f2; away = true; } }
                if (ceiling) { Vector2 r = UnityEngine.Random.insideUnitCircle * 3f; o = from + Ship.TransformDirection(new Vector3(r.x, 1.0f, r.y)); dir = Ship.up; }
                else { o = from + Ship.up * UnityEngine.Random.Range(1.3f, 2.4f); dir = Ship.TransformDirection(Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward); }
                if (!Physics.Raycast(o, dir, out h, 12f, mask, QueryTriggerInteraction.Ignore)) continue;
                float up = Vector3.Dot(h.normal, Ship.up);
                if (ceiling ? up > -0.85f : Mathf.Abs(up) > 0.3f) continue;
                if (!room.Contains(h.point)) continue;
                if (!JumpingSpiderAI.FlatPatch(h.point, h.normal, mask, 0.35f) || !JumpingSpiderAI.Roomy(h.point, h.normal, mask, ShipRoom)) continue;
                // the way there and back: nothing in between the corner and the spot
                if (Physics.Linecast(launch + Ship.up * 0.5f, h.point + h.normal * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 spot = h.point + h.normal * 0.03f;
                if (dry) return "found " + h.collider.name + " " + Ship.InverseTransformPoint(spot).ToString("F2") + (away ? " from " + Ship.InverseTransformPoint(launch).ToString("F1") : "");
                perchN = Ship.InverseTransformDirection(h.normal); perchAt = Ship.InverseTransformPoint(spot);
                spinTo = UnityEngine.Random.Range(-150f, 150f); nextSpin = Time.time + 3f;
                float hold = UnityEngine.Random.Range(PerchHoldMin, PerchHoldMax);
                if (!away) SetPath(State.Perch, new[] { corner, spot, spot + h.normal * 0.001f, corner }, new[] { 0.8f, -hold, 0.6f });
                else SetPath(State.Perch, new[] { corner, launch, spot, spot + h.normal * 0.001f, launch, corner }, new[] { 0f, 0.8f, -hold, 0.6f, 0f });   // walks there (and back) round things
                LastPerch = (ceiling ? "ceiling " : "wall ") + h.collider.name + " local " + perchAt.ToString("F2") + " n " + perchN.ToString("F2") + ", " + hold.ToString("0") + " s";
                Plugin.Dbg("Jumping Spider: the stowaway leaps on to the ship's " + LastPerch + ".");
                return LastPerch;
            }
            return LastPerch = "no spot found";
        }

        private static Vector3 WallForward() { return Mathf.Abs(perchN.y) < 0.85f ? Vector3.ProjectOnPlane(Vector3.up, perchN) : Vector3.ProjectOnPlane(Vector3.forward, perchN); }

        // host, every tick: now and then up the wall; on it, a new heading every few seconds (toward whoever is near)
        // (the heading is picked like the wild jumper's PickSpin in JumpingSpiderWalls.cs, but in the ship's own space)
        private static void PerchTick()
        {
            if (state == State.Perch && Time.time >= nextSpin)
            {
                nextSpin = Time.time + UnityEngine.Random.Range(2.5f, 7f);
                Vector3 f = WallForward();
                PlayerControllerB near = null; float bd = 8f;
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                    float d = Vector3.Distance(p.transform.position, Ship.TransformPoint(perchAt)); if (d < bd) { bd = d; near = p; }
                }
                Vector3 to = near != null ? Vector3.ProjectOnPlane(Ship.InverseTransformPoint(near.transform.position + Vector3.up * 1.4f) - perchAt, perchN) : Vector3.zero;
                spinTo = to.sqrMagnitude > 0.01f ? Vector3.SignedAngle(f, to, perchN) : Mathf.Clamp(spinTo + UnityEngine.Random.Range(-100f, 100f), -170f, 170f);
                nextSend = 0f;
            }
            if (nextPerch <= 0f || state != State.Aboard) { if (state != State.Perch) nextPerch = Time.time + UnityEngine.Random.Range(PerchEveryMin, PerchEveryMax); return; }
            if (Time.time < nextPerch || !PerchFree) return;
            nextPerch = Time.time + UnityEngine.Random.Range(PerchEveryMin, PerchEveryMax);
            if (UnityEngine.Random.value < PerchChance) PerchAboard(UnityEngine.Random.value < PerchCeiling);
        }

        // ---- off round the ship, in orbit: a look round, a nap tucked away, or a peek through a beam wall ----
        // A ship made bigger by another mod (Wider Ship Mod's side rooms, 2 Story Ship's upper floor) has room out of sight of its desk.
        // Now and then it goes off into it and comes back (ShipWalk.cs finds the spots and the way round). A peek: someone is on the
        // other side of one of Wider Ship's beam walls, so it goes right up to the beams on its side and watches them through the gaps.
        internal static float RoamEveryMin = 90f, RoamEveryMax = 240f, RoamChance = 0.6f;
        internal static float LookMin = 3f, LookMax = 6f, PeekMin = 5f, PeekMax = 9f;
        internal static float PeekShare = 0.4f;              // of the trips, how many go looking for somebody to peek at through a beam wall
        internal static string LastRoam = "none";
        private const byte RoamLook = 0, RoamNap = 1, RoamPeek = 2;
        private static byte roamKind, roamWho = NoRider;     // every game: what the trip is for, and who it peeks at (allPlayerScripts)
        private static float nextRoam;

        private static bool RoamFree
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                return Net.IsHost && state == State.Aboard && !hidden && prop != null && Ship != null && s != null && s.inShipPhase && !s.beganLoadingNewLevel && !s.shipIsLeaving
                    && !s.firingPlayersCutsceneRunning && dance == SpiderDancing.None && fetchDone == null && !greet && !Sulking;
            }
        }

        internal static string RoamNow(int kind) { return Roam(kind < 0 || kind > 2 ? (byte)255 : (byte)kind, true); }

        // host, every tick: now and then off on a trip
        private static void RoamTick()
        {
            if (nextRoam <= 0f || state != State.Aboard) { if (state != State.Roam) nextRoam = Time.time + UnityEngine.Random.Range(RoamEveryMin, RoamEveryMax); return; }
            if (Time.time < nextRoam || !RoamFree) return;
            nextRoam = Time.time + UnityEngine.Random.Range(RoamEveryMin, RoamEveryMax);
            if (UnityEngine.Random.value < RoamChance && ShipWalk.Bigger && !(UnityEngine.Random.value < UpShare && RoamUp(255, false) != null)) Roam(255, false);   // only a ship made bigger by a mod; one with an upper floor or windows: sometimes up there (JumpingSpiderUpstairs.cs)
        }

        // host: off on a trip now ('kind' 255: sometimes a peek, if somebody is behind a beam wall; otherwise a nap or a look round). Says what it did.
        private static string Roam(byte kind, bool test)
        {
            if (!test && !RoamFree) return "cannot now";
            if (test && (!Net.IsHost || state != State.Aboard || hidden || prop == null || Ship == null)) return "cannot now (state " + state + ", hidden " + hidden + ")";
            StartOfRound s = StartOfRound.Instance;
            Vector3 corner = CornerWorld(), spot = Vector3.zero; PlayerControllerB who = null;
            if (kind == RoamPeek || (kind == 255 && UnityEngine.Random.value < PeekShare))
            {
                foreach (PlayerControllerB p in s.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead || !p.isInHangarShipRoom || SpiderGrudge.Against(p)) continue;
                    Vector3 at = ShipWalk.PeekSpot(corner, p.transform);
                    if (at != Vector3.zero) { who = p; spot = at; break; }
                }
                if (who != null) kind = RoamPeek;
                else if (kind == RoamPeek) return LastRoam = "nobody behind a beam wall";
            }
            if (kind == 255) kind = RoamLook;                                   // (naps have their own timing: JumpingSpiderNaps.cs)
            if (kind == RoamNap) return LastRoam = StartNap(s, test) ?? "nowhere to nap";
            if (kind != RoamPeek) spot = ShipWalk.Spot(corner, true, false, 3f);
            if (spot == Vector3.zero) return LastRoam = "no spot out of sight of the desk (" + ShipWalk.Info + ")";
            float stay = kind == RoamPeek ? UnityEngine.Random.Range(PeekMin, PeekMax) : UnityEngine.Random.Range(LookMin, LookMax);
            int wi = who != null ? Array.IndexOf(s.allPlayerScripts, who) : -1;
            roamKind = kind; roamWho = wi >= 0 && wi < NoRider ? (byte)wi : NoRider; greet = false;
            SetPath(State.Roam, new[] { corner, spot, spot + Ship.up * 0.001f, corner }, new[] { 0f, -stay, 0f });
            LastRoam = (kind == RoamPeek ? "a peek at " + who.playerUsername : "a look round") + " at " + Ship.InverseTransformPoint(spot).ToString("F1") + " for " + stay.ToString("0") + " s (" + pts.Length + " points)";
            Plugin.Dbg("Jumping Spider: the stowaway goes off round the ship: " + LastRoam + ".");
            return LastRoam;
        }

        // ---- the named stowaway (JumpingSpiderPet.cs) ----
        // host, loading a save: it is under the desk already
        internal static void PutAboard()
        {
            if (state != State.None || Ship == null) return;
            owner = StartOfRound.Instance; flown = true; openSince = 0f; greet = false; greetReady = Time.time + 3f; hidden = false; revealFrom = 0f;
            DropDance(); rider = NoRider;
            SettleAtDesk();
        }

        // host: the ship is leaving and it has reached the doors
        // a storm came on while it waits at the doorway: back under the desk
        internal static void StayIn()
        {
            if (state == State.ToDoor && prop != null && Net.IsHost) { openSince = 0f; WalkBackToDesk(); Plugin.Dbg("Jumping Spider: " + StowWeather.HazardName + ", the stowaway turns back from the doorway."); }
        }

        private static void WalkBackToDesk() { SetPath(State.Entering, new[] { prop.transform.position, CornerWorld() }, new[] { 0f }); }

        internal static float HornStay = 60f;     // s he waits aboard after the last blast before he goes back out
        private static float hornStayUntil;

        // host: the horn also turns him back from the doorway, and keeps him in a while (JumpingSpiderHorn.cs)
        private static void HornTick(StartOfRound s)
        {
            if (s == null || !s.shipHasLanded || s.shipIsLeaving || s.inShipPhase) { hornStayUntil = 0f; return; }
            if (SpiderHorn.On != null && SpiderHorn.On.Value && SpiderPet.Named && SpiderHorn.Sounding)
            {
                if (state == State.ToDoor || state == State.Leaving) { BackToCorner(); hornStayUntil = Time.time + HornStay; }
                else if (hornStayUntil > 0f) hornStayUntil = Time.time + HornStay;
            }
            if (hornStayUntil <= 0f) return;
            if (Time.time < hornStayUntil) flown = false;          // (not yet "arrived", so he does not head for the door)
            else { hornStayUntil = 0f; flown = true; openSince = Time.time + 1f; Plugin.Dbg("Jumping Spider: [BOBHORN] done waiting, off out again."); }
        }

        internal static void RunIn(JumpingSpiderAI spider)
        {
            if (state != State.None || Ship == null || !spider.CanStow) return;
            Vector3[] path; float[] legArcs;
            if (!WayIn(spider.transform.position, out path, out legArcs)) return;
            bool stormHome = SpiderPet.Is(spider) && !SpiderFight.Hurt(spider) && !spider.HornCalled;   // (asked before Board, which takes the name off the creature)
            Board(spider, path, "ran back to the ship", null, false, legArcs);
            if (spider.HornCalled) hornStayUntil = Time.time + HornStay;
            else if (stormHome) CameIn(null);                    // a storm: out again once it has passed (a hurt one stays in)
        }

        // host: the ship is lifting and it is still out: a leap aboard if it is near enough to be seen doing it, otherwise it cloaks
        internal static void LastLeap(JumpingSpiderAI spider)
        {
            if (state != State.None || Ship == null || spider == null || spider.isEnemyDead) return;
            spider.Unburden();
            Vector3 door = DoorOutside(), at = spider.transform.position;
            Vector3[] path; float[] legArcs;
            if (door != Vector3.zero && Vector3.Distance(at, door) < SpiderPet.LastLeapRange && WayIn(at, out path, out legArcs))
                Board(spider, path, "made a last leap for the ship", null, false, legArcs);
            else
                Board(spider, new[] { at, CornerWorld() }, "was too far off, and cloaked to catch the ship", null, true);
        }

        // ---- getting aboard (host) ----
        private static bool CanBoard()
        {
            StartOfRound s = StartOfRound.Instance;
            return Net.IsHost && Plugin.JumpingSpiderStowaway.Value && state == State.None && Time.time >= boardReadyAt && s != null && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase && Ship != null;
        }

        // the player's slider (JumpingSpiderStowawayChance): a wild jumper's chance to move in, as a share of normal
        private static float Wanted { get { return Plugin.JumpingSpiderStowawayChance.Value / 100f; } }

        // someone walked into the ship with this spider on their head
        private static float settleFrom = -1f;
        private static int settleSpider;
        // true: it stays on (it went aboard, or it is still waiting to decide)
        internal static bool TryRideIn(JumpingSpiderAI spider, PlayerControllerB p)
        {
            bool pet = SpiderPet.Is(spider);
            if (SpiderPet.Named && !pet) return false;                  // one stowaway at a time: the crew already has theirs
            if (pet ? !PetCanBoard() : !CanBoard()) return false;
            if (!spider.CanStow) return false;
            // On the host another player's "in the ship" flag comes at once, but their body glides to where they are over the next
            // few frames (after a teleport it is still outside): keep riding until it is there, at most a second, then decide.
            if (p != GameNetworkManager.Instance.localPlayerController && (p.transform.localPosition - p.serverPlayerPosition).sqrMagnitude > 0.25f)
            {
                int id = spider.GetInstanceID();
                if (settleSpider != id || settleFrom < 0f) { settleSpider = id; settleFrom = Time.time; }
                if (Time.time - settleFrom < 1f) return true;
            }
            settleFrom = -1f;
            if (pet) { Board(spider, new[] { p.transform.position + Vector3.up * 1.7f, p.transform.position + p.transform.forward * 0.6f, CornerWorld() }, "rode in on " + p.playerUsername, p, false, new[] { 0.4f, 0f }); CameIn(p); return true; }
            if (UnityEngine.Random.value >= StowWeather.Chance(RideStayChance * Wanted, StowWeather.RideScale)) return false;
            // where it sits: on the head (its own position is only put there later in the frame, from LateUpdate, so after a
            // teleport it would still be outside)
            Vector3 seat; Quaternion r; JumpingSpiderAI.Seat(p, out seat, out r);
            if (Watched(seat, p)) return false;     // somebody else would see it go
            Board(spider, new[] { p.transform.position + Vector3.up * 1.7f, CornerWorld() }, "rode in on " + p.playerUsername, p);
            return true;
        }

        // the named one, aboard on somebody's head who is gone: back to its corner
        internal static bool BackToCorner(JumpingSpiderAI spider, Vector3 from)
        {
            if (!PetCanBoard() || !spider.CanStow) return false;
            bool pet = SpiderPet.Is(spider);
            Board(spider, new[] { from + Vector3.up, CornerWorld() }, "left their head", null, false, new[] { 0.4f });
            if (pet) CameIn(null);
            return true;
        }

        // a roaming spider by the open doors
        private static readonly Dictionary<int, float> Rolled = new Dictionary<int, float>();
        internal static void ForgetRolls() { Rolled.Clear(); }          // a new moon: last moon's jumpers are gone
        internal static bool TryDoor(JumpingSpiderAI spider)
        {
            bool pet = SpiderPet.Is(spider);
            if (SpiderPet.Named && !pet) return false;
            if (!CanBoard() || !Open(StartOfRound.Instance) || !spider.CanStow) return false;
            if (spider.LightGameOn && !StowWeather.Seeks(spider)) return false;          // (weather still sends him in)
            Vector3 door = DoorOutside(); if (door == Vector3.zero) return false;
            Vector3 from = spider.transform.position, to = door - from;
            if (Mathf.Abs(to.y) > 6f || new Vector2(to.x, to.z).magnitude > DoorRange * (StowWeather.Seeks(spider) ? StowWeather.SeekRange : 1f)) return false;
            float last;
            if (Rolled.TryGetValue(spider.GetInstanceID(), out last) && Time.time - last < 60f) return false;
            if (Physics.Linecast(from + Vector3.up * 0.8f, door + Vector3.up * 0.8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            if (!pet && Watched(from + Vector3.up * 0.4f, null)) return false;  // somebody would see it go: it waits (no roll used up)
            Rolled[spider.GetInstanceID()] = Time.time;
            float chance = StowWeather.Chance(pet ? DoorChance : DoorChance * Wanted, StowWeather.DoorScale);
            if (UnityEngine.Random.value >= chance) { if (chance != DoorChance) Plugin.Dbg("Jumping Spider: by the open doors, " + (chance * 100f).ToString("F0") + "% chance to stow away: not this time."); return false; }
            HopIn(spider, door);
            return true;
        }

        internal static void HopIn(JumpingSpiderAI spider, Vector3 door)
        {
            Vector3[] path; float[] legArcs;
            if (!WayIn(spider.transform.position, out path, out legArcs)) { path = new[] { spider.transform.position, Inside(door), CornerWorld() }; legArcs = null; }
            bool pet = SpiderPet.Is(spider);                     // (before Board, which takes the name off the creature)
            Board(spider, path, "hopped in through the doors", null, !pet, legArcs);
            if (pet) CameIn(null);
        }

        // the named one may get aboard while the ship is leaving too
        private static bool PetCanBoard()
        {
            StartOfRound s = StartOfRound.Instance;
            return Net.IsHost && Plugin.JumpingSpiderStowaway.Value && state == State.None && s != null && !s.inShipPhase && Ship != null;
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

        private static void Board(JumpingSpiderAI spider, Vector3[] path, string how, PlayerControllerB on, bool stealth = true, float[] legArcs = null)
        {
            int i = on != null ? Array.IndexOf(StartOfRound.Instance.allPlayerScripts, on) : -1;
            rider = i >= 0 && i < NoRider ? (byte)i : NoRider;
            owner = StartOfRound.Instance; flown = false; openSince = 0f; greet = false; greetReady = Time.time + 3f;
            DropDance(); seenDancing = 0f; danceReadyAt = jamReadyAt = courtReadyAt = spider.SoreUntil;
            hidden = stealth;
            SpiderLook.Boarding(spider);                                                       // the stowaway wears what it wore
            SpiderFetch.ToProp(spider, stealth);
            if (SpiderPet.Is(spider)) SpiderPet.Boarded();
            SetPath(State.Entering, path, legArcs);
            spider.Stow();                                    // the creature itself goes (from the runner's tick, not mid-update)
            gone = spider;
            Plugin.Dbg("Jumping Spider: " + (SpiderPet.Named ? SpiderPet.Name + " " : "") + how + (SpiderPet.Named ? " and is aboard." : " and is stowing away."));
        }

        private static JumpingSpiderAI gone;

        private static void SetPath(State s, Vector3[] world, float[] legArcs = null)
        {
            Transform ship = Ship;
            LeaveNest(ship, ref world, ref legArcs);
            LeaveBed(ship, ref world, ref legArcs);
            if (!(s == State.Roam && roamKind == RoamDoorstep))     // (the doorstep greeting is already just the way through the den's mouth)
            {
                if (s == State.ToDoor || s == State.Fetch || s == State.Mourn || s == State.Roam || s == State.Perch) RoundThings(ref world, ref legArcs);
                DenDoor(ship, ref world, ref legArcs);   // (after it: the two legs through the mouth are not to be routed round anything)
            }
            points = world.Length;
            pts = new Vector3[world.Length];
            for (int k = 0; k < world.Length; k++) pts[k] = ship.InverseTransformPoint(world[k]);
            arcs = new float[Mathf.Max(0, world.Length - 1)];
            for (int k = 0; k < arcs.Length; k++) arcs[k] = legArcs != null && k < legArcs.Length ? legArcs[k] : 0.6f;
            a = pts[0]; b = pts[world.Length > 1 ? 1 : 0]; c = pts[world.Length - 1];
            state = s; since = Time.time; serial++; nextSend = 0f;
        }

        // host: back under the desk (Entering, then Aboard) from wherever it is drawn. In the ship room: a hop. Outside (the catwalk,
        // the ground below the railing): back over the points it has passed until it is inside, then to the corner. Still on its way in
        // (nothing behind it is inside): on over the points ahead to the first one inside, then to the corner. Not drawn: it is simply
        // there.
        private static void BackToCorner()
        {
            Vector3 corner = CornerWorld();
            if (prop == null) { SetPath(State.Aboard, new[] { corner }); return; }
            Vector3 from = prop.transform.position;
            if (InRoom(from + Vector3.up * 0.3f)) { SetPath(State.Entering, new[] { from, corner }, new[] { 0.3f }); return; }
            float elapsed = Time.time - since, into;
            int behind = elapsed < WayTime() ? LegAt(elapsed, out into) : pts.Length - 2;   // the last point behind it
            List<Vector3> way = new List<Vector3> { from }; List<float> back = new List<float>();
            bool inside = false;
            for (int k = behind; k >= 0 && !inside; k--)
            {
                Vector3 at = Ship.TransformPoint(pts[k]);
                way.Add(at); back.Add(Mathf.Max(0f, arcs[k]));      // (a pause on the way out is not repeated)
                inside = InRoom(at + Vector3.up * 0.3f);
            }
            if (!inside)
            {
                way = new List<Vector3> { from }; back = new List<float>();
                for (int k = behind + 1; k < pts.Length && !inside; k++)
                {
                    Vector3 at = Ship.TransformPoint(pts[k]);
                    way.Add(at); back.Add(Mathf.Max(0f, arcs[k - 1]));
                    inside = InRoom(at + Vector3.up * 0.3f);
                }
            }
            way.Add(corner); back.Add(0f);
            SetPath(State.Entering, way.ToArray(), back.ToArray());
        }

        // host: each walk of the way that would go through something (a wall a ship mod added, a floor above or below) goes round it
        // instead, over the ship's floor grid (ShipWalk.cs); the other legs (hops, leaps, standing still) stay as they are
        private const int MaxPoints = 48;                    // the most points a way may have (the message carries them all)
        private static void RoundThings(ref Vector3[] world, ref float[] legArcs)
        {
            if (!Net.IsHost || world.Length < 2) return;
            StartOfRound s = StartOfRound.Instance; if (s == null || s.shipInnerRoomBounds == null) return;
            Bounds room = s.shipInnerRoomBounds.bounds; room.Expand(2f);     // (1 m each way: a spot by a ship mod's window sits right on the bounds' edge)
            var w = new List<Vector3> { world[0] }; var a = new List<float>(); bool changed = false;
            for (int k = 0; k < world.Length - 1; k++)
            {
                float arc = legArcs != null && k < legArcs.Length ? legArcs[k] : 0.6f;
                List<Vector3> way; List<float> wayArcs;
                if (arc == 0f && room.Contains(world[k]) && room.Contains(world[k + 1]) && ShipWalk.Blocked(world[k], world[k + 1])
                    && ShipWalk.Way(world[k], world[k + 1], out way, out wayArcs) && w.Count + way.Count + (world.Length - k) <= MaxPoints)
                {
                    for (int m = 1; m < way.Count; m++) { w.Add(way[m]); a.Add(wayArcs[m - 1]); }
                    changed = true;
                }
                else { w.Add(world[k + 1]); a.Add(arc); }
            }
            if (!changed) return;
            world = w.ToArray(); legArcs = a.ToArray();
            Plugin.Dbg("Jumping Spider: the stowaway's way goes round something in the ship (" + world.Length + " points).");
        }

        // seconds from the start of the way to its first stop (a leg standing still); the whole way if there is none
        private static float UntilStand() { float t = 0f; for (int k = 0; k < arcs.Length; k++) { if (arcs[k] < 0f) return t; t += LegTime(k); } return t; }

        // the legs of the way, as every game times them: a walk at WalkPace, a hop as quick as his leaps outside (LeapSpeed, JumpSpeed)
        private static float LegTime(int k)
        {
            float len = Vector3.Distance(pts[k], pts[k + 1]);
            if (arcs[k] < 0f) return -arcs[k];                       // standing still
            return arcs[k] <= 0f ? Mathf.Max(0.2f, len / (state == State.Roam && roamKind == RoamDrag ? DragPace : WalkPace)) : Mathf.Max(HopLeast, len / JumpingSpiderAI.LeapSpeed) / Mathf.Max(0.1f, JumpingSpiderAI.JumpSpeed);
        }

        private static bool wasUp; private static float downAt = -9f;   // every game: in a hop last frame, and when he last touched down (the landing dip)

        private static float WayTime() { float t = 0f; for (int k = 0; k < arcs.Length; k++) t += LegTime(k); return t; }

        // where along the way it is now: the leg, and how far through it
        private static int LegAt(float t, out float into)
        {
            for (int k = 0; k < arcs.Length; k++)
            {
                float d = LegTime(k);
                if (t < d || k == arcs.Length - 1) { into = Mathf.Clamp01(t / d); return k; }
                t -= d;
            }
            into = 1f; return -1;
        }

        internal static void Clear(string why)
        {
            if (state == State.None) return;
            if (Net.IsHost && SpiderFetch.OnProp) SpiderFetch.DropHere(prop != null ? prop.transform.position : DropSpot());
            state = State.None; serial++; nextSend = 0f; greet = false; warnId = 0UL; hidden = false; dance = SpiderDancing.None; rider = NoRider;
            Plugin.Dbg("Jumping Spider: the stowaway is gone (" + why + ").");
            if (Net.IsHost) Send();
            Remove();
        }

        // every game: the things that run alongside, each on its own so that one failing does not stop the rest
        private static void TickHelpers()
        {
            try { SpiderFavourite.Tick(StartOfRound.Instance); } catch (Exception e) { Plugin.WarnThrottled("favtick", "Jumping Spider: favourite tick failed (" + e.Message + ")"); }
            try { MealTick(); } catch (Exception e) { meal = null; Plugin.WarnThrottled("gifttick", "Jumping Spider: the gift tick failed (" + e.Message + ")"); }
            try { SpiderFetch.Tick(); } catch (Exception e) { Plugin.WarnThrottled("fetchtick", "Jumping Spider: fetching tick failed (" + e.Message + ")"); }
            try { DenCarry.Tick(); } catch (Exception e) { Plugin.WarnThrottled("dentrip", "Jumping Spider: den trip tick failed (" + e.Message + ")"); }
            try { HeatTick(); } catch (Exception e) { DropHaul(); Plugin.WarnThrottled("bobheat", "[HTD-BOBHEAT] dragging the apparatus failed, in Stowaway.HeatTick: " + e); }
            try { BaskTick(); } catch (Exception e) { basked = null; Plugin.WarnThrottled("bobbask", "[HTD-BOBHEAT] basking failed, in Stowaway.BaskTick: " + e); }
            try { SpiderPet.Tick(StartOfRound.Instance); } catch (Exception e) { Plugin.WarnThrottled("pettick", "Jumping Spider: named stowaway tick failed (" + e.Message + ")"); }
        }

        // ---- every frame (the runner) ----
        internal static void Tick()
        {
            if (gone != null)
            {
                JumpingSpiderAI g = gone; gone = null;
                if (Net.IsHost && g.NetworkObject != null && g.NetworkObject.IsSpawned) RoundManager.Instance.DespawnEnemyOnServer(g.NetworkObject);
            }
            TickHelpers();
            if (Net.IsHost && StartOfRound.Instance != null)
            {
                try { HammockTick(StartOfRound.Instance); SpiderHammock.Send(); } catch (Exception e) { Plugin.WarnThrottled("hammocktick", "Jumping Spider: hammock tick failed (" + e.Message + ")"); }
                StartOfRound sr = StartOfRound.Instance;
                if (sr.shipIsLeaving) departed = true;
                else if (sr.inShipPhase || sr.beganLoadingNewLevel) departed = false;
            }
            if (Net.IsHost) StowWeather.StormTick(StartOfRound.Instance);   // a storm: the one that got off runs back; one at the doorway turns back
            if (Net.IsHost && StartOfRound.Instance != null) FiringTick(StartOfRound.Instance);
            if (Net.IsHost) HornTick(StartOfRound.Instance);
            if (Net.IsHost) CarriedTick(StartOfRound.Instance);                  // back aboard with time left (JumpingSpiderCarriedIn.cs)
            if (state == State.None)
            {
                // the named one is out on a moon: still tell the others its name, and which creature it is
                if (Net.IsHost && SpiderPet.Named && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }
                return;
            }
            StartOfRound s = StartOfRound.Instance;
            if (s == null || Unity.Netcode.NetworkManager.Singleton == null || s != owner) { state = State.None; Remove(); return; }   // another game session
            if (!Net.IsHost) return;
            if (!Plugin.JumpingSpiderStowaway.Value) { Clear("switched off"); return; }

            if (!Arriving(s)) LeaveWithTheShip();
            // (one stowing away unseen also finishes fading out first: a short hop is over before the fade is)
            if (state == State.Entering && Time.time - since >= Mathf.Max(WayTime() + 0.2f, hidden ? CloakOut : 0f)) { state = State.Aboard; since = Time.time; nextSend = 0f; }

            // back in orbit (the take-off and the day's results are over): it comes out of stealth, and greets whoever is near
            if (hidden && s.inShipPhase) { hidden = false; revealFrom = Time.time; greetReady = Time.time + CloakIn + 1.5f; nextSend = 0f; Plugin.Dbg("Jumping Spider: back in orbit, the stowaway shows itself."); }

            if (dance == SpiderDancing.Threat && Time.time >= rearUntil) EndDance();
            if (state == State.Aboard && dance != SpiderDancing.Threat) TickAtDesk(s);
            TickWayOut(s);
            TickCourtWalk();
            if (state != State.Aboard && state != State.Visit && !(state == State.Fetch && dance == SpiderDancing.Court) && dance != SpiderDancing.None && dance != SpiderDancing.Threat) EndDance();
            if (state == State.Visit && dance != SpiderDancing.None && Time.time - danceFrom >= HappyFor) EndDance();
            if (state == State.Leaving && Time.time - since >= WayTime() + 0.1f) Arrive();
            PerchTick();
            if (state == State.Perch && Time.time - since >= WayTime() + 0.1f) SettleAtDesk();
            RoamTick();
            NapTick(s);                                                          // now and then a nap, on the bunk if it can (JumpingSpiderNaps.cs)
            RadarWatchTick(s);                                                   // somebody out on the moon: he watches the radar (JumpingSpiderRadarWatch.cs)
            WarnTick();                                                         // a feiopar stalking its favourite (JumpingSpiderWarn.cs)
            EntranceTick(s);                                                     // its favourite boards: a leap down from upstairs to greet them (JumpingSpiderUpstairs.cs)
            if (state == State.Roam && Time.time - since >= WayTime() + 0.1f) SettleAtDesk();
            if (state == State.Visit) TickVisit();
            if (state == State.Mourn && mopeUntil > 0f && Time.time >= mopeUntil) { Cheer(SpiderFavourite.Player); Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " is done waiting by the doors and cheers up."); }
            if (state == State.Aboard && SpiderFetch.OnProp) PutCarried(DropSpot());     // carried in (running back as the ship left): put down by its spot
            if (state == State.Fetch) TickFetch();

            if (state != State.None && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }
        }

        // host, every tick while not bound for a moon or on it: whatever it was doing, it stays with the ship
        private static void LeaveWithTheShip()
        {
            if (!flown) Plugin.Dbg("Jumping Spider: the stowaway leaves with the ship.");
            flown = true; openSince = 0f;
            if (state == State.Leaving) BackToCorner();     // caught half way out: back to its corner
            else if (state == State.Visit) { if (SpiderFetch.OnProp) PutCarried(DropSpot()); BackToCorner(); }   // visiting: it stays
            else if (state == State.ToDoor && prop != null) { hidden = false; WalkBackToDesk(); }   // waiting at the doorway: back under the desk
            else if (state == State.Entering && hidden) { state = State.Aboard; serial++; nextSend = 0f; }   // (the named one, in sight, finishes its hop)
        }

        // host, sitting aboard: dancing, and greeting whoever comes near
        private static void TickAtDesk(StartOfRound s)
        {
            if (Sulking)
            {
                if (dance != SpiderDancing.None) EndDance();
                greetUntil = 0f;
            }
            else TickDance();
            if (dance != SpiderDancing.None) greetUntil = 0f;
            bool want = Time.time < greetUntil;
            if (!want && !hidden && !Sulking && dance == SpiderDancing.None && Time.time >= greetReady && prop != null && (SpiderFavourite.Near(prop.transform.position, 6f) != null || Near(3.5f) != null)) { greetUntil = Time.time + 7f; greetReady = Time.time + 45f; want = true; }
            if (want != greet) { greet = want; nextSend = 0f; if (greet) GreetAtDoor(s); }
        }

        // host, every tick: bound for a moon, to the doorway, and out once the doors have been open a while
        private static void TickWayOut(StartOfRound s)
        {
            // a new moon (not the Company, where nothing lives): as soon as it starts loading, it goes to the doorway and waits there, so it is
            // ready before the ship lands (off round the ship or up on a wall: it comes straight from there)
            if ((state == State.Aboard || state == State.Roam || state == State.Perch)
                && flown && !hidden && Arriving(s) && s.currentLevel != null && (s.currentLevel.spawnEnemiesAndScrap || CompanyNav.Ready))
            {
                if (StowWeather.StaysAboard(s))
                {
                    openSince = 0f;                                                      // a storm outside: it stays in (JumpingSpiderWeather.cs)
                    if (s.shipHasLanded) SpiderSulk.Wanted();                            // kept in too long, it sulks (JumpingSpiderSulk.cs)
                }
                else if (Time.time >= openSince) ToTheDoor();
            }
            else if (state == State.Aboard) openSince = 0f;
            if (state == State.Aboard && !Arriving(s)) SpiderSulk.Missed();             // wanted out this landing and never got out
            // at the doorway: the doors open a while, time to get out
            if (state == State.ToDoor && Time.time - since >= WayTime())
            {
                if (Open(s)) { if (openSince <= 0f) openSince = Time.time; else if (Time.time - openSince >= LeaveAfter) Leave(); }
                else openSince = 0f;
            }
        }

        // host: a visit: puts down what it brought, and is a creature again at the end of the way
        private static void TickVisit()
        {
            if (!visitDropped && pts.Length > 4 && Time.time - since >= LegTime(0) + LegTime(1) + LegTime(2) + 0.3f) { visitDropped = true; if (SpiderFetch.OnProp) PutCarried(SpiderFetch.Item.transform.position); if (DenCarry.OnProp) DenCarry.Deliver(); }   // straight down from its mouth, in front of it
            if (Time.time - since >= WayTime() + 0.1f) Arrive();
        }

        // host: across the floor and back
        private static void TickFetch()
        {
            int cheer = pts.Length > 1 && AtDenMouth(pts[1]) ? 2 : 1;                                             // (one later when he steps out of the den first)
            if (greet && !entrance && arcs.Length > cheer && arcs[cheer] < 0f && Time.time - since >= LegTime(0) + LegTime(cheer) + (cheer > 1 ? LegTime(1) : 0f)) { greet = false; greetUntil = 0f; nextSend = 0f; }   // cheered: done greeting, it walks home (a big entrance times its own greeting: EntranceTick)
            if (fetchDone != null && Time.time - since >= UntilStand())
            {
                Action got = fetchDone; fetchDone = null;
                try { got(); } catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the stowaway's fetch failed (" + e.Message + ")"); }
            }
            if (Time.time - since >= WayTime() + 0.1f) { fetchDone = null; SettleAtDesk(); }
        }

        // host: the stowaway rears up at something that has come aboard (TarantulaAI.Board.cs). False: it is not there to.
        private static float rearUntil;
        internal static bool RearUp()
        {
            if (!SpiderPet.Named || state == State.None || state == State.Ride || state == State.Entering || state == State.Leaving || prop == null || hidden) return false;
            rearUntil = Time.time + 2.5f; greet = false; greetUntil = 0f;
            dance = SpiderDancing.Threat; danceFrom = Time.time; nextSend = 0f;
            return true;
        }

        // host: the same dances aboard: with somebody dancing in the ship near it, and to a boombox playing in the ship
        private static void TickDance()
        {
            if (prop == null || hidden) return;
            Vector3 at = prop.transform.position;
            PlayerControllerB fav = SpiderFavourite.Player;
            bool favHere = IsAboard(fav);
            if (favHere && !favWas && Time.time - favGone >= CourtAwayMin) { courtAt = Time.time; courtFailed = 0; }
            if (!favHere && favWas) favGone = Time.time;
            favWas = favHere;
            if (dance == SpiderDancing.None && favHere && courtAt > 0f)
            {
                if (Time.time - courtAt > CourtWindow) courtAt = 0f;
                else if (Time.time >= courtAt && Time.time >= courtReadyAt && Time.time >= danceReadyAt && !Sulking && Vector3.Distance(fav.transform.position, at) < CourtReach)
                {
                    if (WalkOutToCourt(fav)) { courtAt = 0f; courtReadyAt = Time.time + JumpingSpiderAI.DanceCooldown; }   // (JumpingSpiderCourtWalk.cs)
                    else CourtLater("the ship is on its way down, or there is no open spot beside them that he can walk to");
                    return;
                }
            }
            if (dance == SpiderDancing.None) { LookForDance(at); return; }
            bool on; float length;
            if (dance == SpiderDancing.Court)
            {
                on = IsAboard(dancer);
                length = JumpingSpiderAI.CourtSeconds;
            }
            else if (dance == SpiderDancing.Partner)
            {
                on = SpiderDancing.Dancing(dancer) && Vector3.Distance(dancer.transform.position, at) < DanceReach + 2f;
                length = JumpingSpiderAI.DanceSeconds;
            }
            else
            {
                on = jamBox != null && jamBox.isPlayingMusic && InShip(jamBox.transform.position);
                length = JumpingSpiderAI.JamSeconds;
            }
            danceMissing = on ? 0f : danceMissing + Time.deltaTime;
            if (danceMissing < 1.2f && Time.time - danceFrom < length) return;
            DropDance(); nextSend = 0f; greetReady = Mathf.Max(greetReady, Time.time + 10f);
            Plugin.Dbg("Jumping Spider: the stowaway is done dancing.");
        }

        // host, not dancing: somebody dancing near it (watched a moment first), otherwise a boombox playing in the ship
        private static void LookForDance(Vector3 at)
        {
            PlayerControllerB p = Time.time >= danceReadyAt ? DancerNear(at) : null;
            if (p != null)
            {
                if (seenDancing <= 0f) seenDancing = Time.time;
                else if (Time.time - seenDancing >= 0.6f)
                {
                    dancer = p; danceReadyAt = Time.time + JumpingSpiderAI.DanceCooldown; StartDance(SpiderDancing.Partner);
                    Plugin.Dbg("Jumping Spider: the stowaway dances with " + p.playerUsername + ".");
                }
                return;
            }
            seenDancing = 0f;
            if (Time.time < jamReadyAt) return;
            BoomboxItem b = SpiderDancing.Music(at, JumpingSpiderAI.JamRange);
            if (b == null || !InShip(b.transform.position)) return;
            jamBox = b; jamReadyAt = Time.time + JumpingSpiderAI.DanceCooldown; StartDance(SpiderDancing.Jam);
            Plugin.Dbg("Jumping Spider: the stowaway dances to the boombox.");
        }

        private static void DropDance() { dance = SpiderDancing.None; dancer = null; jamBox = null; }
        private static void EndDance() { dance = SpiderDancing.None; nextSend = 0f; }   // stops, and the others are told at once

        private static void StartDance(byte kind) { dance = kind; danceFrom = Time.time; seenDancing = 0f; danceMissing = 0f; greet = false; nextSend = 0f; }

        private static bool IsAboard(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInHangarShipRoom; }

        private static bool InShip(Vector3 at) { return StartOfRound.Instance.shipInnerRoomBounds.bounds.Contains(at); }

        private static PlayerControllerB DancerNear(Vector3 at)
        {
            PlayerControllerB best = null; float bd = DanceReach;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!SpiderDancing.Dancing(p) || !p.isInHangarShipRoom || SpiderGrudge.Against(p)) continue;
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
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || prop == null || SpiderGrudge.Against(p)) continue;
                float d = Vector3.Distance(p.transform.position, prop.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // bound for a moon: from wherever he is aboard across to the doorway (a leap if he is up on a wall). Only the ship is needed for this:
        // there is no ground outside yet while the level loads
        private static void ToTheDoor()
        {
            Vector3 door = DoorOutside();
            if (prop == null || door == Vector3.zero) { openSince = Time.time + 1f; return; }
            bool leap = state == State.Perch;
            greet = false; openSince = 0f;
            SetPath(State.ToDoor, new[] { prop.transform.position, DoorIn(door) }, new[] { leap ? 0.6f : 0f });
            Plugin.Dbg("Jumping Spider: bound for a moon, the stowaway " + (leap ? "leaps" : "walks") + " to the doorway.");
        }

        // the doors are open: out on to the catwalk, and over the back railing to the ground
        internal static void Leave()
        {
            Vector3 doorIn, catwalk, ground, rail; float top;
            if (!Route(out doorIn, out catwalk, out ground, out rail, out top)) { openSince = Time.time; Plugin.Dbg("Jumping Spider: the stowaway found no ground outside yet."); return; }
            outsideAt = ground;
            greet = false;
            Vector3 from = state == State.ToDoor ? Ship.TransformPoint(c) : doorIn;
            SetPath(State.Leaving, new[] { from, catwalk, ground }, new[] { 0f, ArcOver(catwalk, ground, rail, top) });
            Plugin.Dbg("Jumping Spider: the stowaway walks out on to the catwalk and jumps the railing.");
        }

        private static void Arrive()
        {
            Clear("it got off");
            boardReadyAt = Time.time + Reboard;
            Vector3 face = outsideAt - StartOfRound.Instance.middleOfShipNode.position;
            JumpingSpiderAI spider = null;
            try { spider = JumpingSpiderEntity.SpawnArrival(outsideAt, Quaternion.LookRotation(new Vector3(face.x, 0f, face.z)).eulerAngles.y); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the stowaway could not be put on the moon (" + e.Message + ")"); }
            if (spider == null)
            {
                // no creature to carry the name: the named one stays aboard (until the next moon) rather than being lost
                if (SpiderPet.Named) { PutAboard(); flown = false; SpiderSulk.Wanted(); Plugin.Log.LogWarning("Jumping Spider: " + SpiderPet.Name + " could not get off, it stays aboard."); }
                return;
            }
            SpiderPet.Adopt(spider);
            SpiderSulk.GotOut();
            StowWeather.GotOff(spider);                           // remembered, so a storm later in the day calls it home
        }

        // ---- telling the others ----
        // Message: state, serial, points, a, b, c, seconds since the hop started, greet, hidden, dance, seconds into the dance, rider,
        // pet name, pet id, path length, the path's points, each leg's arc, perch normal, perch heading, trip kind, who it peeks at. OnMessage reads in exactly this
        // order. Everything from the pet name on is read only if it is there, so a joiner can still read an older host's shorter message.
        // Times go as "seconds since" so each game rebuilds them on its own clock.
        private static void Send()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(320, Unity.Collections.Allocator.Temp, 4096))
                {
                    w.WriteValueSafe((byte)state); w.WriteValueSafe(serial); w.WriteValueSafe(points);
                    w.WriteValueSafe(a); w.WriteValueSafe(b); w.WriteValueSafe(c); w.WriteValueSafe(Time.time - since); w.WriteValueSafe(greet); w.WriteValueSafe(hidden);
                    w.WriteValueSafe(dance); w.WriteValueSafe(dance != SpiderDancing.None ? Time.time - danceFrom : 0f);
                    w.WriteValueSafe(rider);
                    w.WriteValueSafe(SpiderPet.Name); w.WriteValueSafe(SpiderPet.PetId);
                    w.WriteValueSafe((byte)pts.Length); foreach (Vector3 v in pts) w.WriteValueSafe(v); foreach (float f in arcs) w.WriteValueSafe(f);
                    w.WriteValueSafe(perchN); w.WriteValueSafe(spinTo);
                    w.WriteValueSafe(roamKind); w.WriteValueSafe(roamWho);
                    w.WriteValueSafe((byte)SpiderLook.Crew);                                   // its colouring (JumpingSpiderColours.cs)
                    w.WriteValueSafe(warnId);                                                  // (JumpingSpiderWarn.cs)
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider stowaway message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                byte s, n; int count; Vector3 x, y, z; float gone_; bool g, h;
                reader.ReadValueSafe(out s); reader.ReadValueSafe(out n); reader.ReadValueSafe(out count);
                reader.ReadValueSafe(out x); reader.ReadValueSafe(out y); reader.ReadValueSafe(out z); reader.ReadValueSafe(out gone_); reader.ReadValueSafe(out g); reader.ReadValueSafe(out h);
                byte kind; float into; reader.ReadValueSafe(out kind); reader.ReadValueSafe(out into);
                byte on; reader.ReadValueSafe(out on);
                string pn = ""; ulong pid = SpiderPet.None;
                Vector3[] way = null; float[] wayArcs = null;
                if (reader.Position < reader.Length)
                {
                    reader.ReadValueSafe(out pn); reader.ReadValueSafe(out pid);
                    byte wn; reader.ReadValueSafe(out wn);
                    way = new Vector3[Mathf.Clamp(wn, 1, MaxPoints)]; for (int k = 0; k < way.Length; k++) reader.ReadValueSafe(out way[k]);
                    wayArcs = new float[way.Length - 1]; for (int k = 0; k < wayArcs.Length; k++) reader.ReadValueSafe(out wayArcs[k]);
                    if (reader.Position < reader.Length) reader.ReadValueSafe(out perchN);
                    if (reader.Position < reader.Length) reader.ReadValueSafe(out spinTo);
                    if (reader.Position < reader.Length) { reader.ReadValueSafe(out roamKind); reader.ReadValueSafe(out roamWho); }
                    if (reader.Position < reader.Length) { byte lk; reader.ReadValueSafe(out lk); SpiderLook.Heard(lk); }
                    if (reader.Position < reader.Length) reader.ReadValueSafe(out warnId);
                }
                SpiderPet.Heard(pn, pid);
                if (kind != dance) { dance = kind; danceFrom = Time.time - into; }
                owner = StartOfRound.Instance;
                if (n != serial || state == State.None) since = Time.time - gone_;
                if (hidden && !h && (State)s != State.None) revealFrom = Time.time;
                state = (State)s; serial = n; points = Mathf.Clamp(count, 1, 3); a = x; b = y; c = z; greet = g; hidden = h; rider = on;
                if (way != null) { pts = way; arcs = wayArcs; points = way.Length; }
                else
                {
                    if (points >= 3) pts = new[] { a, b, c };
                    else if (points == 2) pts = new[] { a, b };
                    else pts = new[] { a };
                    arcs = new float[pts.Length - 1]; for (int k = 0; k < arcs.Length; k++) arcs[k] = 0.6f;
                }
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
            if (cloaking) { DrawCloak(); return; }
            if (state == State.Ride) { DrawRide(ship); return; }

            bool moving = state == State.Entering || state == State.Leaving || state == State.ToDoor || state == State.Fetch || state == State.Perch || state == State.Visit || state == State.Mourn || state == State.Roam;
            bool hopping = false, outside = false; float airT = 0f; Vector3 look;
            float into = 1f; int leg = -1; Vector3 cornerAt = Corner();
            if (moving && pts.Length > 1 && Time.time - since < WayTime()) look = PlaceOnTheWay(ship, cornerAt, out leg, out into, out hopping, out airT);
            else look = PlaceAtTheEnd(ship, out outside);
            // up in the hammock he faces into the room; spinning it, he faces the corner (JumpingSpiderHammock.cs)
            bool abed = !hopping && SpiderHammock.IsNest(prop.transform.localPosition);
            if (abed)
            {
                PlayerControllerB wronged = Sulking ? CrossNear(8f) : null;
                look = wronged != null ? prop.transform.localPosition - ship.InverseTransformPoint(wronged.transform.position) : SpiderHammock.Out;
            }
            else if (state == State.Roam && roamKind == RoamSpin && leg >= 0 && arcs[leg] < 0f) look = -SpiderHammock.Out;
            // at the den's mouth he turns round and backs in (JumpingSpiderHammock.cs)
            if (SpiderHammock.Den && leg >= 0 && pts.Length > 1 && AtDenMouth(pts[leg]))
            {
                if (arcs[leg] < 0f)
                {
                    look = Vector3.left;                                                                   // turning round
                    PlayerControllerB hello = state == State.Roam && roamKind == RoamDoorstep ? SpiderFavourite.Near(prop.transform.position, 6f) ?? Near(4.5f) : null;
                    if (hello != null) look = ship.InverseTransformPoint(hello.transform.position) - prop.transform.localPosition;   // saying hello on the doorstep
                }
                else if ((pts[leg + 1] - cornerAt).sqrMagnitude < 0.01f) look = pts[leg] - cornerAt;      // backing in, rear first
            }
            PumaAI warned = StandingStill(leg) && CanWarn ? Warned : null;
            if (warned != null) look = ship.InverseTransformPoint(warned.transform.position) - prop.transform.localPosition;   // he turns to stare at it
            if (warned == null) RadarWatchLook(ship, leg, ref look);
            HeatDrag(ship, ref look);                                            // (JumpingSpiderBobHeat.cs)
            look.y = 0f;
            // settling in: smaller and lower as it goes under, back to itself on the way out
            float under = UnderDesk(leg, into, cornerAt);
            prop.transform.localScale = Vector3.one * Mathf.Lerp(1f, Size, under);
            bool napping = abed || (state == State.Roam && (roamKind == RoamNap || Basks) && leg >= 0 && arcs[leg] < 0f && !AtDenMouth(pts[leg]));
            bool chewing = Chewing(leg) && SpiderFetch.OnProp;   // eating a gift (JumpingSpiderGift.cs)
            if (life != null) life.Duck = napping ? Duck : Duck * under;
            if (look.sqrMagnitude > 0.001f)
            {
                float want = Quaternion.LookRotation(look).eulerAngles.y;
                // on the move (walking or hopping a leg) it turns fast enough not to slide sideways round a corner; still, it turns gently
                float turnRate = leg >= 0 && arcs[leg] >= 0f ? 480f : 120f;
                yaw = yawFresh ? want : Mathf.MoveTowardsAngle(yaw, want, turnRate * Time.deltaTime);
                yawFresh = false;
                prop.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            float wallW = TurnOnToWall(leg, into);
            drawn = serial;
            ScanText();

            if (life != null) PoseLife(leg, hopping, airT, abed, napping, chewing, wallW, warned);
            WarnDraw(leg);
            if (legs != null)
            {
                Vector3 food; if (FoodAt(out food)) legs.Food = legs.ModelPoint(food);
                legs.FlatFloor = FlatFloorHeight(outside, hopping);
                TickLegs();
            }
            if (life != null) life.Holding = SpiderFetch.OnProp && !chewing;
            SpiderFetch.Place();
            // back in orbit: it dissolves back in
            JumperModel.SetDissolve(skin, revealFrom > 0f ? Mathf.Clamp01((Time.time - revealFrom) / CloakIn) : 1f);
        }

        // partway along: moves the figure to where it is on this leg, and says which way it faces
        private static Vector3 PlaceOnTheWay(Transform ship, Vector3 cornerAt, out int leg, out float into, out bool hopping, out float airT)
        {
            leg = LegAt(Time.time - since, out into);
            Vector3 from = pts[leg], to = pts[leg + 1];
            hopping = arcs[leg] > 0f;
            // under the desk the hop stays low
            float arc = hopping && ((to - cornerAt).sqrMagnitude < 0.01f || (from - cornerAt).sqrMagnitude < 0.01f) ? Mathf.Min(arcs[leg], 0.15f) : arcs[leg];
            prop.transform.localPosition = Vector3.Lerp(from, to, into) + Vector3.up * (hopping ? Mathf.Sin(Mathf.PI * into) * arc : 0f);
            airT = hopping ? into : 0f;
            Vector3 look = to - from;
            if (arcs[leg] < 0f && new Vector2(look.x, look.z).sqrMagnitude > 1e-6f) look = new Vector3(look.x, 0f, look.z).normalized;   // a still leg a centimetre to one side: it faces that way (out of a window, over an edge)
            // standing by what it brought (waiting to be petted, or happy about it): it looks at whoever is near
            if (state == State.Visit && arcs[leg] < 0f)
            {
                PlayerControllerB p = Near(6f);
                if (p != null) look = ship.InverseTransformPoint(p.transform.position) - prop.transform.localPosition;
            }
            // off round the ship, stopped: peeking at the one it went to see (or looking at whoever is near); a nap: settled low, still
            if (state == State.Roam && arcs[leg] < 0f && roamKind != RoamNap && roamKind != RoamWindow && roamKind != RoamFeast && roamKind != RoamGrab && roamKind != RoamDrag && roamKind != RoamBask
                && !(roamKind == RoamWake && (from - cornerAt).sqrMagnitude < 0.01f))   // waking in the den he does not swing round to anybody (his rear went through it)
            {
                StartOfRound sr = StartOfRound.Instance;
                PlayerControllerB p = roamKind == RoamPeek && sr != null && roamWho < sr.allPlayerScripts.Length ? sr.allPlayerScripts[roamWho] : Near(roamKind == RoamLookout ? LookoutSee : 6f);   // at the upstairs edge it watches the crew further off
                if (p != null) look = ship.InverseTransformPoint(p.transform.position) - prop.transform.localPosition;
            }
            return look;
        }

        // the way is done (or there is none): on its last point, and which way it faces there
        private static Vector3 PlaceAtTheEnd(Transform ship, out bool outside)
        {
            Vector3 spot = pts[pts.Length - 1];
            prop.transform.localPosition = spot;
            outside = false;
            Vector3 look;
            if ((state == State.Leaving || state == State.Visit) && pts.Length > 1)
            {
                // landed outside, a moment before it becomes the creature: it stands where it came down, facing the way it jumped,
                // its feet on the ground there (not on the ship's floor, which would pull every leg up over its back)
                look = spot - pts[pts.Length - 2];
                outside = true;
            }
            else if (state == State.Mourn && pts.Length > 1)
            {
                // sad: sitting by the favourite's body, looking at it (or by the doors, looking out)
                Vector3 body;
                look = SpiderFavourite.BodyAt(out body, false) ? ship.InverseTransformPoint(body) - spot : spot - pts[pts.Length - 2];
            }
            else if (state == State.ToDoor)
            {
                // waiting at the doorway, facing out
                look = spot - pts[0];
            }
            else
            {
                // in its corner: facing into the room, turning (within reason) to whoever is nearest
                Vector3 mid = ship.InverseTransformPoint(StartOfRound.Instance.middleOfShipNode.position);
                look = mid - spot; look.y = 0f;
                PlayerControllerB cross = Sulking ? CrossNear(8f) : null;
                PlayerControllerB p = cross ?? SpiderFavourite.Near(prop.transform.position, 6f) ?? Near(4.5f);     // sulking first, then its favourite
                if (p != null)
                {
                    Vector3 to = ship.InverseTransformPoint(p.transform.position) - spot; to.y = 0f;
                    bool away = cross != null;          // turns its back on someone it is cross with
                    if (away) to = -to;
                    look = Vector3.RotateTowards(look.normalized, to.normalized, (away && !Denned ? SulkTurn : Turn) * Mathf.Deg2Rad, 0f);   // (no big turns in the den: his rear would go through it)
                }
            }
            return look;
        }

        // how far it is under the desk (0 to 1), for its size and how low it holds itself
        private static float UnderDesk(int leg, float into, Vector3 cornerAt)
        {
            float under = 0f;
            if (state == State.Aboard || (state == State.Roam && (roamKind == RoamNap || roamKind == RoamWake) && Array.TrueForAll(pts, p => (p - cornerAt).sqrMagnitude < 0.01f))) under = 1f;   // (a nap under the desk, and waking from it, never leave it)
            else if (pts.Length > 1)
            {
                bool endsUnder = (pts[pts.Length - 1] - cornerAt).sqrMagnitude < 0.01f, startsUnder = (pts[0] - cornerAt).sqrMagnitude < 0.01f;
                if (leg < 0) under = endsUnder ? 1f : 0f;
                else if (endsUnder && leg == pts.Length - 2) under = into;
                else if (startsUnder && leg == 0) under = 1f - into;
            }
            return under;
        }

        // on the wall or ceiling: turned on to it for the hold, and on the way there and back (says how far, 0 to 1)
        private static float TurnOnToWall(int leg, float into)
        {
            float wallW = 0f;
            if (state == State.Perch && pts.Length >= 4)
            {
                int hold = Array.FindIndex(arcs, x => x < 0f);               // the leg it holds on (after the walk to below the spot, if any)
                if (hold >= 0 && leg >= 0)
                {
                    if (leg == hold) wallW = 1f;
                    else if (leg == hold - 1) wallW = Mathf.Clamp01(into * 2.2f - 0.8f);
                    else if (leg == hold + 1) wallW = Mathf.Clamp01(1.4f - into * 2.2f);
                }
                Vector3 f = WallForward();
                if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(Vector3.forward, perchN);
                spin = Mathf.MoveTowardsAngle(spin, spinTo, 90f * Time.deltaTime);
                Quaternion onIt = Quaternion.AngleAxis(spin, perchN) * Quaternion.LookRotation(f.normalized, perchN);
                prop.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, yaw, 0f), onIt, wallW);
            }
            return wallW;
        }

        // what the body does this frame
        private static void PoseLife(int leg, bool hopping, float airT, bool abed, bool napping, bool chewing, float wallW, PumaAI warned)
        {
            life.Perched = wallW > 0.5f; life.TrunkRadius = 30f; life.Sad = state == State.Mourn || RadarDroop(leg) || ((state == State.Aboard || abed) && Sulking);
            bool joy = Joyful(leg);
            bool loaf = (abed || (Denned && dance == SpiderDancing.None)) && !chewing && !joy;
            life.Eating = chewing; life.Joy = joy;
            life.Asleep = napping && !abed && !chewing;
            life.Tuck = life.Asleep;
            life.Stretch = state == State.Roam && roamKind == RoamWake && leg >= 0 && arcs[leg] < 0f && !AtDenMouth(pts[leg]);
            loaf = life.Asleep || (loaf && !life.Stretch);
            // under the upper bunk there is no room to stand: he stays folded low to stretch and to get off (JumpingSpiderNaps.cs)
            life.Low = !abed && state != State.Perch && (UnderBunk(prop.transform.position) || (hopping && Gathered(arcs[leg])));
            if (life.Low) { loaf = true; life.Duck = Duck; }
            life.Air = hopping && !life.Low; life.AirT = life.Air ? airT : 0f; life.Calm = true;
            if (wasUp && !hopping) downAt = Time.time;          // (kept by the frame, not worked out from the way: the next SetPath must not cut or repeat the dip)
            wasUp = hopping && !life.Low;
            if (Denned && !abed && loaf) life.Tuck = true;      // at rest in the den its legs are tucked in, as in a nap
            life.Greet = !hopping && !loaf && greet; life.Loaf = loaf; life.Threat = dance == SpiderDancing.Threat; life.LandedFor = !life.Low && Time.time - downAt <= SpiderLife.DipTime ? Time.time - downAt : -1f;
            life.Dance = (state == State.Aboard || state == State.Visit || state == State.Fetch) && dance != SpiderDancing.Threat ? dance : SpiderDancing.None; life.DanceFor = Time.time - danceFrom; life.Room = DanceRoom;
            if (warned != null) { life.Greet = false; life.Asleep = false; life.Tuck = false; life.Loaf = false; life.Duck = 0f; life.Dance = SpiderDancing.None; }
            TickLife();
        }

        // under the desk, or walking: the floor it is on (side rooms and other floors are not all at the desk's height)
        private static float? FlatFloorHeight(bool outside, bool hopping)
        {
            if (state == State.Perch || outside) return null;
            if (state == State.Aboard) return SpotY;
            if (!hopping || (life != null && life.Low)) return prop.transform.localPosition.y;
            return null;
        }

        // the dissolve away as it boards: where the creature was, riding on the player's head or on the ground by the doors
        private static void DrawCloak()
        {
            PlayerControllerB on = RiderPlayer(StartOfRound.Instance);
            bool riding = IsLiving(on);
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
            drawn = serial; yaw = prop.transform.localEulerAngles.y; yawFresh = false;
            if (life != null)
            {
                life.Latched = riding; life.On = on; life.OnBack = riding && MedicWebs.Crawling(on); life.Air = false; life.AirT = 0f; life.Calm = true; life.Greet = false; life.LandedFor = -1f;
                life.Dance = SpiderDancing.None; life.Duck = 0f; life.Tuck = false;
                TickLife();
            }
            if (legs != null)
            {
                legs.FlatFloor = null;
                legs.LatchGrip = riding && JumpingSpiderAI.GripPoints(on, legs.LatchFeet);
                TickLegs();
            }
            JumperModel.SetDissolve(skin, 1f - Mathf.Clamp01((Time.time - since) / CloakOut));
        }

        private static void TickLife()
        {
            try { life.Tick(); } catch (Exception e) { life = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's idle movement stopped (" + e.Message + ")"); }
        }

        private static void TickLegs()
        {
            try { legs.Tick(); } catch (Exception e) { legs = null; Plugin.Log.LogWarning("Jumping Spider: the stowaway's legs stopped (" + e.Message + ")"); }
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
                prop = g; drawn = (byte)(serial - 1); yawFresh = true;
                skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                JumperModel.Dress(skin, SpiderLook.CrewLook);                                  // (JumpingSpiderColours.cs)
                legs = new SpiderLegs(model.transform) { Carrier = ship };
                wearing = model.transform;
                MakeScanNode(g.transform);
                MakeTrigger(g.transform);
                life = new SpiderLife(model.transform, legs, 2UL) { Carrier = ship };
                return true;
            }
            catch (Exception e) { modelFailed = true; Plugin.Log.LogWarning("Jumping Spider: could not show the stowaway (" + e.Message + ")"); return false; }
        }

        private static void Remove()
        {
            if (prop != null) UnityEngine.Object.Destroy(prop);
            prop = null; propBody = null; legs = null; life = null; skin = null; scan = null; trigger = null;
        }

        // scanning it under the desk: its name, once it has one
        private static ScanNodeProperties scan;
        private static void MakeScanNode(Transform on)
        {
            try
            {
                GameObject n = new GameObject("ScanNode");
                n.layer = LayerMask.NameToLayer("ScanNode");
                n.transform.SetParent(on, false); n.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                BoxCollider c = n.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = Vector3.one * 0.6f;
                scan = n.AddComponent<ScanNodeProperties>();
                scan.nodeType = 0; scan.maxRange = 12; scan.minRange = 0; scan.requiresLineOfSight = false;
                ScanText();
            }
            catch (Exception e) { scan = null; Plugin.Log.LogWarning("Jumping Spider: no scan node on the stowaway (" + e.Message + ")"); }
        }

        private static void ScanText()
        {
            if (scan == null) return;
            scan.headerText = SpiderPet.Named ? SpiderPet.Name : "Jumping Spider";
            PlayerControllerB me = LocalPlayer();
            bool cross = SpiderPet.Named && SpiderGrudge.Against(me);   // this game's own player hit it
            if (cross) scan.subText = "Cross with you";
            else if (!SpiderPet.Named) scan.subText = "Stowaway";
            else if (SpiderFavourite.Has && SpiderFavourite.Who.Length > 0) scan.subText = "Favourite: " + SpiderFavourite.Who;
            else scan.subText = "The crew's jumping spider";
            if (trigger != null) UpdatePrompt(cross);
        }

        // what pressing E on it does just now, and what the prompt says
        private static void UpdatePrompt(bool cross)
        {
            bool pet = WantsPetting, sorry = cross && CanApologise;
            PlayerControllerB holder = LocalPlayer();
            string gift = holder != null && CanEat ? SpiderGift.GiftOf(holder.currentlyHeldObjectServer) : null;
            trigger.interactable = gift != null || sorry || (!cross && pet) || (!pet && CanName && state == State.Aboard);
            trigger.holdInteraction = gift == null && sorry; trigger.timeToHold = SorryHold;
            if (gift != null) trigger.hoverTip = "Give the " + gift + " to " + (SpiderPet.Named ? SpiderPet.Name : "the spider") + " : [E]";
            else if (sorry) trigger.hoverTip = "Apologise to " + SpiderPet.Name + " : [Hold E]";
            else if (pet) trigger.hoverTip = (state == State.Mourn ? "Comfort " : "Pet ") + SpiderPet.Name + " : [E]";
            else if (SpiderPet.Named) trigger.hoverTip = "Rename " + SpiderPet.Name + " : [E]";
            else trigger.hoverTip = "Name the spider : [E]";
            trigger.disabledHoverTip = cross && !sorry && gift == null ? SpiderPet.Name + " is cross with you" : "";
            DoorwayPrompt();
        }

        // walk up to it and press E to give it a name (SpiderPet.BeginNaming opens the chat box for it)
        private static InteractTrigger trigger;
        private static readonly Vector3 PromptAt = new Vector3(0f, 0.35f, 0.25f), PromptSize = new Vector3(0.9f, 0.7f, 1.1f);   // on him
        private static readonly Vector3 DoorwayAt = new Vector3(-0.48f, 0.4f, 0f), DoorwaySize = new Vector3(0.25f, 0.75f, 0.75f);   // on the den's way in, from his spot (ship's own, metres)
        private static void MakeTrigger(Transform on)
        {
            try
            {
                GameObject n = new GameObject("NameTrigger");
                n.layer = LayerMask.NameToLayer("InteractableObject"); n.tag = "InteractTrigger";
                n.transform.SetParent(on, false); n.transform.localPosition = PromptAt;
                BoxCollider c = n.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = PromptSize;
                InteractTrigger t = n.AddComponent<InteractTrigger>();
                StartMatchLever lever = UnityEngine.Object.FindObjectOfType<StartMatchLever>();
                if (lever != null && lever.triggerScript != null) t.hoverIcon = lever.triggerScript.hoverIcon;
                t.disabledHoverTip = ""; t.holdInteraction = false; t.interactCooldown = true; t.cooldownTime = 0.5f;
                t.oneHandedItemAllowed = true; t.twoHandedItemAllowed = true;
                t.onInteract = new InteractEvent(); t.onInteractEarly = new InteractEvent(); t.onInteractEarlyOtherClients = new InteractEvent();
                t.onStopInteract = new InteractEvent(); t.onCancelAnimation = new InteractEvent(); t.holdingInteractEvent = new InteractEventFloat();
                t.onInteract.AddListener(p => { if (SpiderGift.Offer(p)) return; if (WantsPetting || SpiderGrudge.Against(p)) PetPressed(); else SpiderPet.BeginNaming(); });
                trigger = t;
            }
            catch (Exception e) { trigger = null; Plugin.Log.LogWarning("Jumping Spider: no name prompt on the stowaway (" + e.Message + ")"); }
        }

        internal static string Report()
        {
            return "name=" + (SpiderPet.Named ? SpiderPet.Name : "-") + " pet=" + (SpiderPet.PetId == SpiderPet.None ? "-" : SpiderPet.PetId.ToString()) + " state=" + state + " flown=" + flown + " hidden=" + hidden + " greet=" + greet + " dance=" + dance + " prop=" + (prop != null ? "local " + prop.transform.localPosition.ToString("F2") + " world " + prop.transform.position.ToString("F2") : "none");
        }
    }

    // fired, or a save started afresh: the crew's ship is emptied
    [HarmonyLib.HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.ResetShip))]
    internal static class StowawayResetPatch
    {
        private static void Postfix() { Stowaway.Clear("the ship was reset"); SpiderPet.Reset(); }
    }

    // a new moon is loading (host): notes kept per jumper or tulip snake from the last moon are dropped (those creatures are gone)
    [HarmonyLib.HarmonyPatch(typeof(RoundManager), nameof(RoundManager.LoadNewLevel))]
    internal static class JumperMoonTidyPatch
    {
        private static void Postfix()
        {
            try { Stowaway.ForgetRolls(); StowWeather.ForgetWalks(); CompanionJumper.NewMoon(); JumpingSpiderAI.ForgetSnakes(); SpiderGift.NewMoon(); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: tidying for the new moon failed (" + e.Message + ")"); }
        }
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

        // host: the ship is going without waiting: drop whatever is in its mouth so it can board
        internal void Unburden()
        {
            if (held.Count > 0) { foreach (Held h in held) if (h.Prey != null) LetGo(h.Prey); held.Clear(); }
        }
    }
}
