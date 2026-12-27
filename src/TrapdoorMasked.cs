// The own-AI trapdoor spider (TrapdoorSpiderAI) grabbing a Masked enemy that walks over its lid (TrapdoorTargetsMasked).
// Ported from the old SandSpiderAI trapdoor (Plugin.cs NearMasked / StartMaskedGrab / MaskedTug / MaskCorpse), spider-neutral.
//
// Flow: the owner (host) sees a Masked on the lid and strikes (the usual Lunge). If the strike lands, a tug of war runs: a named
// message tells every game to move the Masked by a shared formula (server clock), so everyone sees the same struggle. When it ends
// the owner removes the Masked and every game builds a stand-in corpse (ragdolls are not networked), held in the jaws, wrapped
// like a caught player and drawn down the tunnel with the spider (TrapdoorSpiderAI.Pull). A blow or the spider's death frees the Masked.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrapdoorMasked
    {
        internal const string Name = "HungToDry.TrapdoorMasked";
        internal const float TugSeconds = 2.4f;
        internal const string Tag = "[TDMASKED] ";
        private const byte KStop = 0, KCorpse = 1, KTug = 4;

        private class Tug { public ulong Masked; public Vector3 Dir; public float Y, D0, T0; public bool Ended; }
        private static readonly Dictionary<ulong, Tug> Tugs = new Dictionary<ulong, Tug>();          // per spider, this game
        private static readonly Dictionary<ulong, DeadBodyInfo> Corpses = new Dictionary<ulong, DeadBodyInfo>();

        // ---------------------------------------------------------------- owner

        private static float scanAt;
        private static readonly List<MaskedPlayerEnemy> cache = new List<MaskedPlayerEnemy>();

        // The Masked (outdoors, alive, free) standing on the lid or at its rim, if any.
        internal static MaskedPlayerEnemy Near(TrapdoorSpiderAI s, Vector3 home)
        {
            if (Time.time > scanAt)
            {
                scanAt = Time.time + 0.5f;
                cache.Clear();
                List<EnemyAI> all = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                if (all != null) foreach (EnemyAI e in all) { MaskedPlayerEnemy m = e as MaskedPlayerEnemy; if (m != null) cache.Add(m); }
            }
            MaskedPlayerEnemy hit = null; float best = float.MaxValue;
            foreach (MaskedPlayerEnemy m in cache)
            {
                if (m == null || m.isEnemyDead || !m.isOutside || !m.NetworkObject.IsSpawned || IsHeld(m)) continue;
                Vector3 d = m.transform.position - home;
                if (Mathf.Abs(d.y) > TrapdoorSpiderAI.TouchHeight) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= TrapdoorSpiderAI.LidRadius + TrapdoorSpiderAI.TouchBand && dist < best) { best = dist; hit = m; }
            }
            return hit;
        }

        private static bool IsHeld(MaskedPlayerEnemy m)
        {
            foreach (Tug t in Tugs.Values) if (!t.Ended && t.Masked == m.NetworkObjectId) return true;
            return false;
        }

        // The strike landed: start the tug of war on every game.
        internal static void Begin(TrapdoorSpiderAI s, MaskedPlayerEnemy m, Vector3 home, Vector3 dir)
        {
            Vector3 d = m.transform.position - home; d.y = 0f;
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            float t0 = nm != null ? (float)nm.ServerTime.Time : Time.time;
            Vector3 packed = new Vector3(dir.x, m.transform.position.y, dir.z);
            float d0 = Mathf.Max(0.8f, d.magnitude);
            Broadcast(s, packed, d0, KTug, m.NetworkObjectId, t0);
            Plugin.Log.LogInfo(Tag + "the trapdoor spider grabs a Masked enemy (tug of war).");
        }

        // The tug is over and the spider has won: the Masked is removed and a corpse takes its place in the jaws.
        internal static void Win(TrapdoorSpiderAI s, MaskedPlayerEnemy m)
        {
            Vector3 at = m.transform.position; float yaw = m.transform.eulerAngles.y;
            try
            {
                Unity.Netcode.NetworkObject no = m.NetworkObject;
                if (no != null && Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer && RoundManager.Instance != null) RoundManager.Instance.DespawnEnemyOnServer(no);
                else if (m.IsOwner) m.KillEnemyOnOwnerClient(true);
                else m.KillEnemyServerRpc(true);
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "could not remove the Masked: " + e.Message); }
            Broadcast(s, at, yaw, KCorpse);
            Plugin.Log.LogInfo(Tag + "wins the tug of war; the Masked is replaced by a corpse.");
        }

        // The spider let go (a blow, death): the Masked gets its own AI back on every game.
        internal static void Release(TrapdoorSpiderAI s)
        {
            Broadcast(s, Vector3.zero, 0f, KStop);
        }

        // Tell the clients, then do it on this game (the host skips its own message in OnMessage).
        private static void Broadcast(TrapdoorSpiderAI s, Vector3 at, float yaw, byte kind, ulong extra = 0UL, float t0 = 0f)
        {
            Send(s, at, yaw, kind, extra, t0);
            Apply(s.NetworkObjectId, at, yaw, kind, extra, t0);
        }

        // ---------------------------------------------------------------- every game

        // Where the Masked is being held, for the spider's pose (world); false when nothing is being tugged.
        internal static bool PreyAt(ulong spider, out Vector3 world)
        {
            world = Vector3.zero;
            Tug t;
            if (!Tugs.TryGetValue(spider, out t) || t.Ended) return false;
            Unity.Netcode.NetworkObject o = Net.Obj(t.Masked);
            if (o == null) return false;
            world = o.transform.position;
            return true;
        }

        private static void Send(TrapdoorSpiderAI s, Vector3 at, float yaw, byte kind, ulong extra = 0UL, float t0 = 0f)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(56, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(s.NetworkObjectId); w.WriteValueSafe(at); w.WriteValueSafe(yaw); w.WriteValueSafe(kind); w.WriteValueSafe(extra); w.WriteValueSafe(t0);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "could not send: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id, extra; Vector3 at; float yaw, t0; byte kind;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out at); reader.ReadValueSafe(out yaw); reader.ReadValueSafe(out kind); reader.ReadValueSafe(out extra); reader.ReadValueSafe(out t0);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer) return;   // the host already did it itself
                Apply(id, at, yaw, kind, extra, t0);
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "message failed: " + e.Message); }
        }

        private static void Apply(ulong id, Vector3 at, float yaw, byte kind, ulong extra = 0UL, float t0 = 0f)
        {
            try
            {
                if (kind == KTug)
                {
                    Tug t = new Tug { Masked = extra, Dir = new Vector3(at.x, 0f, at.z).normalized, Y = at.y, D0 = yaw, T0 = t0 };
                    Tugs[id] = t;
                    Plugin.Log.LogInfo(Tag + "tug of war started on this game (Masked " + extra + ").");
                    CocoonRunner.Run(TugMove(id, t));
                    return;
                }
                Tug cur;
                if (Tugs.TryGetValue(id, out cur)) cur.Ended = true;
                if (kind == KCorpse)
                {
                    TrapdoorSpiderAI s = Net.Find<TrapdoorSpiderAI>(id, true);
                    Plugin.Log.LogInfo(Tag + "corpse built on this game (spider found: " + (s != null) + ").");
                    if (s != null) CocoonRunner.Run(CorpseDrag(s, at, yaw));
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning(Tag + "apply failed: " + e.Message); }
        }

        // The tug of war, the same on every game: the Masked is put where the shared formula says for the time since the grab began.
        private static IEnumerator TugMove(ulong spiderId, Tug tug)
        {
            TrapdoorSpiderAI s = null; MaskedPlayerEnemy m = null;
            float giveUp = Time.time + 3f;
            while (Time.time < giveUp && (s == null || m == null))
            {
                s = Net.Find<TrapdoorSpiderAI>(spiderId, true);
                Unity.Netcode.NetworkObject mo = Net.Obj(tug.Masked);
                if (mo != null) m = mo.GetComponent<MaskedPlayerEnemy>();
                if (s == null || m == null) yield return null;
            }
            if (s == null || m == null) { tug.Ended = true; yield break; }
            try
            {
                if (m.agent != null)
                {
                    // keep the agent ON but stopped and not driving the transform (other mods that draw agent paths choke on a disabled one)
                    m.agent.isStopped = true; m.agent.updatePosition = false; m.agent.updateRotation = false; m.agent.velocity = Vector3.zero;
                }
                m.enabled = false;   // its own AI (and the position updates it sends) must not fight the routine below
                if (m.creatureAnimator != null) m.creatureAnimator.SetBool("Running", true);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            Vector3 home = s.Home;
            Vector3 p0 = new Vector3(home.x, tug.Y, home.z) + tug.Dir * tug.D0;   // where it stood when it was grabbed
            bool spiderDied = false;
            while (m != null && s != null && !tug.Ended)
            {
                if (s.isEnemyDead) { spiderDied = true; break; }
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                float el = nm != null ? (float)nm.ServerTime.Time - tug.T0 : 0f;
                if (el > TugSeconds + 0.6f) break;
                float f = Mathf.Clamp01(el / TugSeconds);
                float eased = Ease(f);
                Vector3 jaws;
                Vector3 face = s.JawsAt(out jaws) ? new Vector3(jaws.x, tug.Y, jaws.z) : new Vector3(home.x, tug.Y, home.z) + tug.Dir * 1.0f;   // in front of its face
                Vector3 pos = Vector3.Lerp(p0, face, eased) + tug.Dir * (0.4f * Mathf.Sin(el * 9f + 1.2f) * (1f - f));   // fights every step
                m.transform.position = pos;
                m.transform.rotation = Quaternion.LookRotation(tug.Dir, Vector3.up);   // facing away from the spider
                yield return null;
            }
            // The spider won: the host removes the Masked and that reaches this game a moment later. Wait for it (up to 3 s).
            float until = Time.time + 3f;
            while (!spiderDied && !tug.Ended && m != null && Time.time < until) yield return null;
            if (tug.Ended && Corpses.ContainsKey(spiderId)) yield break;   // (won: the removal is on its way)
            if (m != null && !m.isEnemyDead)
            {
                // freed (a blow, the spider died, the removal never came): give it back its AI where it stands
                try
                {
                    m.enabled = true;
                    if (m.agent != null)
                    {
                        if (m.agent.isOnNavMesh) m.agent.Warp(m.transform.position);
                        m.agent.updatePosition = true; m.agent.updateRotation = true;
                        if (m.agent.isOnNavMesh) m.agent.isStopped = false;
                    }
                    Plugin.Log.LogInfo(Tag + "the Masked is free again.");
                }
                catch (Exception e) { Plugin.Log.LogWarning(Tag + "could not free the Masked: " + e.Message); }
            }
        }

        // The stand-in corpse: held in the jaws and wrapped as a caught player is, then drawn down the tunnel.
        private static IEnumerator CorpseDrag(TrapdoorSpiderAI s, Vector3 at, float yaw)
        {
            ulong id = s.NetworkObjectId;
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.playerRagdolls == null || sor.playerRagdolls.Count == 0) yield break;
            DeadBodyInfo old;
            if (Corpses.TryGetValue(id, out old) && old != null) UnityEngine.Object.Destroy(old.gameObject);
            GameObject go = UnityEngine.Object.Instantiate(sor.playerRagdolls[0], at + Vector3.up * 0.2f, Quaternion.Euler(0f, yaw, 0f));
            DeadBodyInfo body = go.GetComponent<DeadBodyInfo>();
            if (body == null || body.bodyParts == null || body.bodyParts.Length < 7) { UnityEngine.Object.Destroy(go); yield break; }
            body.playerObjectId = 0;
            body.canBeGrabbedBackByPlayers = false;
            ScanNodeProperties sn = go.GetComponentInChildren<ScanNodeProperties>();
            if (sn != null) sn.gameObject.SetActive(false);
            Corpses[id] = body;
            Trapdoor.NoCollide(body);
            body.SetBodyPartsKinematic(false);
            Transform a = new GameObject("HungToDry_TrapdoorMaskedDrag").transform;
            a.position = body.bodyParts[5].transform.position;
            body.attachedTo = a; body.attachedLimb = body.bodyParts[6]; body.matchPositionExactly = true;

            Vector3 mouth = s.Home;
            Vector3 top = mouth + Vector3.up * 0.6f, bottom = new Vector3(mouth.x, mouth.y - TrapdoorCatch.Depth, mouth.z);
            Vector3 from = a.position;
            for (float t = 0f; t < TrapdoorCatch.ToMouthSecs && body != null && s != null && !s.isEnemyDead; t += Time.deltaTime)
            {
                a.position = Vector3.Lerp(from, Held(s, top), Ease(t / TrapdoorCatch.ToMouthSecs));
                if (t % 0.15f < Time.deltaTime) Trapdoor.NoCollide(body);
                yield return null;
            }
            if (body != null && s != null && !s.isEnemyDead)
            {
                s.StartWrap();
                bool meshOn = false;
                for (float t = 0f; t < TrapdoorCatch.WrapSecs && body != null && s != null && !s.isEnemyDead; t += Time.deltaTime)
                {
                    a.position = Held(s, top);
                    if (!meshOn && t >= 0.9f) { meshOn = true; TrapdoorCatch.Wrap(body); }
                    if (meshOn) WrapSpin.Hold(body, s.Across, SpoolBake.RollAt(t));
                    yield return null;
                }
            }
            if (body != null && s != null && !s.isEnemyDead)
            {
                TrapdoorCatch.Wrap(body);
                for (float t = 0f; t < TrapdoorCatch.DownSecs && body != null && s != null && !s.isEnemyDead; t += Time.deltaTime)
                {
                    a.position = Vector3.Lerp(Held(s, top), bottom, Ease(t / TrapdoorCatch.DownSecs));
                    if (Webbing.IsWrapped(body)) WrapSpin.Hold(body, s.Across, 0f);
                    yield return null;
                }
            }
            // gone underground (or the spider died: the corpse goes with it, never left behind)
            if (body != null) { WrapSpin.Release(body); UnityEngine.Object.Destroy(body.gameObject); }
            if (a != null) UnityEngine.Object.Destroy(a.gameObject);
            Corpses.Remove(id);
            Plugin.Log.LogInfo(Tag + "the corpse is gone underground.");
        }

        private static Vector3 Held(TrapdoorSpiderAI s, Vector3 top)
        {
            Vector3 jaws;
            return s != null && s.JawsAt(out jaws) ? jaws + Vector3.down * 0.3f : top;
        }

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        internal static void Forget(ulong spider) { Tugs.Remove(spider); }
    }
}
