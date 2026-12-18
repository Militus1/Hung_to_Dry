// The funnel web spider's catch. Spider-neutral like TrapdoorCatch, but for a wall nest and in the order Matthew asked for
// (15 Dec 14:24): the victim is dragged in HEAD FIRST and UNWRAPPED, and wrapped only once inside the tunnel.
//
// Flow: the tug of war (TrapdoorGrip) is lost -> every game runs Begin = Cocoon.Begin(victim, null) (stand-in body, freeze, camera) and
// marks the state Funnel. The stand-in is held by its HEAD on an anchor of our own that goes to the sheet and into the tunnel (the body
// trails behind); inside, it is wrapped (ChangeMesh to the bunker spider's cocoon look) and hung leaning against the back wall, head deep;
// then MarkHung: Buried flag + DigSpot in front of the sheet (so the existing rescue code, prompt and timers work), OnBodyHung (45 s timer).
using System.Collections;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class FunnelCatch
    {
        internal const float ToMouthSecs = 0.6f;   // the head is drawn to the sheet
        internal const float InSecs = 1.8f;        // ... then deep into the tunnel (the spider backs in over about the same time: FunnelWebSpiderAI.PullSecs)
        internal const string Tag = "[FUNNELCATCH] ";

        private static Mesh webMesh; private static Material webMat; private static bool webLooked;
        private static bool namesLogged;

        private static void FindWebLook()
        {
            if (webLooked) return;
            webLooked = true;
            EnemyType bt = BunkerSpiderType.Get();
            SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
            if (sp != null) { webMesh = sp.playerBodyWebMesh; webMat = sp.playerBodyWebMat; }
            Plugin.Log.LogInfo(Tag + "web look " + (webMesh != null && webMat != null ? "found ('" + webMesh.name + "')." : "NOT found: the dragged body stays unwrapped."));
        }

        private static void Wrap(DeadBodyInfo body)
        {
            FindWebLook();
            if (body == null || webMesh == null || webMat == null || Webbing.IsWrapped(body)) return;
            body.ChangeMesh(webMesh, webMat);
            Plugin.Log.LogInfo(Tag + "stand-in body wrapped: " + Webbing.IsWrapped(body) + ".");
        }

        // The head's rigid body: by name, else the first part (logged once so the guess can be checked).
        private static Rigidbody HeadOf(DeadBodyInfo b)
        {
            if (!namesLogged)
            {
                namesLogged = true;
                string names = "";
                for (int i = 0; i < b.bodyParts.Length; i++) names += i + "=" + (b.bodyParts[i] != null ? b.bodyParts[i].name : "null") + " ";
                Plugin.Log.LogInfo(Tag + "body parts: " + names);
            }
            foreach (Rigidbody rb in b.bodyParts)
                if (rb != null && rb.name.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0) return rb;
            return b.bodyParts[0];
        }

        // Runs on EVERY game when the victim lost the tug of war (TrapdoorGrip.Apply).
        internal static void Begin(PlayerControllerB victim, FunnelWebSpiderAI spider)
        {
            if (victim == null || spider == null) return;
            Cocoon.Begin(victim, null);
            CocoonState st;
            if (!Cocoon.ActiveStates.TryGetValue((int)victim.playerClientId, out st) || st == null) { Plugin.Log.LogInfo(Tag + "no catch for player " + victim.playerClientId + " (already caught by something else)."); return; }
            st.Funnel = true;
            st.ExitSpot = FunnelWebSpiderAI.SafeSpot(spider.Home, spider.Forward);   // where they are put down if freed (a rescue, or a blow during the pull)
            spider.Captive = victim;
            Plugin.Log.LogInfo(Tag + "player " + victim.playerClientId + " is being dragged in, head first, at " + spider.Home.ToString("F1") + ".");
            CocoonRunner.Run(Drag(st, spider));
        }

        private static bool Alive(int id, CocoonState st)
        {
            CocoonState now;
            return st.Player != null && !st.Player.isPlayerDead && Cocoon.ActiveStates.TryGetValue(id, out now) && now == st;
        }

        private static IEnumerator Drag(CocoonState st, FunnelWebSpiderAI spider)
        {
            PlayerControllerB p = st.Player;
            int id = (int)p.playerClientId;
            for (float w = 0f; p.deadBody == null && w < 3f; w += Time.deltaTime)
            {
                if (!Alive(id, st)) yield break;
                yield return null;
            }
            DeadBodyInfo body = p.deadBody;
            if (body == null || body.bodyParts == null || body.bodyParts.Length < 6) { Plugin.Log.LogWarning(Tag + "player " + id + " has no stand-in body to drag."); yield break; }

            Vector3 home = spider.Home, fwd = spider.Forward;
            Rigidbody head = HeadOf(body);
            GameObject go = new GameObject("HungToDry_FunnelDrag");
            Transform a = go.transform;
            a.position = head.position;
            Trapdoor.NoCollide(body);                 // so it can slide through the sheet and the tunnel's slabs
            body.SetBodyPartsKinematic(false);
            body.attachedTo = a; body.attachedLimb = head; body.matchPositionExactly = true;

            // the head leads: to the sheet, then in along the tunnel at head height (the body trails behind it)
            Vector3 from = a.position, atSheet = home + Vector3.up * 0.6f, deep = home - fwd * (FunnelWebSpiderAI.Depth * 0.8f) + Vector3.up * 0.6f;
            for (float t = 0f; t < ToMouthSecs && Alive(id, st) && body != null; t += Time.deltaTime) { a.position = Vector3.Lerp(from, atSheet, FunnelWebSpiderAI.Ease(t / ToMouthSecs)); yield return null; }
            for (float t = 0f; t < InSecs && Alive(id, st) && body != null; t += Time.deltaTime) { a.position = Vector3.Lerp(atSheet, deep, FunnelWebSpiderAI.Ease(t / InSecs)); yield return null; }
            if (!Alive(id, st) || body == null) { Object.Destroy(go); yield break; }

            // inside: wrapped now (Matthew: the wrap comes after they are pulled in), then hung leaning against the back wall, head deep
            Rigidbody mid = body.bodyParts[5];
            Vector3 axis = head.position - mid.position;
            Plugin.Log.LogInfo(Tag + "player " + id + " is inside the tunnel; wrapped before the wrap step: " + Webbing.IsWrapped(body) + ".");
            Wrap(body);
            Vector3 dirNow = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.down;
            Vector3 want = (-fwd * 0.5f + Vector3.up * 0.87f).normalized;       // head up and back, feet toward the sheet
            Transform hang = new GameObject("HungToDry_FunnelHang").transform;
            hang.position = home - fwd * 0.7f + Vector3.up * 1.2f;
            hang.rotation = Quaternion.FromToRotation(dirNow, want) * mid.rotation;
            body.attachedTo = hang; body.attachedLimb = mid;
            Object.Destroy(go);

            st.Buried = true;                                   // the rescue code treats it as a dig-out: DigSpot is where crew stand
            st.DigSpot = home + fwd * 0.7f;
            Cocoon.OnBodyHung(body, null);                      // the death timer; the rescue code now sees a hung cocoon
            Plugin.Log.LogInfo(Tag + "player " + id + " is wrapped and hung in the nest at " + home.ToString("F1") + " (axis was " + Vector3.Angle(dirNow, want).ToString("0") + " deg off).");

            while (Cocoon.StillThere(st) && body != null)
            {
                if (body.attachedTo != hang) body.attachedTo = hang;
                yield return new WaitForSeconds(0.25f);
            }
            Object.Destroy(hang.gameObject);
        }
    }
}
