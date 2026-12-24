// The jumping spider as an enemy of its own, registered through LethalLib and put together in code (no Unity
// editor, no asset bundle). It stands, wanders between the level's outdoor AI nodes, stops to look at a nearby player, can be hit and
// killed, and wears the new model. It is spawned by the game as a daytime creature (JumpingSpiderSpawn.cs sets each day's chances).
// It replaces the earlier jumping spider variant of the bunker spider. Its leaps and manners are in JumpingSpiderAttack.cs.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class JumpingSpiderEntity
    {
        internal const string LibGuid = "evaisa.lethallib";
        internal const string EnemyName = "Jumping Spider";
        private static EnemyType type;

        // Only called when LethalLib is loaded (its types are only touched from here).
        // What the spider is registered with. LunarConfig shows these as its defaults, so another number is the player's own.
        private const int DefaultWeight = 30;
        private const int DefaultMax = 3;

        internal static void Register()
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab("HungToDryJumpingSpider");

            type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = "HungToDryJumpingSpider";
            type.enemyName = EnemyName;
            type.enemyPrefab = prefab;
            type.isOutsideEnemy = true;
            type.isDaytimeEnemy = true;
            type.normalizedTimeInDayToLeave = 1f;          // it can arrive at any hour and does not go home early
            type.PowerLevel = 1f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = DefaultMax;
            type.probabilityCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.numberSpawnedFalloff = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.canDie = true;
            type.canBeStunned = true;
            type.canBeDestroyed = true;
            type.disableAnimatorWhenFar = false;
            type.WaterType = EnemyWaterType.LandOnly;
            type.audioClips = new AudioClip[0];
            type.miscAnimations = new MiscAnimation[0];

            NavMeshAgent agent = prefab.AddComponent<NavMeshAgent>();
            agent.radius = 0.5f; agent.height = 1.2f; agent.speed = 2.7f; agent.angularSpeed = 360f; agent.acceleration = 20f; agent.stoppingDistance = 0.3f;

            JumpingSpiderAI ai = prefab.AddComponent<JumpingSpiderAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            // The game's defaults (EnemyAI) are AIIntervalTime 0.2, updatePositionThreshold 1 and syncMovementSpeed 0.22: here the
            // position is sent after 0.25 m of movement instead of 1 m, and followed a little faster.
            ai.AIIntervalTime = 0.2f;
            ai.updatePositionThreshold = 0.25f;
            ai.syncMovementSpeed = 0.2f;
            ai.enemyHP = 3;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");

            Transform eye = Child(prefab.transform, "Eye", new Vector3(0f, 0.8f, 0.5f), -1);
            ai.eye = eye;

            // what players hit, and what hurts them
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, 0.55f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.4f, 1.1f, 1.8f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, 0.8f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = "Jumping Spider"; node.subText = ""; node.nodeType = 1; node.maxRange = 25; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = "Jumping Spider";
            info.displayText = "Jumping Spider\n\nA large, bright, curious spider. It greets the crew, hunts manticoils and picks tulip snakes off anyone who brings one near. Hit it and it lunges at you as a warning.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            LethalLib.Modules.Enemies.RegisterEnemy(type, DefaultWeight, LethalLib.Modules.Levels.LevelTypes.All, LethalLib.Modules.Enemies.SpawnType.Daytime, info);
            Plugin.Log.LogInfo("Jumping Spider registered with LethalLib.");
        }

        private static Transform Child(Transform parent, string name, Vector3 at, int layer)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = at;
            if (layer >= 0) g.layer = layer;
            return g.transform;
        }

        private static AudioSource Sound(Transform parent, string name)
        {
            AudioSource a = Child(parent, name, new Vector3(0f, 0.6f, 0f), -1).gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.maxDistance = 30f; a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }

        // Host: the stowaway has hopped out: it is an ordinary jumping spider again, there on the ground.
        internal static JumpingSpiderAI SpawnArrival(Vector3 at, float yaw)
        {
            if (type == null || RoundManager.Instance == null || !RoundManager.Instance.IsServer) return null;
            RoundManager.Instance.SpawnEnemyGameObject(at, yaw, -1, type);
            EnemyAI last = RoundManager.Instance.SpawnedEnemies[RoundManager.Instance.SpawnedEnemies.Count - 1];
            JumpingSpiderAI spider = last as JumpingSpiderAI;
            if (spider != null) spider.Arrived();
            return spider;
        }

        // Host: this moon's weight for the spider as the list stands now.
        internal static int WeightOn(SelectableLevel level)
        {
            if (type != null && level != null && level.DaytimeEnemies != null)
                foreach (SpawnableEnemyWithRarity e in level.DaytimeEnemies)
                    if (e != null && e.enemyType == type) return e.rarity;
            return 0;
        }

        internal static int MaxCountNow { get { return type != null ? type.MaxCount : DefaultMax; } }
        internal static bool IsDefaultWeight(int weight) { return weight == DefaultWeight; }
        internal static bool IsDefaultMax(int max) { return max == DefaultMax; }

        // Host: this moon's weight and daily limit for the spider. False if it is not in the moon's daytime list.
        internal static bool SetForLevel(SelectableLevel level, int weight, int most)
        {
            if (type == null || level == null || level.DaytimeEnemies == null) return false;
            type.MaxCount = most;
            bool found = false;
            foreach (SpawnableEnemyWithRarity e in level.DaytimeEnemies)
                if (e != null && e.enemyType == type) { e.rarity = weight; found = true; }
            return found;
        }
    }

    public partial class JumpingSpiderAI : EnemyAI
    {
        private GameObject model;
        private float nextMove;
        private bool laid;
        internal bool HasModel { get { return model != null; } }
        private SpiderLegs legs;
        private SpiderLife life;
        private SpiderStance stance;                                  // the body carried on its feet (JumpingSpiderStance.cs)
        private Renderer mapDot;                                      // its dot on the ship's radar map (RadarDots.cs)
        private bool dotFriendly;

        public override void Start()
        {
            try { model = JumperModel.WearOn(transform); }     // before base.Start, which collects the renderers it shows and hides
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: no model (" + e.Message + ")"); }
            try { if (model != null) { legs = new SpiderLegs(model.transform); if (!legs.Ready) Plugin.Log.LogWarning("Jumping Spider: the model's legs were not all found."); } }
            catch (Exception e) { legs = null; Plugin.Log.LogWarning("Jumping Spider: no walking legs (" + e.Message + ")"); }
            gameObject.hideFlags = HideFlags.None;
            var born = gameObject.GetComponent<Unity.Netcode.NetworkObject>();        // the copy keeps the hidden-prefab flags otherwise
            base.Start();
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            try { if (model != null) life = new SpiderLife(model.transform, legs, born != null ? born.NetworkObjectId : 0UL); }
            catch (Exception e) { life = null; Plugin.Log.LogWarning("Jumping Spider: no idle movement (" + e.Message + ")"); }
            if (model != null && legs != null && legs.Ready) stance = new SpiderStance(model.transform, legs);
            try { mapDot = EnemyDots.Attach(transform); }   // after base.Start, so the game's show/hide of enemy meshes leaves it alone
            catch (Exception e) { mapDot = null; Plugin.Log.LogWarning("Jumping Spider: no radar dot (" + e.Message + ")"); }
            Plugin.Dbg("Jumping Spider: appeared at " + transform.position.ToString("F1") + " (model=" + HasModel + ", owner=" + IsOwner + ", onNavMesh=" + (agent != null && agent.enabled && agent.isOnNavMesh) + ", AI nodes=" + (allAINodes != null ? allAINodes.Length : 0) + ", renderers=" + GetComponentsInChildren<Renderer>(true).Length + ").");
        }

        // ---- movement ----
        // The turn used to come in steps: the spider was re-aimed only 5 times a second, and the other games were told its direction only
        // after it had turned 6 degrees. Now the host turns it every frame at a steady rate and tells the others where it is and which way
        // it faces 20 times a second; they play that back a moment later, evenly in between.
        internal static float TurnRate = 200f;           // degrees per second
        private const float WalkSpeed = 2.7f, SendEvery = 0.05f, PlayBehind = 0.12f;
        internal const string MoveName = "HungToDry.JumpingSpiderMove";
        internal static readonly Dictionary<ulong, JumpingSpiderAI> All = new Dictionary<ulong, JumpingSpiderAI>();   // every jumper seen, by network id (destroyed ones read as null until pruned)
        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()      // destroyed ones out (each new jumper does this, so the list never outgrows the jumpers there are)
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, JumpingSpiderAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }
        private struct Snap { public float T; public Vector3 P; public float Yaw; }
        private readonly List<Snap> snaps = new List<Snap>();
        private PlayerControllerB watching;
        private float nextSend;

        public override void Update()
        {
            // off the ground (leaping, riding, on a trunk) the game must leave it alone: otherwise its update switches the navigation back
            // on every frame for the host, which drags the spider down to the ground
            // dead and limp: the game must not drag the enemy about on the other games (the body is not under it any more, but it is put
            // under the body when it lies still)
            inSpecialAnimation = isEnemyDead ? rag != null : (InFlight || mood == Mood.Latch || Posed);
            base.Update();
            LookTick();
            AttackUpdate();
            if (InFlight || mood == Mood.Latch || Posed) return;      // the leap or the ride places and turns it; the other games draw the arc themselves
            if (agent != null) agent.updateRotation = false;
            if (isEnemyDead || !IsOwner || StartOfRound.Instance == null) return;
            Vector3 want = Vector3.zero;
            if (Plotting) want = plotPoint - transform.position;             // looking over a rescue route (JumpingSpiderRescue.cs)
            else if (mood == Mood.Aim) want = hopTo - transform.position;
            else if (mood == Mood.Ready && victim != null) want = victim.transform.position - transform.position;
            else if ((mood == Mood.Coil || (mood == Mood.Stalk && agent != null && agent.velocity.sqrMagnitude < 0.3f)) && prey != null) want = PreyAt(prey) - transform.position;
            else if (mood == Mood.Eat) want = Vector3.zero;
            else if (mood == Mood.Guard) want = medicFor != null ? MedicFacing() : GuardFacing();
            else if (mood == Mood.Court && suitor != null && !suitor.isEnemyDead) want = suitor.transform.position - transform.position;
            else if (mood == Mood.Jam && jamBox != null) want = jamBox.transform.position - transform.position;
            else if (foe != null && !foe.isEnemyDead) want = SpiderFight.At(foe) - transform.position;   // a tarantula it is squaring up to (JumperTarantulaFight.cs)
            else if (mood == Mood.Warn && stareAt != null) want = stareAt.transform.position - transform.position;   // (JumpingSpiderWarn.cs)
            else if (DangerStands) want = dangerAt - transform.position;                    // where one of the crew died (JumpingSpiderDanger.cs)
            else if (CatLooking) want = catAt - transform.position;                          // a meowing cat (JumpingSpiderCats.cs)
            else if (watching != null && watching.isPlayerControlled && !watching.isPlayerDead) want = watching.transform.position - transform.position;
            else if (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f) want = agent.velocity;
            want.y = 0f;
            if (want.sqrMagnitude > 0.01f)
            {
                Quaternion to = Quaternion.LookRotation(want, Vector3.up);
                float off = Quaternion.Angle(Quaternion.Euler(0f, transform.eulerAngles.y, 0f), to);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, to, TurnRate * Time.deltaTime);
                // walking: slow down while still facing well away from where it is going, so it does not slide sideways
                // (running for shelter it keeps its running speed, slowed the same way)
                if (watching == null && foe == null && agent != null && Time.time >= fleeUntil && mood == Mood.Calm && !Recalled && !OnDamselfly) agent.speed = (ShelterRun ? ShelterSpeed : WalkSpeed) * Mathf.Clamp(1f - (off - 30f) / 120f, 0.25f, 1f);
            }
            if (Time.time >= nextSend) { nextSend = Time.time + SendEvery; SendMove(); }
        }

        private void SendMove()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(transform.position); w.WriteValueSafe(transform.eulerAngles.y); w.WriteValueSafe(InFacilityOnFoot);
                    nm.CustomMessagingManager.SendNamedMessageToAll(MoveName, w, Unity.Netcode.NetworkDelivery.UnreliableSequenced);
                }
            }
            catch (Exception) { }
        }

        internal static void OnMove(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; Vector3 p; float yaw; reader.ReadValueSafe(out id); reader.ReadValueSafe(out p); reader.ReadValueSafe(out yaw); bool inside; reader.ReadValueSafe(out inside);
                JumpingSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner) return;
                a.onFootInsideTold = inside;
                a.snaps.Add(new Snap { T = Time.time, P = p, Yaw = yaw });
                if (a.snaps.Count > 40) a.snaps.RemoveAt(0);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider movement message failed: " + e.Message); }
        }

        private void LateUpdate()
        {
            if (!IsOwner && !isEnemyDead && snaps.Count > 0)
            {
                float t = Time.time - PlayBehind;
                Snap a = snaps[0], b = snaps[0];
                for (int i = snaps.Count - 1; i >= 0; i--) if (snaps[i].T <= t) { a = snaps[i]; b = snaps[Mathf.Min(i + 1, snaps.Count - 1)]; break; }
                float k = b.T - a.T > 0.0001f ? Mathf.Clamp01((t - a.T) / (b.T - a.T)) : 1f;
                transform.position = Vector3.Lerp(a.P, b.P, k);
                transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(a.Yaw, b.Yaw, k), 0f);
            }
            AttackDraw();
            if (life != null && !isEnemyDead)
            {
                try { life.Tick(); }
                catch (Exception e) { life = null; Plugin.Log.LogWarning("Jumping Spider: the idle movement stopped (" + e.Message + ")"); }
            }
            if (legs != null && !isEnemyDead)
            {
                try { legs.Tick(); }
                catch (Exception e) { legs = null; Plugin.Log.LogWarning("Jumping Spider: the legs stopped (" + e.Message + ")"); }
            }
            if (stance != null && !isEnemyDead)
            {
                try { float t; float? touchdown = Touchdown(out t); stance.Tick(touchdown, t); }
                catch (Exception e) { stance.Rest(); stance = null; Plugin.Log.LogWarning("Jumping Spider: the stance stopped (" + e.Message + ")"); }
            }
            CarryDraw();
            if (mapDot != null && SpiderPet.Is(this) != dotFriendly) { dotFriendly = !dotFriendly; EnemyDots.Tint(mapDot, dotFriendly); }   // the named pet shows green
            if (!isEnemyDead) TrackBody();
            else if (rag != null && rag.Frozen && !rooted) { rooted = true; transform.position = rag.RestSpot; }
        }

        // Every frame, for the stance: a leap on to the ground (not on to a trunk, wall or head), or the landing just after one. Returns how
        // far below the landing spot the visible ground is (0 if there is none close by, as for a leap up at a player), and how far along it is.
        private float? Touchdown(out float t)
        {
            t = 1f;
            if (mood != Mood.Landed)
            {
                if (mood != Mood.Hop && mood != Mood.Air && mood != Mood.Drop && mood != Mood.Pounce) return null;
                t = Mathf.Clamp01((Time.time - moodAt) / leapDur);
            }
            RaycastHit g;
            bool hit = Physics.Raycast(leapTo + Vector3.up * 0.3f, Vector3.down, out g, 1.3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            return hit ? g.point.y - leapTo.y : 0f;
        }

        // ---- limp when dead (JumpingSpiderRagdoll.cs) ----
        private JumperRagdoll rag;
        private bool rooted, hitKnown;
        private Vector3 hitFrom, lastBody, bodyVel;
        private Transform bodyBone;

        // how fast the body is going, so a spider killed in the middle of a leap keeps going
        private void TrackBody()
        {
            if (model == null) return;
            if (bodyBone == null) { foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) if (t.name == "body") { bodyBone = t; break; } if (bodyBone == null) return; lastBody = bodyBone.position; }
            Vector3 p = bodyBone.position;
            if (Time.deltaTime > 0.0001f) bodyVel = Vector3.Lerp(bodyVel, (p - lastBody) / Time.deltaTime, 0.5f);
            lastBody = p;
        }

        private bool WillGoLimp(bool destroy)
        {
            if (destroy || model == null || !Plugin.JumpingSpiderRagdoll.Value) return false;
            StartOfRound s = StartOfRound.Instance;
            // on board while the ship is moving: the physics would not keep up with it, so it lies stiff as before
            if (s != null && (!s.shipHasLanded || s.shipIsLeaving) && s.shipBounds != null && s.shipBounds.bounds.Contains(transform.position)) return false;
            return true;
        }

        public override void OnDestroy()
        {
            if (rag != null && model != null) Destroy(model);       // no longer hung on the enemy, so it would stay behind
            ChuteGone();
            LetBodyGo();
            try { SpiderFetch.LetGo(this, "gone"); TripStop("gone"); } catch (Exception) { }
            base.OnDestroy();
        }

        public override void DoAIInterval()
        {
            if (AttackInterval()) return;
            if (!isEnemyDead && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                PlayerControllerB near = StudyNow() ?? SocialWatch();      // someone it stops for: studying them carry scrap, a greeting, or just a look
                watching = near;
                if (near != null)
                {
                    moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                    agent.speed = 0f; agent.ResetPath();
                    nextMove = Time.time + 1f;
                }
                else
                {
                    if (agent.speed <= 0f) agent.speed = WalkSpeed;
                    if (Time.time >= nextMove && allAINodes != null && allAINodes.Length > 0)
                    {
                        nextMove = Time.time + UnityEngine.Random.Range(4f, 10f);
                        if (!StowWeather.WalkToShip(this))           // flood or eclipse: its wandering leans toward the ship
                        {
                            // the AI nodes, and the spots on the way to the doors (JumpingSpiderEntrances.cs); one it has not been to
                            // yet first (JumpingSpiderVisits.cs)
                            WalkSomewhereNew(EntranceSpots.RoamPoints(allAINodes));
                        }
                    }
                }
            }
            base.DoAIInterval();   // sets the agent's destination and tells the other games where it is
        }

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            if (playerWhoHit == null && Time.time < blastSafeUntil) { turnedAsideFrame = Time.frameCount; return; }   // leapt clear of a jetpack about to blow (JumpingSpiderLatch.cs)
            if (playerWhoHit != null) { hitFrom = playerWhoHit.transform.position; hitKnown = true; }
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            if (SpiderPet.Is(this) && enemyHP > force) SpiderGrudge.Start(playerWhoHit);     // the named one remembers who, if it lives (JumpingSpiderGrudge.cs)
            if (mood == Mood.Latch || mood == Mood.Mount) dislodged = true;
            if (Posed && IsOwner && !AmbushTakesHit()) ComeDown("hit");
            NoDancingAfterHit();
            if (IsOwner) { FetchHit(); TripStop("hit"); }
            Provoke();
            enemyHP -= force;
            if (enemyHP <= 0 && IsOwner) KillEnemyOnOwnerClient();
        }

        private int turnedAsideFrame = -1;
        // A blow that does nothing must not wound either (BeastBleedCompat.cs). A player's blow has been through HitEnemy by then; a
        // blast, with no attacker, is asked about before it (seen in game), so while the jumper is safe from blasts no blow wounds it.
        internal bool BlowTurnedAside { get { return turnedAsideFrame == Time.frameCount || Time.time < blastSafeUntil; } }

        private bool deathWatched;

        public override void KillEnemy(bool destroy = false)
        {
            bool limp = !isEnemyDead && WillGoLimp(destroy);
            if (isEnemyDead == false) { if (IsOwner) { SpiderFetch.LetGo(this, "killed"); TripStop("killed"); } StopAttack(limp); if (IsOwner) SpiderPet.Died(this); }
            base.KillEnemy(destroy);
            if (limp && !laid && isEnemyDead && model != null)
            {
                Vector3 from = bodyBone != null ? bodyBone.position : transform.position;
                Vector3 push = hitKnown ? from - hitFrom : Vector3.zero;
                bool host = Unity.Netcode.NetworkManager.Singleton == null || Unity.Netcode.NetworkManager.Singleton.IsServer;
                rag = JumperRagdoll.Begin(model, NetworkObjectId, host, host ? bodyVel : Vector3.zero, push);
                if (rag != null) laid = true;
            }
            if (!laid && isEnemyDead && model != null)
            {
                laid = true;   // dead: on its back
                if (legs != null) legs.Rest();
                if (life != null) life.Rest();
                if (stance != null) { stance.Rest(); stance = null; }
                model.transform.localPosition = new Vector3(0f, 0.9f, 0f);       // turned over (180 degrees round z) the model would sit in the
                model.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);   // ground; lifted 0.9 m it lies on its back on top of it
            }
            if (isEnemyDead && model != null && !deathWatched)
            {
                deathWatched = true;
                if (rag == null) JumperDeadWatch.Begin(model);   // the stiff pose is set down on the floor; a ragdoll does that itself
            }
        }
    }
}
