// Death poses of the bunker-spider family (20 Dec, Militus: "check all spiders have appropriate death poses that dont fall into the floor").
// What the game does (SandSpiderAI.KillEnemy / LateUpdate): a dead spider is left exactly where it was, stood upright, and the SpiderDie clip plays on its
// bones. Two things go wrong:
//   1. one that dies up a ceiling or a tree stays up there (our height offset is dropped but the model is never brought down);
//   2. the clip leaves the long legs stretched out and down: on any floor (flat, ramp) leg tips end up to 1.3 m under it, while the body itself rests fine.
//      Raising the whole body for the leg tips (as the orb weaver does) would leave it floating on its toes, so only the legs are fixed.
// What this does, every frame while dead (each game on its own clock; the death itself is already synced): the body falls under gravity until it is at rest
// height on the floor under it and is lifted if it ever sits too low; the rig's leg inverse kinematics is put back on so the game's own solver folds the
// legs in under the body, with the knee hints pushed up and out so the knees bend above the floor.
// Another mod's spider variant (PlainSpider) is left alone.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace SpiderCocoon
{
    internal static class DeadPose
    {
        private const float RollSeconds = 0.4f;
        private const float Gravity = 14f, BodyRest = 0.55f, BodyMin = 0.45f, Window = 8f, HintOut = 1.0f, HintUp = 1.0f;

        private sealed class St
        {
            public float Since, FallV;
            public bool Landed, Done, Rolling;
            public Quaternion From, To, Rot;
            public Transform Abdomen;
            public List<TwoBoneIKConstraint> IKs;
            public List<Rig> Rigs;
        }
        private static readonly Dictionary<int, St> All = new Dictionary<int, St>();

        // After the other frame work, for every bunker spider (living ones return at once).
        internal static void Tick(SandSpiderAI s)
        {
            if (s == null || !s.isEnemyDead || s.meshContainer == null || TarantulaSpider.Is(s)) return;
            int id = s.GetInstanceID();
            St st;
            if (!All.TryGetValue(id, out st))
            {
                st = new St { Since = Time.time };
                All[id] = st;
                // Killed upside down or head down on a trunk: the game has just stood it upright in one frame. Put the roll back
                // and turn it over as it falls. Each game does this itself.
                Quaternion rolled;
                if (Ceiling.RolledJustNow(s, out rolled))
                {
                    st.Rolling = true; st.From = st.Rot = rolled;
                    st.To = s.meshContainer.rotation;
                    s.meshContainer.rotation = rolled;
                }
            }
            if (st.Done) return;
            float age = Time.time - st.Since;
            if (age > Window || PlainSpider.Is(s)) { st.Done = true; return; }

            Transform m = s.meshContainer;
            if (st.IKs == null)
            {
                st.IKs = new List<TwoBoneIKConstraint>(m.GetComponentsInChildren<TwoBoneIKConstraint>(true));
                st.Rigs = new List<Rig>(m.GetComponentsInChildren<Rig>(true));
                foreach (Transform t in m.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Abdomen") st.Abdomen = t;
            }

            // The roll: about the point 1 m above the model's feet, as the climb turns it (Ceiling.ApplyRoll). The game stands a
            // dead spider upright again every frame, so the turn is set afresh each time from our own record.
            if (st.Rolling)
            {
                Quaternion r = Quaternion.Slerp(st.From, st.To, Mathf.SmoothStep(0f, 1f, age / RollSeconds));
                m.position += st.Rot * Vector3.up - r * Vector3.up;
                m.rotation = r;
                st.Rot = r;
                if (age >= RollSeconds) st.Rolling = false;
            }

            // 1. the body: fall to its rest height over the floor under it, never sit lower than BodyMin
            Vector3 bodyAt = st.Abdomen != null ? st.Abdomen.position : m.position + Vector3.up * 0.5f;
            float bodyFloor = GroundUnder(bodyAt, bodyAt.y + 0.8f);
            if (!float.IsNaN(bodyFloor))
            {
                float clear = bodyAt.y - bodyFloor, moved = 0f;
                if (clear > BodyRest + 0.05f && !st.Landed)
                {
                    st.FallV += Gravity * Time.deltaTime;
                    moved = -Mathf.Min(st.FallV * Time.deltaTime, clear - BodyRest);
                }
                else
                {
                    st.Landed = true;
                    if (clear < BodyMin) moved = BodyMin - clear;
                }
                if (moved != 0f) m.position += Vector3.up * moved;
            }

            // 2. the legs
            if (st.Abdomen != null) Tuck(m, st, Mathf.SmoothStep(0f, 1f, age), bodyAt);
        }

        // The rig's leg inverse-kinematics is off once the spider is dead (the death clip then leaves the legs stretched out). Turned back on, the game's own two-bone solver folds
        // each leg to its foot target. The death clip animates the foot targets themselves, so a few feet can still end under the floor; the knee hints are not animated:
        // they are pushed up and out so the knees bend above the floor. f: 0 = as the clip left it, 1 = fully tucked.
        private static void Tuck(Transform m, St st, float f, Vector3 centre)
        {
            foreach (Rig r in st.Rigs) if (r != null) r.weight = Mathf.Max(r.weight, f);
            foreach (TwoBoneIKConstraint c in st.IKs)
            {
                if (c == null) continue;
                c.weight = Mathf.Max(c.weight, f);
                Transform hint = c.data.hint, root = c.data.root;
                if (hint == null || root == null) continue;
                Vector3 o = root.position - centre; o.y = 0f;
                o = o.sqrMagnitude > 1e-6f ? o.normalized : m.forward;
                hint.position = Vector3.Lerp(hint.position, centre + o * HintOut + Vector3.up * HintUp, f);
            }
        }

        // The ground height under a point: a ray straight down from above it (from rayTop when the point has sunk in under the floor). NaN = none.
        private static float GroundUnder(Vector3 p, float rayTop)
        {
            int mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : ~0;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(p.x, Mathf.Max(p.y + 1.5f, rayTop), p.z), Vector3.down, out hit, 120f, mask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return float.NaN;
        }
    }
}
