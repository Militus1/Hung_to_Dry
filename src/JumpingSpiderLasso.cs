// Bob's drowning lasso (the named jumping spider only). A player's own game knows when they are drowning (head under water, or sinking
// in quicksand), so it tells the host with one small message (HungToDry.Drowning). The host's Bob, if he is within LookRange, runs to dry
// ground near them (never into the water), spits a silk line at them (the same silk as the web shot) and tells every game (HungToDry.Lasso).
// The drowned player's own game then drags them toward Bob at PullSpeed, lifting them to the surface, and holds the air timer full, so they
// cannot die mid-pull. When they are out of the water the host lets go. Up to LassoTries throws, then he gives up for a while.
// Covers every water volume that sets isUnderwater, flood water and quicksand sinking. Skips cocooned players. Log tag: [HTD-LASSO].
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class Lasso
    {
        internal const string ReportName = "HungToDry.Drowning", LineName = "HungToDry.Lasso";
        // tuning, live with the kit on the host: 'set Lasso.PullSpeed 6'
        internal static float LookRange = 20f;      // m: he sets off for someone drowning this near
        internal static float ThrowRange = 12f;     // m from his mouth: far enough to throw
        internal static float PullSpeed = 5f;       // m/s the drowned player is dragged
        internal static float Lift = 2.5f;          // m/s up while their head is under
        internal static float PullSeconds = 12f;    // one throw pulls this long at most
        internal static float RunSeconds = 8f;      // he gives up running to the shore after this
        internal static int Tries = 3;
        internal static float Rest = 25f;           // s he leaves it alone after giving up

        // host: when each player's own game last said they were drowning
        internal static readonly Dictionary<PlayerControllerB, float> Drowning = new Dictionary<PlayerControllerB, float>();
        // every game: who is on a line, and whose line (player slot -> spider)
        internal static readonly Dictionary<int, JumpingSpiderAI> Lassoed = new Dictionary<int, JumpingSpiderAI>();
        private static readonly Dictionary<int, float> LassoedAt = new Dictionary<int, float>();   // when each line went out (this game)
        internal static float PullCutoff = 14f;     // s: the victim's own game lets go this long after the line went out, whatever the host does
        private static float nextReport; private static bool reported; private static int tickFrame = -1;

        internal static bool IsDrowning(PlayerControllerB p)
        {
            float t;
            return p != null && Drowning.TryGetValue(p, out t) && Time.time - t < 1.2f;
        }

        // every game, once a frame (from a jumper's LateUpdate): the local player reports and, on a line, is pulled
        internal static void Tick()
        {
            if (tickFrame == Time.frameCount) return;
            tickFrame = Time.frameCount;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || StartOfRound.Instance == null) return;
            bool drowning = me.isPlayerControlled && !me.isPlayerDead && (me.isUnderwater || me.isSinking && me.sinkingValue > 0.5f);
            if (Time.time >= nextReport && (drowning || reported))
            {
                nextReport = Time.time + 0.4f; reported = drowning;
                Report(me, drowning);
            }
            JumpingSpiderAI sp;
            if (!Lassoed.TryGetValue((int)me.playerClientId, out sp)) return;
            float at;
            if (LassoedAt.TryGetValue((int)me.playerClientId, out at) && Time.time - at > PullCutoff) { Lassoed.Remove((int)me.playerClientId); LassoedAt.Remove((int)me.playerClientId); Plugin.Dbg("[HTD-LASSO] the line has been out for " + PullCutoff.ToString("0") + " s: letting go on this game."); return; }
            if (sp == null || sp.isEnemyDead || me.isPlayerDead) { Lassoed.Remove((int)me.playerClientId); return; }
            Pull(me, sp);
        }

        private static void Pull(PlayerControllerB me, JumpingSpiderAI sp)
        {
            Vector3 to = sp.transform.position - me.transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (!me.isUnderwater && !me.isSinking || flat.magnitude < 0.9f) return;     // out of the water (or at his feet): nothing more to pull
            Vector3 v = flat.normalized * PullSpeed + Vector3.up * Lift;
            if (me.thisController != null && me.thisController.enabled) me.thisController.Move(v * Time.deltaTime);
            StartOfRound.Instance.drowningTimer = 1f;                       // full air while he pulls
            if (me.isSinking) me.sinkingValue = Mathf.Max(0f, me.sinkingValue - 0.8f * Time.deltaTime);
        }

        private static void Report(PlayerControllerB me, bool on)
        {
            if (Net.IsHost) { Mark(me, on); return; }
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsClient) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(on);
                    nm.CustomMessagingManager.SendNamedMessage(ReportName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] could not report drowning: " + e.Message); }
        }

        // host: a joiner says it is drowning (or not). Only the sender's own player counts.
        internal static void OnReport(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                bool on; reader.ReadValueSafe(out on);
                PlayerControllerB p = Net.Player(Net.SlotOf(sender));
                if (p == null) return;
                if (on != Drowning.ContainsKey(p)) Plugin.Dbg("[HTD-LASSO] " + p.playerUsername + (on ? " says they are drowning." : " says they are out of the water."));
                Mark(p, on);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] report message failed: " + e.Message); }
        }

        private static void Mark(PlayerControllerB p, bool on)
        {
            if (on) Drowning[p] = Time.time; else Drowning.Remove(p);
        }

        // host: tell everyone a line is out (on) or gone
        internal static void Tell(JumpingSpiderAI spider, PlayerControllerB p, bool on)
        {
            Apply(spider, (int)p.playerClientId, on);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider.NetworkObjectId); w.WriteValueSafe((int)p.playerClientId); w.WriteValueSafe(on);
                    nm.CustomMessagingManager.SendNamedMessageToAll(LineName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] could not tell the others: " + e.Message); }
        }

        internal static void OnLine(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender) || Net.IsHost) return;
                ulong id; int slot; bool on;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out slot); reader.ReadValueSafe(out on);
                JumpingSpiderAI a; JumpingSpiderAI.All.TryGetValue(id, out a);
                Apply(a, slot, on);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] line message failed: " + e.Message); }
        }

        private static void Apply(JumpingSpiderAI spider, int slot, bool on)
        {
            if (!on || spider == null) { Lassoed.Remove(slot); LassoedAt.Remove(slot); return; }
            Lassoed[slot] = spider; LassoedAt[slot] = Time.time;
            PlayerControllerB p = Net.Player(slot);
            if (p == null) return;
            GameObject g = new GameObject("HungToDry_lasso");
            g.AddComponent<LassoLine>().Init(spider, p, slot);
        }

        // is there water at this spot (flood or any water volume)?
        internal static Func<Vector3, bool> ExtraWet;       // test hook: a made-up pond

        internal static bool Wet(Vector3 spot)
        {
            if (ExtraWet != null && ExtraWet(spot)) return true;
            if (StowWeather.Wet(spot) || WildWater.Wet(spot)) return true;      // flood water, or the game's own ponds and lakes (WaterAvoid.cs)
            foreach (Collider c in Physics.OverlapSphere(spot + Vector3.up * 0.2f, 0.25f, ~0, QueryTriggerInteraction.Collide))
            {
                QuicksandTrigger q = c.GetComponent<QuicksandTrigger>();
                if (q != null && q.isWater) return true;
            }
            return false;
        }
    }

    // every game: the silk from Bob's mouth to the player's chest while the line is out
    internal class LassoLine : MonoBehaviour
    {
        private JumpingSpiderAI spider; private PlayerControllerB player; private int slot; private float born;
        private LineRenderer line; private const int Points = 16;

        internal void Init(JumpingSpiderAI s, PlayerControllerB p, int sl) { spider = s; player = p; slot = sl; born = Time.time; }

        private void LateUpdate()
        {
            JumpingSpiderAI cur;
            if (spider == null || player == null || player.isPlayerDead || !Lasso.Lassoed.TryGetValue(slot, out cur) || cur != spider) { Destroy(gameObject); return; }
            if (line == null)
            {
                Material m = WebShotLine.SilkMaterial();
                if (m == null) { Destroy(gameObject); return; }
                GameObject o = new GameObject("silk"); o.transform.SetParent(transform, false);
                line = o.AddComponent<LineRenderer>();
                line.useWorldSpace = true; line.positionCount = Points; line.generateLightingData = true;
                line.sharedMaterial = m; line.startWidth = 0.09f; line.endWidth = 0.05f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                WebSilk.Dress(line, 0.09f, 0.05f);
            }
            Vector3 a = spider.MouthPoint(), b = player.transform.position + Vector3.up * 1.1f;
            float reach = Mathf.Clamp01((Time.time - born) / WebShot.FlyOut);
            Vector3 end = Vector3.Lerp(a, b, reach);
            float sag = Mathf.Min(0.5f, Vector3.Distance(a, b) * 0.03f) * (1f - reach * 0.8f);   // pulled taut as it lands
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                line.SetPosition(i, Vector3.Lerp(a, end, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag));
            }
        }
    }

    public partial class JumpingSpiderAI
    {
        private PlayerControllerB lassoFor; private int lassoPhase;      // 0 none, 1 running to the shore, 2 pulling
        private float lassoAt, lassoDryAt, nextLassoLook, lassoRestUntil, lassoLog; private int lassoTries;
        private Vector3 lassoGoal;

        // host, every frame from AttackUpdate. True = he is on a drowning player this frame.
        private bool LassoUpdate()
        {
            if (!Net.IsHost || !Bob || !Plugin.JumpingSpiderLasso.Value) { if (lassoFor != null) LassoEnd("switched off or not the named spider", false); return false; }
            if (lassoFor == null) { LassoLook(); if (lassoFor == null) return false; }
            PlayerControllerB p = lassoFor;
            if (!p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p) || isEnemyDead || stunNormalizedTimer > 0f) { LassoEnd("the player or he is out of it", false); return false; }
            bool drowning = Lasso.IsDrowning(p);
            if (lassoPhase == 1)
            {
                if (!drowning) { LassoEnd("they got out by themselves", false); return false; }
                Vector3 chest = p.transform.position + Vector3.up * 1.1f;
                if (Vector3.Distance(MouthPoint(), chest) <= Lasso.ThrowRange && Sees(chest))
                {
                    lassoPhase = 2; lassoAt = Time.time; lassoDryAt = 0f; lassoTries++;
                    if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
                    moveTowardsDestination = false;
                    Lasso.Tell(this, p, true);
                    Plugin.Dbg("[HTD-LASSO] throw " + lassoTries + " at " + p.playerUsername + ", " + Vector3.Distance(MouthPoint(), chest).ToString("0.0") + " m.");
                }
                else if (Time.time - lassoAt > Lasso.RunSeconds) { LassoEnd("could not get a line to them", true); return false; }
            }
            else
            {
                Vector3 to = p.transform.position - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
                if (!drowning) { if (lassoDryAt <= 0f) lassoDryAt = Time.time; }
                else lassoDryAt = 0f;
                if (lassoDryAt > 0f && Time.time - lassoDryAt > 0.8f) { LassoEnd("they are out of the water", false); return true; }
                if (Time.time - lassoAt > Lasso.PullSeconds) { LassoEnd("the pull did not get them out", true); return true; }
                if (Time.time >= lassoLog) { lassoLog = Time.time + 1f; Plugin.Dbg("[HTD-LASSO] pulling " + p.playerUsername + ", " + Flat(p.transform.position, transform.position).ToString("0.0") + " m away."); }
            }
            watching = p;
            return true;
        }

        private float NearestDrowning()
        {
            float d = float.MaxValue;
            foreach (PlayerControllerB p in Lasso.Drowning.Keys) if (p != null) d = Mathf.Min(d, Vector3.Distance(transform.position, p.transform.position));
            return d;
        }

        private void LassoLook()
        {
            if (Time.time < nextLassoLook || Time.time < lassoRestUntil) return;
            nextLassoLook = Time.time + 0.25f;
            if (!CanRescue() || fetchStep != FetchStep.None) { if (Lasso.Drowning.Count > 0 && Time.time >= lassoLog) { lassoLog = Time.time + 2f; Plugin.Dbg("[HTD-LASSO] someone is drowning but he is busy: " + mood + (stowed ? ", stowed" : "") + (Recalled ? ", recalled" : "") + "."); } return; }
            PlayerControllerB best = null; float bd = Lasso.LookRange;
            foreach (KeyValuePair<PlayerControllerB, float> kv in Lasso.Drowning)
            {
                PlayerControllerB p = kv.Key;
                if (p == null || !Lasso.IsDrowning(p) || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                if (p.isInsideFactory != !isOutside) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            if (best == null) { if (Lasso.Drowning.Count > 0 && Time.time >= lassoLog) { lassoLog = Time.time + 2f; Plugin.Dbg("[HTD-LASSO] someone is drowning but he is out of range or on another level (" + mood + ", nearest drowning player " + NearestDrowning().ToString("0") + " m)."); } return; }
            Vector3 shore;
            if (!ShoreSpot(best, out shore)) { lassoRestUntil = Time.time + 3f; return; }
            if (Jumping) CancelJumps("a drowning player");
            if (SpiderFetch.Carrying(this)) FetchStop("a drowning player", true);
            lassoFor = best; lassoPhase = 1; lassoAt = Time.time; lassoGoal = shore; lassoTries = 0;
            victim = best; watching = best; looking = null; helping = false; hopping = false; pouncing = false; prey = null;
            if (mood != Mood.Calm && mood != Mood.Perch && mood != Mood.Landed) SetMood(Mood.Calm);
            Plugin.Dbg("[HTD-LASSO] sets off for " + best.playerUsername + ", " + bd.ToString("0") + " m away, shore spot " + shore + ".");
        }

        // dry ground on the NavMesh near them: closest to the player, no water at the spot, clear line to their chest
        private bool ShoreSpot(PlayerControllerB p, out Vector3 shore)
        {
            shore = default(Vector3);
            Vector3 at = p.transform.position; float best = float.MaxValue; bool found = false;
            for (int i = 0; i < 24; i++)
            {
                Vector3 probe = at + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (3f + 1.5f * (i / 8));
                NavMeshHit h;
                if (!NavMesh.SamplePosition(probe, out h, 3f, NavMesh.AllAreas)) continue;
                if (Lasso.Wet(h.position)) continue;
                float d = Vector3.Distance(h.position, at), run = Vector3.Distance(h.position, transform.position);
                if (run >= best || d < 3.5f || d > Lasso.ThrowRange - 2f) continue;       // not on the water's edge (the pull would stop short of it), and the least running for him
                if (Physics.Linecast(h.position + Vector3.up * 0.6f, at + Vector3.up * 1.1f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                best = run; shore = h.position; found = true;
            }
            return found;
        }

        private void LassoEnd(string why, bool failed)
        {
            if (lassoFor == null) return;
            if (lassoPhase == 2) Lasso.Tell(this, lassoFor, false);
            Plugin.Dbg("[HTD-LASSO] over: " + why + ".");
            bool again = failed && lassoPhase == 2 && lassoTries < Lasso.Tries && Lasso.IsDrowning(lassoFor);
            watching = null; nextMove = Time.time + 0.5f;
            if (again) { lassoPhase = 1; lassoAt = Time.time; victim = lassoFor; return; }   // throw again
            lassoFor = null; lassoPhase = 0; victim = null; lassoTries = 0;
            if (failed) lassoRestUntil = Time.time + Lasso.Rest;
        }

        // host, from the AI interval: run to the shore spot while a rescue of this kind is on
        private bool LassoInterval()
        {
            if (lassoFor == null || mood != Mood.Calm || Jumping) return false;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                if (lassoPhase == 1 && Flat(transform.position, lassoGoal) > 1.2f) { agent.speed = RescueRun; SetDestinationToPosition(lassoGoal, false); }
                else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            }
            base.DoAIInterval();
            return true;
        }
    }
}
