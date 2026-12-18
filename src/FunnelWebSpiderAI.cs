// The funnel web spider (Matthew, 15 Dec 2026: an INDOOR spider that builds its funnel into the facility walls, lies in wait and pulls
// unsuspecting crew into its hole). Own EnemyAI class modelled on TrapdoorSpiderAI: LethalLib prefab, rarity 0 (the mod places them,
// FunnelPlacement), own state sync by named message, the same TrapdoorGrip tug of war, its own catch (FunnelCatch).
//
// Plan: NOTES.md "funnelweb-plan" .. "funnelweb-plan-v3b". What it does:
//  - sits inside a silk-lined tunnel built against a wall (variant B, a "web nest"), behind a hanging silk sheet, silk trip-lines on the floor in front
//  - a player stepping into the zone in front of it: a 0.3 s flinch (threads shake), then the front half is thrown out through the sheet
//  - a hit starts the tug of war; lost = dragged HEAD FIRST into the tunnel, wrapped only once inside (FunnelCatch)
//  - then it feeds (FeedSecs) and will not strike again; crew tear the victim out at the sheet
//
// Frame: transform.position = the middle of the nest's FRONT plane on the floor, transform.forward = out into the room; the wall is Depth behind.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class FunnelEntity
    {
        internal const string PrefabName = "HungToDryFunnelWebSpider";
        internal const string DisplayName = "Funnel Web Spider";
        private static EnemyType type;
        internal static EnemyType Type { get { return type; } }
        internal static bool Enabled { get { return type != null && type.enemyPrefab != null && Plugin.FunnelWebs != null && Plugin.FunnelWebs.Value; } }

        internal static void Register()
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);

            type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = PrefabName;
            type.enemyName = DisplayName;
            type.enemyPrefab = prefab;
            type.isOutsideEnemy = false;               // an indoor creature
            type.isDaytimeEnemy = false;
            type.normalizedTimeInDayToLeave = 2f;
            type.PowerLevel = 2f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = 3;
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

            FunnelWebSpiderAI ai = prefab.AddComponent<FunnelWebSpiderAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            ai.AIIntervalTime = 0.25f;
            ai.enemyHP = FunnelWebSpiderAI.FullHP;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");
            ai.eye = Child(prefab.transform, "Eye", new Vector3(0f, 0.3f, 0.5f), -1);

            // what players hit: switched on only while the front half is out of the nest (FunnelWebSpiderAI.Visuals)
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, 0.4f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.6f, 1.2f, 2.0f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, 0.8f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = DisplayName; node.subText = ""; node.nodeType = 1; node.maxRange = 12; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = DisplayName;
            info.displayText = DisplayName + "\n\nIt lines a tunnel against the facility wall with silk and waits behind a hanging sheet. Brush one of its trip-lines and it bursts out, seizes you and drags you in head first.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            LethalLib.Modules.Enemies.RegisterEnemy(type, 0, LethalLib.Modules.Levels.LevelTypes.None, LethalLib.Modules.Enemies.SpawnType.Default, info);
            Plugin.Log.LogInfo("FunnelWebSpiderAI: registered with LethalLib.");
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

    public class FunnelWebSpiderAI : EnemyAI
    {
        // ---- tunables (metres, seconds) ----
        internal const int FullHP = 4;
        internal const float Depth = 1.4f;            // the tunnel: from the wall to the front plane
        internal const float Width = 2.4f, Height = 2.4f;
        internal const float FootSpan = 3.5f;         // judgement call: smaller than the outdoor spiders (5 m), it has to fit a facility corridor
        internal const float BodyScale = 1.5f;        // the placeholder body, in the world (about 1.9 m across at 1)
        internal static float ZoneDepth = 2.8f;       // the trip-line zone reaches this far out from the front plane
        internal static float ZoneHalfWidth = 1.7f;   // ... this far to each side at the front plane (the zone fans out a little)
        internal static float TouchHeight = 2.0f;
        internal static float FlinchSecs = 0.3f;      // threads shake, a leg twitches, then the lunge (a corridor leaves little room to run)
        internal static float LungeSecs = 0.25f;
        internal static float Reach = 1.6f;           // how far the body travels past the front plane when it throws itself out
        internal static float HoldMax = 25f;
        internal static float PullSecs = 3.0f;        // drawing the catch in: head first, then the sheet closes (FunnelCatch matches)
        internal static float MissChance = 0.1f;
        internal static float RetreatSecs = 1.4f;
        internal static float RestSecs = 6f;          // before it will strike again after a miss
        internal static float FeedSecs = 15f;         // after a catch: it feeds and will not strike again (so a rescue is tense but possible)
        internal static float HiddenBack = 0.9f;      // where the body waits: this far behind the front plane
        internal static float SheetOpen = 100f;       // degrees the sheet swings out (past 90: it ends up over the player, not in their face)
        internal static float MaxStrikeDeg = 55f;     // the lunge stays inside this cone around "out of the nest"
        internal static float TornSecs = 40f;         // after a rescue the sheet hangs torn this long, then the spider has spun it shut again
        internal const float TornOpen = 0.5f;         // how far open a torn sheet hangs (0..1 of SheetOpen)
        internal static float CreakRange = 6f;        // a faint creak or click this close to the nest is the only warning
        internal static bool LogEvents = true;        // the [FUNNEL] lines

        internal enum Phase : byte { Hidden, Flinch, Lunge, Hold, Retreat, Pull, Torn }

        internal static readonly Dictionary<ulong, FunnelWebSpiderAI> All = new Dictionary<ulong, FunnelWebSpiderAI>();

        private Phase phase = Phase.Hidden;
        private byte seq;
        private float phaseAt;
        private float restUntil;
        private Vector3 strikeDir = Vector3.forward;
        private float strikeDist;
        private bool missed;
        private PlayerControllerB target;
        private PlayerControllerB captive;          // the victim hung in the tunnel (this game's idea of it); no new strike while it is there
        private Vector3 home, fwd, right; private bool built;
        private float nextSend, nextLook;

        // visuals (every game)
        private Transform root, sheetPivot, sheetMesh, body;
        private Transform modelSheetPivot, modelSheet, modelTorn;   // the nest model's sheet (FunnelNestModel); the primitives then stay as invisible colliders
        private AudioSource creakSrc; private float nextCreak;
        private static AudioClip[] creaks;
        private Transform collisionObj;
        private Collider sheetBlock;
        private Renderer[] bodyRenderers;
        private Transform frontLegL, frontLegR;
        private Renderer mapDot;
        private byte fxSeq = 255;
        private static AudioClip lungeClip, pullClip; private static bool clipsLooked;
        private static Material silkMat, slabMat, darkMat, sheetMat, bodyMat;

        internal Vector3 Home { get { return home; } }
        internal Vector3 Forward { get { return fwd; } }
        internal Phase Now { get { return phase; } }
        internal bool Exposed { get { return phase != Phase.Hidden && phase != Phase.Torn; } }
        internal PlayerControllerB Captive { get { return captive; } set { captive = value; } }

        private static void Log(string s) { if (LogEvents) Plugin.Log.LogInfo("[FUNNEL] " + s); }

        public override void Start()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            home = transform.position;
            fwd = transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            right = Vector3.Cross(Vector3.up, fwd);
            try { Build(); }
            catch (Exception e) { Plugin.Log.LogWarning("FunnelWebSpiderAI: no nest (" + e + ")"); }
            base.Start();
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            try { mapDot = EnemyDots.Attach(transform); }
            catch (Exception e) { mapDot = null; Plugin.Log.LogWarning("FunnelWebSpiderAI: no radar dot (" + e.Message + ")"); }
            Plugin.Log.LogInfo("FunnelWebSpiderAI: appeared at " + transform.position.ToString("F1") + " facing " + fwd.ToString("F2") + " (owner=" + IsOwner + ").");
        }

        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, FunnelWebSpiderAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }

        public override void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (NetworkObject != null) All.Remove(NetworkObjectId);
            base.OnDestroy();
        }

        // ---------------------------------------------------------------- the nest and the placeholder body

        private static Material Mat(Color c, float smooth)
        {
            Shader sh = Shader.Find("HDRP/Lit");
            Material m = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
            m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static Transform Piece(Transform parent, PrimitiveType kind, Vector3 pos, Vector3 scale, Material m, bool solid)
        {
            GameObject g = GameObject.CreatePrimitive(kind);
            Collider c = g.GetComponent<Collider>();
            if (!solid && c != null) Destroy(c);   // (a solid piece keeps its collider on the default layer: the "Colliders" layer is not drawn by the cameras)
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        // A tunnel stub in front of the wall: a dark patch where the wall opens, silk-lined side slabs, a roof and a floor, a silk sheet
        // hanging across the front (hinged at the top), and pale trip-lines fanned over the floor. Local z runs from the front plane
        // (0) out into the room; the wall is at -Depth.
        private void Build()
        {
            if (silkMat == null) silkMat = Mat(new Color(0.78f, 0.75f, 0.66f), 0.25f);        // the trip-lines: pale, so they show where stepping sets it off
            if (slabMat == null) slabMat = Mat(new Color(0.26f, 0.24f, 0.20f), 0.1f);          // the tunnel lining: dull grey-brown silk and grit (a pale one blew out in a torch beam)
            if (darkMat == null) darkMat = Mat(new Color(0.01f, 0.01f, 0.012f), 0f);
            if (sheetMat == null) sheetMat = Mat(new Color(0.42f, 0.40f, 0.34f), 0.1f);
            if (bodyMat == null) bodyMat = Mat(new Color(0.05f, 0.04f, 0.04f), 0.6f);

            root = new GameObject("HungToDry_FunnelNest").transform;
            root.position = home; root.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            float w = Width, h = Height, d = Depth;
            Piece(root, PrimitiveType.Cube, new Vector3(0f, h * 0.5f, -d + 0.02f), new Vector3(w, h, 0.03f), darkMat, false);          // the opening in the wall
            Piece(root, PrimitiveType.Cube, new Vector3(0f, 0.02f, -d * 0.5f), new Vector3(w, 0.04f, d), darkMat, false);              // tunnel floor
            Piece(root, PrimitiveType.Cube, new Vector3(-w * 0.5f - 0.06f, h * 0.5f, -d * 0.5f), new Vector3(0.12f, h, d), slabMat, true);   // side slabs
            Piece(root, PrimitiveType.Cube, new Vector3(w * 0.5f + 0.06f, h * 0.5f, -d * 0.5f), new Vector3(0.12f, h, d), slabMat, true);
            Piece(root, PrimitiveType.Cube, new Vector3(0f, h + 0.06f, -d * 0.5f), new Vector3(w + 0.24f, 0.12f, d), slabMat, true);          // roof
            // the sheet: hinged at its top edge, hangs closed across the front plane
            sheetPivot = new GameObject("SheetPivot").transform;
            sheetPivot.SetParent(root, false); sheetPivot.localPosition = new Vector3(0f, h, 0f);
            Transform sheet = Piece(sheetPivot, PrimitiveType.Cube, new Vector3(0f, -h * 0.5f, 0f), new Vector3(w + 0.1f, h, 0.05f), sheetMat, true);
            sheetMesh = sheet;
            creakSrc = MakeCreakSource();
            sheetBlock = sheet.GetComponent<Collider>();
            // trip-lines on the floor, fanned out over the zone
            const int count = 9;
            for (int i = 0; i < count; i++)
            {
                float yaw = (i - (count - 1) * 0.5f) * 15f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                float len = ZoneDepth * (0.75f + 0.25f * (i % 3) / 2f);
                Transform t = Piece(root, PrimitiveType.Cylinder, q * new Vector3(0f, 0.025f, len * 0.5f), new Vector3(0.012f, len * 0.5f, 0.012f), silkMat, false);
                t.localRotation = q * Quaternion.Euler(90f, 0f, 0f);
            }

            if (FunnelNestModel.Ready)
            {
                try
                {
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;   // the primitives stay, unseen, as the solid parts
                    modelSheetPivot = FunnelNestModel.Build(root);
                    modelSheet = modelSheetPivot.Find("Sheet"); modelTorn = modelSheetPivot.Find("SheetTorn");
                }
                catch (Exception e) { Plugin.Log.LogWarning("FunnelWebSpiderAI: nest model failed (" + e.Message + ")"); modelSheetPivot = null; }
            }

            float scale = BodyScale;
            if (FunnelSpiderModel.Ready)
            {
                scale = FootSpan / FunnelSpiderModel.FeetAcross;
                body = FunnelSpiderModel.Build(root, 1f);
            }
            else if (TrapdoorSpiderModel.Ready)
            {
                scale = FootSpan / TrapdoorSpiderModel.FeetAcross;
                body = TrapdoorSpiderModel.Build(root, 1f);   // no funnel web model files: the trapdoor spider's stands in
            }
            else
            {
                body = new GameObject("PlaceholderBody").transform;
                body.SetParent(root, false);
                BuildBody(body);
            }
            body.localScale = Vector3.one * scale;
            frontLegL = body.Find("body/leg1_L_coxa"); frontLegR = body.Find("body/leg1_R_coxa");
            bodyRenderers = body.GetComponentsInChildren<Renderer>(true);
            collisionObj = transform.Find("Collision");
            built = true;
            Visuals();
        }

        private static void BuildBody(Transform b)
        {
            Piece(b, PrimitiveType.Sphere, new Vector3(0f, 0.30f, 0.35f), new Vector3(0.75f, 0.5f, 0.85f), bodyMat, false);
            Piece(b, PrimitiveType.Sphere, new Vector3(0f, 0.34f, -0.35f), new Vector3(0.9f, 0.7f, 1.05f), bodyMat, false);
            Piece(b, PrimitiveType.Sphere, new Vector3(0.15f, 0.38f, 0.78f), new Vector3(0.12f, 0.14f, 0.34f), bodyMat, false);
            Piece(b, PrimitiveType.Sphere, new Vector3(-0.15f, 0.38f, 0.78f), new Vector3(0.12f, 0.14f, 0.34f), bodyMat, false);
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = 0.55f - (i / 2) * 0.3f;
                Transform leg = Piece(b, PrimitiveType.Capsule, new Vector3(side * 0.5f, 0.2f, z), new Vector3(0.12f, 0.55f, 0.12f), bodyMat, false);
                leg.localRotation = Quaternion.Euler(0f, 0f, side * -62f);
            }
        }

        // ---------------------------------------------------------------- every game: draw the current phase

        internal static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private static void Show(Transform t, bool on) { if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        private void Visuals()
        {
            if (!built || root == null) return;
            float t = Time.time - phaseAt;
            float sheet = 0f, out01 = 0f, shake = 0f, torn = 0f;     // sheet: 0 = hanging shut, 1 = swung open; out01: 0 = body inside, 1 = front half thrown out
            if (isEnemyDead) { sheet = 1f; out01 = 0.55f; }
            else switch (phase)
            {
                case Phase.Flinch: shake = 1f; break;
                case Phase.Torn:      // the sheet was torn by the rescue: it hangs half open and askew, then the spider spins it shut again
                    torn = 1f - Ease((t - (TornSecs - 3f)) / 3f);
                    sheet = TornOpen * torn;
                    break;
                case Phase.Lunge: sheet = Ease(t / 0.1f); out01 = Ease(t / LungeSecs); break;
                case Phase.Hold: sheet = 1f; out01 = 1f; break;
                case Phase.Pull:
                    out01 = 1f - Ease(Mathf.Max(0f, t - 0.5f) / (PullSecs * 0.7f));
                    sheet = t < PullSecs * 0.75f ? 1f : 1f - Ease((t - PullSecs * 0.75f) / (PullSecs * 0.25f));
                    break;
                case Phase.Retreat:
                    out01 = 1f - Ease(t / (RetreatSecs * 0.7f));
                    sheet = t < RetreatSecs * 0.6f ? 1f : 1f - Ease((t - RetreatSecs * 0.6f) / (RetreatSecs * 0.4f));
                    break;
            }
            // the sheet shivers while the spider flinches (threads shaking)
            sheetPivot.localRotation = Quaternion.Euler(-SheetOpen * sheet + (shake > 0f ? Mathf.Sin(Time.time * 60f) * 2.5f : 0f), 0f, 14f * torn);
            if (modelSheetPivot != null)
            {
                bool tornLook = phase == Phase.Torn && !isEnemyDead;
                Show(modelSheet, !tornLook);
                Show(modelTorn, tornLook);
                modelSheetPivot.localRotation = Quaternion.Euler(-SheetOpen * sheet, 0f, 0f);
            }
            float sy = Mathf.Lerp(1f, 0.7f, torn);      // a torn sheet is shorter (it hangs from its hinge)
            sheetMesh.localScale = new Vector3(Width + 0.1f, Height * sy, 0.05f);
            sheetMesh.localPosition = new Vector3(0f, -Height * sy * 0.5f, 0f);
            if (sheetBlock != null) sheetBlock.enabled = sheet < 0.2f;
            PoseFrontLegs(t);
            PlayEffects();
            if (mapDot != null) mapDot.enabled = !isEnemyDead && Exposed && phase != Phase.Flinch;   // on the radar only while it is out (Matthew's trapdoor call, 15 Dec)

            // the body waits inside, hidden behind the sheet; thrown out it slides along the strike direction
            bool show = isEnemyDead || out01 > 0.01f;
            if (bodyRenderers != null) for (int i = 0; i < bodyRenderers.Length; i++) if (bodyRenderers[i] != null && bodyRenderers[i].enabled != show) bodyRenderers[i].enabled = show;
            Vector3 flat = strikeDir; flat.y = 0f; if (flat.sqrMagnitude < 0.01f) flat = fwd; flat.Normalize();
            Vector3 hiddenPos = home - fwd * HiddenBack;
            Vector3 outPos = home + flat * Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + Vector3.up * 0.05f;
            body.position = Vector3.Lerp(hiddenPos, outPos, out01);
            body.rotation = Quaternion.LookRotation(Vector3.Slerp(fwd, flat, out01).normalized, Vector3.up) * Quaternion.Euler(-10f * out01, 0f, 0f);

            if (collisionObj != null)
            {
                bool hit = out01 > 0.3f;
                if (collisionObj.gameObject.activeSelf != hit) collisionObj.gameObject.SetActive(hit);
                if (hit) collisionObj.position = body.position + Vector3.up * 0.5f;
            }
            if (eye != null) eye.position = body.position + Vector3.up * 0.5f + flat * 0.5f;
        }

        private const float SpreadDeg = 12f, GrabDeg = 38f;
        private void PoseFrontLegs(float t)
        {
            if (frontLegL == null || frontLegR == null) return;
            float yaw;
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
                AudioClip c = phase == Phase.Lunge ? lungeClip : pullClip;
                if (c != null && creatureSFX != null) creatureSFX.PlayOneShot(c);
            }
            catch (Exception e) { Plugin.Log.LogWarning("FunnelWebSpiderAI: effects failed (" + e.Message + ")"); }
        }

        // ---------------------------------------------------------------- owner: when to strike

        public override void Update()
        {
            base.Update();
            if (!built) return;
            if (IsOwner && !isEnemyDead && StartOfRound.Instance != null) Think();
            Visuals();
            Warn();
            if (IsOwner && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }
        }

        // Where a point lies in the nest's frame: z out from the front plane, x to the right.
        private void Local(Vector3 p, out float x, out float z, out float y)
        {
            Vector3 d = p - home;
            z = Vector3.Dot(d, fwd); x = Vector3.Dot(d, right); y = d.y;
        }

        // The prey: a living, free player inside the facility whose feet are in the trip-line zone in front of the sheet.
        private PlayerControllerB Toucher()
        {
            PlayerControllerB best = null; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !p.isInsideFactory) continue;
                if (Cocoon.IsCocooned(p) || Cocoon.IsDormant(p) || Cocoon.IsVenomed(p) || Cocoon.IsImmune(p)) continue;
                float x, z, y; Local(p.transform.position, out x, out z, out y);
                if (z < -0.3f || z > ZoneDepth || Mathf.Abs(y) > TouchHeight) continue;
                if (Mathf.Abs(x) > ZoneHalfWidth + z * 0.35f) continue;
                float m = Mathf.Sqrt(x * x + z * z);
                if (m < bestD) { bestD = m; best = p; }
            }
            return best;
        }

        // True while the victim it dragged in is still hung in the tunnel (FunnelCatch sets Captive). When they leave (cut out, dead) it feeds for a while.
        private bool HoldsCaptive()
        {
            if (captive == null) return false;
            CocoonState st;
            bool inside = !captive.isPlayerDead && Cocoon.ActiveStates.TryGetValue((int)captive.playerClientId, out st) && st != null && st.Funnel;
            if (inside) return true;
            Log("the captive (player " + captive.playerClientId + ") is gone from the nest: it feeds for " + FeedSecs + " s.");
            bool rescued = !captive.isPlayerDead;
            captive = null; restUntil = Mathf.Max(restUntil, Time.time + FeedSecs);
            if (rescued) Go(Phase.Torn);
            return false;
        }

        private void Think()
        {
            float t = Time.time - phaseAt;
            switch (phase)
            {
                case Phase.Hidden:
                case Phase.Torn:
                    if (phase == Phase.Torn && t >= TornSecs) { Go(Phase.Hidden); return; }
                    if (Time.time < restUntil || Time.time < nextLook) return;
                    nextLook = Time.time + 0.1f;
                    if (HoldsCaptive() || Time.time < restUntil) return;     // (it has just let go of someone: the feeding pause starts now)
                    PlayerControllerB p = Toucher();
                    if (p != null) Flinch(p);
                    break;
                case Phase.Flinch:
                    if (t >= FlinchSecs) Strike();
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

        private void Flinch(PlayerControllerB p)
        {
            target = p;
            Log("player " + p.playerClientId + " touched a trip-line (" + (p.transform.position - home).magnitude.ToString("0.0") + " m from the front plane); it flinches.");
            Go(Phase.Flinch);
        }

        // After the flinch: strike at where the prey is now (it may have backed off).
        private void Strike()
        {
            PlayerControllerB p = target;
            if (p == null || p.isPlayerDead || !p.isPlayerControlled || !p.isInsideFactory || Cocoon.IsCocooned(p)) { Log("the prey is gone after the flinch."); restUntil = Time.time + 2f; Go(Phase.Hidden); return; }
            float x, z, y; Local(p.transform.position, out x, out z, out y);
            if (z > ZoneDepth + 0.8f || Mathf.Abs(x) > ZoneHalfWidth + 1.5f) { Log("the prey backed out of the zone during the flinch."); restUntil = Time.time + 2f; Go(Phase.Hidden); return; }
            Vector3 d = p.transform.position - home; d.y = 0f;
            Vector3 dir = d.sqrMagnitude < 0.04f ? fwd : d.normalized;
            // keep the lunge inside the cone out of the nest
            float ang = Vector3.SignedAngle(fwd, dir, Vector3.up);
            if (Mathf.Abs(ang) > MaxStrikeDeg) dir = Quaternion.Euler(0f, Mathf.Sign(ang) * MaxStrikeDeg, 0f) * fwd;
            strikeDir = dir;
            strikeDist = Mathf.Max(0.6f, Vector3.Dot(d, dir) + 0.4f);
            missed = UnityEngine.Random.value < MissChance;
            Log("strike at player " + p.playerClientId + (missed ? ", it will miss" : "") + ".");
            Go(Phase.Lunge);
        }

        private void Resolve()
        {
            bool got = false;
            if (!missed && target != null && !target.isPlayerDead && !Cocoon.IsCocooned(target) && !Cocoon.IsDormant(target))
            {
                Vector3 tip = home + strikeDir * (Mathf.Min(Reach, Mathf.Max(0.6f, strikeDist)) + 1.0f);
                got = (target.transform.position - tip).magnitude <= 2.2f;
            }
            if (got)
            {
                Log("HIT player " + target.playerClientId + "; the tug of war starts.");
                Go(Phase.Hold);
                TrapdoorGrip.Send(NetworkObjectId, (int)target.playerClientId, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.Start);
            }
            else
            {
                Log(missed ? "MISS (one in ten)." : "MISS (the prey moved clear).");
                Go(Phase.Retreat);
            }
        }

        // Owner: the victim's game ended the tug of war (TrapdoorGrip.Apply). Lost = dragged in; otherwise it lets go and draws back.
        internal void GripEnded(int victim, byte how)
        {
            if (phase != Phase.Hold || target == null || (int)target.playerClientId != victim) return;
            if (how == TrapdoorGrip.Lost) { Log("the tug of war is lost: it drags player " + victim + " in, head first."); Go(Phase.Pull); }
            else { Log("the tug of war ended (" + (how == TrapdoorGrip.Escaped ? "they broke free" : "it let go") + ")."); Go(Phase.Retreat); }
        }

        // A blow while it is drawing the victim in (before the wrap): it lets go. The victim is freed and put down outside the trip-line zone.
        private void DropCatch()
        {
            PlayerControllerB v = target;
            Log("it was hit during the pull: it lets go of player " + (v != null ? (int)v.playerClientId : -1) + ".");
            captive = null;
            if (v != null) CocoonNet.RequestRelease((int)v.playerClientId, false);
            Go(Phase.Retreat);
        }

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

        internal const string StateName = "HungToDry.FunnelAIState";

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
                FunnelWebSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner || a.seq == sq) return;
                a.seq = sq; a.phase = (Phase)ph; a.phaseAt = Time.time; a.strikeDir = dir; a.strikeDist = dist;
                Log("(not the owner) it is now " + a.phase + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("FunnelWebSpiderAI state message failed: " + e.Message); }
        }


        // ---------------------------------------------------------------- the warning, and where a freed victim is put down

        private AudioSource MakeCreakSource()
        {
            GameObject g = new GameObject("Creak");
            g.transform.SetParent(root, false); g.transform.localPosition = new Vector3(0f, 0.8f, -0.3f);
            AudioSource a = g.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1f; a.maxDistance = CreakRange + 1f; a.volume = 0.5f;
            return a;
        }

        // Two short procedural sounds, no assets: a dry click (threads snapping) and a low creak (silk stretching).
        private static AudioClip[] MakeCreaks()
        {
            const int rate = 44100;
            System.Random rnd = new System.Random(1512);
            float[] click = new float[rate / 10];
            for (int i = 0; i < click.Length; i++) { float env = Mathf.Exp(-i / 180f); click[i] = ((float)rnd.NextDouble() * 2f - 1f) * env * (i % 40 < 20 ? 1f : 0.4f); }
            float[] creak = new float[(int)(rate * 0.45f)];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < creak.Length; i++)
            {
                float t = i / (float)creak.Length;
                float f = Mathf.Lerp(70f, 135f, Mathf.Sin(t * Mathf.PI)) + (float)rnd.NextDouble() * 8f;
                ph += f / rate; ph -= Mathf.Floor(ph);
                float saw = ph * 2f - 1f;
                lp += 0.15f * (saw - lp);
                creak[i] = lp * Mathf.Sin(t * Mathf.PI) * 0.8f * (0.6f + 0.4f * Mathf.Sin(t * 70f));
            }
            AudioClip c1 = AudioClip.Create("HungToDryFunnelClick", click.Length, 1, rate, false); c1.SetData(click, 0);
            AudioClip c2 = AudioClip.Create("HungToDryFunnelCreak", creak.Length, 1, rate, false); c2.SetData(creak, 0);
            return new AudioClip[] { c1, c2 };
        }

        // Every game, for its own player: while the nest waits and someone comes within CreakRange, an occasional faint click or creak.
        private void Warn()
        {
            if (creakSrc == null || Time.time < nextCreak) return;
            if (Exposed) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || me.isPlayerDead || !me.isInsideFactory || Cocoon.IsCocooned(me)) return;
            if ((me.transform.position - home).sqrMagnitude > CreakRange * CreakRange) return;
            nextCreak = Time.time + UnityEngine.Random.Range(2.5f, 5f);
            if (creaks == null) creaks = MakeCreaks();
            int pick = UnityEngine.Random.value < 0.6f ? 0 : 1;
            creakSrc.PlayOneShot(creaks[pick], 0.6f);
            Plugin.Log.LogInfo("[FUNNELCREAK] " + (pick == 0 ? "click" : "creak") + " played, " + Mathf.Sqrt((me.transform.position - home).sqrMagnitude).ToString("0.0") + " m from the nest, volume " + creakSrc.volume);
        }

        // Where a freed victim is set down: past the trip-line zone, on walkable ground, in front of the nest if there is room.
        internal static Vector3 SafeSpot(Vector3 home, Vector3 fwd)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float[] dist = { 3.8f, 4.6f, 5.6f };
            float[] yaw = { 0f, 25f, -25f, 50f, -50f };
            foreach (float d in dist)
                foreach (float a in yaw)
                {
                    Vector3 want = home + Quaternion.Euler(0f, a, 0f) * fwd * d;
                    UnityEngine.AI.NavMeshHit hit;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(want, out hit, 1.0f, -1)) continue;
                    Vector3 off = hit.position - home;
                    float z = Vector3.Dot(off, fwd), x = Vector3.Dot(off, right);
                    if (z > ZoneDepth + 0.6f || Mathf.Abs(x) > ZoneHalfWidth + z * 0.35f + 0.6f)
                        return hit.position;
                }
            return home + fwd * (ZoneDepth + 1f);   // no mapped ground found: still out of the zone
        }

        // ---------------------------------------------------------------- hits and death

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            enemyHP -= force;
            if (!IsOwner) return;
            if (enemyHP <= 0) { KillEnemyOnOwnerClient(); return; }
            if (phase == Phase.Hold) LetGo("it was hit");
            else if (phase == Phase.Pull) DropCatch();
            else if (phase == Phase.Lunge || phase == Phase.Flinch) Go(Phase.Retreat);
        }

        public override void KillEnemy(bool destroy = false)
        {
            base.KillEnemy(destroy);
            Log("died.");
        }
    }
}
