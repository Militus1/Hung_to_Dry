// The trapdoor spider's own AI (Militus, 15 Dec 2026: "a proper trapdoor spider from scratch, not using the bunker spider as a base").
// An enemy class of its own with no bunker spider underneath, modelled on TarantulaAI: LethalLib prefab, rarity 0 (the mod places the
// moon's trapdoor spiders, TrapdoorMinimum.PlaceAll), its own state sync by named message.
//
// What it does (the Coyle 1981 field notes in NOTES.md "trapdoor-research"):
//  - it sits in its burrow just under a top-hinged lid and never leaves it
//  - it strikes only when prey touches the lid's edge (or steps on the lid), never from a distance
//  - the strike pops the lid open and throws the front half of the body out over the rim; the back half stays in the burrow
//  - about 1 strike in 8 misses; a hit holds the prey 1.2-1.8 s (stage 4 turns that hold into the drag-under and dig-out)
//  - after the strike it draws back, the lid closes and it rests before it will strike again
//
// STAGE 2 (this file): the creature, its burrow with a hinged lid, the strike and the placement. The model is a placeholder built from
// primitives (the "Model the trapdoor spider" thread delivers the real one), and a hit only logs and raises Caught (stage 4).
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class TrapdoorEntity
    {
        internal const string PrefabName = "HungToDryTrapdoorSpiderOwnAI";
        internal const string DisplayName = "Trapdoor Spider";
        private static EnemyType type;
        internal static EnemyType Type { get { return type; } }

        // Own spiders are used when the setting is on and LethalLib registered the type.
        internal static bool Enabled { get { return type != null && type.enemyPrefab != null && Plugin.OwnTrapdoorSpider.Value; } }

        // Only called when LethalLib is loaded (its types are only touched from here).
        internal static void Register()
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);

            type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = PrefabName;
            type.enemyName = DisplayName;
            type.enemyPrefab = prefab;
            type.isOutsideEnemy = true;
            type.isDaytimeEnemy = true;                // a trapdoor spider waits in the daylight too
            type.normalizedTimeInDayToLeave = 2f;      // and never leaves
            type.PowerLevel = 2f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = 2;
            type.probabilityCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.numberSpawnedFalloff = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.canDie = true;
            type.canBeStunned = true;                // a stun makes it let go (TrapdoorStunLetsGo)
            type.canBeDestroyed = true;
            type.disableAnimatorWhenFar = false;
            type.WaterType = EnemyWaterType.LandOnly;
            type.audioClips = new AudioClip[0];
            type.miscAnimations = new MiscAnimation[0];

            NavMeshAgent agent = prefab.AddComponent<NavMeshAgent>();
            agent.radius = 0.6f; agent.height = 1f; agent.speed = 0f; agent.angularSpeed = 0f; agent.acceleration = 1f; agent.stoppingDistance = 0f;

            TrapdoorSpiderAI ai = prefab.AddComponent<TrapdoorSpiderAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            ai.AIIntervalTime = 0.25f;
            ai.enemyHP = TrapdoorSpiderAI.FullHP;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");
            ai.eye = Child(prefab.transform, "Eye", new Vector3(0f, 0.3f, 0.5f), -1);

            // what players hit: switched on only while the front half is out of the burrow (TrapdoorSpiderAI.Visuals)
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, 0.4f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.4f, 0.9f, 1.8f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, 0.4f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = DisplayName; node.subText = ""; node.nodeType = 1; node.maxRange = 12; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = DisplayName;
            info.displayText = DisplayName + "\n\nA patient burrower that waits under a hinged lid of soil and silk. It does not give chase; it answers only what touches the lid."
                + "\n\nIts grip is strong but not certain. A blow has been seen to end the attempt. Prey taken below can sometimes be dug out.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            LethalLib.Modules.Enemies.RegisterEnemy(type, 0, LethalLib.Modules.Levels.LevelTypes.None, LethalLib.Modules.Enemies.SpawnType.Outside, info);
            Plugin.Log.LogInfo("TrapdoorSpiderAI: registered with LethalLib.");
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
            AudioSource a = Child(parent, name, new Vector3(0f, 0.5f, 0f), -1).gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 2f; a.maxDistance = 25f;
            return a;
        }
    }

    public partial class TrapdoorSpiderAI : EnemyAI
    {
        // ---- tunables (metres, seconds) ----
        internal const int FullHP = 4;
        internal static float LidRadius = 0.8f;       // the lid is a disc this wide (radius), in the world (BurrowScale times the model's own when the model is used)
        internal const float BurrowScale = 1.4f;      // the burrow model is drawn this much bigger than it was modelled (Militus 15 Dec: big enough to look right grabbing and pulling a player)
        internal const float FootSpan = 5f;        // the real model is sized to this foot span (Militus 15 Dec: about 5 m; bunker spider 4.4, tarantula 6)
        internal const float BodyScale = 2.2f;        // the placeholder body, in the world, against the 1.9 m span it was drawn at: about 4.2 m across (target 5 m foot span)
        internal static float TouchBand = 0.45f;      // prey this far past the rim still touches it (a foot on the edge)
        internal static float TouchHeight = 1.6f;     // ... and not up on a ledge above it
        internal static float Reach = 1.2f;           // how far the body travels from the burrow's middle when it throws itself out; the front feet then reach about 2 m beyond the rim (r17: front foot 1.04 model units ahead, 2.65 m per unit)
        internal static float LungeSecs = 0.25f;      // the throw
        internal static float HoldMax = 25f;          // the tug of war (TrapdoorGrip, run by the victim's game) decides how long a hit holds; this only stops a grip nobody answers
        internal static float PullSecs = 2.8f;        // drawing the catch under: the body sinks, the lid closes at the end (TrapdoorCatch.DownSecs matches)
        internal static float MissChance = 0.125f;    // Coyle: 6 strikes of 46 missed, about 1 in 8
        internal static float RetreatSecs = 1.4f;     // drawing back, the lid closing at the end
        internal static float RestSecs = 6f;          // before it will strike again
        internal static float HiddenDepth = 1.6f;     // how far under the ground the body sits (v6 burrow: its lid plug is thicker and reaches 0.22 m down at the scale it is drawn)
        internal static float LidOpen = 105f, LidCracked = 0f;   // degrees: thrown wide, and shut flush (Militus 16 Dec: no gap)
        internal static float PeekOpen = 20f;         // degrees the lid lifts for a peek (TrapdoorPeek)
        internal static float PeekEase = 0.35f;       // seconds to lift it and to lower it again
        internal static float PeekNearBy = 8f;        // someone within this far of the lid's edge, but not on it, makes it peek now and then
        internal static bool LogEvents = true;        // the [TDSPIDER] lines

        internal enum Phase : byte { Hidden, Lunge, Hold, Retreat, Pull, Peek }

        internal static readonly Dictionary<ulong, TrapdoorSpiderAI> All = new Dictionary<ulong, TrapdoorSpiderAI>();
        // Stage 4 hooks in here: the owner's strike hit this player (it holds them for a moment first).
        internal static event Action<TrapdoorSpiderAI, PlayerControllerB> Caught;

        private Phase phase = Phase.Hidden;
        private byte seq;                       // counts phase changes so a repeated message does not restart one
        private float phaseAt;                  // this game's clock when the phase began
        private float restUntil;
        private Vector3 strikeDir = Vector3.forward;   // flat, from the burrow's middle towards the prey
        private float strikeDist;
        private bool missed;
        private PlayerControllerB target;
        private MaskedPlayerEnemy masked;      // a Masked enemy it has struck at / holds (TrapdoorTargetsMasked; TrapdoorMasked.cs)
        // the model's pose (every game); null with the placeholder body
        private TrapdoorSpiderPose pose;
        private float rise, riseFrom, riseOut = 0.5f;   // how far out it is now, when this phase began, and how far this strike goes (TrapdoorSpiderPose)
        private float grip, dead; private bool deadSeen;
        private float diedWrapping;                        // how far into a wrap it was when it died: the wrap pose fades from there
        private float diedAt = -1f, diedLid;               // when this game first drew it dead, and the lid's angle then
        private byte poseSeq;
        private Vector3 preyAt = new Vector3(0f, 0f, 2f);   // the prey's feet, metres from the hole along the strike
        private readonly float[] groundUnder = new float[2];
        // how far from the burrow's middle someone sets it off (TrapdoorSpiderTripLineMeters); never inside the lid
        private static float TripReach { get { return Mathf.Max(LidRadius + 0.3f, Plugin.TrapdoorSpiderTripLineMeters.Value); } }
        internal const float FeelerReach = 4.9f;        // the model's longest web tip from the burrow's middle (world metres)
        private float dash, dashFrom, dashOut;          // metres the whole body has run out of the hole along the strike: now, at the start of this phase, and the goal
        private const float JawGap = 0.2f;              // metres the jaws stay short of the prey's middle
        private const float DieSecs = 0.8f;             // slumping dead
        private const float DeadBackSpeed = 4f;         // metres a second it draws back to the hole when it dies out in the open (the speed it runs back with prey)
        private float wrapStarted = -100f;              // this game's clock when the catch began to be wrapped (StartWrap)
        private Vector3 home; private bool built;
        private float nextSend, nextLook;
        private float nextPeek, peekFor;        // owner: when it may next peek, and how long this peek lasts
        private float hurtAt = -999f, shudderAt = -999f;   // every game: when it was last hurt or struck on its lid, and when the lid last rattled
        private float lastLid, lidFrom;         // the lid's angle now, and when this phase began (every game), so a phase change eases from where the lid was

        // visuals (every game)
        private Transform root, lidPivot, body;
        private const float WrapBob = 0.12f;      // how far (m) the body rocks forward and back while wrapping
        private Vector3 sway;       // how far the wrap's rocking has moved the body this frame (the catch hangs from the jaws)
        private int alignSeq = -1;   // the strike the burrow was last turned for
        private TrapdoorBurrow.B oldBurrow;   // the old trapdoor burrow (model, ground-matched earth, tunnel), when it could be built
        private Transform collisionObj;
        private ScanNodeProperties scanNode;
        private int scanRange;
        private Renderer mapDot;
        private byte fxSeq = 255;                 // the phase change whose dust and sound this game has already played
        private static AudioClip lungeClip, pullClip; private static bool clipsLooked;
        private static Material dirtMat, holeMat, lidMat, bodyMat;

        internal Vector3 Home { get { return home; } }
        internal Phase Now { get { return phase; } }
        // Hurt and back under its lid (TrapdoorHurtHoldsLid): it holds the lid shut for a while, so it neither strikes nor peeks and a blow on the lid does nothing.
        private bool HoldingLid
        {
            get { return Plugin.TrapdoorHurtHoldsLid.Value && !isEnemyDead && !Travelling && phase == Phase.Hidden && enemyHP < FullHP && Time.time - hurtAt < Plugin.TrapdoorHurtHoldSeconds.Value; }
        }
        private int blowFrame = -1; private bool blowOnLid;
        // For BeastBleedCompat.cs. A blow struck in this game has already been through HitEnemy (which sets hurtAt, so the lid would look
        // held afterwards); a joiner's blow has not yet, so the lid as it stands now is what will take it.
        internal bool BlowTurnedAside { get { return blowFrame == Time.frameCount ? blowOnLid : HoldingLid; } }
        private readonly ZapShake zap = new ZapShake();   // ZapShake.cs
        private bool Stunned { get { return stunNormalizedTimer > 0f; } }
        private bool StunLetsGo { get { return Stunned && Plugin.TrapdoorStunLetsGo.Value; } }   // a stun counts as a blow

        private static void Log(string s) { if (LogEvents) Plugin.Log.LogInfo("[TDSPIDER] " + s); }

        public override void Start()
        {
            // LethalLib's prefab is marked 'hide and don't save' and a spawned spider inherits that
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            home = transform.position;
            try { Build(); Stats.Placed("trapdoor_burrow", true); }
            catch (Exception e) { Stats.Placed("trapdoor_burrow", false); Plugin.Log.LogWarning("TrapdoorSpiderAI: no burrow (" + e + ")"); }
            _ = SpoolBake.Ready;   // prepare the wrap motion now, while the moon loads, so the first catch does not stutter
            base.Start();
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            try { mapDot = EnemyDots.Attach(transform); }   // the radar dot is shown only while it is out of its burrow (Visuals)
            catch (Exception e) { mapDot = null; Plugin.Log.LogWarning("TrapdoorSpiderAI: no radar dot (" + e.Message + ")"); }
            Plugin.Log.LogInfo("TrapdoorSpiderAI: appeared at " + transform.position.ToString("F1") + " (owner=" + IsOwner + ").");
        }

        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, TrapdoorSpiderAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }

        public override void OnDestroy()
        {
            LinksDestroy();
            if (root != null) Destroy(root.gameObject);
            if (oldBurrow != null && oldBurrow.Root != null) Destroy(oldBurrow.Root);
            if (NetworkObject != null) All.Remove(NetworkObjectId);
            base.OnDestroy();
        }

        // ---------------------------------------------------------------- the burrow and the placeholder body

        private static Material Mat(Color c, float smooth)
        {
            Shader sh = Shader.Find("HDRP/Lit");
            Material m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static Transform Piece(Transform parent, PrimitiveType kind, Vector3 pos, Vector3 scale, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(kind);
            Collider c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        // Burrow: a ring of disturbed earth, the dark hole, and the lid hinged on its far (back) edge. The lid's local +z runs from its hinge to
        // its free edge, so the spider's "forward" (transform.forward) is the way the lid opens... the free edge is the front.
        private void Build()
        {
            if (dirtMat == null) dirtMat = Mat(new Color(0.25f, 0.18f, 0.11f), 0.05f);
            if (holeMat == null) holeMat = Mat(new Color(0.01f, 0.01f, 0.01f), 0f);
            if (lidMat == null) lidMat = Mat(new Color(0.30f, 0.26f, 0.14f), 0.05f);
            if (bodyMat == null) bodyMat = Mat(new Color(0.07f, 0.045f, 0.035f), 0.6f);

            root = new GameObject("HungToDry_TrapdoorBurrow").transform;
            root.position = home; root.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            TrapdoorBurrow.B old = null;
            try { if (Plugin.TrapdoorBurrowModel.Value) old = TrapdoorBurrow.CreateStandalone(home, BurrowScale, transform.eulerAngles.y, 1.0f); }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI: old burrow failed (" + e.Message + ")"); }
            if (old != null)
            {
                // the old trapdoor burrow, drawn at the new spider's size: its lid hinges on the back edge like the new one did (local x rotation, positive = open)
                oldBurrow = old; lidPivot = old.Lid;
                LidRadius = TrapdoorBurrow.R0 * BurrowScale;   // (set before TouchBand: TripReach reads it)
                LidOpen = TrapdoorBurrow.OpenAngle;
                // v6: the feeler webs (out to TripReach from the middle) are the trigger; past its own reach the spider dashes out of the hole (Militus 20 Dec)
                TouchBand = BurrowModel.V6 ? TripReach - LidRadius : 0.6f * BurrowScale;
                root.localScale = Vector3.one * BurrowScale;
                StretchFeelers(old);   // TrapdoorSpiderTripLineMeters
            }
            else if (TrapdoorBurrowModel.Ready)
            {
                // the real burrow (models\trapdoor\burrow3): collar, tunnel and a lid that swings about its hinge
                LidRadius = TrapdoorBurrowModel.LidRadius * BurrowScale; LidOpen = TrapdoorBurrowModel.OpenDegrees;
                root.localScale = Vector3.one * BurrowScale;
                lidPivot = TrapdoorBurrowModel.Build(root);
                SilkThreads(root);
            }
            else
            {
                float r = LidRadius;
                Piece(root, PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3((r + 0.4f) * 2f, 0.01f, (r + 0.4f) * 2f), dirtMat);
                Piece(root, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(r * 1.9f, 0.01f, r * 1.9f), holeMat);
                lidPivot = new GameObject("LidPivot").transform;
                lidPivot.SetParent(root, false); lidPivot.localPosition = new Vector3(0f, 0.04f, -r);
                Piece(lidPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, r), new Vector3(r * 2f, 0.05f, r * 2f), lidMat);
            }

            float bodyScale = BodyScale;   // metres per model unit for the placeholder (it is about 1.9 m across)
            if (TrapdoorSpiderModel.Ready)
            {
                bodyScale = FootSpan / TrapdoorSpiderModel.FeetAcross;
                body = TrapdoorSpiderModel.Build(root, 1f, bodyScale, out pose);
            }
            else
            {
                body = new GameObject("PlaceholderBody").transform;
                body.SetParent(root, false);
                BuildBody(body);
            }
            body.localScale = Vector3.one * (bodyScale / root.localScale.x);
            collisionObj = transform.Find("Collision");
            scanNode = GetComponentInChildren<ScanNodeProperties>(true);
            if (scanNode != null) scanRange = scanNode.maxRange;
            built = true;
            Visuals();
        }

        // Short pale silk threads lying on the ground, radiating from the lid's rim as far as the touch band reaches: the lines the spider
        // feels prey on (Wikipedia "Trapdoor spider"; Coyle saw strikes only after edge contact), so they show where stepping sets it off.
        private static Material silkMat;
        private void SilkThreads(Transform parent)
        {
            if (silkMat == null) silkMat = Mat(new Color(0.85f, 0.83f, 0.75f), 0.3f);
            const int count = 9;
            for (int i = 0; i < count; i++)
            {
                float yaw = i * 360f / count + (i % 2 == 0 ? 7f : -5f);
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                float len = TouchBand / BurrowScale * (0.8f + 0.2f * (i % 3));
                Transform t = Piece(parent, PrimitiveType.Cylinder, q * new Vector3(0f, 0.03f, LidRadius / BurrowScale + len * 0.5f), new Vector3(0.012f, len * 0.5f, 0.012f), silkMat);
                t.localRotation = q * Quaternion.Euler(90f, 0f, 0f);
            }
        }

        // Placeholder (squat head section, abdomen behind it, eight stubby legs), about 1.5 m long. Faces +z.
        private static void BuildBody(Transform b)
        {
            Piece(b, PrimitiveType.Sphere, new Vector3(0f, 0.30f, 0.35f), new Vector3(0.75f, 0.5f, 0.85f), bodyMat);       // head section
            Piece(b, PrimitiveType.Sphere, new Vector3(0f, 0.34f, -0.35f), new Vector3(0.9f, 0.7f, 1.05f), bodyMat);       // abdomen
            Piece(b, PrimitiveType.Sphere, new Vector3(0.15f, 0.38f, 0.78f), new Vector3(0.12f, 0.14f, 0.34f), bodyMat);   // fangs
            Piece(b, PrimitiveType.Sphere, new Vector3(-0.15f, 0.38f, 0.78f), new Vector3(0.12f, 0.14f, 0.34f), bodyMat);
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = 0.55f - (i / 2) * 0.3f;
                Transform leg = Piece(b, PrimitiveType.Capsule, new Vector3(side * 0.5f, 0.2f, z), new Vector3(0.12f, 0.55f, 0.12f), bodyMat);
                leg.localRotation = Quaternion.Euler(0f, 0f, side * -62f);
            }
        }

        // ---------------------------------------------------------------- every game: draw the current phase

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private void Visuals()
        {
            if (!built || root == null) return;
            float t = Time.time - phaseAt;
            float lid = LidCracked, out01 = 0f;     // out01: 0 = body hidden, 1 = front half thrown out
            if (isEnemyDead)
            {
                if (diedAt < 0f) { diedAt = Time.time; diedLid = lastLid; }
                lid = Mathf.Lerp(diedLid, LidOpen, Ease((Time.time - diedAt) / 0.25f)); out01 = 0.55f;   // it swings open from where it was
            }
            else switch (phase)
            {
                case Phase.Hidden: lid = Mathf.Lerp(lidFrom, LidCracked, Ease(t / PeekEase)); break;   // (eases shut after a peek)
                case Phase.Peek: lid = Mathf.Lerp(lidFrom, PeekOpen, Ease(t / PeekEase)); break;
                case Phase.Lunge: lid = Mathf.Lerp(lidFrom, LidOpen, Ease(t / 0.1f)); out01 = Ease(t / LungeSecs); break;
                case Phase.Hold: lid = LidOpen; out01 = 1f; break;
                case Phase.Pull:
                    float sink = t - TrapdoorCatch.WrapSecs;                          // it wraps the catch first
                    out01 = PullLeft(t);
                    lid = sink < PullSecs * 0.75f ? LidOpen : Mathf.Lerp(LidOpen, LidCracked, Ease((sink - PullSecs * 0.75f) / (PullSecs * 0.25f)));
                    break;
                case Phase.Retreat:
                    out01 = RetreatLeft(t);
                    lid = t < RetreatSecs * 0.6f ? Mathf.Lerp(lidFrom, LidOpen, Ease(t / 0.1f)) : Mathf.Lerp(LidOpen, LidCracked, Ease((t - RetreatSecs * 0.6f) / (RetreatSecs * 0.4f)));
                    break;
            }
            lastLid = lid;
            // the lid hinges on the burrow's back edge: turn the burrow once per strike so that edge is on the side away from the prey, or the lid swings into them
            if (phase == Phase.Lunge && alignSeq != seq && oldBurrow != null && oldBurrow.Root != null)
            {
                alignSeq = seq;
                Transform burrow = oldBurrow.Root.transform;
                Vector3 up = burrow.up;   // the ground's tilt it was built with: only the way it faces changes
                burrow.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(FlatStrike(), up), up);
            }
            float rattle = Time.time - shudderAt;   // a blow on the held lid rattles it sideways for a moment (it stays flush)
            float roll = rattle < 0.45f ? Mathf.Sin(rattle * 70f) * 2.5f * (1f - rattle / 0.45f) : 0f;
            lidPivot.localRotation = Quaternion.Euler(-lid, 0f, roll);
            PlayEffects();
            if (mapDot != null) mapDot.enabled = !isEnemyDead && phase != Phase.Hidden && phase != Phase.Peek;   // on the radar only while it is out of the burrow (Militus 15 Dec)

            Vector3 flat = FlatStrike().normalized;
            Quaternion face = Quaternion.LookRotation(flat, Vector3.up);
            bool hit; Vector3 hitAt, eyeAt;
            if (pose != null)
            {
                PoseModel(t, face);
                hit = rise > 0.2f; hitAt = home + face * (pose.HitPoint + Vector3.forward * dash); eyeAt = home + face * (pose.EyePoint + Vector3.forward * dash);
            }
            else
            {
                // the placeholder: hidden straight under the lid; thrown out it pitches up and slides along the strike direction
                Vector3 outPos = flat * Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + Vector3.up * 0.05f;
                body.SetPositionAndRotation(home + Vector3.Lerp(Vector3.down * HiddenDepth, outPos, out01), face * Quaternion.Euler(-14f * out01, 0f, 0f));
                hit = out01 > 0.3f; hitAt = body.position + Vector3.up * 0.4f; eyeAt = hitAt + flat * 0.5f;
            }
            zap.Apply(this, body, 0.06f);
            if (collisionObj != null)
            {
                bool lidBlow = !hit && HoldingLid;   // the hurt spider's lid takes blows (HitEnemy ignores them)
                bool on = hit || lidBlow;
                if (collisionObj.gameObject.activeSelf != on) collisionObj.gameObject.SetActive(on);
                if (hit) collisionObj.position = hitAt;
                else if (lidBlow) collisionObj.position = home + Vector3.up * 0.2f;
            }
            // Scannable only while its body is out. The game re-checks every label it shows against the node's range four times a second,
            // so a range of 0 stops new scans and also drops a label already on screen.
            if (scanNode != null) scanNode.maxRange = hit ? scanRange : 0;
            if (eye != null) eye.position = eyeAt;
        }

        // How much of the way out is left, 't' seconds into a pull (it wraps the catch first, then takes a beat to get its grip before it sinks
        // with it) or into a retreat.
        private static float PullLeft(float t) { return 1f - Ease((t - TrapdoorCatch.WrapSecs - 0.5f) / (PullSecs * 0.7f)); }
        private static float RetreatLeft(float t) { return 1f - Ease(t / (RetreatSecs * 0.7f)); }

        // The model: how far out it is, what its front legs do, and whether it is dead, 't' seconds into the phase.
        private void PoseModel(float t, Quaternion face)
        {
            if (poseSeq != seq)
            {
                poseSeq = seq; riseFrom = rise; dashFrom = dash;
                if (phase == Phase.Lunge)
                {
                    preyAt = new Vector3(0f, 0f, Mathf.Max(0f, strikeDist - 0.4f));   // (Strike adds 0.4 to the prey's distance)
                    dashOut = DashFor(preyAt.z);
                    riseOut = pose.RiseFor(preyAt.z - dashOut - JawGap);
                    MeasureGround(face);
                }
            }
            if (isEnemyDead)
            {
                if (!deadSeen) { deadSeen = true; riseFrom = rise; diedWrapping = Time.time - wrapStarted; }
                dead = Mathf.MoveTowards(dead, 1f, Time.deltaTime / DieSecs);
                rise = riseFrom;   // it slumps where it is: the pose takes care of that
                // 20 Dec: killed out in the open, it staggers back to its hole as it slumps.
                // The dead pose is made for the mouth; out in the open it lay half in the floor.
                dash = Mathf.MoveTowards(dash, 0f, DeadBackSpeed * Time.deltaTime);
            }
            else switch (phase)
            {
                case Phase.Hidden: case Phase.Peek: rise = 0f; dash = 0f; break;
                case Phase.Lunge:
                    float lunged = Ease(t / LungeSecs);
                    rise = Mathf.Lerp(riseFrom, riseOut, lunged);
                    dash = Mathf.Lerp(dashFrom, dashOut, lunged);
                    break;
                case Phase.Hold:
                    // it gives ground as the prey is dragged in, or is drawn out again after it
                    PlayerControllerB p = Held();
                    Vector3 maskedAt;
                    if (p != null) preyAt = Quaternion.Inverse(face) * (p.transform.position - home);
                    else if (TrapdoorMasked.PreyAt(NetworkObjectId, out maskedAt)) preyAt = Quaternion.Inverse(face) * (maskedAt - home);
                    float preyD = new Vector2(preyAt.x, preyAt.z).magnitude;
                    dashOut = DashFor(preyD); dash = Mathf.MoveTowards(dash, dashOut, 4f * Time.deltaTime);   // it runs back with the prey as it is dragged in
                    riseOut = Mathf.MoveTowards(riseOut, pose.RiseFor(preyD - dash - JawGap), 0.4f * Time.deltaTime);
                    rise = riseOut + 0.008f * Mathf.Sin(t * 7f);   // straining
                    break;
                case Phase.Pull:
                    float pullLeft = PullLeft(t);
                    rise = riseFrom * pullLeft;
                    dash = dashFrom * pullLeft;
                    break;
                case Phase.Retreat:
                    float retreatLeft = RetreatLeft(t);
                    rise = riseFrom * retreatLeft;
                    dash = dashFrom * retreatLeft;
                    break;
            }
            bool holding = phase == Phase.Hold || phase == Phase.Pull;
            grip = Mathf.MoveTowards(grip, !isEnemyDead && holding ? 1f : 0f, Time.deltaTime / 0.25f);
            float wrapping = isEnemyDead ? diedWrapping : Time.time - wrapStarted;
            if (wrapping >= TrapdoorCatch.WrapSecs) wrapping = -1f;
            // Militus 19 Dec/20 Dec: the body rocks forward and back along its facing with each turn of the silk while it wraps (it used to hold still); eased in and out over the wrap
            Vector3 at = home + face * (Vector3.forward * dash); sway = Vector3.zero;
            // out of the hole it stands on the ground there (at most 1 m above or below the hole)
            RaycastHit groundHit;
            if (dash > 0.05f && Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out groundHit, 3f,
                    StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                at.y = Mathf.Clamp(groundHit.point.y, home.y - 1f, home.y + 1f);
            // preyAt is measured from the hole, but the pose is placed where the body has run to
            Vector3 grab = preyAt - new Vector3(0f, at.y - home.y, dash);
            if (phase == Phase.Pull)
            {
                // the catch hangs from its jaws on the way down; the legs reel it in while TrapdoorCatch draws the body to its mouth
                Vector3 hung = pose.JawPoint; hung.y -= 1.5f;
                grab = Vector3.Lerp(grab, hung, Ease(t / TrapdoorCatch.ToMouthSecs));
            }
            if (wrapping >= 0f && holding)
            {
                float envelope = Mathf.Min(1f, Mathf.Min(wrapping, TrapdoorCatch.WrapSecs - wrapping) / 0.4f);
                sway = face * Vector3.forward * (WrapBob * Mathf.Sin(wrapping * 9f) * envelope * (1f - Ease(dead)));
                at += sway;
            }
            pose.Apply(body, at, face, rise, riseOut, Ease(grip), grab, Ease(dead), groundUnder, wrapping);
        }

        // Who it holds, on every game (the owner knows; the others ask the tug of war).
        private PlayerControllerB Held()
        {
            if (IsOwner) return target;
            int id = NetworkObject != null ? TrapdoorGrip.VictimOf(NetworkObjectId) : -1;
            PlayerControllerB[] all = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            return all != null && id >= 0 && id < all.Length ? all[id] : null;
        }

        // How high the ground is where its second pair of feet comes down, against the burrow (sloping ground).
        private void MeasureGround(Quaternion face)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = home + face * TrapdoorSpiderPose.FrontFoothold(i == 0 ? -1f : 1f);
                RaycastHit hit;
                groundUnder[i] = Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) ? hit.point.y - home.y : 0f;
            }
        }

        // The catch starts wrapping (TrapdoorCatch, on every game): the legs work from now on, with the bunker spider's wrapping sound.
        internal void StartWrap()
        {
            wrapStarted = Time.time;
            try
            {
                SandSpiderAI sp = BunkerSpiderPrefab(true);
                if (sp != null && sp.spoolPlayerSFX != null && creatureSFX != null) creatureSFX.PlayOneShot(sp.spoolPlayerSFX);
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI: wrap sound failed (" + e.Message + ")"); }
        }

        // The bunker spider's prefab, for its sounds; null when there is none.
        private static SandSpiderAI BunkerSpiderPrefab(bool includeInactive)
        {
            EnemyType bt = BunkerSpiderType.Get();
            return bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>(includeInactive) : null;
        }

        // the level direction across its mouth: the way a body being wrapped lies
        internal Vector3 Across
        {
            get
            {
                Vector3 flat = new Vector3(strikeDir.x, 0f, strikeDir.z);
                return flat.sqrMagnitude > 0.001f ? Vector3.Cross(Vector3.up, flat.normalized) : transform.right;
            }
        }

        // How far the body must run out of the hole for the jaws to reach prey this far along the strike (0 within the stretch from the hole).
        private float DashFor(float preyAhead) { return Mathf.Max(0f, preyAhead - JawGap - pose.MaxAhead + 0.1f); }

        // Where the jaws are (world), for the catch to hang from; false with the placeholder body.
        internal bool JawsAt(out Vector3 at)
        {
            at = home;
            if (pose == null) return false;
            at = home + sway + Quaternion.LookRotation(FlatStrike(), Vector3.up) * (pose.JawPoint + Vector3.forward * dash);
            return true;
        }

        // The strike direction laid flat (not normalized), straight ahead when there is none yet.
        private Vector3 FlatStrike()
        {
            Vector3 flat = strikeDir; flat.y = 0f;
            return flat.sqrMagnitude < 0.01f ? Vector3.forward : flat;
        }

        // Dust and a sound at the two big moments, once per game per phase change: the lid flying open and the pull under.
        private void PlayEffects()
        {
            if (seq == fxSeq) return;
            fxSeq = seq;
            if (phase != Phase.Lunge && phase != Phase.Pull) return;
            try
            {
                if (!clipsLooked)
                {
                    clipsLooked = true;
                    SandSpiderAI sp = BunkerSpiderPrefab(false);
                    if (sp != null) { lungeClip = sp.attackSFX; pullClip = sp.hangPlayerSFX; }
                    Log("sounds " + (lungeClip != null && pullClip != null ? "found" : "NOT found (silent)") + ".");
                }
                Trapdoor.Puff(home + strikeDir * LidRadius);
                AudioClip c = phase == Phase.Lunge ? lungeClip : pullClip;
                if (c != null && creatureSFX != null) creatureSFX.PlayOneShot(c);
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI: effects failed (" + e.Message + ")"); }
        }

        // ---------------------------------------------------------------- owner: when to strike

        public override void Update()
        {
            base.Update();
            if (!built) return;
            LinksTick();
            if (IsOwner && !isEnemyDead && !Travelling && StartOfRound.Instance != null) Think();
            Visuals();
            if (IsOwner && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }   // a joiner who arrives late sees where it is within a second
        }

        // The prey: a living, free, outdoor player whose feet are on the lid or within TouchBand of its edge.
        private PlayerControllerB Toucher()
        {
            PlayerControllerB best = null; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!OutsideAndAlive(p)) continue;
                // (dormant: the 45 s ran out here but the victim's own game has not killed them yet; a second strike would wrap them twice)
                if (InSilk(p) || Cocoon.IsImmune(p)) continue;   // (immune: just cut free)
                if (p.inVehicleAnimation || TrapdoorGrip.Holds((int)p.playerClientId)) continue;   // sitting in a cruiser, or in a spider's tug of war already
                Vector3 d = p.transform.position - home;
                if (Mathf.Abs(d.y) > TouchHeight) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m <= TrapdoorFootfalls.Reach(p, LidRadius, TouchBand) && m < bestD) { bestD = m; best = p; }
            }
            return best;
        }

        // Wrapped, dormant or venomed: a spider has them already.
        private static bool InSilk(PlayerControllerB p) { return Cocoon.IsCocooned(p) || Cocoon.IsDormant(p) || Cocoon.IsVenomed(p); }

        private void Think()
        {
            float t = Time.time - phaseAt;
            switch (phase)
            {
                case Phase.Hidden:
                    if (Time.time < restUntil || Time.time < nextLook || Stunned) return;   // (a stunned spider does not strike)
                    if (HoldingLid) return;   // (hurt: no strike, no peek)
                    if (StrikeToucher()) break;
                    if (Plugin.TrapdoorTargetsMasked.Value)
                    {
                        MaskedPlayerEnemy mh = TrapdoorMasked.Near(this, home);
                        if (mh != null) { StrikeMasked(mh); break; }
                    }
                    if (MaybeTravel()) break;
                    MaybePeek();
                    break;
                case Phase.Peek:
                    if (Stunned || t >= peekFor) { Go(Phase.Hidden); break; }
                    if (Time.time >= nextLook) StrikeToucher();   // someone stepped on the lid
                    break;
                case Phase.Lunge:
                    if (StunLetsGo) { Log("stunned mid-strike."); Go(Phase.Retreat); }
                    else if (t >= LungeSecs) Resolve();
                    break;
                case Phase.Hold:
                    if (StunLetsGo) LetGo("it was stunned");
                    else if (masked != null) HoldMasked(t);
                    else if (target == null || target.isPlayerDead || !target.isPlayerControlled) LetGo("the prey is gone");
                    else if (t >= HoldMax) LetGo("held too long");
                    break;
                case Phase.Pull:
                    if (t >= PullSecs + TrapdoorCatch.WrapSecs) HideAndRest();
                    break;
                case Phase.Retreat:
                    if (t >= RetreatSecs) HideAndRest();
                    break;
            }
        }

        // Looks for prey on the lid (again in 0.1 s) and strikes it. True if it struck.
        private bool StrikeToucher()
        {
            nextLook = Time.time + 0.1f;
            PlayerControllerB p = Toucher();
            if (p == null) return false;
            Strike(p);
            return true;
        }

        // A living outdoor player who is not in the ship.
        private static bool OutsideAndAlive(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isInsideFactory && !p.isInHangarShipRoom;
        }

        // Owner: while someone is near the burrow but not on its lid, now and then the lid lifts a crack for a second or two (TrapdoorPeek).
        private void MaybePeek()
        {
            if (!Plugin.TrapdoorPeek.Value) return;
            float now = Time.time;
            if (!SomeoneNear()) { if (nextPeek < now + 2f) nextPeek = now + UnityEngine.Random.Range(2f, 6f); return; }   // (the first peek comes a few seconds after they arrive)
            if (now < nextPeek) return;
            peekFor = UnityEngine.Random.Range(1f, 2f) + PeekEase;
            nextPeek = now + peekFor + UnityEngine.Random.Range(7f, 16f);
            Log("peeks out from under its lid for " + peekFor.ToString("0.0") + " s.");
            Go(Phase.Peek);
        }

        private bool SomeoneNear()
        {
            float near = LidRadius + TouchBand + PeekNearBy;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!OutsideAndAlive(p) || Cocoon.IsCocooned(p) || Cocoon.IsDormant(p)) continue;
                Vector3 d = p.transform.position - home;
                if (Mathf.Abs(d.y) > 4f) continue;
                d.y = 0f;
                if (d.magnitude <= near) return true;
            }
            return false;
        }

        private void HideAndRest()
        {
            masked = null;
            restUntil = Time.time + RestSecs;
            Go(Phase.Hidden);
        }

        // Points the strike at prey standing here; returns how far (m, flat) they are from the burrow's middle.
        private float AimAt(Vector3 prey)
        {
            Vector3 d = prey - home; d.y = 0f;
            // straight over the lid's free edge if the prey is dead centre
            strikeDir = d.sqrMagnitude < 0.04f ? transform.forward : d.normalized;
            float away = d.magnitude;
            strikeDist = away + 0.4f;
            return away;
        }

        private void Strike(PlayerControllerB p)
        {
            target = p;
            float away = AimAt(p.transform.position);
            missed = UnityEngine.Random.value < MissChance;
            Log("strike at player " + p.playerClientId + " (" + away.ToString("0.0") + " m from the burrow's middle, " + TrapdoorFootfalls.Describe(p) + " [TRIPSTRIKE]" + (missed ? ", it will miss" : "") + ").");
            Go(Phase.Lunge);
        }

        // A Masked enemy is on the lid: strike at it the same way (it never gets away).
        private void StrikeMasked(MaskedPlayerEnemy m)
        {
            target = null; masked = m;
            float away = AimAt(m.transform.position);
            missed = false;
            Log("strike at a Masked enemy (" + away.ToString("0.0") + " m from the burrow's middle).");
            Go(Phase.Lunge);
        }

        // Tug of war with a Masked: a scripted fight it always wins (TrapdoorMasked). Then the Masked is removed and a corpse is drawn under.
        private void HoldMasked(float t)
        {
            if (masked == null || masked.isEnemyDead) { Log("the Masked is gone."); masked = null; TrapdoorMasked.Release(this); Go(Phase.Retreat); return; }
            if (t < TrapdoorMasked.TugSeconds) return;
            TrapdoorMasked.Win(this, masked);
            masked = null;
            Go(Phase.Pull);
        }

        // Did the throw get this spot? The front legs close 1.4 m past the lunge. Prey felt further out on the silk has the whole
        // body run on to where it was (the dash), so anywhere along that run counts too.
        private bool Reaches(Vector3 at)
        {
            float near = Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + 1.4f;
            float along = Mathf.Clamp(Vector3.Dot(at - home, strikeDir), near, Mathf.Max(near, strikeDist - 0.4f));   // (Strike adds 0.4 to the prey's distance)
            return (at - (home + strikeDir * along)).magnitude <= 2.2f;
        }

        // The throw has landed: did it get them?
        private void Resolve()
        {
            if (masked != null)
            {
                bool hitM = !masked.isEnemyDead && Reaches(masked.transform.position);
                if (hitM) { Log("HIT a Masked enemy; the tug of war starts."); Go(Phase.Hold); TrapdoorMasked.Begin(this, masked, home, strikeDir); }
                else { Log("MISS (the Masked moved clear)."); masked = null; Go(Phase.Retreat); }
                return;
            }
            bool got = false;
            // (Holds, inVehicleAnimation: another spider took them, or they sat down, during the throw)
            if (!missed && target != null && !target.isPlayerDead && !InSilk(target)
                && !target.inVehicleAnimation && !TrapdoorGrip.Holds((int)target.playerClientId))
                got = Reaches(target.transform.position);
            if (got)
            {
                Log("HIT player " + target.playerClientId + "; the tug of war starts.");
                Go(Phase.Hold);
                TrapdoorGrip.Send(NetworkObjectId, (int)target.playerClientId, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.Start);
                try { if (Caught != null) Caught(this, target); } catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI: a Caught handler failed (" + e.Message + ")"); }
            }
            else
            {
                Log(missed ? "MISS (the one in eight)." : "MISS (the prey moved clear).");
                Go(Phase.Retreat);
            }
        }

        // Owner: the victim's game ended the tug of war (TrapdoorGrip.Apply). Lost = dragged under; otherwise it lets go and draws back.
        internal void GripEnded(int victim, byte how)
        {
            if (phase != Phase.Hold || target == null || (int)target.playerClientId != victim) return;
            if (how == TrapdoorGrip.Lost) { Log("the tug of war is lost: it drags player " + victim + " under."); Go(Phase.Pull); }
            else { Log("the tug of war ended (" + (how == TrapdoorGrip.Escaped ? "they broke free" : "it let go") + ")."); Go(Phase.Retreat); }
        }

        // Owner: end a hold of our own accord (a blow, the prey gone, nobody answering).
        private void LetGo(string why)
        {
            Log("lets go (" + why + ").");
            if (masked != null) { masked = null; TrapdoorMasked.Release(this); }
            if (target != null) TrapdoorGrip.Send(NetworkObjectId, (int)target.playerClientId, 0f, TrapdoorGrip.Abort);
            Go(Phase.Retreat);
        }

        private void Go(Phase to)
        {
            phase = to; phaseAt = Time.time; lidFrom = lastLid; seq++;
            Send();
        }

        // ---------------------------------------------------------------- the other games

        internal const string StateName = "HungToDry.TrapdoorAIState";

        private void Send()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(40, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe((byte)phase); w.WriteValueSafe(seq);
                    w.WriteValueSafe(strikeDir); w.WriteValueSafe(strikeDist);
                    nm.CustomMessagingManager.SendNamedMessageToAll(StateName, w);
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte ph, sq; Vector3 dir; float dist;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out ph); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out dir); reader.ReadValueSafe(out dist);
                TrapdoorSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner || a.seq == sq) return;
                a.seq = sq; a.phase = (Phase)ph; a.phaseAt = Time.time; a.lidFrom = a.lastLid; a.strikeDir = dir; a.strikeDist = dist;
                Log("(not the owner) it is now " + a.phase + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI state message failed: " + e.Message); }
        }

        // ---------------------------------------------------------------- hits and death

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            if (Travelling) return;   // underground between lids: nothing reaches it
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            blowFrame = Time.frameCount; blowOnLid = HoldingLid;
            if (blowOnLid)   // the lid takes the blow; another blow keeps it held
            {
                hurtAt = shudderAt = Time.time;
                if (IsOwner) Log("a blow on the lid; it holds the lid shut.");
                return;
            }
            enemyHP -= force;
            hurtAt = Time.time;
            if (!IsOwner) return;
            if (enemyHP <= 0) { KillEnemyOnOwnerClient(); return; }
            if (phase == Phase.Hold) LetGo("it was hit");   // a blow makes it let go and draw back
            else if (phase == Phase.Lunge) { masked = null; Go(Phase.Retreat); }
        }

        public override void KillEnemy(bool destroy = false)
        {
            base.KillEnemy(destroy);
            if (IsOwner && masked != null) { masked = null; TrapdoorMasked.Release(this); }
            Log("died.");
        }
    }
}
