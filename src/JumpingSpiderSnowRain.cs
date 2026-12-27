// Bob and the weather (Militus, 25 Dec 2026). On a snowy moon he shivers, folds up when he is still and climbs on to his player's
// shoulders (a ride a player starts stays on the head). In the rain he stops now and then to drink a droplet. Only Bob (the named jumping spider). Duty and danger come first.
// The host moves him (the usual head ride) and says which rides are cold ones (one flag at the end of the mood message); every game
// works the looks out from that and what it already knows (the moon, the weather, his mood, the server's clock). Log tag: [HTD-BOBSKY].
// How cold he is (Militus, 26 Dec 2026): the host keeps a level that builds while he is out in the snow and eases while he rides or is in.
// A little cold, a thrown toy wins over climbing on; colder, warmth wins; too cold, every game shows the crew a warning, he shivers hard
// and, with nobody to climb on, walks to the ship or into the facility, whichever is closer. If the level fills up first he curls up where
// he is until a crew member picks him up. The cold itself never hurts him.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine.AI;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit
        internal static float ColdClimbReach = 20f, ColdWalkMost = 10f, ColdRideMin = 60f, ColdRideMax = 120f, ColdRest = 45f;   // metres; seconds
        // Where he clings, from their right shoulder's bone (not the head, which is the camera on the rider's own game and a neck bone on
        // everyone else's): metres right, down and back, then degrees: nose up, turned to the right, his right side tipped down.
        internal static float ShoulderSide = -0.02f, ShoulderDown = 0.32f, ShoulderBack = 0.49f, ShoulderPitch = 5f, ShoulderTurn = 7f, ShoulderRoll = 22f;
        // and where each foot holds on, in metres right, up and ahead of that shoulder (pairs from the front; left legs first, on the air
        // tank, shoulder and upper back; then the right legs, down the upper arm and on the air tank). His shins are long: a foot on their
        // chest put the shin straight through the body, so no left foot reaches round the front. Fitted against a stand-in body (arm
        // down, arm raised, leaning); the knee directions that go with these are in SpiderLegs.ShoulderPoles.
        private static readonly Vector3[] ShoulderFeet =
        {
            new Vector3(-0.14f, -0.37f, -0.39f), new Vector3(0.04f, 0.15f, 0.07f), new Vector3(-0.55f, 0.14f, -0.07f), new Vector3(-0.14f, -0.25f, -0.35f),
            new Vector3(0.19f, -0.34f, 0.12f), new Vector3(0.17f, -0.14f, 0.04f), new Vector3(0.16f, -0.01f, 0f), new Vector3(-0.16f, -0.14f, -0.32f),
        };
        internal static float ShiverDegrees = 2f, HuddleLow = 0.1f;          // how hard he shivers; how much lower he folds (model units)
        internal static float DrinkEvery = 35f, DrinkFor = 4f, DrinkDip = 14f, DropSize = 0.07f;
        // how cold he is, 0 to 1. Seconds from warm to fully cold out in the snow, and from fully cold back to warm riding or indoors
        internal static float ChillOutSeconds = 180f, ChillRideSeconds = 60f, ChillInSeconds = 30f;
        internal static float ChillToyLimit = 0.5f, ChillWarn = 0.8f, HardShiverDegrees = 4.7f;   // from ChillToyLimit warmth beats the toy (90 s of snow); ChillWarn: 144 s
        internal const string ColdName = "HungToDry.BobCold", PickUpName = "HungToDry.BobPickUp";
        internal static float PickUpReach = 5f;                             // m

        private bool coldRide;                                               // host says, every game knows: he climbed on for the cold
        private bool coldStretched, coldWalking;                             // host
        private float coldNext, coldLook, needLook, walkSince, walkSeen;     // host
        private float huddleW; private Vector3 huddleLast;                   // each game
        private Transform droplet; private static Material water;            // each game
        private long drinkLogged = -1;
        private float chill, chillSendAt;                                    // host
        private bool tooCold, curled;                                        // host says, every game knows
        private bool warmingInside;                                          // host: went in to get warm, stays till he is
        private bool noShelter;                                              // host: said once that he cannot get to shelter
        private float coldHeld, warmLook;                                    // host
        private EntranceTeleport warmDoor; private Vector3 warmAt;           // host: where he is heading (no door: the ship)
        private bool loafing; private GameObject pickUp;                     // each game
        private FetchToyItem coldToy;                                        // host: the toy he last got off for (once is enough)

        internal bool ColdTooCold { get { return tooCold; } }               // for the one who tags along (CompanionCold.cs)
        internal bool ColdCurled { get { return curled; } }
        private bool WeatherMoods { get { return Plugin.JumpingSpiderWeatherMoods.Value && !isEnemyDead && SpiderPet.Is(this); } }
        private bool Cold { get { return WeatherMoods && TarantulaModel.ColdMoon(); } }

        // every game: out on the moon, not in the facility or the ship
        private bool OutInTheWeather()
        {
            StartOfRound s = StartOfRound.Instance;
            return s != null && s.shipHasLanded && !InFacilityOnFoot && !s.shipInnerRoomBounds.bounds.Contains(transform.position);
        }

        // ---- warmth ----
        // Anything that warms him answers here, asked by the host every frame with where Bob is. To add one (once, at start up):
        //     JumpingSpiderAI.HeatSources.Add(pos => <is pos close enough to my heat?>);
        internal static float ChillHeatSeconds = 8f;                         // from fully cold back to warm beside a heat source
        internal static readonly List<Func<Vector3, bool>> HeatSources = new List<Func<Vector3, bool>>();

        internal static bool IsNearHeat(Vector3 pos)
        {
            if (DryerOn(pos)) return true;
            foreach (Func<Vector3, bool> near in HeatSources)
            {
                try { if (near(pos)) return true; }                          // (a source that fails must not stop the cold level)
                catch (Exception e) { CaughtLog.Once(e); }
            }
            return false;
        }

        // ---- the hairdryer ----
        // It has no "switched on": each press plays one burst, and the game tells the host of a joiner's press too. So a press counts
        // as that many seconds of warm air from whoever holds it, at what they are looking at.
        internal static float BlowSeconds = 2f, DryerReach = 3.5f, DryerCone = 35f;   // s; m from their eyes; degrees off where they look
        private static readonly Dictionary<GrabbableObject, float> blowing = new Dictionary<GrabbableObject, float>();   // host: until when

        internal static void Blow(GrabbableObject dryer)
        {
            if (!Net.IsHost || dryer == null || dryer.itemProperties == null || dryer.itemProperties.itemName != "Hairdryer") return;
            blowing[dryer] = Time.time + BlowSeconds;
            Plugin.Dbg("[HTD-BOBSKY] cold: hairdryer blowing.");
        }

        private static bool DryerOn(Vector3 pos)
        {
            foreach (KeyValuePair<GrabbableObject, float> b in blowing)
            {
                GrabbableObject g = b.Key;
                if (g == null || Time.time >= b.Value || !g.isHeld || g.isPocketed || g.playerHeldBy == null || g.playerHeldBy.gameplayCamera == null) continue;
                Transform eyes = g.playerHeldBy.gameplayCamera.transform;
                Vector3 at = pos + Vector3.up * 0.2f, to = at - eyes.position;
                if (to.magnitude <= DryerReach && Vector3.Angle(eyes.forward, to) <= DryerCone
                    && !Physics.Linecast(eyes.position, at, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        // Every frame. The warning starts at ChillWarn and is armed again once he is back under ChillToyLimit.
        private void ChillTick()
        {
            float seconds = -ChillInSeconds;
            if (Cold && (mood == Mood.Mount || mood == Mood.Latch)) seconds = -ChillRideSeconds;
            else if (Cold && OutInTheWeather()) seconds = ChillOutSeconds;
            if (IsNearHeat(transform.position)) seconds = -ChillHeatSeconds;
            chill = Mathf.Clamp01(chill + Time.deltaTime / seconds);
            // (not once the ship is going: the flag is what stops LeftInFacility leaving him behind before he has made it aboard)
            if (warmingInside && ((chill <= 0f && !StartOfRound.Instance.shipIsLeaving) || isOutside)) warmingInside = false;
            bool now = WeatherMoods && chill >= (tooCold ? ChillToyLimit : ChillWarn);
            // the toy he got off for is forgotten once it is picked up (or delivered): thrown again, it gets him off again
            if (coldToy != null && !FetchToy.Thrown.Contains(coldToy)) coldToy = null;
            // warming or curled up he is not on his way to any door: the catch-up clock (JumpingSpiderDoorFollow.cs) starts afresh after
            if (warmingInside || curled) doorSince = Time.time;
            // curled up only while he is left to it: the ship leaving (he runs for it as ever), a grab or a leap ends it
            bool down = now && Cold && mood == Mood.Calm && !Recalled && !stowed && OutInTheWeather() && (curled || (chill >= 1f && Time.time - coldHeld < 0.25f));
            if (now != tooCold || down != curled)
            {
                string what;
                if (down) what = "curls up where he is";
                else if (curled) what = "uncurls";
                else what = now ? "is too cold" : "has warmed up";
                Plugin.Dbg("[HTD-BOBSKY] cold: Bob " + what + " (level " + chill.ToString("0.00") + ").");
                chillSendAt = 0f;
                ColdState(now, down);
            }
            else if (!tooCold) return;
            if (Time.time < chillSendAt) return;                             // sent on a change, and again while too cold for whoever missed it
            chillSendAt = Time.time + 2f;
            SendCold();
        }

        private void SendCold()
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(tooCold); w.WriteValueSafe(curled);
                    nm.CustomMessagingManager.SendNamedMessageToAll(ColdName, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        internal static void OnCold(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (sender != NetworkManager.ServerClientId) return;
                ulong id; bool cold, down; reader.ReadValueSafe(out id); reader.ReadValueSafe(out cold); reader.ReadValueSafe(out down);
                JumpingSpiderAI a = Find(id);
                if (a != null && !a.IsOwner) a.ColdState(cold, down);
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // every game: the warning, once each time he gets too cold
        private void ColdState(bool cold, bool down)
        {
            bool warn = cold && !tooCold;
            tooCold = cold; curled = down;
            if (!warn) return;
            Plugin.Dbg("[HTD-BOBSKY] cold: warning shown to the crew.");
            if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip(SpiderPet.Name + " is getting too cold", "He is shivering hard out in the snow.", true);
        }

        // ---- curled up, and being picked up ----
        // every game: "pick up" on a curled Bob (E), and nothing once he is up
        private void PickUpPrompt()
        {
            if (curled == (pickUp != null)) return;
            if (!curled) { Destroy(pickUp); pickUp = null; return; }
            pickUp = new GameObject("HungToDry_PickUpBob");
            pickUp.layer = LayerMask.NameToLayer("InteractableObject"); pickUp.tag = "InteractTrigger";
            pickUp.transform.SetParent(transform, false); pickUp.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            BoxCollider c = pickUp.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = new Vector3(1f, 0.8f, 1.2f);
            InteractTrigger t = pickUp.AddComponent<InteractTrigger>();
            StartMatchLever lever = FindObjectOfType<StartMatchLever>();
            if (lever != null && lever.triggerScript != null) t.hoverIcon = lever.triggerScript.hoverIcon;
            t.hoverTip = "Pick up " + SpiderPet.Name + " : [E]"; t.disabledHoverTip = ""; t.interactable = true; t.holdInteraction = false;
            t.interactCooldown = true; t.cooldownTime = 0.5f; t.oneHandedItemAllowed = true; t.twoHandedItemAllowed = true;
            t.onInteract = new InteractEvent(); t.onInteractEarly = new InteractEvent(); t.onInteractEarlyOtherClients = new InteractEvent();
            t.onStopInteract = new InteractEvent(); t.onCancelAnimation = new InteractEvent(); t.holdingInteractEvent = new InteractEventFloat();
            t.onInteract.AddListener(AskPickUp);
        }

        private void AskPickUp(PlayerControllerB p)
        {
            try
            {
                if (IsOwner) { PickUp(p); return; }
                using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId);
                    NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(PickUpName, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // host: why "pick up" did nothing, on that player's screen (a joiner's goes back under the same message name)
        private static void TellRefused(PlayerControllerB p, string why)
        {
            try
            {
                if (p == GameNetworkManager.Instance.localPlayerController) { ShowRefused(why); return; }
                using (FastBufferWriter w = new FastBufferWriter(256, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(why);
                    NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(PickUpName, p.actualClientId, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        private static void ShowRefused(string why)
        {
            if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Can't pick up " + SpiderPet.Name, why);
        }

        internal static void OnPickUp(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost)                                             // a joiner: the host's answer, why not
                {
                    if (sender != NetworkManager.ServerClientId) return;
                    string why; reader.ReadValueSafe(out why);
                    ShowRefused(why);
                    return;
                }
                ulong id; reader.ReadValueSafe(out id);
                JumpingSpiderAI a = Find(id);
                if (a == null) return;
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (p != null && p.actualClientId == sender && p.isPlayerControlled) { a.PickUp(p); return; }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // host: up on to their shoulder, as a ride for the cold
        private void PickUp(PlayerControllerB p)
        {
            if (!curled || p == null) return;
            string no = null, told = null;                                  // for the log; on their screen
            if (!Fair(p))                                                   // the same people he would climb on to
            {
                no = "they are not out on the moon (aboard, inside, down or wrapped)";
                told = "You need to be out on the moon and on your feet.";
            }
            else if (p.inVehicleAnimation) { no = "they are busy"; told = "You are busy."; }
            else if (ReportsCrawling(p) || MedicWebs.Crawling(p)) { no = "they are crawling"; told = "You cannot while crawling."; }
            else if (Ridden(p)) { no = "they already have a spider aboard"; told = "You already have a spider aboard."; }
            else if (agent == null || !agent.enabled || !agent.isOnNavMesh) { no = "he cannot move from here"; told = "He cannot move from there."; }
            else if (Vector3.Distance(p.transform.position, transform.position) > PickUpReach) { no = "they are too far off"; told = "You are too far away."; }
            if (no != null)
            {
                Plugin.Dbg("[HTD-BOBSKY] cold: " + p.playerUsername + " cannot pick Bob up: " + no + ".");
                TellRefused(p, told);
                return;
            }
            Plugin.Dbg("[HTD-BOBSKY] cold: " + p.playerUsername + " picks Bob up (level " + chill.ToString("0.00") + ").");
            ColdState(tooCold, false); chillSendAt = 0f; SendCold();
            hornDeaf = SpiderHorn.Sounding;
            StartLatch(p);
            coldRide = true; coldStretched = false;
            SendMood();
        }

        // From AttackUpdate, after he has got out of danger's way. True: curled up, he does nothing else.
        private bool CurlUpdate()
        {
            if (!curled) return false;
            CurlHold();
            return true;
        }

        // stand where he is, and the AI interval leaves him there
        private void CurlHold()
        {
            HaltAgent();
            moveTowardsDestination = false; movingTowardsTargetPlayer = false; watching = null;
            coldHeld = Time.time;
        }

        // drop the path he is on and stop dead
        private void HaltAgent()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) { if (agent.hasPath) agent.ResetPath(); agent.velocity = Vector3.zero; }
        }

        // ---- too cold: to the ship or into the facility ----
        // From SnowRainUpdate, when there is nobody to climb on. True: he is on his way (or has got there).
        private bool Shelter()
        {
            if (Time.time >= warmLook) { warmLook = Time.time + 2f; PickWarm(); }
            if (warmAt == Vector3.zero) return false;
            Vector3 to = warmAt - transform.position;
            if (warmDoor != null)
            {
                if (AtDoor(warmDoor) && Time.time >= doorRetry)
                {
                    warmingInside = FollowCross(warmDoor); warmLook = 0f;
                    if (!warmingInside)
                    {
                        doorRetry = Time.time + 20f;                            // (no way through: the ship for now, if it can be reached)
                        Plugin.Dbg("[HTD-BOBSKY] cold: a door stops Bob getting in to warm, he tries elsewhere.");
                    }
                    return true;
                }
            }
            else if (new Vector2(to.x, to.z).magnitude < SpiderPet.BoardRange && Mathf.Abs(to.y) < 2f && Stowaway.DoorsOpen && Stowaway.CanTakeBack)
            {
                Unburden();                                                 // (whatever is in his mouth is let go, as when he runs home)
                Stowaway.HopIn(this, Stowaway.DoorOutside());
                return true;
            }
            agent.speed = WalkSpeed; SetDestinationToPosition(warmAt, false); moveTowardsDestination = true; watching = null; nextMove = Time.time + 2f;
            return true;
        }

        // for the log: what ruled out each place PickWarm looks at
        private string WhyNoShelter()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return "he is off the walkable ground";
            string ship = "no whole path to it";
            if (!Stowaway.DoorsOpen) ship = "doors closed";
            else if (!Stowaway.CanTakeBack) ship = "cannot take him back";
            string facility = "no whole path to an outside door";
            if (SpiderFollowIn.On == null || !SpiderFollowIn.On.Value) facility = "PetFollowsIntoFacility is off";
            else if (Time.time < doorRetry) facility = "a door stopped him, trying again shortly";
            return "ship: " + ship + "; facility: " + facility;
        }

        // whichever is the shorter walk on the nav mesh: the ship (doors open) or one of the facility's outside doors
        private void PickWarm()
        {
            float best = float.MaxValue, d;
            warmDoor = null; warmAt = Vector3.zero;
            if (Stowaway.DoorsOpen && Stowaway.CanTakeBack)
            {
                Vector3 home = Stowaway.HomeSpot();
                if (home != Vector3.zero && Walk(home, out d)) { best = d; warmAt = home; }
            }
            if (SpiderFollowIn.On != null && SpiderFollowIn.On.Value)
                foreach (EntranceTeleport e in DoorCrossing.Doors())
                {
                    if (e != null && e.isEntranceToBuilding && e.entrancePoint != null && Time.time >= doorRetry && Walk(e.entrancePoint.position, out d) && d < best)
                    {
                        best = d; warmDoor = e; warmAt = e.entrancePoint.position;
                    }
                }
        }

        // the length of the way there, if there is a whole one (to the ground under a door that stands on a platform, too)
        private bool Walk(Vector3 to, out float length)
        {
            length = 0f;
            NavMeshHit hit;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.SamplePosition(to, out hit, 3f, agent.areaMask) || !NavMesh.CalculatePath(transform.position, hit.position, agent.areaMask, path)
                || path.status != NavMeshPathStatus.PathComplete) return false;
            Vector3[] c = path.corners;
            for (int i = 1; i < c.Length; i++) length += Vector3.Distance(c[i - 1], c[i]);
            return true;
        }

        // host, from the AI interval: nothing calmer takes his steps off him while he is making for shelter or curled up
        private bool ColdInterval()
        {
            if (!tooCold || mood != Mood.Calm || Time.time - coldHeld > 0.25f) return false;
            base.DoAIInterval();
            return true;
        }

        // cold enough that warmth comes before a thrown toy, and there is somebody to climb on to right now
        private bool WarmthFirst()
        {
            return chill >= ChillToyLimit && Cold && Plugin.JumpingSpiderLatch.Value && isOutside && held.Count == 0 && Time.time >= coldNext
                && !NeededElsewhere() && ColdFriend() != null;
        }

        // a thrown toy lying within his reach
        private FetchToyItem ToyWaiting()
        {
            foreach (FetchToyItem toy in FetchToy.Thrown)
                if (toy != null && toy.thrownBy != null && toy.thrownBy.isPlayerControlled && !toy.thrownBy.isPlayerDead && ToyLying(toy)
                    && Flat(transform.position, toy.transform.position) <= SpiderFetch.ToyRange) return toy;
            return null;
        }

        // ---- host ----
        // From AttackUpdate, after every duty has had its turn. True: he is walking over to climb on, or drinking.
        private bool SnowRainUpdate()
        {
            if (mood == Mood.Ready || mood == Mood.Mount || mood == Mood.Latch) { if (coldRide) ColdRide(); return false; }
            if (coldRide) EndColdRide();                                                // that ride is over, however it ended
            if (mood != Mood.Calm || Jumping || stunNormalizedTimer > 0f || Time.time < fleeUntil || !WeatherMoods || LightGameOn) return false;
            float u;
            if (Drinking(out u))
            {
                if (LookForSnakes() || LookForThreat()) return true;                    // the crew first
                HaltAgent();
                moveTowardsDestination = false; watching = null; nextMove = Time.time + 1f;
                return true;
            }
            if (!Cold) return false;
            if (ColdClimb()) return true;
            if (!tooCold) { noShelter = false; return false; }
            if (IsNearHeat(transform.position)) { CurlHold(); return true; }            // somebody is warming him: he stays put
            if (LookForSnakes() || LookForThreat()) return true;                        // the crew first
            bool sheltering = isOutside && agent != null && agent.enabled && agent.isOnNavMesh && Shelter();
            if (isOutside && !sheltering && !noShelter)
                Plugin.Dbg("[HTD-BOBSKY] cold: Bob has no way to reach shelter (" + WhyNoShelter() + ", level " + chill.ToString("0.00") + ").");
            noShelter = isOutside && !sheltering;                                       // (indoors nothing was said, so nothing is used up)
            if (sheltering || chill >= 1f) coldHeld = Time.time;                        // (fully cold with nowhere to go: ChillTick curls him up)
            return sheltering;
        }

        // True: he is on his way over to climb on
        private bool ColdClimb()
        {
            if (Time.time < coldNext || !Plugin.JumpingSpiderLatch.Value || !isOutside || held.Count > 0 || agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                coldWalking = false;
                return false;
            }
            if (LookForSnakes() || LookForThreat()) return true;
            if (Time.time >= coldLook)
            {
                coldLook = Time.time + 0.5f;
                coldWalking = ColdApproach();
            }
            return coldWalking;
        }

        // every half second: walk towards his friend, and climb on once near enough. False: nobody to go to, or he has given up
        private bool ColdApproach()
        {
            PlayerControllerB p = NeededElsewhere() ? null : ColdFriend();
            if (p == null) return false;
            if (Vector3.Distance(p.transform.position, transform.position) <= LeapReach)
            {
                if (!BeginLatch(p)) { coldNext = Time.time + 2f; return false; }          // (cannot get on from here: a toy need not wait for it)
                coldRide = true; coldStretched = false;                                 // (after BeginLatch, which clears it for every ride)
                SendMood();
                Plugin.Dbg("[HTD-BOBSKY] cold: Bob climbs on to " + p.playerUsername + ".");
                return true;
            }
            if (Time.time - walkSeen > 1f) walkSince = Time.time;                       // a new walk
            walkSeen = Time.time;
            // they keep ahead of him: his other calm-time doings have waited long enough
            if (Time.time - walkSince > ColdWalkMost || !SetDestinationToPosition(p.transform.position, true))
            {
                coldNext = Time.time + ColdRest;
                Plugin.Dbg("[HTD-BOBSKY] cold: Bob cannot catch " + p.playerUsername + " up, he leaves it for now.");
                return false;
            }
            agent.speed = WalkSpeed; moveTowardsDestination = true; watching = null; nextMove = Time.time + 2f;      // (no wandering off meanwhile)
            return true;
        }

        // his favourite if they can take him, else the nearest who can; never someone down, wrapped, seated or with a jumper aboard
        private PlayerControllerB ColdFriend()
        {
            PlayerControllerB favourite = SpiderFavourite.Player, best = null; float bd = ColdClimbReach;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Fair(p) || p.inVehicleAnimation || ReportsCrawling(p) || MedicWebs.Crawling(p) || SpiderGrudge.Against(p) || Ridden(p) || Avoiding(p)) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d >= ColdClimbReach) continue;
                if (p == favourite) return p;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // every frame while he is on his way up or riding out the cold
        private void ColdRide()
        {
            if (mood != Mood.Latch) return;
            if (!coldStretched) { coldStretched = true; latchLen = Mathf.Max(latchLen, UnityEngine.Random.Range(ColdRideMin, ColdRideMax)); }
            if (rescueState != 0) return;                                               // (rescuing his rider: that is the usual code's)
            if (!hornDeaf && SpiderHorn.On != null && SpiderHorn.On.Value && SpiderHorn.Sounding)
            {   // riding, he does not listen for the horn (JumpingSpiderHorn.cs): off first, and hand him the call
                LeaveColdRide("the ship's horn");
                hornUntil = Time.time + HornAnswerFor; hornLookUntil = Time.time + HornLook; doorSince = Time.time;
                return;
            }
            if (Time.time < needLook) return;
            needLook = Time.time + 0.3f;
            if (NeededElsewhere()) { LeaveColdRide("someone needs him"); return; }
            if (chill >= ChillToyLimit || !Outdoors(victim)) return;
            FetchToyItem toy = ToyWaiting();                                            // warm enough again: a thrown toy gets him off
            if (toy == null || toy == coldToy) return;
            coldToy = toy;
            LeaveColdRide("a thrown toy, level " + chill.ToString("0.00"));
        }

        private void EndColdRide()
        {
            coldRide = false; coldNext = Time.time + ColdRest;
        }

        private void LeaveColdRide(string why)
        {
            EndColdRide();
            GetOff(why);
        }

        // the things he will not start from a head: without this a long cold ride would hold him back from them
        private bool NeededElsewhere()
        {
            if (Recalled || HornBound || StowWeather.Sheltering(this) || StowWeather.Seeks(this)) return true;
            if (Plugin.JumpingSpiderLasso.Value)
                foreach (PlayerControllerB p in Lasso.Drowning.Keys) if (p != null && Lasso.IsDrowning(p)) return true;
            if (Plugin.JumpingSpiderRescue.Value)
                foreach (PlayerControllerB p in Lifts.Keys) if (p != null && p != victim && SnakesOn(p) > 0) return true;
            PlayerControllerB snaked = Snaked();                                        // snakes on someone else (his rider's he sees to from the head)
            if (snaked != null && snaked != victim) return true;
            PlayerControllerB caught;                                                   // a tarantula at his favourite, or carrying someone off
            if (SpiderFight.Enabled && TarantulaEntity.Type != null
                && (SpiderFight.Endangering(this, SpiderFavourite.Player) != null || SpiderFight.Mouthful(this, out caught) != null)) return true;
            if (SpiderDig.Knows)
                foreach (int slot in Cocoon.ActiveStates.Keys) { CocoonState s; if (DigVictim(slot, out s)) return true; }
            if (Plugin.JumpingSpiderWebShot.Value && Time.time >= webReady)
                foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                    if (WebShot.GuardTarget(e) && e.isOutside == isOutside && Vector3.Distance(transform.position, e.transform.position) < WebShot.Range
                        && PlayerNear(e.transform.position, WebShot.Menace)) return true;
            return false;
        }

        // ---- every game: the looks ----
        // From LatchDraw, after the head seat is set: on a ride he took for the cold he clings behind the right shoulder instead (any other
        // ride stays on the head, with its drumming, pointing and leg habits). There is no holding legs in their view from the shoulder.
        internal bool OnShoulder { get; private set; }
        private void ShoulderSit()
        {
            OnShoulder = false;
            if (!coldRide || !Cold || rescueState != 0 || !Outdoors(victim) || MedicWebs.Crawling(victim) || JetOn(victim)) return;
            float w = Mathf.Clamp01((Time.time - moodAt) / 0.8f) * (1f - stareW);   // settles down on to it as the ride starts
            Vector3 shoulder;
            if (w <= 0f || !RightShoulder(victim, out shoulder)) return;
            OnShoulder = true;
            SpiderManners.VisorGone(NetworkObjectId);
            Vector3 ahead = victim.gameplayCamera != null ? victim.gameplayCamera.transform.forward : victim.transform.forward;
            ahead = Vector3.ProjectOnPlane(ahead, Vector3.up);
            if (ahead.sqrMagnitude < 0.01f) ahead = victim.transform.forward;
            ahead.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            Vector3 seat = shoulder + right * ShoulderSide - Vector3.up * ShoulderDown - ahead * ShoulderBack;
            Quaternion face = Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(-ShoulderPitch, ShoulderTurn, -ShoulderRoll);   // clinging, tipped over the shoulder
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, seat, w), Quaternion.Slerp(transform.rotation, face, w));
            if (IsOwner) serverPosition = transform.position;
            if (legs == null) return;
            for (int i = 0; i < 8; i++)
            {
                Vector3 foot = ShoulderFeet[i];
                Vector3 to = shoulder + right * foot.x + Vector3.up * foot.y + ahead * foot.z;
                legs.LatchFeet[i] = legs.LatchGrip ? Vector3.Lerp(legs.LatchFeet[i], to, w) : to;   // from the head grip, along with the body
            }
            legs.LatchGrip = legs.ShoulderKnees = stareW < 0.5f;
        }

        // From LateUpdate, after the body's own movement has been written for this frame (it adds to that).
        private void SnowRainPose()
        {
            try
            {
                if (IsOwner && !isEnemyDead) ChillTick();
                if (isEnemyDead) curled = false;
                PickUpPrompt();
                if (life != null && loafing != curled) { loafing = curled; life.Loaf = life.Asleep = curled; }   // folded right down, as in a nap
                Transform body = life != null ? life.Body : null;
                if (isEnemyDead || body == null) { Droplet(false, 0f); return; }
                float dt = Time.deltaTime;
                if (dt <= 0f) return;
                float speed = (transform.position - huddleLast).magnitude / dt;
                huddleLast = transform.position;
                bool riding = mood == Mood.Latch, still = speed < 0.3f;
                bool cold = !curled && Cold && (riding ? Outdoors(victim) : still && (mood == Mood.Calm || mood == Mood.Greet) && OutInTheWeather());
                huddleW = Mathf.MoveTowards(huddleW, cold ? 1f : 0f, (cold ? 1.5f : 6f) * dt);
                if (huddleW > 0f)
                {
                    body.localPosition += Vector3.down * (HuddleLow * huddleW);
                    if (legs != null && !riding) legs.LoafW = Mathf.Max(legs.LoafW, 0.7f * huddleW);
                }
                float shiver = tooCold ? HardShiverDegrees : ShiverDegrees * huddleW;   // too cold: harder, without a pause, moving or not
                if (shiver > 0f)
                {
                    float t = Time.time + (NetworkObjectId % 97UL) * 0.37f;
                    if (tooCold || Mathf.Repeat(t, 3.2f) < 2f)                          // (otherwise in bouts)
                        body.localRotation *= Quaternion.Euler(0f, shiver * 0.5f * Mathf.Sin(t * 57f), shiver * Mathf.Sin(t * 71f));
                }
                float u = 0f;
                bool drinking = mood == Mood.Calm && still && Drinking(out u);
                if (drinking)
                {
                    float dip = Mathf.Sin(Mathf.PI * u), sip = 0.15f * Mathf.Sin(Time.time * 14f);
                    body.localPosition += Vector3.down * (0.06f * dip);
                    body.localRotation *= Quaternion.Euler(DrinkDip * dip * (1f + sip), 0f, 0f);
                }
                Droplet(drinking, u);
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // A short window in every DrinkEvery seconds, from the server's clock and the network id: every game finds the same one.
        // u: 0..1 through it.
        private bool Drinking(out float u)
        {
            u = 0f;
            TimeOfDay day = TimeOfDay.Instance;
            if (day == null || !WeatherMoods || !WeatherParts.Running(day.currentLevelWeather, LevelWeatherType.Rainy, "rainy")) return false;
            if (!OutInTheWeather() || StowWeather.Sheltering(this) || StowWeather.Seeks(this)) return false;
            NetworkManager nm = NetworkManager.Singleton;
            double now = nm != null ? nm.ServerTime.Time : Time.time;
            long slot = (long)(now / DrinkEvery);
            float late = (((ulong)slot * 2654435761UL + NetworkObjectId * 40503UL) >> 8) % 1000 / 1000f * (DrinkEvery - DrinkFor);
            u = ((float)(now - slot * (double)DrinkEvery) - late) / DrinkFor;
            if (u < 0f || u > 1f) return false;
            if (slot != drinkLogged) { drinkLogged = slot; Plugin.Dbg("[HTD-BOBSKY] rain: Bob stops for a droplet."); }
            return true;
        }

        // the bead of water at his mouth, shrinking as he drinks it
        private void Droplet(bool show, float u)
        {
            if (droplet == null)
            {
                if (!show) return;
                if (water == null)
                {
                    Shader lit = Shader.Find("HDRP/Lit");
                    if (lit == null) return;
                    water = new Material(lit) { name = "HungToDry_Droplet" };
                    Color c = new Color(0.62f, 0.78f, 0.9f, 1f);
                    water.SetColor("_BaseColor", c); water.SetColor("_UnlitColor", c);
                    water.SetFloat("_Smoothness", 0.95f);
                    water.SetColor("_EmissiveColor", c * 0.12f);                        // not black in the dark
                    water.SetFloat("_EmissiveExposureWeight", 0f);
                }
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "HungToDry_Droplet";
                Destroy(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial = water;
                droplet = g.transform;
                droplet.SetParent(transform, true);
            }
            if (droplet.gameObject.activeSelf != show) droplet.gameObject.SetActive(show);
            if (!show) return;
            droplet.position = MouthPoint();
            droplet.localScale = Vector3.one * (DropSize * Mathf.Lerp(1f, 0.15f, u));
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(NoisemakerProp), nameof(NoisemakerProp.ItemActivate))]
    internal static class BobHairdryerPatch
    {
        private static void Postfix(NoisemakerProp __instance)
        {
            try { JumpingSpiderAI.Blow(__instance); }
            catch (Exception e) { CaughtLog.Once(e); }
        }
    }
}
