// The tarantula's burrow (stage 4 of TarantulaAI): the open rocky mound (TarantulaMound, TarantulaBurrow.cs) where it lives.
// Every game builds it for itself from the spot the spider appeared on (the same level gives the same mouth direction), sits the
// spider in its mouth when it is at home, and takes it away again with the spider. The mound's meshes are all solid, the inside
// of the mouth included, so players and items cannot go through it.
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal const string DenName = "HungToDry.TarantulaDen";
        internal const float DenNear = 6f;              // m: this near home its own mound is not a wall to its feelers and legs
        private const float SitWithin = 2f;             // m from home at which it settles into the mouth
        private const float SitTurn = 30f;              // degrees off the mouth's way it may still be facing when it starts to settle

        private static readonly Dictionary<ulong, KeyValuePair<Vector3, float>> sentHomes = new Dictionary<ulong, KeyValuePair<Vector3, float>>();   // told before the spider had started
        private static SandSpiderAI bunker;             // the game's bunker spider prefab: the mound's material is made from its
        private GameObject den;
        private float sitW;

        internal bool HasDen { get { return den != null; } }
        internal Transform Den { get { return den != null ? den.transform : null; } }
        internal float SitWeight { get { return sitW; } }
        internal Vector3 Home { get { return home; } }
        internal Vector3 MouthCentre { get { return den.transform.position + den.transform.rotation * TarantulaMound.MouthC; } }
        internal Vector3 MouthAxis { get { return den.transform.rotation * TarantulaMound.MouthA; } }

        private bool NearDen { get { return den != null && FlatSqrFromHome() < DenNear * DenNear; } }

        private float FlatSqrFromHome()
        {
            Vector3 off = transform.position - home; off.y = 0f;
            return off.sqrMagnitude;
        }

        internal static void ForgetSentHomes() { sentHomes.Clear(); }

        // 'yaw' is the way the host's mouth faces, when the host has told it; else this game works it out for itself.
        private void BuildDen(float? yaw = null)
        {
            RemoveDen();
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || !Plugin.TarantulaOpenBurrow.Value || !TarantulaMound.Ready()) return;
            int mask = sor.collidersAndRoomMaskAndDefault;
            RaycastHit hit;
            if (!Physics.Raycast(home + Vector3.up * 3f, Vector3.down, out hit, 10f, mask, QueryTriggerInteraction.Ignore))
            { Stats.Placed("tarantula_burrow", false); Plugin.Log.LogWarning("[TAIDEN] no ground under " + home.ToString("F1") + ": no burrow."); return; }

            // a seed from the spot itself, as the old burrow has, so every game picks the same way for the mouth
            int seed = unchecked(Mathf.RoundToInt(hit.point.x * 10f) * 73856093 ^ Mathf.RoundToInt(hit.point.z * 10f) * 19349663);
            Vector3 n = hit.normal.y > 0.5f ? hit.normal : Vector3.up;
            homeYaw = yaw ?? TarantulaMound.BestYaw(hit.point, new System.Random(seed));   // (before the mound is there to be seen by its rays)

            Stats.Placed("tarantula_burrow", true);
            den = new GameObject("HungToDry_TarantulaDen");
            den.transform.position = hit.point + n * 0.05f;
            den.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, homeYaw, 0f);

            Renderer groundR = hit.collider.GetComponent<Renderer>() ?? hit.collider.GetComponentInParent<Renderer>();
            if (bunker == null)
                foreach (SandSpiderAI s in Resources.FindObjectsOfTypeAll<SandSpiderAI>())
                    if (s.spiderNormalMesh != null) { bunker = s; break; }
            Material ground = TrapdoorBurrow.Earth(TrapdoorBurrow.GroundMaterial(hit, bunker));
            System.Func<float, float, Vector2> uv = TrapdoorBurrow.Planar(ground, den.transform);
            TarantulaMound.Build(den.transform, bunker, groundR != null ? groundR.renderingLayerMask : 0u, ground, uv);

            // The navmesh knows nothing of the mound: its back and its two sides are cut out of it, so that anything walking it
            // (the spider on its way home with somebody) goes round and comes in by the mouth.
            Carve(new Vector3(0f, 0.5f, -3.6f), new Vector3(6.8f, 2f, 3f));
            Carve(new Vector3(-2.85f, 0.5f, -0.3f), new Vector3(1.1f, 2f, 3.6f));
            Carve(new Vector3(2.85f, 0.5f, -0.3f), new Vector3(1.1f, 2f, 3.6f));

            transform.rotation = Quaternion.Euler(0f, homeYaw, 0f);
            Plugin.Log.LogInfo("[TAIDEN] burrow at " + den.transform.position.ToString("F1") + ", mouth facing " + Mathf.Repeat(homeYaw, 360f).ToString("0") + " deg.");
        }

        private void Carve(Vector3 centre, Vector3 size)
        {
            GameObject g = new GameObject("Carve");
            g.transform.SetParent(den.transform, false);
            NavMeshObstacle o = g.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box; o.center = centre; o.size = size; o.carving = true;
        }

        private void RemoveDen()
        {
            if (den != null) { den.SetActive(false); Destroy(den); }   // off at once: Destroy waits for the frame's end, and the new burrow's rays would hit it
            den = null; sitW = 0f;
        }

        // Hotfix 1.23.1 (Militus, 21 Dec 2026: "its hitbox can still be hit when it is inside the deep burrow"): only the model sinks
        // down the tunnel, the hitbox ("Collision", a child of the body) stayed at the mouth, so shovels still landed. Every game: while
        // it is sunk the hitbox is off, and it comes back as it rises. [TASINK] hitbox in the log.
        private Collider hitbox; private bool hitboxOn = true;
        // Militus, 21 Dec 2026: "parts of the legs were still visible" down the tunnel. While it is well down every renderer of the spider
        // is off (purely visual, per game); the ones that were on come back as it rises.
        private bool concealed; private readonly System.Collections.Generic.List<Renderer> concealedR = new System.Collections.Generic.List<Renderer>();
        private void ConcealWhenDown()
        {
            bool down = !isEnemyDead && sitW > 0f && sinkW > (concealed ? 0.75f : 0.85f);
            if (down == concealed) return;
            concealed = down;
            if (down)
            {
                concealedR.Clear();
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (r != null && r.enabled) { r.enabled = false; concealedR.Add(r); }
                if (model != null) foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) if (r != null && r.enabled) { r.enabled = false; concealedR.Add(r); }
            }
            else { foreach (Renderer r in concealedR) if (r != null) r.enabled = true; concealedR.Clear(); }
            Plugin.Log.LogInfo("[TASINK] model " + (down ? "hidden (" + concealedR.Count + " renderers), it is down the tunnel" : "shown again") + ".");
        }

        private void HittableWhenUp()
        {
            ConcealWhenDown();
            if (hitbox == null) { Transform t = transform.Find("Collision"); if (t != null) hitbox = t.GetComponent<Collider>(); if (hitbox == null) return; }
            bool on = isEnemyDead || !(sitW > 0f && sinkW > 0.3f);
            if (on == hitboxOn) return;
            hitboxOn = on; hitbox.enabled = on;
            Plugin.Log.LogInfo("[TASINK] hitbox " + (on ? "back on" : "off, it is down the tunnel") + ".");
        }

        // Sitting in its burrow the scanner does not pick it up, as with the trapdoor spider (Militus, 29 Dec 2026). Out of the mouth
        // (hunting, leaping, flicking) or dead, it scans as before. The game re-checks every label it shows against the node's range, so a
        // range of 0 stops new scans and also drops a label already on screen. Every game works this out for itself.
        private ScanNodeProperties scanNode; private int scanRange;
        private void ScannableWhenOut()
        {
            if (scanNode == null)
            {
                Transform t = transform.Find("ScanNode");
                if (t != null) scanNode = t.GetComponent<ScanNodeProperties>();
                if (scanNode == null) return;
                scanRange = scanNode.maxRange;
            }
            bool hidden = !isEnemyDead && sitW > 0.05f && (legs == null || legs.FlickW < 0.5f);
            int want = hidden ? 0 : scanRange;
            if (scanNode.maxRange == want) return;
            scanNode.maxRange = want;
            Plugin.Verbose("[TASCAN] " + NetworkObjectId + " scan label " + (hidden ? "off, it is in its burrow" : "on") + ".");
        }

        // Every game, after the body has been set on the ground: at home it settles into the mouth, tilted up along it, its two
        // front pairs of legs over the rim. It rears from there too; only the leap takes it out.
        private void SitPose(float dt)
        {
            bool sit = den != null && !isEnemyDead && Phase != Attack.Pounce && Mathf.Abs(wSpeed) < 0.3f
                && FlatSqrFromHome() < SitWithin * SitWithin && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, homeYaw)) < SitTurn;
            sitW = Mathf.MoveTowards(sitW, sit ? 1f : 0f, dt * (sit ? 1.2f : 3f));
            if (legs != null) legs.FollowW = 0f;
            HittableWhenUp();
            ScannableWhenOut();
            if (sitW <= 0f || den == null) return;

            float w = Mathf.SmoothStep(0f, 1f, sitW);
            Quaternion rot = Quaternion.LookRotation(MouthAxis, Vector3.up);
            Vector3 bodyJ; TarantulaModel.JointOf("body", out bodyJ);
            Vector3 at = den.transform.position + den.transform.rotation * TarantulaMound.Sit - rot * (bodyJ * TarantulaModel.WearScale);
            sinkW = Mathf.MoveTowards(sinkW, Phase == Attack.Sink ? 1f : 0f, dt * 1.0f);
            at -= MouthAxis * (SunkDepth * Mathf.SmoothStep(0f, 1f, sinkW));   // (a group at the burrow: down the tunnel, out of sight)
            at += MouthAxis * (ThreatOut * threatW);   // (standoff: forward, so its raised legs do not go up through the mound)
            // Flicking, it comes right out of the mouth and stands level in front of it: seated it is tipped up with its legs on the
            // rim, and the flick could not be seen at all (Militus, 14 Dec 2026: "no animation plays for the leg flick").
            float flick = legs != null ? legs.FlickW : 0f;
            Vector3 flat = MouthAxis; flat.y = 0f; flat.Normalize();
            Vector3 outAt = model.transform.position + flat * FlickOut; Quaternion outRot = model.transform.rotation;   // (as it stands on the ground, this frame)
            model.transform.position = Vector3.Lerp(Vector3.Lerp(model.transform.position, at, w), outAt, flick);
            model.transform.rotation = Quaternion.Slerp(Quaternion.Slerp(model.transform.rotation, rot * Quaternion.Euler(ChewPose() - RearAngle * threatW, 0f, 0f), w), outRot, flick);

            if (legs == null) return;
            legs.FollowW = w * (1f - Mathf.Max(rearW, flick, sinkW));   // (rearing, flicking or sunk, the legs are free of the rim)
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up, mouthC = MouthCentre, mouthA = MouthAxis;
            for (int i = 0; i < 8; i++)
            {
                Vector3 tucked = legs.Tucked(i);
                int pair = i % 4;
                if (pair > 1) { legs.FollowFeet[i] = model.transform.TransformPoint(tucked); continue; }
                float a = (pair == 0 ? -30f : 15f) * Mathf.Deg2Rad;
                legs.FollowFeet[i] = mouthC + (right * (tucked.x < 0f ? -1f : 1f) * Mathf.Cos(a) + up * Mathf.Sin(a)) * (TarantulaMound.MouthR + 0.25f) + mouthA * 0.2f;
            }
        }

        // ---- a player who joins while the spider is away from home ----
        internal static void SendDensTo(ulong client)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || client == NetworkManager.ServerClientId) return;
            foreach (KeyValuePair<ulong, TarantulaAI> e in All)
            {
                if (e.Value == null || e.Value.isEnemyDead) continue;
                using (FastBufferWriter w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(e.Key); w.WriteValueSafe(e.Value.home); w.WriteValueSafe(e.Value.homeYaw);
                    nm.CustomMessagingManager.SendNamedMessage(DenName, client, w);
                }
            }
        }

        internal static void OnDen(ulong sender, FastBufferReader r)
        {
            try
            {
                if (Net.JoinerToHost(sender)) return;
                ulong id; Vector3 at; float yaw; r.ReadValueSafe(out id); r.ReadValueSafe(out at); r.ReadValueSafe(out yaw);
                TarantulaAI a;
                if (All.TryGetValue(id, out a) && a != null) a.MoveHome(at, yaw);
                else sentHomes[id] = new KeyValuePair<Vector3, float>(at, yaw);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Tarantula burrow message failed: " + e.Message); }
        }

        private void MoveHome(Vector3 at, float yaw)
        {
            if ((at - home).sqrMagnitude < 0.25f && Mathf.Abs(Mathf.DeltaAngle(yaw, homeYaw)) < 1f) return;
            home = at;
            BuildDen(yaw);
        }
    }
}
