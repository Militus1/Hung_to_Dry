// The orb weaver (Militus, 15 Dec 2026: "an orb weaver that likes to spin its web in high ceiling rooms and waits to snatch up anyone
// not paying attention"). An enemy class of its own (no bunker spider underneath), modelled on TrapdoorSpiderAI: LethalLib prefab with
// rarity 0 (the host places one at the hub of every web, OrbWebs.PlaceAll -> OrbWeaverEntity.SpawnAll), its own state sync by named message.
//
// What it does (my picks, NOTES.md "orbweaver-plan-v3" and "orbweaver-spider"):
//  - it hangs head-down at the hub of its web and waits (Hub)
//  - SNATCH RULE (owner game): anyone who touches the web sets it off at once. A player under the sheet (or a metre past its edge)
//    with nothing solid in between is judged by what it can hear (OrbEar.cs): running, walking, talking, or staying too long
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
            info.displayText = DisplayName + "\n\nHangs head-down at the middle of a web as wide as the room. Few visitors think to look up. Whatever passes beneath the silk, or brushes it, is wrapped and left hanging, alive for a little while."
                + "\n\nEasily disturbed: a single knock sends it to the floor to hide.\n\n";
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
                catch (Exception e) { Plugin.Log.LogError("[HTD-E013] [ORBSPIDER] could not place the spider of web " + w.Id + ": " + e); }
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
        internal static void Forget() { on = false; }   // left the lobby: that player is gone, so there is nothing to give back
    }

    public class OrbWeaverAI : EnemyAI
    {
        // ---- tunables (metres, seconds) ----
        internal const int FullHP = 4;
        internal const float FootSpan = 3f;          // Militus's brief: about 3 m span
        internal const float HangHip = 2.0f;         // the cocoon's hip hangs this high over the floor the victim stood on (head and feet fold round it: top about 2.5 m)
        internal const float TipUp = 1.3f;           // where the dropping spider's body meets the prey (chest height)
        internal const float RunSpeed = 5f, SpinSecs = 0.8f, DescendSpeed = 3f, LungeSecs = 0.4f, LungeRange = 3f, HoistSecs = 5.0f, RetractSecs = 2.2f, ReturnSecs = 1.4f, FleeSecs = 0.5f, BackSecs = 3.0f;
        internal const float WrapSecs = 4.05f;       // the vanilla bunker spider's wrap: 4.05 s with the body held at the mouth (cocoon at 0.9 s)
        internal const float HoldMax = 25f;          // only stops a grip nobody answers (the tug of war decides how long a hit holds)
        internal const float ReachToGrab = 2.4f;     // prey this close to the tip when the drop lands is caught
        // How fast the drop keeps after a prey still under the web (26 Dec: it aimed only where they stood when seen, 2 to 5 s earlier, so
        // anyone walking got away). About a walk (3.3 to 5.4 m/s). 0 = no following. It follows only while it is still up at the web: once it
        // starts down its line the spot is fixed, so there is time to get out from under it (Militus, 27 Dec).
        internal const float FollowSpeed = 5f;
        private const float TurnSpeed = 240f;     // degrees a second: following under the hub does not spin it about
        internal static bool LogEvents = true;
        // The catch (Militus, 26 Dec: a version to try). true = whipped straight off their feet up to the web; false = the tug of war,
        // wrap and hoist. Only the host's value counts.
        internal static bool WhipCatch = true;

        internal enum Phase : byte { Hub, Drop, Hold, Hoist, Retract, Return, Flee, Hide, Back, Lunge, Wrap, Embrace, Bumped }   // Bumped: its body hit something on the way down, and it climbs back from there

        internal static readonly Dictionary<ulong, OrbWeaverAI> All = new Dictionary<ulong, OrbWeaverAI>();

        private Phase phase = Phase.Hub;
        private byte seq;
        private float phaseAt, restUntil, nextLook, nextSend;
        private Vector3 aim;          // the prey's feet at the strike; or, after a hit, the floor point the spider fell to
        private Vector3 from;         // where the spider was when it fled
        private PlayerControllerB prey;
        private Vector3 struck;       // where the prey was seen: the drop's timings are counted from this, so following does not change them
        private Vector3 followTo;     // the drop: where aim is heading (the owner reads the prey, the others are told)
        private bool committed;       // owner, the drop: it has started down, so the spot no longer moves
        private float stopAt = -1f;   // owner, the drop: how far down the way its body meets something; -1 = nothing in the way
        private Vector3 heading;      // the drop: the level way it faces, turning towards the prey
        private int webId = -1;
        private bool built;
        private Vector3 lastPos; private OrbDeath dying;
        private readonly ZapShake zap = new ZapShake();   // ZapShake.cs
        private readonly OrbStunPose stun = new OrbStunPose();   // how it lies while knocked off the web (OrbStun.cs)

        private Transform root, body, dotHolder, collisionObj, scanObj, chelL, chelR, abdomen;
        private LineRenderer line;
        private OrbLegs legs;                // feet on the web strands (null with the placeholder body)
        private Renderer mapDot;
        private byte fxSeq = 255;
        private readonly OrbBlend blend = new OrbBlend();
        private readonly OrbTug tug = new OrbTug();
        private static AudioClip dropClip, hoistClip, spoolClip; private static bool clipsLooked;
        private static Material bodyMat, legMat, bellyMat;

        internal Phase Now { get { return phase; } }
        // The body as it hangs head down on its line: it sits BodyAside towards the way it faces, not on the line itself (measured on the
        // model). BodyLow is the centre of its lowest ball over its origin. The legs are left out, or nearly every drop would stop.
        private const float BodyRadius = 0.45f, BodyAside = 0.8f, BodyLow = -0.27f;
        // Something the body meets this near the prey's feet is what they stand on (or the step beside it), not in the way.
        private const float FloorClear = 0.7f;
        private bool Fleeing { get { return phase == Phase.Flee || phase == Phase.Hide || phase == Phase.Back; } }   // knocked off the web, not yet back
        internal bool LostGrip { get { return isEnemyDead || Fleeing; } }                                  // dead, hit or stunned: it has let go of whoever it was taking up
        internal Vector3 Aim { get { return aim; } }

        // The embrace (Phase.Embrace), every game: who the legs close round (OrbCatch.SendEmbrace), where they stand, which way the spider is
        // from them (sent as 'from'), and how tall they are now.
        internal PlayerControllerB Hugged;
        private int loggedHug = -1;
        private Vector3 HugFeet { get { return Hugged != null ? Hugged.transform.position : aim; } }
        private Vector3 HugBack { get { Vector3 b = from - aim; b.y = 0f; return b.sqrMagnitude > 0.01f ? b.normalized : Vector3.forward; } }
        private float HugSize { get { return OrbHug.Size(Hugged != null && Hugged.gameplayCamera != null ? Hugged.gameplayCamera.transform.position.y - Hugged.transform.position.y : 10f); } }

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
                    // The tip, not the box or an average: the single rearmost vertex is the pointed end of the abdomen where the silk really leaves (Militus 16 Dec: the average sat too low and to the right).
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
            KeepDropClear(null);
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
            Vector3 spot = phase == Phase.Drop ? struck : aim, rim = RimAbove(w, spot);
            run = Mathf.Clamp(Vector3.Distance(w.Hub, rim) / RunSpeed, 0.4f, 3f);
            desc = Mathf.Clamp((rim.y - (spot.y + 0.8f)) / DescendSpeed, 1f, 3f) / OrbWeaverSettings.DescentSpeed.Value;   // (after the clamp, so the setting always counts)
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
                case Phase.Embrace: return Vector3.Lerp(Landing(), OrbHug.BodyAt(HugFeet, HugBack, HugSize), Ease(t / OrbHug.ReachSecs));
                case Phase.Hoist: return Vector3.Lerp(TipPos(), rim, Ease(t / HoistSecs));
                case Phase.Retract: return Vector3.Lerp(TipPos(), rim, Ease(t / RetractSecs));
                case Phase.Bumped: return Vector3.Lerp(from, rim, Ease(t / RetractSecs));
                case Phase.Return: return Vector3.Lerp(rim, w.Hub, Ease(t / ReturnSecs));
                case Phase.Flee: return Vector3.Lerp(from, lying, EaseIn(t / FleeSecs));
                case Phase.Hide: return lying;
                case Phase.Back: return Vector3.Lerp(lying, rim, Ease(t / BackSecs));
                default: return w.Hub + new Vector3(Mathf.Sin(Time.time * 7f) * 0.02f, Mathf.Sin(Time.time * 5.3f) * 0.02f, 0f);
            }
        }

        // How the spider is turned. It clings to the UNDERSIDE of the sheet (Militus, 15 Dec): upside down, back to the floor, legs up on the
        // silk, walking along the sheet with its head the way it goes. On the silk line it hangs head down (dropping) or head up (climbing back).
        private Quaternion WebPose(OrbWeb w, float t)
        {
            Vector3 rim = RimAbove(w, aim);
            Vector3 across = rim - w.Hub; across.y = 0f;
            Vector3 way = across.sqrMagnitude > 0.04f ? across.normalized : w.Fwd;   // (the horizontal way to the victim)
            if (phase == Phase.Drop)
            {
                float over, down; DropTimes(w, out over, out down);
                Vector3 face = t < over ? way : DropSide(w);   // turns to its clear side while it spins the line
                heading = heading == Vector3.zero ? way : Vector3.RotateTowards(heading, face, (t < over ? TurnSpeed : TurnSpeed * 3f) * Mathf.Deg2Rad * Time.deltaTime, 0f);
                way = heading;
            }
            else
            {
                heading = Vector3.zero;
                if (phase == Phase.Hold || phase == Phase.Wrap || phase == Phase.Hoist || phase == Phase.Retract || phase == Phase.Back || phase == Phase.Bumped) way = DropSide(w);   // back up on the same side
                else if (phase == Phase.Hub) sideWay = Vector3.zero;
            }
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
                case Phase.Embrace: return Quaternion.LookRotation(Vector3.down, HugBack);   // head down at their back, belly to them
                case Phase.Hoist: case Phase.Retract: case Phase.Back: case Phase.Bumped:
                    // Back up the line it keeps the pose it came down in (head down, rear first, facing the floor): no flip to face the ceiling (Militus, 19 Dec).
                    // Only for the last half second it eases round to the underside-of-the-sheet pose it walks off in (Return).
                    float climbSecs = BackSecs;
                    if (phase == Phase.Hoist) climbSecs = HoistSecs;
                    else if (phase == Phase.Retract || phase == Phase.Bumped) climbSecs = RetractSecs;
                    Quaternion onLine = Quaternion.LookRotation(Vector3.down, way), onSheet = Quaternion.LookRotation(-way, Vector3.down);
                    return Quaternion.Slerp(onLine, onSheet, Ease((t - (climbSecs - 0.5f)) / 0.5f));
                case Phase.Return: return Quaternion.LookRotation(-way, Vector3.down);
                default: return Quaternion.LookRotation(w.Fwd, Vector3.down);
            }
        }

        // Inward cocoon bundles hang where its drop line can come down. While it is away from the hub (every game, from its own copy of
        // the phase and aim) the bundles by its way are hidden, under a key no player uses; they come back at the hub, or when it dies.
        private int keptKey;      // 0: nothing hidden
        private Vector3 keptAt;   // the aim they were hidden for (a lunge or a flight moves it)

        private void KeepDropClear(OrbWeb w)
        {
            int key = w != null && !isEnemyDead && phase != Phase.Hub ? -1 - w.Id : 0;
            if (key == keptKey && (key == 0 || HorizontalAway(keptAt, aim) < (phase == Phase.Drop ? 1.5f : 0.25f))) return;
            if (key != keptKey && keptKey != 0) OrbWebCocoons.Release(keptKey);
            keptKey = key; keptAt = aim;
            if (key != 0) OrbWebCocoons.KeepClear(w, key, RimAbove(w, aim), aim);
        }

        private void Visuals()
        {
            if (!built || root == null) return;
            OrbWeb w = Web;
            KeepDropClear(w);
            if (w == null) { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); return; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (phase == Phase.Drop && !isEnemyDead) aim = Vector3.MoveTowards(aim, followTo, (IsOwner ? FollowSpeed : Mathf.Max(FollowSpeed, (followTo - aim).magnitude * 8f)) * Time.deltaTime);
            float t = Time.time - phaseAt;
            Vector3 pos, at;                           // at: where it is for hits and scans; pos: where it is drawn
            Quaternion rot;
            if (isEnemyDead)
            {
                if (dying == null)   // falls, tumbles onto its back, legs curl
                {
                    Vector3 start = lastPos == Vector3.zero ? FloorUnder(w, w.Hub) + Vector3.up * 0.3f : lastPos;
                    Quaternion onBack = Quaternion.LookRotation(w.Right, Vector3.up) * Quaternion.Euler(0f, 0f, 180f);
                    Vector3 above = lastPos;   // down or getting up, its origin can be under the floor it lies on: look for the floor from no lower than that
                    if (Fleeing) above.y = Mathf.Max(above.y, aim.y);
                    dying = new OrbDeath(body, start, body.rotation, onBack, FloorUnder(w, above).y, 0.3f);
                }
                dying.Pose(out pos, out rot);
                at = pos;
                blend.Reset();                         // the death has its own blend, from the pose shown last
            }
            else
            {
                pos = BodyPos(w, t);
                bool curled = phase == Phase.Hide || phase == Phase.Flee;
                rot = curled ? Quaternion.LookRotation(w.Right, Vector3.up) : WebPose(w, t);
                if (phase == Phase.Hide) pos += Vector3.up * (0.1f + Mathf.Sin(Time.time * 9f) * 0.01f);
                at = pos;
                if (curled && legs != null && legs.Any) pos = stun.Place(lastPos, aim, FootSpan / OrbWeaverModel.FeetAcross, phase == Phase.Hide);
                else stun.Reset();
                if (phase == Phase.Back && legs != null && legs.Any) pos.y += OrbStunPose.StandUp(aim.y, aim.y + 0.4f, FootSpan / OrbWeaverModel.FeetAcross, t);
                if (phase == Phase.Hold) tug.Apply(NetworkObjectId, t, CrossWay, ref pos, ref rot);
                else tug.Reset();
                int stage = (int)phase * 4;            // Drop has three parts: run, spin, climb down
                if (phase == Phase.Drop)
                {
                    float run, desc; DropTimes(w, out run, out desc);
                    if (t >= run + SpinSecs) stage += 2;
                    else if (t >= run) stage += 1;
                }
                blend.Apply(stage, ref pos, ref rot);
            }
            lastPos = pos;
            body.position = pos; body.rotation = rot;
            zap.Apply(this, body, 0.045f);   // before the legs are solved, so feet on a strand stay on it
            if (legs != null && legs.Any)
            {
                // clinging under the sheet (resting at the hub, running across it, coming back): the feet take the nearest strands
                float srun, sdesc; DropTimes(w, out srun, out sdesc);
                bool onSheet = !isEnemyDead && (phase == Phase.Hub || phase == Phase.Return || (phase == Phase.Drop && t < srun + SpinSecs));
                legs.Solve(onSheet, Time.deltaTime, w.NearestStrand);
                if (phase == Phase.Drop && !isEnemyDead && t >= srun + SpinSecs) legs.Descend(Mathf.Clamp01((t - srun - SpinSecs) / Mathf.Min(0.4f, sdesc)), RimAbove(w, aim), CrossWay);   // hand over hand down its own line
                if (phase == Phase.Hoist && !isEnemyDead) legs.Climb(Mathf.Clamp01(t / 0.4f), CarryPoint(), RimAbove(w, aim), CrossWay);   // hand over hand up the line, the rest clasp the cocoon
                if ((phase == Phase.Retract || phase == Phase.Back || phase == Phase.Bumped) && !isEnemyDead)   // climbing back with nothing: the same climb, easing off as it turns onto the sheet
                    legs.Climb(Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01(((phase == Phase.Back ? BackSecs : RetractSecs) - t) / 0.5f), null, RimAbove(w, aim), CrossWay);
                if (phase == Phase.Wrap && !isEnemyDead) legs.Work(Time.time, Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((WrapSecs - t) / 0.4f));   // the front legs work the roll
                if (phase == Phase.Lunge && !isEnemyDead) legs.Work(Time.time * 2f, Mathf.Clamp01(t / 0.1f));   // grabbing at the prey
                if (phase == Phase.Hold && !isEnemyDead) legs.Work(Time.time, Mathf.Clamp01(t / 0.4f) * (0.35f + 0.4f * tug.Kick));   // fighting them in the tug of war
                if (phase == Phase.Embrace && !isEnemyDead)   // the legs spread, then shut all the way round them (OrbHug.cs)
                {
                    float close = Ease((t - OrbHug.ReachSecs) / OrbHug.CloseSecs);
                    legs.Hug(HugFeet, HugBack, HugSize, close, Ease(t / OrbHug.ReachSecs));
                    if (close >= 1f && loggedHug != seq) { loggedHug = seq; Log(legs.HugReport(HugFeet)); }
                }
                if (isEnemyDead && dying != null) legs.Curl(phase == Phase.Flee || phase == Phase.Hide ? 1f : dying.Curl01, body.position, -body.up, body.forward);   // the legs fold in over the belly (already folded if it died hiding)
                if (!isEnemyDead && (phase == Phase.Flee || phase == Phase.Hide))   // hit or stunned: legs drawn up round it (OrbStun.cs)
                    legs.Stun(stun.Curl01, NetworkObjectId);
                legs.Blend(isEnemyDead ? 100 : (int)phase, !isEnemyDead && phase == Phase.Back ? 0.8f : 0.2f);   // no snapping from one pose to the next
            }
            if (isEnemyDead && dying != null)
            {
                // the model's origin is mid-body, so the floor check works on the lowest vertex of the whole model (legs and hair included), every frame
                Vector3 d = dying.Settle(body);
                if (d != Vector3.zero) { pos += d; body.position = pos; at = pos; }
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
            if (dotHolder != null) dotHolder.position = at;

            if (collisionObj != null)
            {
                bool hit = !isEnemyDead;
                if (collisionObj.gameObject.activeSelf != hit) collisionObj.gameObject.SetActive(hit);
                collisionObj.position = at;
            }
            if (scanObj != null) scanObj.position = at;
            if (eye != null) eye.position = at;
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
            if (phase != Phase.Lunge && phase != Phase.Hoist && phase != Phase.Wrap) return;   // Lunge is the old tug of war catch only; the whip catch has no bite, so no bite sound
            try
            {
                LoadClips();
                AudioClip c;
                switch (phase)
                {
                    case Phase.Lunge: c = dropClip; break;
                    case Phase.Wrap: c = spoolClip; break;
                    default: c = hoistClip; break;
                }
                Play(c, phase.ToString());
            }
            catch (Exception e) { Plugin.Log.LogWarning("OrbWeaverAI: effects failed (" + e.Message + ")"); }
        }

        // The whip has no phase of its own (the spider just climbs back), so the catch asks for its sound.
        internal void PlayWhipSound()
        {
            try { LoadClips(); Play(hoistClip, "whip"); }
            catch (Exception e) { Plugin.Log.LogWarning("OrbWeaverAI: effects failed (" + e.Message + ")"); }
        }

        private static void LoadClips()
        {
            if (clipsLooked) return;
            clipsLooked = true;
            EnemyType bt = BunkerSpiderType.Get();
            SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
            if (sp != null) { dropClip = sp.attackSFX; hoistClip = sp.hangPlayerSFX; spoolClip = sp.spoolPlayerSFX; }
            Log("sounds " + (dropClip != null && hoistClip != null ? "found" : "NOT found (silent)") + ".");
        }

        private void Play(AudioClip c, string when)
        {
            if (c == null || creatureSFX == null) return;
            creatureSFX.transform.position = lastPos; creatureSFX.PlayOneShot(c); Log("sound at " + when + ".");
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
            if (IsOwner && Time.time >= nextSend) { nextSend = Time.time + (phase == Phase.Drop ? 0.1f : 1f); Send(); }
        }

        private static bool Eligible(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory && !p.isInHangarShipRoom
                && !Cocoon.IsCocooned(p) && !Cocoon.IsDormant(p) && !Cocoon.IsVenomed(p) && !Cocoon.IsImmune(p)
                && !TrapdoorGrip.Holds((int)p.playerClientId);   // one tug of war at a time, as the trapdoor and ogre-faced spiders do
        }

        // Can the spider get down to this player? A linecast from the sheet straight above them (just under it) to their head must not hit the building:
        // a catwalk, balcony or ceiling piece in between means they are not reachable from here (Militus, 18 Dec).
        private static bool Reachable(OrbWeb w, PlayerControllerB p)
        {
            Vector3 head = p.gameplayCamera != null ? p.gameplayCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
            Vector3 top = RimAbove(w, p.transform.position) + Vector3.down * 0.4f;
            return !Blocked(top, head);
        }

        // Anything solid between two points? Walls, floors, ceilings and doors: every move and grab is checked with this (Militus, 27 Dec).
        // Added to the game's masks: layer 9 (InteractableObject), where the facility doors are, and layer 28 (Railing), where many catwalk,
        // stair, rail and pipe colliders are. Triggers are ignored.
        private const int ExtraSolid = (1 << 9) | (1 << 28);
        private static bool Blocked(Vector3 a, Vector3 b)
        {
            RaycastHit hit;
            return Blocked(a, b, out hit);
        }

        private static bool Blocked(Vector3 a, Vector3 b, out RaycastHit hit)
        {
            return Physics.Linecast(a, b, out hit, StartOfRound.Instance.collidersAndRoomMaskAndDefault | ExtraSolid, QueryTriggerInteraction.Ignore);
        }

        // The same, saying in the log what was in the way.
        private static bool BlockedSay(Vector3 a, Vector3 b, string what)
        {
            RaycastHit hit;
            if (!Blocked(a, b, out hit)) return false;
            Log("[ORBWALL] " + what + " blocked by '" + hit.collider.name + "' (layer " + hit.collider.gameObject.layer + ") at " + hit.point.ToString("F2")
                + ", line " + a.ToString("F2") + " to " + b.ToString("F2") + ".");
            return true;
        }

        // The yank pulls them straight up from where they stand and only moves sideways near the top (OrbCatch.Hoist), so that line must be
        // open too: near the edge of the web it is not the slanted one Reachable looks along.
        private static bool YankPathBlocked(OrbWeb w, PlayerControllerB p)
        {
            Vector3 chest = p.transform.position + Vector3.up * 1f, top = new Vector3(chest.x, w.Hub.y - 0.4f, chest.z);
            // Two casts, as a ray does not see a collider it starts inside. Upward skips the Default layer: some ceilings have a lattice there
            // as one solid box round the sheet. Downward uses the full set, so it still finds a ledge on that layer.
            RaycastHit hit;
            if (Physics.Linecast(chest, top, out hit, StartOfRound.Instance.collidersAndRoomMask | ExtraSolid, QueryTriggerInteraction.Ignore))
            { Log("[ORBWALL] the way straight up blocked by '" + hit.collider.name + "' (layer " + hit.collider.gameObject.layer + ") at " + hit.point.ToString("F2") + "."); return true; }
            return BlockedSay(top, chest, "the way straight up");
        }

        // Under the sheet (or a metre past its edge), and nothing solid between the sheet and them.
        private static bool UnderSheet(OrbWeb w, PlayerControllerB p)
        {
            Vector3 feet = p.transform.position, d = feet - w.Hub;
            float across = Vector3.Dot(d, w.Right), along = Vector3.Dot(d, w.Fwd);
            bool inZone = across >= -w.HalfL - 1f && across <= w.HalfR + 1f && along >= -w.HalfB - 1f && along <= w.HalfF + 1f && feet.y <= w.Hub.y && feet.y >= FloorY(w) - 2.5f;
            return inZone && Reachable(w, p);
        }

        // Is that player somewhere this spider could take them (in the web or under it, heard or not), whatever it is doing right now? (Bob asks before he leaves his rider: JumpingSpiderWard.cs)
        internal bool Threatens(PlayerControllerB p)
        {
            OrbWeb w = Web;
            return !isEnemyDead && w != null && !w.Rebuilding && Eligible(p) && (OrbWebTouch.Touching(w, p) || UnderSheet(w, p));
        }

        private readonly OrbEar ear = new OrbEar();

        // Who sets it off now: a player in the web, else the nearest one under the sheet that it has heard (watching or not).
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
                if (OrbWeaverSettings.Listens.Value && !ear.Notices(p)) continue;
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
                case Phase.Drop:
                {
                    float run, desc; DropTimes(w, out run, out desc);
                    if (t < run + SpinSecs)
                    {
                        if (prey != null && Eligible(prey) && UnderSheet(w, prey) && (!OrbWeaverSettings.Listens.Value || ear.Hears(prey))) followTo = prey.transform.position;   // a quiet player is not kept after
                    }
                    else if (!committed)   // starting down: the spot is fixed, and the way down it must be open
                    {
                        committed = true; followTo = aim;
                        stopAt = StopDistance(w);
                    }
                    if (committed && stopAt >= 0f)
                    {
                        Vector3 start = RimAbove(w, aim);
                        if (Vector3.Distance(start, BodyPos(w, t)) >= stopAt)   // it has come down as far as it can
                        {
                            from = start + (Landing() - start).normalized * stopAt;
                            Stats.Count("orb_miss_blocked"); Go(Phase.Bumped); break;
                        }
                    }
                    if (t >= run + SpinSecs + desc) BeginLunge(); break;
                }
                case Phase.Lunge: if (t >= LungeSecs) Resolve(); break;
                case Phase.Hold:
                    if (prey == null || prey.isPlayerDead || !prey.isPlayerControlled) LetGo("the prey is gone");
                    else if (t >= HoldMax) LetGo("held too long");
                    break;
                case Phase.Wrap: if (t >= WrapSecs) Go(Phase.Hoist); break;
                case Phase.Embrace:
                    if (prey == null || prey.isPlayerDead || !prey.isPlayerControlled || Cocoon.IsCocooned(prey) || Cocoon.IsDormant(prey)
                        || (gripped && (prey.transform.position - aim).magnitude > 2f)) { Log("lets go (the prey is gone)."); Go(Phase.Retract); }   // taken, or teleported away
                    else if (!gripped) { if (t >= OrbHug.ReachSecs) Grip(); }
                    else if (t >= OrbHug.Secs) Whip();
                    break;
                case Phase.Hoist: if (t >= HoistSecs) Go(Phase.Return); break;
                case Phase.Retract: case Phase.Bumped: if (t >= RetractSecs) Go(Phase.Return); break;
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
            if (phase == Phase.Drop || phase == Phase.Lunge || phase == Phase.Embrace) { Log("Bob wards it off: back up."); Go(Phase.Retract); }
            restUntil = Mathf.Max(restUntil, Time.time + 6f);   // shy for a few seconds
        }

        internal void Strike(PlayerControllerB p)
        {
            OrbWeb w = Web;
            prey = p; aim = struck = followTo = p.transform.position;
            committed = false; stopAt = -1f;
            Log("snatch at player " + p.playerClientId + " (" + (OrbWebTouch.Touching(w, p) ? "touched the web" : "under the sheet") + ", " + (aim - w.Hub).magnitude.ToString("0.0") + " m from the hub; feet y "
                + aim.y.ToString("0.00") + ", eye y " + (p.gameplayCamera != null ? p.gameplayCamera.transform.position.y.ToString("0.00") : "?") + ", sheet y " + w.Hub.y.ToString("0.00") + ").");
            Stats.Count("orb_snatch");
            Go(Phase.Drop);
        }

        // The side of its line it hangs on: away from the web's middle, unless something solid is there (a wall right behind the prey),
        // then the clear side nearest to that. Every game works it out from the same aim and level. No clear side: the first one, and it
        // stops where it hits (a catwalk or the like over the prey).
        // Quarter turns and eighths first; then every 5 degrees, for a catwalk so narrow that only a side almost along it has room.
        private static readonly float[] SideTurns = MakeSideTurns();
        private static float[] MakeSideTurns()
        {
            var turns = new System.Collections.Generic.List<float> { 0f };
            for (float a = 22.5f; a < 180f; a += 22.5f) { turns.Add(a); turns.Add(-a); }
            turns.Add(180f);
            for (float a = 5f; a < 180f; a += 5f) { turns.Add(a); turns.Add(-a); }
            return turns.ToArray();
        }
        private Vector3 sideWay, sideFor;
        private float sideTurn;      // degrees round from the far side, for the log

        private Vector3 DropSide(OrbWeb w)
        {
            if (sideWay != Vector3.zero && sideFor == aim) return sideWay;
            Vector3 start = RimAbove(w, aim), path = Landing() - start, flat = start - w.Hub; flat.y = 0f;
            Vector3 outward = flat.sqrMagnitude > 0.04f ? flat.normalized : w.Fwd;
            sideFor = aim; sideWay = outward;
            // First a side that is clear where it starts and all the way down; if none, one that is at least clear going down (some
            // ceilings have a lattice as one solid box round the sheet, which the sweep does not see from inside).
            for (int pass = 0; pass < 2; pass++)
                foreach (float turn in SideTurns)
                {
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * outward, ball = start + way * BodyAside + Vector3.up * BodyLow;
                    RaycastHit hit;
                    if (pass == 0 && Physics.CheckSphere(ball, BodyRadius, StartOfRound.Instance.collidersAndRoomMask | ExtraSolid, QueryTriggerInteraction.Ignore)) continue;
                    if (BodyHits(ball, path, out hit)) continue;
                    sideWay = way; sideTurn = turn;
                    return sideWay;
                }
            sideTurn = 0f;
            return sideWay;
        }

        private static int BodyMask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault | ExtraSolid; } }

        // Does its lowest ball, going down from there, meet anything above the prey's footing?
        private bool BodyHits(Vector3 ball, Vector3 path, out RaycastHit hit)
        {
            return Physics.SphereCast(ball, BodyRadius, path.normalized, out hit, path.magnitude, BodyMask, QueryTriggerInteraction.Ignore)
                && hit.point.y > aim.y + FloorClear;
        }

        // Owner, as it starts down: how far it gets before its body (or its line) meets something solid; -1 = all the way. Players are
        // not in these layers. The web has no collider.
        private float StopDistance(OrbWeb w)
        {
            Vector3 start = RimAbove(w, aim), end = Landing(), path = end - start;
            float length = path.magnitude;
            if (length < 0.1f) return -1f;
            Vector3 down = path / length;
            float best = length; Collider what = null; Vector3 where = Vector3.zero;
            RaycastHit hit;
            Vector3 side = start + DropSide(w) * BodyAside;
            if (sideTurn != 0f) Log("[ORBWALL] something solid on its far side: it hangs " + sideTurn.ToString("0") + " degrees round.");
            // Only its lowest ball is swept: it leads the way down, and it starts clear of the ceiling (the sheet hangs 0.3 m under it, and
            // a cast does not see a collider it overlaps as it sets off, so a taller shape would miss a catwalk built into the same mesh).
            if (BodyHits(side + Vector3.up * BodyLow, path, out hit)) { best = hit.distance; what = hit.collider; where = hit.point; }
            // The thin line down the middle too, stopping short by as much as the body hangs below its origin.
            Vector3 top = start + Vector3.down * 0.4f;
            if (Blocked(top, end, out hit))
            {
                float along = Mathf.Max(0f, Vector3.Dot(hit.point - start, down) - (BodyRadius - BodyLow));
                if (along < best) { best = along; what = hit.collider; where = hit.point; }
            }
            if (what == null) return -1f;
            Log("[ORBWALL] the drop stops on '" + what.name + "' (layer " + what.gameObject.layer + ") at " + where.ToString("F2") + ", " + best.ToString("0.0") + " of "
                + length.ToString("0.0") + " m down.");
            return best;
        }

        // Owner: down on the floor on its line, it takes the prey if still close. No bite first (Militus, 27 Dec): straight to the legs.
        // The old tug of war catch still springs at them.
        private void BeginLunge()
        {
            Vector3 land = Landing();
            if (prey == null || prey.isPlayerDead || (prey.transform.position - land).magnitude > LungeRange)
            { Log("MISS (the prey moved away while it came down)."); Stats.Count("orb_miss_left"); Go(Phase.Retract); return; }
            Vector3 feet = prey.transform.position;
            // It springs from the floor spot to over them, then climbs back from there: both ways must be open.
            if (BlockedSay(land, feet + Vector3.up * TipUp, "the lunge") || BlockedSay(land, feet + Vector3.up * 1f, "the lunge")
                || BlockedSay(RimAbove(Web, feet) + Vector3.down * 0.4f, feet + Vector3.up * TipUp, "the lunge (way back up)"))
            { Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            if (WhipCatch) Embrace();
            else { from = land; aim = feet; Go(Phase.Lunge); }
        }

        // Not wrapped or set aside already, and not caught by another spider while this one came down.
        private static bool Takeable(PlayerControllerB p)
        {
            return !Cocoon.IsCocooned(p) && !Cocoon.IsDormant(p) && !TrapdoorGrip.Holds((int)p.playerClientId);
        }

        private bool WithinGrab() { return (prey.transform.position + Vector3.up * 1f - TipPos()).magnitude <= ReachToGrab; }

        private void Resolve()
        {
            bool got = prey != null && !prey.isPlayerDead && Takeable(prey) && WithinGrab();
            // Near is not enough: nothing solid between where it sprang from and them.
            if (got && BlockedSay(from, prey.transform.position + Vector3.up * 1f, "the grab")) { Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            if (got)
            {
                Log("HIT player " + prey.playerClientId + "; the tug of war starts."); Stats.Count("orb_hit");
                Go(Phase.Hold);
                TrapdoorGrip.Send(NetworkObjectId, (int)prey.playerClientId, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.Start);
            }
            else { Log("MISS (the prey moved clear)."); Stats.Count("orb_miss_lunge"); Go(Phase.Retract); }
        }

        // Owner: it gets behind them and shuts its legs round them first. They can still get clear until the legs reach them (Grip).
        private void Embrace()
        {
            OrbWeb w = Web;
            if (!Takeable(prey)) { Log("MISS (the prey is already taken)."); Stats.Count("orb_miss_lunge"); Go(Phase.Retract); return; }
            if (!Reachable(w, prey)) { Log("MISS (something solid is between the sheet and the prey)."); Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            if (YankPathBlocked(w, prey)) { Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            aim = prey.transform.position;
            from = aim + RoomFor(prey);
            gripped = false;
            Go(Phase.Embrace);
            OrbCatch.SendEmbrace(this, (int)prey.playerClientId);
        }

        private bool gripped;   // owner: the legs have reached them, too late to move clear

        private void Grip()
        {
            if (!WithinGrab()) { Log("MISS (the prey moved clear)."); Stats.Count("orb_miss_lunge"); Go(Phase.Retract); return; }
            // Near is not enough, and aim is about to move onto them: check the way while it still says where the legs went out from.
            if (BlockedSay(Landing(), prey.transform.position + Vector3.up * 1f, "the grab")) { Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            // Nor under a ledge: the way down and the way up must be open where they are now, or they would be held for a yank that cannot happen.
            if (!Reachable(Web, prey) || YankPathBlocked(Web, prey)) { Stats.Count("orb_miss_blocked"); Go(Phase.Retract); return; }
            Vector3 moved = prey.transform.position - aim;
            aim += moved; from += moved;   // held where they are now, the spider on the same side
            gripped = true;
            Log("HIT player " + prey.playerClientId + "; its legs close round them."); Stats.Count("orb_hit");
        }

        // The side of them the spider takes: their back, or the first side with no wall in the way.
        private static Vector3 RoomFor(PlayerControllerB p)
        {
            Vector3 f = p.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f), chest = p.transform.position + Vector3.up * 1.4f;
            foreach (Vector3 way in new[] { -f, r, -r, f })
                if (!Blocked(chest, chest + way * 1.2f)) return way;
            return -f;
        }

        // Owner: then they go straight up to the web and it climbs back after them.
        private void Whip()
        {
            OrbWeb w = Web;
            // aim is where its legs reached them (Grip): a door or wall between there and them now means something came between.
            if (!Reachable(w, prey) || BlockedSay(Landing(), prey.transform.position + Vector3.up * 1f, "the yank") || YankPathBlocked(w, prey))
            { Log("MISS (something solid came between before the yank)."); Stats.Count("orb_yank_blocked"); Go(Phase.Retract); return; }
            Log("player " + prey.playerClientId + " is whipped up to the web.");
            Go(Phase.Retract);   // first: if the send throws, the yank is not tried again every frame
            OrbCatch.SendWhip(this, (int)prey.playerClientId, FloorUnder(w, prey.transform.position));
        }

        // Owner: the victim's game ended the tug of war (TrapdoorGrip.Apply).
        internal void GripEnded(int victim, byte how)
        {
            if (phase != Phase.Hold || prey == null || (int)prey.playerClientId != victim) return;
            if (how == TrapdoorGrip.Lost) { Log("the tug of war is lost: it wraps and hoists player " + victim + "."); Go(Phase.Wrap); }
            else { Stats.Count("orb_grip_ended"); Log("the tug of war ended (" + (how == TrapdoorGrip.Escaped ? "they broke free" : "it let go") + ")."); Go(Phase.Retract); }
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
            nextSend = Time.time + (to == Phase.Drop ? 0.1f : 1f);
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
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        internal static void OnState(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; byte ph, sq; Vector3 a, f;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out ph); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out a); reader.ReadValueSafe(out f);
                OrbWeaverAI s;
                if (!All.TryGetValue(id, out s) || s == null || s.IsOwner) return;
                if (s.seq == sq) { if (s.phase == Phase.Drop) s.followTo = a; return; }
                s.LogDropTime((Phase)ph);
                s.seq = sq; s.phase = (Phase)ph; s.phaseAt = Time.time; s.aim = s.struck = s.followTo = a; s.from = f;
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

        internal const string EmbraceName = "HungToDry.OrbEmbrace";

        // Host: every game (itself included) is told whom the legs are closing round.
        internal static void SendEmbrace(OrbWeaverAI spider, int victim)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsServer && nm.ConnectedClientsIds.Count > 1)
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider.NetworkObjectId); w.WriteValueSafe((byte)victim);
                    nm.CustomMessagingManager.SendNamedMessageToAll(EmbraceName, w);
                }
            Embrace(spider, Net.Player(victim));
        }

        internal static void OnEmbrace(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.IsServer) return;
                ulong spider; byte victim;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out victim);
                OrbWeaverAI s;
                if (OrbWeaverAI.All.TryGetValue(spider, out s)) Embrace(s, Net.Player(victim));
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "embrace message failed: " + e.Message); }
        }

        private static void Embrace(OrbWeaverAI spider, PlayerControllerB victim)
        {
            if (spider == null || victim == null) return;
            spider.Hugged = victim;
            if (GameNetworkManager.Instance != null && victim == GameNetworkManager.Instance.localPlayerController) CocoonRunner.Run(Held(spider, victim));
        }

        // Is some orb weaver's legs round this player right now? (No other spider may take them then: TrapdoorGrip.Holds.)
        internal static bool Embraced(int victim)
        {
            foreach (OrbWeaverAI s in OrbWeaverAI.All.Values)
                if (s != null && s.Now == OrbWeaverAI.Phase.Embrace && !s.isEnemyDead && s.Hugged != null && (int)s.Hugged.playerClientId == victim) return true;
            return false;
        }

        // The victim's own game: they can move while the spider reaches for them, then cannot walk while the legs are round them.
        // The cocoon takes over at the yank; a blow frees them.
        private static IEnumerator Held(OrbWeaverAI spider, PlayerControllerB me)
        {
            bool froze = false;
            float shut = Time.time + OrbHug.ReachSecs, until = Time.time + OrbHug.Secs + 2f;
            while (Time.time < until && spider != null && spider.Now == OrbWeaverAI.Phase.Embrace && !spider.isEnemyDead && !me.isPlayerDead && !Cocoon.IsCocooned(me))
            {
                if (!froze && Time.time >= shut && !me.disableMoveInput) { froze = true; me.disableMoveInput = true; }
                yield return null;
            }
            if (froze && !Cocoon.IsCocooned(me)) me.disableMoveInput = false;
        }

        internal const string WhipName = "HungToDry.OrbWhip";
        private const float WhipSecs = 0.65f;        // floor to web
        private const float WhipPromptSecs = 3f;     // whipped up: the struggle prompt comes this soon (sooner if OrbStuckSeconds is lower)

        // Host: every game (itself included) whips this player up.
        internal static void SendWhip(OrbWeaverAI spider, int victim, Vector3 floorSpot)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsServer && nm.ConnectedClientsIds.Count > 1)
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider.NetworkObjectId); w.WriteValueSafe((byte)victim); w.WriteValueSafe(floorSpot);
                    nm.CustomMessagingManager.SendNamedMessageToAll(WhipName, w);
                }
            Begin(Net.Player(victim), spider, floorSpot, true);
        }

        internal static void OnWhip(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.IsServer) return;   // only the host says so, and it has done its own
                ulong spider; byte victim; Vector3 floorSpot;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out victim); reader.ReadValueSafe(out floorSpot);
                OrbWeaverAI s;
                if (OrbWeaverAI.All.TryGetValue(spider, out s)) Begin(Net.Player(victim), s, floorSpot, true);
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "whip message failed: " + e.Message); }
        }

        // Runs on EVERY game: the victim lost the tug of war (TrapdoorGrip.Apply), or was whipped up (SendWhip).
        internal static void Begin(PlayerControllerB victim, OrbWeaverAI spider) { if (spider != null) Begin(victim, spider, spider.Aim, false); }

        private static void Begin(PlayerControllerB victim, OrbWeaverAI spider, Vector3 floorSpot, bool whip)
        {
            if (victim == null || spider == null) return;
            Cocoon.Begin(victim, null);
            CocoonState st;
            if (!Cocoon.ActiveStates.TryGetValue((int)victim.playerClientId, out st) || st == null) { Plugin.Log.LogInfo(Tag + "no wrap for player " + victim.playerClientId + " (already caught by something else?)."); return; }
            st.Catcher = "orb_weaver";
            Plugin.Log.LogInfo(Tag + "player " + victim.playerClientId + (whip ? " is being whipped up from " : " is being hoisted at ") + floorSpot.ToString("F1") + ".");
            CocoonRunner.Run(ThenRelease(Hoist(st, spider.Web, floorSpot, spider, whip), (int)victim.playerClientId));
        }

        // However the hoist ends (cut down, died, round over), the web's cocoons that were hidden for them come back.
        private static IEnumerator ThenRelease(IEnumerator hoist, int id)
        {
            try { while (hoist.MoveNext()) yield return hoist.Current; }
            finally { OrbWebCocoons.Release(id); }
        }

        private static bool Alive(int id, CocoonState st)
        {
            CocoonState now;
            return st.Player != null && !st.Player.isPlayerDead && Cocoon.ActiveStates.TryGetValue(id, out now) && now == st;
        }

        // ---- stuck on the sheet (every game keeps the entry; the struggle runs on the victim's own game) ----
        private sealed class StuckInfo { public float Since, Progress, Prompted = -1f; public bool Lower, Whip; }
        private static readonly Dictionary<int, StuckInfo> Stuck = new Dictionary<int, StuckInfo>();
        internal const string LowerRequestName = "HungToDry.OrbLowerRequest";
        internal const string LowerName = "HungToDry.OrbLower";
        private const float ClearOfHub = 2.5f;    // a cocoon sticks at least this far (flat) from the hub, where the spider rests
        private const float SheetDrop = 0.45f;     // how far under the sheet the cocoon's hip sits while it is stuck flat to it
        private const float LetGoAfter = 60f;      // a victim who never struggles is let down this long after the prompt

        private static float PromptWait(bool whip)
        {
            float wait = OrbWeaverSettings.StuckSeconds.Value;
            return whip ? Mathf.Min(wait, WhipPromptSecs) : wait;
        }

        // The victim's own game: once they have hung there StuckSeconds, show the struggle bar (the bunker spider's bar and key); a full bar asks every game to lower them.
        internal static void TickStruggle()
        {
            if (Stuck.Count == 0) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            int id = (int)me.playerClientId;
            StuckInfo sk;
            if (!Stuck.TryGetValue(id, out sk) || sk.Lower) return;
            if (Time.time - sk.Since < PromptWait(sk.Whip)) return;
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

        // Log only (Militus's victim view goes black on the web, 26 Dec): once, the camera's height against the sheet and everything between it and the body.
        private static IEnumerator LogView(DeadBodyInfo body, Transform anchor, float sheetY)
        {
            yield return new WaitForSeconds(1.5f);
            if (body == null || anchor == null || StartOfRound.Instance.spectateCamera == null) yield break;
            Vector3 cam = StartOfRound.Instance.spectateCamera.transform.position, at = body.bodyParts[6].transform.position, d = at - cam;
            Ray ray = new Ray(cam, d.normalized);
            System.Text.StringBuilder sb = new System.Text.StringBuilder("[ORBVIEW] camera " + cam.ToString("F2") + ", body " + at.ToString("F2") + ", sheet y " + sheetY.ToString("F2") + ". Colliders between:");
            foreach (RaycastHit h in Physics.RaycastAll(ray, d.magnitude, ~0, QueryTriggerInteraction.Collide)) sb.Append(" " + h.collider.name + " (layer " + h.collider.gameObject.layer + ", " + h.distance.ToString("F2") + " m);");
            sb.Append(" Drawn things whose box the sight line crosses:");
            int n = 0; float dist;
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
                if (n < 25 && r.enabled && r.bounds.IntersectRay(ray, out dist) && dist < d.magnitude) { n++; sb.Append(" " + r.name + " (" + dist.ToString("F2") + " m, size " + r.bounds.size.ToString("F1") + ");"); }
            Plugin.Log.LogInfo(sb.ToString());
        }

        // The whipped cocoon: the mesh, then held stiff with one roll, as silk winding on.
        private static void SilkOver(DeadBodyInfo body, Transform anchor, Vector3 cross, float rollSecs)
        {
            TrapdoorCatch.Wrap(body);
            if (Webbing.IsWrapped(body)) CocoonRunner.Run(WrapSpin.Free(body, anchor, cross, rollSecs, 1f, -1f, true));
        }

        // Hit, stunned or killed while wrapping or carrying: it drops the cocoon, which is let down to hang where the crew can cut it down.
        private static bool Dropped(OrbWeaverAI spider) { return spider == null || spider.LostGrip; }

        private static IEnumerator Hoist(CocoonState st, OrbWeb web, Vector3 floorSpot, OrbWeaverAI spider, bool whip)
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

            // Where on the sheet it sticks: above the victim, but never on top of the spider's own resting place at the hub.
            Vector3 sheetSpot = rim;
            if (web != null)
            {
                Vector3 off = rim - web.Hub; off.y = 0f;
                float away = off.magnitude;
                if (away < ClearOfHub) sheetSpot = OrbWeaverAI.RimAbove(web, web.Hub + (away > 0.1f ? off / away : web.Fwd) * ClearOfHub);
            }
            Vector3 stuckAt = sheetSpot + Vector3.down * SheetDrop;
            Vector3 hang = floorSpot + Vector3.up * OrbWeaverAI.HangHip;
            Vector3 cross = spider != null ? spider.CrossWay : Vector3.right;
            Vector3 from = a.position, lineTop = sheetSpot;   // lineTop: where the silk meets the sheet if they are let down now
            bool carried = true;                 // false: hit, stunned or killed on the way up
            if (whip)
            {
                if (web != null) OrbWebCocoons.KeepClear(web, id, sheetSpot, floorSpot);
                // Whipped: yanked off their feet on a taut line, straight up (the way that was checked clear), sideways only near the top.
                // Silk covers them half way. Loose until then, stiff only once it is a cocoon (never a rigid arms-out body).
                if (spider != null) spider.PlayWhipSound();
                bool wrapped = false;
                line.enabled = true;
                for (float t = 0f; t < WhipSecs && Alive(id, st) && body != null; t += Time.deltaTime)
                {
                    if (Dropped(spider)) { carried = false; break; }
                    float u = t / WhipSecs, rise = 1f - (1f - u) * (1f - u), side = OrbWeaverAI.Ease((u - 0.6f) / 0.4f);
                    a.position = new Vector3(Mathf.Lerp(from.x, stuckAt.x, side), Mathf.Lerp(from.y, stuckAt.y, rise), Mathf.Lerp(from.z, stuckAt.z, side));
                    lineTop = Vector3.Lerp(rim, sheetSpot, side);
                    line.SetPosition(0, lineTop); line.SetPosition(1, a.position);
                    if (!wrapped && u >= 0.5f) { wrapped = true; SilkOver(body, a, cross, WhipSecs * 0.5f); }
                    yield return null;
                }
                if (Alive(id, st) && body != null && !wrapped) SilkOver(body, a, cross, 0.3f);
                line.enabled = false;
            }
            else
            {
                // The wrap, as the bunker spider's (4.05 s): the body is brought to the fangs, held stiff and rolled round its length across the spider,
                // turns into the vanilla cocoon at 0.9 s, and a strand runs to it from the spinnerets. The front legs work the roll (OrbLegs.Work).
                GameObject sg = new GameObject("HungToDry_OrbWrapStrand");
                LineRenderer strand = OrbWeaverAI.SilkLine(sg);
                strand.startWidth = 0.03f; strand.endWidth = 0.05f;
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
                // second) and leaves it stuck to the underside of the web with no line (Militus, 19 Dec).
                from = a.position;
                if (web != null) OrbWebCocoons.KeepClear(web, id, sheetSpot, floorSpot);
                for (float t = 0f; t < OrbWeaverAI.HoistSecs && Alive(id, st) && body != null; t += Time.deltaTime)
                {
                    if (Dropped(spider)) { carried = false; break; }
                    Vector3 carry = spider.CarryPoint();
                    Vector3 held = Vector3.Lerp(from, carry, OrbWeaverAI.Ease(t / 0.4f));
                    float settle = OrbWeaverAI.Ease(t - (OrbWeaverAI.HoistSecs - 1f));   // over the last second
                    a.position = Vector3.Lerp(held, stuckAt, settle);
                    float pitch = Mathf.Lerp(0f, 90f, Mathf.SmoothStep(0f, 1f, t / 0.6f)) * (1f - settle);   // head up the line while it is carried, level under the sheet
                    WrapSpin.Aim(body, Mathf.Cos(pitch * Mathf.Deg2Rad) * cross + Mathf.Sin(pitch * Mathf.Deg2Rad) * Vector3.up);
                    yield return null;
                }
            }
            if (!carried) Plugin.Log.LogInfo(Tag + "the spider was hit, stunned or killed: the cocoon is let down to hang.");
            if (!Alive(id, st) || body == null) { Abandon(body, go, lg); yield break; }

            if (carried)
            {
                // a blow this soon after they stick still lets them down: a whip is over long before the spider is back up
                float blowWindow = whip ? OrbWeaverAI.RetractSecs : 1f;
                StuckInfo sk = new StuckInfo { Since = Time.time, Whip = whip };
                a.position = stuckAt;
                WrapSpin.Aim(body, cross);
                if (Plugin.DebugLogging.Value && GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController) CocoonRunner.Run(LogView(body, a, sheetSpot.y));
                Stuck[id] = sk; st.OrbStuck = true;   // the 'never hung up' safety release waits while they are stuck on the sheet
                Plugin.Log.LogInfo(Tag + "player " + id + " is stuck to the sheet at " + stuckAt.ToString("F1") + " (struggle prompt in " + PromptWait(whip).ToString("0") + " s).");
                while (Alive(id, st) && body != null && body.attachedTo == a && !sk.Lower)
                {
                    // a blow just as it leaves them there can reach a game a moment after its own carry ended
                    if (Time.time - sk.Since < blowWindow && Dropped(spider)) sk.Lower = true;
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
                line.SetPosition(0, Vector3.Lerp(lineTop, rim, u)); line.SetPosition(1, a.position);   // the silk's top slides over the sheet to above the hang spot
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
