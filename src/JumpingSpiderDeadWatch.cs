// A dead jumping spider and the floor (20 Dec, Militus: "check all spiders have appropriate death poses that dont fall into the floor").
// JumperFloor measures how far the lowest point of the skinned model (legs, fur layers, abdomen, palps) is from the floor straight under it.
// JumperDeadWatch (stiff pose only) sets the model down on the floor after the death.
using UnityEngine;

namespace SpiderCocoon
{
    internal static class JumperFloor
    {
        private static Mesh buffer;

        // How far the model's lowest vertex is above the floor under it (negative = through the floor), where it is, and which vertex.
        internal static bool Gap(SkinnedMeshRenderer skin, Transform model, out float gap, out Vector3 lowest, out int vertex)
        {
            gap = 0f; lowest = Vector3.zero; vertex = -1;
            if (skin == null) return false;
            if (buffer == null) buffer = new Mesh { name = "HungToDry_jumper_floorcheck" };
            skin.BakeMesh(buffer, true);
            Matrix4x4 mx = skin.transform.localToWorldMatrix;
            Vector3[] vs = buffer.vertices;
            float low = float.MaxValue;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 p = mx.MultiplyPoint3x4(vs[i]);
                if (p.y < low) { low = p.y; lowest = p; vertex = i; }
            }
            if (vertex < 0) return false;
            StartOfRound s = StartOfRound.Instance;
            int mask = s != null ? s.collidersAndRoomMaskAndDefault : ~0;
            float floor = float.NegativeInfinity;
            foreach (RaycastHit h in Physics.RaycastAll(lowest + Vector3.up * 1.2f, Vector3.down, 6f, mask, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.transform.IsChildOf(model)) continue;     // not the spider's own pieces
                if (h.collider.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>() != null) continue;
                if (h.point.y > floor) floor = h.point.y;
            }
            if (float.IsNegativeInfinity(floor)) return false;
            gap = low - floor;
            return true;
        }
    }

    internal sealed class JumperDeadWatch : MonoBehaviour
    {
        private const float WatchSecs = 14f, Margin = 0.01f;
        private SkinnedMeshRenderer skin;
        private float began;
        private bool placed;
        private float lastK;
        private const float TipOver = 0.3f;   // s: it rolls over on to its back instead of being there at once

        // The stiff pose (nothing else moves it): the model is set down so that its lowest point is 1 cm above the floor, and only ever lifted after that.
        // A ragdoll sets itself down (JumpingSpiderRagdoll), so nothing is watched for it.
        internal static void Begin(GameObject model)
        {
            if (model == null || model.GetComponent<JumperDeadWatch>() != null) return;
            SkinnedMeshRenderer s = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (s == null) return;
            JumperDeadWatch w = model.AddComponent<JumperDeadWatch>();
            w.skin = s; w.began = Time.time;
        }

        private void LateUpdate()
        {
            if (skin == null || Time.time - began >= WatchSecs) { Destroy(this); return; }
            float k = Mathf.Clamp01((Time.time - began) / TipOver);
            transform.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, 0f, 180f), k * k);
            if (lastK < 1f) placed = false;   // (turning, or just done: set it down afresh, the last turn too)
            lastK = k;
            float gap; Vector3 at; int vi;
            if (!JumperFloor.Gap(skin, transform, out gap, out at, out vi)) return;
            if (!placed || gap < Margin)
            {
                transform.position += Vector3.up * (Margin - gap);
                placed = true;
            }
        }
    }
}
