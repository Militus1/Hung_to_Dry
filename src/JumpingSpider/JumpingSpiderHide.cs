// The jumping spider hides from the big dangerous creatures outside (forest keeper, puma, eyeless dog, giant sapsucker, Old Bird,
// kidnapper fox). From an earth leviathan it leaps clear instead (QuakeUpdate). When one comes near it runs to a spot the creature cannot see, cloaks there (the Barber's speckle
// dissolve, like the stowaway) and stays hidden until the creature has gone, then fades back in. The host decides and announces it as a
// mood (Hide = running, Hidden = cloaked, Unhide = fading back in); every game draws the fade from the mood's start time.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.ThreatRange 40'
        internal static float ThreatRange = 25f;     // how near one of them must come before it hides
        internal static float SafeAfter = 4f;        // seconds with none of them near (ThreatRange + 8 m) before it comes out
        internal static float HideSpeed = 6f;        // running for cover
        internal static float HideRunMost = 8f;      // seconds it looks for cover before it cloaks where it is
        // (the earth leviathan is not hidden from: hiding behind a rock is no use against it. It is felt coming instead, see QuakeUpdate.)
        // the game's class names: forest keeper, puma, eyeless dog, giant sapsucker, Old Bird, kidnapper fox
        internal static readonly string[] Threats = { "ForestGiantAI", "PumaAI", "MouthDogAI", "GiantKiwiAI", "RadMechAI", "BushWolfEnemy" };

        private Vector3 hideAt; private bool hideSpot; private float nextThreatLook, threatSeenAt;
        private SkinnedMeshRenderer hideSkin; private float hideShown = 1f;

        private bool Hiding { get { return mood == Mood.Hide || mood == Mood.Hidden || mood == Mood.Unhide; } }

        private static bool IsThreat(EnemyAI e)
        {
            if (e == null || e.isEnemyDead) return false;
            string n = e.GetType().Name;
            for (int i = 0; i < Threats.Length; i++) if (n == Threats[i]) return true;
            return false;
        }

        private EnemyAI NearestThreat(float range)
        {
            EnemyAI best = null; float bd = range;
            if (RoundManager.Instance == null) return null;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!IsThreat(e)) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        private static Vector3 EyeOf(EnemyAI e) { return e.eye != null ? e.eye.position : e.transform.position + Vector3.up * 1.5f; }

        // Host, every frame, from AttackUpdate. True = hiding has dealt with this frame.
        private bool HideUpdate()
        {
            if (mood == Mood.Hide)
            {
                if (Time.time >= nextThreatLook)
                {
                    nextThreatLook = Time.time + 0.5f;
                    EnemyAI t = NearestThreat(ThreatRange + 8f);
                    if (t != null) threatSeenAt = Time.time;
                    else if (Time.time - threatSeenAt >= SafeAfter) { EndHiding(false); return true; }   // gone before it got to cover
                }
                bool there = !hideSpot || Flat(transform.position, hideAt) < 1.2f;
                if (there || Time.time - moodAt >= HideRunMost || stunNormalizedTimer > 0f)
                {
                    if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); }
                    moveTowardsDestination = false;
                    SetMood(Mood.Hidden);
                    Plugin.Dbg("Jumping Spider: cloaks" + (there && hideSpot ? " in cover" : " where it is") + ".");
                }
                return true;
            }
            if (mood == Mood.Hidden)
            {
                if (Time.time >= nextThreatLook)
                {
                    nextThreatLook = Time.time + 0.5f;
                    EnemyAI t = NearestThreat(ThreatRange + 8f);
                    if (t != null) threatSeenAt = Time.time;
                    else if (Time.time - threatSeenAt >= SafeAfter) { SetMood(Mood.Unhide); Plugin.Dbg("Jumping Spider: nothing big about any more, it comes out."); }
                }
                return true;
            }
            if (mood == Mood.Unhide)
            {
                if (Time.time - moodAt >= Stowaway.CloakIn) EndHiding(true);
                return true;
            }
            // anything calm it is doing on the ground: look out for them now and then
            bool free = mood == Mood.Calm || mood == Mood.Greet || mood == Mood.Annoyed || mood == Mood.Help || mood == Mood.Stalk || InDance;
            if (!free || Time.time < nextThreatLook) return false;
            nextThreatLook = Time.time + 0.5f;
            EnemyAI th = NearestThreat(ThreatRange);
            if (th == null) return false;
            StartHiding(th);
            return true;
        }

        private void StartHiding(EnemyAI th)
        {
            threatSeenAt = Time.time;
            helping = false; hopping = false; pouncing = false; prey = null; dancer = null; jamBox = null; watching = null; looking = null;
            movingTowardsTargetPlayer = false;
            hideSpot = Cover(th, out hideAt);
            if (hideSpot && agent != null && agent.enabled && agent.isOnNavMesh) { agent.speed = HideSpeed; SetDestinationToPosition(hideAt, false); }
            SetMood(Mood.Hide);
            Plugin.Dbg("Jumping Spider: a " + th.GetType().Name + " is " + Vector3.Distance(th.transform.position, transform.position).ToString("0") + " m away, it "
                + (hideSpot ? "runs for cover " + Vector3.Distance(hideAt, transform.position).ToString("0.0") + " m away." : "finds no cover and cloaks where it is."));
        }

        private void EndHiding(bool faded)
        {
            nextMove = 0f; nextHop = Time.time + UnityEngine.Random.Range(HopEveryMin, HopEveryMax);
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.speed = WalkSpeed;
            SetMood(Mood.Calm);
            if (!faded) Plugin.Dbg("Jumping Spider: it has gone, no need to hide.");
        }

        // A spot to run to: walkable from here, no nearer the creature than it is now, and out of the creature's sight (something solid,
        // a rock, a tree or the ground itself, between the creature's eye and the spot). The nearest such spot wins.
        private bool Cover(EnemyAI th, out Vector3 spot)
        {
            spot = transform.position;
            Vector3 from = transform.position, eye = EyeOf(th);
            float mine = Flat(from, th.transform.position);
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;   // includes the tree layer: a trunk is cover too
            var found = new List<Vector3>();
            float[] rings = { 5f, 9f, 14f, 20f };   // 12 spots on each ring (every other ring turned half a step), checked nearest first
            for (int r = 0; r < rings.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 30f * Mathf.Deg2Rad;
                    Vector3 p = from + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rings[r];
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(p, out h, 2.5f, NavMesh.AllAreas)) continue;
                    if (Flat(h.position, th.transform.position) < mine) continue;
                    if (!Physics.Linecast(eye, h.position + Vector3.up * 0.5f, mask, QueryTriggerInteraction.Ignore)) continue;   // it would see it there
                    found.Add(h.position);
                }
            found.Sort((x, y) => (x - from).sqrMagnitude.CompareTo((y - from).sqrMagnitude));
            NavMeshPath path = new NavMeshPath();
            for (int i = 0; i < found.Count && i < 12; i++)
            {
                if (!NavMesh.CalculatePath(from, found[i], NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                spot = found[i]; return true;
            }
            return false;
        }

        // Host, from the AI interval: keep running for cover, or keep still.
        private bool HideInterval()
        {
            if (!Hiding) return false;
            watching = null;
            if (mood == Mood.Hide && hideSpot) { agent.speed = HideSpeed; SetDestinationToPosition(hideAt, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // ---- the earth leviathan: it feels the ground shake and leaps clear (host) ----
        internal static float FeelRange = 7f;        // an earth leviathan moving underground this near is felt coming
        internal static float DangerRadius = 9f;     // round where it comes up, and either side of the line it flies along
        internal static float SafeFrom = 13f;        // where it leaps to: at least this far from both
        private float nextQuakeLook, quakeRest;

        // How far a spot is from a leviathan's danger zone: where it is (it comes up right there) and, once it is coming up, the line it
        // flies along to where it dives back in.
        private static float FromWorm(SandWormAI w, Vector3 p)
        {
            Vector3 a = w.transform.position; a.y = 0f; p.y = 0f;
            float d = Vector3.Distance(a, p);
            if (w.inEmergingState || w.emerged)
            {
                Vector3 b = w.endOfFlightPathPosition; b.y = 0f;
                Vector3 ab = b - a; float len2 = ab.sqrMagnitude;
                if (len2 > 0.01f) { float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2); d = Mathf.Min(d, Vector3.Distance(a + ab * t, p)); }
            }
            return d;
        }

        // Host, every frame, from AttackUpdate. True = it has leapt.
        private bool QuakeUpdate()
        {
            if (Time.time < nextQuakeLook || Time.time < quakeRest) return false;
            nextQuakeLook = Time.time + 0.25f;
            if (InFlight || mood == Mood.Latch || mood == Mood.Perch || mood == Mood.Eat || stunNormalizedTimer > 0f || RoundManager.Instance == null) return false;
            SandWormAI worm = null;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                SandWormAI w = e as SandWormAI;
                if (w == null || w.isEnemyDead) continue;
                float d = FromWorm(w, transform.position);
                // coming up (the rumble before it bursts out, or already out): anywhere near its path; still underground: close by
                if ((w.inEmergingState || w.emerged) ? d < DangerRadius : d < FeelRange) { worm = w; break; }
            }
            if (worm == null) return false;
            Vector3 from = transform.position, best = from; float bestLen = float.MaxValue;
            float[] rings = { 8f, 11f, 14f, 17f };
            for (int r = 0; r < rings.Length; r++)
                for (int a = 0; a < 12; a++)
                {
                    float ang = (a + (r % 2) * 0.5f) * 30f * Mathf.Deg2Rad;
                    NavMeshHit h;
                    if (!NavMesh.SamplePosition(from + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rings[r], out h, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 d = h.position - from;
                    if (d.y > 4f || d.y < -6f || FromWorm(worm, h.position) < SafeFrom) continue;
                    float len = d.magnitude;
                    if (len >= bestLen || !ArcClear(from, h.position, HopArc(from, h.position))) continue;
                    best = h.position; bestLen = len;
                }
            if (bestLen == float.MaxValue) return false;          // nowhere safe in reach: look again in a moment
            helping = false; pouncing = false; prey = null; dancer = null; jamBox = null; watching = null; looking = null;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            leapFrom = from; leapTo = best;
            leapDur = Mathf.Clamp(bestLen / LeapSpeed, 0.45f, 1.5f); leapArc = HopArc(leapFrom, leapTo);
            hopping = true;
            if (agent != null) agent.enabled = false;
            SetMood(Mood.Hop);
            quakeRest = Time.time + 1.5f;
            Plugin.Dbg("Jumping Spider: feels an earth leviathan " + (worm.inEmergingState ? "coming up" : worm.emerged ? "out" : "under the ground") + " and leaps " + bestLen.ToString("0.0") + " m clear.");
            return true;
        }

        // Every game, from LateUpdate: the fade.
        private void HideDraw()
        {
            float shown = mood == Mood.Hidden ? 1f - Mathf.Clamp01((Time.time - moodAt) / Mathf.Max(0.05f, Stowaway.CloakOut))
                        : mood == Mood.Unhide ? Mathf.Clamp01((Time.time - moodAt) / Mathf.Max(0.05f, Stowaway.CloakIn)) : 1f;
            if (isEnemyDead) shown = 1f;
            if (life != null) life.Duck = !isEnemyDead && (mood == Mood.Hidden || mood == Mood.Unhide) ? 0.1f : 0f;   // keeps low while hidden
            if (shown >= 1f && hideShown >= 1f) return;
            if (hideSkin == null && model != null) hideSkin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (hideSkin == null) return;
            if (JumperModel.CanDissolve) JumperModel.SetDissolve(hideSkin, shown);
            else { JumperModel.SetDissolve(hideSkin, 1f); hideSkin.enabled = shown > 0.5f; }   // no Barber material: it just disappears
            hideShown = shown;
        }
    }
}
