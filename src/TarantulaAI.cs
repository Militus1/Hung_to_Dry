// The Tarantula Wolf Spider's own AI (Militus, 12 Dec 2026: "lets go all in"): an enemy class of its own, with no bunker spider
// underneath. It wears the tarantula's model and legs and moves its own way; hunting and the venom are in TarantulaAI.Hunt.cs, its
// burrow in TarantulaDen.cs. It never arrives by the game's own spawning (rarity 0): the mod places the moon's tarantulas.
//
// One body. A bunker spider is two things, an unseen body that walks the route and a seen one that chases it; here the model is a child
// of the walking body and cannot trail it. How it moves:
//  - gaits (creep, walk, run, charge), each a top speed; it gathers speed and brakes at its own rates instead of snapping to a speed
//  - it turns at a steady rate, slower the faster it goes, and holds back while it still faces well away from where it is going
//  - every game sets the model on the ground that is really under it, leaning with the slope
//  - the owner tells the other games where it is and which way it faces 20 times a second; they play that back a moment later
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class TarantulaEntity
    {
        internal const string PrefabName = "HungToDryWolfSpiderOwnAI";
        private static EnemyType type;
        internal static EnemyType Type { get { return type; } }

        // Only called when LethalLib is loaded (its types are only touched from here).
        internal static void Register()
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);

            type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = PrefabName;
            type.enemyName = TarantulaSpider.DisplayName;
            type.enemyPrefab = prefab;
            type.isOutsideEnemy = true;
            type.isDaytimeEnemy = false;
            type.normalizedTimeInDayToLeave = 1f;
            type.PowerLevel = 3f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = 2;
            type.probabilityCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.numberSpawnedFalloff = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.canDie = true;
            type.canBeStunned = true;
            type.canBeDestroyed = true;
            type.disableAnimatorWhenFar = false;
            type.WaterType = EnemyWaterType.LandOnly;
            type.audioClips = new AudioClip[0];
            type.miscAnimations = new MiscAnimation[0];

            // The agent only carries it along the route. Its speed is set every frame (TarantulaAI.Move), so its own acceleration is
            // high enough to follow that at once; it does not turn the spider (the spider turns itself).
            NavMeshAgent agent = prefab.AddComponent<NavMeshAgent>();
            agent.radius = 1.2f; agent.height = 1.6f; agent.speed = 0f; agent.angularSpeed = 0f; agent.acceleration = 60f;
            agent.stoppingDistance = 0.6f; agent.autoBraking = true;

            TarantulaAI ai = prefab.AddComponent<TarantulaAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            ai.AIIntervalTime = 0.2f;
            ai.updatePositionThreshold = 0.25f;
            ai.syncMovementSpeed = 0.2f;
            ai.enemyHP = TarantulaHunt.FullHP;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");
            ai.eye = Child(prefab.transform, "Eye", new Vector3(0f, 1.0f, 1.2f), -1);

            // what players hit
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, 0.8f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.4f, 1.5f, 3.4f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, 1.0f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = TarantulaSpider.DisplayName; node.subText = ""; node.nodeType = 1; node.maxRange = 30; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = TarantulaSpider.DisplayName;
            info.displayText = TarantulaSpider.DisplayName + "\n\nA large, fossorial ambush hunter. Rests at the mouth of its burrow by day and forages from dusk. Strongly photophobic once its eyes have adjusted to the dark." + "\n\nVenom causes collapse within seconds. Prey is carried home alive and is not eaten at once." + "\n\nIt may have a tough exoskeleton, but nothing enjoys being hit in the face with a shovel multiple times.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            // rarity 0: it never arrives by itself; TrapdoorMinimum places the moon's tarantulas
            LethalLib.Modules.Enemies.RegisterEnemy(type, 0, LethalLib.Modules.Levels.LevelTypes.None, LethalLib.Modules.Enemies.SpawnType.Outside, info);
            Plugin.Log.LogInfo("TarantulaAI: registered with LethalLib.");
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
            AudioSource a = Child(parent, name, new Vector3(0f, 0.8f, 0f), -1).gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 2f; a.maxDistance = 30f;
            return a;
        }
    }

    public partial class TarantulaAI : EnemyAI
    {
        // ---- the movement profile (all tunable while the game runs) ----
        internal enum Gait { Stand, Creep, Walk, Run, Charge }
        // Heavy and deliberate (Militus, 13 Dec 2026: "when it walks you can feel its weight, when it turns the legs need to properly
        // compensate for its size and inertia"): it gathers speed and sheds it slowly, turns slowly, and turns most of the way round
        // before it sets off. The first build's numbers are in brackets.
        internal static float CreepSpeed = 0.7f, WalkSpeed = 5f, RunSpeed = 6.5f, ChargeSpeed = 8.5f;   // metres a second (walk 3.0, then 1.3 on 13 Dec; 5 picked by Militus live on 14 Dec; run = the old tarantula's hunt speed)
        internal static float SpeedUp = 4.5f, Brake = 9f;               // metres a second, each second (7, 14): it stops quicker than it starts
        internal static float TurnSlow = 100f, TurnFast = 50f;          // degrees a second standing or creeping, and at a full charge (150, 80)
        internal static float TurnHoldFrom = 20f, TurnHoldOver = 70f;   // facing this far off its way it starts holding back; this much further and it barely moves (25, 90)
        // Its weight shows in the body: the nose lifts as it gathers speed and dips as it brakes, and it leans into a turn it takes at speed.
        internal static float SurgeLean = 1.1f, SurgeLeanMax = 6f;      // degrees of pitch for each metre a second, each second, of speeding up or braking; at most
        internal static float SwingLean = 0.1f, SwingLeanMax = 7f;      // degrees of roll for each degree a second of turning, at running speed; at most (0.05 at first: a running turn rolled under 2 degrees)
        internal static float BraceTurn = 70f, BraceGain = 8f, BraceQuick = 2.5f, BraceCrouch = 0.05f;   // bracing: turn rate (deg/s) and speed change (m/s/s) that count as full; how fast it sets and releases; how far the body sinks (model units) at full
        private float brace;

        // Room to the sides (Militus, 13 Dec: "make enough room for its legs to not clip into things"; entry 155 parts 1-2). Every game,
        // five times a second: how far it is to the left and to the right to anything level with its legs (a physics ray, which stops at a
        // wall, a post or a crate). Its width there against its foot span gives Squeeze 0..1: 0 = room for the whole span, 1 = only room for the body.
        // Squeezing it draws the legs in, sinks the body and (owner) slows it. Gaps narrower than the body are not avoided yet.
        internal static float RoomStep = 0.4f, RoomLength = 0.4f, HoldFor = 0.8f;   // spacing of the room samples along its length; how far each way (share of the foot span); how long the narrowest stance is held after the room opens
        internal static float RoomHeight = 1.2f, FitMargin = 0.9f, MinStance = 0.3f;   // metres up the rays go; the stance is this share of the gap; narrowest stance (share of the span)
        internal static float SqueezeSlow = 0.55f, SqueezeCrouch = 0.1f, BodyShare = 0.35f, SqueezeSmooth = 4f;
        private float stance = 1f, stanceWant = 1f, stanceHold = 1f, holdUntil; private float? bodyGround; private float squeeze, squeezeWant, squeezeAt, squeezeLogAt;
        private void Room(float dt)
        {
            if (Time.time >= squeezeAt)
            {
                squeezeAt = Time.time + 0.2f;
                float span = TarantulaModel.FeetAcross, reach = span * 0.5f + 0.5f;
                Vector3 p = transform.position + Vector3.up * RoomHeight; StartOfRound sor = StartOfRound.Instance;
                int mask = (sor != null ? sor.collidersAndRoomMaskAndDefault : ~0) & ~LegGround.TreeLayerMask;
                // walls, posts and crates level with its legs, by ray (not the navmesh edge: that is also where a drop begins, which the legs can hang over)
                float left = Clear(p, -transform.right, reach, mask), right = Clear(p, transform.right, reach, mask);
                float width = left + right, body = span * BodyShare;
                // The tightest room anywhere along the length of its legs, in steps of RoomStep (a frame is only about half a metre thick, so
                // samples further apart than that miss it: tarmove17 stood in a doorway with the legs through the wall). Also logged: the room 1.5 m
                // ahead and behind.
                float wAhead = 0f, wBehind = 0f, wMin = width, reachFwd = span * RoomLength;
                for (float z = -reachFwd; z <= reachFwd + 0.01f; z += RoomStep)
                {
                    Vector3 pz = p + transform.forward * z;
                    float w = Clear(pz, -transform.right, reach, mask) + Clear(pz, transform.right, reach, mask);
                    wMin = Mathf.Min(wMin, w);
                    if (Mathf.Abs(z - 1.5f) < RoomStep * 0.5f) wAhead = w;
                    if (Mathf.Abs(z + 1.5f) < RoomStep * 0.5f) wBehind = w;
                }
                width = wMin;
                if (NearDen) width = span;          // its own mound is no tight gap
                squeezeWant = Mathf.Clamp01((span - width) / Mathf.Max(0.1f, span - body));
                stanceWant = Mathf.Clamp(width * FitMargin / span, MinStance, 1f);   // the legs fold to fit the gap, down to MinStance of the span
                if (LegLog && (squeezeWant > 0f || wAhead < span * 0.9f || wBehind < span * 0.9f) && Time.time >= squeezeLogAt) { squeezeLogAt = Time.time + 1f; Plugin.Log.LogInfo("[TAISQUEEZE] room left " + left.ToString("0.0") + " right " + right.ToString("0.0") + " m, width " + width.ToString("0.0") + " of span " + span.ToString("0.0") + " (body " + body.ToString("0.0") + "; 1.5 m ahead " + wAhead.ToString("0.0") + ", 1.5 m behind " + wBehind.ToString("0.0") + "): squeeze " + squeezeWant.ToString("0.00") + " stance " + stanceWant.ToString("0.00")); }
            }
            // the narrowest stance is held a moment after the room opens up, so the trailing feet are through before the legs spread again
            if (stanceWant <= stanceHold || Time.time >= holdUntil) { stanceHold = stanceWant; if (stanceWant < 1f) holdUntil = Time.time + HoldFor; }
            stance = Mathf.Lerp(stance, stanceHold, 1f - Mathf.Exp(-SqueezeSmooth * dt));
            squeeze = Mathf.Lerp(squeeze, squeezeWant, 1f - Mathf.Exp(-SqueezeSmooth * dt));
        }

        // how far along 'dir' the way is clear, up to 'reach'
        private static float Clear(Vector3 from, Vector3 dir, float reach, int mask)
        {
            RaycastHit h;
            // ground rising into the ray is not a wall: the legs stand on it (a Vow bank was read as a narrow gap and folded them)
            return Physics.Raycast(from, dir, out h, reach, mask, QueryTriggerInteraction.Ignore) && h.normal.y <= WallUp ? h.distance : reach;
        }

        internal static float WeightQuick = 3f;                         // how fast those leans build and fade (lower: more ponderous)
        // Stance (Militus, 13 Dec 2026: "the main body could probably be positioned a bit higher to give it a much more imposing look"):
        // how much higher than before the body is carried on its legs, in model units (the feet stay on the ground).
        internal static float StandHigh = 0.42f;      // (0.08 at first. Militus, 13 Dec 2026: its belly at least waist high to a player, 1.25 m: worked out at 0.35 for the front body and 0.43 for the abdomen, with the legs still bent at 0.5)
        // Its feet look for the ground themselves (Militus, 13 Dec 2026: "the raycasts on the feet need to bring the legs down until the
        // feet touch the ground no matter how high the body lifts up"): one ray straight down under each foot's spot. Not the leg
        // terrain feel (walls, edges, banks), which stays off.
        internal static bool FootRays = true;
        internal static float JointSpeed = 540f;      // the fastest a leg joint turns, degrees a second (0 = no limit). A normal step peaks near 600.
        internal static float JointEase = 30f;
        internal static float EdgeStep = 0.8f;        // metres the two sides of the middle may differ and still be one straight slope
        internal static float WallUp = 0.5f;          // a surface whose normal points up more than this is ground to walk on, not a wall (0.5 = 60 degrees)
        internal static bool FrontFeelers = true;   // the front pair feels ahead and the other six walk (TarantulaLegs.FrontFeel)
        internal static float RoamRadius = 30f, RoamRestMin = 2f, RoamRestMax = 6f;
        internal const float AirOver = 0.5f;           // metres the body is over the ground under it before it counts as in the air
        internal static float MaxLean = 56f, MaxLift = 0.6f, LeanQuick = 6f;   // the model on the ground under it: degrees, metres, how fast it settles

        internal enum State { Roam, Ordered, Follow, Lurk, Hunt, Fetch, Hold }
        internal State Now = State.Lurk;
        internal Gait Pace = Gait.Walk;
        internal float SpeedNow { get { return speedNow; } }
        internal bool HasModel { get { return model != null; } }
        internal Transform ModelRoot { get { return model != null ? model.transform : null; } }
        internal bool LegsReady { get { return legs != null && legs.Ready; } }
        internal int SnapCount { get { return snaps.Count; } }

        private GameObject model;
        private TarantulaLegs legs;
        private Renderer mapDot;
        private bool laid;
        private Vector3 home;
        private float speedNow, restUntil;
        private bool hasGoal;
        private float lift, pitch, roll;

        internal static readonly Dictionary<ulong, TarantulaAI> All = new Dictionary<ulong, TarantulaAI>();
        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, TarantulaAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }

        public override void Start()
        {
            // LethalLib's prefab is marked 'hide and don't save' and a spawned spider inherits that: Unity then leaves it out of FindObjectsOfType
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            try { model = TarantulaModel.WearOn(transform); }     // before base.Start, which collects the renderers the game shows and hides
            catch (Exception e) { Plugin.Log.LogWarning("TarantulaAI: no model (" + e.Message + ")"); }
            try { if (model != null) { legs = new TarantulaLegs(model.transform); legs.Planted = Footstep; } }
            catch (Exception e) { legs = null; Plugin.Log.LogWarning("TarantulaAI: no walking legs (" + e.Message + ")"); }
            base.Start();
            TarantulaVenom.Ended += OnVenomEnded;
            TarantulaVenom.Chomped += OnChomped;
            TarantulaVenom.TornFree += OnTornFree;
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            try { mapDot = EnemyDots.Attach(transform); }
            catch (Exception e) { mapDot = null; Plugin.Log.LogWarning("TarantulaAI: no radar dot (" + e.Message + ")"); }
            home = transform.position; homeYaw = transform.eulerAngles.y;
            KeyValuePair<Vector3, float> told;
            float? toldYaw = null;
            if (NetworkObject != null && sentHomes.TryGetValue(NetworkObjectId, out told)) { home = told.Key; toldYaw = told.Value; sentHomes.Remove(NetworkObjectId); }
            try { BuildDen(toldYaw); }
            catch (Exception e) { RemoveDen(); Plugin.Log.LogWarning("TarantulaAI: no burrow (" + e + ")"); }
            Plugin.Log.LogInfo("TarantulaAI: appeared at " + transform.position.ToString("F1") + " (model=" + HasModel + ", legs=" + LegsReady + ", owner=" + IsOwner
                + ", onNavMesh=" + (agent != null && agent.enabled && agent.isOnNavMesh) + ").");
        }

        internal static float TopSpeed(Gait g)
        {
            switch (g)
            {
                case Gait.Creep: return CreepSpeed;
                case Gait.Walk: return WalkSpeed;
                case Gait.Run: return RunSpeed;
                case Gait.Charge: return ChargeSpeed;
                default: return 0f;
            }
        }

        // Test and later stages: go there at that pace (owner only).
        internal bool Order(Vector3 to, Gait pace)
        {
            NavMeshHit hit;
            if (!IsOwner || isEnemyDead || !NavMesh.SamplePosition(to, out hit, 6f, NavMesh.AllAreas)) return false;
            CancelFeel(); SetPhase(Attack.None); Now = State.Ordered; Pace = pace; hasGoal = true;
            SetDestinationToPosition(hit.position);
            return true;
        }

        // Test (Militus, 13 Dec 2026: "a testkit command to tell the tarantula to walk towards the nearest player"): the nearest living
        // player to it, wherever they are.
        internal PlayerControllerB NearestPlayer()
        {
            PlayerControllerB best = null; float bestD = float.MaxValue;
            if (StartOfRound.Instance == null) return null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // Keeps walking after the nearest player (picked afresh as it goes) until told otherwise. It does nothing when it gets there.
        internal bool Follow(Gait pace)
        {
            if (!IsOwner || isEnemyDead) return false;
            CancelFeel(); SetPhase(Attack.None); Now = State.Follow; Pace = pace;
            return true;
        }

        internal void BackToRoaming() { CancelFeel(); SetPhase(Attack.None); Now = State.Roam; Pace = Gait.Walk; hasGoal = false; restUntil = Time.time + 1f; }

        // Owner, about five times a second: where it goes.
        public override void DoAIInterval()
        {
            base.DoAIInterval();
            if (isEnemyDead || StartOfRound.Instance == null || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (Now >= State.Lurk && TornadoHide()) return;  // a Tornado Watch tornado: down the burrow, over everything else (TarantulaAI.Tornado.cs)
            if (FightHasIt) return;                         // squaring up to a jumping spider (TarantulaAI.Fight.cs)
            if (Regain()) return;                           // its route was wiped under it (TarantulaFeelers.cs)
            if (Feeling) { FeelInterval(); return; }    // recoiling or on a detour (TarantulaFeelers.cs)
            bool arrived = hasGoal && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f;
            if (Now == State.Ordered) { if (arrived) hasGoal = false; return; }    // it stands where it was sent until told otherwise
            if (Now == State.Follow)
            {
                PlayerControllerB p = NearestPlayer();
                NavMeshHit near;
                // (it stops a body's length short of them: it has nothing to do there yet)
                if (p != null && (p.transform.position - transform.position).magnitude > 3.5f && NavMesh.SamplePosition(p.transform.position, out near, 6f, NavMesh.AllAreas)) { hasGoal = true; SetDestinationToPosition(near.position); }
                else hasGoal = false;
                return;
            }
            if (Now >= State.Lurk) { HuntInterval(arrived); return; }
            if (arrived) { felt.Clear(); hasGoal = false; restUntil = Time.time + UnityEngine.Random.Range(RoamRestMin, RoamRestMax); }
            if (!hasGoal && Time.time >= restUntil && RoundManager.Instance != null)
            {
                Vector3 to = RoundManager.Instance.GetRandomNavMeshPositionInRadius(home, RoamRadius);
                Pace = Gait.Walk; hasGoal = true;
                SetDestinationToPosition(to);
            }
        }

        public override void Update()
        {
            base.Update();
            ThrashFrame();
            if (agent != null) agent.updateRotation = false;
            if (isEnemyDead || !IsOwner || StartOfRound.Instance == null) return;
            HuntFrame(Time.deltaTime);
            Move(Time.deltaTime);
            Stuck(Time.deltaTime);
            if (Time.time >= nextSend) { nextSend = Time.time + SendEvery; SendMove(); }
        }

        // Owner, every frame: its speed and its facing.
        private void Move(float dt)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) { speedNow = 0f; return; }
            if (boarded) return;                            // aboard the ship: moved by hand (BoardFrame)
            if (FightMove(dt)) return;
            if (Phase != Attack.None) { speedNow = 0f; agent.speed = 0f; agent.velocity = Vector3.zero; return; }     // (HuntFrame moves it)
            bool stunned = stunNormalizedTimer > 0f;
            if (recoiling) { if (stunned) CancelFeel(); else { Recoil(dt); return; } }
            // The way to go is read from the route (its next corner), not from the agent's wanted velocity: that is its speed times a
            // direction, and its speed is what is being worked out here. At a standstill it read nought and the spider never set off
            // (first game test, 13 Dec 2026).
            // It aims a little way along the route, in the middle of the room there is (TarantulaGap.cs), not at the route's next corner.
            Vector3 way = agent.hasPath ? Aim() - transform.position : Vector3.zero; way.y = 0f;
            way = AroundOthers(way);
            bool going = hasGoal && !stunned && !agent.pathPending && way.sqrMagnitude > 0.01f;
            float off = 0f;
            // at home, waiting or holding someone: it turns back to face out the way it did
            if (!going && (Now == State.Lurk || Now == State.Hold) && (home - transform.position).sqrMagnitude < HomeWithin * HomeWithin * 4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, homeYaw, 0f), TurnSlow * dt);
            if (going)
            {
                Quaternion to = Quaternion.LookRotation(way, Vector3.up);
                Quaternion flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                float top = Mathf.Max(ChargeSpeed, 0.1f);
                float rate = Mathf.Lerp(TurnSlow, TurnFast, Mathf.Clamp01(speedNow / top));
                transform.rotation = Quaternion.RotateTowards(flat, to, rate * dt);
                off = Quaternion.Angle(transform.rotation, to);
                Feel(off);
            }
            // it holds back while it still faces away from where it is going, so it turns on the spot and does not slide sideways
            float want = going ? TopSpeed(Pace) * Mathf.Clamp(1f - (off - TurnHoldFrom) / Mathf.Max(TurnHoldOver, 1f), 0.1f, 1f) : 0f;
            want *= Mathf.Lerp(1f, SqueezeSlow, squeeze);        // tight room: creep
            want *= Mathf.Lerp(1f, TarantulaHunt.TiredSlow, tiredW);   // worn out after its leaps
            if (Now == State.Fetch && prey != null && TarantulaVenom.Staggering(prey))     // its venom is working: it goes slower (TarantulaVenomSlowPercent)
                want *= 1f - Mathf.Clamp(Plugin.TarantulaVenomSlowPercent.Value, 0f, 90f) / 100f;
            // it slows over the last metre
            if (going && !agent.pathPending) want *= Mathf.Clamp(agent.remainingDistance - agent.stoppingDistance, 0.25f, 1f);
            speedNow = Mathf.MoveTowards(speedNow, want, (want > speedNow ? SpeedUp : Brake) * dt);
            // The agent's own steering would pull it back to the route's corners, so it is moved by hand; Move keeps it on the
            // navmesh. A link between two pieces of ground (a drop or a jump inside a facility) only the agent can cross.
            if (AtLink()) agent.speed = speedNow;
            else
            {
                agent.speed = 0f; agent.velocity = Vector3.zero;
                if (going && speedNow > 0f) agent.Move(way.normalized * (speedNow * dt));
            }
            GapReadOut();
        }

        // ---- the other games ----
        internal const string MoveName = "HungToDry.TarantulaAIMove";
        private const float SendEvery = 0.05f, PlayBehind = 0.12f;
        private struct Snap { public float T; public Vector3 P; public float Yaw; public byte Feel; public Attack Phase; public bool Tired; public byte Carried; public byte Roar; public byte Post; public bool Stunned; }
        private readonly List<Snap> snaps = new List<Snap>();
        private float nextSend;

        private void SendMove()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(transform.position); w.WriteValueSafe(transform.eulerAngles.y); w.WriteValueSafe(feelCode); w.WriteValueSafe((byte)((byte)Phase | (Tired ? 0x80 : 0) | (stunNormalizedTimer > 0f ? 0x40 : 0) | (Shading ? 0x08 : 0) | PostureBits())); w.WriteValueSafe(carriedId); w.WriteValueSafe(roarCount); w.WriteValueSafe((byte)ApiActivity); w.WriteValueSafe((byte)Mathf.Clamp(enemyHP, 0, 255));
                    nm.CustomMessagingManager.SendNamedMessageToAll(MoveName, w, Unity.Netcode.NetworkDelivery.UnreliableSequenced);
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        internal static void OnMove(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; Vector3 p; float yaw; reader.ReadValueSafe(out id); reader.ReadValueSafe(out p); reader.ReadValueSafe(out yaw); byte feel; reader.ReadValueSafe(out feel); byte phase; reader.ReadValueSafe(out phase); byte carried; reader.ReadValueSafe(out carried); byte roar; reader.ReadValueSafe(out roar); byte doing, hp; reader.ReadValueSafe(out doing); reader.ReadValueSafe(out hp);
                TarantulaAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner) return;
                a.apiDoing = doing; a.apiHp = hp; a.shadeRemote = (phase & 0x08) != 0;
                a.snaps.Add(new Snap { T = Time.time, P = p, Yaw = yaw, Feel = feel, Phase = (Attack)(phase & 0x07), Tired = (phase & 0x80) != 0, Post = (byte)(phase & 0x30), Stunned = (phase & 0x40) != 0, Carried = carried, Roar = roar });
                if (a.snaps.Count > 40) a.snaps.RemoveAt(0);
            }
            catch (Exception e) { Plugin.Log.LogWarning("TarantulaAI movement message failed: " + e.Message); }
        }

        // Not the owner: where the owner had it a moment ago, evenly in between what was sent.
        private void PlayBack()
        {
            if (snaps.Count == 0) return;
            float t = Time.time - PlayBehind;
            while (snaps.Count > 2 && snaps[1].T <= t) snaps.RemoveAt(0);
            Snap a = snaps[0];
            Vector3 p = a.P; float yaw = a.Yaw; feelCode = a.Feel; SetPhase(a.Phase); tiredRemote = a.Tired; postureRemote = a.Post; carriedId = a.Carried; stunRemote = a.Stunned; HearRoar(a.Roar);
            if (snaps.Count > 1 && t > a.T)
            {
                Snap b = snaps[1];
                float k = Mathf.Clamp01((t - a.T) / Mathf.Max(0.001f, b.T - a.T));
                p = Vector3.Lerp(a.P, b.P, k); yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, k);
            }
            transform.position = p; transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            serverPosition = p;
        }

        private bool inAir;       // the body is well over the ground under it (a leap over the ship's railing): the legs take their air pose
        // Every game: the model on the ground that is really under it (the route runs a little above the ground and cuts across dips).
        private void Ground(float dt)
        {
            float wantLift = 0f, wantPitch = 0f, wantRoll = 0f;
            StartOfRound sor = StartOfRound.Instance;
            bodyGround = null; inAir = false;
            if (sor != null)
            {
                int mask = sor.collidersAndRoomMaskAndDefault;
                float half = TarantulaModel.FeetAcross * 0.3f;
                Vector3 at = transform.position, fwd = transform.forward, right = transform.right;
                float c = 0, f = 0, b = 0, l = 0, r = 0; gSamples = false; bool cOk = Under(at, mask, out c); if (cOk) bodyGround = c;
                Vector3 face = Vector3.up; float floor = at.y;
                if (cOk) { RaycastHit under; if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out under, 4f, mask, QueryTriggerInteraction.Ignore)) face = under.normal; floor = Mathf.Max(at.y, c); }
                if (cOk && Beside(at, floor, face, fwd * half, mask, out f) && Beside(at, floor, face, -fwd * half, mask, out b) && Beside(at, floor, face, -right * half, mask, out l) && Beside(at, floor, face, right * half, mask, out r))
                {
                    wantLift = Mathf.Clamp((c + f + b + l + r) / 5f - at.y, -MaxLift, MaxLift);
                    wantPitch = -Lean(c, f, b, half);
                    // (a turn about the forward axis lifts the RIGHT side: higher ground on the right is a positive roll. It was the other
                    // way round in the first build; the ramp test went straight up and only showed the pitch.)
                    wantRoll = Lean(c, r, l, half);
                    gSamples = true; gC = c; gF = f; gB = b; gL = l; gR = r; gAt = at.y;
                }
                // Carried on its feet (only with the leg terrain feel on): where the feet have found ground, the body's height and lean
                // come from the plane through them.
                float fh = 0f, fa = 0f, fr = 0f;
                if (legs != null) { legs.PlaneOk = cOk && gSamples; legs.PlaneH = c - at.y; legs.PlaneA = Mathf.Tan(-wantPitch * Mathf.Deg2Rad); legs.PlaneR = Mathf.Tan(wantRoll * Mathf.Deg2Rad); }
                carried = FeetCarry && TarantulaLegs.TerrainFeel && legs != null && legs.Ready && legs.FeetPlane(at, fwd, right, cOk ? (float?)c : null, out fh, out fa, out fr);
                gFh = fh; gFa = fa; gFr = fr; gWantP = wantPitch; gWantR = wantRoll;
                if (carried)
                {
                    // The feet may not pull the body further below the ground right under it than CarryDown (tarmove13 test: on a ramp's foot
                    // and at a deck edge the plane through feet that were still low or past the edge put it 0.4 to 0.8 m down for a moment).
                    wantLift = Mathf.Clamp(fh, cOk ? c - at.y - CarryDown : -1f, 1f);
                    if (LegLog && fh < -0.3f && Time.time >= dipAt) { dipAt = Time.time + 0.25f; Plugin.Log.LogInfo("[TAIDIP] base y " + at.y.ToString("0.00") + " body ground y " + (cOk ? c.ToString("0.00") : "none") + " feet plane h " + fh.ToString("0.00") + " clamped to " + wantLift.ToString("0.00") + " centre ground " + (cOk ? (c - at.y).ToString("0.00") : "none") + " feet:" + legs.FeetDump(at)); }
                    wantPitch = Mathf.Clamp(-Mathf.Atan(fa) * Mathf.Rad2Deg, -MaxLean, MaxLean);
                    wantRoll = Mathf.Clamp(Mathf.Atan(fr) * Mathf.Rad2Deg, -MaxLean, MaxLean);
                }
                // in the air (over the ship's railing, TarantulaAI.Board.cs): the body is where the leap has put it, not pushed down to the ground
                inAir = cOk && at.y - c > AirOver;
                if (inAir) { wantLift = 0f; wantPitch = 0f; wantRoll = 0f; }
            }
            float k = 1f - Mathf.Exp(-LeanQuick * dt);
            lift = Mathf.Lerp(lift, wantLift, k); pitch = Mathf.Lerp(pitch, wantPitch, k); roll = Mathf.Lerp(roll, wantRoll, k);
            Weight(dt); Room(dt);
            float stand = StandHigh + Posture(dt);
            if (InFight) surge = swing = brace = 0f;      // (the fight has its own poses)
            float leap = AttackPose(dt), hurtDip, hurtPitch;
            ShadeFrame(dt);
            NipFrame(dt);
            HurtPose(dt, out hurtDip, out hurtPitch);
            if (legs != null) { legs.Brace = brace; legs.Squeeze = squeeze; legs.Stance = stance; legs.BodyGround = bodyGround; legs.StandHigh = stand; legs.GroundRay = FootRays; legs.FrontFeel = FrontFeelers; legs.JointSpeed = JointSpeed; legs.JointEase = JointEase; }      // the feet reach that much further down, so they stay on the ground under the raised body
            model.transform.localPosition = new Vector3(0f, leap + lift + (stand - BraceCrouch * brace - SqueezeCrouch * squeeze - TarantulaHunt.TiredCrouch * TiredWeight(dt) + hurtDip) * TarantulaModel.WearScale, flickPush);
            model.transform.localRotation = Quaternion.Euler(pitch + surge + flickPitch - RearAngle * rearW + ChewPose() + tellPitch + hurtPitch, 0f, roll + swing + tellRoll);
            FeelPose(dt);
            SitPose(dt);
            SpiderFight.Pose(this, model.transform, legs);
            // whoever hangs in its mouth is not shaken with it (their view goes with their body): the mouth stays where this frame's pose put it
            bool full = mouth != null && attachedId != Nobody;
            Vector3 heldAt = full ? mouth.position : Vector3.zero; Quaternion heldTurn = full ? mouth.rotation : Quaternion.identity;
            zap.Apply(this, model.transform, 0.07f);      // the feet stay planted: the legs are solved after this (LateUpdate)
            if (full) mouth.SetPositionAndRotation(heldAt, heldTurn);
            LegStats();
        }

        // Every game, from how the body itself has just moved (so the other games show it without being told): how hard it is speeding
        // up or braking, and how fast it is turning.
        private float surge, swing, wSpeed, wYaw; private Vector3 wLast; private bool wHas;
        private void Weight(float dt)
        {
            if (dt <= 0f) return;
            Vector3 now = transform.position; float yaw = transform.eulerAngles.y;
            float wantSurge = 0f, wantSwing = 0f;
            if (wHas)
            {
                Vector3 d = now - wLast; d.y = 0f;
                float speed = Vector3.Dot(d, transform.forward) / dt;
                float gain = Mathf.Clamp((speed - wSpeed) / dt, -30f, 30f), turn = Mathf.Clamp(Mathf.DeltaAngle(wYaw, yaw) / dt, -400f, 400f);
                wantSurge = Mathf.Clamp(-gain * SurgeLean, -SurgeLeanMax, SurgeLeanMax);                                   // speeding up: nose up
                wantSwing = Mathf.Clamp(-turn * SwingLean * Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(RunSpeed, 0.1f)), -SwingLeanMax, SwingLeanMax);   // turning right: right side down
                wSpeed = speed;
                brace = Mathf.Lerp(brace, Mathf.Clamp01(Mathf.Max(Mathf.Abs(turn) / BraceTurn, Mathf.Abs(gain) / BraceGain)), 1f - Mathf.Exp(-BraceQuick * dt));
            }
            wLast = now; wYaw = yaw; wHas = true;
            float k = 1f - Mathf.Exp(-WeightQuick * dt);
            surge = Mathf.Lerp(surge, wantSurge, k); swing = Mathf.Lerp(swing, wantSwing, k);
        }

        // The lean (degrees, positive when 'hi' is higher than 'lo') from the ground under the middle and a sample either side.
        // A straight slope rises about as much on one side of the middle as on the other, however steep. A ledge or a ramp's side
        // does not: then the flatter side alone gives the lean. (Militus, 14 Dec 2026, on a Vow bank: the old rule, "drop any sample
        // over 0.9 m from the middle", threw away both sides of a 34 degree slope and left the body level.)
        private static float Lean(float mid, float hi, float lo, float half)
        {
            float up = hi - mid, down = mid - lo;
            float rise;
            if (Mathf.Abs(up - down) <= EdgeStep) rise = (up + down) * 0.5f;      // one straight slope: both sides
            else rise = Mathf.Abs(up) < Mathf.Abs(down) ? up : down;              // an edge: the flatter side alone
            return Mathf.Clamp(Mathf.Atan(rise / half) * Mathf.Rad2Deg, -MaxLean, MaxLean);
        }

        // The ground 'off' to one side of the middle. Up a slope the look starts as much higher as the ground under the middle
        // rises that way: from 1.5 m above the body's base it began inside the hill on anything over 40 degrees, a ray that starts
        // inside a collider does not hit it, and the body stayed level (Vow, 14 Dec 2026: most uphill looks found nothing).
        private static bool Beside(Vector3 at, float floor, Vector3 face, Vector3 off, int mask, out float y)
        {
            float rise = face.y > 0.1f ? -(face.x * off.x + face.z * off.z) / face.y : 0f;
            Vector3 p = at + off;
            if (rise > 0f) p.y = floor + Mathf.Min(rise, off.magnitude * Mathf.Tan(MaxLean * Mathf.Deg2Rad));
            return Under(p, mask, out y);
        }

        private static bool Under(Vector3 at, int mask, out float y)
        {
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 5f, mask, QueryTriggerInteraction.Ignore)) { y = hit.point.y; return true; }
            y = at.y; return false;
        }

        // Test read-out, every 2 s while LegLog is on (tag [TAILEGS]): what the feet and the body did. For finding out why the legs
        // flailed on Vow's banks on 7 Dec 2026 (never found at the time).
        internal static bool FeetCarry = true, LegLog;
        internal static float CarryDown = 0.25f; private float dipAt; private bool carried, gSamples; private float gC, gF, gB, gL, gR, gAt, gFh, gFa, gFr, gWantP, gWantR;
        private float statAt, statTravel, statLiftMin, statLiftMax, statLeanMax; private Vector3 statLast; private bool statHas;
        private void LegStats()
        {
            if (!LegLog || legs == null) { statHas = false; return; }
            Vector3 now = transform.position;
            if (statHas) statTravel += new Vector2(now.x - statLast.x, now.z - statLast.z).magnitude;
            else { statLiftMin = lift; statLiftMax = lift; statLeanMax = 0f; statTravel = 0f; statAt = Time.time; }
            statLast = now; statHas = true;
            statLiftMin = Mathf.Min(statLiftMin, lift); statLiftMax = Mathf.Max(statLiftMax, lift);
            statLeanMax = Mathf.Max(statLeanMax, Mathf.Max(Mathf.Abs(pitch), Mathf.Abs(roll)));
            if (Time.time - statAt < 2f) return;
            TarantulaLegs.Stats s = legs.Stat;
            string perStep = "";
            if (s.CycleN > 0)
                perStep = ", per step (n " + s.CycleN + ") foot moves " + (s.TravelSum / s.CycleN).ToString("0.00") + " m, leg cycle " + (s.CycleSum / s.CycleN).ToString("0.00")
                    + " s, step lasts " + (s.SwingSum / s.CycleN).ToString("0.00") + " s, body speed " + (s.SpeedSum / s.CycleN).ToString("0.0")
                    + " m/s, so a planted foot is left behind by about " + ((s.CycleSum - s.SwingSum) / s.CycleN * s.SpeedSum / s.CycleN).ToString("0.00") + " m";
            Plugin.Log.LogInfo("[TAILEGS] 2s at " + now.ToString("F0") + " feel=" + TarantulaLegs.TerrainFeel + " carried=" + carried + " walked " + statTravel.ToString("0.0")
                + " m, steps asked " + s.Tried + ", taken " + s.Steps + ", at a wall " + s.Braced + ", held in place (no new spot) " + s.Held
                + ", furthest a foot lagged its spot " + s.Lag.ToString("0.00") + " m (" + s.LagLeg + "), emergency steps " + s.Emerg + ", wave-gated frames " + s.Gated
                + ", beyond leg reach " + s.Over + " of " + s.LegFrames + " leg-frames (most " + s.OverMax.ToString("0.00") + " m, " + s.OverLeg + ")" + perStep
                + ", lift-offs within " + (TarantulaLegs.SimWindow * 1000f).ToString("0") + " ms of another: adjacent " + s.SimAdj + ", opposite " + s.SimOpp + ", other " + s.SimOther + " (last " + s.SimLast + "), most legs in the air " + s.MaxAir
                + " [gaitwave " + TarantulaLegs.GaitWave + " trackblend " + TarantulaLegs.TrackBlend + " stridereach " + TarantulaLegs.StrideReach + " steptime " + TarantulaLegs.StepTime + "]"
                + ", highest landing " + s.High.ToString("0.00")
                + " m above base; body lift " + statLiftMin.ToString("0.00") + ".." + statLiftMax.ToString("0.00") + " m, biggest lean " + statLeanMax.ToString("0") + " deg; " + legs.HipReport());
            Plugin.Log.LogInfo("[TAIGROUND] brace " + brace.ToString("0.00") + " squeeze " + squeeze.ToString("0.00") + " samples ok=" + gSamples + " ground under: centre " + (gC - gAt).ToString("0.00") + " front " + (gF - gAt).ToString("0.00") + " back " + (gB - gAt).ToString("0.00") + " left " + (gL - gAt).ToString("0.00") + " right " + (gR - gAt).ToString("0.00") + " (m vs body base); ground-wanted pitch " + gWantP.ToString("0.0") + " roll " + gWantR.ToString("0.0") + " (before feet carry; feet plane h/a/r " + gFh.ToString("0.00") + "/" + gFa.ToString("0.00") + "/" + gFr.ToString("0.00") + "); model pitch " + pitch.ToString("0.0") + " roll " + roll.ToString("0.0") + " lift " + lift.ToString("0.00") + " yaw " + transform.eulerAngles.y.ToString("0"));
            Plugin.Log.LogInfo("[TAIFEET] feet above the body's base (g = on ground it found):" + legs.FeetDump(now));
            s.Reset();
            statTravel = 0f; statAt = Time.time; statLiftMin = lift; statLiftMax = lift; statLeanMax = 0f;
        }

        // Dead (Militus, 13 Dec 2026: "instead of flipping onto its back just have the legs curl in a bit and die the right way up"):
        // it sinks onto its belly where it stands, keeping the lean of the ground, and its feet draw in towards the body. Over DeadTime
        // seconds; then it is left as it lies. Where its lowest and highest parts ended up is logged once (tag [TAIDEAD]).
        internal static float DeadTime = 0.9f, DeadDrop = 0.2f, DeadCurlSide = 0.75f, DeadCurlLong = 0.8f;   // seconds; model units the body sinks; how far in the feet come (1 = not at all)
        private float dieT;
        private float deathY = float.NaN;   // the model's height as it died: mid leap or crouched, it sinks from there
        private Quaternion deathTurn;       // and how it was tilted
        private void Dying(float dt)
        {
            if (float.IsNaN(deathY)) { deathY = model.transform.localPosition.y; deathTurn = model.transform.localRotation; }
            dieT += dt;
            float w = Mathf.SmoothStep(0f, 1f, dieT / Mathf.Max(DeadTime, 0.05f));
            if (sitW > 0f)
            {
                // killed in its burrow: it stays in the mouth as it sat
                if (legs != null) legs.Tick();
                if (dieT >= DeadTime) laid = true;
                return;
            }
            // Nothing else tilts it once dead, so a rear-up, sway or flinch would stay on the corpse: as it sinks it settles to the lean
            // of the ground alone (pitch and roll).
            model.transform.localRotation = Quaternion.Slerp(deathTurn, Quaternion.Euler(pitch, 0f, roll), w);
            float wear = TarantulaModel.WearScale, sunk = Mathf.Lerp(deathY, lift - DeadDrop * wear, w);
            model.transform.localPosition = new Vector3(0f, sunk + deadLift / Mathf.Max(0.0001f, transform.lossyScale.y), 0f);
            TarantulaPalps palps = model.GetComponent<TarantulaPalps>();
            if (palps != null && palps.Left != null && palps.Right != null)
            {
                // the pedipalps stop moving when it dies and would hang below the floor from the sinking head,
                // so they are drawn up and in over the face
                palps.Left.localRotation = Quaternion.Slerp(palps.Left.localRotation, Quaternion.Euler(-DeadPalpUp, -DeadPalpOut, 0f), w);
                palps.Right.localRotation = Quaternion.Slerp(palps.Right.localRotation, Quaternion.Euler(-DeadPalpUp, DeadPalpOut, 0f), w);
            }
            if (legs != null)
            {
                legs.FollowW = w;
                // (the feet stay on the ground while the body comes down: in the model they rise by as much as it sinks)
                for (int i = 0; i < 8; i++) legs.FollowFeet[i] = model.transform.TransformPoint(legs.Curled(i, DeadCurlSide, DeadCurlLong, (lift - sunk) / wear));
                legs.Tick();
            }
            DeadProbe(w);   // also lifts the model so its lowest vertex stays on or above the floor
            if (dieT < DeadTime + 0.3f) return;
            laid = true;
            LogLying();
        }

        // Where its lowest and highest parts ended up (see above).
        private void LogLying()
        {
            float floor = transform.position.y, y;
            StartOfRound sor = StartOfRound.Instance;
            if (sor != null && Under(transform.position, sor.collidersAndRoomMaskAndDefault, out y)) floor = y;
            float belly, top;
            Plugin.Log.LogInfo(BodyHeights(model.transform, out belly, out top)
                ? "[TAIDEAD] lying the right way up: body underside " + (belly - floor).ToString("0.00") + " m, body top " + (top - floor).ToString("0.00") + " m from the floor"
                : "[TAIDEAD] lying the right way up (the model has no body part to measure)");
        }

        // Death pose: bake the skinned mesh each frame of the death and raise the model so its lowest vertex (legs, abdomen, everything drawn)
        // sits on the floor under it.
        internal static float DeadClearance = 0.01f, DeadStep = 0.6f, DeadPalpUp = 70f, DeadPalpOut = 10f;
        private float deadLift;
        private Mesh probeMesh;
        private void DeadProbe(float onFeet)   // onFeet: how far the feet have gone over from planted to riding with the model
        {
            SkinnedMeshRenderer r = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (r == null) return;
            if (probeMesh == null) probeMesh = new Mesh();
            r.BakeMesh(probeMesh, true);
            Matrix4x4 mx = r.transform.localToWorldMatrix;
            Vector3[] pv = probeMesh.vertices;
            // the lowest vertex in each 0.4 m square, against the floor under that square
            // (on a slope the downhill legs stand lower than the floor under the body)
            var cells = new Dictionary<long, Vector3>();
            foreach (Vector3 v in pv)
            {
                Vector3 w = new Vector3(
                    mx.m00 * v.x + mx.m01 * v.y + mx.m02 * v.z + mx.m03,
                    mx.m10 * v.x + mx.m11 * v.y + mx.m12 * v.z + mx.m13,
                    mx.m20 * v.x + mx.m21 * v.y + mx.m22 * v.z + mx.m23);
                long key = ((long)Mathf.FloorToInt(w.x / 0.4f) << 32) ^ (uint)Mathf.FloorToInt(w.z / 0.4f);
                Vector3 old;
                if (!cells.TryGetValue(key, out old) || w.y < old.y) cells[key] = w;
            }
            // The floor is looked for from just above where the slope under the body puts it, not from above each vertex: from there a
            // rock or ledge overhead counted as floor, and the dead body was lifted on top of it.
            Vector3 at = transform.position, face = Vector3.up;
            float under = at.y;
            StartOfRound sor = StartOfRound.Instance;
            int mask = sor != null ? sor.collidersAndRoomMaskAndDefault : 0;
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up * DeadStep, Vector3.down, out hit, 5f, mask, QueryTriggerInteraction.Ignore))
            {
                under = hit.point.y;
                face = hit.normal;
            }
            float steepest = Mathf.Tan(MaxLean * Mathf.Deg2Rad);
            // low = height of the vertex that is closest to its own floor; floor = that floor
            float low = float.MaxValue, floor = at.y;
            foreach (Vector3 c in cells.Values)
            {
                Vector3 off = new Vector3(c.x - at.x, 0f, c.z - at.z);
                float most = off.magnitude * steepest;
                float rise = face.y > 0.1f ? Mathf.Clamp(-(face.x * off.x + face.z * off.z) / face.y, -most, most) : 0f;
                Vector3 from = new Vector3(c.x, under + rise + DeadStep, c.z);
                float fy = Physics.Raycast(from, Vector3.down, out hit, 5f, mask, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;
                if (c.y - fy < low - floor || low == float.MaxValue)
                {
                    low = c.y;
                    floor = fy;
                }
            }
            // world metres to raise the model so its lowest vertex sits on the floor (nothing may sink in)
            // The lowest points are the foot tips, and early on those are planted on the ground: raising the model does not raise them.
            // Taking the whole lift off them added it again every frame, and the body shot up before it sank. So they carry only that much of
            // it, and the lift comes in with it.
            float newLift = Mathf.Max(0f, floor + DeadClearance - (low - deadLift * onFeet)) * onFeet;
            if (Mathf.Abs(newLift - deadLift) > 0.0005f)
            {
                model.transform.localPosition += Vector3.up * ((newLift - deadLift) / Mathf.Max(0.0001f, transform.lossyScale.y));
                deadLift = newLift;
            }
        }

        // Where the underside and the top of its body (front body and abdomen) are, world height. From the model's own parts: the drawn
        // mesh is one skinned piece whose bounds box is a fixed size and says nothing (the first read-outs were that box).
        internal static bool BodyHeights(Transform modelRoot, out float underside, out float top)
        {
            underside = float.MaxValue; top = float.MinValue; bool any = false;
            foreach (string part in new[] { "body", "abdomen" })
            {
                Bounds box;
                if (!TarantulaModel.BoundsOf(part, out box)) continue;
                any = true;
                Vector3 c = box.center;
                underside = Mathf.Min(underside, modelRoot.TransformPoint(new Vector3(c.x, box.min.y, c.z)).y);
                top = Mathf.Max(top, modelRoot.TransformPoint(new Vector3(c.x, box.max.y, c.z)).y);
            }
            return any;
        }

        private void LateUpdate()
        {
            if (!IsOwner && !isEnemyDead) PlayBack();
            CarryBody();
            LooseSlide(Time.deltaTime);
            if (model == null) return;
            if (isEnemyDead)
            {
                if (!laid)
                {
                    NipFrame(Time.deltaTime);      // (and a nipped leg comes down)
                    ShadeFrame(Time.deltaTime);   // killed with its legs over its face: they come down as it sinks
                    try { Dying(Time.deltaTime); }
                    catch (Exception e) { laid = true; Plugin.Log.LogWarning("TarantulaAI: could not lay it down (" + e.Message + ")"); }
                }
                return;
            }
            Ground(Time.deltaTime);
            if (legs != null)
            {
                try { legs.Tick(); }
                catch (Exception e) { legs = null; Plugin.Log.LogWarning("TarantulaAI: the legs stopped (" + e.Message + ")"); }
            }
        }

        public override void OnDestroy()
        {
            TarantulaVenom.Ended -= OnVenomEnded;
            TarantulaVenom.Chomped -= OnChomped;
            TarantulaVenom.TornFree -= OnTornFree;
            if (prey != null) TarantulaVenom.Release(prey);    // despawned, not killed: it must not leave them held
            RemoveDen();
            base.OnDestroy();
        }

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            hurtAt = Time.time;
            LooseHit();
            enemyHP -= force;
            if (!IsOwner) return;
            if (enemyHP > 0) Provoke(playerWhoHit);
            if (enemyHP <= 0) KillEnemyOnOwnerClient(); else { Wounded(playerWhoHit); DrumHit(); }
        }

        public override void KillEnemy(bool destroy = false)
        {
            base.KillEnemy(destroy);
            SetPhase(Attack.None);
            SpiderFight.Unpose(this, legs);
            if (IsOwner && prey != null) LetGo("it died");
            carriedId = Nobody;
            speedNow = 0f;
            if (agent != null && agent.enabled) agent.speed = 0f;
        }
    }
}
