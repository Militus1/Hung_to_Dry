// The dead jumping spider goes limp: its body, abdomen and the two long pieces of every leg become physics bodies joined at the joints,
// and it tumbles to the ground. Only where the body (the front half) is goes over the network: the host works the whole thing out and tells
// the other games where the body is 20 times a second; they move their own body there and let their own legs and abdomen flop from it.
// Once it has stopped moving the physics is taken off again and the model stays as it lies.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class JumperRagdoll : MonoBehaviour
    {
        internal const string Name = "HungToDry.JumpingSpiderBody";

        // tuning, live with the kit: 'set JumperRagdoll.RollSpeed 8'
        internal static float BodyMass = 2.5f, AbdomenMass = 1.2f, FemurMass = 0.4f, ShinMass = 0.3f;   // legs not too light: a big mass gap makes the joints shake
        internal static float KnockSpeed = 2.5f, KnockUp = 5f;      // m/s: pushed away from whoever killed it, and up (the game's gravity is 32 m/s2)
        internal static float RollSpeed = 11f;                      // rad/s: tips over away from the hit (often ends on its back)
        internal static float MostCarry = 12f;                      // m/s: most of a leap's speed it keeps
        internal static float HipSwing = 80f, KneeSwing = 100f, KneeSide = 40f, Twist = 30f, TailSwing = 30f;   // joint limits, degrees
        // the legs draw in towards the belly as it dies (a dead spider's legs curl): degrees each piece bends down, how hard, how soon
        internal static float CurlHip = 50f, CurlKnee = 75f, CurlPull = 60f, CurlDamp = 10f, CurlIn = 0.6f;
        internal static float FemurRadius = 0.045f, ShinRadius = 0.035f;   // model units
        internal static float StillSpeed = 0.25f, StillFor = 0.8f, MostFor = 10f;
        internal static float SettleAfter = 2.5f, SettleDrag = 3f, SettleSpin = 8f;   // after this long it is slowed down hard, so it comes to rest   // when it counts as lying still, and the latest it stops
        private const float SendEvery = 0.05f, PlayBehind = 0.1f, LonelyAfter = 1f, ClientMostFor = 4f;

        private static readonly Dictionary<ulong, JumperRagdoll> ById = new Dictionary<ulong, JumperRagdoll>();
        private struct Snap { public float T; public Vector3 P; public Quaternion R; }
        private static readonly Dictionary<ulong, List<Snap>> early = new Dictionary<ulong, List<Snap>>();   // arrived before the death did
        private static readonly Dictionary<ulong, Snap> earlyFinal = new Dictionary<ulong, Snap>();
        private static int layer = -2;
        private static PhysicMaterial grip;

        private ulong id;
        private bool sim;                                           // this game works out where the body goes (the host)
        private Transform body;
        private Rigidbody bodyRb;
        private readonly List<Rigidbody> rbs = new List<Rigidbody>();
        private sealed class Curl { public Rigidbody Rb, Parent; public Vector3 Axis; public bool Knee; }
        private readonly List<Curl> curls = new List<Curl>();
        private readonly List<Joint> joints = new List<Joint>();
        private readonly List<GameObject> shapes = new List<GameObject>();
        private readonly List<Snap> snaps = new List<Snap>();
        private SkinnedMeshRenderer skin;
        private float scale, began, stillSince = -1f, nextSend, finalAt = -1f;
        private bool hasFinal; private Snap final;
        internal bool Frozen { get; private set; }
        internal Vector3 RestSpot { get; private set; }

        // Every game, when the spider dies. Null = it could not be built (the caller keeps the old stiff pose).
        internal static JumperRagdoll Begin(GameObject model, ulong id, bool sim, Vector3 carry, Vector3 push)
        {
            if (model == null) return null;
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform bodyT, abdomen;
            if (!bones.TryGetValue("body", out bodyT) || !bones.TryGetValue("abdomen", out abdomen)) return null;
            for (int n = 1; n <= 4; n++) foreach (string s in new[] { "L", "R" })
                    if (!bones.ContainsKey("leg" + n + "_" + s + "_femur") || !bones.ContainsKey("leg" + n + "_" + s + "_shin")) return null;

            model.transform.SetParent(null, true);                 // free of the enemy, which the game keeps moving about
            JumperRagdoll r = model.AddComponent<JumperRagdoll>();
            r.id = id; r.sim = sim; r.body = bodyT; r.began = Time.time;
            r.scale = model.transform.lossyScale.x;
            r.skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (r.skin != null) r.skin.updateWhenOffscreen = true;    // it can roll out of the box the renderer is culled by
            foreach (string p in new[] { "palp_L", "palp_R" }) { Transform x; if (bones.TryGetValue(p, out x)) x.localScale = Vector3.one; }   // tucked in while riding

            try
            {
                r.bodyRb = r.Piece(bodyT, BodyMass); r.Box(bodyT, "body", 0.8f);
                Rigidbody abd = r.Piece(abdomen, AbdomenMass); r.Box(abdomen, "abdomen", 0.85f);
                Bounds ab; Vector3 aj; Vector3 tail = Vector3.back;
                if (JumperModel.BoundsOf("abdomen", out ab) && JumperModel.JointOf("abdomen", out aj) && (ab.center - aj).sqrMagnitude > 0.0001f) tail = (ab.center - aj).normalized;
                r.Join(abd, r.bodyRb, tail, TailSwing, TailSwing, 10f);
                for (int n = 1; n <= 4; n++) foreach (string s in new[] { "L", "R" })
                    {
                        string fn = "leg" + n + "_" + s + "_femur", sn = "leg" + n + "_" + s + "_shin";
                        Rigidbody f = r.Piece(bones[fn], FemurMass); Vector3 fd = r.Limb(bones[fn], fn, FemurRadius);
                        r.Join(f, r.bodyRb, fd, HipSwing, HipSwing, Twist);
                        Rigidbody sh = r.Piece(bones[sn], ShinMass); Vector3 sd = r.Limb(bones[sn], sn, ShinRadius);
                        r.Join(sh, f, sd, KneeSwing, KneeSide, Twist);
                        // bending about this axis (model space, the same in the femur's and shin's own space) takes the leg down
                        Vector3 outward = fd; outward.y = 0f; if (outward.sqrMagnitude < 0.0001f) outward = s == "L" ? Vector3.left : Vector3.right;
                        Vector3 bend = Vector3.Cross(Vector3.up, outward.normalized);
                        r.curls.Add(new Curl { Rb = f, Parent = r.bodyRb, Axis = bend, Knee = false });
                        r.curls.Add(new Curl { Rb = sh, Parent = f, Axis = bend, Knee = true });
                    }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Jumping Spider: the ragdoll could not be made (" + e.Message + ").");
                r.TakeOff(); Destroy(r);
                return null;
            }

            // its own pieces do not knock each other about, and players walk through it
            var cols = new List<Collider>();
            foreach (GameObject g in r.shapes) cols.AddRange(g.GetComponents<Collider>());
            for (int i = 0; i < cols.Count; i++) for (int j = i + 1; j < cols.Count; j++) Physics.IgnoreCollision(cols[i], cols[j], true);
            StartOfRound sor = StartOfRound.Instance;
            if (sor != null && sor.allPlayerScripts != null)
                foreach (PlayerControllerB p in sor.allPlayerScripts)
                {
                    if (p == null) continue;
                    foreach (Collider pc in p.GetComponentsInChildren<Collider>(true)) if (pc != null && !pc.isTrigger) foreach (Collider c in cols) Physics.IgnoreCollision(c, pc, true);
                }

            if (carry.magnitude > MostCarry) carry = carry.normalized * MostCarry;
            foreach (Rigidbody b in r.rbs) b.velocity = carry;
            if (sim)
            {
                Vector3 flat = push; flat.y = 0f;
                if (flat.sqrMagnitude < 0.01f) { float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f); flat = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
                flat.Normalize();
                // the whole spider is thrown (pushing only the body left the legs to soak it up): away, up, and turning over
                Vector3 v = carry + flat * KnockSpeed + Vector3.up * KnockUp, w = Vector3.Cross(Vector3.up, flat) * RollSpeed;   // the top goes the way it was pushed
                Vector3 mid = r.bodyRb.worldCenterOfMass;
                foreach (Rigidbody b in r.rbs) { b.velocity = v + Vector3.Cross(w, b.worldCenterOfMass - mid); b.angularVelocity = w; }
            }
            else
            {
                r.bodyRb.isKinematic = true;                       // follows the host's body; the rest flops from it
                List<Snap> got;
                if (early.TryGetValue(id, out got)) { r.snaps.AddRange(got); early.Remove(id); }
                Snap fin; if (earlyFinal.TryGetValue(id, out fin)) { r.hasFinal = true; r.final = fin; r.finalAt = Time.time; earlyFinal.Remove(id); }
            }
            ById[id] = r;
            Plugin.Dbg("Jumping Spider: goes limp (" + (sim ? "works out its fall" : "follows the host's body") + ", layer " + LayerMask.LayerToName(r.shapes[0].layer) + ", carried " + carry.magnitude.ToString("0.0") + " m/s).");
            return r;
        }

        // The physics settings here (drag, solver iterations, depenetration) are hand-set by testing in game.
        private Rigidbody Piece(Transform t, float mass)
        {
            Rigidbody b = t.gameObject.AddComponent<Rigidbody>();
            b.mass = mass; b.drag = 0.05f; b.angularDrag = 1.5f;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            b.solverIterations = 12; b.solverVelocityIterations = 4; b.maxDepenetrationVelocity = 2f;
            rbs.Add(b);
            return b;
        }

        private GameObject Shape(Transform on)
        {
            GameObject g = new GameObject("HungToDry_rag");
            g.layer = Layer();
            g.transform.SetParent(on, false);
            shapes.Add(g);
            return g;
        }

        // a box round the part, made a bit smaller so the hairs do not prop it up
        private void Box(Transform on, string part, float shrink)
        {
            Bounds b; Vector3 j;
            if (!JumperModel.BoundsOf(part, out b) || !JumperModel.JointOf(part, out j)) throw new Exception("no shape for " + part);
            BoxCollider c = Shape(on).AddComponent<BoxCollider>();
            c.center = b.center - j; c.size = b.size * shrink; c.sharedMaterial = Grip();
        }

        // a capsule along the leg piece, joint to far end; returns that direction (the bone's own space)
        private Vector3 Limb(Transform on, string part, float radius)
        {
            Vector3 j, e;
            if (!JumperModel.JointOf(part, out j) || !JumperModel.EndOf(part, out e)) throw new Exception("no ends for " + part);
            Vector3 d = e - j; float len = d.magnitude;
            if (len < 0.01f) throw new Exception(part + " has no length");
            GameObject g = Shape(on);
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            CapsuleCollider c = g.AddComponent<CapsuleCollider>();
            c.direction = 1; c.radius = radius; c.height = Mathf.Max(len, radius * 2f); c.center = Vector3.up * (len * 0.5f);
            c.sharedMaterial = Grip();
            // a thin piece barely resists spinning about its own length, which made the shins shiver: give it a little more
            Rigidbody rb = on.GetComponent<Rigidbody>();
            if (rb != null) { rb.ResetInertiaTensor(); rb.inertiaTensor = Vector3.Max(rb.inertiaTensor, Vector3.one * (rb.inertiaTensor.magnitude * 0.15f)); }
            return d / len;
        }

        private void Join(Rigidbody piece, Rigidbody to, Vector3 along, float swing1, float swing2, float twist)
        {
            CharacterJoint j = piece.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = to;
            j.anchor = Vector3.zero;
            j.axis = along;
            Vector3 side = Vector3.Cross(along, Vector3.up); if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            j.swingAxis = side.normalized;
            j.lowTwistLimit = new SoftJointLimit { limit = -twist };
            j.highTwistLimit = new SoftJointLimit { limit = twist };
            j.swing1Limit = new SoftJointLimit { limit = swing1 };
            j.swing2Limit = new SoftJointLimit { limit = swing2 };
            j.enableProjection = true; j.projectionDistance = 0.05f; j.projectionAngle = 20f;
            joints.Add(j);
        }

        private static PhysicMaterial Grip()
        {
            if (grip == null) grip = new PhysicMaterial("HungToDry_jumper_rag") { dynamicFriction = 0.8f, staticFriction = 0.9f, bounciness = 0f, frictionCombine = PhysicMaterialCombine.Maximum, bounceCombine = PhysicMaterialCombine.Minimum };
            return grip;
        }

        // A layer that lands on the ground (floors, terrain, the ship) and that players do not bump into. Looked up once from the game's own
        // collision table; the players' own colliders are also told to ignore the pieces, in case nothing fits.
        private static int Layer()
        {
            if (layer != -2) return layer;
            int player = LayerMask.NameToLayer("Player");
            // before StartOfRound exists: Default plus layers 8 and 11, two of the ground layers in the game's collidersAndRoomMaskAndDefault
            int ground = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : (1 | 1 << 8 | 1 << 11);
            var order = new List<int>();
            foreach (string n in new[] { "PlayerRagdoll", "Enemies", "PhysicsObject", "Props", "Ignore Raycast" }) { int l = LayerMask.NameToLayer(n); if (l >= 0) order.Add(l); }
            for (int l = 0; l < 32; l++) if (!order.Contains(l) && LayerMask.LayerToName(l).Length > 0) order.Add(l);
            layer = 0;
            int fallback = -1;
            foreach (int l in order)
            {
                if (l == player) continue;                         // never on the players' own layer (their raycasts and enemies look for it)
                bool lands = true;
                for (int g = 0; g < 32; g++) if ((ground & (1 << g)) != 0 && LayerMask.LayerToName(g).Length > 0 && Physics.GetIgnoreLayerCollision(l, g)) { lands = false; break; }
                if (!lands) continue;
                if (fallback < 0) fallback = l;                    // lands; players are kept off it by IgnoreCollision
                if (player >= 0 && !Physics.GetIgnoreLayerCollision(l, player)) continue;
                layer = l; fallback = -1; break;
            }
            if (fallback >= 0) layer = fallback;
            Plugin.Dbg("Jumping Spider ragdoll: uses layer " + layer + " (" + LayerMask.LayerToName(layer) + ").");
            return layer;
        }

        private bool settling;
        private void FixedUpdate()
        {
            if (Frozen || bodyRb == null) return;
            CurlLegs();
            if (!settling && Time.time - began >= SettleAfter)
            {
                settling = true;
                foreach (Rigidbody b in rbs) if (b != null) { b.drag = SettleDrag; b.angularDrag = SettleSpin; }
            }
            if (sim)
            {
                float most = 0f; Rigidbody fastest = null;
                foreach (Rigidbody b in rbs) if (b != null && b.velocity.magnitude > most) { most = b.velocity.magnitude; fastest = b; }
                if (Time.time - began >= MostFor && fastest != null) Plugin.Dbg("Jumping Spider ragdoll: still moving at the time limit (" + fastest.name + " " + most.ToString("0.00") + " m/s, body spin " + bodyRb.angularVelocity.magnitude.ToString("0.00") + ").");
                if (most < StillSpeed && bodyRb.angularVelocity.magnitude < 0.6f) { if (stillSince < 0f) stillSince = Time.time; }
                else stillSince = -1f;
                if ((stillSince >= 0f && Time.time - stillSince >= StillFor) || Time.time - began >= MostFor)
                {
                    Send(true);
                    Freeze();
                }
                return;
            }
            // another game: the body goes where the host said, a moment behind
            if (bodyRb.isKinematic)
            {
                Snap at;
                if (hasFinal && (snaps.Count == 0 || snaps[snaps.Count - 1].T <= Time.time - PlayBehind)) at = final;
                else if (snaps.Count > 0) at = Between(Time.time - PlayBehind);
                else
                {
                    if (Time.time - began > LonelyAfter)               // nothing heard (an older host?): work it out here
                    {
                        bodyRb.isKinematic = false; sim = true; began = Time.time;
                        Plugin.Dbg("Jumping Spider: no body positions from the host, works out the fall itself.");
                    }
                    return;
                }
                bodyRb.MovePosition(at.P); bodyRb.MoveRotation(at.R);
            }
            if (hasFinal)
            {
                bool there = Vector3.Distance(bodyRb.position, final.P) < 0.01f;
                float most = 0f;
                foreach (Rigidbody b in rbs) if (b != null && b != bodyRb) most = Mathf.Max(most, b.velocity.magnitude);
                if (there && most < StillSpeed) { if (stillSince < 0f) stillSince = Time.time; } else stillSince = -1f;
                if ((stillSince >= 0f && Time.time - stillSince >= StillFor * 0.5f) || Time.time - finalAt >= ClientMostFor) Freeze();
            }
        }

        // every game: each leg piece is turned towards its curled-in pose relative to what it hangs from (a spring on its own spin only)
        private void CurlLegs()
        {
            // in over CurlIn, then let go once it is being slowed to a stop (a leg pressed against the ground otherwise keeps twitching)
            float age = Time.time - began;
            float k = Mathf.Clamp01(age / Mathf.Max(0.05f, CurlIn)) * (1f - Mathf.Clamp01((age - SettleAfter) / 0.5f));
            if (k <= 0f) return;
            foreach (Curl c in curls)
            {
                if (c.Rb == null || c.Parent == null) continue;
                Transform t = c.Rb.transform, up = t.parent;
                if (up == null) continue;
                Quaternion want = up.rotation * Quaternion.AngleAxis(c.Knee ? CurlKnee : CurlHip, c.Axis);
                Quaternion d = want * Quaternion.Inverse(t.rotation);
                float ang; Vector3 axis; d.ToAngleAxis(out ang, out axis);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang, -40f, 40f);
                if (float.IsNaN(axis.x) || Mathf.Abs(ang) < 0.01f) axis = Vector3.zero;
                Vector3 spin = c.Rb.angularVelocity - c.Parent.angularVelocity;
                c.Rb.AddTorque((axis * (ang * Mathf.Deg2Rad * CurlPull) - spin * CurlDamp) * k, ForceMode.Acceleration);
            }
        }

        private Snap Between(float t)
        {
            Snap a = snaps[0], b = snaps[0];
            for (int i = snaps.Count - 1; i >= 0; i--) if (snaps[i].T <= t) { a = snaps[i]; b = snaps[Mathf.Min(i + 1, snaps.Count - 1)]; break; }
            float k = b.T - a.T > 0.0001f ? Mathf.Clamp01((t - a.T) / (b.T - a.T)) : 1f;
            return new Snap { T = t, P = Vector3.Lerp(a.P, b.P, k), R = Quaternion.Slerp(a.R, b.R, k) };
        }

        private void Update()
        {
            if (!sim || Frozen || Time.time < nextSend) return;
            nextSend = Time.time + SendEvery;
            Send(false);
        }

        // host: where the body is. Positions go unreliable every 0.05 s (a lost one is soon replaced); the last one, where it comes to
        // rest, goes reliable.
        private void Send(bool last)
        {
            if (body == null) return;
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id); w.WriteValueSafe(body.position); w.WriteValueSafe(body.rotation); w.WriteValueSafe(last);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w, last ? Unity.Netcode.NetworkDelivery.ReliableSequenced : Unity.Netcode.NetworkDelivery.UnreliableSequenced);
                }
            }
            catch (Exception) { }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender)) return; // only the host sends body positions
                ulong id; Vector3 p; Quaternion q; bool last;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out p); reader.ReadValueSafe(out q); reader.ReadValueSafe(out last);
                Snap s = new Snap { T = Time.time, P = p, R = q };
                JumperRagdoll r;
                if (ById.TryGetValue(id, out r) && r != null)
                {
                    if (r.sim || r.Frozen) return;
                    if (last) { r.hasFinal = true; r.final = s; r.finalAt = Time.time; }
                    else { r.snaps.Add(s); if (r.snaps.Count > 40) r.snaps.RemoveAt(0); }
                    return;
                }
                // the death has not reached this game yet: keep them for when it does (40 snapshots = 2 s at 20 a second); more than 64
                // waiting for deaths that never arrived: throw them all away
                if (early.Count + earlyFinal.Count > 64) { early.Clear(); earlyFinal.Clear(); }
                if (last) earlyFinal[id] = s;
                else { List<Snap> l; if (!early.TryGetValue(id, out l)) early[id] = l = new List<Snap>(); l.Add(s); if (l.Count > 40) l.RemoveAt(0); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider body message failed: " + e.Message); }
        }

        // Lying still: the physics comes off and the model stays as it is, its origin moved under the body (so it is drawn and culled there).
        private void Freeze()
        {
            if (Frozen) return;
            Frozen = true;
            if (hasFinal && bodyRb != null) { body.SetPositionAndRotation(final.P, final.R); }
            Vector3 bp = body.position; Quaternion br = body.rotation;
            TakeOff();
            Transform m = transform;
            RestSpot = bp - Vector3.up * (0.7f * scale);
            m.position = RestSpot;
            body.SetPositionAndRotation(bp, br);
            StartOfRound s = StartOfRound.Instance;
            if (s != null && s.elevatorTransform != null && s.shipBounds != null && s.shipBounds.bounds.Contains(bp)) m.SetParent(s.elevatorTransform, true);   // rides with the ship
            if (skin != null) skin.updateWhenOffscreen = false;
            ById.Remove(id);
            Plugin.Dbg("Jumping Spider: the body lies still at " + bp.ToString("F2") + " after " + (Time.time - began).ToString("0.0") + " s.");
        }

        private void TakeOff()
        {
            foreach (Joint j in joints) if (j != null) DestroyImmediate(j);
            foreach (Rigidbody b in rbs) if (b != null) DestroyImmediate(b);
            foreach (GameObject g in shapes) if (g != null) DestroyImmediate(g);
            joints.Clear(); rbs.Clear(); shapes.Clear();
        }

        private void OnDestroy()
        {
            JumperRagdoll r;
            if (ById.TryGetValue(id, out r) && r == this) ById.Remove(id);
        }
    }
}
