// Whatever is in the jumping spider's mouth: tulip snakes it took off a player, or a manticoil it caught. Each dies in its fangs, rides
// there through the leap and the landing, and after a while is let go onto the ground. The host says what was taken; every game then
// holds it at its own drawn spider's mouth.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    // notes when a tulip snake gets on to somebody, so a spider can leave a fresh one alone for a while
    [HarmonyLib.HarmonyPatch(typeof(FlowerSnakeEnemy), nameof(FlowerSnakeEnemy.SetClingToPlayer))]
    internal static class JumpingSpiderClingPatch
    {
        private static void Postfix(FlowerSnakeEnemy __instance) { JumpingSpiderAI.NoteCling(__instance); }
    }

    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit (each game): 'set JumpingSpiderAI.HoldFor 10'
        internal static float HoldFor = 6f;                       // seconds a snake stays in the mouth
        internal static float GripDown = 0.27f, GripAhead = 0.58f;    // the grip, from the middle of the body (model units)
        internal static float GripYaw = 90f;                      // 90 = the snake lies crosswise in the fangs
        internal const string GrabName = "HungToDry.JumpingSpiderGrab";

        private sealed class Held { public EnemyAI Prey; public float Until; }
        private readonly List<Held> held = new List<Held>();
        private Transform jaw;

        // host: take these into the mouth, and tell the others
        private void Grab(List<EnemyAI> caughtOnes, float time)
        {
            foreach (EnemyAI f in caughtOnes) Hold(f, time);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                foreach (EnemyAI f in caughtOnes)
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(f.NetworkObjectId); w.WriteValueSafe(time);
                        nm.CustomMessagingManager.SendNamedMessageToAll(GrabName, w);
                    }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: could not tell the others about the snake: " + e.Message); }
        }

        internal static void OnGrab(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id, snake; float time;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out snake); reader.ReadValueSafe(out time);
                JumpingSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner) return;
                EnemyAI f = Net.Find<EnemyAI>(snake);
                if (f != null) a.Hold(f, Mathf.Clamp(time, 0.5f, 60f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider snake message failed: " + e.Message); }
        }

        private void Hold(EnemyAI f, float time)
        {
            foreach (Held h in held) if (h.Prey == f) return;
            MouthFall was = f.GetComponent<MouthFall>(); if (was != null) UnityEngine.Object.Destroy(was);   // caught again on its way down
            held.Add(new Held { Prey = f, Until = Time.time + time });
        }

        // where the middle of it is drawn, whatever pose its death left it in
        private static Vector3 Middle(EnemyAI f)
        {
            Vector3 sum = Vector3.zero; int n = 0;
            if (f.skinnedMeshRenderers != null)
                foreach (SkinnedMeshRenderer r in f.skinnedMeshRenderers)
                {
                    if (r == null) continue;
                    foreach (Transform b in r.bones) if (b != null) { sum += b.position; n++; }
                    if (n > 0) break;
                }
            return n > 0 ? sum / n : f.transform.position;
        }

        private Transform Jaw()
        {
            if (jaw == null && model != null)
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) if (t.name == "body") { jaw = t; break; }
            return jaw;
        }

        // every game, from LateUpdate, after the body has been posed
        private void CarryDraw()
        {
            if (life != null) life.Holding = held.Count > 0 || locust != null || SpiderFetch.Carrying(this);
            if (SpiderFetch.Carrying(this)) SpiderFetch.Place();
            LocustDraw();
            if (held.Count == 0) return;
            Transform b = Jaw();
            for (int i = held.Count - 1; i >= 0; i--)
            {
                Held h = held[i];
                if (h.Prey == null) { held.RemoveAt(i); continue; }
                if (isEnemyDead || b == null || Time.time >= h.Until) { LetGo(h.Prey); held.RemoveAt(i); continue; }
                // more than one: side by side
                float aside = held.Count > 1 ? (i - (held.Count - 1) * 0.5f) * 0.16f : 0f;
                Vector3 grip = b.TransformPoint(new Vector3(aside, -GripDown - Mathf.Abs(aside) * 0.3f, GripAhead));
                Transform s = h.Prey.transform;
                s.rotation = b.rotation * Quaternion.Euler(0f, GripYaw + aside * 120f, 0f);
                Shift(h.Prey, grip - Middle(h.Prey));
            }
        }

        // move it (a manticoil's corpse is a physics body of its own, which has to come along and stay still)
        private static void Shift(EnemyAI e, Vector3 by)
        {
            DoublewingAI bird = e as DoublewingAI;
            Rigidbody rb = bird != null ? bird.birdRigidbody : null;
            e.transform.position += by;
            if (rb != null)
            {
                rb.isKinematic = true;
                if (!rb.transform.IsChildOf(e.transform)) rb.transform.position += by;
                rb.position = rb.transform.position;
            }
            e.serverPosition = e.transform.position;
        }

        // dropped: onto the ground under the mouth
        private void LetGo(EnemyAI f)
        {
            Transform s = f.transform;
            Vector3 over = Middle(f) + Vector3.up * 0.5f; RaycastHit hit;
            Vector3 down = Physics.Raycast(over, Vector3.down, out hit, 40f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(over.x, transform.position.y, over.z);
            MouthFall fall = f.gameObject.AddComponent<MouthFall>();
            fall.Prey = f; fall.From = Middle(f); fall.To = down + Vector3.up * 0.05f;
        }

        // Falls from the mouth to the ground over a few frames, turning level as it goes. On the prey, so it lands even if the spider is gone.
        private sealed class MouthFall : MonoBehaviour
        {
            internal EnemyAI Prey; internal Vector3 From, To;
            private float began; private Quaternion turned;
            private void Start() { began = Time.time; turned = transform.rotation; }
            private void LateUpdate()
            {
                if (Prey == null) { Destroy(this); return; }
                float drop = Mathf.Max(0.05f, From.y - To.y);
                float k = Mathf.Clamp01((Time.time - began) / Mathf.Clamp(Mathf.Sqrt(2f * drop / 9.8f), 0.1f, 0.8f));
                Prey.transform.rotation = Quaternion.Slerp(turned, Quaternion.Euler(0f, turned.eulerAngles.y, 0f), k);
                Vector3 at = Vector3.Lerp(From, To, k); at.y = Mathf.Lerp(From.y, To.y, k * k);
                Shift(Prey, at - Middle(Prey));
                if (k >= 1f) Destroy(this);
            }
        }

    }
}
