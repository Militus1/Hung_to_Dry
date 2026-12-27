// The named spider (Bob) and Explosive Damselflies (AlterKI's mod; no hard link: they are found by the enemy type's name and driven
// only through the game's own EnemyAI calls, so nothing happens without that mod). Bob spots one, closes in, webs it (WebShot.cs:
// the fly is stunned, which stops its flight and its touch-blast), the web pulls it down to the ground, Bob leaps next to it,
// sets it off with a bite and leaps clear before it goes (the blast hurts enemies within 4.5 m, players out to 11 m).
// Also: the crew guard shot (WebUpdate): a hoarding bug or snare flea after someone next to Bob gets webbed.
// The host decides everything. Log tags: [HTD-DAMSEL], [HTD-WEB].
using System;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.DamselNotice 50'
        internal static float DamselNotice = 40f;       // m (flat): how far off it notices a damselfly
        internal static float DamselShotRange = 15f;    // m: it webs from this near (and in plain sight)
        internal static float DamselWebSeconds = 24f;   // s: how long the web holds (the whole job must fit in this)
        internal static float DamselPullSpeed = 5f;     // m/s: the web pulls it down
        internal static float DamselStrikeReach = 7f;   // m: it leaps at the fly from this near
        internal static float DamselCrewClear = 12f;    // m: no player this near the fly when it goes off (the blast hurts players out to 11 m)
        internal static float DamselFuse = 0.8f;        // s: from the leap clear to the blast (it is about 7 m off by then; enemies are hurt within 4.5 m)
        internal static float DamselMaxUp = 25f, DamselMaxDown = 8f;   // m: a fly higher or lower than this (a swarm over a cliff, or far down a pit) is out of reach
        internal static float DamselRunSpeed = 6f;      // m/s: closing in on a fly (it walks at 2.7; a roaming fly drifts at about that)
        internal static float DamselRest = 30f;         // s: before it goes after another
        internal static float[] DamselRings = { 11.5f, 13f, 15f, 9.5f };   // the leap clear: the first rings clear the whole blast

        private enum DPhase : byte { None, Close, Aim, Pull, Strike, Bite, Away }
        private EnemyAI fly; private DPhase dPhase; private float dPhaseAt, dSince, nextDamselLook, damselAt, fuseAt, webUntil;
        private Vector3 blastAt, clearTo;
        private float webReady, nextWebLook, damselReached, damselIntervalAt, nextDamselTrace;

        // closing in on a fly: the walking-pace code (JumpingSpiderEnemy.cs, 2.7 m/s) leaves its speed alone
        private bool OnDamselfly { get { return fly != null && (dPhase == DPhase.Close || dPhase == DPhase.Pull || dPhase == DPhase.Strike); } }
        private bool Bob { get { return SpiderPet.Is(this); } }
        internal string TestMoodName { get { return mood + "/" + dPhase; } }

        private static int GroundMask()
        {
            int terrain = LayerMask.NameToLayer("Terrain");
            return StartOfRound.Instance.collidersAndRoomMaskAndDefault | (terrain >= 0 ? 1 << terrain : 0);
        }

        // ground straight below p (cast from just above it), within 'depth'
        private static bool GroundBelow(Vector3 p, float depth, out RaycastHit h)
        {
            return Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out h, depth, GroundMask(), QueryTriggerInteraction.Ignore);
        }

        // where the silk leaves it
        internal Vector3 MouthPoint()
        {
            Transform b = Jaw();
            return b != null ? b.TransformPoint(new Vector3(0f, -GripDown, GripAhead)) : transform.position + Vector3.up * 0.5f;
        }

        private bool Sees(Vector3 to)
        {
            return !Physics.Linecast(MouthPoint(), to, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                && !BobNet.ShutDoorBetween(MouthPoint(), to, "Bob's web shot");
        }

        private readonly float[] phaseStamp = new float[8];
        private void SetPhase(DPhase p) { dPhase = p; dPhaseAt = phaseStamp[(int)p] = Time.time; }

        // 'Close 8.2 s, Aim 0.5 s, ...': how long each step of the hunt took (the end of the hunt is the end of its last step)
        private string Timeline()
        {
            string t = ""; float end = Time.time;
            for (int p = (int)DPhase.Close; p <= (int)DPhase.Away; p++)
            {
                if (phaseStamp[p] < dSince) continue;
                float next = end;
                for (int q = p + 1; q <= (int)DPhase.Away; q++) if (phaseStamp[q] >= dSince) { next = phaseStamp[q]; break; }
                t += (t.Length > 0 ? ", " : "") + (DPhase)p + " " + (next - phaseStamp[p]).ToString("0.0") + " s";
            }
            return t;
        }

        private void DamselEnd(string why, bool release)
        {
            Plugin.Dbg("[HTD-DAMSEL] timeline: " + Timeline() + ".");
            if (fly != null && release) WebShot.Release(fly);
            Plugin.Dbg("[HTD-DAMSEL] " + why + ".");
            fly = null; SetPhase(DPhase.None); damselAt = Time.time + DamselRest; nextMove = 0f;
        }

        private static bool PlayerNear(Vector3 at, float r)
        {
            foreach (GameNetcodeStuff.PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && Vector3.Distance(p.transform.position, at) < r) return true;
            return false;
        }

        // Host, every frame while calm (from the mood switch). True = it is on a damselfly (no ordinary hops meanwhile).
        private bool LookForDamselflies()
        {
            if (!Plugin.JumpingSpiderDamselflies.Value || !Bob) return false;
            damselReached = Time.time;
            if (fly == null) return SpotDamselfly();
            if (Recalled || stunNormalizedTimer > 0f) { DamselEnd("called off (" + (Recalled ? "the ship is leaving" : "stunned") + ")", true); return false; }
            if (fly.isEnemyDead) { DamselEnd("the fly is gone", false); return false; }
            if (Time.time - dSince > DamselWebSeconds + 25f) { DamselEnd("took too long", true); return false; }
            if (dPhase >= DPhase.Pull && dPhase < DPhase.Away && Time.time > webUntil) { DamselEnd("the web ran out", false); return false; }
            Vector3 at = fly.transform.position, mouth = MouthPoint();
            switch (dPhase)
            {
                case DPhase.Close:
                    { float dy = at.y - transform.position.y; if (dy > DamselMaxUp + 10f || dy < -DamselMaxDown - 6f) { DamselEnd("out of reach (" + dy.ToString("0") + " m up)", false); return false; } }
                    if (!OverStandableGround(at)) { DamselEnd("it drifted over a drop", false); return false; }
                    if (Time.time - dSince > 75f || Flat(at, transform.position) > DamselNotice + 40f) { DamselEnd("lost it", false); return false; }
                    if (Vector3.Distance(mouth, at) <= DamselShotRange && Sees(at))
                    {
                        if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.speed = 0f; agent.velocity = Vector3.zero; }
                        moveTowardsDestination = false;
                        SetPhase(DPhase.Aim);
                        Plugin.Dbg("[HTD-DAMSEL] in range (" + Vector3.Distance(mouth, at).ToString("0.0") + " m), takes aim.");
                    }
                    return true;
                case DPhase.Aim:
                {
                    Vector3 d = at - transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d, Vector3.up), 400f * Time.deltaTime);
                    if (Time.time - dPhaseAt < 0.45f) return true;
                    if (!Sees(at) || Vector3.Distance(mouth, at) > DamselShotRange + 3f) { SetPhase(DPhase.Close); return true; }   // it moved off: back to closing in
                    if (!WebShot.Fire(this, fly, DamselWebSeconds, "damselfly")) { DamselEnd("could not web it", false); return false; }
                    webUntil = Time.time + DamselWebSeconds;
                    SetPhase(DPhase.Pull);
                    return true;
                }
                case DPhase.Pull:
                    // (the fly itself is pulled down every frame, DamselAirTick) closing in meanwhile; down and near enough: the strike
                    if (Flat(at, transform.position) <= DamselStrikeReach - 1f && FlyDown()) SetPhase(DPhase.Strike);
                    return true;
                case DPhase.Strike:
                    return DamselStrike(at);
                case DPhase.Bite:
                    return DamselBite(at);
            }
            return false;
        }

        private bool SpotDamselfly()
        {
            if (Time.time < nextDamselLook || Time.time < damselAt || LightGameOn) return false;
            nextDamselLook = Time.time + 1f;
            if (!isOutside || Recalled || Time.time < fleeUntil || watching != null || looking != null || stunNormalizedTimer > 0f || StartOfRound.Instance.shipIsLeaving) return false;
            EnemyAI best = null; float bd = DamselNotice;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!WebShot.IsDamselfly(e) || e.isEnemyDead || !e.IsOwner || e.stunNormalizedTimer > 0f) continue;
                float d = Flat(e.transform.position, transform.position), dy = e.transform.position.y - transform.position.y;
                if (d < bd && dy < DamselMaxUp && dy > -DamselMaxDown && OverStandableGround(e.transform.position)) { bd = d; best = e; }
            }
            if (best == null) return false;
            dSince = Time.time; fly = best; SetPhase(DPhase.Close); hopping = false;
            Plugin.Dbg("[HTD-DAMSEL] spots a damselfly " + bd.ToString("0.0") + " m away (" + (best.currentBehaviourStateIndex == 1 ? "chasing" : "roaming") + ", " + (best.transform.position.y - transform.position.y).ToString("0.0") + " m up), goes after it.");
            return true;
        }

        // Is there walkable ground under this point? A fly drifting over a drop or off the nav mesh cannot be pulled down onto anything Bob can
        // reach (seen 19 Dec, trace: Bob 10.8 m away at speed 6 for 24 s, fly 8.6 m below him, never down).
        private static bool OverStandableGround(Vector3 p)
        {
            RaycastHit h; NavMeshHit n;
            return GroundBelow(p, 60f, out h)
                && NavMesh.SamplePosition(h.point, out n, 2.5f, NavMesh.AllAreas);
        }

        private bool FlyDown()
        {
            RaycastHit h;
            return GroundBelow(fly.transform.position, 1.2f, out h);
        }

        // the web pulls it down and holds it (every frame, host, any mood)
        private void PullFly()
        {
            if (Time.time >= webUntil) return;
            WebShot.Hold(fly, webUntil - Time.time);
            RaycastHit h;
            Vector3 p = fly.transform.position;
            if (GroundBelow(p, 80f, out h))
            {
                float floor = h.point.y + 0.5f;
                if (p.y > floor) fly.transform.position = new Vector3(p.x, Mathf.Max(floor, p.y - DamselPullSpeed * Time.deltaTime), p.z);
            }
        }

        // Host, every frame in any mood (from AttackUpdate): the web's pull, and the fuse
        private void DamselAirTick()
        {
            if (fly != null && Time.time >= nextDamselTrace)
            {   // once a second while on a fly: what it is doing and whether the hunt code is being reached (if not, something else has the turn)
                nextDamselTrace = Time.time + 1f;
                Plugin.Dbg("[HTD-DAMSEL] trace: phase " + dPhase + ", mood " + mood + ", fly " + Vector3.Distance(transform.position, fly.transform.position).ToString("0.0") + " m (state " + fly.currentBehaviourStateIndex + ", stun " + fly.stunNormalizedTimer.ToString("0.0")
                    + "), flat " + Flat(fly.transform.position, transform.position).ToString("0.0") + ", dy " + (fly.transform.position.y - transform.position.y).ToString("0.0") + ", down " + FlyDown() + ", hunt code last reached " + (Time.time - damselReached).ToString("0.0") + " s ago, interval " + (Time.time - damselIntervalAt).ToString("0.0") + " s ago, fleeing " + (Time.time < fleeUntil) + ", watching " + (watching != null) + ", agent " + (agent != null && agent.enabled && agent.isOnNavMesh) + ", speed " + (agent != null ? agent.speed.ToString("0.0") : "-") + ".");
            }
            if (fly == null || dPhase < DPhase.Pull) return;
            if (dPhase == DPhase.Away)
            {
                if (Time.time < fuseAt) { if (!fly.isEnemyDead) PullFly(); return; }
                float dist = Flat(blastAt, transform.position);
                if (fly.isEnemyDead) { DamselEnd("the fly went off by itself, Bob was " + dist.ToString("0.0") + " m from it", false); return; }
                if (PlayerNear(blastAt, 5f)) { DamselEnd("someone walked up to it: no blast, the web holds a while yet", false); return; }
                fly.HitEnemyOnLocalClient(99, Vector3.zero, null, false, -1);
                if (!fly.isEnemyDead) fly.KillEnemyOnOwnerClient(false);
                Plugin.Dbg("[HTD-DAMSEL] sets it off: Bob is " + dist.ToString("0.0") + " m from the blast (enemies are hurt within 4.5 m), hp " + enemyHP + ".");
                DamselEnd("done", false);
                return;
            }
            if (!fly.isEnemyDead && Bob && !Recalled) PullFly();
        }

        // it is down: a leap to the fly, if nobody is near it
        private bool DamselStrike(Vector3 at)
        {
            if (PlayerNear(at, DamselCrewClear))
            {
                if (Time.time - dPhaseAt > 10f) DamselEnd("the crew stayed near it: not setting it off", false);
                return true;
            }
            if (Flat(at, transform.position) > DamselStrikeReach) return true;        // (closing in, DamselInterval)
            Vector3 dir = transform.position - at; dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward;
            Vector3 to = Ground(at + dir * 1.6f, 3f);
            if (!ArcClear(transform.position, to, HopArc(transform.position, to))) { if (Time.time - dPhaseAt > 6f) DamselEnd("no way to leap at it", true); return true; }
            float len = DamselLeap(to, 0.4f, 0.8f, at);
            SetPhase(DPhase.Bite);
            Plugin.Dbg("[HTD-DAMSEL] leaps at the webbed fly (" + len.ToString("0.0") + " m).");
            return true;
        }

        // landed beside it: a bite, then the leap clear
        private bool DamselBite(Vector3 at)
        {
            if (Time.time - dPhaseAt < 0.6f) return true;        // (still in the air or landing)
            if (Flat(at, transform.position) > 4f) { DamselEnd("missed it", true); return true; }
            if (!ClearSpot(transform.position, at, out clearTo)) { DamselEnd("nowhere clear to leap to", true); return true; }
            float len = DamselLeap(clearTo, 0.45f, 1.3f, at);
            blastAt = at; fuseAt = Time.time + DamselFuse; SetPhase(DPhase.Away);
            Plugin.Dbg("[HTD-DAMSEL] bites it and leaps clear (" + len.ToString("0.0") + " m, " + Flat(clearTo, at).ToString("0.0") + " m from the fly); the blast in " + DamselFuse.ToString("0.0") + " s.");
            return true;
        }

        // a leap from here to 'to', facing 'face' meanwhile; returns its length
        private float DamselLeap(Vector3 to, float minDur, float maxDur, Vector3 face)
        {
            Vector3 from = transform.position;
            float len = Vector3.Distance(from, to);
            leapFrom = from; leapTo = to; leapDur = Mathf.Clamp(len / LeapSpeed, minDur, maxDur); leapArc = HopArc(from, to);
            hopping = true; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (agent != null) agent.enabled = false;
            FaceWhileLeaping(face);
            SetMood(Mood.Hop);
            return len;
        }

        // a spot on the nav mesh the blast does not reach, the nearest to leap to
        private bool ClearSpot(Vector3 from, Vector3 blast, out Vector3 best)
        {
            best = from; float bestLen = float.MaxValue;
            for (int r = 0; r < DamselRings.Length; r++)
                for (int a = 0; a < 16; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 22.5f * Mathf.Deg2Rad;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(blast + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * DamselRings[r], out h, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 d = h.position - from;
                    if (d.y > 4f || d.y < -6f || Flat(h.position, blast) < DamselRings[DamselRings.Length - 1] - 1f) continue;
                    float len = d.magnitude;
                    if (len >= bestLen || len > 14f || !ArcClear(from, h.position, HopArc(from, h.position))) continue;
                    best = h.position; bestLen = len;
                }
            return bestLen < float.MaxValue;
        }

        // from the AI interval, while closing in (calm)
        private bool DamselInterval()
        {
            if (fly != null) damselIntervalAt = Time.time;
            if (mood != Mood.Calm || fly == null || dPhase == DPhase.None || dPhase >= DPhase.Bite) return false;
            watching = null;
            if (dPhase == DPhase.Aim || Flat(fly.transform.position, transform.position) <= DamselStrikeReach - 1f && dPhase != DPhase.Close)
            {   // taking aim, or near enough: it stands
                moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath();
            }
            else { agent.speed = DamselRunSpeed; SetDestinationToPosition(Ground(fly.transform.position, 8f), false); }
            base.DoAIInterval();
            return true;
        }

        // ---- the crew guard shot ----

        // Host, every frame (from AttackUpdate): a hoarding bug or snare flea going for a player right by it gets webbed. True = it shot.
        private bool WebUpdate()
        {
            if (!Plugin.JumpingSpiderWebShot.Value || Time.time < webReady || Time.time < nextWebLook || !Bob) return false;
            if (mood != Mood.Calm || Jumping || fly != null || stunNormalizedTimer > 0f || Recalled) return false;
            nextWebLook = Time.time + 0.3f;
            Vector3 mouth = MouthPoint();
            EnemyAI best = null; float bd = WebShot.Range;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!WebShot.GuardTarget(e) || !e.IsOwner || e.isOutside != isOutside) continue;
                float d = Vector3.Distance(mouth, e.transform.position);
                if (d >= bd || !PlayerNear(e.transform.position, WebShot.Menace) || !Sees(e.transform.position + Vector3.up * 0.4f)) continue;
                bd = d; best = e;
            }
            if (best == null) return false;
            Vector3 face = best.transform.position - transform.position; face.y = 0f;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face, Vector3.up);
            if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.velocity = Vector3.zero; }
            nextMove = Time.time + 1f;
            if (!WebShot.Fire(this, best, WebShot.Seconds, "guarding the crew")) return false;
            webReady = Time.time + WebShot.Cooldown;
            return true;
        }
    }
}
