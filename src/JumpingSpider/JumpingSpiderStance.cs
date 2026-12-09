// The jumping spider's body carried on its feet (Matthew, 7 Dec 2026: procedural walking, after the article on the Unity spider whose
// body height and tilt come from where its feet are). Before this the body was always held level at the height the navigation put it,
// so on a slope or a step the uphill legs folded up and the downhill ones stretched. Now, standing or walking on the ground, the model
// is tipped to the plane its eight feet are on (front pairs against back pairs, left feet against right feet) and raised or lowered to
// their mean height. Every game works it out for itself from its own legs: nothing is sent over the network.
// It only turns and lifts the model under the spider's own transform, which stays upright where the navigation and the network put it.
// It fades out while the spider is in the air, riding on a head, perched on a trunk or wall, or on the ship's floor.
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class SpiderStance
    {
        // tuning, live with the kit: 'set SpiderStance.MaxTilt 20'
        internal static bool On = true;
        internal static float MaxTilt = 28f;        // degrees the body is tipped at most
        internal static float MaxLift = 0.35f;      // metres the body is raised or lowered at most
        internal static float Follow = 7f;          // how quickly it settles to the feet (per second; higher = quicker)
        internal static float LetGoLift = 1.2f;     // per second: how quickly the height is given back when it lets go (a leap): slowly, over the
                                                    // leap, so the body does not pop up to where the navigation holds it as it takes off
        internal static float LastTilt, LastLift;   // read-out for the test kit

        private readonly Transform model, root;
        private readonly SpiderLegs legs;
        private float w, wLift;                     // how far the tilt and the lift are applied (0 = level, 1 = fully on the feet)
        private Quaternion tilt = Quaternion.identity;
        private float lift;

        internal SpiderStance(Transform model, SpiderLegs legs) { this.model = model; this.legs = legs; root = model != null ? model.parent : null; }

        // Every frame, after the legs.
        internal void Tick()
        {
            if (model == null || root == null || legs == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            bool ground = On && legs.AirW < 0.05f && legs.LatchW < 0.05f && legs.PerchW < 0.05f && !(legs.Carrier != null && legs.FlatFloor.HasValue);
            Vector3 up = root.up, ltr, btf; float h;
            Quaternion want = Quaternion.identity; float wantLift = 0f;
            if (ground && legs.FootPlane(root.position, up, out ltr, out btf, out h))
            {
                Vector3 n = Vector3.Cross(btf, ltr);
                if (n.sqrMagnitude > 1e-6f && Vector3.Dot(n, up) > 0f)
                {
                    Vector3 local = Quaternion.Inverse(root.rotation) * n.normalized;
                    Quaternion full = Quaternion.FromToRotation(Vector3.up, local);
                    float angle = Quaternion.Angle(Quaternion.identity, full);
                    want = angle > MaxTilt ? Quaternion.Slerp(Quaternion.identity, full, MaxTilt / angle) : full;
                }
                // the lift is along the spider's own up, in metres
                wantLift = Mathf.Clamp(h, -MaxLift, MaxLift);
            }
            else ground = false;
            float k = 1f - Mathf.Exp(-Follow * dt);
            w = Mathf.MoveTowards(w, ground ? 1f : 0f, (ground ? 2f : 8f) * dt);   // the tilt: quick to let go (a leap), slower to take hold
            wLift = Mathf.MoveTowards(wLift, ground ? 1f : 0f, (ground ? 2f : LetGoLift) * dt);
            tilt = Quaternion.Slerp(tilt, want, k);
            if (ground) lift = Mathf.Lerp(lift, wantLift, k);   // (letting go, the last height is kept and faded out by wLift)
            Quaternion r = Quaternion.Slerp(Quaternion.identity, tilt, w);
            model.localRotation = r;
            model.position = root.position + up * (lift * wLift);   // (in world metres, whatever the transform's scale)
            LastTilt = Quaternion.Angle(Quaternion.identity, r); LastLift = lift * wLift;
        }

        // Dead or switched off: level, as modelled.
        internal void Rest()
        {
            w = wLift = 0f; tilt = Quaternion.identity; lift = 0f;
            if (model != null) { model.localRotation = Quaternion.identity; model.localPosition = Vector3.zero; }
        }
    }
}
