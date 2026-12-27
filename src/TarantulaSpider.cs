// The burrowing tarantula (Militus, 6 Dec 2026): it takes the trapdoor spider's place. Outdoor bunker spiders then only stalk or
// wait in trees.
// It is an enemy type of its own (its own name, scan text, bestiary entry and spawning), made from a copy of the game's bunker
// spider, so the trapdoor behaviour (burrow, lid, trip-lines, grab, drag under, wrap, bury) and its host/joiner sync carry over
// as they are. It wears its own model and eight legs (TarantulaModel, TarantulaLegs); the bunker spider's own body is not drawn.
// The copy is always made and registered, on every game, so the host's and a joiner's lists of network objects match whatever
// their settings say; TarantulaReplacesTrapdoor only decides whether it is used.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TarantulaSpider
    {
        internal const string PrefabName = "HungToDryTarantula";
        internal const string DisplayName = "Tarantula Wolf Spider";   // Militus, 7 Dec
        private const string OldName = "Old Tarantula";
        // its burrow against the trapdoor spider's: at 4.7 m across the feet it is 1.5 times the 70 % trapdoor spider's (3.1 m), and it grows with the spider
        internal static float BurrowScale { get { return 1.5f * TarantulaModel.FeetAcross / 4.7f; } }
        private static EnemyType type;
        private static bool tried;
        internal static EnemyType Type { get { return type; } }

        // Tarantulas (the creature of TarantulaAI), not bunker spiders, are the moon's trapdoor spiders. The copy of the bunker
        // spider made here is the old tarantula: still made, so the lists of network objects do not change, but never placed.
        internal static bool Replaces { get { return TarantulaEntity.Type != null && TarantulaEntity.Type.enemyPrefab != null && Plugin.TarantulaReplacesTrapdoor.Value; } }

        internal static bool Is(EnemyAI e) { return e != null && type != null && e.enemyType == type; }

        // From GameNetworkManager.Start (before LethalLib adds its network prefabs to the game's list there).
        internal static void Make()
        {
            if (tried) return;
            tried = true;
            try
            {
                NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : UnityEngine.Object.FindObjectOfType<NetworkManager>();
                GameObject src = null;
                if (nm != null && nm.NetworkConfig != null && nm.NetworkConfig.Prefabs != null)
                    foreach (NetworkPrefab p in nm.NetworkConfig.Prefabs.Prefabs)
                        if (p != null && p.Prefab != null && p.Prefab.name == "SandSpider" && p.Prefab.GetComponent<SandSpiderAI>() != null) { src = p.Prefab; break; }
                if (src == null) { Plugin.Log.LogWarning("Tarantula: the game's bunker spider was not found among its network objects; trapdoor spiders stay bunker spiders."); return; }

                GameObject clone = LethalLib.Modules.NetworkPrefabs.CloneNetworkPrefab(src, PrefabName);
                SandSpiderAI s = clone.GetComponent<SandSpiderAI>();
                EnemyType t = UnityEngine.Object.Instantiate(s.enemyType);
                t.name = PrefabName;
                t.enemyName = OldName;
                t.enemyPrefab = clone;
                t.isOutsideEnemy = true;
                t.MaxCount = 4;
                s.enemyType = t;
                clone.AddComponent<TarantulaLook>();

                foreach (ScanNodeProperties sn in clone.GetComponentsInChildren<ScanNodeProperties>(true))
                { sn.headerText = DisplayName; sn.subText = ""; }

                // its collision box fits its own, bigger body (the game's is sized for the bunker spider)
                if (s.meshContainer != null)
                {
                    BoxCollider box = s.meshContainer.GetComponent<BoxCollider>();
                    float k = TarantulaModel.WearScale;
                    if (box != null) { box.center = new Vector3(0f, 0.36f * k, -0.1f * k); box.size = new Vector3(0.7f, 0.6f, 1.45f) * k; }
                }

                TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
                info.creatureName = OldName;
                info.displayText = OldName + "\n\n";
                info.clearPreviousText = true; info.maxCharactersToType = 35;
                // weight 0: it never spawns by itself. The guaranteed trapdoor spiders (TrapdoorMinimumPerMoon) are tarantulas.
                LethalLib.Modules.Enemies.RegisterEnemy(t, 0, LethalLib.Modules.Levels.LevelTypes.All, LethalLib.Modules.Enemies.SpawnType.Outside, info);
                type = t;
                Plugin.Log.LogInfo("Tarantula: made from a copy of the bunker spider and registered (" + (Plugin.TarantulaReplacesTrapdoor.Value ? "it replaces the trapdoor spider" : "not used: TarantulaReplacesTrapdoor is off") + ").");
            }
            catch (Exception e) { type = null; Plugin.Log.LogError("[HTD-E084] Tarantula: could not be made, trapdoor spiders stay bunker spiders: " + e); }
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), "Start")]
    internal static class TarantulaMakePatch
    {
        private static void Prefix()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("evaisa.lethallib")) return;
            TarantulaSpider.Make();
        }
    }

    // The spider that is seen (the mesh container) finds its own way behind the unseen body: the game aims it 2 m ahead of the body and
    // works out a route there from where the seen spider is. When that route fails the game drops the seen spider onto the nearest
    // walkable ground within 5 m, which round the ship's platform and its stairs is the ground UNDERNEATH; it then wanders there, metres
    // from its body, until it is put back in one go: the short teleports Militus saw (7 Dec 2026; ten in two minutes of patrolling).
    // A tarantula outdoors goes straight for its body instead. The body is on a real route and never far ahead (it waits, WaitFor).
    [HarmonyPatch(typeof(SandSpiderAI), "CalculateSpiderPathToPosition")]
    internal static class TarantulaFollowBodyPatch
    {
        private static bool Prefix(SandSpiderAI __instance)
        {
            SandSpiderAI s = __instance;
            try
            {
                if (!TarantulaSpider.Is(s) || !s.IsOwner || s.meshContainer == null || !Cocoon.SpiderOutdoors(s)) return true;
                Vector3 body = s.transform.position, at = s.meshContainerPosition;
                s.meshContainerTarget = body;
                if (!s.overrideSpiderLookRotation)
                {
                    Vector3 d = body - at; d.y = 0f;
                    if (d.magnitude < 0.5f && s.agent != null) { d = s.agent.desiredVelocity; d.y = 0f; }
                    if (d.sqrMagnitude > 0.01f) s.meshContainerTargetRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                }
                return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }
    }

    // The same every frame, just before the game moves the seen spider: a bunker spider's own habits (going to a wall to sit on, a
    // floor spot under it) also aim the seen spider somewhere of their own, and it stood there while its body walked on until it was put
    // back in one go (seen in Militus's test, twice at one spot, after the route fix above). A tarantula has no wall to go to.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.LateUpdate))]
    internal static class TarantulaFollowBodyFramePatch
    {
        private static void Prefix(SandSpiderAI __instance)
        {
            SandSpiderAI s = __instance;
            try
            {
                if (!TarantulaSpider.Is(s) || !s.IsOwner || s.isEnemyDead || s.meshContainer == null || !Cocoon.SpiderOutdoors(s)) return;
                if (Trapdoor.DepthOf(s) > 0.05f || TarantulaHunt.Pouncing(s) || TarantulaHunt.Telling(s) || TrapdoorGrip.Gripping(s)) return;
                s.meshContainerTarget = s.transform.position;
                s.lookingForWallPosition = false; s.reachedWallPosition = false;
                Vector3 e = s.meshContainerTargetRotation.eulerAngles;
                if (Mathf.Abs(Mathf.DeltaAngle(e.x, 0f)) > 1f || Mathf.Abs(Mathf.DeltaAngle(e.z, 0f)) > 1f) s.meshContainerTargetRotation = Quaternion.Euler(0f, e.y, 0f);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }

    // On a tarantula: hides the bunker spider's own body and wears the tarantula model and legs on the part of the spider that
    // moves and turns (its mesh container), so it follows the spider everywhere the trapdoor code takes it, the burrow included.
    public class TarantulaLook : MonoBehaviour
    {
        private SandSpiderAI s;
        private GameObject model;
        private TarantulaLegs legs;
        private bool laid;

        private void Awake()
        {
            // LethalLib's copy of the prefab is marked 'hide and don't save', and a spawned spider inherits that: Unity then leaves it out
            // of FindObjectsOfType, which this mod (and the game) use to find the spiders. A spawned tarantula is an ordinary object.
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.None;
        }

        private void Start()
        {
            s = GetComponent<SandSpiderAI>();
            if (s == null || s.meshContainer == null) { enabled = false; return; }
            s.enemyHP = TarantulaHunt.FullHP;       // every game sets it, so a hit takes the same health everywhere
            HideOwnBody();
            try { model = TarantulaModel.WearOn(s.meshContainer); }
            catch (Exception e) { Plugin.Log.LogWarning("Tarantula: no model (" + e.Message + ")"); }
            try { if (model != null) { legs = new TarantulaLegs(model.transform); if (!legs.Ready) Plugin.Log.LogWarning("Tarantula: the model's legs were not all found."); } }
            catch (Exception e) { legs = null; Plugin.Log.LogWarning("Tarantula: no walking legs (" + e.Message + ")"); }
            Plugin.Log.LogInfo("Tarantula: appeared at " + transform.position.ToString("F1") + " (model=" + (model != null) + ", legs=" + (legs != null && legs.Ready) + ")." + " hp=" + s.enemyHP);
        }

        // The bunker spider's leg targets each tarantula leg follows while the trapdoor moves the legs (in or under its burrow, holding
        // someone): leg I the front pair (they grab), II the second pair (they grab too), III the middle pair (they brace), IV the back
        // pair (they claw down). The tall and side pairs have no tarantula leg. legTargets order (rig dump): 0 FrontL, 1 FrontR,
        // 2 SecondL, 3 SecondR, 4 TallR, 5 TallL, 6 SideR, 7 SideL, 8 MiddleR, 9 MiddleL, 10 BackR, 11 BackL.
        private static readonly int[] FromTarget = { 0, 2, 9, 11, 1, 3, 8, 10 };   // tarantula foot index (left legs I-IV, then right) -> legTargets index
        private float followW;
        private int shownLayer = -1;

        // Sitting in the mouth of its open burrow: the model is held there (the spider itself is sunk at the burrow's spot, as in the
        // lidded burrow), tilted the way the mouth faces. Worked out from where the game put the spider and how deep it is, not from
        // the mesh container's place this frame, so it does not matter whether the trapdoor code has sunk the container yet.
        // The body and the ground (Militus, 7 Dec 2026: "because of its size it seems to clip through walls and the floor pretty easily").
        // The game moves a bunker spider's body in straight lines between the corners of its path, a path made for something half a metre
        // wide: between two corners the body cuts through any rise in the ground, and at a corner it passes a wall at arm's length. So in
        // every game the worn model is set on the ground that is really under it (height, and tilted to the slope from five rays), and
        // pushed clear of walls that are nearer than its body is wide (eight rays round it). Only the model moves; the spider's place in
        // the game, its path and what the other games are told stay as they were.
        internal static bool FeetCarry = true;       // the body's height and lean come from its feet (false: from the five rays under it, as before)
        private float statAt, statJump, statPush, statTravel; private Vector3 statLast; private bool statHas;
        private float gLog; private float gW, gY, gPitch, gRoll; private Vector3 gPush; private Vector3 gPos; private Quaternion gRot = Quaternion.identity;
        private void Ground()
        {
            float dt = Time.deltaTime, K = TarantulaHunt.K;
            bool on = Trapdoor.DepthOf(s) < 0.05f && !TarantulaHunt.Pouncing(s) && !TrapdoorGrip.Gripping(s);
            // at its own mound it stands inside it (the mouth is over the burrow's spot): the mound is not ground to stand on or a wall to shy from
            TrapdoorBurrow.B home;
            if (on && TrapdoorBurrow.OpenOf(s, out home)) { Vector3 hd = s.meshContainerPosition - home.Root.transform.position; hd.y = 0f; if (hd.magnitude < 6f) on = false; }
            gW = Mathf.MoveTowards(gW, on ? 1f : 0f, dt * 5f);
            Transform par = s.meshContainer;
            if (gW > 0f)
            {
                int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault & ~LegGround.TreeLayerMask;   // trees are not ground and do not push the body aside
                Vector3 P = s.meshContainerPosition;
                Vector3 fwd = par.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float a = 1.0f * K, b = 0.75f * K;
                float hc = GroundAt(P, mask), hf = GroundAt(P + fwd * a, mask), hb = GroundAt(P - fwd * a, mask), hr = GroundAt(P + right * b, mask), hl = GroundAt(P - right * b, mask);
                float top = Mathf.Max(hc, Mathf.Max(Mathf.Max(hf, hb), Mathf.Max(hr, hl))), avg = (hc + hf + hb + hr + hl) / 5f;
                float wantY = Mathf.Clamp(0.4f * top + 0.6f * avg - P.y, -1.5f, 1.5f);   // (mostly the average: a root or a kerb under one ray is not a hill)
                float wantPitch = Mathf.Clamp(Mathf.Atan2(hf - hb, 2f * a) * Mathf.Rad2Deg, -14f, 14f), wantRoll = Mathf.Clamp(Mathf.Atan2(hr - hl, 2f * b) * Mathf.Rad2Deg, -14f, 14f);
                // Carried on its feet: where the feet have found ground, the body's height and lean come from the plane through them
                // (in his test the feet landed 1 to 2 m above its base beside Vow's banks while the body lifted 0.2 m at most).
                float fh, fa, fr;
                if (FeetCarry && TarantulaLegs.TerrainFeel && legs != null && legs.Ready && legs.FeetPlane(P, fwd, right, null, out fh, out fa, out fr))
                {
                    wantY = Mathf.Clamp(fh, -1f, 1f);   // (no further than its feet can still reach the ground from: past that they lose it and the height runs away)
                    wantPitch = Mathf.Clamp(Mathf.Atan(fa) * Mathf.Rad2Deg, -15f, 15f); wantRoll = Mathf.Clamp(Mathf.Atan(fr) * Mathf.Rad2Deg, -15f, 15f);
                }
                // walls: rays out from the middle of the body at its own height; anything nearer than the body is wide pushes it away
                Vector3 C = new Vector3(P.x, P.y + wantY + 0.55f * K, P.z), push = Vector3.zero;
                float R = 0.85f * K;   // (was 1.15: it shoved the body about by a metre beside railings and trunks, which read as short teleports)
                for (int i = 0; i < 8; i++)
                {
                    float an = i * Mathf.PI / 4f;
                    Vector3 d = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                    RaycastHit h;
                    if (Physics.Raycast(C, d, out h, R, mask, QueryTriggerInteraction.Ignore) && h.normal.y < 0.6f) push -= d * (R - h.distance);
                }
                push = Vector3.ClampMagnitude(push, 0.6f);
                // gently: stairs and roots change the rays from one frame to the next, and the legs follow every move of the body
                if (Mathf.Abs(wantPitch) < 4f) wantPitch = 0f; if (Mathf.Abs(wantRoll) < 4f) wantRoll = 0f;
                float q = Mathf.Clamp01(dt * 4f);
                gY = Mathf.Lerp(gY, wantY, q); gPitch = Mathf.Lerp(gPitch, wantPitch, Mathf.Clamp01(dt * 2.5f)); gRoll = Mathf.Lerp(gRoll, wantRoll, Mathf.Clamp01(dt * 2.5f));
                gPush = Vector3.Lerp(gPush, push, Mathf.Clamp01(dt * 2f));
                if (Time.time >= gLog && (Mathf.Abs(hc - P.y) > 0.15f || push.sqrMagnitude > 0.01f || Mathf.Abs(wantPitch) > 5f || Mathf.Abs(wantRoll) > 5f))
                {
                    gLog = Time.time + 0.5f;
                    Plugin.Dbg("Tarantula ground fit: the game's path has the body " + (P.y - hc).ToString("0.00") + " m from the ground under it (highest ground under the body " + (top - P.y).ToString("0.00")
                        + "); lifted " + gY.ToString("0.00") + " m, pitch " + gPitch.ToString("0") + ", roll " + gRoll.ToString("0") + " deg, pushed off walls " + gPush.magnitude.ToString("0.00") + " m.");
                }
            }
            float k = Mathf.Max(0.001f, par.lossyScale.x);
            gPos = Quaternion.Inverse(par.rotation) * ((gPush + Vector3.up * gY) * gW) / k;
            // test read-out (debug logging on): how the legs and the body are doing, every 2 s
            if (Plugin.DebugLogging.Value)
            {
                Vector3 now = s.meshContainerPosition; float step = statHas ? new Vector2(now.x - statLast.x, now.z - statLast.z).magnitude : 0f;
                statLast = now; statHas = true; statJump = Mathf.Max(statJump, step); statPush = Mathf.Max(statPush, gPush.magnitude); statTravel += step;
                if (Time.time >= statAt)
                {
                    if (legs != null && statAt > 0f && sitW <= 0f)
                        Plugin.Log.LogInfo("Tarantula legs (2 s) at " + now.ToString("F0") + ": walked " + statTravel.ToString("0.0") + " m, steps asked " + legs.Stat.Tried + ", taken " + legs.Stat.Steps + ", at a wall " + legs.Stat.Braced
                            + ", highest landing " + legs.Stat.High.ToString("0.00") + " m above its base; body: biggest move in one frame " + statJump.ToString("0.00") + " m, biggest wall push " + statPush.ToString("0.00") + " m, lift " + gY.ToString("0.00") + ", pitch " + gPitch.ToString("0") + ", roll " + gRoll.ToString("0") + ".");
                    statAt = Time.time + 2f; statJump = 0f; statPush = 0f; statTravel = 0f;
                    if (legs != null) { legs.Stat.Tried = 0; legs.Stat.Steps = 0; legs.Stat.Braced = 0; legs.Stat.High = -9f; }
                }
            }
            gRot = Quaternion.Euler(-gPitch * gW, 0f, gRoll * gW);
            model.transform.localPosition = gPos; model.transform.localRotation = gRot;
        }
        // The ground's height under a point near the spider (its own height there if no ground is found, or only something far above or below).
        private static float GroundAt(Vector3 p, int mask)
        {
            RaycastHit h;
            // (looked for from one step up and only on ground it could stand on, like the feet: from 1.6 m up the rays came down on pipes,
            // rocks and rails beside it and the body leaned 20 degrees on level ground, which lifted the feet on that side a metre)
            if (Physics.Raycast(new Vector3(p.x, p.y + 0.8f, p.z), Vector3.down, out h, 2.4f, mask, QueryTriggerInteraction.Ignore) && h.normal.y >= 0.7f) return h.point.y;
            return p.y;
        }

        private float sitW; private bool sitPosed; private TrapdoorBurrow.B sitB;
        internal static float SitBack = 0f, SitUp = 0f;   // fine-tuning from the tests (metres along the mouth's axis and up)
        private void Sit()
        {
            TrapdoorBurrow.B b; bool sit = false;
            try { sit = TarantulaSit.Sitting(s, out b); if (sit) sitB = b; } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            if (sitB != null && sitB.Root == null) { sitB = null; sit = false; }
            sitW = Mathf.MoveTowards(sitW, sit ? 1f : 0f, Time.deltaTime * (sit ? 1.2f : 3f));
            if (sitW <= 0f || sitB == null)
            {
                if (sitPosed) { sitPosed = false; model.transform.localPosition = gPos; model.transform.localRotation = gRot; }
                return;
            }
            sitPosed = true;
            Transform par = s.meshContainer;
            Quaternion rot = Quaternion.LookRotation(sitB.MouthA, Vector3.up);
            Vector3 bodyJ; TarantulaModel.JointOf("body", out bodyJ);
            Vector3 origin = sitB.Sit - sitB.MouthA * SitBack + Vector3.up * SitUp - rot * (bodyJ * TarantulaModel.WearScale);
            Vector3 parentAt = s.meshContainerPosition - Vector3.up * Trapdoor.DepthOf(s);
            float k = Mathf.Max(0.001f, par.lossyScale.x);
            float w = Mathf.SmoothStep(0f, 1f, sitW);
            model.transform.localPosition = Vector3.Lerp(gPos, Quaternion.Inverse(par.rotation) * (origin - parentAt) / k, w);
            model.transform.localRotation = Quaternion.Slerp(gRot, Quaternion.Inverse(par.rotation) * rot, w);
        }

        private void Follow()
        {
            bool grip = false; float depth = 0f;
            try { grip = TrapdoorGrip.Gripping(s); depth = Trapdoor.DepthOf(s); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            if (sitW > 0.3f && sitB != null && !grip)
            {
                // sitting in the mouth: the two front pairs of legs rest over the rim to either side, the back pairs are drawn in
                followW = Mathf.MoveTowards(followW, 1f, Time.deltaTime * 4f);
                legs.FollowW = followW;
                Quaternion rot = Quaternion.LookRotation(sitB.MouthA, Vector3.up);
                Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 tucked = legs.Tucked(i);
                    int pair = i % 4;
                    if (pair > 1) { legs.FollowFeet[i] = model.transform.TransformPoint(tucked); continue; }
                    float a = (pair == 0 ? -30f : 15f) * Mathf.Deg2Rad;
                    legs.FollowFeet[i] = sitB.MouthC + (right * (tucked.x < 0f ? -1f : 1f) * Mathf.Cos(a) + up * Mathf.Sin(a)) * (sitB.MouthR + 0.25f) + sitB.MouthA * 0.2f;
                }
                return;
            }
            // holding someone, or near the top of its burrow (coming out, the peek): the feet go where the trapdoor puts the bunker
            // spider's legs. Deeper down: tucked in round its body (on the ground's level they would reach up out of the hole).
            bool follow = grip || (depth > 0.05f && depth < FollowDepth);
            bool tuck = !follow && depth > 0.05f;
            followW = Mathf.MoveTowards(followW, follow || tuck ? 1f : 0f, Time.deltaTime * 4f);
            legs.FollowW = followW;
            if (followW <= 0f) return;
            if (tuck || s.legTargets == null || s.legTargets.Length < 12)
            {
                for (int i = 0; i < 8; i++) legs.FollowFeet[i] = model.transform.TransformPoint(legs.Tucked(i));
                return;
            }
            for (int i = 0; i < 8; i++) { Transform t = s.legTargets[FromTarget[i]]; if (t != null) legs.FollowFeet[i] = t.position; }
        }
        internal static float FollowDepth = 1.2f;

        private void HideOwnBody()
        {
            if (s.spiderNormalMesh != null) s.spiderNormalMesh.forceRenderingOff = true;
            if (s.spiderSafeModeMesh != null) s.spiderSafeModeMesh.forceRenderingOff = true;
            // the bunker spider's two fangs are separate meshes on its head bone ("RightFang", "LeftFang"); left on, they float over the face
            if (ownFangs == null)
            {
                var found = new System.Collections.Generic.List<Renderer>();
                foreach (MeshRenderer r in s.GetComponentsInChildren<MeshRenderer>(true))
                    if (r != null && (r.gameObject.name == "RightFang" || r.gameObject.name == "LeftFang")) found.Add(r);
                ownFangs = found.ToArray();
            }
            foreach (Renderer r in ownFangs) if (r != null) r.forceRenderingOff = true;
        }
        private Renderer[] ownFangs;

        internal static bool HideInBurrow;   // test hook (Tune nospider 1): not drawn for the player it holds buried, so the burrow walls show
        private bool notDrawn;
        private void HideWhileHolding()
        {
            // everyone above ground has a sunk spider hidden already (Trapdoor.SetHidden); the buried player is the one who sees it
            bool hide = HideInBurrow && Cocoon.LocalBuriedBy(s);
            if (hide == notDrawn) return;
            notDrawn = hide;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) if (r != null) r.forceRenderingOff = hide;
            Plugin.Log.LogInfo("[TAIHIDE] tarantula model " + (hide ? "not drawn (it holds you buried)" : "drawn again"));
        }

        private void LateUpdate()
        {
            if (s == null || model == null) return;
            HideWhileHolding();
            // The game shows and hides an enemy by moving its own meshes between the layers 19 (drawn) and 23 (not drawn): EnemyAI.Start
            // puts them on 23 for a player who is in the ship with the doors shut, and they come back when the doors open. The worn model
            // is not in the game's lists, so it follows the bunker spider's own mesh; left alone it stayed on whichever layer that mesh had
            // when the model was made, and a joiner who was aboard at the landing never saw the tarantula at all (found 7 Dec 2026).
            int wantLayer = s.spiderNormalMesh != null ? s.spiderNormalMesh.gameObject.layer : 19;
            if (wantLayer != shownLayer)
            {
                shownLayer = wantLayer;
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) if (r != null) r.gameObject.layer = wantLayer;
            }
            if (s.isEnemyDead)
            {
                if (!laid)
                {
                    laid = true;   // dead: on its back
                    if (legs != null) legs.Rest();
                    model.transform.localPosition = new Vector3(0f, 0.45f * TarantulaModel.WearScale, 0f);
                    model.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                }
                return;
            }
            if (legs != null)
            {
                try { TarantulaHuntNet.Show(s); Ground(); Sit(); Follow(); legs.AirW = Mathf.MoveTowards(legs.AirW, TarantulaHunt.Pouncing(s) ? 1f : 0f, Time.deltaTime * 8f); legs.TellW = Mathf.MoveTowards(legs.TellW, TarantulaHunt.Telling(s) ? 1f : 0f, Time.deltaTime * 6f); legs.Tick(); }
                catch (Exception e) { legs = null; Plugin.Log.LogWarning("Tarantula: the legs stopped (" + e.Message + ")"); }
            }
        }
    }

    // The tarantula's night (Militus, 7 Dec 2026): by day it stays in its burrow and catches what strays onto its trip-lines; from
    // TarantulaHuntHour (6 PM) it comes out and hunts. It runs a player down, pounces when it is close enough and pins them at once (no
    // tug of war), then the usual follows: it wraps them, drags them back to its burrow and pulls them under.
    // All of this runs in the spider's owner's game, from the trapdoor's own state machine (Trapdoor.Mode.Hunting); the other games
    // follow its position, and the catch goes through the trapdoor grip messages they already know.
    internal static class TarantulaHunt
    {
        internal const float HuntSpeed = 6.5f;       // running a player down (a walking player is slower, a sprinting one faster)
        internal const float RoamSpeed = 3.5f;       // nobody about: it wanders round its burrow
        internal const float SeeRange = 70f;         // how far away it picks a player to hunt
        // (the leap's distances were set for a spider 4.7 m across the feet; they grow with it. At 6 m it shoved the player as it landed
        // and a 2.3 m pin just missed someone standing still.)
        internal static float K { get { return TarantulaModel.FeetAcross / 4.7f; } }
        internal static float PounceRange { get { return 6f * K; } }       // close enough: it leaps
        internal const float PounceTime = 0.4f;      // seconds in the air
        internal const float PounceHigh = 1.3f;      // how high the leap goes
        internal static float PinRange { get { return 2.3f * K; } }        // it lands this close to them: pinned
        internal const float TellTime = 0.5f;        // it rears up this long before it leaps (Militus, 7 Dec 2026): time to sidestep
        // Tiring (Militus, 14 Dec 2026): after LeapLimit leaps (each pounce, hit or miss) it is worn out. For TiredFor seconds it will not
        // pounce, and it walks slowly with its body sagging low. The count also lapses if it has not leapt for LeapForget seconds.
        internal const int LeapLimit = 3;
        internal static bool TestMiss;               // test only: every leap lands as a miss
        internal const float TiredFor = 20f, LeapForget = 60f;
        internal const float TiredSlow = 0.45f;      // share of its normal speed while tired
        internal const float TiredCrouch = 0.12f;    // how far the body sags (model units) at full
        internal const float TiredSmooth = 2.5f;     // how fast the sag sets and lifts
        internal const float MissRecover = 2.5f;     // a miss: it gathers itself this long before it moves again
        // The ship (Militus, 7 Dec 2026): safe only with the doors shut. With them open it never walks aboard, but from the ramp it
        // reaches in for whoever is within ShipReach of the doorway, pins them and drags them out.
        internal const float ShipReach = 5f;
        internal const float RoamRadius = 30f;
        internal const float CarryHomeMax = 250f;
        // Eyeshine (Militus agreed, 7 Dec 2026): a lit torch pointed at it at night dazzles it. It stops, backs away and will not pounce.
        // It only holds for so long: after DazzleMax seconds in the beam it has had enough and comes on regardless for BoldFor seconds.
        internal const float DazzleForget = 4f, DazzleMax = 6f, BoldFor = 10f, DazzleRange = 25f, BackOffSpeed = 2.5f;

        // Is a lit torch on it? The beam is the torch's own light: within its range (and DazzleRange), inside its cone, nothing in the way.
        // A better torch reaches further and has its own cone, so it works from further off with nothing special done for it.
        internal static bool InTorchBeam(SandSpiderAI s, out PlayerControllerB by)
        {
            return InTorchBeam((s.meshContainer != null ? s.meshContainer.position : s.transform.position) + Vector3.up * 0.6f, out by);
        }

        internal static bool InTorchBeam(Vector3 eyes, out PlayerControllerB by)
        {
            by = null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory) continue;
                FlashlightItem torch = null;
                if (p.ItemSlots != null) foreach (GrabbableObject g in p.ItemSlots) { FlashlightItem f = g as FlashlightItem; if (f != null && f.isBeingUsed && f.flashlightBulb != null) { torch = f; break; } }
                if (torch == null) { FlashlightItem f = p.ItemOnlySlot as FlashlightItem; if (f != null && f.isBeingUsed && f.flashlightBulb != null) torch = f; }   // the utility slot (slot 50), where a torch usually goes
                if (torch == null) continue;
                // The beam goes the way the player looks, in the hand or on the helmet. (Not the bulb's own forward: in the test the held
                // torch's bulb pointed 40 to 50 degrees down from where the player was looking.)
                Transform from = p.gameplayCamera != null ? p.gameplayCamera.transform : p.transform;
                Vector3 to = eyes - from.position; float d = to.magnitude;
                if (d > Mathf.Min(torch.flashlightBulb.range, DazzleRange) || d < 0.01f) continue;
                if (Vector3.Angle(from.forward, to) > Mathf.Max(8f, torch.flashlightBulb.spotAngle * 0.5f)) continue;
                if (Physics.Linecast(from.position, eyes, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                by = p; return true;
            }
            return false;
        }    // it drags a catch back to its burrow from this far

        // 6 PM on the game's clock. The clock shows normalizedTimeOfDay * 60 * numberOfHours + 360 minutes (HUDManager.SetClock).
        internal static bool Night()
        {
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) return false;
            int hour = Hard.TarantulaHuntHour;
            if (hour >= 24) return false;
            return t.normalizedTimeOfDay * 60f * t.numberOfHours + 360f >= hour * 60f;
        }

        // Wounded (Militus, 7 Dec 2026): hurt badly enough it gives up, drops a catch it is carrying (they stay wrapped where they
        // fall) and makes for its burrow. It stays down RetreatFor seconds and mends there, one health every HealEvery seconds.
        // Its trip-lines still work while it is down.
        internal const int RetreatAtHP = 4, FullHP = 10;     // (5 and 2 until 13 Dec 2026: Militus "lets make it 10"; the retreat keeps the same 2/5 share, which is my default for him to change)
        internal const float RetreatFor = 60f, HealEvery = 20f;
        // How long it stays down (Militus, 13 Dec 2026: "depend on the time of day, if its closer to the ship leaving it could come back out
        // sooner"). Early in the day it stays until it has mended in full (the missing health x HealEvery); as the ship's leaving time nears
        // the stay is cut: stay = lerp(full, RetreatMin, d^RetreatCurve), d = how far through the day it is (normalizedTimeOfDay, 0 at
        // dawn, 1 when the ship leaves). With the curve at 2 it still stays nearly the whole time until late afternoon, is about
        // 56 % at 6 PM and down to RetreatMin (10 s) at departure. Without a clock it stays RetreatFor, as before.
        internal static float RetreatMin = 10f, RetreatCurve = 2f;
        internal static float DayOverride = -1f;     // TEST ONLY (Tune dayat): a day fraction 0..1 used in place of the clock for the stay; -1 = the real clock
        internal static float StayDown(int hp)
        {
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null && DayOverride < 0f) return RetreatFor;
            float full = Mathf.Max(RetreatMin, (FullHP - hp) * HealEvery);
            return Mathf.Lerp(full, RetreatMin, Mathf.Pow(Mathf.Clamp01(DayOverride >= 0f ? DayOverride : t.normalizedTimeOfDay), RetreatCurve));
        }

        // the day fraction StayDown used, for the log
        private static string DayText()
        {
            if (DayOverride >= 0f) return DayOverride.ToString("0.00") + " (test)";
            if (TimeOfDay.Instance != null) return TimeOfDay.Instance.normalizedTimeOfDay.ToString("0.00");
            return "?";
        }

        // Owner, every frame.
        internal static void Wounded(SandSpiderAI s, Trapdoor.TD td)
        {
            if (!TarantulaSpider.Is(s) || s.isEnemyDead || s.enemyHP > RetreatAtHP || Time.time < td.RetreatUntil) return;
            if (td.M != Trapdoor.Mode.Hunting && td.M != Trapdoor.Mode.Surfaced && td.M != Trapdoor.Mode.Returning && td.M != Trapdoor.Mode.Walk) return;   // (in or at its burrow already)
            float stay = StayDown(s.enemyHP);
            td.RetreatUntil = Time.time + stay; td.CoolUntil = Mathf.Max(td.CoolUntil, td.RetreatUntil);
            // The mending is spread over the stay: it heals the health it can in that time, but at least enough to come out ABOVE the
            // retreat line (else a short stay at the end of the day ended with the same health, it was wounded again at once, and the
            // heal timer started over every time: tester 13 Dec, 90 s at 4 health, 9 retreats). Full stay = one health per HealEvery as before.
            td.HealTick = HealTickFor(s.enemyHP, stay);
            td.NextHeal = Time.time + td.HealTick;
            td.TellAt = -1f; td.PounceAt = -1f; td.Target = null; td.LowHold = false;
            DeadBodyInfo held = s.currentlyHeldBody;
            if (held != null)
                foreach (System.Collections.Generic.KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                    if (kv.Value != null && kv.Value.Player != null && kv.Value.Player.deadBody == held) { kv.Value.NoRegrab = true; CocoonNet.RequestDrop(kv.Key, 255); break; }
            td.M = Trapdoor.Mode.Walk; td.Since = Time.time; td.HasNode = td.HasHome; if (td.HasHome) td.Node = td.Home;
            s.targetPlayer = null; if (s.currentBehaviourStateIndex != 0) s.SwitchToBehaviourState(0);
            Plugin.Log.LogInfo("Tarantula: wounded (" + s.enemyHP + " health left, day " + DayText() + ", stays down " + stay.ToString("0") + " s), it " + (held != null ? "drops its catch and " : "") + "retreats to its burrow.");
        }

        // Seconds between one health and the next over a stay of this long.
        internal static float HealTickFor(int hp, float stay)
        {
            int missing = FullHP - hp, heals = Mathf.Clamp(Mathf.Max(Mathf.RoundToInt(missing * Mathf.Min(1f, stay / Mathf.Max(0.1f, missing * HealEvery))), RetreatAtHP + 1 - hp), 1, Mathf.Max(1, missing));
            return stay * 0.9f / heals;
        }

        // Owner, every frame while it waits in its burrow: it mends.
        internal static void Heal(SandSpiderAI s, Trapdoor.TD td)
        {
            if (!TarantulaSpider.Is(s) || s.isEnemyDead || s.enemyHP >= FullHP || Time.time < td.NextHeal) return;
            td.NextHeal = Time.time + td.HealTick; s.enemyHP++;
            Plugin.Log.LogInfo("Tarantula: mending in its burrow (" + s.enemyHP + " of " + FullHP + " health).");
        }

        // TEST ONLY (set from the test kit, never saved): the tarantulas leave their burrows and patrol the moon's AI nodes, hunting nobody.
        internal static bool TestPatrol; internal static float TestPatrolSpeed = RoamSpeed;

        // Owner, every frame while it waits in its burrow: night has come, it climbs out.
        internal static bool ComesOut(SandSpiderAI s, Trapdoor.TD td)
        {
            if (!TarantulaSpider.Is(s) || !(Night() || TestPatrol) || Time.time < td.CoolUntil) return false;
            td.M = Trapdoor.Mode.Hunting; td.Since = Time.time; td.Target = null; td.PounceAt = -1f; td.TellAt = -1f; td.PeekUntil = 0f; td.NextRoam = 0f;
            td.DayCharge = false;
            TrapdoorBurrow.B ob;
            if (TrapdoorBurrow.OpenOf(s, out ob)) td.Depth = 0f;   // (it sat in the mouth, not down the hole: no climb)
            Trapdoor.SetHidden(s, td, false);
            Plugin.Log.LogInfo("Tarantula: night has come, it climbs out of its burrow to hunt.");
            return true;
        }

        // Owner, by day, sitting in the mouth of its open burrow: it has seen someone. It charges out and hunts them as it does at night,
        // but only round its burrow (TarantulaSit.Leash), and it goes home when it has lost them.
        internal static void Charge(SandSpiderAI s, Trapdoor.TD td, PlayerControllerB seen)
        {
            td.M = Trapdoor.Mode.Hunting; td.Since = Time.time; td.Target = null; td.PounceAt = -1f; td.TellAt = -1f; td.PeekUntil = 0f; td.NextRoam = 0f;
            td.DayCharge = true; td.ChargeAt = Time.time; td.LostAt = -1f; td.Depth = 0f;
            Trapdoor.SetHidden(s, td, false);
            Plugin.Log.LogInfo("Tarantula: sees player " + seen.playerClientId + " from its burrow (" + Vector3.Distance(seen.transform.position, s.transform.position).ToString("0") + " m) and charges out.");
        }

        // The spider that is seen (its model) follows its unseen body by its own route and falls behind on rough ground; left more than
        // 5 m behind for 1.5 s it is put back at the body in one go, which shows as a short teleport (Militus saw it, 7 Dec 2026). So the
        // body waits: it slows once the model is 2 m behind and stands still at 4 m.
        private static float WaitFor(float behind) { return behind < 2f ? 1f : behind > 4f ? 0f : Mathf.Lerp(1f, 0.15f, (behind - 2f) / 2f); }

        private static void GoHome(SandSpiderAI s, Trapdoor.TD td, string why)
        {
            td.DayCharge = false; td.Target = null; td.TellAt = -1f; td.PounceAt = -1f; td.LostAt = -1f;
            td.M = Trapdoor.Mode.Walk; td.Since = Time.time; td.HasNode = td.HasHome; if (td.HasHome) td.Node = td.Home;
            Plugin.Log.LogInfo("Tarantula: " + why + ", it goes back to its burrow.");
        }

        internal static bool Pouncing(SandSpiderAI s)
        {
            if (s == null) return false;
            if (!s.IsOwner) return TarantulaHuntNet.Pouncing(s);
            Trapdoor.TD td = Trapdoor.Get(s, false);
            return td != null && td.M == Trapdoor.Mode.Hunting && td.PounceAt >= 0f;
        }
        internal static bool Telling(SandSpiderAI s)
        {
            if (s == null) return false;
            if (!s.IsOwner) return TarantulaHuntNet.Telling(s);
            Trapdoor.TD td = Trapdoor.Get(s, false);
            return td != null && td.M == Trapdoor.Mode.Hunting && td.TellAt >= 0f;
        }
        private static bool InShip(PlayerControllerB p) { return p.isInHangarShipRoom; }
        internal static bool ShipReachable(PlayerControllerB p)
        {
            if (!Stowaway.DoorsOpen) return false;
            Vector3 door = Stowaway.DoorOutside(); if (door == Vector3.zero) return false;
            Vector3 d = p.transform.position - door; d.y = 0f;
            return d.magnitude <= ShipReach;
        }

        // Someone inside the ship only while the doors are open and they are near the doorway: it does not come aboard (in the first
        // test it did, pinned a player there and could not find its way back out with them), it reaches in from the ramp.
        internal static bool Prey(EnemyAI s, PlayerControllerB p)
        {
            return p != null && s.PlayerIsTargetable(p) && !TarantulaAI.Spared(p) && !p.isInsideFactory && (!InShip(p) || ShipReachable(p) || (s is TarantulaAI tarantula && tarantula.BoardAllowed)) && !p.inVehicleAnimation && !Cocoon.IsCocooned(p) && !Cocoon.IsVenomed(p) && !TrapdoorGrip.Holds((int)p.playerClientId) && !SpiderFight.Spared(p) && !HungToDry.HungToDryAPI.Tarantula.Spared(p);   // (left alone a while after a jumper fought it off: JumperTarantulaFight.cs)
        }

        // Owner, the AI step (about five times a second): where it goes.
        internal static void Steer(SandSpiderAI s, Trapdoor.TD td)
        {
            if (td.Depth > 0.3f || td.PounceAt >= 0f || td.TellAt >= 0f || Time.time < td.CoolUntil) { s.destination = s.transform.position; s.agent.speed = 0f; s.spiderSpeed = 0f; return; }
            // Outdoors the spider that is SEEN (its model) finds its own way behind its unseen AI body and can trail it by metres. The
            // hunt goes by where the model is, and the model runs a little faster than the body so it keeps up.
            Vector3 body = s.transform.position;
            Vector3 here = s.meshContainer != null ? s.meshContainerPosition : body;
            Vector3 apart = here - body; apart.y = 0f;
            if (TestPatrol)
            {
                // TEST ONLY: it walks from one of the moon's outdoor AI nodes to the next and takes no notice of anyone
                td.Target = null; td.DayCharge = false;
                Vector3 at = s.meshContainer != null ? s.meshContainerPosition : s.transform.position;
                if (s.allAINodes != null && s.allAINodes.Length > 0 && (Time.time >= td.NextRoam || Vector3.Distance(at, td.Node) < 3f))
                {
                    td.NextRoam = Time.time + 40f;
                    GameObject n = s.allAINodes[UnityEngine.Random.Range(0, s.allAINodes.Length)];
                    UnityEngine.AI.NavMeshHit ph;
                    if (n != null && UnityEngine.AI.NavMesh.SamplePosition(n.transform.position, out ph, 4f, UnityEngine.AI.NavMesh.AllAreas)) { td.Node = ph.position; Plugin.Log.LogInfo("Tarantula (test patrol): walking to the node at " + ph.position.ToString("F0") + "."); }
                }
                s.destination = td.Node; s.agent.speed = TestPatrolSpeed * WaitFor(apart.magnitude); s.spiderSpeed = TestPatrolSpeed * 1.35f;
                return;
            }
            if (td.DayCharge && Night()) td.DayCharge = false;   // night fell during a charge: it stays out and hunts
            PlayerControllerB best = null; float bd = SeeRange;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Prey(s, p)) continue;
                if (td.DayCharge && td.HasHome && Vector3.Distance(p.transform.position, td.Home) > TarantulaSit.Leash) continue;
                float d = Vector3.Distance(p.transform.position, here);
                if (d < bd) { bd = d; best = p; }
            }
            if (td.DayCharge)
            {
                if (best == null) { if (td.LostAt < 0f) td.LostAt = Time.time; } else td.LostAt = -1f;
                if (td.LostAt >= 0f && Time.time - td.LostAt > TarantulaSit.LoseAfter) { GoHome(s, td, "nobody left near its burrow"); return; }
                if (Time.time - td.ChargeAt > TarantulaSit.ChargeMax) { GoHome(s, td, "it could not catch them"); return; }
                if (best == null) { td.Target = null; s.destination = s.transform.position; s.agent.speed = 0f; s.spiderSpeed = 0f; return; }   // it stands and looks for them
            }
            // dazzled by a torch: it holds off and backs away from whoever shines it
            PlayerControllerB shiner;
            if (Time.time >= td.BoldUntil && InTorchBeam(s, out shiner))
            {
                td.LitLast = Time.time;
                if (td.LitSince < 0f) { td.LitSince = Time.time; Plugin.Log.LogInfo("Tarantula: dazzled by player " + shiner.playerClientId + "'s torch, it holds off."); }
                if (Time.time - td.LitSince > DazzleMax)
                {
                    td.BoldUntil = Time.time + BoldFor; td.LitSince = -1f;
                    Plugin.Log.LogInfo("Tarantula: it has had enough of the torch and comes on regardless.");
                }
                else
                {
                    Vector3 away = here - shiner.transform.position; away.y = 0f;
                    Vector3 to = here + (away.sqrMagnitude > 0.01f ? away.normalized : -s.transform.forward) * 4f;
                    UnityEngine.AI.NavMeshHit bh;
                    s.destination = UnityEngine.AI.NavMesh.SamplePosition(to, out bh, 3f, UnityEngine.AI.NavMesh.AllAreas) ? bh.position : here;
                    s.agent.speed = BackOffSpeed; s.spiderSpeed = BackOffSpeed;
                    return;
                }
            }
            else if (td.LitSince >= 0f && Time.time - td.LitLast > DazzleForget) td.LitSince = -1f;   // (stepping out of the beam for a moment does not start the count again)
            if (best != td.Target)
            {
                td.Target = best;
                if (best != null) Plugin.Log.LogInfo("Tarantula: hunting player " + best.playerClientId + " (" + bd.ToString("0") + " m away).");
            }
            if (best == null)
            {
                // nobody to hunt: it wanders round its burrow
                if (Time.time >= td.NextRoam)
                {
                    td.NextRoam = Time.time + UnityEngine.Random.Range(6f, 12f);
                    Vector3 centre = td.HasHome ? td.Home : here;
                    Vector3 to = centre + UnityEngine.Random.insideUnitSphere * RoamRadius; to.y = centre.y;
                    UnityEngine.AI.NavMeshHit nh;
                    if (UnityEngine.AI.NavMesh.SamplePosition(to, out nh, 6f, UnityEngine.AI.NavMesh.AllAreas)) td.Node = nh.position;
                    else td.Node = here;
                }
                s.destination = td.Node; s.agent.speed = RoamSpeed * WaitFor(apart.magnitude); s.spiderSpeed = RoamSpeed * 1.35f;
                return;
            }
            bool aboard = InShip(best);
            Vector3 goal = aboard ? Stowaway.DoorOutside() : best.transform.position;    // someone in the ship: only as far as the ramp
            s.destination = goal; s.agent.speed = HuntSpeed * WaitFor(apart.magnitude); s.spiderSpeed = HuntSpeed * 1.35f;
            if (apart.magnitude > 2f)
            {
                // the model has not caught its body up yet: no leap from thin air, and the body waits within leaping distance for it
                Vector3 gapB = best.transform.position - body; gapB.y = 0f;
                if (!aboard && gapB.magnitude < PounceRange - 1f) s.destination = body;
                return;
            }
            Vector3 dv = best.transform.position - here; float dy = Mathf.Abs(dv.y); dv.y = 0f;
            if (dv.magnitude > (aboard ? ShipReach + 1.5f : PounceRange) || dy > 3f) return;
            if (aboard) { Vector3 dr = goal - here; dr.y = 0f; if (dr.magnitude > 2f) return; }   // it has to be at the doors first
            // a clear line to them (walls and rocks stop a leap)
            Vector3 eye = here + Vector3.up * 0.8f, chest = best.transform.position + Vector3.up * 1.0f;
            if (Physics.Linecast(eye, chest, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return;
            td.TellAt = Time.time; td.PounceFrom = body; td.PounceShip = aboard;
            TarantulaHuntNet.Send(s.NetworkObjectId, TarantulaHuntNet.Tell, s.meshContainer != null ? s.meshContainer.position : body, best.transform.position, aboard);
            Plugin.Log.LogInfo("Tarantula: rears up at player " + best.playerClientId + " (" + dv.magnitude.ToString("0.0") + " m" + (aboard ? ", inside the ship" : "") + ").");
        }

        // Owner, every frame (after the game has placed the spider's body): the leap itself, and the pin when it lands.
        internal static void Frame(SandSpiderAI s, Trapdoor.TD td, float dt)
        {
            if (td.TellAt < 0f && td.PounceAt < 0f) return;
            PlayerControllerB v = td.Target;
            if (v == null || !Prey(s, v)) { td.TellAt = -1f; td.PounceAt = -1f; td.CoolUntil = Time.time + 1f; TarantulaHuntNet.Send(s.NetworkObjectId, TarantulaHuntNet.End, Vector3.zero, Vector3.zero, false); return; }
            if (td.TellAt >= 0f)
            {
                // rearing up: it stands and turns to face them. When the time is up it leaps at where they are standing THEN; it does
                // not follow them through the air, so a player who moves off that spot in time is missed.
                Vector3 look = v.transform.position - s.transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    Quaternion f = Quaternion.LookRotation(look.normalized, Vector3.up);
                    s.meshContainerTargetRotation = f;
                    if (s.meshContainer != null) s.meshContainer.rotation = Quaternion.Slerp(s.meshContainer.rotation, f, dt * 12f);
                }
                if (Time.time - td.TellAt < TellTime) return;
                td.TellAt = -1f; td.PounceAt = Time.time; td.PounceFrom = s.transform.position;
                Vector3 to = v.transform.position - td.PounceFrom; to.y = 0f;
                float far = to.magnitude; Vector3 d0 = far > 0.01f ? to / far : s.transform.forward;
                // out in the open it lands just short of them; at the ship it only lunges up the ramp, a step in from where it stood
                td.PounceTo = td.PounceShip ? td.PounceFrom + d0 * Mathf.Min(1.2f, far) : v.transform.position - d0 * (0.9f * K);
                // Never through a wall or a hillside (Militus, 7 Dec 2026): a line at body height from where it stands to where it means
                // to land; if something solid is in the way it lands a step short of that instead.
                Vector3 lift = Vector3.up * 1.5f; RaycastHit wall;
                if (Physics.Linecast(td.PounceFrom + lift, td.PounceTo + lift, out wall, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 stop = wall.point - d0 * 1f; stop.y = td.PounceTo.y;
                    if (Vector3.Dot(stop - td.PounceFrom, d0) < 0f) stop = td.PounceFrom;
                    Plugin.Log.LogInfo("Tarantula: something solid (" + wall.collider.name + ") is in the way of its pounce; it lands short.");
                    td.PounceTo = stop;
                }
                Plugin.Log.LogInfo("Tarantula: pounces on player " + v.playerClientId + " from " + far.ToString("0.0") + " m.");
                TarantulaHuntNet.Send(s.NetworkObjectId, TarantulaHuntNet.Pounce, td.PounceFrom, td.PounceTo, td.PounceShip);
            }
            float k = Mathf.Clamp01((Time.time - td.PounceAt) / PounceTime);
            Vector3 dir = td.PounceTo - td.PounceFrom; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : s.transform.forward;
            Vector3 at = Vector3.Lerp(td.PounceFrom, td.PounceTo, k);
            UnityEngine.AI.NavMeshHit nh;
            if (s.agent != null && s.agent.enabled && UnityEngine.AI.NavMesh.SamplePosition(at, out nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) { s.agent.Warp(nh.position); at.y = Mathf.Lerp(td.PounceFrom.y, nh.position.y, k); }
            Quaternion face = Quaternion.LookRotation(dir, Vector3.up);
            s.meshContainerPosition = at; s.meshContainerTarget = at; s.meshContainerTargetRotation = face;
            // and never under the ground: the ground straight below this point of the leap is found each frame, and the body is kept on
            // or above it (a rise between take-off and landing would otherwise swallow it mid-leap)
            RaycastHit under;
            if (Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out under, 8f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore) && under.point.y > at.y)
            { at.y = under.point.y; s.meshContainerPosition = at; s.meshContainerTarget = at; }
            if (s.meshContainer != null) { s.meshContainer.position = at + Vector3.up * (Mathf.Sin(k * Mathf.PI) * (td.PounceShip ? 0.4f : PounceHigh)); s.meshContainer.rotation = face; }
            if (k < 1f) return;
            td.PounceAt = -1f;
            // landed: its unseen body is still where it leapt from, and the seen spider now always goes to its body, so the body is
            // brought to where it landed (it used to walk there afterwards)
            UnityEngine.AI.NavMeshHit landed;
            if (s.agent != null && s.agent.enabled && UnityEngine.AI.NavMesh.SamplePosition(at, out landed, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) s.agent.Warp(landed.position);
            Vector3 gap = v.transform.position - at; gap.y = 0f;
            float reach = td.PounceShip ? ShipReach + 1.2f : PinRange;
            if (gap.magnitude > reach || (td.PounceShip && InShip(v) && !ShipReachable(v)))
            {
                td.CoolUntil = Time.time + MissRecover;
                Stats.Pounce(false);
                Plugin.Log.LogInfo("Tarantula: its pounce missed player " + v.playerClientId + " (they were " + gap.magnitude.ToString("0.0") + " m from where it landed); it gathers itself.");
                return;
            }
            // Pinned at once: a grip that is already lost. Every game then wraps the victim (Cocoon.Begin, from the grip message), and
            // the trapdoor's own flow carries the wrapped catch home and pulls it under.
            td.VictimId = (int)v.playerClientId;
            Stats.Pounce(true);
            Plugin.Log.LogInfo("Tarantula: pins player " + td.VictimId + (td.PounceShip ? " through the ship's doors." : "."));
            TrapdoorGrip.Send(s.NetworkObjectId, td.VictimId, 1f, TrapdoorGrip.Start);
            TrapdoorGrip.Send(s.NetworkObjectId, td.VictimId, 1f, TrapdoorGrip.Lost);
        }
    }

    // The rear-up and the leap, for the games that do not own the spider. The owner works them out (TarantulaHunt) and says when each
    // starts, with where from and where to; every other game then plays the same half-second rear-up and the same arc on its own copy,
    // so a joiner sees the warning and the leap and not a spider that slides to its victim.
    internal static class TarantulaHuntNet
    {
        internal const string Name = "HungToDry.TarHunt";
        internal const byte Tell = 0, Pounce = 1, End = 2;
        private sealed class R { public float TellAt = -1f, PounceAt = -1f; public Vector3 From, To; public bool Ship; }
        private static readonly Dictionary<ulong, R> seen = new Dictionary<ulong, R>();

        internal static bool Telling(SandSpiderAI s) { R r; return seen.TryGetValue(s.NetworkObjectId, out r) && r.TellAt >= 0f && Time.time - r.TellAt < TarantulaHunt.TellTime + 0.6f; }
        internal static bool Pouncing(SandSpiderAI s) { R r; return seen.TryGetValue(s.NetworkObjectId, out r) && r.PounceAt >= 0f && Time.time - r.PounceAt < TarantulaHunt.PounceTime; }

        internal static void Send(ulong spider, byte phase, Vector3 from, Vector3 to, bool ship)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider); w.WriteValueSafe(phase); w.WriteValueSafe(from); w.WriteValueSafe(to); w.WriteValueSafe(ship);
                    if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                    else nm.CustomMessagingManager.SendNamedMessage(Name, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Tarantula hunt message failed: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong spider; byte phase; Vector3 from, to; bool ship;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out phase); reader.ReadValueSafe(out from); reader.ReadValueSafe(out to); reader.ReadValueSafe(out ship);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                // a joiner that owns the spider: the host passes it on to everyone (itself included, applied below on the second arrival)
                if (nm != null && nm.IsServer && sender != Unity.Netcode.NetworkManager.ServerClientId) { Send(spider, phase, from, to, ship); return; }
                R r; if (!seen.TryGetValue(spider, out r)) { r = new R(); seen[spider] = r; }
                if (phase == Tell) { r.TellAt = Time.time; r.PounceAt = -1f; r.From = from; r.To = to; r.Ship = ship; }
                else if (phase == Pounce) { r.TellAt = -1f; r.PounceAt = Time.time; r.From = from; r.To = to; r.Ship = ship; }
                else { r.TellAt = -1f; r.PounceAt = -1f; }
                if (nm != null && !nm.IsServer && phase != End) Plugin.Log.LogInfo("Tarantula: (seen from here) it " + (phase == Tell ? "rears up." : "leaps " + (to - from).magnitude.ToString("0.0") + " m."));
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E085] Tarantula hunt message read failed: " + e); }
        }

        // Every frame on a game that does not own this spider: turn it to face its target while it rears, carry it along the arc while it leaps.
        internal static void Show(SandSpiderAI s)
        {
            if (s == null || s.IsOwner || s.meshContainer == null) return;
            R r; if (!seen.TryGetValue(s.NetworkObjectId, out r)) return;
            bool tell = Telling(s), leap = Pouncing(s);
            if (!tell && !leap) return;
            Vector3 dir = r.To - r.From; dir.y = 0f; if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion face = Quaternion.LookRotation(dir.normalized, Vector3.up);
            if (tell) { s.meshContainer.rotation = Quaternion.Slerp(s.meshContainer.rotation, face, Time.deltaTime * 12f); return; }
            float k = Mathf.Clamp01((Time.time - r.PounceAt) / TarantulaHunt.PounceTime);
            Vector3 at = Vector3.Lerp(r.From, r.To, k);
            RaycastHit under;
            if (Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out under, 8f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore) && under.point.y > at.y) at.y = under.point.y;
            s.meshContainerPosition = at; s.meshContainerTarget = at;
            s.meshContainer.position = at + Vector3.up * (Mathf.Sin(k * Mathf.PI) * (r.Ship ? 0.4f : TarantulaHunt.PounceHigh));
            s.meshContainer.rotation = face;
        }
    }

    // Deeper footsteps (Militus, 7 Dec 2026). The bunker spider picks a new pitch (0.6 to 1.2) for every footstep just before it plays
    // it, in MoveLegsProcedurally. For a tarantula that pitch is lowered straight after, so the same clips sound heavier. A step is
    // told from the pitch having changed during the call (the method runs every frame, most frames without a step).
    [HarmonyPatch(typeof(SandSpiderAI), "MoveLegsProcedurally")]
    internal static class TarantulaFootstepPatch
    {
        private static void Prefix(SandSpiderAI __instance, out float __state)
        {
            __state = __instance.footstepAudio != null ? __instance.footstepAudio.pitch : 0f;
        }
        private static void Postfix(SandSpiderAI __instance, float __state)
        {
            AudioSource a = __instance.footstepAudio;
            if (a == null || a.pitch == __state || !TarantulaSpider.Is(__instance)) return;
            a.pitch *= Mathf.Clamp(Plugin.TarantulaFootstepPitch.Value, 0.3f, 1f);
        }
    }
}
