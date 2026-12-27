// Late-join catch-up for hanging cocoons (Trello "Late joiners on a moon see existing cocoons").
// Every game builds a cocoon from the game's own bite/hang messages, so a player who joins a moon mid-round (late-join mods)
// never saw those and had no cocoon, no stand-in body and nothing to cut. Once a joiner's own game has loaded, it asks the
// host, which sends one message per hung cocoon (live or dead-and-kept) and per dropped one, as they are at that moment; the
// joiner rebuilds each one the way the other games did:
// Begin (hides the player, makes the stand-in), then hangs the stand-in on a rope at the host's spot and starts the timer
// with the time already used. A dropped cocoon is only laid at the host's spot, with no rope.
// Cocoons in motion, buried or carried by a thief are not sent (logged as skipped).
using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Cocoon
    {
        internal const string CatchUpName = "HungToDry.CocoonCatchUp";
        internal const string CatchUpAskName = "HungToDry.CocoonCatchUpAsk";
        private const string CatchUpTag = "[CATCHUP]";
        // Bits of the message's flags byte.
        private const byte CatchUpDead = 1, CatchUpMaskTrap = 2, CatchUpMaskSprung = 4,
            CatchUpGround = 8, CatchUpSpooled = 16, CatchUpNoRegrab = 32, CatchUpTrunk = 64, CatchUpWrapped = 128;
        private const int CatchUpMaxAsks = 30; // about half a minute of asking again for a cocoon this game cannot build yet
        private static int catchUpAsks;
        private static bool catchUpDue = true;
        private static float catchUpNextAsk;

        // Test builds can hold the joiner back here (CocoonCatchUpTest.cs); compiled away in clean builds.
        static partial void CatchUpGate(ref bool loaded);

        // Joiner, every frame: ask the host for its cocoons once this game has loaded, however long that takes. There is no
        // timeout; leaving the lobby starts over.
        internal static void CatchUpTick()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || !nm.IsConnectedClient || nm.IsServer)
            {
                catchUpDue = true;
                catchUpAsks = 0;
                catchUpNextAsk = 0f;
                return;
            }
            if (!catchUpDue || Time.time < catchUpNextAsk || !CocoonNet.Ready || nm.CustomMessagingManager == null) return;
            PlayerControllerB me = CatchUpLocalPlayer();
            bool loaded = me != null && me.isPlayerControlled && RoundManager.Instance != null && RoundManager.Instance.mapPropsContainer != null;
            CatchUpGate(ref loaded);
            if (!loaded) return;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(1, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)1);
                nm.CustomMessagingManager.SendNamedMessage(CatchUpAskName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
            catchUpDue = false;
            catchUpAsks++;
            Plugin.Log.LogInfo(CatchUpTag + " asked the host for its cocoons (time " + catchUpAsks + ").");
        }

        private static PlayerControllerB CatchUpLocalPlayer()
        {
            return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
        }

        // Host: a joiner has loaded and asks.
        internal static void OnCatchUpAsk(ulong sender, Unity.Netcode.FastBufferReader r)
        {
            SendCatchUpTo(sender);
        }

        // Host: tell one joining game about every hung cocoon and every cocoon lying where a spider dropped it.
        internal static void SendCatchUpTo(ulong client)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || client == Unity.Netcode.NetworkManager.ServerClientId) return;
                int sent = 0, skipped = 0;
                foreach (CocoonState s in AllStates())
                {
                    int id = s.Player != null ? (int)s.Player.playerClientId : -1;
                    DeadBodyInfo body = s.StandIn != null ? s.StandIn : (s.Player != null ? s.Player.deadBody : null);
                    SetLineRendererPoints line = body != null && body.attachedTo != null ? body.attachedTo.GetComponentInParent<SetLineRendererPoints>() : null;
                    bool carried = s.Thief != null || s.BugThief != null;
                    bool ground = LyingOnGround(s) && body.bodyParts != null && body.bodyParts.Length > 6; // dropped, lying where it fell
                    // The joining player's own slot: a leftover cocoon there (of a player who left) must not wrap the newcomer.
                    if (id >= 0 && Net.SlotOf(client) == id)
                    {
                        skipped++;
                        Plugin.Log.LogInfo(CatchUpTag + " not sent: that cocoon is in the slot of the joining player " + id + " (a leftover of an earlier player).");
                        continue;
                    }
                    if (id < 0 || s.Buried || carried || (!ground && (!s.Hung || line == null))
                        || s.Spider == null || s.Spider.NetworkObject == null || !s.Spider.NetworkObject.IsSpawned)
                    {
                        skipped++;
                        Plugin.Log.LogInfo(CatchUpTag + " not sent for player " + id + " (hung " + s.Hung + ", buried " + s.Buried
                            + ", carried " + carried + ", rope " + (line != null) + ", spider " + (s.Spider != null) + ").");
                        continue;
                    }
                    Vector3 spot, top = Vector3.zero, trunk = Vector3.zero; // a dropped cocoon has no rope, so no top or trunk
                    bool tree = false;
                    if (ground) spot = body.bodyParts[6].transform.position;
                    else
                    {
                        spot = body.attachedTo.position;
                        top = line.transform.position;
                        tree = TreePerch.TrunkOf(line, out trunk);
                    }
                    byte flags = CatchUpFlags(s, body, ground, tree);
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(96, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe((byte)id); w.WriteValueSafe(s.Spider.NetworkObject.NetworkObjectId);
                        w.WriteValueSafe(top); w.WriteValueSafe(spot);
                        w.WriteValueSafe(Mathf.Max(0f, Time.time - s.HungAt)); w.WriteValueSafe(s.ExtraSeconds);
                        w.WriteValueSafe(flags); w.WriteValueSafe(s.MaskTypeId); w.WriteValueSafe(trunk);
                        // For a dropped cocoon's safety release: how long it has run, and how long ago the last drop was.
                        w.WriteValueSafe(Mathf.Max(0f, Time.time - s.SafetyFrom)); w.WriteValueSafe(Mathf.Max(0f, Time.time - s.LastDropAt));
                        nm.CustomMessagingManager.SendNamedMessage(CatchUpName, client, w);
                    }
                    sent++;
                }
                SpiderVenomStore.SendAllTo(client);
                Plugin.Log.LogInfo(CatchUpTag + " told client " + client + " about " + sent + " cocoon(s), " + skipped + " not sent.");
            }
            catch (Exception e) { Plugin.Log.LogWarning(CatchUpTag + " could not tell a joiner: " + e.Message); }
        }

        private static byte CatchUpFlags(CocoonState s, DeadBodyInfo body, bool ground, bool tree)
        {
            return (byte)((s.Dormant ? CatchUpDead : 0)
                | (s.MaskTrap ? CatchUpMaskTrap : 0)
                | (s.MaskSprung ? CatchUpMaskSprung : 0)
                | (ground ? CatchUpGround : 0)
                | (s.WasSpooled ? CatchUpSpooled : 0)
                | (s.NoRegrab ? CatchUpNoRegrab : 0)
                | (tree ? CatchUpTrunk : 0)
                | (Webbing.IsWrapped(body) ? CatchUpWrapped : 0));
        }

        private static IEnumerable<CocoonState> AllStates()
        {
            foreach (CocoonState s in new List<CocoonState>(Active.Values)) yield return s;
            foreach (CocoonState s in new List<CocoonState>(Dormants.Values)) yield return s;
        }

        // Joiner: one message = one cocoon to rebuild.
        internal static void OnCatchUp(ulong sender, Unity.Netcode.FastBufferReader r)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                byte id, flags; ulong spiderId; Vector3 top, spot, trunk; float hungFor, extra, safetyUsed, sinceDrop; int maskType;
                r.ReadValueSafe(out id); r.ReadValueSafe(out spiderId); r.ReadValueSafe(out top); r.ReadValueSafe(out spot);
                r.ReadValueSafe(out hungFor); r.ReadValueSafe(out extra); r.ReadValueSafe(out flags); r.ReadValueSafe(out maskType); r.ReadValueSafe(out trunk);
                r.ReadValueSafe(out safetyUsed); r.ReadValueSafe(out sinceDrop);
                if (CatchUpBuild(id, spiderId, top, spot, trunk, hungFor, extra, flags, maskType, safetyUsed, sinceDrop)) return;
                if (catchUpAsks < CatchUpMaxAsks)
                {
                    catchUpDue = true;
                    catchUpNextAsk = Time.time + 1f;
                }
                else Plugin.Log.LogWarning(CatchUpTag + " gave up on player " + id + "'s cocoon (player, spider or level not here after " + catchUpAsks + " asks).");
            }
            catch (Exception e) { Plugin.Log.LogWarning(CatchUpTag + " bad message: " + e.Message); }
        }

        // Wrapped on the host: put on the same mesh and material the game's own wrap does (nothing else does it here). Not in the
        // frame the body is made: the game's DeadBodyInfo.Start runs after that and paints the player's suit over the web.
        private static IEnumerator WrapNextFrame(int id, CocoonState st, DeadBodyInfo body, SandSpiderAI spider)
        {
            yield return null;
            CocoonState now;
            if (body != null && spider != null && (Active.TryGetValue(id, out now) || Dormants.TryGetValue(id, out now)) && now == st)
                body.ChangeMesh(spider.playerBodyWebMesh, spider.playerBodyWebMat);
        }

        // A body made this frame cannot be moved yet: the next physics step puts it back where it was made (seen in the
        // log). So let that step pass first, then move every part by the same amount: stacking them on one point throws
        // the ragdoll, and the limbs are nested, so the rigidbodies are moved, not the transforms.
        private static IEnumerator LayAt(DeadBodyInfo body, Vector3 spot)
        {
            yield return null;
            yield return new WaitForFixedUpdate();
            if (body == null || body.attachedTo != null || body.bodyParts == null || body.bodyParts[6] == null) yield break; // gone or picked up meanwhile
            Vector3 delta = spot - body.bodyParts[6].position;
            foreach (Rigidbody rb in body.bodyParts)
            {
                if (rb == null) continue;
                rb.position += delta;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        // Builds one cocoon at once, in the same frame the host's message arrives, so no old news is ever acted on. Returns false
        // when this game does not have the player, the spider or the level yet: the caller then asks the host again.
        private static bool CatchUpBuild(int id, ulong spiderId, Vector3 top, Vector3 spot, Vector3 trunk, float hungFor, float extra, byte flags, int maskType,
            float safetyUsed, float sinceDrop)
        {
            PlayerControllerB me = CatchUpLocalPlayer();
            if (me != null && (int)me.playerClientId == id) { Plugin.Log.LogInfo(CatchUpTag + " ignored a cocoon for my own slot (" + id + ")."); return true; }
            if (Active.ContainsKey(id) || Dormants.ContainsKey(id)) { Plugin.Log.LogInfo(CatchUpTag + " player " + id + " already has a cocoon on this game."); return true; }
            PlayerControllerB victim = Net.Player(id);
            SandSpiderAI spider = Net.Find<SandSpiderAI>(spiderId);
            if (victim == null || !(victim.isPlayerControlled || victim.isPlayerDead) || spider == null || spider.hangBodyPhysicsPrefab == null
                || RoundManager.Instance == null || RoundManager.Instance.mapPropsContainer == null) return false;

            try
            {
                Begin(victim, spider, true);
                CocoonState st;
                if (!Active.TryGetValue(id, out st)) { Plugin.Log.LogWarning(CatchUpTag + " Begin made no cocoon for player " + id + "."); return true; }
                DeadBodyInfo held = st.StandIn != null ? st.StandIn : victim.deadBody;
                if (held == null || held.bodyParts == null || held.bodyParts.Length <= 6) { Plugin.Log.LogWarning(CatchUpTag + " no stand-in body for player " + id + ": letting the safety release have it."); return true; }

                foreach (Rigidbody rb in held.bodyParts)
                {
                    if (rb == null) continue;
                    rb.position = spot;
                    rb.velocity = Vector3.zero;
                }
                st.MaskTrap = (flags & CatchUpMaskTrap) != 0;
                st.MaskSprung = (flags & CatchUpMaskSprung) != 0;
                st.MaskTypeId = maskType;
                if ((flags & CatchUpWrapped) != 0) CocoonRunner.Run(WrapNextFrame(id, st, held, spider));
                if ((flags & CatchUpGround) != 0)
                {
                    // Dropped by the spider: the body just lies where the host's does (LyingOnGround), the victim struggles or is cut free.
                    st.Dropped = true;
                    st.DropAppliedAt = Time.time;
                    st.LastDropAt = Time.time - sinceDrop;
                    // Begin started a full-length safety release; this one ends when the host's does.
                    st.SafetyFrom = Time.time - safetyUsed;
                    CocoonRunner.Run(FailsafeRelease(id, st, Mathf.Max(0f, Plugin.HoldSeconds.Value - safetyUsed)));
                    st.WasSpooled = (flags & CatchUpSpooled) != 0;
                    st.NoRegrab = (flags & CatchUpNoRegrab) != 0;
                    CocoonRunner.Run(LayAt(held, spot));
                    Plugin.Log.LogInfo(CatchUpTag + " rebuilt player " + id + "'s dropped cocoon at " + spot.ToString("F1") + ".");
                    return true;
                }
                // Same steps as the game's own grab + hang, with the rope where the host's is.
                spider.GrabBody(held);
                SetLineRendererPoints line = UnityEngine.Object.Instantiate(spider.hangBodyPhysicsPrefab, top, Quaternion.identity,
                    RoundManager.Instance.mapPropsContainer.transform).GetComponent<SetLineRendererPoints>();
                line.target.position = spot;
                held.attachedTo = line.target;
                spider.currentlyHeldBody = null;
                if ((flags & CatchUpTrunk) != 0) TreePerch.AddStrands(line, top, trunk); // a tree spider's catch: the strands to the trunk

                OnBodyHung(held, spider); // Hung = true, death timer started
                // HungAt stays at now (OnBodyHung set it): the label (SecondsLeft = HungAt + HangSeconds + ExtraSeconds - now) and the death
                // timer both count from now, so the time already used comes off once, in ExtraSeconds.
                st.ExtraSeconds = extra - hungFor;
                bool dead = (flags & CatchUpDead) != 0;
                if (dead) DormantMove(id); // dead and kept: the cocoon waits to be cut open
                Plugin.Log.LogInfo(CatchUpTag + " rebuilt player " + id + "'s " + (dead ? "dead" : "hanging")
                    + " cocoon at " + spot.ToString("F1") + " (hung " + hungFor.ToString("0") + " s ago).");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E001] " + CatchUpTag + " rebuild failed for player " + id + ": " + e); }
            return true;
        }
    }
}
