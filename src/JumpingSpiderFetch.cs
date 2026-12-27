// The named spider picks up the crew's habits. Out on a moon it watches whoever walks about with scrap in their hands, and once it has
// watched long enough it does the same: it picks up a small piece of scrap lying outside, carries it in its mouth to its spot below the
// catwalk railing, goes in through the doors (the stowaway's own way), leaves the thing beside its spot under the desk and goes back out.
// The game itself has this for creatures (the baboon hawk, decompiled BaboonBirdAI.DropHeldItem): EnemyAI.SetItemInElevatorNonPlayer
// counts scrap a creature drops in the ship as collected, so it shows on the scrap display and in the quota like anything the crew
// brings back. The host decides; every game is told what is in the spider's mouth and where it was put down, and holds it there itself.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderFetch
    {
        internal static ConfigEntry<bool> On;
        internal static ConfigEntry<int> LearnFor, PerDay, MaxPounds, PraiseBonus;
        internal static ConfigEntry<bool> PraiseRemembers, TreatsTeach;

        // treats given to this named spider (host; saved beside its favourite). Each step: treats needed, how much of
        // the watching is left, extra fetches a day
        internal static int Treats;
        internal static int Pats;                      // times petted for scrap it brought back (host; saved with Treats)
        private const int KeepRewards = 3;             // this many treats and pets together: it remembers the lesson for good
        private static bool PraiseCounts { get { return PraiseRemembers == null || PraiseRemembers.Value; } }
        private static int Rewards { get { return (TreatsTeach == null || TreatsTeach.Value ? Treats : 0) + (PraiseCounts ? Pats : 0); } }
        private static readonly int[] StepAt = { 0, 1, 3, 6, 10 };
        private static readonly float[] StepWatch = { 1f, 2f / 3f, 1f / 3f, 1f / 6f, 0f };
        private static readonly int[] StepExtra = { 0, 0, 0, 1, 2 };
        private const int RememberStep = 2;   // (3 treats)

        // tuning, live with the kit (host)
        internal static float WatchRange = 15f;        // how near a crewmate carrying scrap must be for it to count as watching
        internal static float FindRange = 30f;         // how far off (flat) a piece of scrap may lie for it to go for it
        internal static float PickReach = 0.9f;        // this near (flat) it picks the thing up
        internal static float PickPause = 0.6f;        // how long it stands over it first
        internal static float GiveUpAfter = 45f;       // walking to the thing this long without getting there: it leaves it
        internal static float HomeGiveUp = 120f;       // carrying it home this long without getting in: it puts it down
        internal static float Aside = 1.0f;            // where it leaves the thing: this far from its spot under the desk, toward the room
        internal static float Spread = 0.35f;          // ...give or take this much, so what it brings does not all land on one spot
        internal static float HangDown = 0.5f;         // in the mouth: how much of the thing hangs below the jaw (of its half height)

        internal const string Name = "HungToDry.JumpingSpiderFetch";
        internal const ulong AtProp = ulong.MaxValue;  // carried by the stowaway figure (walking through the ship), not by a creature

        // host: today's learning (cleared each time the ship is back in orbit)
        internal static float Learned;
        internal static int Delivered;
        internal static int Extra;                     // more fetches allowed today, earned by being petted for one
        internal static bool Remembers;                // petted today: it keeps the lesson overnight
        private static bool orbitDone;
        private static bool held;                      // petted yesterday: it still has the lesson today, and only today
        private static int saidLearned;
        internal static readonly HashSet<ulong> Tried = new HashSet<ulong>();
        internal static readonly Dictionary<ulong, float> NotYet = new Dictionary<ulong, float>();   // no way there just now: not before this time

        // every game: the thing in its mouth, and who holds it
        internal static GrabbableObject Item;
        private static ulong itemId, carrierId;
        private static float nextSend;

        internal static bool OnProp { get { return Item != null && carrierId == AtProp; } }
        internal static bool Carrying(JumpingSpiderAI s) { return Item != null && s != null && s.NetworkObject != null && carrierId == s.NetworkObjectId; }

        // the BOB page (BobLearnt.cs, host). null = fetching is off
        internal static List<string> PageLines()
        {
            if ((On != null && !On.Value) || DayLimit == 0) return null;
            var lines = new List<string>();
            if (SpiderPet.Named && !StillLearning) lines.Add("Bringing scrap to the ship");
            return lines;
        }

        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetFetchesScrap", true,
                "A jumping spider that has become one of the crew may learn a trick or two from watching you work. Only the host's setting matters.");
            LearnFor = c.BindDoc("Jumping", "PetFetchLearnSeconds", 60,
                new ConfigDescription("How long it has to watch before it learns (0 to 900 seconds). Only the host's setting matters.", new AcceptableValueRange<int>(0, 900)));
            PerDay = c.BindDoc("Jumping", "PetFetchesPerDay", 1,
                new ConfigDescription("Most pieces of scrap the named spider brings back in one day. Only the host's setting matters.", new AcceptableValueRange<int>(0, 10)));
            PraiseBonus = c.BindDoc("Jumping", "PetFetchPraiseBonus", 1,
                new ConfigDescription("After the named spider brings scrap back it waits by it for a moment, and a crewmate can pet it (E). Each time it is petted for that it may fetch this many more times that day. Only the host's setting matters.", new AcceptableValueRange<int>(0, 5)));
            PraiseRemembers = c.BindDoc("Jumping", "PetFetchPraiseRemembers", true,
                "A spider that was praised remembers it the next day. Only the host's setting matters.");
            TreatsTeach = c.BindDoc("Jumping", "PetTreatsTeach", true,
                "Treats make the named spider a quicker learner, for as long as it lives. Only the host's setting matters.");
            MaxPounds = c.BindDoc("Jumping", "PetFetchMaxWeight", 20,
                new ConfigDescription("Heaviest scrap (in pounds, as the game shows it) the named spider will carry. Two-handed scrap is never carried. Only the host's setting matters.", new AcceptableValueRange<int>(0, 100)));
        }

        private static int Step
        {
            get
            {
                if (TreatsTeach != null && !TreatsTeach.Value) return 0;
                int i = StepAt.Length - 1;
                while (Treats < StepAt[i]) i--;
                return i;
            }
        }
        private static float Need { get { return (LearnFor != null ? LearnFor.Value : 60) * StepWatch[Step]; } }
        private static int DayLimit { get { int n = PerDay != null ? PerDay.Value : 1; return n > 0 ? n + StepExtra[Step] : 0; } }
        internal static bool KeepsLesson { get { return Rewards >= KeepRewards && Learned >= Need; } }

        // host: it has learned this before (from the save)
        internal static void Recall() { Learned = Need; saidLearned = 99; }

        // the overnight memory in the save: 1 = petted today, 2 = petted yesterday; 0 = none
        internal static int Overnight
        {
            get
            {
                if (!PraiseCounts) return 0;
                if (Remembers) return 1;
                return held ? 2 : 0;
            }
        }
        internal static void RecallOvernight(int v)
        {
            if (v != 1 && v != 2) return;
            Remembers = v == 1; held = v == 2;
            Recall();
        }
        internal static void ForgetRewards() { Treats = 0; Pats = 0; Remembers = false; held = false; }

        private static void SayKept() { Net.Chat(SpiderPet.Name + " will now remember how to fetch for good."); }

        // host: a crewmate's gift was taken in: one more treat, and say so if that teaches it something
        internal static void Treated()
        {
            int before = Step;
            int had = Rewards;
            Treats++;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " has had " + Treats + " treat(s).");
            int step = Step;
            if ((On != null && !On.Value) || DayLimit == 0) return;
            if (had < KeepRewards && Rewards >= KeepRewards) SayKept();
            if (step == before || step == RememberStep) return;     // (step 2 is covered by the line above)
            string news;
            if (step == 1) news = " picks things up quicker now.";
            else if (step < StepAt.Length - 1) news = " will now bring back up to " + DayLimit + " things a day.";
            else news = " no longer needs to watch anyone, and may bring back " + DayLimit + " things a day.";
            Net.Chat(SpiderPet.Name + news);
        }

        // is this something it would carry?
        internal static bool Small(GrabbableObject g)
        {
            if (g == null || g.itemProperties == null || !g.itemProperties.isScrap || g.itemProperties.twoHanded) return false;
            if (CatWatch.IsCat(g)) return false;                                                       // a NeedyCats cat: it walks and meows by itself (JumpingSpiderCats.cs)
            if (g is RagdollGrabbableObject || g.itemProperties.itemName == "Hive") return false;      // bodies; the bees' hive
            float pounds = Mathf.Clamp(g.itemProperties.weight - 1f, 0f, 100f) * 105f;                // as the game shows it: the HUD's (weight - 1) x 105 lb
            return pounds <= (MaxPounds != null ? MaxPounds.Value : 20) + 0.5f;
        }

        internal const float ToyRange = 30f, ToyGive = 1.8f, ToyGiveUp = 25f;     // the fetch toy (FetchToy.cs)

        // lying out on the moon, free to take
        internal static bool Free(GrabbableObject g)
        {
            return g != null && g.NetworkObject != null && g.NetworkObject.IsSpawned && g.grabbable && !g.isHeld && !g.isPocketed && !g.isHeldByEnemy
                && !g.isInShipRoom && !g.isInElevator && !g.isInFactory && !g.deactivated && g != Item && g.fallTime >= 1f;   // (not still falling)
        }

        // ---- every frame (the runner, from Stowaway.Tick) ----
        internal static void Tick()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !Net.IsHost) return;
            if (!s.inShipPhase) orbitDone = false;
            else if (!orbitDone)
            {
                orbitDone = true;
                bool keep = (Remembers && PraiseCounts) || KeepsLesson;
                if (Learned > 0f || Delivered > 0 || Tried.Count > 0 || Extra > 0)
                    Plugin.Dbg(keep ? "Jumping Spider: back in orbit; the named spider remembers the lesson." : "Jumping Spider: back in orbit; the named spider forgets what it learned today.");
                held = Remembers && PraiseCounts;
                Learned = keep ? Need : 0f; saidLearned = keep ? 99 : 0;
                Delivered = 0; Extra = 0; Remembers = false; Tried.Clear(); NotYet.Clear();
            }
            if (Item == null && itemId != 0) { itemId = 0; carrierId = 0; Send(0, 0, 0, Vector3.zero); }    // sold, destroyed...
            if (Item != null && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(1, itemId, carrierId, Vector3.zero); }
        }

        // host: watched a crewmate with scrap for 'dt' more seconds
        internal static void Watched(float dt)
        {
            Learned += dt;
            float need = Need;
            int mark = Learned >= need ? 99 : (int)(Learned / 15f);
            if (mark > saidLearned)
            {
                saidLearned = mark;
                Plugin.Dbg(mark == 99 ? "Jumping Spider: " + SpiderPet.Name + " has watched the crew carry scrap long enough, and will try it itself."
                                      : "Jumping Spider: " + SpiderPet.Name + " has watched the crew carry scrap for " + (mark * 15) + " s today.");
            }
        }

        // still has something to learn today (fetching is on and it has not watched long enough yet)
        internal static bool StillLearning { get { return (On == null || On.Value) && DayLimit > 0 && Learned < Need; } }

        internal static bool Ready
        {
            get
            {
                if (On != null && !On.Value) return false;
                if (Learned < Need) return false;
                return Delivered < DayLimit + Extra;
            }
        }

        // ---- holding and letting go (host decides, every game does it) ----
        internal static void Take(JumpingSpiderAI s, GrabbableObject g)
        {
            if (!Net.IsHost || s == null || g == null) return;
            if (Item != null) DropHere(Item.transform.position);
            Hold(g, s.NetworkObjectId);
            Send(1, itemId, carrierId, Vector3.zero);
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " picked up the " + g.itemProperties.itemName + " (" + g.scrapValue + ").");
        }

        // host: the stowaway figure picks up something it was given (JumpingSpiderGift.cs)
        internal static void PickUp(GrabbableObject g)
        {
            if (!Net.IsHost || g == null) return;
            Hold(g, AtProp);
            Send(1, itemId, carrierId, Vector3.zero);
        }

        // host: put down without counting as a fetch (the stowaway's food, JumpingSpiderGift.cs)
        internal static void SetDown(Vector3 at)
        {
            if (!Net.IsHost || Item == null) return;
            ulong id = itemId;
            Vector3 floor = Floor(at);
            Drop(floor);
            Send(0, id, 0, floor);
        }

        // host: the creature is going aboard: the thing goes with the figure, or (cloaking) is put down where it is
        internal static void ToProp(JumpingSpiderAI s, bool cloaking)
        {
            if (!Net.IsHost || !Carrying(s)) return;
            if (cloaking) { DropHere(s.transform.position); return; }
            carrierId = AtProp;
            Send(1, itemId, carrierId, Vector3.zero);
        }

        // host: put it down here (world)
        internal static void DropHere(Vector3 at)
        {
            if (!Net.IsHost || Item == null) return;
            ulong id = itemId;
            GrabbableObject g = Item;
            Vector3 floor = Floor(at);
            Drop(floor);
            Send(0, id, 0, floor);
            if (!(g is FetchToyItem) && !SpiderGift.OwnBody(g) && StartOfRound.Instance.shipInnerRoomBounds != null && StartOfRound.Instance.shipInnerRoomBounds.bounds.Contains(floor))
            {
                Delivered++;
                Stats.Count("bob_fetch");
                HungToDry.HungToDryAPI.Jumper.FetchDelivered(g);
                Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " left the " + g.itemProperties.itemName + " in the ship (" + Delivered + " today).");
            }
            else Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " put the " + g.itemProperties.itemName + " down.");
        }

        // host: the creature holding it is gone or busy
        internal static void LetGo(JumpingSpiderAI s, string why)
        {
            if (!Carrying(s)) return;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " drops what it was carrying (" + why + ").");
            DropHere(s.transform.position);
        }

        // 268437760: the mask the game's own items fall to the floor with (GrabbableObject's drop ray): layers 8, 11 and 28.
        private static Vector3 Floor(Vector3 at)
        {
            RaycastHit h;
            return Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out h, 40f, 268437760, QueryTriggerInteraction.Ignore) ? h.point : at;
        }

        // every game
        private static void Hold(GrabbableObject g, ulong carrier)
        {
            if (Item != null && Item != g) Drop(Item.transform.position);
            Item = g; itemId = g.NetworkObjectId; carrierId = carrier;
            if (carrier != AtProp && SpiderGift.OwnBody(g)) SpiderGift.PutBy(g);   // (a body from his mouth is no gift to give back; every game. Not at the prop: that is a gift being eaten, which can be broken off)
            g.parentObject = null;
            g.isHeldByEnemy = true;
            g.grabbable = false;
            g.EnablePhysics(false);
            g.fallTime = 1f;
        }

        // every game: on the floor at 'floor' (world), counted as brought to the ship if it is in there
        private static void Drop(Vector3 floor)
        {
            GrabbableObject g = Item;
            Item = null; itemId = 0; carrierId = 0;
            if (g == null) return;
            StartOfRound s = StartOfRound.Instance;
            bool inElevator = s.shipBounds != null && s.shipBounds.bounds.Contains(floor);
            bool inRoom = s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(floor);
            g.transform.SetParent(inElevator ? s.elevatorTransform : s.propsContainer, true);
            EnemyAI.SetItemInElevatorNonPlayer(inRoom, inElevator, g);
            g.isHeldByEnemy = false;
            g.grabbable = true;
            g.EnablePhysics(true);
            g.EnableItemMeshes(true);
            g.parentObject = null;
            g.hasHitGround = false;
            g.fallTime = 0f;
            g.floorYRot = -1;
            Transform p = g.transform.parent;
            Vector3 target = floor + Vector3.up * g.itemProperties.verticalOffset;
            g.startFallingPosition = p != null ? p.InverseTransformPoint(g.transform.position) : g.transform.position;
            g.targetFloorPosition = p != null ? p.InverseTransformPoint(target) : target;
            try { g.DiscardItemFromEnemy(); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // every game, after the spider (or the stowaway figure) has been drawn: in its mouth
        internal static void Place()
        {
            GrabbableObject g = Item;
            if (g == null) return;
            Transform body = null;
            if (carrierId == AtProp) body = Stowaway.PropBody();
            else { JumpingSpiderAI s = JumpingSpiderAI.Find(carrierId); if (s != null) body = s.MouthBone(); }
            if (body == null) return;                                       // not drawn this moment: it stays where it was
            if (g.parentObject != body) g.parentObject = body;              // (so the item's own Update leaves it alone; its LateUpdate puts it
                                                                            // in a hand's place, and this, run again after it, in the mouth)
            Vector3 grip = body.TransformPoint(new Vector3(0f, -JumpingSpiderAI.GripDown, JumpingSpiderAI.GripAhead));
            Vector3 fwd = body.forward; fwd.y = 0f;
            float yaw = fwd.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(fwd).eulerAngles.y : 0f;
            Vector3 rest = g.itemProperties.restingRotation;
            g.transform.rotation = Quaternion.Euler(rest.x, yaw + 90f, rest.z);
            Renderer r = g.mainObjectRenderer;
            Vector3 centre = r != null ? r.bounds.center : g.transform.position;
            float half = r != null ? r.bounds.extents.y : 0.1f;
            float hang = HangDown;
            Vector3 food;
            if (carrierId == AtProp && Stowaway.FoodAt(out food)) { grip = food; hang = 0f; }   // a meal: held up between its front legs
            g.transform.position += grip - centre - Vector3.up * half * hang;
        }

        // ---- telling the others ----
        private static void Send(byte op, ulong item, ulong carrier, Vector3 at)
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(40, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(op); w.WriteValueSafe(item); w.WriteValueSafe(carrier); w.WriteValueSafe(at);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider fetch message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                byte op; ulong item, carrier; Vector3 at;
                reader.ReadValueSafe(out op); reader.ReadValueSafe(out item); reader.ReadValueSafe(out carrier); reader.ReadValueSafe(out at);
                if (op == 1)
                {
                    if (Item != null && itemId == item) { carrierId = carrier; return; }
                    GrabbableObject g = Net.Find<GrabbableObject>(item);
                    if (g != null) Hold(g, carrier);
                }
                else if (Item != null && (itemId == item || item == 0)) Drop(item != 0 ? at : Item.transform.position);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider fetch message failed: " + e.Message); }
        }

        // host: a crewmate petted it for what it just brought back
        internal static void Praised(string who)
        {
            Extra += PraiseBonus != null ? PraiseBonus.Value : 1;
            Remembers = true;
            int had = Rewards;
            Pats++;
            Plugin.Dbg("[HTD-FETCH] petted for scrap: pets " + Pats + ", treats " + Treats + ", " + Rewards + "/" + KeepRewards + " to remember for good.");
            if (had < KeepRewards && Rewards >= KeepRewards) SayKept();
            Plugin.Dbg("Jumping Spider: " + who + " petted " + SpiderPet.Name + " for fetching; it may fetch " + Extra + " more time(s) today" + (PraiseCounts ? " and will remember the lesson." : "."));
        }

        internal static void Reset() { Extra = 0; Remembers = false; held = false; orbitDone = true; Item = null; itemId = 0; carrierId = 0; Learned = 0f; Delivered = 0; saidLearned = 0; Tried.Clear(); NotYet.Clear(); }

        internal static string Report()
        {
            string item = "none";
            if (Item != null)
            {
                string carrier = carrierId == AtProp ? "figure" : carrierId.ToString();
                item = Item.itemProperties.itemName + " at " + Item.transform.position.ToString("F2") + " carrier=" + carrier;
            }
            return "treats=" + Treats + " learned=" + Learned.ToString("F1") + "/" + Need.ToString("0") + " delivered=" + Delivered + "/" + DayLimit + "+" + Extra + " remembers=" + Remembers
                + " item=" + item
                + " tried=" + Tried.Count + " collected=" + (RoundManager.Instance != null ? RoundManager.Instance.scrapCollectedInLevel : -1);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.LateUpdate))]
    internal static class SpiderFetchLatePatch { private static void Postfix(GrabbableObject __instance) { if (__instance == SpiderFetch.Item) SpiderFetch.Place(); } }

    [HarmonyLib.HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Start))]
    internal static class SpiderFetchResetPatch { private static void Postfix() { SpiderFetch.Reset(); } }

    public partial class JumpingSpiderAI
    {
        private enum FetchStep : byte { None, ToItem, Pick, Home, Show }
        private FetchStep fetchStep;
        private GrabbableObject fetchItem;
        private float fetchSince, fetchLook, learnAt, toyLook;
        private PlayerControllerB fetchFor;         // fetching a thrown toy: whom to bring it to (null: scrap, taken home)

        internal Transform MouthBone() { return Jaw(); }

        // Host: hit: it lets go of what it was fetching
        private void FetchHit() { if (fetchStep != FetchStep.None || SpiderFetch.Carrying(this)) FetchStop("hit", true); }

        // Host, every frame, before anything else can take over: whatever else it starts doing, it lets go first.
        private void FetchGuard()
        {
            if (fetchStep == FetchStep.None && !SpiderFetch.Carrying(this)) return;
            if (isEnemyDead || stowed || mood != Mood.Calm || stunNormalizedTimer > 0f)
            {
                string why;
                if (isEnemyDead) why = "dead";
                else if (stowed) why = "aboard";
                else why = mood.ToString();
                FetchStop(why, true);
            }
        }

        private void FetchStop(string why, bool drop)
        {
            if (fetchStep != FetchStep.None) Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " stops fetching (" + why + ").");
            fetchStep = FetchStep.None; fetchItem = null; fetchFor = null; catchRun = false;
            fetchLook = Time.time + 10f;
            nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            if (drop) SpiderFetch.LetGo(this, why);
        }

        // Host, every frame, from AttackUpdate (calm, nothing else under way). True = fetching has dealt with this frame.
        private bool FetchUpdate()
        {
            if (!SpiderPet.Is(this)) return false;
            if (fetchStep == FetchStep.None)
            {
                if (Time.time >= learnAt)
                {
                    learnAt = Time.time + 0.5f;
                    PlayerControllerB p = ScrapCarrierInSight();
                    if (p != null)
                    {
                        if (SpiderFetch.StillLearning) { studying = p; studyUntil = Time.time + 0.9f; }      // still learning: it stops to study them
                        SpiderFetch.Watched(0.5f * SpiderSchool.Rate(p));
                    }
                }
                if (mood != Mood.Calm || tooCold) return false;              // (too cold: no toy, no scrap; JumpingSpiderSnowRain.cs)
                catchRun = false;
                if (!ToyStart())
                {
                    if (Time.time < fetchLook || LightGameOn) return false;      // (the toy, thrown to him, still comes first)
                    fetchLook = Time.time + 2f;
                    if (!FetchStart()) return false;
                }
            }
            // a catch can wait: someone drowning comes first
            if (catchRun && Lasso.Drowning.Count > 0) { FetchStop("someone is drowning", true); return false; }
            switch (fetchStep)
            {
                case FetchStep.Show:
                    return ShowUpdate();
                case FetchStep.ToItem:
                    if (!FetchFree()) { FetchStop("somebody else has it", false); return false; }
                    if (Flat(transform.position, fetchItem.transform.position) < SpiderFetch.PickReach && Mathf.Abs(fetchItem.transform.position.y - transform.position.y) < 1.5f)
                    {
                        fetchStep = FetchStep.Pick; fetchSince = Time.time;
                        agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
                    }
                    else if (Time.time - fetchSince > SpiderFetch.GiveUpAfter) { SpiderFetch.NotYet[fetchItem.NetworkObjectId] = Time.time + 120f; FetchStop("could not get to it", false); return false; }
                    return true;
                case FetchStep.Pick:
                    if (!FetchFree()) { FetchStop("somebody else took it", false); return false; }
                    if (Time.time - fetchSince < SpiderFetch.PickPause) return true;
                    if (fetchFor == null) SpiderFetch.Tried.Add(fetchItem.NetworkObjectId);
                    else FetchToy.Thrown.Remove((FetchToyItem)fetchItem);
                    SpiderFetch.Take(this, fetchItem);
                    fetchStep = FetchStep.Home; fetchSince = Time.time;
                    return true;
                case FetchStep.Home:
                    if (!SpiderFetch.Carrying(this)) { FetchStop("it has nothing in its mouth", false); return false; }
                    if (fetchFor != null) return ToyReturn();
                    Vector3 home = Stowaway.HomeSpot();
                    if (home != Vector3.zero && Flat(transform.position, home) < SpiderPet.BoardRange && Mathf.Abs(home.y - transform.position.y) < 2f && Stowaway.Visit(this))
                    {
                        fetchStep = FetchStep.None; fetchItem = null; catchRun = false;
                        return true;
                    }
                    if (Time.time - fetchSince > SpiderFetch.HomeGiveUp) { FetchStop("could not get in", true); return false; }
                    return true;
            }
            return false;
        }

        // Host, from the AI interval: walking to the thing, standing over it, carrying it home.
        private bool FetchInterval()
        {
            if (fetchStep == FetchStep.None || !SpiderPet.Is(this) || mood != Mood.Calm) return false;
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (fetchStep == FetchStep.Show) { watching = fetchFor; FollowHold(); }
            else if (fetchStep == FetchStep.Pick) { agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            else
            {
                Vector3 to;
                if (fetchStep == FetchStep.ToItem && fetchItem != null) to = fetchItem.transform.position;
                else if (fetchFor != null) to = fetchFor.transform.position;     // a toy, back to its thrower
                else to = Stowaway.HomeSpot();
                if (to != Vector3.zero) { if (agent.speed <= 0f) agent.speed = WalkSpeed; SetDestinationToPosition(to, false); }
            }
            base.DoAIInterval();
            return true;
        }

        // a crewmate out here with scrap in their hands, near and in plain sight (the nearest such)
        private PlayerControllerB ScrapCarrierInSight()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null) return null;
            Vector3 eye = transform.position + Vector3.up * 0.5f;
            PlayerControllerB best = null; float bd = SpiderFetch.WatchRange;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory || SpiderGrudge.Against(p)) continue;
                GrabbableObject held = p.currentlyHeldObjectServer;
                if (held == null || held.itemProperties == null || !held.itemProperties.isScrap) continue;
                if (SpiderSchool.Rate(p) > 1) return p;     // the one whose head it is on: it is looking at what they carry
                Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
                float d = Vector3.Distance(eye, head);
                if (d > bd) continue;
                if (Physics.Linecast(eye, head, s.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                best = p; bd = d;
            }
            return best;
        }

        // ---- studying the crew (while it is still learning): it stops, faces whoever has the scrap and tilts its head ----
        internal const string StudyName = "HungToDry.JumpingSpiderStudy";
        private PlayerControllerB studying;
        private float studyUntil, studySendAt;
        private bool studyShown;

        // host, from the AI interval: whom it stands and studies right now. Checked here too, so that a crewmate walking up with scrap
        // is studied straight away rather than greeted first.
        private PlayerControllerB StudyNow()
        {
            if (studyShown) return studying;
            if (mood != Mood.Calm || fetchStep != FetchStep.None || Recalled || !SpiderPet.Is(this) || !SpiderFetch.StillLearning) return null;
            PlayerControllerB p = ScrapCarrierInSight();
            if (p == null) return null;
            studying = p; studyUntil = Time.time + 0.9f;
            StudyTick();
            return studyShown ? studying : null;
        }

        // host, every frame
        private void StudyTick()
        {
            bool now = studying != null && Time.time < studyUntil && mood == Mood.Calm && fetchStep == FetchStep.None && !Recalled && !stowed && !isEnemyDead && SpiderPet.Is(this);
            if (!now) studying = null;
            now |= CatLooking && !isEnemyDead && mood == Mood.Calm;        // looking at a meowing cat: the same head tilt (JumpingSpiderCats.cs)
            now |= Time.time < schoolUntil && !isEnemyDead && mood == Mood.Calm;   // watching the crew to learn (JumpingSpiderSchool.cs)
            if (now != studyShown)
            {
                studyShown = now; studySendAt = 0f;
                Plugin.Dbg(now ? "Jumping Spider: " + SpiderPet.Name + " stops to study the crew (head tilted)." : "Jumping Spider: " + SpiderPet.Name + " stops studying.");
            }
            if (life != null) life.Study = studyShown;
            if ((studyShown || studySendAt == 0f) && Time.time >= studySendAt) { studySendAt = Time.time + 1f; SendStudy(); }
        }

        private void SendStudy()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(studyShown);
                    nm.CustomMessagingManager.SendNamedMessageToAll(StudyName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: study message not sent: " + e.Message); }
        }

        internal static void OnStudy(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                ulong id; bool on; reader.ReadValueSafe(out id); reader.ReadValueSafe(out on);
                JumpingSpiderAI a = Find(id);
                if (a == null || a.IsOwner) return;
                a.studyShown = on;
                if (a.life != null) a.life.Study = on && !a.isEnemyDead;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: study message failed: " + e.Message); }
        }

        private bool FetchFree()
        {
            if (fetchFor == null) return SpiderFetch.Free(fetchItem);
            return ToyLying(fetchItem);
        }

        private static bool ToyLying(GrabbableObject g)
        {
            return g != null && g.NetworkObject != null && g.NetworkObject.IsSpawned && g.grabbable && !g.isHeld && !g.isPocketed && !g.isHeldByEnemy
                && !g.isInShipRoom && !g.isInElevator && g != SpiderFetch.Item && g.fallTime >= 1f;
        }

        // a toy was thrown near it: go for it (no lessons needed, and it doesn't count toward the day's scrap)
        private bool ToyStart()
        {
            if (Time.time < toyLook || FetchToy.Thrown.Count == 0) return false;
            toyLook = Time.time + 0.25f;
            if (WarmthFirst()) return false;                                // too cold to play: warmth first (JumpingSpiderSnowRain.cs)
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.shipIsLeaving || Recalled || stowed || StowWeather.Seeks(this) || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            foreach (FetchToyItem toy in FetchToy.Thrown)
            {
                if (toy == null || toy.thrownBy == null || !toy.thrownBy.isPlayerControlled || toy.thrownBy.isPlayerDead) continue;
                fetchItem = toy; fetchFor = toy.thrownBy;
                if (FetchFree() && Flat(transform.position, toy.transform.position) <= SpiderFetch.ToyRange && SetDestinationToPosition(toy.transform.position, true))
                {
                    fetchStep = FetchStep.ToItem; fetchSince = Time.time;
                    nextHop = Time.time + 999f;
                    Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " goes after the toy " + fetchFor.playerUsername + " threw.");
                    return true;
                }
                fetchItem = null; fetchFor = null;
            }
            return false;
        }

        // carrying the toy: to whoever threw it, and put it down at their feet
        private bool ToyReturn()
        {
            PlayerControllerB p = fetchFor;
            if (catchRun && (p == null || !CanBeShown(p))) { fetchFor = null; fetchSince = Time.time; return true; }   // gone: home instead
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) { FetchStop("the thrower is gone", true); return false; }
            Vector3 at = transform.position, feet = p.transform.position;
            if (Flat(at, feet) < SpiderFetch.ToyGive && Mathf.Abs(feet.y - at.y) < 1.5f)
            {
                if (catchRun) { ShowCatch(); return true; }
                Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " brought the toy back to " + p.playerUsername + ".");
                SpiderFetch.DropHere(at);
                FetchStop("delivered", false);
                fetchLook = toyLook = Time.time + 1f;
                return true;
            }
            if (Time.time - fetchSince > SpiderFetch.ToyGiveUp) { FetchStop("could not get to the thrower", true); return false; }
            return true;
        }

        // learned, and something small lying near: go for the nearest one it can walk to
        private bool FetchStart()
        {
            StartOfRound s = StartOfRound.Instance;
            if (!SpiderFetch.Ready || s == null || !s.shipHasLanded || s.shipIsLeaving || Recalled || stowed || Stowaway.Taken) return false;
            if (!Stowaway.DoorsOpen || StowWeather.Seeks(this) || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (Stowaway.HomeSpot() == Vector3.zero) return false;
            Vector3 at = transform.position;
            var found = new List<KeyValuePair<float, GrabbableObject>>();
            foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
            {
                if (!SpiderFetch.Free(g) || !SpiderFetch.Small(g) || SpiderFetch.Tried.Contains(g.NetworkObjectId)) continue;
                float until; if (SpiderFetch.NotYet.TryGetValue(g.NetworkObjectId, out until) && Time.time < until) continue;
                float d = Flat(at, g.transform.position);
                if (d > SpiderFetch.FindRange || Mathf.Abs(g.transform.position.y - at.y) > 4f) continue;
                found.Add(new KeyValuePair<float, GrabbableObject>(d, g));
            }
            found.Sort((x, y) => x.Key.CompareTo(y.Key));
            foreach (var f in found)
            {
                if (!SetDestinationToPosition(f.Value.transform.position, true)) { SpiderFetch.NotYet[f.Value.NetworkObjectId] = Time.time + 30f; continue; }
                fetchItem = f.Value; fetchStep = FetchStep.ToItem; fetchSince = Time.time;
                nextHop = Time.time + 999f;                  // no hopping off while it is about this
                Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " goes to pick up the " + fetchItem.itemProperties.itemName + " (" + f.Key.ToString("0.0") + " m), as it has seen the crew do.");
                return true;
            }
            return false;
        }
    }
}
