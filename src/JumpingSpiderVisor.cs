// Bob's mischief, riding: now and then, where a leg would brush across his rider's view, he holds both front legs there, until the
// rider shakes them away by looking quickly left and right. Only the rider's game can feel the shake (and knows about their
// terminal, footing and menus), so it detects it and tells the rest. The host decides when. A monster near or the rider hurt ends it.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class SpiderManners
    {
        private const byte MsgCover = 7;
        private const byte CoverStart = 0, CoverNotNow = 254, CoverOff = 255;   // between them: how many shakes so far

        // tuning, live with the kit (CoverMin/Max: seconds of riding between covers)
        internal static float CoverMin = 150f, CoverMax = 300f, CoverSlide = 0.3f, CoverRetry = 30f;
        internal static float ShakeDeg = 15f, ShakeWithin = 0.6f;   // one swing of the look; the longest gap between swings
        internal static int ShakesNeeded = 3;                      // changes of direction: left, right, left, right
        // where the two held feet are, from the rider's eyes (metres; the same spot the brief brush crosses), and how far each shake parts them
        internal static float HeldApart = 0.07f, HeldBelow = 0.03f, HeldAhead = 0.3f, HeldPart = 0.025f;

        private sealed class Visor
        {
            internal float At, W, ShookAt = -9f, LookAt, SwingAt, Yaw;
            internal int Shakes, Health = -1, Dir, Swings;
            internal bool Leaving, Primed;
        }
        private static readonly Dictionary<ulong, Visor> visors = new Dictionary<ulong, Visor>();
        private static float coverLeft = -1f, coverOverAt = -999f;
        private static bool coverUntold;          // the latest cover has not been told off yet

        internal static bool Covering(ulong id) { Visor v; return visors.TryGetValue(id, out v) && !v.Leaving; }

        private static bool IsLocal(PlayerControllerB p) { return GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController; }

        private static PlayerControllerB RiderOf(ulong id)
        {
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                if (a != null && !a.isEnemyDead && a.NetworkObjectId == id) return a.Rider;
            return null;
        }

        // host: is it time? (riding time, counted only while it would be safe)
        private static bool CoverDue(float dt)
        {
            float longest = CoverMax / Often("cover");
            if (coverLeft < 0f) coverLeft = UnityEngine.Random.Range(CoverMin, CoverMax) / Often("cover");
            coverLeft = Mathf.Min(coverLeft, longest) - dt;
            if (coverLeft > 0f) return false;
            coverLeft = -1f; coverUntold = true;
            return true;
        }

        // every game: take one step of a cover to heart
        private static void Apply(ulong id, byte step)
        {
            Visor v;
            bool have = visors.TryGetValue(id, out v);
            if (step == CoverStart) { if (!have) visors[id] = new Visor { At = Time.time }; return; }
            if (!have || v.Leaving) return;
            if (step == CoverOff || step == CoverNotNow) { v.Leaving = true; coverOverAt = Time.time; }
            else { v.Shakes = Mathf.Min(step, 8); v.ShookAt = Time.time; }   // (a joiner sends the number)
        }

        // host: apply it and tell everyone
        private static void HostCover(ulong id, byte step)
        {
            Apply(id, step);
            if (step == CoverNotNow) { coverLeft = CoverRetry; coverUntold = false; }
            Tell(MsgCover, id, step);
        }

        // the rider's game
        private static void RiderCover(ulong id, byte step)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { HostCover(id, step); return; }
            Apply(id, step);
            using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(MsgCover); w.WriteValueSafe(id); w.WriteValueSafe(step);
                nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
            }
        }

        // the rider's own shakes come back from the host: they were taken to heart when they were made
        private static bool OwnShake(ulong id, byte step)
        {
            return step != CoverStart && step < CoverNotNow && IsLocal(RiderOf(id));
        }

        // host: nobody is under it any more, or mischief was switched off
        private static void TickCovers()
        {
            if (visors.Count == 0) return;
            foreach (ulong id in new List<ulong>(visors.Keys))
                if (RiderOf(id) == null) VisorGone(id);
                else if (!On && Covering(id)) HostCover(id, CoverOff);
        }

        private static bool MonsterSeen(PlayerControllerB p) { return MonsterBy(p.transform.position, MonsterNear, UnityEngine.Object.FindObjectsOfType<EnemyAI>()); }

        // the rider's own game: may it start, must it stop, and are they shaking?
        private static void Watch(ulong id, Visor v, PlayerControllerB p)
        {
            bool busy = !Safe(p) || p.inTerminalMenu || p.jetpackControls || p.disablingJetpackControls;
            if (v.Health < 0)
            {
                v.Health = p.health;
                busy = busy || !p.thisController.isGrounded || p.isTypingChat || (p.quickMenuManager != null && p.quickMenuManager.isMenuOpen) || MonsterSeen(p);
                if (busy) { RiderCover(id, CoverNotNow); return; }
            }
            if (Time.time >= v.LookAt) { v.LookAt = Time.time + 0.2f; busy = busy || MonsterSeen(p); }
            if (busy || p.health < v.Health)
            {
                Plugin.Dbg("[HTD-MANNERS] takes his legs back: hurt, busy or a monster near");
                RiderCover(id, CoverOff); return;
            }
            v.Health = p.health;

            // a shake: the body turning one way and back, again and again, quickly
            float yaw = p.thisPlayerBody.eulerAngles.y;
            if (!v.Primed) { v.Primed = true; v.Yaw = yaw; return; }
            if (Time.time - v.SwingAt > ShakeWithin) v.Dir = 0;       // an old glance is no part of this shake: either way may start it
            float turned = Mathf.DeltaAngle(v.Yaw, yaw);
            if (turned * v.Dir > 0f) { v.Yaw = yaw; return; }        // still going the same way: the turning point moves on
            if (Mathf.Abs(turned) < ShakeDeg) return;
            v.Swings = v.Dir != 0 ? v.Swings + 1 : 0;
            v.Dir = turned > 0f ? 1 : -1; v.Yaw = yaw; v.SwingAt = Time.time;
            if (v.Swings == 0) return;                                // one flick of the look is nothing
            bool shakenOff = v.Swings >= ShakesNeeded;
            if (shakenOff) Plugin.Dbg("[HTD-MANNERS] legs shaken out of the view");
            RiderCover(id, shakenOff ? CoverOff : (byte)v.Swings);
        }

        // the rider's eyes and look, the same on every game (the camera carries both)
        private static void Eyes(PlayerControllerB p, out Vector3 eyes, out Quaternion look)
        {
            look = p.gameplayCamera.transform.rotation;
            eyes = IsLocal(p) ? p.gameplayCamera.transform.position : p.playerGlobalHead.position + Vector3.up * 0.1f;
        }

        // every game, while he sits on a head: how far his legs are into the view (0..1)
        internal static float LegsHeld(ulong id, PlayerControllerB p)
        {
            Visor v;
            if (!visors.TryGetValue(id, out v) || p.gameplayCamera == null || p.playerGlobalHead == null) return 0f;
            if (!v.Leaving && IsLocal(p)) Watch(id, v, p);
            if (Time.time - v.At > 0.2f) v.W = Mathf.MoveTowards(v.W, v.Leaving ? 0f : 1f, Time.deltaTime / CoverSlide);
            if (v.W <= 0f) { if (v.Leaving) visors.Remove(id); return 0f; }
            return Mathf.SmoothStep(0f, 1f, v.W);
        }

        // his two front feet (0 = left, 4 = right) held across their view; each shake jolts them and parts them a little
        internal static void HeldFeet(ulong id, PlayerControllerB p, Vector3[] feet, float w)
        {
            Visor v;
            if (!visors.TryGetValue(id, out v)) return;
            Vector3 eyes; Quaternion look; Eyes(p, out eyes, out look);
            float since = Time.time - v.ShookAt;
            float jolt = since < 0.4f ? 0.04f * Mathf.Sin(since * 25f) * (1f - since / 0.4f) : 0f;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                Vector3 at = eyes + look * new Vector3(side * (HeldApart + HeldPart * v.Shakes) + jolt, -HeldBelow, HeldAhead);
                feet[s * 4] = Vector3.Lerp(feet[s * 4], at, w);
            }
        }

        // he is off the head (thrown off, leapt, died): nothing of the cover is left
        internal static void VisorGone(ulong id)
        {
            if (!visors.ContainsKey(id)) return;
            if (Covering(id)) { coverOverAt = Time.time; if (Net.IsHost) Tell(MsgCover, id, CoverOff); }
            visors.Remove(id);
        }
    }
}
