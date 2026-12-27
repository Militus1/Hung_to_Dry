// The orb weaver's death (20 Dec, Militus: "a proper death animation", "no clipping into the floor"): it lets go and falls from wherever it was
// (ceiling web, silk line), tumbles onto its back, bounces once, and its legs curl up over its belly. Every game plays it from its own clock
// (the death is already synced), and every frame the lowest vertex of the whole model (legs and hair included) is held on or above the floor.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class OrbDeath
    {
        private const float Gravity = 14f, BounceSecs = 0.35f, BounceHeight = 0.12f, TumbleExtra = 0.3f, CurlSecs = 1.4f, Margin = 0.01f, LegWindow = 2.5f;
        private readonly Vector3 from; private readonly Quaternion rot0, rot1;
        private readonly float floorY, restY, startT, fallSecs;
        private readonly List<KeyValuePair<Transform, Vector3[]>> meshes = new List<KeyValuePair<Transform, Vector3[]>>();
        private float lift;

        // 'from' / 'rot0': where and how it hangs now; 'rot1': the pose it ends in (on its back); 'rest': the body origin's height above the floor when it lies there (a first guess, the floor check corrects it)
        internal OrbDeath(Transform body, Vector3 fromPos, Quaternion fromRot, Quaternion endRot, float floor, float rest)
        {
            from = fromPos; rot0 = fromRot; rot1 = endRot; floorY = floor; restY = floor + rest; startT = Time.time;
            float h = Mathf.Max(0f, fromPos.y - restY);
            fallSecs = Mathf.Sqrt(2f * h / Gravity);
            foreach (MeshFilter mf in body.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh != null && mr != null && mr.enabled) meshes.Add(new KeyValuePair<Transform, Vector3[]>(mf.transform, mf.sharedMesh.vertices));
            }
        }

        private float Age { get { return Time.time - startT; } }
        internal float Curl01 { get { return Mathf.SmoothStep(0f, 1f, Age / CurlSecs); } }
        private bool Checking { get { return Age < fallSecs + BounceSecs + LegWindow; } }

        // the body's place and turn now (before the floor check)
        internal void Pose(out Vector3 pos, out Quaternion rot)
        {
            float t = Age;
            float y = t < fallSecs ? from.y - 0.5f * Gravity * t * t
                    : Mathf.Lerp(Mathf.Min(from.y, restY), restY, Mathf.SmoothStep(0f, 1f, t / TumbleExtra)) + BounceHeight * Mathf.Abs(Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - fallSecs) / BounceSecs)));
            pos = new Vector3(from.x, y + lift, from.z);
            rot = Quaternion.Slerp(rot0, rot1, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.2f, fallSecs + TumbleExtra)));
        }

        // after the legs are posed: hold the lowest vertex of the model on or above the floor; moves the body by the difference (returns it)
        internal Vector3 Settle(Transform body)
        {
            if (!Checking) return Vector3.zero;
            float low = float.MaxValue;
            foreach (KeyValuePair<Transform, Vector3[]> m in meshes)
            {
                if (m.Key == null) continue;
                Matrix4x4 mx = m.Key.localToWorldMatrix;
                foreach (Vector3 v in m.Value) { float y = mx.m10 * v.x + mx.m11 * v.y + mx.m12 * v.z + mx.m13; if (y < low) low = y; }
            }
            if (low == float.MaxValue) return Vector3.zero;
            float newLift = Mathf.Max(0f, lift + (floorY + Margin - low));
            float raise = newLift - lift;
            lift = newLift;
            return Vector3.up * raise;
        }
    }
}
