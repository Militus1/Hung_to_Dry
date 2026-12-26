// Stage 4 of the own-AI trapdoor spider: the catch. Spider-neutral (no SandSpiderAI carrier; only the bunker spider prefab is read for the cocoon look).
//
// Flow: the spider's hit starts the tug of war (TrapdoorGrip, the same messages the bunker-spider trapdoor uses; the victim's game
// runs it). If the victim loses, every game calls Begin: the player is wrapped with no carrier (Cocoon.Begin with no spider spawns
// the stand-in body and does the freeze, camera and timers), and the body is drawn to the burrow's mouth and down the tunnel on an
// anchor of our own. At the bottom it is marked as buried (MarkBuried: the dig-out spot) and hung (OnBodyHung: the death timer, so
// teammates can still dig them out); from then on Trapdoor.KeepUpright holds the cocoon upright in the tunnel as for the old trapdoor.
using System.Collections;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrapdoorCatch
    {
        internal const float ToMouthSecs = 0.6f;   // the body is drawn to the burrow's mouth
        internal static float WrapSecs { get { return SpoolBake.Length; } }   // held at its jaws and spun, as long as the bunker spider's wrap
        private const float MeshAt = 0.9f;         // when the cocoon appears in the wrap (as SandSpiderAI.turnBodyIntoWeb)
        internal const float DownSecs = 2.0f;      // ... then down the tunnel (the spider sinks over about the same time: TrapdoorSpiderAI.PullSecs)
        internal const float Depth = 1.5f;         // where the cocoon's middle ends up under the ground (as Trapdoor.KeepUpright)
        internal const string Tag = "[TDCATCH] ";

        // The bunker spider prefab carries the cocoon mesh and material (the vanilla wrap is SandSpiderAI.turnBodyIntoWeb's ChangeMesh).
        private static Mesh webMesh; private static Material webMat; private static bool webLooked;

        private static void FindWebLook()
        {
            if (webLooked) return;
            webLooked = true;
            EnemyType bt = BunkerSpiderType.Get();
            SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
            if (sp != null) { webMesh = sp.playerBodyWebMesh; webMat = sp.playerBodyWebMat; }
            Plugin.Log.LogInfo(Tag + "web look " + (webMesh != null && webMat != null ? "found ('" + webMesh.name + "')." : "NOT found: the dragged body stays unwrapped."));
        }

        // Turns the stand-in body into the cocoon (the same mesh and material the bunker spider wraps with).
        internal static void Wrap(DeadBodyInfo body)
        {
            FindWebLook();
            if (body == null || webMesh == null || webMat == null || Webbing.IsWrapped(body)) return;
            body.ChangeMesh(webMesh, webMat);
            Plugin.Log.LogInfo(Tag + "stand-in body wrapped: " + Webbing.IsWrapped(body) + ".");
        }

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        // Runs on EVERY game when the victim lost the tug of war (TrapdoorGrip.Apply).
        internal static void Begin(PlayerControllerB victim, TrapdoorSpiderAI spider)
        {
            if (victim == null || spider == null) return;
            Cocoon.Begin(victim, null);
            CocoonState st;
            if (!Cocoon.ActiveStates.TryGetValue((int)victim.playerClientId, out st) || st == null) { Plugin.Log.LogInfo(Tag + "no wrap for player " + victim.playerClientId + " (already caught by something else?)."); return; }
            st.Catcher = "trapdoor";
            Plugin.Log.LogInfo(Tag + "player " + victim.playerClientId + " is being dragged under at " + spider.Home.ToString("F1") + ".");
            CocoonRunner.Run(Drag(st, spider));
            CocoonRunner.Run(FreeIfKilled((int)victim.playerClientId, st, spider));
        }

        // Host: the spider is killed before it has its catch underground, so they go free (Militus 23 Dec 2026). The host's release
        // reaches every game, and the drag there stops with the cocoon. Once buried it is the ordinary dig-out.
        private static IEnumerator FreeIfKilled(int id, CocoonState st, TrapdoorSpiderAI spider)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) yield break;
            while (spider != null && Alive(id, st) && !st.Buried)
            {
                if (spider.isEnemyDead)
                {
                    Plugin.Log.LogInfo(Tag + "the spider is dead: player " + id + " goes free.");
                    CocoonNet.RequestRelease(id);
                    yield break;
                }
                yield return null;
            }
        }

        private static bool Alive(int id, CocoonState st)
        {
            CocoonState now;
            return st.Player != null && !st.Player.isPlayerDead && Cocoon.ActiveStates.TryGetValue(id, out now) && now == st;
        }

        // Where the catch is held right now: under the spider's jaws while they are above the ground, else over the burrow's mouth.
        private static Vector3 HeldAt(TrapdoorSpiderAI spider, Vector3 top)
        {
            Vector3 jaws;
            return spider != null && spider.JawsAt(out jaws) ? jaws + Vector3.down * 0.3f : top;
        }

        private static IEnumerator Drag(CocoonState st, TrapdoorSpiderAI spider)
        {
            Vector3 mouth = spider.Home;
            PlayerControllerB p = st.Player;
            int id = (int)p.playerClientId;
            for (float w = 0f; p.deadBody == null && w < 3f; w += Time.deltaTime)
            {
                if (!Alive(id, st)) yield break;
                yield return null;
            }
            DeadBodyInfo body = p.deadBody;
            if (body == null || body.bodyParts == null || body.bodyParts.Length < 6) { Plugin.Log.LogWarning(Tag + "player " + id + " has no stand-in body to drag."); yield break; }

            GameObject go = new GameObject("HungToDry_TrapdoorDrag");
            Transform a = go.transform;
            a.position = body.bodyParts[5].transform.position;
            Trapdoor.NoCollide(body);                 // so it can go down through the ground
            body.SetBodyPartsKinematic(false);
            body.attachedTo = a; body.attachedLimb = body.bodyParts[5]; body.matchPositionExactly = true;

            Vector3 from = a.position, top = mouth + Vector3.up * 0.6f, bottom = new Vector3(mouth.x, mouth.y - Depth, mouth.z);
            for (float t = 0f; t < ToMouthSecs && Alive(id, st) && body != null; t += Time.deltaTime) { a.position = Vector3.Lerp(from, HeldAt(spider, top), Ease(t / ToMouthSecs)); yield return null; }
            // Spun up in its jaws, the way the bunker spider does it: the legs work (TrapdoorSpiderPose) and the body rolls level
            // across its mouth, the cocoon appearing part way. Cut short if the spider is killed.
            Rigidbody hung = body != null ? body.attachedLimb : null;
            if (body != null && body.bodyParts.Length > 6 && Alive(id, st) && spider != null && !spider.isEnemyDead)
            {
                body.attachedLimb = body.bodyParts[6];       // the part the bunker spider holds, so it turns the same way
                spider.StartWrap();
                bool meshOn = false;
                float spun = 0f;
                Plugin.Log.LogInfo(Tag + "wrap starts, held " + (HeldAt(spider, top).y - spider.Home.y).ToString("0.00") + " m above the burrow.");
                for (float t = 0f; t < WrapSecs && Alive(id, st) && body != null && spider != null && !spider.isEnemyDead; t += Time.deltaTime)
                {
                    a.position = HeldAt(spider, top);
                    spun = SpoolBake.RollAt(t);
                    if (!meshOn && t >= MeshAt) { meshOn = true; Wrap(body); }
                    // Held stiff only once it is a cocoon: stiffening puts the bones at the ragdoll's rest pose, a T-pose.
                    if (meshOn) WrapSpin.Hold(body, spider.Across, spun);
                    yield return null;
                }
                if (body != null)
                {
                    // bodyParts: 0 the head, 3 and 4 the shins
                    Vector3 len = body.bodyParts[0].transform.position - (body.bodyParts[3].transform.position + body.bodyParts[4].transform.position) * 0.5f;
                    Plugin.Log.LogInfo(Tag + "wrap ends: rolled " + spun.ToString("0") + " deg, body " + Mathf.Abs(90f - Vector3.Angle(len, Vector3.up)).ToString("0") + " deg off level.");
                    if (!meshOn) { body.attachedLimb = hung; a.position = hung.position; }
                }
            }
            // It stays stiff and level across the jaws all the way down, and while it is buried (released when it is let go).
            Vector3 across = spider != null ? spider.Across : Vector3.right;
            if (Alive(id, st) && body != null) Wrap(body);   // (if the wrap was cut short)
            for (float t = 0f; t < DownSecs && Alive(id, st) && body != null; t += Time.deltaTime)
            {
                a.position = Vector3.Lerp(HeldAt(spider, top), bottom, Ease(t / DownSecs));
                if (Webbing.IsWrapped(body)) WrapSpin.Hold(body, across, 0f);
                yield return null;
            }

            if (!Alive(id, st) || body == null) { WrapSpin.Release(body); UnityEngine.Object.Destroy(go); yield break; }
            st.Jaws = spider;
            a.position = bottom;
            Trapdoor.MarkBuried(body, mouth, null);   // the dig spot, on every game
            Cocoon.OnBodyHung(body, null);            // the death timer, the rescue code now sees a hung cocoon
            Plugin.Log.LogInfo(Tag + "player " + id + " is buried at " + mouth.ToString("F1") + ".");

            // Trapdoor.KeepUpright swaps in its own anchor for the buried cocoon; ours is only the hang point until it does.
            while (Alive(id, st) && body != null && body.attachedTo == a) yield return new WaitForSeconds(0.5f);
            UnityEngine.Object.Destroy(go);
            // (a victim who dies down there is still held in the burrow: StillThere)
            while (body != null && st.Buried && Cocoon.StillThere(st)) yield return null;
            WrapSpin.Release(body);
        }
    }
}
