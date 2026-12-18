// The trapdoor spider's own AI (Matthew, 15 Dec 2026: "a proper trapdoor spider from scratch, not using the bunker spider as a base").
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
        internal static bool Enabled { get { return type != null && type.enemyPrefab != null && Plugin.OwnTrapdoorSpider != null && Plugin.OwnTrapdoorSpider.Value; } }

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
            type.canBeStunned = false;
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
            info.displayText = DisplayName + "\n\nIt waits in a burrow under a hinged lid of earth and silk. Step on the lid, or brush its edge, and it throws itself out and grabs you.\n\n";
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

    public class TrapdoorSpiderAI : EnemyAI
    {
        // ---- tunables (metres, seconds) ----
        internal const int FullHP = 4;
        internal static float LidRadius = 0.8f;       // the lid is a disc this wide (radius), in the world (BurrowScale times the model's own when the model is used)
        internal const float BurrowScale = 1.4f;      // the burrow model is drawn this much bigger than it was modelled (Matthew 15 Dec: big enough to look right grabbing and pulling a player)
        internal const float FootSpan = 5f;        // the real model is sized to this foot span (Matthew 15 Dec: about 5 m; bunker spider 4.4, tarantula 6)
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
        internal static float HiddenDepth = 1.4f;     // how far under the ground the body sits
        internal static float LidOpen = 105f, LidCracked = 5f;   // degrees: thrown wide, and held shut with a crack of air
        internal static bool LogEvents = true;        // the [TDSPIDER] lines

        internal enum Phase : byte { Hidden, Lunge, Hold, Retreat, Pull }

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
        private float hideDepth = HiddenDepth;   // how far the body is sunk when hidden: the real model stands on its feet, so its knees (about 2 m up at full size) must be under the ground too
        private Vector3 home; private bool built;
        private float nextSend, nextLook;

        // visuals (every game)
        private Transform root, lidPivot, body;
        private TrapdoorBurrow.B oldBurrow;   // the old trapdoor burrow (model, ground-matched earth, tunnel), when it could be built
        private Transform collisionObj;
        private Transform frontLegL, frontLegR;   // leg 1's coxae: swung inwards to close on the prey (null with the placeholder body)
        private Renderer mapDot;
        private byte fxSeq = 255;                 // the phase change whose dust and sound this game has already played
        private static AudioClip lungeClip, pullClip; private static bool clipsLooked;
        private static Material dirtMat, holeMat, lidMat, bodyMat;

        internal Vector3 Home { get { return home; } }
        internal Phase Now { get { return phase; } }
        internal bool Exposed { get { return phase != Phase.Hidden; } }

        private static void Log(string s) { if (LogEvents) Plugin.Log.LogInfo("[TDSPIDER] " + s); }

        public override void Start()
        {
            // LethalLib's prefab is marked 'hide and don't save' and a spawned spider inherits that
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            home = transform.position;
            try { Build(); Stats.Placed("trapdoor_burrow", true); }
            catch (Exception e) { Stats.Placed("trapdoor_burrow", false); Plugin.Log.LogWarning("TrapdoorSpiderAI: no burrow (" + e + ")"); }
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
                LidRadius = TrapdoorBurrow.R0 * BurrowScale; LidOpen = TrapdoorBurrow.OpenAngle; TouchBand = 0.6f * BurrowScale;
                root.localScale = Vector3.one * BurrowScale;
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
                body = TrapdoorSpiderModel.Build(root, 1f);
                hideDepth = TrapdoorSpiderModel.KneeHeight * bodyScale + 0.3f;
            }
            else
            {
                body = new GameObject("PlaceholderBody").transform;
                body.SetParent(root, false);
                BuildBody(body);
            }
            body.localScale = Vector3.one * (bodyScale / root.localScale.x);
            frontLegL = body.Find("body/leg1_L_coxa"); frontLegR = body.Find("body/leg1_R_coxa");
            collisionObj = transform.Find("Collision");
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
            if (isEnemyDead) { lid = LidOpen; out01 = 0.55f; }
            else switch (phase)
            {
                case Phase.Hidden: lid = LidCracked; out01 = 0f; break;
                case Phase.Lunge: lid = Mathf.Lerp(LidCracked, LidOpen, Ease(t / 0.1f)); out01 = Ease(t / LungeSecs); break;
                case Phase.Hold: lid = LidOpen; out01 = 1f; break;
                case Phase.Pull:
                    out01 = 1f - Ease(Mathf.Max(0f, t - 0.5f) / (PullSecs * 0.7f));   // a beat to get its grip, then it sinks with the catch
                    lid = t < PullSecs * 0.75f ? LidOpen : Mathf.Lerp(LidOpen, LidCracked, Ease((t - PullSecs * 0.75f) / (PullSecs * 0.25f)));
                    break;
                case Phase.Retreat:
                    out01 = 1f - Ease(t / (RetreatSecs * 0.7f));
                    lid = t < RetreatSecs * 0.6f ? LidOpen : Mathf.Lerp(LidOpen, LidCracked, Ease((t - RetreatSecs * 0.6f) / (RetreatSecs * 0.4f)));
                    break;
            }
            lidPivot.localRotation = Quaternion.Euler(-lid, 0f, 0f);
            PoseFrontLegs(t);
            PlayEffects();
            if (mapDot != null) mapDot.enabled = !isEnemyDead && phase != Phase.Hidden;   // on the radar only while it is out of the burrow (Matthew 15 Dec)

            // the body: hidden straight under the lid; thrown out it pitches up and slides along the strike direction (back half stays low)
            Vector3 flat = strikeDir; flat.y = 0f; if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward; flat.Normalize();
            Vector3 hiddenPos = Vector3.down * hideDepth;
            Vector3 outPos = flat * Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + Vector3.up * 0.05f;
            Vector3 worldFlat = flat;                       // strikeDir is kept in world space
            body.position = home + Vector3.Lerp(hiddenPos, outPos, out01);
            Quaternion face = Quaternion.LookRotation(worldFlat, Vector3.up) * Quaternion.Euler(-14f * out01, 0f, 0f);
            body.rotation = face;

            if (collisionObj != null)
            {
                bool hit = out01 > 0.3f;
                if (collisionObj.gameObject.activeSelf != hit) collisionObj.gameObject.SetActive(hit);
                if (hit) collisionObj.position = body.position + Vector3.up * 0.4f;
            }
            if (eye != null) eye.position = body.position + Vector3.up * 0.4f + worldFlat * 0.5f;
        }

        // Front legs: flung wide as it throws itself out, then swung together to close on the prey during the hold and the pull.
        private const float SpreadDeg = 12f, GrabDeg = 38f;
        private void PoseFrontLegs(float t)
        {
            if (frontLegL == null || frontLegR == null) return;
            float yaw;   // + swings the left leg's foot towards the middle (and the right leg's away), so the right one takes the opposite sign
            if (isEnemyDead) yaw = -SpreadDeg;
            else switch (phase)
            {
                case Phase.Lunge: yaw = -SpreadDeg * Ease(t / LungeSecs); break;
                case Phase.Hold: yaw = Mathf.Lerp(-SpreadDeg, GrabDeg, Ease(t / 0.25f)); break;
                case Phase.Pull: yaw = GrabDeg; break;
                case Phase.Retreat: yaw = Mathf.Lerp(-SpreadDeg, 0f, Ease(t / RetreatSecs)); break;
                default: yaw = 0f; break;
            }
            frontLegL.localRotation = Quaternion.Euler(0f, yaw, 0f);
            frontLegR.localRotation = Quaternion.Euler(0f, -yaw, 0f);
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
                    EnemyType bt = BunkerSpiderType.Get();
                    SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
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
            if (IsOwner && !isEnemyDead && StartOfRound.Instance != null) Think();
            Visuals();
            if (IsOwner && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }   // a joiner who arrives late sees where it is within a second
        }

        // The prey: a living, free, outdoor player whose feet are on the lid or within TouchBand of its edge.
        private PlayerControllerB Toucher()
        {
            PlayerControllerB best = null; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory || p.isInHangarShipRoom) continue;
                // (dormant: the 45 s ran out here but the victim's own game has not killed them yet; a second strike would wrap them twice)
                if (Cocoon.IsCocooned(p) || Cocoon.IsDormant(p) || Cocoon.IsVenomed(p) || Cocoon.IsImmune(p)) continue;   // (immune: just cut free)
                Vector3 d = p.transform.position - home;
                if (Mathf.Abs(d.y) > TouchHeight) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m <= LidRadius + TouchBand && m < bestD) { bestD = m; best = p; }
            }
            return best;
        }

        private void Think()
        {
            float t = Time.time - phaseAt;
            switch (phase)
            {
                case Phase.Hidden:
                    if (Time.time < restUntil || Time.time < nextLook) return;
                    nextLook = Time.time + 0.1f;
                    PlayerControllerB p = Toucher();
                    if (p != null) Strike(p);
                    break;
                case Phase.Lunge:
                    if (t >= LungeSecs) Resolve();
                    break;
                case Phase.Hold:
                    if (target == null || target.isPlayerDead || !target.isPlayerControlled) { LetGo("the prey is gone"); }
                    else if (t >= HoldMax) { LetGo("held too long"); }
                    break;
                case Phase.Pull:
                    if (t >= PullSecs) { restUntil = Time.time + RestSecs; Go(Phase.Hidden); }
                    break;
                case Phase.Retreat:
                    if (t >= RetreatSecs) { restUntil = Time.time + RestSecs; Go(Phase.Hidden); }
                    break;
            }
        }

        private void Strike(PlayerControllerB p)
        {
            target = p;
            Vector3 d = p.transform.position - home; d.y = 0f;
            // straight over the lid's free edge if the prey is dead centre
            strikeDir = d.sqrMagnitude < 0.04f ? transform.forward : d.normalized;
            strikeDist = d.magnitude + 0.4f;
            missed = UnityEngine.Random.value < MissChance;
            Log("strike at player " + p.playerClientId + " (" + d.magnitude.ToString("0.0") + " m from the burrow's middle" + (missed ? ", it will miss" : "") + ").");
            Go(Phase.Lunge);
        }

        // The throw has landed: did it get them?
        private void Resolve()
        {
            bool got = false;
            if (!missed && target != null && !target.isPlayerDead && !Cocoon.IsCocooned(target) && !Cocoon.IsDormant(target))
            {
                Vector3 tip = home + strikeDir * (Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + 1.4f);   // where the front legs close
                got = (target.transform.position - tip).magnitude <= 2.2f;
            }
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
            if (target != null) TrapdoorGrip.Send(NetworkObjectId, (int)target.playerClientId, 0f, TrapdoorGrip.Abort);
            Go(Phase.Retreat);
        }

        private void Go(Phase to)
        {
            phase = to; phaseAt = Time.time; seq++;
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
            catch (Exception) { }
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte ph, sq; Vector3 dir; float dist;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out ph); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out dir); reader.ReadValueSafe(out dist);
                TrapdoorSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner || a.seq == sq) return;
                a.seq = sq; a.phase = (Phase)ph; a.phaseAt = Time.time; a.strikeDir = dir; a.strikeDist = dist;
                Log("(not the owner) it is now " + a.phase + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI state message failed: " + e.Message); }
        }

        // ---------------------------------------------------------------- hits and death

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            enemyHP -= force;
            if (!IsOwner) return;
            if (enemyHP <= 0) { KillEnemyOnOwnerClient(); return; }
            if (phase == Phase.Hold) LetGo("it was hit");   // a blow makes it let go and draw back
            else if (phase == Phase.Lunge) Go(Phase.Retreat);
        }

        public override void KillEnemy(bool destroy = false)
        {
            base.KillEnemy(destroy);
            Log("died.");
        }
    }
}
