// The orb weaver (Matthew, 15 Dec 2026: "an orb weaver that likes to spin its web in high ceiling rooms and waits to snatch up anyone
// not paying attention"). An enemy class of its own (no bunker spider underneath), modelled on TrapdoorSpiderAI: LethalLib prefab with
// rarity 0 (the host places one at the hub of every web, OrbWebs.PlaceAll -> OrbWeaverEntity.SpawnAll), its own state sync by named message.
//
// What it does (my picks, NOTES.md "orbweaver-plan-v3" and "orbweaver-spider"):
//  - it hangs head-down at the hub of its web and waits (Hub)
//  - SNATCH RULE (owner game): a player under the sheet (or a metre past its edge) with nothing solid in between,
//    or anyone who touches the web, sets it off, watching or not
//  - it runs down the web to its lower rim and drops on a silk line onto the prey (Drop), grabs, and the usual tug of war starts (Hold)
//  - lost tug: it wraps the prey and hoists them up to hang on a silk line, at most HangHip above the floor they stood on (Hoist, OrbCatch)
//  - a blow or a stun makes it let go and fall to the floor (Flee), curl up and hide (Hide), then climb back (Back, Return)
//  - the radar shows it only while it is away from the hub
// The model is a placeholder built from primitives (the "Model the orb weaver" work delivers the real one).
// Log tags: [ORBSPIDER], [ORBCATCH], [ORBSLOW].
using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class OrbWeaverEntity
    {
        internal const string PrefabName = "HungToDryOrbWeaver";
        internal const string DisplayName = "Orb Weaver";
        private static EnemyType type;
        internal static EnemyType Type { get { return type; } }
        internal static bool Enabled { get { return type != null && type.enemyPrefab != null && OrbWebs.Enabled; } }

        // Only called when LethalLib is loaded (its types are only touched from here).
        internal static void Register()
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);

            type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = PrefabName;
            type.enemyName = DisplayName;
            type.enemyPrefab = prefab;
            type.isOutsideEnemy = false;
            type.isDaytimeEnemy = false;
            type.PowerLevel = 2f;
            type.DiversityPowerLevel = 1;
            type.MaxCount = 6;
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
            agent.radius = 0.6f; agent.height = 1f; agent.speed = 0f; agent.angularSpeed = 0f; agent.acceleration = 1f; agent.stoppingDistance = 0f;

            OrbWeaverAI ai = prefab.AddComponent<OrbWeaverAI>();
            ai.enemyType = type;
            ai.agent = agent;
            ai.enemyBehaviourStates = new EnemyBehaviourState[0];
            ai.AIIntervalTime = 0.25f;
            ai.enemyHP = OrbWeaverAI.FullHP;

            ai.creatureSFX = Sound(prefab.transform, "SFX");
            ai.creatureVoice = Sound(prefab.transform, "Voice");
            ai.eye = Child(prefab.transform, "Eye", new Vector3(0f, 0.3f, 0.5f), -1);

            // what players hit and scan: both follow the body (OrbWeaverAI.Visuals)
            Transform body = Child(prefab.transform, "Collision", new Vector3(0f, 0.4f, 0f), LayerMask.NameToLayer("Enemies"));
            body.gameObject.tag = "Enemy";
            BoxCollider box = body.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.4f, 2.4f, 2.4f);
            Rigidbody rb = body.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            body.gameObject.AddComponent<EnemyAICollisionDetect>().mainScript = ai;

            Transform scan = Child(prefab.transform, "ScanNode", new Vector3(0f, 0.4f, 0f), LayerMask.NameToLayer("ScanNode"));
            BoxCollider sc = scan.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one;
            ScanNodeProperties node = scan.gameObject.AddComponent<ScanNodeProperties>();
            node.headerText = DisplayName; node.subText = ""; node.nodeType = 1; node.maxRange = 30; node.minRange = 1; node.requiresLineOfSight = true;

            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.creatureName = DisplayName;
            info.displayText = DisplayName + "\n\nIt hangs head-down at the middle of a web as wide as the room. Walk under it without looking up and it drops on a line of silk, wraps you and hoists you up. Hit it and it lets go.\n\n";
            info.clearPreviousText = true; info.maxCharactersToType = 35;

            LethalLib.Modules.Enemies.RegisterEnemy(type, 0, LethalLib.Modules.Levels.LevelTypes.None, LethalLib.Modules.Enemies.SpawnType.Default, info);
            Plugin.Log.LogInfo("OrbWeaverAI: registered with LethalLib.");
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
            a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 2f; a.maxDistance = 30f;
            return a;
        }

        // The spot the spider's body stands on: the navmesh under the floor point, or (the floor ray ended over a pit, 18 Dec 2026) the nearest walkable spot beside the hub.
        internal static Vector3 StandingPoint(OrbWeb w, Vector3 floor)
        {
            NavMeshHit nh;
            if (NavMesh.SamplePosition(floor, out nh, 3f, NavMesh.AllAreas)) return nh.position;
            if (NavMesh.SamplePosition(w.Hub, out nh, 40f, NavMesh.AllAreas) && OrbWeaverAI.HorizontalAway(nh.position, w.Hub) <= OrbWeaverAI.StandReach)
            {
                Plugin.Log.LogInfo("[ORBSPIDER] web " + w.Id + ": floor point " + floor.ToString("F1") + " is off the navmesh; standing on " + nh.position.ToString("F1") + " instead.");
                return nh.position;
            }
            return floor;
        }

        // Host: one spider at the hub of each web, standing (as far as the game is concerned) on the floor under it.
        internal static void SpawnAll(IEnumerable<OrbWeb> webs)
        {
            if (!Enabled || !Net.IsHost) return;
            foreach (OrbWeb w in webs)
            {
                try
                {
                    Vector3 floor = new Vector3(w.Hub.x, OrbWeaverAI.FloorY(w), w.Hub.z);
                    RaycastHit hit;
                    if (Physics.Raycast(new Vector3(w.Hub.x, w.Hub.y - 0.5f, w.Hub.z), Vector3.down, out hit, 40f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) floor = hit.point;
                    floor = StandingPoint(w, floor);
                    GameObject go = UnityEngine.Object.Instantiate(type.enemyPrefab, floor, Quaternion.identity);
                    go.GetComponent<Unity.Netcode.NetworkObject>().Spawn(true);
                    OrbWeaverAI ai = go.GetComponent<OrbWeaverAI>();
                    ai.removedPowerLevel = true;   // never counted in the moon's enemy power, so its death must not take any off
                    if (RoundManager.Instance != null && RoundManager.Instance.SpawnedEnemies != null) RoundManager.Instance.SpawnedEnemies.Add(ai);
                    Plugin.Log.LogInfo("[ORBSPIDER] spider placed at the hub of web " + w.Id + " (" + w.Hub.ToString("F1") + "), standing point " + floor.ToString("F1") + ".");
                }
                catch (Exception e) { Plugin.Log.LogError("[ORBSPIDER] could not place the spider of web " + w.Id + ": " + e); }
            }
        }
    }

    // Other spiders' nests that a web must keep clear of (the funnel web's wall nests register their spots here when that work is merged:
    // OrbFunnelClearance.Add(position) for each nest, BEFORE OrbWebs.PlaceAll runs). A web is skipped when a nest is within 4 m of it.
    internal static class OrbFunnelClearance
    {
        internal const float Meters = 4f;
        private static readonly List<Vector3> spots = new List<Vector3>();
        internal static void Add(Vector3 p) { spots.Add(p); }
        internal static void Clear() { spots.Clear(); }
        internal static int Count { get { return spots.Count; } }

        internal static bool Near(OrbWeb w)
        {
            foreach (Vector3 p in spots)
            {
                Vector3 d = p - w.Hub;
                float across = Vector3.Dot(d, w.Right), along = Vector3.Dot(d, w.Fwd);
                if (across >= -w.HalfL - Meters && across <= w.HalfR + Meters && along >= -w.HalfB - Meters && along <= w.HalfF + Meters && p.y <= w.Hub.y + Meters && p.y >= w.Floor - 2f) return true;   // a nest under or beside the sheet
            }
            return false;
        }
    }

    // Is someone in the web, and the 30% slow for 2 s on the touching player's own game.
    internal static class OrbWebTouch
    {
        // Inside the web's outline (the same superellipse OrbWeb.Outline draws), flat across it.
        internal static bool Inside(OrbWeb w, Vector3 p)
        {
            return w.Reach(p) <= 1f;   // (the point's height is not looked at: Touching checks it)
        }

        // A player's feet, chest or head within 0.45 m of the web's plane and inside its outline. (Walking under the 2.4 m rim touches nothing;
        // a jump, a stair, a ledge or a jetpack does.)
        internal static bool Touching(OrbWeb w, PlayerControllerB p)
        {
            if (w.Rebuilding) return false;   // being rebuilt in the evening (OrbEvening)
            Vector3 feet = p.transform.position;
            float eyeY = p.gameplayCamera != null ? p.gameplayCamera.transform.position.y : feet.y + 1.6f;
            float[] ys = { feet.y + 0.3f, feet.y + 1.0f, eyeY };   // (no margin over the eye: a standing player's head is about 2 m up, the rim 2.4 m)
            foreach (float y in ys)
            {
                Vector3 q = new Vector3(feet.x, y, feet.z);
                if (Mathf.Abs(Vector3.Dot(q - w.Hub, w.Normal)) <= 0.45f && Inside(w, q)) return true;
            }
            return false;
        }
    }

    internal static class OrbSlow
    {
        // The game walks at 1 / (2 x hinderedMultiplier) of normal speed while isMovementHindered is on (PlayerControllerB.Update): 0.7143 gives 70%.
        internal const float Factor = 0.7143f;
        private static bool on;
        private static float until, lastTick;
        internal static bool Holding { get { return on; } }

        // Local player only, from every web's view component (guarded to run about 10 times a second in all).
        internal static void Tick()
        {
            if (Time.time - lastTick < 0.09f) return;
            lastTick = Time.time;
            PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null;
            if (me == null) return;
            if (on && (Time.time >= until || me.isPlayerDead || !me.isPlayerControlled)) Release(me, "ran out");
            if (OrbWeaverSettings.Slow == null || !OrbWeaverSettings.Slow.Value || !me.isPlayerControlled || me.isPlayerDead || Cocoon.IsCocooned(me)) return;
            foreach (OrbWeb w in OrbWebs.All.Values)
            {
                if (!OrbWebTouch.Touching(w, me)) continue;
                if (!on)
                {
                    on = true;
                    me.isMovementHindered++; me.hinderedMultiplier *= Factor;
                    Plugin.Log.LogInfo("[ORBSLOW] you touched web " + w.Id + ": 30% slower for 2 s.");
                }
                until = Time.time + 2f;
                return;
            }
        }

        internal static void Release(PlayerControllerB me, string why)
        {
            if (!on) return;
            on = false;
            if (me != null) { me.isMovementHindered = Mathf.Clamp(me.isMovementHindered - 1, 0, 1000); me.hinderedMultiplier /= Factor; }
            Plugin.Log.LogInfo("[ORBSLOW] slow over (" + why + ").");
        }

        internal static void Reset() { PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null; Release(me, "the webs went"); }
    }

    public class OrbWeaverAI : EnemyAI
    {
        // ---- tunables (metres, seconds) ----
        internal const int FullHP = 4;
        internal const float FootSpan = 3f;          // Matthew's brief: about 3 m span
        internal const float HangHip = 2.0f;         // the cocoon's hip hangs this high over the floor the victim stood on (head and feet fold round it: top about 2.5 m)
        internal const float TipUp = 1.3f;           // where the dropping spider's body meets the prey (chest height)
        internal const float RunSpeed = 5f, SpinSecs = 0.8f, DescendSpeed = 3f, LungeSecs = 0.4f, LungeRange = 3f, HoistSecs = 5.0f, RetractSecs = 2.2f, ReturnSecs = 1.4f, FleeSecs = 0.5f, BackSecs = 3.0f;
        internal const float WrapSecs = 4.05f;       // the vanilla bunker spider's wrap: 4.05 s with the body held at the mouth (cocoon at 0.9 s)
        internal const float HoldMax = 25f;          // only stops a grip nobody answers (the tug of war decides how long a hit holds)
        internal const float ReachToGrab = 2.4f;     // prey this close to the tip when the drop lands is caught
        internal static bool LogEvents = true;

        internal enum Phase : byte { Hub, Drop, Hold, Hoist, Retract, Return, Flee, Hide, Back, Lunge, Wrap }

        internal static readonly Dictionary<ulong, OrbWeaverAI> All = new Dictionary<ulong, OrbWeaverAI>();

        private Phase phase = Phase.Hub;
        private byte seq;
        private float phaseAt, restUntil, nextLook, nextSend;
        private Vector3 aim;          // the prey's feet at the strike; or, after a hit, the floor point the spider fell to
        private Vector3 from;         // where the spider was when it fled
        private PlayerControllerB prey;
        private int webId = -1;
        private bool built;
        private Vector3 lastPos; private OrbDeath dying;

        private Transform root, body, dotHolder, collisionObj, scanObj, chelL, chelR, abdomen;
        private LineRenderer line;
        private OrbLegs legs;                // feet on the web strands (null with the placeholder body)
        private Renderer mapDot;
        private byte fxSeq = 255;
        private static AudioClip dropClip, hoistClip, spoolClip; private static bool clipsLooked;
        private static Material bodyMat, legMat, bellyMat;

        internal Phase Now { get { return phase; } }
        private bool Fleeing { get { return phase == Phase.Flee || phase == Phase.Hide || phase == Phase.Back; } }   // knocked off the web, not yet back
        internal bool LostGrip { get { return isEnemyDead || Fleeing; } }                                  // dead, hit or stunned: it has let go of whoever it was taking up
        internal Vector3 Aim { get { return aim; } }

        // The wrap (Phase.Wrap): the prey is held at the fangs, turned round its length across the spider, and a strand runs from the spinnerets.
        internal Vector3 FangPoint()
        {
            Vector3 f = chelL != null && chelR != null ? (chelL.position + chelR.position) * 0.5f : body.position + body.forward * 0.6f * body.localScale.x;
            return f + body.forward * 0.15f * body.localScale.x;
        }
        // Where the silk leaves the spider: the rear tip of the abdomen (its spinnerets), found from the abdomen mesh.
        internal Vector3 SpinnerPoint()
        {
            if (abdomen == null) return body.position - body.forward * body.localScale.x;
            if (!spinnerLocalSet)
            {
                spinnerLocalSet = true;
                MeshFilter mf = abdomen.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    // The tip, not the box or an average: the single rearmost vertex is the pointed end of the abdomen where the silk really leaves (Matthew 16 Dec: the average sat too low and to the right).
                    Mesh m = mf.sharedMesh; Bounds b = m.bounds; Vector3 tip = new Vector3(b.center.x, b.center.y, b.min.z);
                    float zMin = float.MaxValue; foreach (Vector3 v in m.vertices) if (v.z < zMin) { zMin = v.z; tip = v; }
                    spinnerLocal = tip;
                    Plugin.Log.LogInfo("[ORBSPIN] spinneret anchor local " + tip.ToString("F3") + " (box point " + new Vector3(b.center.x, b.center.y, b.min.z).ToString("F3") + ", bounds centre " + b.center.ToString("F3") + " size " + b.size.ToString("F3") + ").");
                }
                else spinnerLocal = new Vector3(0f, 0f, -0.5f);
            }
            return abdomen.TransformPoint(spinnerLocal);
        }
        private Vector3 spinnerLocal; private bool spinnerLocalSet;
        // Where the cocoon is clasped while the spider climbs with it: against its belly (the back faces the way it came), a little low.
        internal Vector3 CarryPoint() { return body.position - body.up * 0.6f * body.localScale.x + Vector3.down * 0.4f * body.localScale.x; }
        internal Vector3 CrossWay { get { Vector3 r = body != null ? body.right : Vector3.right; r.y = 0f; return r.sqrMagnitude > 0.01f ? r.normalized : Vector3.right; } }
        internal bool DotOn { get { return mapDot != null && mapDot.enabled; } }
        internal bool IdleAtHub { get { return phase == Phase.Hub && !isEnemyDead && stunNormalizedTimer <= 0f; } }
        internal OrbWeb Web
        {
            get
            {
                OrbWeb w;
                if (webId >= 0 && OrbWebs.All.TryGetValue(webId, out w)) return w;
                foreach (OrbWeb c in OrbWebs.All.Values)
                {
                    Vector3 d = c.Hub - transform.position; d.y = 0f;
                    if (d.sqrMagnitude < StandReach * StandReach) { webId = c.Id; return c; }   // 2 m before the 18 Dec fix; wider so a body standing on the nearest walkable spot beside the hub still finds its web
                }
                return null;
            }
        }
        // The point on the web's lower rim above a spot: where the spider drops from and climbs back to.
        internal static Vector3 RimAbove(OrbWeb w, Vector3 spot)
        {
            Vector3 at = new Vector3(spot.x, w.Hub.y, spot.z);   // straight above the spot, on the sheet
            float reach = w.Reach(at);
            if (reach > 0.85f) at = w.Hub + (at - w.Hub) * (0.85f / reach);   // never past the edge of the sheet
            return at;
        }

        private static void Log(string s) { if (LogEvents) Plugin.Log.LogInfo("[ORBSPIDER] " + s); }

        public override void Start()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
            base.Start();
            if (NetworkObject != null) { Prune(); All[NetworkObjectId] = this; }
            Plugin.Log.LogInfo("OrbWeaverAI: appeared at " + transform.position.ToString("F1") + " (owner=" + IsOwner + ").");
        }

        private static readonly List<ulong> dropIds = new List<ulong>();
        private static void Prune()
        {
            dropIds.Clear();
            foreach (KeyValuePair<ulong, OrbWeaverAI> e in All) if (e.Value == null) dropIds.Add(e.Key);
            foreach (ulong k in dropIds) All.Remove(k);
        }

        public override void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (NetworkObject != null) All.Remove(NetworkObjectId);
            base.OnDestroy();
        }

        // ---------------------------------------------------------------- the placeholder body (faces +z, dorsal side +y, legs spread in x-z)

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

        private static void Limb(Transform parent, Vector3 a, Vector3 b, float radius, Material m)
        {
            Vector3 d = b - a;
            Transform t = Piece(parent, PrimitiveType.Cylinder, (a + b) * 0.5f, new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), m);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        // A two-point world-space silk line: the drop line, and the line a hoisted cocoon hangs on.
        internal static LineRenderer SilkLine(GameObject g)
        {
            LineRenderer l = g.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.positionCount = 2; l.textureMode = LineTextureMode.Tile;
            l.startWidth = 0.05f; l.endWidth = 0.05f; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.sharedMaterial = OrbWebs.Silk();
            return l;
        }

        private void Build()
        {
            if (bodyMat == null) bodyMat = Mat(new Color(0.22f, 0.14f, 0.07f), 0.3f);
            if (bellyMat == null) bellyMat = Mat(new Color(0.55f, 0.38f, 0.16f), 0.25f);
            if (legMat == null) legMat = Mat(new Color(0.30f, 0.20f, 0.09f), 0.2f);
            root = new GameObject("HungToDry_OrbWeaver").transform;
            body = new GameObject("Body").transform; body.SetParent(root, false);
            body.localScale = Vector3.one * (FootSpan / 3f);   // modelled 3 units across the feet
            if (OrbWeaverModel.Ready) legs = new OrbLegs(OrbWeaverModel.Build(body, 3f / OrbWeaverModel.FeetAcross));   // the real model; the primitives below are the fallback
            else
            {
                Piece(body, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.38f), new Vector3(0.62f, 0.5f, 0.7f), bodyMat);      // head section
                Piece(body, PrimitiveType.Sphere, new Vector3(0f, 0.06f, -0.55f), new Vector3(1.05f, 0.95f, 1.35f), bellyMat); // the big round abdomen
                Piece(body, PrimitiveType.Sphere, new Vector3(0.1f, -0.05f, 0.78f), new Vector3(0.1f, 0.12f, 0.3f), bodyMat);   // fangs
                Piece(body, PrimitiveType.Sphere, new Vector3(-0.1f, -0.05f, 0.78f), new Vector3(0.1f, 0.12f, 0.3f), bodyMat);
                float[] zs = { 0.55f, 0.25f, -0.05f, -0.35f };   // where the four leg pairs leave the body
                float[] fan = { 55f, 22f, -20f, -52f };          // each pair's angle from straight out sideways (+ = forwards)
                for (int i = 0; i < 4; i++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float a = fan[i] * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(side * Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 root0 = new Vector3(side * 0.2f, 0f, zs[i] * 0.8f + 0.1f);
                        Vector3 knee = root0 + dir * 0.85f + Vector3.up * 0.4f;
                        Vector3 foot = root0 + dir * 1.45f;
                        Limb(body, root0, knee, 0.045f, legMat);
                        Limb(body, knee, foot, 0.035f, bodyMat);
                    }
            }
            foreach (Transform tr in body.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "chelicera_L") chelL = tr; else if (tr.name == "chelicera_R") chelR = tr; else if (tr.name == "abdomen") abdomen = tr;
            }
            dotHolder = new GameObject("DotHolder").transform; dotHolder.SetParent(root, false);
            try { mapDot = EnemyDots.Attach(dotHolder); }
            catch (Exception e) { mapDot = null; Plugin.Log.LogWarning("OrbWeaverAI: no radar dot (" + e.Message + ")"); }
            GameObject lg = new GameObject("DragLine"); lg.transform.SetParent(root, false);
            line = SilkLine(lg);
            line.enabled = false;
            collisionObj = transform.Find("Collision"); scanObj = transform.Find("ScanNode");
            built = true;
        }

        // ---------------------------------------------------------------- every game: where the body is and how it looks

        internal static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t; }

        private Vector3 TipPos() { return aim + Vector3.up * TipUp; }
        private Vector3 Landing() { return aim + Vector3.up * 0.8f; }

        // The drop in three parts: run over the sheet to above the prey, spin a line from the spinnerets, climb down it to the floor.
        private void DropTimes(OrbWeb w, out float run, out float desc)
        {
            Vector3 rim = RimAbove(w, aim);
            run = Mathf.Clamp(Vector3.Distance(w.Hub, rim) / RunSpeed, 0.4f, 3f);
            desc = Mathf.Clamp((rim.y - Landing().y) / DescendSpeed, 1f, 3f) / OrbWeaverSettings.DescentSpeed.Value;   // (after the clamp, so the setting always counts)
        }

        private Vector3 BodyPos(OrbWeb w, float t)
        {
            Vector3 rim = RimAbove(w, aim), lying = aim + Vector3.up * 0.4f;
            switch (phase)
            {
                case Phase.Drop:
                    float run, desc; DropTimes(w, out run, out desc);
                    if (t < run) return Vector3.Lerp(w.Hub, rim, Ease(t / run));
                    if (t < run + SpinSecs) return rim + new Vector3(Mathf.Sin(Time.time * 40f), 0f, Mathf.Cos(Time.time * 37f)) * 0.02f;
                    return Vector3.Lerp(rim, Landing(), Ease((t - run - SpinSecs) / desc));
                case Phase.Lunge: return Vector3.Lerp(from, TipPos(), Ease(t / LungeSecs));
                case Phase.Hold: case Phase.Wrap: return TipPos();
                case Phase.Hoist: return Vector3.Lerp(TipPos(), rim, Ease(t / HoistSecs));
                case Phase.Retract: return Vector3.Lerp(TipPos(), rim, Ease(t / RetractSecs));
                case Phase.Return: return Vector3.Lerp(rim, w.Hub, Ease(t / ReturnSecs));
                case Phase.Flee: return Vector3.Lerp(from, lying, EaseIn(t / FleeSecs));
                case Phase.Hide: return lying;
                case Phase.Back: return Vector3.Lerp(lying, rim, Ease(t / BackSecs));
                default: return w.Hub + new Vector3(Mathf.Sin(Time.time * 7f) * 0.02f, Mathf.Sin(Time.time * 5.3f) * 0.02f, 0f);
            }
        }

        // How the spider is turned. It clings to the UNDERSIDE of the sheet (Matthew, 15 Dec): upside down, back to the floor, legs up on the
        // silk, walking along the sheet with its head the way it goes. On the silk line it hangs head down (dropping) or head up (climbing back).
        private Quaternion WebPose(OrbWeb w, float t)
        {
            Vector3 rim = RimAbove(w, aim);
            Vector3 across = rim - w.Hub; across.y = 0f;
            Vector3 way = across.sqrMagnitude > 0.04f ? across.normalized : w.Fwd;   // (the horizontal way to the victim)
            switch (phase)
            {
                case Phase.Drop:
                    float run, desc; DropTimes(w, out run, out desc);
                    if (t < run + SpinSecs) return Quaternion.LookRotation(way, Vector3.down);
                    return Quaternion.LookRotation(Vector3.down, way);
                case Phase.Lunge:
                    Vector3 dir = TipPos() - from; dir.y = 0f;
                    return Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : way, Vector3.up);
                case Phase.Hold: case Phase.Wrap: return Quaternion.LookRotation(Vector3.down, way);
                case Phase.Hoist: case Phase.Retract: case Phase.Back:
                    // Back up the line it keeps the pose it came down in (head down, rear first, facing the floor): no flip to face the ceiling (Matthew, 19 Dec).
                    // Only for the last half second it eases round to the underside-of-the-sheet pose it walks off in (Return).
                    float climbSecs = BackSecs;
                    if (phase == Phase.Hoist) climbSecs = HoistSecs;
                    else if (phase == Phase.Retract) climbSecs = RetractSecs;
                    Quaternion onLine = Quaternion.LookRotation(Vector3.down, way), onSheet = Quaternion.LookRotation(-way, Vector3.down);
                    return Quaternion.Slerp(onLine, onSheet, Ease((t - (climbSecs - 0.5f)) / 0.5f));
                case Phase.Return: return Quaternion.LookRotation(-way, Vector3.down);
                default: return Quaternion.LookRotation(w.Fwd, Vector3.down);
            }
        }

        private void Visuals()
        {
            if (!built || root == null) return;
            OrbWeb w = Web;
            if (w == null) { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float t = Time.time - phaseAt;
            Vector3 pos;
            Quaternion rot;
            if (isEnemyDead)
            {
                if (dying == null)   // falls, tumbles onto its back, legs curl
                {
                    Vector3 start = lastPos == Vector3.zero ? FloorUnder(w, w.Hub) + Vector3.up * 0.3f : lastPos;
                    Quaternion onBack = Quaternion.LookRotation(w.Right, Vector3.up) * Quaternion.Euler(0f, 0f, 180f);
                    dying = new OrbDeath(body, start, body.rotation, onBack, FloorUnder(w, lastPos).y, 0.3f);
                }
                dying.Pose(out pos, out rot);
            }
            else
            {
                pos = BodyPos(w, t);
                bool curled = phase == Phase.Hide || phase == Phase.Flee;
                rot = curled ? Quaternion.LookRotation(w.Right, Vector3.up) : WebPose(w, t);
                if (phase == Phase.Hide) pos += Vector3.up * (0.1f + Mathf.Sin(Time.time * 9f) * 0.01f);
            }
            lastPos = pos;
            body.position = pos; body.rotation = rot;
            body.localScale = Vector3.one * (FootSpan / 3f) * (phase == Phase.Hide && !isEnemyDead ? 0.7f : 1f);
            if (legs != null && legs.Any)
            {
                // clinging under the sheet (resting at the hub, running across it, coming back): the feet take the nearest strands
                float srun, sdesc; DropTimes(w, out srun, out sdesc);
                bool onSheet = !isEnemyDead && (phase == Phase.Hub || phase == Phase.Return || (phase == Phase.Drop && t < srun + SpinSecs));
                legs.Solve(onSheet, Time.deltaTime, w.NearestStrand);
                if (phase == Phase.Drop && !isEnemyDead && t >= srun + SpinSecs) legs.Descend(Time.time * OrbWeaverSettings.DescentSpeed.Value, Mathf.Clamp01((t - srun - SpinSecs) / Mathf.Min(0.4f, sdesc)), RimAbove(w, aim), CrossWay);   // hand over hand down its own line
                if (phase == Phase.Hoist && !isEnemyDead) legs.Climb(Time.time, Mathf.Clamp01(t / 0.4f), CarryPoint(), RimAbove(w, aim), CrossWay);   // hand over hand up the line, the rest clasp the cocoon
                if ((phase == Phase.Retract || phase == Phase.Back) && !isEnemyDead)   // climbing back with nothing: the same climb, easing off as it turns onto the sheet
                    legs.Climb(Time.time, Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01(((phase == Phase.Back ? BackSecs : RetractSecs) - t) / 0.5f), null, RimAbove(w, aim), CrossWay);
                if (phase == Phase.Wrap && !isEnemyDead) legs.Work(Time.time, Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((WrapSecs - t) / 0.4f));   // the front legs work the roll
                if (isEnemyDead && dying != null) legs.Curl(dying.Curl01, body.position, -body.up, body.forward);   // the legs fold in over the belly
            }
            if (isEnemyDead && dying != null)
            {
                // the model's origin is mid-body, so the floor check works on the lowest vertex of the whole model (legs and hair included), every frame
                Vector3 d = dying.Settle(body);
                if (d != Vector3.zero) { pos += d; body.position = pos; }
            }

            if (line != null)
            {
                float lrun, ldesc; DropTimes(w, out lrun, out ldesc);
                bool show = !isEnemyDead && phase != Phase.Hub && phase != Phase.Return && !(phase == Phase.Drop && t < lrun);
                if (line.enabled != show) line.enabled = show;
                if (show)
                {
                    Vector3 top = RimAbove(w, aim);
                    line.SetPosition(0, top);
                    line.SetPosition(1, phase == Phase.Drop && t < lrun + SpinSecs ? top + Vector3.down * Mathf.Lerp(0.05f, 0.9f, (t - lrun) / SpinSecs) : SpinnerPoint());   // the line is anchored at the spinnerets
                }
            }
            PlayEffects();
            if (mapDot != null) mapDot.enabled = !isEnemyDead && phase != Phase.Hub;   // on the radar only while away from the hub
            if (dotHolder != null) dotHolder.position = pos;

            if (collisionObj != null)
            {
                bool hit = !isEnemyDead;
                if (collisionObj.gameObject.activeSelf != hit) collisionObj.gameObject.SetActive(hit);
                collisionObj.position = pos;
            }
            if (scanObj != null) scanObj.position = pos;
            if (eye != null) eye.position = pos;
        }

        internal static float FloorY(OrbWeb w) { return w.Floor; }

        // How far (flat) from the hub the spider's body may stand when the floor under the web is off the navmesh; the web is then found by this reach (Web).
        internal const float StandReach = 5f;
        internal static float HorizontalAway(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }

        private static Vector3 FloorUnder(OrbWeb w, Vector3 p)
        {
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out hit, 30f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) return hit.point;
            return new Vector3(p.x, FloorY(w), p.z);
        }

        private void PlayEffects()
        {
            if (seq == fxSeq) return;
            fxSeq = seq;
            if (phase != Phase.Lunge && phase != Phase.Hoist && phase != Phase.Wrap) return;   // the bite is heard at the lunge, not when it sets off down the line (Matthew, 19 Dec)
            try
            {
                if (!clipsLooked)
                {
                    clipsLooked = true;
                    EnemyType bt = BunkerSpiderType.Get();
                    SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
                    if (sp != null) { dropClip = sp.attackSFX; hoistClip = sp.hangPlayerSFX; spoolClip = sp.spoolPlayerSFX; }
                    Log("sounds " + (dropClip != null && hoistClip != null ? "found" : "NOT found (silent)") + ".");
                }
                AudioClip c;
                switch (phase)
                {
                    case Phase.Lunge: c = dropClip; break;
                    case Phase.Wrap: c = spoolClip; break;
                    default: c = hoistClip; break;
                }
                if (c != null && creatureSFX != null) { creatureSFX.transform.position = lastPos; creatureSFX.PlayOneShot(c); Log("sound at phase " + phase + "."); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("OrbWeaverAI: effects failed (" + e.Message + ")"); }
        }

        // ---------------------------------------------------------------- owner: the snatch rule

        public override void Update()
        {
            base.Update();
            if (!built)
            {
                if (Web == null) return;
                try { Build(); }
                catch (Exception e) { Plugin.Log.LogWarning("OrbWeaverAI: no body (" + e + ")"); enabled = false; return; }
            }
            if (IsOwner && !isEnemyDead && StartOfRound.Instance != null && Web != null) Think();
            Visuals();
            if (IsOwner && Time.time >= nextSend) { nextSend = Time.time + 1f; Send(); }
        }

        private static bool Eligible(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory && !p.isInHangarShipRoom
                && !Cocoon.IsCocooned(p) && !Cocoon.IsDormant(p) && !Cocoon.IsVenomed(p) && !Cocoon.IsImmune(p);
        }

        // Can the spider get down to this player? A linecast from the sheet straight above them (just under it) to their head must not hit the building:
        // a catwalk, balcony or ceiling piece in between means they are not reachable from here (Matthew, 18 Dec).
        private static bool Reachable(OrbWeb w, PlayerControllerB p)
        {
            Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
            Vector3 top = RimAbove(w, p.transform.position) + Vector3.down * 0.4f;
            return !Physics.Linecast(top, head, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore);
        }

        // Under the sheet (or a metre past its edge), and nothing solid between the sheet and them.
        private static bool UnderSheet(OrbWeb w, PlayerControllerB p)
        {
            Vector3 feet = p.transform.position, d = feet - w.Hub;
            float across = Vector3.Dot(d, w.Right), along = Vector3.Dot(d, w.Fwd);
            bool inZone = across >= -w.HalfL - 1f && across <= w.HalfR + 1f && along >= -w.HalfB - 1f && along <= w.HalfF + 1f && feet.y <= w.Hub.y && feet.y >= FloorY(w) - 2.5f;
            return inZone && Reachable(w, p);
        }

        // Is that player where this spider's Look would pick them, whatever it is doing right now? (Bob asks before he leaves his rider: JumpingSpiderWard.cs)
        internal bool Threatens(PlayerControllerB p)
        {
            OrbWeb w = Web;
            return !isEnemyDead && w != null && !w.Rebuilding && Eligible(p) && (OrbWebTouch.Touching(w, p) || UnderSheet(w, p));
        }

        // Who sets it off now: the nearest player in reach, under the sheet or in the web, the moment they are there (watching or not).
        private PlayerControllerB Look(OrbWeb w)
        {
            PlayerControllerB best = null; float bestScore = 0f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Eligible(p)) continue;
                Vector3 feet = p.transform.position;
                bool rider = JumpingSpiderAI.PetOn(p);   // Bob on their head: it never strikes them, and he wards it off (JumpingSpiderWard.cs)
                if (OrbWebTouch.Touching(w, p)) { if (rider) { JumpingSpiderAI.WardAlarm(p, this); continue; } if (1000f > bestScore) { best = p; bestScore = 1000f; } continue; }
                Vector3 d = feet - w.Hub;
                if (!UnderSheet(w, p)) continue;
                if (rider) { JumpingSpiderAI.WardAlarm(p, this); continue; }
                float near = 500f - d.magnitude;   // the nearest one first
                if (near > bestScore) { best = p; bestScore = near; }
            }
            return best;
        }

        private void Think()
        {
            OrbWeb w = Web;
            float t = Time.time - phaseAt;
            if (!Fleeing && stunNormalizedTimer > 0f) { Flee("it was stunned"); return; }
            switch (phase)
            {
                case Phase.Hub:
                    if (Time.time < restUntil || Time.time < nextLook || (w != null && w.Rebuilding)) return;
                    nextLook = Time.time + 0.1f;
                    PlayerControllerB p = Look(w);
                    if (p != null) Strike(p);
                    break;
                case Phase.Drop: { float run, desc; DropTimes(w, out run, out desc); if (t >= run + SpinSecs + desc) BeginLunge(); break; }
                case Phase.Lunge: if (t >= LungeSecs) Resolve(); break;
                case Phase.Hold:
                    if (prey == null || prey.isPlayerDead || !prey.isPlayerControlled) LetGo("the prey is gone");
                    else if (t >= HoldMax) LetGo("held too long");
                    break;
                case Phase.Wrap: if (t >= WrapSecs) Go(Phase.Hoist); break;
                case Phase.Hoist: if (t >= HoistSecs) Go(Phase.Return); break;
                case Phase.Retract: if (t >= RetractSecs) Go(Phase.Return); break;
                case Phase.Return: if (t >= ReturnSecs) { restUntil = Time.time + OrbWeaverSettings.RestSeconds.Value; Go(Phase.Hub); } break;
                case Phase.Flee: if (t >= FleeSecs) Go(Phase.Hide); break;
                case Phase.Hide: if (t >= OrbWeaverSettings.HideSeconds.Value) Go(Phase.Back); break;
                case Phase.Back: if (t >= BackSecs) Go(Phase.Return); break;
            }
        }

        // Bob on a head nearby (JumpingSpiderWard.cs), owner game: mid-strike it climbs back up. Nothing if it is hiding or fleeing already.
        internal void WardOff()
        {
            if (!IsOwner || isEnemyDead || Fleeing) return;
            if (phase == Phase.Drop || phase == Phase.Lunge) { Log("Bob wards it off: back up."); Go(Phase.Retract); }
            restUntil = Mathf.Max(restUntil, Time.time + 6f);   // shy for a few seconds
        }

        internal void Strike(PlayerControllerB p)
        {
            OrbWeb w = Web;
            prey = p; aim = p.transform.position;
            Log("snatch at player " + p.playerClientId + " (" + (OrbWebTouch.Touching(w, p) ? "touched the web" : "under the sheet") + ", " + (aim - w.Hub).magnitude.ToString("0.0") + " m from the hub; feet y "
                + aim.y.ToString("0.00") + ", eye y " + (p.gameplayCamera != null ? p.gameplayCamera.transform.position.y.ToString("0.00") : "?") + ", sheet y " + w.Hub.y.ToString("0.00") + ").");
            Go(Phase.Drop);
        }

        // Owner: down on the floor on its line, it springs at the prey if still close.
        private void BeginLunge()
        {
            Vector3 land = Landing();
            if (prey != null && !prey.isPlayerDead && (prey.transform.position - land).magnitude <= LungeRange)
            { from = land; aim = prey.transform.position; Go(Phase.Lunge); }
            else { Log("MISS (the prey moved away while it came down)."); Go(Phase.Retract); }
        }

        private void Resolve()
        {
            bool got = prey != null && !prey.isPlayerDead && !Cocoon.IsCocooned(prey) && !Cocoon.IsDormant(prey)
                && (prey.transform.position + Vector3.up * 1f - TipPos()).magnitude <= ReachToGrab;
            if (got)
            {
                Log("HIT player " + prey.playerClientId + "; the tug of war starts.");
                Go(Phase.Hold);
                TrapdoorGrip.Send(NetworkObjectId, (int)prey.playerClientId, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.Start);
            }
            else { Log("MISS (the prey moved clear)."); Go(Phase.Retract); }
        }

        // Owner: the victim's game ended the tug of war (TrapdoorGrip.Apply).
        internal void GripEnded(int victim, byte how)
        {
            if (phase != Phase.Hold || prey == null || (int)prey.playerClientId != victim) return;
            if (how == TrapdoorGrip.Lost) { Log("the tug of war is lost: it wraps and hoists player " + victim + "."); Go(Phase.Wrap); }
            else { Log("the tug of war ended (" + (how == TrapdoorGrip.Escaped ? "they broke free" : "it let go") + ")."); Go(Phase.Retract); }
        }

        private void AbortGrip()
        {
            if (prey != null) TrapdoorGrip.Send(NetworkObjectId, (int)prey.playerClientId, 0f, TrapdoorGrip.Abort);
        }

        private void LetGo(string why)
        {
            Log("lets go (" + why + ").");
            AbortGrip();
            Go(Phase.Retract);
        }

        // A blow or a stun: let go if holding, fall to the floor and hide.
        internal void Flee(string why)
        {
            OrbWeb w = Web;
            if (w == null) return;
            Log("drops and hides (" + why + ").");
            if (phase == Phase.Hold) AbortGrip();
            from = lastPos;
            aim = FloorUnder(w, from);
            Go(Phase.Flee);
        }

        // One line per drop, in every game: how long it lasted against this game's own animation of it (they differ if the setting did not sync).
        private void LogDropTime(Phase next)
        {
            OrbWeb w = Web;
            if (phase != Phase.Drop || w == null) return;
            float run, desc; DropTimes(w, out run, out desc);
            Log("drop time: " + (Time.time - phaseAt).ToString("0.00") + " s until " + next + ", this game animates " + (run + SpinSecs + desc).ToString("0.00")
                + " s (OrbDescentSpeed " + OrbWeaverSettings.DescentSpeed.Value.ToString("0.00") + ").");
        }

        private void Go(Phase to)
        {
            LogDropTime(to);
            phase = to; phaseAt = Time.time; seq++;
            Send();
        }

        // ---------------------------------------------------------------- the other games

        internal const string StateName = "HungToDry.OrbWeaverState";

        private void Send()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter wr = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
                {
                    wr.WriteValueSafe(NetworkObjectId); wr.WriteValueSafe((byte)phase); wr.WriteValueSafe(seq);
                    wr.WriteValueSafe(aim); wr.WriteValueSafe(from);
                    nm.CustomMessagingManager.SendNamedMessageToAll(StateName, wr);
                }
            }
            catch (Exception) { }
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte ph, sq; Vector3 a, f;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out ph); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out a); reader.ReadValueSafe(out f);
                OrbWeaverAI s;
                if (!All.TryGetValue(id, out s) || s == null || s.IsOwner || s.seq == sq) return;
                s.LogDropTime((Phase)ph);
                s.seq = sq; s.phase = (Phase)ph; s.phaseAt = Time.time; s.aim = a; s.from = f;
                Log("(not the owner) it is now " + s.phase + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("OrbWeaverAI state message failed: " + e.Message); }
        }

        // ---------------------------------------------------------------- hits and death

        public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
            if (isEnemyDead) return;
            enemyHP -= force;
            if (!IsOwner) return;
            if (enemyHP <= 0) { KillEnemyOnOwnerClient(); return; }
            if (!Fleeing) Flee("it was hit");
        }

        public override void KillEnemy(bool destroy = false)
        {
            if (IsOwner && phase == Phase.Hold) AbortGrip();
            base.KillEnemy(destroy);
            Log("died.");
        }
    }

    // The catch: the victim is wrapped on the spot and hoisted up to hang on a silk line. Spider-neutral Cocoon code (no rope, no bunker
    // spider): Cocoon.OnBodyHung starts the 45 s death timer, and the ordinary cut-down (Cocoon.UpdateRescue) works on any hung cocoon.
    internal partial class CocoonState
    {
        public bool OrbStuck;   // stuck flat to an orb web's sheet: not hung yet, so the safety release must leave them alone
    }

    internal static class OrbCatch
    {
        internal const string Tag = "[ORBCATCH] ";
        internal const float CocoonShownAt = 0.9f;   // the vanilla wrap turns the body into the cocoon mesh at 0.9 s
        internal static int HangLimb = 5;   // which body part the silk line holds (5 = hip, as the trapdoor drags); 0 = the head (to compare how the cocoon hangs)

        // Runs on EVERY game when the victim lost the tug of war (TrapdoorGrip.Apply).
        internal static void Begin(PlayerControllerB victim, OrbWeaverAI spider)
        {
            if (victim == null || spider == null) return;
            Cocoon.Begin(victim, null);
            CocoonState st;
            if (!Cocoon.ActiveStates.TryGetValue((int)victim.playerClientId, out st) || st == null) { Plugin.Log.LogInfo(Tag + "no wrap for player " + victim.playerClientId + " (already caught by something else?)."); return; }
            st.Catcher = "orb_weaver";
            Plugin.Log.LogInfo(Tag + "player " + victim.playerClientId + " is being hoisted at " + spider.Aim.ToString("F1") + ".");
            CocoonRunner.Run(Hoist(st, spider.Web, spider.Aim, spider));
        }

        private static bool Alive(int id, CocoonState st)
        {
            CocoonState now;
            return st.Player != null && !st.Player.isPlayerDead && Cocoon.ActiveStates.TryGetValue(id, out now) && now == st;
        }

        // ---- stuck on the sheet (every game keeps the entry; the struggle runs on the victim's own game) ----
        private sealed class StuckInfo { public float Since, Progress, Prompted = -1f; public bool Lower; }
        private static readonly Dictionary<int, StuckInfo> Stuck = new Dictionary<int, StuckInfo>();
        internal const string LowerRequestName = "HungToDry.OrbLowerRequest";
        internal const string LowerName = "HungToDry.OrbLower";
        private const float ClearOfHub = 2.5f;    // a cocoon sticks at least this far (flat) from the hub, where the spider rests
        private const float SheetDrop = 0.45f;     // how far under the sheet the cocoon's hip sits while it is stuck flat to it
        private const float LetGoAfter = 60f;      // a victim who never struggles is let down this long after the prompt

        // The victim's own game: once they have hung there StuckSeconds, show the struggle bar (the bunker spider's bar and key); a full bar asks every game to lower them.
        internal static void TickStruggle()
        {
            if (Stuck.Count == 0) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            int id = (int)me.playerClientId;
            StuckInfo sk;
            if (!Stuck.TryGetValue(id, out sk) || sk.Lower) return;
            float wait = OrbWeaverSettings.StuckSeconds.Value;
            if (Time.time - sk.Since < wait) return;
            if (sk.Prompted < 0f) { sk.Prompted = Time.time; Plugin.Log.LogInfo(Tag + "player " + id + " is stuck on the sheet: the struggle prompt shows (key " + Plugin.StruggleKey.Value + ")."); }
            if (Time.time - sk.Prompted > LetGoAfter) { sk.Lower = true; Plugin.Log.LogInfo(Tag + "player " + id + " never struggled: the web lets go."); RequestLower(id); return; }
            if (me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen)) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            sk.Progress = Mathf.Max(0f, sk.Progress - Plugin.StruggleDecayPerSecond.Value * Time.deltaTime);
            if (keyboard != null && keyboard[Plugin.StruggleKey.Value].wasPressedThisFrame) sk.Progress += 1f / Mathf.Max(3, Plugin.StrugglePresses.Value);
            Cocoon.StruggleActive = true;
            Cocoon.StruggleBar = Mathf.Clamp01(sk.Progress);
            if (sk.Progress >= 1f)
            {
                sk.Lower = true; Cocoon.StruggleActive = false;
                Plugin.Log.LogInfo(Tag + "player " + id + " struggled loose: the cocoon drops on a line.");
                RequestLower(id);
            }
        }

        // The host tells every game (itself included: it does not receive its own broadcast) to lower this player's cocoon.
        internal static void RequestLower(int id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) { ApplyLower(id); return; }
            if (nm.IsServer) { BroadcastLower(id); return; }
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)id);
                nm.CustomMessagingManager.SendNamedMessage(LowerRequestName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        private static void BroadcastLower(int id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)id);
                nm.CustomMessagingManager.SendNamedMessageToAll(LowerName, w);
            }
            ApplyLower(id);
        }

        internal static void OnLowerRequest(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte id; reader.ReadByteSafe(out id);
                if (Net.SlotOf(sender) != id) { Plugin.Log.LogWarning(Tag + "lower request for player " + id + " from client " + sender + " ignored: only their own game may send it."); return; }
                BroadcastLower(id);
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "lower request failed: " + e.Message); }
        }

        internal static void OnLower(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { byte id; reader.ReadByteSafe(out id); ApplyLower(id); }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "lower message failed: " + e.Message); }
        }

        private static void ApplyLower(int id)
        {
            StuckInfo sk;
            if (Stuck.TryGetValue(id, out sk)) sk.Lower = true;
        }

        // The victim died or the body went before it was let down: let the stiff pose go and remove the anchor and the line.
        private static void Abandon(DeadBodyInfo body, GameObject go, GameObject lg)
        {
            WrapSpin.Release(body);
            UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(lg);
        }

        // Hit, stunned or killed while wrapping or carrying: it drops the cocoon, which is let down to hang where the crew can cut it down.
        private static bool Dropped(OrbWeaverAI spider) { return spider == null || spider.LostGrip; }

        private static IEnumerator Hoist(CocoonState st, OrbWeb web, Vector3 floorSpot, OrbWeaverAI spider)
        {
            PlayerControllerB p = st.Player;
            int id = (int)p.playerClientId;
            for (float w = 0f; p.deadBody == null && w < 3f; w += Time.deltaTime)
            {
                if (!Alive(id, st)) yield break;
                yield return null;
            }
            DeadBodyInfo body = p.deadBody;
            if (body == null || body.bodyParts == null || body.bodyParts.Length < 6) { Plugin.Log.LogWarning(Tag + "player " + id + " has no stand-in body to hoist."); yield break; }

            GameObject go = new GameObject("HungToDry_OrbHang");
            Transform a = go.transform;
            int limb = Mathf.Clamp(HangLimb, 0, body.bodyParts.Length - 1);
            a.position = body.bodyParts[limb].transform.position;
            body.SetBodyPartsKinematic(false);
            body.attachedTo = a; body.attachedLimb = body.bodyParts[limb]; body.matchPositionExactly = true;

            Vector3 rim = web != null ? OrbWeaverAI.RimAbove(web, floorSpot) : floorSpot + Vector3.up * 8f;
            GameObject lg = new GameObject("HungToDry_OrbHangLine");
            LineRenderer line = OrbWeaverAI.SilkLine(lg);
            line.enabled = false;   // the spider's own line carries it during the wrap and the climb; this one is the line it is lowered on

            // The wrap, as the bunker spider's (4.05 s): the body is brought to the fangs, held stiff and rolled round its length across the spider,
            // turns into the vanilla cocoon at 0.9 s, and a strand runs to it from the spinnerets. The front legs work the roll (OrbLegs.Work).
            Vector3 from = a.position, hang = floorSpot + Vector3.up * OrbWeaverAI.HangHip;
            GameObject sg = new GameObject("HungToDry_OrbWrapStrand");
            LineRenderer strand = OrbWeaverAI.SilkLine(sg);
            strand.startWidth = 0.03f; strand.endWidth = 0.05f;
            Vector3 cross = spider != null ? spider.CrossWay : Vector3.right;
            float turns = Mathf.Max(1f, Mathf.Round(Plugin.WrapExtraRolls.Value + 1f));
            CocoonRunner.Run(WrapSpin.Free(body, a, cross, OrbWeaverAI.WrapSecs, turns, CocoonShownAt + 0.1f, true));   // loose until the cocoon covers it, then stiff until Release
            bool swapped = false;
            for (float t = 0f; t < OrbWeaverAI.WrapSecs && Alive(id, st) && body != null && !Dropped(spider); t += Time.deltaTime)
            {
                Vector3 fang = spider.FangPoint();
                a.position = Vector3.Lerp(from, fang, OrbWeaverAI.Ease(t / 0.5f));
                if (!swapped && t >= CocoonShownAt) { swapped = true; TrapdoorCatch.Wrap(body); }
                strand.SetPosition(0, spider.SpinnerPoint()); strand.SetPosition(1, a.position);
                yield return null;
            }
            UnityEngine.Object.Destroy(sg);
            if (Alive(id, st) && body != null && !swapped) TrapdoorCatch.Wrap(body);

            // The climb: the spider carries the cocoon clasped to its belly, head up, up its own line to the sheet (the cocoon is turned flat for the last
            // second) and leaves it stuck to the underside of the web with no line (Matthew, 19 Dec).
            from = a.position;
            // Where on the sheet it sticks: above the victim, but never on top of the spider's own resting place at the hub.
            Vector3 sheetSpot = rim;
            if (web != null)
            {
                Vector3 off = rim - web.Hub; off.y = 0f;
                float away = off.magnitude;
                if (away < ClearOfHub) sheetSpot = OrbWeaverAI.RimAbove(web, web.Hub + (away > 0.1f ? off / away : web.Fwd) * ClearOfHub);
            }
            Vector3 stuckAt = sheetSpot + Vector3.down * SheetDrop;
            bool carried = true;
            for (float t = 0f; t < OrbWeaverAI.HoistSecs && Alive(id, st) && body != null; t += Time.deltaTime)
            {
                if (Dropped(spider)) { carried = false; Plugin.Log.LogInfo(Tag + "the spider was hit, stunned or killed: the cocoon is let down to hang."); break; }
                Vector3 carry = spider.CarryPoint();
                Vector3 held = Vector3.Lerp(from, carry, OrbWeaverAI.Ease(t / 0.4f));
                float settle = OrbWeaverAI.Ease(t - (OrbWeaverAI.HoistSecs - 1f));   // over the last second
                a.position = Vector3.Lerp(held, stuckAt, settle);
                float pitch = Mathf.Lerp(0f, 90f, Mathf.SmoothStep(0f, 1f, t / 0.6f)) * (1f - settle);   // head up the line while it is carried, level under the sheet
                WrapSpin.Aim(body, Mathf.Cos(pitch * Mathf.Deg2Rad) * cross + Mathf.Sin(pitch * Mathf.Deg2Rad) * Vector3.up);
                yield return null;
            }
            if (!Alive(id, st) || body == null) { Abandon(body, go, lg); yield break; }

            if (carried)
            {
                StuckInfo sk = new StuckInfo { Since = Time.time };
                a.position = stuckAt;
                WrapSpin.Aim(body, cross);
                Stuck[id] = sk; st.OrbStuck = true;   // the 'never hung up' safety release waits while they are stuck on the sheet
                Plugin.Log.LogInfo(Tag + "player " + id + " is stuck to the sheet at " + stuckAt.ToString("F1") + " (struggle prompt in " + OrbWeaverSettings.StuckSeconds.Value.ToString("0") + " s).");
                while (Alive(id, st) && body != null && body.attachedTo == a && !sk.Lower)
                {
                    // a blow just as it leaves them there can reach a game a moment after its own carry ended
                    if (Time.time - sk.Since < 1f && Dropped(spider)) sk.Lower = true;
                    yield return null;
                }
                Stuck.Remove(id);
                if (!Alive(id, st) || body == null) { Abandon(body, go, lg); yield break; }
            }

            // Struggled loose, or the spider dropped them: the body goes limp and the cocoon is let down a silk line to just above the floor.
            WrapSpin.Release(body);
            from = a.position;
            float lowerSecs = Mathf.Clamp(Vector3.Distance(from, hang) / 6f, 1.2f, 4f);
            line.enabled = true;
            for (float t = 0f; t < lowerSecs && Alive(id, st) && body != null; t += Time.deltaTime)
            {
                float u = OrbWeaverAI.Ease(t / lowerSecs);
                a.position = Vector3.Lerp(from, hang, u);
                line.SetPosition(0, Vector3.Lerp(sheetSpot, rim, u)); line.SetPosition(1, a.position);   // the silk's top slides over the sheet to above the hang spot
                yield return null;
            }
            if (!Alive(id, st) || body == null) { UnityEngine.Object.Destroy(go); UnityEngine.Object.Destroy(lg); yield break; }
            a.position = hang;
            st.OrbStuck = false;
            Cocoon.OnBodyHung(body, null);   // the death timer: teammates can cut them down (the ordinary "Cut them down" prompt)
            Plugin.Log.LogInfo(Tag + "player " + id + " hangs at " + hang.ToString("F1") + " (" + OrbWeaverAI.HangHip.ToString("0.0") + " m over the floor).");

            // hold the line up until the cocoon is cut down (the body lets go of our anchor) or dies
            while (Alive(id, st) && body != null && body.attachedTo == a)
            {
                line.SetPosition(0, rim); line.SetPosition(1, a.position);
                yield return new WaitForSeconds(0.25f);
            }
            Plugin.Log.LogInfo(Tag + "player " + id + " is down.");
            UnityEngine.Object.Destroy(go); UnityEngine.Object.Destroy(lg);
        }
    }
}
