// Bob's drowning lasso (the named jumping spider only). A player's own game knows when they are drowning (head under water, or sinking
// in quicksand), so it tells the host with one small message (HungToDry.Drowning). The host's Bob, if he is within LookRange, runs to dry
// ground near them (never into the water), spits a silk line at them (the same silk as the web shot) and tells every game (HungToDry.Lasso).
// The drowned player's own game then drags them toward Bob at PullSpeed, lifting them to the surface, and holds the air timer full, so they
// cannot die mid-pull. When they are out of the water the host lets go. Up to LassoTries throws, then he gives up for a while.
// Starts only for a head under water for UnderSeconds (not wading) or quicksand sinking; covers ponds and flood water. Skips cocooned players. Log tag: [HTD-LASSO].
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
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
        internal static float StallSeconds = 2f;    // s a pull may go without gaining before he tries from another side
        internal static float StallAngle = 70f;     // degrees either side of a stalled pull's direction that the next spot keeps out of
        internal static float UnderSeconds = 3f;    // s the head has to stay under, without a break, before it counts
        private static float underSince = -1f;      // this game's own player: when their head went under (-1 = it is not)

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
            // isUnderwater is true ankle deep, so only a head held under starts a rescue; once on the line it runs until they are out of the water
            if (!HeadUnder(me)) underSince = -1f; else if (underSince < 0f) underSince = Time.time;
            bool under = underSince >= 0f && Time.time - underSince >= UnderSeconds;
            int slot = (int)me.playerClientId;
            bool onLine = Lassoed.ContainsKey(slot);
            bool drowning = me.isPlayerControlled && !me.isPlayerDead && (under || onLine && InWater(me) || me.isSinking && me.sinkingValue > 0.5f);
            if (Time.time >= nextReport && (drowning || reported))
            {
                nextReport = Time.time + 0.4f; reported = drowning;
                Report(me, drowning);
            }
            JumpingSpiderAI sp;
            if (!Lassoed.TryGetValue(slot, out sp)) return;
            float at;
            if (LassoedAt.TryGetValue(slot, out at) && Time.time - at > PullCutoff)
            {
                Lassoed.Remove(slot); LassoedAt.Remove(slot);
                Plugin.Dbg("[HTD-LASSO] the line has been out for " + PullCutoff.ToString("0") + " s: letting go on this game.");
                return;
            }
            if (sp == null || sp.isEnemyDead || me.isPlayerDead) { Lassoed.Remove(slot); return; }
            Pull(me, sp);
        }

        // isUnderwater can stay true on dry ground after leaving water (QuicksandTrigger.OnExit does not clear the local player's),
        // so also ask whether the body still touches that water
        private static bool InWater(PlayerControllerB p)
        {
            return p.isUnderwater && p.underwaterCollider != null && p.underwaterCollider.bounds.Intersects(p.thisController.bounds);
        }

        // the game's own drowning test (PlayerControllerB.SetFaceUnderwaterFilters): the camera is inside the water
        private static bool HeadUnder(PlayerControllerB p)
        {
            return p.isUnderwater && p.underwaterCollider != null && p.underwaterCollider.bounds.Contains(p.gameplayCamera.transform.position);
        }

        private static void Pull(PlayerControllerB me, JumpingSpiderAI sp)
        {
            Vector3 to = sp.transform.position - me.transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            bool atFeet = flat.magnitude < (HeadUnder(me) ? 0.1f : 0.9f);   // a head still under comes right onto his dry spot: 0.9 m short can still be water
            if (!InWater(me) && !me.isSinking || atFeet && !HeadUnder(me)) return;    // out of the water (or head up at his feet): nothing more to pull
            Vector3 v = (atFeet ? Vector3.zero : flat.normalized * PullSpeed) + Vector3.up * Lift;   // a head still under is lifted and keeps its air
            if (me.thisController != null && me.thisController.enabled) me.thisController.Move(v * Time.deltaTime);
            StartOfRound.Instance.drowningTimer = 1f;                       // full air while he pulls
            if (me.isSinking) me.sinkingValue = Mathf.Max(0f, me.sinkingValue - 0.8f * Time.deltaTime);
        }

        private static void Report(PlayerControllerB me, bool on)
        {
            if (Net.IsHost) { Mark(me, on); return; }
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsClient) return;
                using (FastBufferWriter w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(on);
                    nm.CustomMessagingManager.SendNamedMessage(ReportName, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] could not report drowning: " + e.Message); }
        }

        // host: a joiner says it is drowning (or not). Only the sender's own player counts.
        internal static void OnReport(ulong sender, FastBufferReader reader)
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
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (FastBufferWriter w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider.NetworkObjectId); w.WriteValueSafe((int)p.playerClientId); w.WriteValueSafe(on);
                    nm.CustomMessagingManager.SendNamedMessageToAll(LineName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-LASSO] could not tell the others: " + e.Message); }
        }

        internal static void OnLine(ulong sender, FastBufferReader reader)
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
            JumpingSpiderAI had;
            if (Lassoed.TryGetValue(slot, out had) && had == spider) { LassoedAt[slot] = Time.time; return; }   // the same line, kept out: only its time starts again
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
        private float stallAt, walkUntil; private Vector3 stallPos;             // where and when the pulled player last got somewhere
        private bool lassoMoving, shoreWalk;                                    // walking round with the line out; could he walk to the spot last found
        private readonly List<Vector3> stalled = new List<Vector3>();           // flat directions (player to him) that a pull stalled in

        private bool StalledSide(Vector3 player, Vector3 spot)
        {
            Vector3 d = spot - player; d.y = 0f;
            for (int i = 0; i < stalled.Count; i++) if (Vector3.Angle(stalled[i], d) < Lasso.StallAngle) return true;
            return false;
        }

        private int lassoRan;     // the last frame LassoUpdate was reached

        // host, every frame: dying, stowing away, being recalled or leaping clear of something stops LassoUpdate being reached
        private void LassoWatch()
        {
            if (lassoFor != null && Time.frameCount - lassoRan > 1) LassoEnd("he was taken away from it", false);
        }

        // host, every frame from AttackUpdate. True = he is on a drowning player this frame.
        private bool LassoUpdate()
        {
            lassoRan = Time.frameCount;
            if (!Net.IsHost || !Bob || !Plugin.JumpingSpiderLasso.Value) { if (lassoFor != null) LassoEnd("switched off or not the named spider", false); return false; }
            if (lassoFor == null) { LassoLook(); if (lassoFor == null) return false; }
            PlayerControllerB p = lassoFor;
            if (!p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p) || isEnemyDead || stunNormalizedTimer > 0f) { LassoEnd("the player or he is out of it", false); return false; }
            bool drowning = Lasso.IsDrowning(p);
            if (lassoPhase == 1)
            {
                if (!drowning) { LassoEnd("they got out by themselves", false); return false; }
                Vector3 chest = p.transform.position + Vector3.up * 1.1f;
                // only from dry ground and not on top of them, or the pull has nowhere to take them: until then he runs to the shore spot
                if (Vector3.Distance(MouthPoint(), chest) <= Lasso.ThrowRange && Flat(transform.position, p.transform.position) > 1.5f && !Lasso.Wet(transform.position) && Sees(chest))
                {
                    lassoPhase = 2; lassoAt = Time.time; lassoDryAt = 0f; lassoTries++;
                    lassoMoving = false; stallAt = Time.time; stallPos = p.transform.position;
                    if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
                    moveTowardsDestination = false;
                    Lasso.Tell(this, p, true);
                    Plugin.Dbg("[HTD-LASSO] throw " + lassoTries + " at " + p.playerUsername + ", " + Vector3.Distance(MouthPoint(), chest).ToString("0.0") + " m.");
                }
                else if (Time.time - lassoAt > Lasso.RunSeconds) { LassoEnd("could not get a line to them", true); return false; }
                // they drifted up to him or to where he is heading: pick another dry spot further back
                else if (Time.time >= nextLassoLook && (Flat(transform.position, p.transform.position) <= 1.5f || Flat(lassoGoal, p.transform.position) < 3f))
                {
                    nextLassoLook = Time.time + 1f;   // (a search is 160 probes)
                    Vector3 spot;
                    if (ShoreSpot(p, Below(), out spot)) lassoGoal = spot;
                }
            }
            else
            {
                Vector3 to = p.transform.position - transform.position; to.y = 0f;
                if (!lassoMoving && to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
                if (drowning) lassoDryAt = 0f;
                else if (lassoDryAt <= 0f) lassoDryAt = Time.time;
                if (lassoDryAt > 0f && Time.time - lassoDryAt > 0.8f) { LineCraft.Practised(false); LassoEnd("they are out of the water", false); return true; }   // (a little line practice: JumpingSpiderLineCraft.cs)
                if (drowning) PullCheck(p);
                if (Time.time - lassoAt > Lasso.PullSeconds) { LassoEnd("the pull did not get them out", true); return true; }
                if (Time.time >= lassoLog) { lassoLog = Time.time + 1f; Plugin.Dbg("[HTD-LASSO] pulling " + p.playerUsername + ", " + Flat(p.transform.position, transform.position).ToString("0.0") + " m away."); }
            }
            watching = p;
            return true;
        }

        // host, while pulling a drowning player. The pull is a straight line, so something solid between (the ship's edge, a block)
        // holds them for good: when they stop getting anywhere, he walks round to another side with the line still out (it holds
        // their air all the way, so this is never less help than standing there). No other side: he stays.
        private void PullCheck(PlayerControllerB p)
        {
            Vector3 at = p.transform.position;
            if (lassoMoving)
            {
                if (Flat(transform.position, lassoGoal) > 1.2f && Time.time < walkUntil) { lassoAt = Time.time; return; }
                lassoMoving = false; lassoAt = stallAt = Time.time; stallPos = at;
                Lasso.Tell(this, p, true);          // (the victim's own game gives the line its full time again)
                return;
            }
            if ((at - stallPos).sqrMagnitude > 0.0625f) { stallPos = at; stallAt = Time.time; return; }
            if (Time.time - stallAt < Lasso.StallSeconds) return;
            stallAt = Time.time;
            Vector3 way = transform.position - at; way.y = 0f;
            if (lassoTries >= Lasso.Tries || way.sqrMagnitude < 0.01f) return;
            if (mood != Mood.Calm || Jumping || agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                // up on a perch he cannot walk (LassoInterval would not move him), so this costs no throw
                Plugin.Dbg("[HTD-LASSO] the pull is not gaining and he cannot walk from here (" + mood + "): holding on.");
                return;
            }
            stalled.Add(way);
            Vector3 spot;
            if (!ShoreSpot(p, Below(), out spot) || !shoreWalk)
            {
                stalled.RemoveAt(stalled.Count - 1);
                Plugin.Dbg("[HTD-LASSO] the pull is not gaining (" + Flat(at, transform.position).ToString("0.0") + " m away) and there is no other side to pull from: holding on.");
                return;
            }
            lassoTries++; lassoMoving = true; lassoGoal = spot; walkUntil = Time.time + Lasso.RunSeconds; lassoAt = Time.time;
            Lasso.Tell(this, p, true);
            Plugin.Dbg("[HTD-LASSO] the pull is not gaining (" + Flat(at, transform.position).ToString("0.0") + " m away): walks round with the line out, to " + spot.ToString("F1") + ".");
        }

        private float NearestDrowning()
        {
            float d = float.MaxValue;
            foreach (PlayerControllerB p in Lasso.Drowning.Keys) if (p != null) d = Mathf.Min(d, Vector3.Distance(transform.position, p.transform.position));
            return d;
        }

        // somebody is drowning and he is not on it: time to say why again (every 2 s at most)
        private bool DrowningLogDue()
        {
            if (Lasso.Drowning.Count == 0 || Time.time < lassoLog) return false;
            lassoLog = Time.time + 2f;
            return true;
        }

        private void LassoLook()
        {
            if (Time.time < nextLassoLook || Time.time < lassoRestUntil) return;
            nextLassoLook = Time.time + 0.25f;
            if (!CanRescue() || fetchStep != FetchStep.None)
            {
                if (DrowningLogDue()) Plugin.Dbg("[HTD-LASSO] someone is drowning but he is busy: " + mood + (stowed ? ", stowed" : "") + (Recalled ? ", recalled" : "") + ".");
                return;
            }
            PlayerControllerB best = null; float bd = Lasso.LookRange;
            foreach (KeyValuePair<PlayerControllerB, float> kv in Lasso.Drowning)
            {
                PlayerControllerB p = kv.Key;
                if (p == null || !Lasso.IsDrowning(p) || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                if (p.isInsideFactory != !isOutside) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < bd) { bd = d; best = p; }
            }
            if (best == null)
            {
                if (DrowningLogDue()) Plugin.Dbg("[HTD-LASSO] someone is drowning but he is out of range or on another level (" + mood + ", nearest drowning player " + NearestDrowning().ToString("0") + " m).");
                return;
            }
            // a rescue takes every frame, so a perch or landing he is in would never end and he could not walk: finish a landing first,
            // and get down from a perch (or a cruiser roof) only once there is a dry spot to go to, or he is left behind for nothing
            if (mood == Mood.Landed) { CancelJumps("a drowning player"); return; }
            Vector3 shore;
            stalled.Clear(); lassoMoving = false;       // a new rescue: every side is open again
            if (!ShoreSpot(best, Below(), out shore)) { lassoRestUntil = Time.time + 3f; return; }
            if (mood == Mood.Perch && MedicSafeDown()) { CancelJumps("a drowning player"); ComeDown("someone is drowning"); return; }
            if (Jumping) CancelJumps("a drowning player");
            if (SpiderFetch.Carrying(this)) FetchStop("a drowning player", true);
            lassoFor = best; lassoPhase = 1; lassoAt = Time.time; lassoGoal = shore; lassoTries = 0;
            victim = best; watching = best; looking = null; helping = false; hopping = false; pouncing = false; prey = null;
            if (mood != Mood.Calm && mood != Mood.Perch && mood != Mood.Landed) SetMood(Mood.Calm);
            Plugin.Dbg("[HTD-LASSO] sets off for " + best.playerUsername + ", " + bd.ToString("0") + " m away, shore spot " + shore + ".");
        }

        // where he would walk from: where he stands, or the ground under a perch or cruiser roof (no path starts up there)
        private Vector3 Below()
        {
            Vector3 at = transform.position;
            if (agent != null && agent.enabled && agent.isOnNavMesh) return at;
            NavMeshHit g;
            return NavMesh.SamplePosition(new Vector3(at.x, carRide ? at.y - 3f : trunkAt.y, at.z), out g, 10f, NavMesh.AllAreas) ? g.position : at;
        }

        // dry ground on the NavMesh near them: the least running for him (from 'from'), no water at the spot, clear line to their chest
        private bool ShoreSpot(PlayerControllerB p, Vector3 from, out Vector3 shore)
        {
            shore = default(Vector3);
            Vector3 at = p.transform.position; float best = float.MaxValue; bool found = false;
            // a spot he can walk to beats a nearer one he cannot (he would stand there until he gave up)
            float bestWalk = float.MaxValue; Vector3 walkSpot = default(Vector3); bool walk = false;
            NavMeshPath path = new NavMeshPath(); long began = System.Diagnostics.Stopwatch.GetTimestamp();
            // deep water: the bank is well above them and further off, so look from the water's surface too, out to 9 m
            Collider w = p.underwaterCollider;
            float surface = w != null && w.bounds.Contains(at) ? w.bounds.max.y : at.y;
            for (int i = 0; i < 160; i++)
            {
                Vector3 probe = at + Quaternion.Euler(0f, (i % 16) * 22.5f, 0f) * Vector3.forward * (3f + 1.5f * (i / 16 % 5));
                if (i >= 80) probe.y = surface + 1f;
                NavMeshHit h;
                if (!NavMesh.SamplePosition(probe, out h, 3f, NavMesh.AllAreas)) continue;
                if (Lasso.Wet(h.position) || StalledSide(at, h.position)) continue;
                float d = Vector3.Distance(h.position, at), run = Vector3.Distance(h.position, from);
                if (run >= bestWalk || d < 3.5f || d > Lasso.ThrowRange - 2f) continue;       // not on the water's edge (the pull would stop short of it), and the least running for him
                if (Physics.Linecast(h.position + Vector3.up * 0.6f, at + Vector3.up * 1.1f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (run < best) { best = run; shore = h.position; found = true; }
                // (walkable = what WaterWalkPatch lets him walk: a complete path, no water at the end or on the way)
                if (agent != null && !WildWater.Wet(h.position, WildWater.RouteDepth) && NavMesh.CalculatePath(from, h.position, agent.areaMask, path)
                    && path.status == NavMeshPathStatus.PathComplete && !WildWater.RouteWet(path))
                { bestWalk = run; walkSpot = h.position; walk = true; }
            }
            if (walk) shore = walkSpot;
            shoreWalk = walk;
            string result = "none";
            if (walk) result = "walkable spot";
            else if (found) result = "only a spot with no full path";
            Plugin.Dbg("[HTD-LASSO] dry spot search: " + ((System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0") + " ms, " + result + ".");
            return found;
        }

        private void LassoEnd(string why, bool failed)
        {
            if (lassoFor == null) return;
            if (lassoPhase == 2) Lasso.Tell(this, lassoFor, false);
            lassoMoving = false;
            Plugin.Dbg("[HTD-LASSO] over: " + why + ".");
            bool again = failed && lassoPhase == 2 && lassoTries < Lasso.Tries && Lasso.IsDrowning(lassoFor);
            watching = null; nextMove = Time.time + 0.5f;
            PlayerControllerB was = lassoFor;
            if (again) { lassoPhase = 1; lassoAt = Time.time; victim = lassoFor; return; }   // throw again
            lassoFor = null; lassoPhase = 0; lassoTries = 0;
            if (victim == was) victim = null;   // (not if something else has given him another since)
            if (failed) lassoRestUntil = Time.time + Lasso.Rest;
        }

        // host, from the AI interval: run to the shore spot while a rescue of this kind is on
        private bool LassoInterval()
        {
            if (lassoFor == null || mood != Mood.Calm || Jumping) return false;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                // (still in the water 1.2 m short of a shore spot: go on to it, he only throws from dry ground)
                bool walk = lassoMoving && lassoPhase == 2
                    || lassoPhase == 1 && (Flat(transform.position, lassoGoal) > 1.2f || Lasso.Wet(transform.position) && Flat(transform.position, lassoGoal) > 0.1f);
                if (walk) { agent.speed = RescueRun; SetDestinationToPosition(lassoGoal, false); }
                else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            }
            base.DoAIInterval();
            return true;
        }
    }
}
