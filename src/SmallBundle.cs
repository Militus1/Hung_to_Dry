// The catch wrapped up: once the spider has bitten small prey (SmallPrey), the dead creature is swapped for a small round
// cocoon that shrinks away as the spider eats it. Drawing only, and every game does its own from the meal message.
// A meal cut short (a player comes first, or the spider dies) leaves the cocoon lying there. Log tag [ROUNDCOCOON].
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class SmallBundle : MonoBehaviour
    {
        internal static float WrapAfter = 0.7f;    // after the bite: long enough to see the prey die
        internal static float ShrinkSeconds = 2f;  // the last part of the meal, while it is eaten

        private static readonly ConditionalWeakTable<EnemyAI, SmallBundle> Made = new ConditionalWeakTable<EnemyAI, SmallBundle>();

        private SandSpiderAI spider;
        private EnemyAI prey;
        private float wrapAt, eatenAt, length;
        private Vector3 floor;                     // where the cocoon lies and which way, as the spider's game saw it
        private float yaw;
        private Vector3 size;                      // of the finished cocoon object
        private MeshRenderer drawn;
        private bool done;                        // eaten, or left lying

        // Safe to call twice for one meal (the spider's own game also gets its message back from the host).
        internal static void Begin(SandSpiderAI s, EnemyAI e, Vector3 floor, float yaw)
        {
            SmallBundle b;
            if (s == null || e == null || (Made.TryGetValue(e, out b) && b != null)) return;
            b = new GameObject("HungToDry.SmallBundle").AddComponent<SmallBundle>();
            b.spider = s; b.prey = e; b.floor = floor; b.yaw = yaw;
            b.wrapAt = Time.time + WrapAfter; b.eatenAt = Time.time + SmallPrey.EatSeconds;
            b.length = e is CentipedeAI ? 0.5f : e is FlowerSnakeEnemy ? 0.35f : 0.6f;
            Made.Remove(e); Made.Add(e, b);
        }

        internal static Vector3 FloorUnder(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out hit, 4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                ? hit.point : at;
        }

        private void LateUpdate()
        {
            if (prey == null) { Destroy(gameObject); return; }   // the corpse is gone (end of the round)
            if (done) return;
            if (drawn == null)
            {
                if (Time.time < wrapAt) return;
                if (!prey.isEnemyDead)                           // the news of the death is still on its way
                {
                    if (Time.time >= eatenAt) Destroy(gameObject);
                    return;
                }
                if (!Wrap()) { Destroy(gameObject); return; }
            }
            if (spider == null || spider.isEnemyDead || spider.currentBehaviourStateIndex == 2) { done = true; return; }
            float left = eatenAt - Time.time;
            if (left <= 0f)
            {
                drawn.forceRenderingOff = true;                  // eaten: the corpse stays hidden, so this object can stay too
                done = true;
                Plugin.Log.LogInfo("[ROUNDCOCOON] the cocoon is eaten.");
                return;
            }
            transform.localScale = size * Mathf.Clamp01(left / ShrinkSeconds);
        }

        private bool Wrap()
        {
            EnemyType bt = BunkerSpiderType.Get();
            SandSpiderAI look = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
            if (look == null || look.playerBodyWebMat == null) return false;
            Mesh mesh = RoundCocoon.Get();
            if (mesh == null) mesh = look.playerBodyWebMesh;
            if (mesh == null) return false;

            // lay the mesh's longest side flat, its middle half its thickness above the floor
            Vector3 sz = mesh.bounds.size;
            Quaternion flat = Quaternion.identity;
            float thick = sz.y;
            if (sz.y > sz.x && sz.y > sz.z) { flat = Quaternion.Euler(90f, 0f, 0f); thick = sz.z; }
            float k = RoundCocoon.ScaleFor(mesh, length);
            size = Vector3.one * k;
            GameObject body = new GameObject("Mesh");
            body.transform.SetParent(transform, false);
            body.transform.localPosition = -mesh.bounds.center;
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            drawn = body.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = look.playerBodyWebMat;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * flat;
            transform.localScale = size;
            transform.position = floor + Vector3.up * (thick * k * 0.5f);

            HidePrey();
            Plugin.Log.LogInfo("[ROUNDCOCOON] wrapped the " + prey.enemyType.enemyName + ": " + length + " m cocoon at " + transform.position.ToString("F1") + ".");
            return true;
        }

        private void HidePrey()
        {
            foreach (Renderer r in prey.GetComponentsInChildren<Renderer>(true))
                if (r != null && r.GetComponentInParent<GrabbableObject>() == null) r.forceRenderingOff = true;   // never an item it carried
            foreach (ScanNodeProperties node in prey.GetComponentsInChildren<ScanNodeProperties>(true))
                if (node != null) node.gameObject.SetActive(false);
        }
    }
}
