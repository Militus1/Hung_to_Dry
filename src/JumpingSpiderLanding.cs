// The delivery drop ship, and the cruiser it can bring (host). Nothing in either landing hurts a jumper (the ship's KillTrigger
// leaves creatures alone, and the car ignores tiny ones), but one standing on the spot ends up inside the hull. So while it
// is coming down the spot counts like a meteor about to land (MeteorWatch asks here: it leaps clear, and nothing picks a
// spot there), and one walking back toward it waits at the edge until it is down.
using System;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // every frame, from MineUpdate
        private void LandingHold()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            Vector3 at; float r;
            if (!LandingWatch.Coming(out at, out r)) return;
            Vector3 off = transform.position - at; off.y = 0f;
            float d = off.magnitude;
            if (d >= r && d < r + LandingWatch.Edge && Vector3.Dot(agent.desiredVelocity, off) < 0f) agent.velocity = Vector3.zero;
        }
    }

    internal static class LandingWatch
    {
        internal static float Margin = 2f;       // tuning: metres kept beyond the hull
        internal static float Edge = 1.5f;       // tuning: walking in, it stops within this of the zone
        internal static float CarRadius = 7f;    // tuning: the cruiser hung under the ship
        private const float CarSettle = 2f;      // seconds after the ropes let go for the car to come to rest
        private const float Below = 14f, ShipBelow = 6f;   // the zone's floor, under the car's hook / the ship (the ground is above it)

        private static ItemDropship ship;
        private static float lookedAt = -10f;
        private static bool down;                               // this delivery's ship has touched down
        private static bool haveItem, haveCar;
        private static Vector3 itemAt, carAt;
        private static float itemR;

        // a delivery is on its way down: at = the middle of where it lands, r = how far from there is clear of it
        internal static bool Coming(out Vector3 at, out float r)
        {
            at = Vector3.zero; r = 0f;
            if (ship == null)
            {
                if (Time.time - lookedAt < 1f) return false;
                lookedAt = Time.time; ship = UnityEngine.Object.FindObjectOfType<ItemDropship>();
                haveItem = haveCar = false;
                if (ship == null) return false;
            }
            StartOfRound s = StartOfRound.Instance;
            if (!ship.deliveringOrder || s == null || s.inShipPhase) { down = false; return false; }
            if (ship.deliveringVehicle)
            {
                if (ship.untetheredVehicle && ship.shipTimer > CarSettle) return false;
                if (!haveCar) { float none; haveCar = Sample("ItemShipDeliverTruck", 5f, true, out carAt, out none); }
                at = carAt; r = CarRadius;
                return haveCar;
            }
            down |= ship.shipLanded;                            // (leaving, it is not "landed" any more but still delivering)
            if (down) return false;
            if (!haveItem) haveItem = Sample("ItemShipLand", float.MaxValue, false, out itemAt, out itemR);
            at = itemAt; r = itemR;
            return haveItem;
        }

        // Where the ship (or the car it hangs) is 'time' seconds into one of its clips, so the spot is known before it gets there
        // (and on any moon): the pose is sampled, read and put straight back.
        private static bool Sample(string name, float time, bool car, out Vector3 at, out float r)
        {
            at = Vector3.zero; r = 0f;
            try
            {
                Animator a = ship.shipAnimator;
                AnimationClip clip = Array.Find(a.runtimeAnimatorController.animationClips, c => c.name == name);
                if (clip == null) { Plugin.Dbg("Jumping Spider: the drop ship has no clip " + name + ": its landing spot is not known."); return false; }
                Transform[] all = a.GetComponentsInChildren<Transform>(true);
                var pos = new Vector3[all.Length]; var rot = new Quaternion[all.Length]; var active = new bool[all.Length];
                for (int i = 0; i < all.Length; i++) { pos[i] = all[i].localPosition; rot[i] = all[i].localRotation; active[i] = all[i].gameObject.activeSelf; }
                Collider[] cols = a.GetComponentsInChildren<Collider>(true);
                var on = new bool[cols.Length];
                for (int i = 0; i < cols.Length; i++) on[i] = cols[i].enabled;

                clip.SampleAnimation(a.gameObject, Mathf.Min(time, clip.length));
                if (car) { at = ship.deliverVehiclePoint.position + Vector3.down * Below; r = CarRadius; }
                else
                {
                    at = ship.transform.position; r = 6f;       // (if it has no box of its own)
                    BoxCollider b = ship.GetComponent<BoxCollider>();
                    if (b != null)
                    {
                        Vector3 h = b.size * 0.5f, mid = b.transform.TransformPoint(b.center);
                        Vector3 x = b.transform.TransformVector(h.x, 0f, 0f), y = b.transform.TransformVector(0f, h.y, 0f), z = b.transform.TransformVector(0f, 0f, h.z);
                        at.x = mid.x; at.z = mid.z;
                        r = new Vector2(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)).magnitude + Margin;
                    }
                    at.y -= ShipBelow;
                }

                for (int i = 0; i < all.Length; i++) { all[i].localPosition = pos[i]; all[i].localRotation = rot[i]; if (all[i].gameObject.activeSelf != active[i]) all[i].gameObject.SetActive(active[i]); }
                for (int i = 0; i < cols.Length; i++) cols[i].enabled = on[i];
                Plugin.Dbg("Jumping Spider: " + (car ? "the cruiser" : "the drop ship") + " will come down at " + at.ToString("F1") + " (clear beyond " + r.ToString("0.0") + " m).");
                return true;
            }
            catch (Exception e) { Plugin.Dbg("Jumping Spider: the drop ship's landing spot could not be read: " + e.Message); return false; }
        }
    }
}
