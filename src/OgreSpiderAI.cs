// The ogre-faced (net-casting) spider: an INDOOR ambusher that hangs head-down above doorways and in dark corners and, when a player
// walks underneath, drops on its line and stretches its net over the player's head (OgreNet: blind, suffocation, mash to free).
// Own EnemyAI class modelled on TrapdoorSpiderAI/FunnelWebSpiderAI: LethalLib prefab, rarity 0 (the mod places them, OgrePlacement),
// own state sync by named message. Design: SpiderCocoon\design_ogre_faced_spider.md, plan: plan_ogre_faced_spider.md. Log tag [OGRE].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class OgreSpiderEntity
    {
        internal const string PrefabName = "HungToDryOgreSpider";
        internal const string DisplayName = "Ogre-faced Spider";
        private static EnemyType type;
        internal static EnemyType Type { get { return type; } }
        internal static bool Enabled { get { return type != null && type.enemyPrefab != null && Plugin.OgreSpiders.Value; } }

        // Only called when LethalLib is loaded (its types are only touched from here).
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
            type.PowerLevel = 1.5f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = 2;
            type.probabilityCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.numberSpawnedFalloff = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            type.canDie = true;
            type.canBeStunned = true;                  // a stun or flash makes it fall back (OgreSpiderAI)
            type.canBeDestroyed = true;
            type.disableAnimatorWhenFar = false;
            type.WaterType = EnemyWaterType.LandOnly;
            type.audioClips = new AudioClip[0];
            type.miscAnimations = new MiscAnimation[0];

            NavMeshAgent agent = prefab.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f; agent.height = 0.6f; agent.speed = 0f; agent.angularSpeed = 0f; agent.acceleration = 1f; agent.stoppingDistance = 0f;
            agent.enabled = false;   // the ogre never walks: with the agent off, a spawn over a doorway (off the navmesh) cannot log "Failed to create agent" (OgreNavFix.cs)

            OgreSpiderAI ai = prefab.AddComponent<OgreSpiderAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            ai.AIIntervalTime = 0.25f;
            ai.enemyHP = OgreSpiderAI.FullHP;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");
            ai.eye = Child(prefab.transform, "Eye", new Vector3(0f, -0.2f, 0.3f), -1);

            // what players hit and scan
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, -0.3f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(0.8f, 1.0f, 0.8f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, -0.3f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = DisplayName; node.subText = ""; node.nodeType = 1; node.maxRange = 10; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = DisplayName;
            info.displayText = DisplayName + "\n\nHangs head-down over doorways and in dark corners, holding a net of woolly silk. The net goes over the head of whatever walks beneath, leaving it blind and short of air."
                + "\n\nThe silk can be torn, faster with a second pair of hands. A sharp shock as it tenses to strike has been seen to spoil its aim.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            LethalLib.Modules.Enemies.RegisterEnemy(type, 0, LethalLib.Modules.Levels.LevelTypes.None, LethalLib.Modules.Enemies.SpawnType.Default, info);
            Plugin.Log.LogInfo("OgreSpiderAI: registered with LethalLib.");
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
            AudioSource a = Child(parent, name, new Vector3(0f, 0.2f, 0f), -1).gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 2f; a.maxDistance = 20f;
            return a;
        }
    }

    internal enum OgreState : byte { Hang, Tell, Lunge, FallBack, Cooldown, Dead, Roam }

    // Frame: transform.position = the ANCHOR (where the dragline is fixed: the lintel above a door or a ceiling corner). The spider hangs
    // head-down HangLen below it and, in a lunge, drops another DropLen to head height. Host decides, every game animates from the state.
    public class OgreSpiderAI : EnemyAI
    {
        internal const int FullHP = 3;
        internal const string LogTag = "[OGRE] ";
        internal const string StateName = "HtD_OgreState";

        // ---- tunables (metres, seconds) ----
        internal static float TellSeconds = 1.2f;       // the warning: creak, net shimmer, legs spread
        internal static float LungeSeconds = 0.3f;      // the drop on the line with the net stretched wide
        internal static float FallBackSeconds = 1.4f;   // climbing back up the line
        internal static float CooldownSeconds = 12f;    // re-spinning the net
        internal static float DetectRadius = 2.5f;      // a living player this close (flat) under the rig starts the tell
        internal const float NetRestClear = 2.2f;         // at rest the net hangs this high above the floor: a walker passes under it
        internal const float MaxRestLen = 1.3f;
        internal const float BodyScale = 1f;                 // Militus 20 Dec: tried 0.7, he took it back (it only looked big up close)
        internal const float NetBelowBody = 0.95f * BodyScale;        // the net hangs about this far under the body's middle with the legs spread
        internal const float NetOverHead = 1.7f;          // a lunge puts the net this high above the victim's feet (just over the head)
        internal const float BodyBelowAnchor = 0.2f * BodyScale;      // the model's body origin hangs this far below the line's end
        internal static float FloorBelow = 5.8f;        // players further below the anchor than this are on another floor
        // it hangs at one spot, then roams along the ceiling to another doorway top or dark corner to ambush from (no home web, Militus 20 Dec)
        internal static float StayNestMin = 25f, StayNestMax = 50f;     // seconds before it tries again when there was nowhere to go
        internal static float StayHideMin = 45f, StayHideMax = 90f;     // seconds at a spot before it moves on
        internal static float RoamSpeed = 2.5f;                         // m/s along the ceiling
        internal const float LeaveClearRadius = 10f;                    // it does not set off while a player is this close (flat)
        internal static bool LogEvents = true;

        internal static readonly Dictionary<ulong, OgreSpiderAI> All = new Dictionary<ulong, OgreSpiderAI>();
        // Host: raised when a lunge nets a player (after OgreNet.Apply).
        internal static event System.Action<OgreSpiderAI, PlayerControllerB> Caught;

        private OgreState state = OgreState.Hang;
        private OgreState animState = OgreState.Hang;   // the state last drawn, and how flat to the ceiling it was drawn
        private float flinchAt = -10f;                  // when it was last hit (every game)
        private float clingNow = 1f, clingFrom = 1f;    // (clingFrom: as it was when that state began, so a cut-short drop climbs from there)
        private byte seq;
        private float stateAt;
        private PlayerControllerB victim;
        private int victimId = -1;
        private Vector3 anchor;
        private OgreSpiderModel model;
        private float drop;             // 0..1: how far down its line it is (animation, every game)
        private float dropFrom;
        private float restLen = 0.7f;   // the line out at rest: measured from the floor under the anchor (Measure)
        private float halfWidth = 1.9f;  // how wide the rig may be (room to each side of the anchor)
        private float dropLen = 0.5f;   // how far this lunge drops (set from the victim's height when it starts)

        // roaming: the anchor is where the spider is now; the nest is the spot it last settled at (or is heading to after a floor spawn)
        private Vector3 nestPos; private float nestYaw;
        private bool atNest = true, roaming, flee;
        private Vector3 roamFrom, roamTo; private float roamYawFrom, roamYawTo, roamDur; private bool roamToNest;
        private float stay;             // how long it waits at its current spot before it moves on
        private float resendAt;         // host: a spider that moved itself at spawn tells the other games once they have it
        private float lenNow = 0.7f;    // the line length drawn now (it clings to the ceiling while it crawls)
        private Transform hitBox, scanNode;   // follow the body down its line, so what is seen is what can be hit and scanned
        private readonly ZapShake zap = new ZapShake();   // ZapShake.cs
        private bool spoiled;           // this attack was hit or stunned: its net takes nobody
        private static OgreSpiderAI netOnMe;  // the spider whose net is on this game's player, so its death frees them

        internal OgreState State { get { return state; } }
        internal Vector3 Anchor { get { return anchor; } }
        private bool Attacking { get { return state == OgreState.Tell || state == OgreState.Lunge; } }
        internal string NetInfo() { return model != null ? model.NetInfo() : "no model"; }

        private static void Log(string s) { if (LogEvents) Plugin.Log.LogInfo(LogTag + s); }

        public override void Start()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            anchor = transform.position;
            hitBox = transform.Find("Collision"); scanNode = transform.Find("ScanNode");
            OgreNet.Prepare();
            base.Start();
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            nestPos = anchor; nestYaw = transform.eulerAngles.y;
            stateAt = Time.time;   // the wait before it first moves on starts now, not at 0
            Vector3 startAt = anchor;
            float startYaw = nestYaw;
            bool adopted = IsOwner && AdoptNest(out startAt, out startYaw);
            if (adopted)
            {
                anchor = nestPos; transform.position = nestPos; transform.rotation = Quaternion.Euler(0f, nestYaw, 0f);
            }
            Measure(); lenNow = restLen; stay = Random.Range(StayHideMin, StayHideMax);
            try { model = OgreSpiderModel.Build(anchor, transform.eulerAngles.y, halfWidth, restLen); }
            catch (System.Exception e) { model = null; Plugin.Log.LogWarning("OgreSpiderAI: no body (" + e + ")"); }
            if (adopted && (startAt - nestPos).sqrMagnitude > 0.01f)
            {
                anchor = startAt; atNest = false; transform.position = startAt; transform.rotation = Quaternion.Euler(0f, startYaw, 0f);
                if (model != null) model.Place(startAt, startYaw);
                Measure(); lenNow = restLen; stay = 5f;      // a moment to settle, then it crawls to the spot it picked
            }
            if (adopted) { seq++; resendAt = Time.time + 1.5f; }
            Log("appeared at " + anchor.ToString("F1") + " (owner=" + IsOwner + ").");
        }

        // Host: a spider that appears on the floor (Imperium, another mod) is snapped to the navmesh, climbs to the ceiling above and picks a nest from
        // the doorway tops and dark corners (it crawls there after a few seconds). A spider the mod placed already hangs high: left alone.
        private bool AdoptNest(out Vector3 start, out float startYaw)
        {
            start = anchor; startYaw = transform.eulerAngles.y;
            RaycastHit h;
            if (!Physics.Raycast(anchor + Vector3.up * 0.2f, Vector3.down, out h, 2.2f, OgrePlacement.Mask(), QueryTriggerInteraction.Ignore)) return false;
            NavMeshHit nh;
            Vector3 floor = NavMesh.SamplePosition(anchor, out nh, 3f, NavMesh.AllAreas) ? nh.position : h.point;
            Vector3 above;
            bool haveCeiling = OgrePlacement.CeilingPoint(floor, out above);
            OgrePlacement.EnsureKnown();
            List<Vector3> avoid = new List<Vector3>();
            foreach (OgreSpiderAI a in All.Values)
                if (a != null && a != this && !a.isEnemyDead) { avoid.Add(a.nestPos); avoid.Add(a.anchor); }
            OgrePlacement.Spot s;
            if (haveCeiling && OgrePlacement.FindHide(above, avoid, out s))
            {
                nestPos = s.Anchor; nestYaw = s.Yaw;
                start = above; atNest = false;
            }
            else if (OgrePlacement.Nearest(floor, avoid, out s))
            {
                nestPos = s.Anchor; nestYaw = s.Yaw;
                start = nestPos; startYaw = nestYaw;
            }
            else if (haveCeiling) { nestPos = above; nestYaw = startYaw; start = above; }
            else { Log("spawned on the floor at " + anchor.ToString("F1") + " with no ceiling or nest to go to: it stays here."); return false; }
            Log("spawned on the floor: snapped to the navmesh, nest chosen at " + nestPos.ToString("F1") + ".");
            return true;
        }

        // Every game: the floor under the anchor decides how far down the net hangs at rest (so a walker passes under it), the walls beside it
        // decide halfWidth (passed to the model, logged as the room for a rig).
        private void Measure()
        {
            int mask = OgrePlacement.Mask();
            RaycastHit h;
            float floorY = Physics.Raycast(anchor, Vector3.down, out h, 14f, mask, QueryTriggerInteraction.Ignore) ? h.point.y : anchor.y - 3.5f;
            restLen = Mathf.Clamp(anchor.y - BodyBelowAnchor - (floorY + NetRestClear + NetBelowBody), 0.05f, MaxRestLen);
            Vector3 right = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * Vector3.right;
            Vector3 at = anchor + Vector3.down * 0.4f;
            float l = Physics.Raycast(at, -right, out h, 2.2f, mask, QueryTriggerInteraction.Ignore) ? h.distance : 2.2f;
            float r = Physics.Raycast(at, right, out h, 2.2f, mask, QueryTriggerInteraction.Ignore) ? h.distance : 2.2f;
            halfWidth = Mathf.Clamp(Mathf.Min(l, r) - 0.1f, 0.5f, 2.2f);
            Log("rig at " + anchor.ToString("F1") + ": floor " + (anchor.y - floorY).ToString("0.0") + " m below, line "
                + restLen.ToString("0.00") + " m at rest, room for a rig " + (halfWidth * 2f).ToString("0.0") + " m wide.");
        }

        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, OgreSpiderAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }

        public override void OnDestroy()
        {
            if (model != null) model.Destroy();
            FreeMine();   // a despawned spider (a kill with destroy, another mod) leaves no net behind
            if (NetworkObject != null) All.Remove(NetworkObjectId);
            base.OnDestroy();
        }

        // Every game frees its own player if this spider's net is on them.
        private void FreeMine()
        {
            if (netOnMe != this) return;
            netOnMe = null;
            if (StartOfRound.Instance != null) OgreNet.Remove(StartOfRound.Instance.localPlayerController, false);
        }

        // ---------------------------------------------------------------- the host decides

        public override void DoAIInterval()
        {
            // no chasing: it never moves along the ground (speed 0), so the base class's pathing is not called
            if (!IsOwner || isEnemyDead || state != OgreState.Hang || stunNormalizedTimer > 0f) return;
            MeasureSpeeds();
            PlayerControllerB p = FindPrey();
            if (p == null)
            {
                if (Time.time - stateAt > stay && !PlayerNear()) StartRoam();
                return;
            }
            victim = p; victimId = (int)p.playerClientId;
            Log("player " + victimId + " is under it (" + FlatDist(p).ToString("0.0") + " m): the tell begins.");
            Go(OgreState.Tell);
        }

        private bool PlayerNear()
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory
                    && FlatDist(p) < LeaveClearRadius && Mathf.Abs(p.transform.position.y - anchor.y) < FloorBelow) return true;
            return false;
        }

        // Host: set off for the spot picked at a floor spawn (atNest false), else for another doorway top / dark corner.
        // False if there is nowhere to go.
        private bool StartRoam()
        {
            Vector3 to; float yaw; bool toNest;
            if (!atNest) { to = nestPos; yaw = nestYaw; toNest = true; }
            else
            {
                List<Vector3> avoid = new List<Vector3>();
                foreach (OgreSpiderAI a in All.Values)
                    if (a != null && a != this && !a.isEnemyDead) { avoid.Add(a.anchor); if (a.roaming) avoid.Add(a.roamTo); }
                OgrePlacement.Spot s;
                if (!OgrePlacement.FindHide(anchor, avoid, out s))
                {
                    stay = Random.Range(StayNestMin, StayNestMax);
                    stateAt = Time.time;
                    return false;
                }
                to = s.Anchor; yaw = s.Yaw; toNest = false;
            }
            roamFrom = anchor; roamTo = to; roamYawFrom = transform.eulerAngles.y; roamYawTo = yaw; roamToNest = toNest;
            roamDur = Mathf.Max(1f, Vector3.Distance(anchor, to) / RoamSpeed);
            flee = false;
            Log("sets off for a hiding place at " + to.ToString("F1") + " (" + roamDur.ToString("0") + " s).");
            Go(OgreState.Roam);
            return true;
        }

        // Every game: it has arrived (or something interrupted the crawl): the anchor is the new spot and the line is measured there.
        private void FinishRoam()
        {
            if (!roaming) return;
            roaming = false;
            // no home web (Militus 20 Dec): wherever it stops becomes where it hangs
            anchor = roamTo; atNest = true; nestPos = anchor; nestYaw = roamYawTo;
            transform.position = anchor; transform.rotation = Quaternion.Euler(0f, roamYawTo, 0f);
            serverPosition = anchor;   // the game pulls a non-owner's spider back to serverPosition every frame
            faceYaw = roamYawTo;
            if (model != null) model.Place(anchor, roamYawTo);
            Measure();
            stay = Random.Range(StayHideMin, StayHideMax);
        }

        private float FlatDist(PlayerControllerB p)
        {
            Vector3 d = p.transform.position - anchor; d.y = 0f;
            return d.magnitude;
        }

        // Walking speed of each player, measured between the host's AI ticks (so the drop can start before they are under it).
        private static readonly Dictionary<int, Vector3> lastPos = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, Vector3> speedOf = new Dictionary<int, Vector3>();
        private static float lastSpeedAt;
        private float faceYaw = float.NaN;
        internal const float LeadSeconds = TellSecondsConst + 0.3f;   // from the start of the tell until the net is at the bottom
        private const float TellSecondsConst = 1.2f;
        internal const float LeadRadius = 0.9f;                       // the head is predicted to be this close (flat) under the rig when the net lands

        private void MeasureSpeeds()
        {
            float dt = Time.time - lastSpeedAt;
            if (dt < 0.2f) return;   // shared by all ogres: whichever thinks first measures, the others read it
            lastSpeedAt = Time.time;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled) continue;
                int id = (int)p.playerClientId; Vector3 prev, pos = p.transform.position;
                Vector3 v = lastPos.TryGetValue(id, out prev) && dt < 1f ? (pos - prev) / dt : Vector3.zero;
                v.y = 0f;
                Vector3 old; speedOf[id] = speedOf.TryGetValue(id, out old) ? Vector3.Lerp(old, v, 0.5f) : v;   // smoothed
                lastPos[id] = pos;
            }
        }

        // Where this player's head will be when the net lands, if they keep walking the way they are.
        private Vector3 LedFlat(PlayerControllerB p)
        {
            Vector3 v; speedOf.TryGetValue((int)p.playerClientId, out v);
            Vector3 d = p.transform.position + v * LeadSeconds - anchor; d.y = 0f;
            return d;
        }

        // Is that player under the rig, where FindPrey would pick them (standing there; the lead for a walking player is not counted)?
        // (Bob asks before he leaves his rider: JumpingSpiderWard.cs)
        internal bool Threatens(PlayerControllerB p)
        {
            if (isEnemyDead || !Eligible(p)) return false;
            float dy = anchor.y - p.transform.position.y;
            return dy >= 0.5f && dy <= FloorBelow && FlatDist(p) < DetectRadius && ClearTo(p);
        }

        // Nothing solid between the spot under the rig and the player, level with their head, and no shut door. A facility door's panel is on
        // layer 9 (InteractableObject), which the level mask leaves out; on that layer only a shut door counts.
        private bool ClearTo(PlayerControllerB p)
        {
            Vector3 head = p.transform.position + Vector3.up * 1.5f;
            Vector3 from = new Vector3(anchor.x, head.y, anchor.z);
            if (Physics.Linecast(from, head, OgrePlacement.Mask(), QueryTriggerInteraction.Ignore)) return false;
            Vector3 d = head - from;
            foreach (RaycastHit h in Physics.RaycastAll(from, d.normalized, d.magnitude, 1 << 9, QueryTriggerInteraction.Ignore))
            {
                // the panel is the DoorLock's object, a child of it or beside it
                DoorLock door = h.collider.GetComponentInParent<DoorLock>();
                if (door == null && h.collider.transform.parent != null) door = h.collider.transform.parent.GetComponentInChildren<DoorLock>();
                if (door != null && !door.isDoorOpened) return false;
            }
            return true;
        }

        // A living, free player inside the facility on this floor and close enough under the rig.
        private PlayerControllerB FindPrey()
        {
            PlayerControllerB best = null; float bestD = DetectRadius;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Eligible(p)) continue;
                float dy = anchor.y - p.transform.position.y;
                if (dy < 0.5f || dy > FloorBelow) continue;
                float d = FlatDist(p);
                if (LeadsUnderNet(p, d)) d = Mathf.Min(d, DetectRadius - 0.01f);
                if (d < bestD && ClearTo(p))
                {
                    if (JumpingSpiderAI.PetOn(p)) { Ward.NoteNetRefused(p); continue; }   // Bob on their head: the net never sticks to them (JumpingSpiderWard.cs); logged only when this would have been the target
                    bestD = d; best = p;
                }
            }
            return best;
        }

        // leading the player: under it already, or walking so that the net will land on their head
        private bool LeadsUnderNet(PlayerControllerB p, float flatDist)
        {
            if (!(LedFlat(p).magnitude <= LeadRadius && flatDist <= DetectRadius + 6f)) return false;
            Vector3 v;
            return speedOf.TryGetValue((int)p.playerClientId, out v) && v.sqrMagnitude > 1f;
        }

        // A player already under a net is left alone, and so is one something else has hold of (OgreNet takes the net off those at once).
        private static bool Eligible(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory && !p.isInHangarShipRoom
                && !Cocoon.IsCocooned(p) && !Cocoon.IsDormant(p) && !OgreNet.IsNetted(p)
                && !TrapdoorGrip.Holds((int)p.playerClientId) && !SpiderRide.Grabbed(p);
        }

        public override void Update()
        {
            base.Update();
            // a stunned crawl stands still: its clock is held (every game counts the stun down itself)
            if (state == OgreState.Roam && stunNormalizedTimer > 0f) stateAt += Time.deltaTime;
            float t = Time.time - stateAt;
            if (IsOwner) OgreHeat.Tick();   // host-side footfall field (the owner is the host)
            if (IsOwner && resendAt > 0f && Time.time > resendAt) { resendAt = 0f; Send(); }
            if ((Attacking || state == OgreState.FallBack) && stunNormalizedTimer > 0f) spoiled = true;
            if (IsOwner && !isEnemyDead) Advance(t);
            LocalContact();
            Animate(Time.time - stateAt);   // read again: Advance may have started a new state this frame
        }

        private void Advance(float t)
        {
            // a stun or flash (or a blow, see HitEnemy) in the tell or the lunge makes it fall back: no net
            if (Attacking && stunNormalizedTimer > 0f)
            {
                Log("stunned in the " + state + ": it falls back, no net.");
                Go(OgreState.FallBack);
                return;
            }
            switch (state)
            {
                case OgreState.Tell:
                    if (t >= TellSeconds) Go(OgreState.Lunge);
                    break;
                case OgreState.Lunge:
                    // (drop 1: a finished lunge reaches the bottom, and this frame's LocalContact checks it there)
                    if (t >= LungeSeconds) { drop = 1f; Resolve(); Go(OgreState.FallBack); }
                    break;
                case OgreState.FallBack:
                    if (t >= FallBackSeconds) Go(OgreState.Cooldown);
                    break;
                case OgreState.Cooldown:
                    if (t >= CooldownSeconds)
                    {
                        victim = null; victimId = -1;
                        Go(OgreState.Hang);
                        if (flee) { flee = false; StartRoam(); }
                    }
                    break;
                case OgreState.Roam:
                    if (t >= roamDur) { FinishRoam(); Go(OgreState.Hang); }
                    break;
            }
        }

        // The net lands: success is decided by contact on the victim's own game (LocalContact), not here. The host only logs a miss.
        private void Resolve()
        {
            PlayerControllerB p = victim;
            if (p != null && OgreNet.IsNetted(p)) Log("HIT player " + p.playerClientId + ": the net is over their head.");
            else Log(p == null ? "MISS (nobody left)." : "MISS (player " + p.playerClientId + " was not touched by the net).");
        }

        internal const float ContactRadius = 0.85f;   // flat reach of the net around the line
        internal const float ContactBelow = 0.6f, ContactAbove = 0.7f;   // the camera must be within this far under / over the net

        // Every game, every frame while the net is out low: if THIS game's player has their camera in the net, they are wrapped. Their own
        // game decides (so a joiner's hit is what they saw), and OgreNet.Apply tells everyone.
        private void LocalContact()
        {
            if (isEnemyDead || spoiled || stunNormalizedTimer > 0f || !(state == OgreState.Lunge || (state == OgreState.FallBack && drop > 0.5f))) return;
            PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null;
            if (me == null || !Eligible(me) || me.gameplayCamera == null) return;
            Vector3 cam = me.gameplayCamera.transform.position;
            float netY = anchor.y - (restLen + drop * dropLen) - BodyBelowAnchor - NetBelowBody;
            Vector3 d = cam - anchor; d.y = 0f;
            if (d.magnitude > ContactRadius || cam.y > netY + ContactAbove || cam.y < netY - ContactBelow) return;
            if (JumpingSpiderAI.PetOn(me)) { Ward.NoteNetRefused(me); return; }   // (the rider's own game: Bob's mood is synced to every game)
            Log("CONTACT: player " + me.playerClientId + "'s camera touched the net (flat " + d.magnitude.ToString("0.00") + " m, " + (cam.y - netY).ToString("0.00") + " m from it).");
            OgreNet.Apply(me);
            netOnMe = this;
            try { if (Caught != null) Caught(this, me); }
            catch (System.Exception e) { Plugin.Log.LogWarning("OgreSpiderAI: a Caught handler failed (" + e.Message + ")"); }
        }

        internal bool TestRoam() { return StartRoam(); }
        internal void TestForce(OgreState to) { if (victim == null) victim = StartOfRound.Instance.localPlayerController; Go(to); }

        // The lunge drops far enough to put the net just over the victim's head: the body's origin ends NetOverHead + NetBelowBody above their feet.
        private void SetDropLen()
        {
            float feetY = victim != null ? victim.transform.position.y : anchor.y - 3.5f;
            float wantLen = anchor.y - BodyBelowAnchor - (feetY + NetOverHead + NetBelowBody);
            dropLen = Mathf.Clamp(wantLen - restLen, 0.2f, 3f);
        }

        private void Go(OgreState to)
        {
            dropFrom = drop;
            if (to == OgreState.Tell) spoiled = false;
            if (to == OgreState.Lunge) SetDropLen();
            if (to == OgreState.Roam) roaming = true;
            state = to; stateAt = Time.time; seq++;
            Log("-> " + to);
            Send();
        }

        // ---------------------------------------------------------------- every game: the pose

        private void Animate(float t)
        {
            float progress;
            switch (state)
            {
                case OgreState.Lunge: progress = Mathf.Clamp01(t / LungeSeconds); drop = Mathf.Lerp(dropFrom, 1f, progress * progress); break;
                case OgreState.FallBack: progress = Mathf.Clamp01(t / FallBackSeconds); drop = Mathf.Lerp(dropFrom, 0f, progress); break;
                default: drop = Mathf.MoveTowards(drop, 0f, Time.deltaTime * 2f); break;
            }
            // waiting and crawling it clings flat to the ceiling (cling 1) with its line drawn in; for an attack it peels off, lets the line out
            // and drops head down; after a fall-back it climbs back up the line to the ceiling (Militus 20 Dec: hanging was too easy to spot)
            float cl = 1f; bool lineOut = false;
            if (state != animState)
            {
                clingFrom = clingNow; animState = state;
                if (state == OgreState.Tell) OgreCreak.Play(creatureSFX);
            }
            switch (state)
            {
                case OgreState.Tell: cl = 1f - Mathf.Clamp01((t - 0.15f) / 0.8f); lineOut = true; break;
                case OgreState.Lunge: cl = 0f; lineOut = true; break;
                case OgreState.FallBack: cl = Mathf.Lerp(clingFrom, 1f, Mathf.Clamp01((t / FallBackSeconds - 0.6f) / 0.4f)); lineOut = cl < 0.05f; break;
                case OgreState.Dead: cl = Mathf.MoveTowards(clingNow, 0f, Time.deltaTime * 2.5f); lineOut = true; break;   // it peels off, no snap
            }
            clingNow = cl;
            lenNow = Mathf.MoveTowards(lenNow, lineOut ? restLen : 0.05f, Time.deltaTime * (state == OgreState.Tell ? 4f : 1.5f));
            if (state == OgreState.Roam && roaming && !isEnemyDead) CrawlTo(t);
            // 0.15 m under the body origin the model draws (OgreSpiderModel.Pose)
            float bodyY = Mathf.Lerp(-(lenNow + drop * dropLen) - BodyBelowAnchor, -0.15f, cl) - 0.15f;
            Vector3 bodyAt = new Vector3(0f, bodyY, 0f);
            if (hitBox != null) hitBox.localPosition = bodyAt;
            if (scanNode != null) scanNode.localPosition = bodyAt;
            if (model == null) return;
            float spread = 0f, shimmer = 0f;
            if (state == OgreState.Tell) { spread = Mathf.Clamp01(t / 0.4f); shimmer = 1f; }
            else if (state == OgreState.Lunge) spread = 1f;
            if (state != OgreState.Roam && !isEnemyDead) TurnToAim();
            model.Walk = Mathf.MoveTowards(model.Walk, state == OgreState.Roam && stunNormalizedTimer <= 0f ? 1f : 0f, Time.deltaTime * 2f);
            float held = stunNormalizedTimer > 0f ? 0.6f : 0f;                    // a blow makes it recoil, a stun keeps it drawn up
            model.Flinch = Mathf.Max(Mathf.Clamp01(1f - (Time.time - flinchAt) / 0.35f), Mathf.MoveTowards(model.Flinch, held, Time.deltaTime * 4f));
            model.Pose(drop, lenNow, dropLen, spread, shimmer, state == OgreState.Dead, cl);
            zap.Apply(this, model.Body, 0.05f);
        }

        // it turns to face the player it is aiming at, before and during the drop (Militus 20 Dec), and turns back to its resting way after
        private void TurnToAim()
        {
            float want = atNest ? nestYaw : transform.eulerAngles.y;
            if (victim != null && (state == OgreState.Tell || state == OgreState.Lunge || state == OgreState.FallBack))
            {
                Vector3 to = victim.transform.position - anchor;
                to.y = 0f;
                if (to.sqrMagnitude > 0.04f) want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }
            if (float.IsNaN(faceYaw)) faceYaw = want;
            faceYaw = Mathf.MoveTowardsAngle(faceYaw, want, Time.deltaTime * 270f);
            model.Place(anchor, faceYaw);
        }

        // The crawl: straight along the ceiling from where it was to where it is going, turning to face the new way.
        private void CrawlTo(float t)
        {
            // it speeds up and slows down over half a second, and faces where it is going until the last moment
            float at = Mathf.Clamp(t, 0f, roamDur), r = Mathf.Min(0.5f, roamDur / 2f);
            float gone;
            if (at < r) gone = at * at / (2f * r);
            else if (at > roamDur - r) gone = (roamDur - r) - (roamDur - at) * (roamDur - at) / (2f * r);
            else gone = at - r / 2f;
            Vector3 p = Vector3.Lerp(roamFrom, roamTo, gone / (roamDur - r));
            Vector3 way = roamTo - roamFrom; way.y = 0f;
            float dirYaw = way.magnitude < 0.1f ? roamYawTo : Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(Mathf.LerpAngle(roamYawFrom, dirYaw, t / 0.4f), roamYawTo, (t - (roamDur - 0.4f)) / 0.4f);
            transform.position = p; transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            serverPosition = p;
            faceYaw = yaw;
            if (model != null) model.Place(p, yaw);
        }

        // ---------------------------------------------------------------- the other games

        private void Send()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(96, Unity.Collections.Allocator.Temp))
                {
                    WriteState(w);
                    nm.CustomMessagingManager.SendNamedMessageToAll(StateName, w);
                }
            }
            catch (System.Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // Message layout (read back in OnState): object id, state, seq, victim id, then where it is (anchor), where it is going (dest, yaw, to nest?),
        // and where its nest is.
        private void WriteState(Unity.Netcode.FastBufferWriter w)
        {
            w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe((byte)state); w.WriteValueSafe(seq); w.WriteValueSafe(victimId);
            w.WriteValueSafe(anchor); w.WriteValueSafe(roamTo); w.WriteValueSafe(roamYawTo); w.WriteValueSafe(roamToNest);
            w.WriteValueSafe(nestPos); w.WriteValueSafe(nestYaw);
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte st, sq; int vic; Vector3 at, dest, nest; float destYaw, nestY; bool toNest;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out st); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out vic);
                reader.ReadValueSafe(out at); reader.ReadValueSafe(out dest); reader.ReadValueSafe(out destYaw); reader.ReadValueSafe(out toNest);
                reader.ReadValueSafe(out nest); reader.ReadValueSafe(out nestY);
                OgreSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner || a.seq == sq) return;
                OgreState next = (OgreState)st;
                a.SyncPlace(at, nest, nestY, next);
                if (next == OgreState.Tell) a.spoiled = false;
                a.seq = sq; a.state = next; a.stateAt = Time.time; a.dropFrom = a.drop; a.victimId = vic;
                if (a.state == OgreState.Roam)
                {
                    a.roamFrom = at; a.roamTo = dest; a.roamYawFrom = a.transform.eulerAngles.y; a.roamYawTo = destYaw; a.roamToNest = toNest;
                    a.roamDur = Mathf.Max(1f, Vector3.Distance(at, dest) / RoamSpeed); a.roaming = true;
                }

                a.victim = vic >= 0 && vic < StartOfRound.Instance.allPlayerScripts.Length ? StartOfRound.Instance.allPlayerScripts[vic] : null;
                if (a.state == OgreState.Lunge) a.SetDropLen();
                Log("(not the owner) it is now " + a.state + ".");
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("OgreSpiderAI state message failed: " + e.Message); }
        }

        // A game that is told the spider's whereabouts: finish any crawl it still shows, take the nest over, then stand it at that spot.
        private void SyncPlace(Vector3 at, Vector3 nest, float nestY, OgreState next)
        {
            FinishRoam();

            nestPos = nest;
            nestYaw = nestY;
            if (next != OgreState.Roam && (at - anchor).sqrMagnitude > 0.01f)
            {
                anchor = at; atNest = (at - nestPos).sqrMagnitude < 0.25f;
                transform.position = at; serverPosition = at;
                if (model != null) model.Place(at, atNest ? nestYaw : transform.eulerAngles.y);
                Measure(); lenNow = restLen;
            }
        }

        // A player who joins mid-round learns where every spider is in its cycle.
        internal static void SendAllTo(ulong client)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                foreach (OgreSpiderAI a in All.Values)
                {
                    if (a == null) continue;
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(96, Unity.Collections.Allocator.Temp))
                    {
                        a.WriteState(w);
                        nm.CustomMessagingManager.SendNamedMessage(StateName, client, w);
                    }
                }
            }
            catch (System.Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // ---------------------------------------------------------------- hits and death

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            flinchAt = Time.time;   // every game shows the recoil
            if (Attacking || state == OgreState.FallBack) spoiled = true;   // (climbing back, the net is still low enough to take someone)
            enemyHP -= force;
            if (!IsOwner) return;
            if (enemyHP <= 0) { KillEnemyOnOwnerClient(); return; }
            // a blow in the tell or the lunge makes it fall back without netting anyone; hurt, it moves on to the other end of its range
            OgreHeat.Spooked(anchor);
            if (Attacking) { Log("hit in the " + state + ": it falls back, no net."); flee = true; Go(OgreState.FallBack); }
            else if (state == OgreState.Hang) { Log("hurt: it moves on."); StartRoam(); }
            else flee = true;
        }

        public override void KillEnemy(bool destroy = false)
        {
            base.KillEnemy(destroy);
            roaming = false;   // it dies where it is
            state = OgreState.Dead;
            Log("died.");
            FreeMine();   // a dead spider lets go
        }
    }
}
