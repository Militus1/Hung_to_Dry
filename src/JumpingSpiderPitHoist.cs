// Bob hoists a dead crewmate's body out of a death pit (the named jumping spider only, in the facility). Militus, 26 Dec 2026:
// "he can jump down, attach his line then head back up and start hoisting". He walks to the edge above the body, jumps down, ties a
// line on, climbs back to the walkway, hauls the body up and guards it there. Where he could not get down and up again he throws the
// line from the ledge. A crewmate in trouble, the horn, a hit, or somebody taking the body stops it, and he climbs out first.
// The host decides and moves him; it sends where he and the line are about 12 times a second, so a late listener catches up.
// Each game ties its own copy of the body to the line (the game simulates ragdolls separately on every machine). Log tag: [PITHOIST].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class PitHoist
    {
        internal const string Name = "HungToDry.PitHoist";
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "JumpingSpiderPitHoist", true,
                "Your named jumping spider hauls a dead crewmate's body out of a death pit in the facility on a silk line, then guards it. Host's setting.");
        }

        // what every game is told
        internal const byte End = 0, Moving = 1, Line = 2, Haul = 3;

        internal const float LedgeHigh = 30f;                          // m: how far below the walkway a body still counts (change it here; Militus: 12 was too short)
        internal static float LedgeLow = 2.5f;                         // m: nearer than this is no pit
        internal static float ClimbSpeed = 2.5f, HurrySpeed = 4.5f, HaulSpeed = 1.2f, OverLip = 1.3f;

        // why a body is being left: each reason at most once in 10 s
        private static readonly Dictionary<string, float> noted = new Dictionary<string, float>();
        internal static void Note(string key, string why)
        {
            float now = Time.realtimeSinceStartup, last;
            if (noted.TryGetValue(key, out last) && now - last < 10f) return;
            noted[key] = now;
            Plugin.Dbg("Jumping Spider: [PITHOIST] no: " + why);
        }

        private static int Mask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault; } }

        private static bool Floor(Vector3 at, out RaycastHit h)
        {
            return Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out h, 1.6f, Mask, QueryTriggerInteraction.Ignore);
        }

        private static bool Open(Vector3 a, Vector3 b) { return !Physics.Linecast(a, b, Mask, QueryTriggerInteraction.Ignore); }

        // what is at the body: does something there kill players, and would it get him too?
        internal static void Around(Vector3 body, out bool killsPlayers, out bool killsHim)
        {
            killsPlayers = killsHim = false;
            foreach (Collider c in Physics.OverlapCapsule(body, body + Vector3.up * 4f, 0.5f, ~0, QueryTriggerInteraction.Collide))
            {
                if (c.GetComponent<OutOfBoundsTrigger>() != null) killsHim = true;
                KillLocalPlayer k = c.GetComponent<KillLocalPlayer>();
                if (k != null && k.destroyEnemies) killsHim = true;
                if (SafetyLine.Kills(c)) killsPlayers = true;
            }
        }

        // The nearest walkway spot above the body that he can walk to, and the open air just past its edge that the line runs through.
        internal static bool Ledge(Vector3 body, Vector3 from, bool fromOnMesh, out Vector3 ledge, out Vector3 over, out string why)
        {
            int offMesh = 0, height = 0, blocked = 0, noPath = 0;
            ledge = over = Vector3.zero;
            float best = float.MaxValue;
            NavMeshPath path = new NavMeshPath();
            for (float up = 3f; up <= LedgeHigh + 1f; up += 2f)     // (each look reaches 1.2 m up and down, so no height is missed)
                foreach (float r in new[] { 1.5f, 3f, 4.5f, 6f })
                    for (int k = 0; k < 16; k++)
                    {
                        NavMeshHit n;
                        if (!NavMesh.SamplePosition(body + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * r + Vector3.up * up, out n, 1.2f, NavMesh.AllAreas)) { offMesh++; continue; }
                        float high = n.position.y - body.y;
                        if (high < LedgeLow || high > LedgeHigh) { height++; continue; }
                        Vector3 way = body - n.position; way.y = 0f;
                        if (way.sqrMagnitude < 0.04f) continue;
                        way.Normalize();
                        Vector3 edge = n.position;
                        RaycastHit h;
                        for (float d = 0.25f; d <= 7f; d += 0.25f)
                        {
                            if (!Floor(edge + way * 0.25f, out h) || Mathf.Abs(h.point.y - n.position.y) > 0.6f) break;
                            edge = h.point;
                        }
                        Vector3 air = edge + way * 0.7f;
                        Vector3 top = new Vector3(air.x, n.position.y + OverLip, air.z), low = new Vector3(air.x, body.y + 0.9f, air.z);
                        if (!Open(n.position + Vector3.up * OverLip, top) || !Open(top, low) || !Open(low, body + Vector3.up * 0.9f)) { blocked++; continue; }
                        Vector3 flat = body - air; flat.y = 0f;
                        float score = flat.magnitude + high * 0.2f + Vector3.Distance(from, n.position) * 0.05f;
                        if (score >= best) continue;
                        if (fromOnMesh && (!NavMesh.CalculatePath(from, n.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)) { noPath++; continue; }
                        best = score; ledge = n.position; over = air;
                    }
            why = "looks with no floor " + offMesh + ", floor under " + LedgeLow + " m or over " + LedgeHigh + " m above it " + height + ", no clear line past the edge " + blocked + ", no way to walk there " + noPath;
            return best < float.MaxValue;
        }

        // a living crewmate who may need him: they come before any body
        internal static bool SomeoneNeedsHim()
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && (p.inAnimationWithEnemy != null || p.sinkingValue > 0.3f || Cocoon.IsCocooned(p))) return true;
            return false;
        }

        // the game's own beam has started on it (the teleporter): hands off, or the line would drag it back
        internal static bool Beaming(DeadBodyInfo body) { return body.beamUpParticle != null && body.beamUpParticle.isPlaying; }

        // ---- every game ----
        private static readonly Dictionary<ulong, PitHoistDraw> draws = new Dictionary<ulong, PitHoistDraw>();

        internal static PitHoistDraw Drawn(ulong id) { PitHoistDraw d; return draws.TryGetValue(id, out d) ? d : null; }

        private static void Apply(ulong id, byte stage, int slot, Vector3 at, float yaw, Vector3 end)
        {
            PitHoistDraw d = Drawn(id);
            if (stage == End) { if (d != null) d.Finish(); draws.Remove(id); return; }
            JumpingSpiderAI spider = JumpingSpiderAI.Find(id);
            if (spider == null) return;
            if (d == null)
            {
                d = new GameObject("HungToDry_pithoist").AddComponent<PitHoistDraw>();
                draws[id] = d;
                d.At = at; d.Yaw = yaw; d.transform.position = end;
            }
            d.Spider = spider; d.Stage = stage; d.Slot = slot; d.At = at; d.Yaw = yaw; d.LineEnd = end; d.Heard = Time.time;
        }

        internal static void Tell(JumpingSpiderAI spider, byte stage, int slot, Vector3 at, float yaw, Vector3 end)
        {
            ulong id = spider.NetworkObjectId;
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer && nm.ConnectedClientsIds.Count >= 2)
                    using (var w = new Unity.Netcode.FastBufferWriter(64, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(id); w.WriteValueSafe(stage); w.WriteValueSafe(slot); w.WriteValueSafe(at); w.WriteValueSafe(yaw); w.WriteValueSafe(end);
                        nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                    }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[PITHOIST] could not tell the others: " + e.Message); }
            Apply(id, stage, slot, at, yaw, end);
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender) || Net.IsHost) return;
                ulong id; byte stage; int slot; Vector3 at, end; float yaw;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out stage); reader.ReadValueSafe(out slot); reader.ReadValueSafe(out at); reader.ReadValueSafe(out yaw); reader.ReadValueSafe(out end);
                Apply(id, stage, slot, at, yaw, end);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[PITHOIST] message failed: " + e.Message); }
        }
    }

    // every game: his silk line, and the body tied to its end while it is hauled
    internal class PitHoistDraw : MonoBehaviour
    {
        internal JumpingSpiderAI Spider; internal byte Stage; internal int Slot; internal float Yaw, Heard;
        internal Vector3 At, LineEnd;
        private DeadBodyInfo tied; private bool exactBefore;
        private LineRenderer silk; private const int Points = 8;
        private bool over;

        internal void Finish() { over = true; Untie(); Destroy(gameObject); }

        private void Untie()
        {
            if (tied == null) return;
            if (tied.attachedTo == transform) { tied.attachedTo = null; tied.attachedLimb = null; tied.matchPositionExactly = exactBefore; }   // only what is still ours
            tied = null;
        }

        private void OnDestroy() { Untie(); }

        private void LateUpdate()
        {
            if (over) return;
            if (Spider == null || Spider.isEnemyDead || Time.time - Heard > 2f) { Finish(); return; }
            transform.position = Vector3.Lerp(transform.position, LineEnd, 1f - Mathf.Exp(-18f * Time.deltaTime));
            PlayerControllerB p = Net.Player(Slot);
            DeadBodyInfo body = Stage == PitHoist.Haul && p != null && p.isPlayerDead ? p.deadBody : null;
            if (body != null && (body.deactivated || PitHoist.Beaming(body) || JumpingSpiderAI.Holder(body) != null)) body = null;
            if (body != tied) Untie();
            if (body != null)
            {
                if (tied == null) { tied = body; exactBefore = body.matchPositionExactly; body.SetBodyPartsKinematic(false); }
                if (body.attachedTo == null)    // (something else holding it: left alone)
                {
                    body.attachedTo = transform; body.attachedLimb = body.bodyParts[JumpingSpiderAI.HoistLimb]; body.matchPositionExactly = true;
                }
            }
            if (Stage == PitHoist.Moving) { if (silk != null) silk.enabled = false; return; }
            if (silk == null) silk = SafetyLine.Silk(transform, Points, 0.03f, 0.022f);
            if (silk == null) return;
            silk.enabled = true;
            Vector3 a = Spider.MouthPoint(), b = transform.position;
            for (int i = 0; i < Points; i++) silk.SetPosition(i, Vector3.Lerp(a, b, i / (float)(Points - 1)));
        }
    }

    public partial class JumpingSpiderAI
    {
        internal static int HoistLimb { get { return BodyPart; } }

        private enum Hoist { None, Walk, Down, Tie, Climb, Haul, Back }
        private Hoist hoist;                                   // host
        private PlayerControllerB hoistFor;
        private DeadBodyInfo hoistBody, hoisted;               // hoisted: brought up, so he stands by it
        private readonly Dictionary<DeadBodyInfo, float> hoistNotTill = new Dictionary<DeadBodyInfo, float>();   // no pit, no way, or given up: asked again later
        private Vector3 hoistLedge, hoistOver, hoistFoot, hoistEnd, hoistedAt, hoistSeen;
        private bool hoistThrow, hoistHurry;
        private float hoistLooked, hoistHaulLimit;
        private float hoistSince, hoistBegan, nextHoistLook, nextHoistTell, hoistStunned;
        private readonly Queue<Vector3> hoistWay = new Queue<Vector3>();   // where he (or, hauling, the body) goes next

        private bool Hoisting { get { return hoist != Hoist.None; } }
        private bool HoistOff { get { return hoist != Hoist.None && hoist != Hoist.Walk; } }   // moved by hand, off the nav mesh

        // host. True = he has started on a body: from the guard, his own rider's; else any crewmate's he comes across.
        private bool HoistLook()
        {
            hoistLooked = Time.time;
            if (hoist != Hoist.None) return true;
            if (Time.time < nextHoistLook)
            {
                if (nextHoistLook - Time.time > 1.5f && DeadBodyAbout()) HoistNote("cooldown", "cooling down after the last one, " + (nextHoistLook - Time.time).ToString("0") + " s left.");
                return false;
            }
            nextHoistLook = Time.time + 1f;
            if (!DeadBodyAbout()) return false;
            StartOfRound s = StartOfRound.Instance;
            string state = HoistBusyReason(s);
            if (state != null) { HoistNote("state", state + "."); return false; }
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerDead) continue;
                DeadBodyInfo body = p.deadBody;
                if (body == null) continue;
                string no = HoistBodyReason(p, body);
                if (no != null) { HoistNote("body" + p.playerClientId, p.playerUsername + "'s body: " + no + "."); continue; }
                Rigidbody limb = body.bodyParts[HoistLimb];
                Vector3 at = limb.position;
                Vector3 off = at - transform.position;
                if (at.y >= InsideBelow) no = "it is outside (y " + at.y.ToString("F1") + ")";
                else if (limb.velocity.sqrMagnitude > 0.25f) no = "it is still moving (" + limb.velocity.magnitude.ToString("0.00") + " m/s)";
                else if (guardFor == null && (Mathf.Abs(off.y) > PitHoist.LedgeHigh || off.x * off.x + off.z * off.z > 30f * 30f))
                    no = "too far from him (" + Mathf.Abs(off.y).ToString("0.0") + " m up or down, " + Mathf.Sqrt(off.x * off.x + off.z * off.z).ToString("0.0") + " m across)";
                if (no != null) { HoistNote("where" + p.playerClientId, p.playerUsername + "'s body at " + at.ToString("F1") + ": " + no + "."); continue; }
                if (HoistStart(p, body, at)) return true;
            }
            return false;
        }

        // why he cannot start on any body just now; null = he can
        private string HoistBusyReason(StartOfRound s)
        {
            if (PitHoist.On == null || !PitHoist.On.Value) return "the setting JumpingSpiderPitHoist is off";
            if (!SpiderPet.Is(this)) return "this is not the named spider";
            if (Recalled) return "he is running home";
            if (stowed) return "he is stowed";
            if (HornBound) return "the horn has called him";
            if (stunNormalizedTimer > 0f) return "he is stunned";
            if (mood != Mood.Calm && mood != Mood.Guard) return "he is busy (" + mood + ")";
            if (!s.shipHasLanded || s.shipIsLeaving) return "the ship is not down, or is going";
            if (transform.position.y >= InsideBelow) return "he is not in the facility (y " + transform.position.y.ToString("F1") + ")";
            if (followStep == FollowStep.ToDoor || followStep == FollowStep.ToExit) return "he is following through a door (" + followStep + ")";
            if (fetchStep != FetchStep.None) return "he is fetching (" + fetchStep + ")";
            if (PitHoist.SomeoneNeedsHim()) return "a living crewmate needs him";
            return null;
        }

        // why this body is left where it is, before looking at where it lies; null = nothing against it
        private string HoistBodyReason(PlayerControllerB p, DeadBodyInfo body)
        {
            if (guardFor != null && p != guardFor) return "he is guarding another body";
            if (body.deactivated) return "the body is switched off";
            if (body == hoisted) return "he already brought it up";
            float notTill;
            if (hoistNotTill.TryGetValue(body, out notTill) && Time.time < notTill) return "cooldown, asked again in " + (notTill - Time.time).ToString("0") + " s";
            if (body.isInShip) return "it is in the ship";
            if (Holder(body) != null) return "somebody is holding it";
            if (PitHoist.Beaming(body)) return "it is being teleported";
            if (body.attachedTo != null && body.attachedTo != grip) return "it is tied to " + body.attachedTo.name;
            return null;
        }

        private static bool DeadBodyAbout()
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerDead && p.deadBody != null) return true;
            return false;
        }

        // every game but the host's: only the host decides
        private void HoistNotHost() { if (SpiderPet.Is(this) && DeadBodyAbout()) HoistNote("host", "this game is not the host, which decides (see the host's log)."); }

        private void HoistNote(string key, string why) { PitHoist.Note(NetworkObjectId + key, why); }

        private bool HoistStart(PlayerControllerB p, DeadBodyInfo body, Vector3 at)
        {
            bool onMesh = agent.enabled && agent.isOnNavMesh;
            bool below = Vector3.Distance(transform.position, at) < 5f && transform.position.y < at.y + 2f;   // already down there with it
            bool kills, killsHim;
            PitHoist.Around(at, out kills, out killsHim);
            NavMeshHit n; NavMeshPath path = new NavMeshPath();
            bool walkable = !below && onMesh && NavMesh.SamplePosition(at, out n, 1.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(transform.position, n.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            Vector3 ledge = Vector3.zero, over = Vector3.zero;
            string why = null;
            if ((!kills && walkable) || !PitHoist.Ledge(at, transform.position, onMesh && !below, out ledge, out over, out why))   // no pit (the guard's own drag does a lower floor), or no edge above it
            {
                hoistNotTill[body] = Time.time + 15f;
                HoistNote("ledge" + p.playerClientId, p.playerUsername + "'s body at " + at.ToString("F1") + ", him at " + transform.position.ToString("F1") + " (on the nav mesh " + onMesh + ", down there " + below + ", kills players " + kills + "): "
                    + (!kills && walkable ? "no pit, he can walk to it." : "no ledge. " + why + "."));
                return false;
            }
            RaycastHit floor;
            bool stand = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out floor, 2f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            hoistThrow = killsHim || !stand;
            bool fromHere = !hoistThrow && below && transform.position.y < ledge.y - 1.5f;     // already at the bottom: ties on and climbs out
            if (!fromHere && !onMesh) { HoistNote("mesh", "he is off the nav mesh at " + transform.position.ToString("F1") + " (ledge " + ledge.ToString("F1") + ")."); return false; }
            hoistFor = p; hoistBody = body; hoistLedge = ledge; hoistOver = over; hoistHurry = false; hoistStunned = 0f;
            Vector3 beside = over - at; beside.y = 0f;
            hoistFoot = (stand ? floor.point : at) + Vector3.ClampMagnitude(beside, 0.5f);
            hoistBegan = hoistSince = Time.time; hoistEnd = hoistSeen = at; hoistWay.Clear();
            SetEnemyOutside(false);
            if (guardFor != null) { SetGuardFlags(0); hasGoal = false; }
            watching = null; ignored = null; hopping = false;
            Plugin.Dbg("Jumping Spider: [PITHOIST] " + p.playerUsername + "'s body at " + at.ToString("F1") + ", ledge " + ledge.ToString("F1") + ", "
                + (hoistThrow ? "throws from the ledge (kills him " + killsHim + ", floor " + stand + ")" : "goes down") + ", isOutside " + isOutside + ".");
            if (fromHere) { HoistOffMesh(); hoistWay.Enqueue(hoistFoot); SetHoist(Hoist.Down); }
            else SetHoist(Hoist.Walk);
            return true;
        }

        private void SetHoist(Hoist h) { hoist = h; hoistSince = Time.time; nextHoistTell = 0f; }

        private void HoistOffMesh()
        {
            if (!agent.enabled) return;
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
        }

        // host, every frame, before anything that takes the frame: killed or stowed, the line goes
        private void HoistWatch()
        {
            // HoistLook is far down AttackUpdate: say so if something above it keeps taking the frame
            if (hoist == Hoist.None && Time.time - hoistLooked > 3f && (guardFor == null || guardFor.deadBody != hoisted) && SpiderPet.Is(this) && DeadBodyAbout())
                HoistNote("unreached", "not even looking for 3 s: mood " + mood + ", guarding " + (guardFor != null) + ", recalled " + Recalled + ", stowed " + stowed + ", dead " + isEnemyDead
                    + ", jumps " + Jumping + ", hopping " + hopping + ", follow " + followStep + ", fetch " + fetchStep + ", nav mesh " + (agent.enabled && agent.isOnNavMesh) + ", at " + transform.position.ToString("F1") + ".");
            if (hoist == Hoist.None || !(isEnemyDead || stowed)) return;
            Plugin.Dbg("Jumping Spider: [PITHOIST] over: " + (isEnemyDead ? "he died" : "stowed away") + ".");
            hoist = Hoist.None;
            PitHoist.Tell(this, PitHoist.End, 0, transform.position, 0f, transform.position);
        }

        // host: back on the walkway at once, on his feet (the ship is going, or somebody calls him on to their head)
        private void HoistSnap(string why)
        {
            if (hoist == Hoist.None) return;
            Plugin.Dbg("Jumping Spider: [PITHOIST] over at once: " + why + ".");
            bool off = HoistOff || transform.position.y < hoistLedge.y - 1.5f;
            hoist = Hoist.None;
            if (off) { agent.enabled = false; transform.position = hoistLedge; serverPosition = hoistLedge; agent.enabled = true; agent.Warp(hoistLedge); }
            HoistDone(why);
        }

        private void HoistDone(string why)
        {
            hoist = Hoist.None;
            SetEnemyOutside(false);
            snaps.Clear(); nextMove = 0f; agent.speed = WalkSpeed;
            PitHoist.Tell(this, PitHoist.End, 0, transform.position, 0f, transform.position);
            SendMove();
            Plugin.Dbg("Jumping Spider: [PITHOIST] done (" + why + "), at " + transform.position.ToString("F1") + ", on the nav mesh " + (agent.enabled && agent.isOnNavMesh) + ", isOutside " + isOutside + ".");
        }

        // host: stop, and get out of the pit first if he is down there
        private void HoistCancel(string why, bool hurry, bool notAgain = false)
        {
            if (hoist == Hoist.None) return;
            hoistHurry |= hurry;
            if (notAgain && hoistBody != null) hoistNotTill[hoistBody] = Time.time + 120f;
            if (hoist == Hoist.Back) return;
            Plugin.Dbg("Jumping Spider: [PITHOIST] stops at " + hoist + ": " + why + ".");
            if (hoist == Hoist.Walk) { HoistEndBy(why); return; }
            bool down = hoist == Hoist.Down || (hoist == Hoist.Tie && !hoistThrow) || hoist == Hoist.Climb;
            hoistWay.Clear();
            if (down) HoistWayOut();
            SetHoist(Hoist.Back);
        }

        private void HoistEndBy(string why)
        {
            // a living crewmate needs him while he is guarding: the guard ends too, or it would keep every frame
            bool needed = guardFor != null && PitHoist.SomeoneNeedsHim();
            HoistDone(why);
            nextHoistLook = Time.time + 10f;
            if (needed) { EndGuard("a crewmate needs him", false); SetEnemyOutside(false); }
        }

        // up the open air past the edge and over on to the walkway
        private void HoistWayOut()
        {
            if (transform.position.y < hoistLedge.y)
            {
                hoistWay.Enqueue(new Vector3(hoistOver.x, transform.position.y + 0.3f, hoistOver.z));
                hoistWay.Enqueue(new Vector3(hoistOver.x, hoistLedge.y + PitHoist.OverLip, hoistOver.z));
            }
            hoistWay.Enqueue(hoistLedge);
        }

        private bool HoistStep(ref Vector3 at, float speed)
        {
            if (hoistWay.Count > 0)
            {
                at = Vector3.MoveTowards(at, hoistWay.Peek(), speed * Time.deltaTime);
                if (at == hoistWay.Peek()) hoistWay.Dequeue();
            }
            return hoistWay.Count == 0;
        }

        // host, every frame. True = the hoist has the frame.
        private bool HoistUpdate()
        {
            if (hoist == Hoist.None) return false;
            HornListen();                                        // (HornUpdate does not run while the hoist has the frame)
            StartOfRound s = StartOfRound.Instance;
            if (s.shipIsLeaving || !s.shipHasLanded) { HoistSnap("the ship is leaving"); return false; }
            if (stunNormalizedTimer > 0f) { HoistCancel("stunned", true); if (hoist == Hoist.None) return false; hoistStunned = Time.time; HoistTell(PitHoist.Moving); return true; }   // he hangs on where he is
            if (hoist != Hoist.Back)
            {
                if (hitAt > hoistBegan) HoistCancel("hurt", true);
                else if (Recalled || HornCalled) HoistCancel("called", true);
                else if (PitHoist.SomeoneNeedsHim()) HoistCancel("a crewmate needs him", true);
                else if (hoistFor == null || !hoistFor.isPlayerDead || hoistBody == null || hoistFor.deadBody != hoistBody || hoistBody.deactivated) HoistCancel("there is no body now", false);
                else if (Holder(hoistBody) != null) HoistCancel("somebody picked it up", false);
                else
                {
                    // the teleporter, or anything else that moves it at once
                    Vector3 limb = hoistBody.bodyParts[HoistLimb].position;
                    if (PitHoist.Beaming(hoistBody) || hoistBody.isInShip || Vector3.Distance(limb, hoist == Hoist.Haul ? hoistEnd : hoistSeen) > 4f) HoistCancel("the body was taken away", false);
                    hoistSeen = limb;
                }
                if (hoist == Hoist.None) return false;
            }
            Vector3 p = transform.position;
            switch (hoist)
            {
                case Hoist.Walk:
                    {
                        Vector3 flat = p - hoistLedge; flat.y = 0f;
                        if (flat.sqrMagnitude < 0.8f * 0.8f && Mathf.Abs(p.y - hoistLedge.y) < 1f)
                        {
                            HoistOffMesh();
                            if (hoistThrow) SetHoist(Hoist.Tie);
                            else
                            {
                                hoistWay.Clear();
                                hoistWay.Enqueue(new Vector3(hoistOver.x, hoistLedge.y + PitHoist.OverLip, hoistOver.z));
                                hoistWay.Enqueue(new Vector3(hoistOver.x, hoistFoot.y + 0.3f, hoistOver.z));
                                hoistWay.Enqueue(hoistFoot);
                                SetHoist(Hoist.Down);
                            }
                        }
                        else if (Time.time - hoistSince > 25f || !agent.enabled || !agent.isOnNavMesh) HoistCancel("cannot get to the edge", false, true);
                        return true;
                    }
                case Hoist.Down:
                    // a leap over the rail, then a quick drop on the thread
                    if (HoistStep(ref p, hoistWay.Count > 2 ? 4f : Mathf.Min(9f, 3f + (Time.time - hoistSince) * 12f))) SetHoist(Hoist.Tie);
                    HoistMove(p, hoistBody.bodyParts[HoistLimb].position, PitHoist.Moving);
                    break;
                case Hoist.Tie:
                    {
                        Vector3 body = hoistBody.bodyParts[HoistLimb].position;
                        float k = Mathf.Clamp01((Time.time - hoistSince) / 0.6f);
                        hoistEnd = hoistThrow ? Vector3.Lerp(MouthPoint(), body, k) : body;   // thrown: the end flies down to it
                        HoistMove(p, body, PitHoist.Line);
                        if (Time.time - hoistSince < 1.2f) break;
                        hoistWay.Clear();
                        if (hoistThrow) { HoistHaulWay(body); SetHoist(Hoist.Haul); }
                        else { HoistWayOut(); SetHoist(Hoist.Climb); }
                    }
                    break;
                case Hoist.Climb:
                    {
                        Vector3 body = hoistBody.bodyParts[HoistLimb].position;
                        hoistEnd = body;
                        bool up = HoistStep(ref p, PitHoist.ClimbSpeed);
                        HoistMove(p, body, PitHoist.Line);
                        if (up) { HoistHaulWay(body); SetHoist(Hoist.Haul); }
                    }
                    break;
                case Hoist.Haul:
                    {
                        bool there = HoistStep(ref hoistEnd, PitHoist.HaulSpeed);
                        HoistMove(p, hoistEnd, PitHoist.Haul);
                        if (there || Time.time - hoistSince > hoistHaulLimit) HoistUp();
                    }
                    break;
                case Hoist.Back:
                    {
                        if (hoistStunned > 0f && Time.time - hoistStunned < 0.3f) break;
                        bool there = HoistStep(ref p, hoistHurry ? PitHoist.HurrySpeed : PitHoist.ClimbSpeed);
                        HoistMove(p, p, PitHoist.Moving);
                        if (!there) break;
                        hoistWay.Clear();
                        HoistLand();
                        HoistEndBy("climbed out");
                    }
                    break;
            }
            return true;
        }

        // the body's way up: under the open air, straight up over the rail, then in over the walkway
        private void HoistHaulWay(Vector3 body)
        {
            hoistEnd = body; hoistWay.Clear();
            Vector3 inward = hoistLedge - hoistOver; inward.y = 0f;
            float top = hoistLedge.y + PitHoist.OverLip;
            hoistWay.Enqueue(new Vector3(hoistOver.x, Mathf.Min(body.y + 0.8f, top), hoistOver.z));
            hoistWay.Enqueue(new Vector3(hoistOver.x, top, hoistOver.z));
            Vector3 set = hoistOver + Vector3.ClampMagnitude(inward, 1.9f);
            hoistWay.Enqueue(new Vector3(set.x, top, set.z));
            hoistWay.Enqueue(new Vector3(set.x, hoistLedge.y + 0.3f, set.z));
            float len = 0f; Vector3 from = body;
            foreach (Vector3 point in hoistWay) { len += Vector3.Distance(from, point); from = point; }
            hoistHaulLimit = len / PitHoist.HaulSpeed + 8f;          // a deep pit takes longer
        }

        // back on his feet on the walkway
        private void HoistLand()
        {
            transform.position = hoistLedge; serverPosition = hoistLedge;
            agent.enabled = true; agent.Warp(hoistLedge);
        }

        private void HoistMove(Vector3 to, Vector3 face, byte stage)
        {
            Vector3 way = face - to; way.y = 0f;
            transform.position = to; serverPosition = to;
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), TurnRate * Time.deltaTime);
            HoistTell(stage);
        }

        private void HoistTell(byte stage)
        {
            if (Time.time < nextHoistTell) return;
            nextHoistTell = Time.time + 0.08f;
            PitHoist.Tell(this, stage, hoistFor != null ? (int)hoistFor.playerClientId : 0, transform.position, transform.eulerAngles.y, hoistEnd);
        }

        // the body is over the edge: let it down on to the walkway, and guard it there
        private void HoistUp()
        {
            PlayerControllerB p = hoistFor;
            hoisted = hoistBody; hoistedAt = hoistEnd;
            HoistLand();
            HoistDone("the body is up");
            hoistSince = Time.time;
            if (guardFor == null && p != null && p.isPlayerDead) StartGuardHere(p);
        }

        // host: the guard's own state, without the hop to where they died
        private void StartGuardHere(PlayerControllerB p)
        {
            guardFor = p; guardFlags = 0; guardBackAt = 0f; guardAt = companyAt = Time.time; gaveUp = triedHiding = hasGoal = false;
            nextGuardHiss = Time.time + UnityEngine.Random.Range(HissEveryMin, HissEveryMax);
            doorSpeedBefore = openDoorSpeedMultiplier; openDoorSpeedMultiplier = 0.6f;
            SetMood(Mood.Guard);
        }

        // host, from GuardUpdate: true = he stands by the body he brought up
        private bool HoistedStay(DeadBodyInfo body)
        {
            if (body != hoisted) return false;
            if (Time.time - hoistSince > 3f && Vector3.Distance(body.bodyParts[HoistLimb].position, hoistedAt) > 4f) { hoisted = null; return false; }   // moved since
            hasGoal = false; SetGuardFlags(0);
            return true;
        }

        // host, from AttackInterval
        private bool HoistInterval()
        {
            if (hoist == Hoist.None) return false;
            watching = null; movingTowardsTargetPlayer = false;
            if (hoist == Hoist.Walk && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = hoistHurry ? DragSpeed : CornerSpeed;
                SetDestinationToPosition(hoistLedge, false);
                base.DoAIInterval();
            }
            return true;
        }

        // every game, from LateUpdate (the host places him in HoistUpdate)
        private void HoistPlace()
        {
            if (IsOwner) return;
            PitHoistDraw d = PitHoist.Drawn(NetworkObjectId);
            if (d == null) return;
            float k = 1f - Mathf.Exp(-18f * Time.deltaTime);
            serverPosition = d.At; targetYRotation = d.Yaw;   // or the game's own update pulls him back to where he left the walkway
            transform.position = Vector3.Lerp(transform.position, d.At, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, d.Yaw, 0f), k);
            snaps.Clear();
        }
    }
}
