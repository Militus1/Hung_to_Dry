// Bob riding a player's head wards off the web spiders: the orb weaver and the ogre-faced spider.
//  - The ogre-faced spider's net never lands on a player with Bob on their head (OgreSpiderAI.Eligible uses JumpingSpiderAI.PetOn).
//  - An orb weaver that would strike the rider (OrbWeaverAI.Look) does not; it tells Bob (WardAlarm), who leaps off towards where it
//    would have come down, rears up and hisses (Mood.Ward) while the weaver climbs back and keeps shy, then hops back on the head.
//  - A web spider simply near the rider gets stared down (the Bracken stare in JumpingSpiderRiding.cs) with a hiss.
// Host only (all of it runs in the game that owns the spider). Log tag [BOBWARD].
using UnityEngine;
using GameNetcodeStuff;

namespace SpiderCocoon
{
    internal static class Ward
    {
        internal static float OrbStare = 12f;      // m: an orb weaver this near (flat) is stared down
        internal static float OgreRange = 5f;      // m: an ogre-faced spider this near (flat) is stared down
        internal static float LeapOut = 1.8f;      // m: how far from the rider he lands, towards the weaver
        internal static float LevelTol = 2.5f;    // m: he only leaps to floor within this far of the rider's feet, up or down
        internal static float LeapMax = 6f;     // m: a leap longer than this is not a sensible ward (a normal one is 2.5-3.5 m; 14.9 m once with a joiner after a test teleport: the host's copy of their position lagged): he hisses from the head instead
        internal static float Stage1Max = 4f;    // s: the leap and landing must be done within this, or the ward is dropped
        internal static float HissSeconds = 2.5f;  // s: the display on the ground before he goes back up
        internal static float Rest = 15f;          // s: before he leaps off for the same kind of alarm again
        internal static float CrawlWait = 30f;     // s: riding a hurt rider who can only crawl and lies under a web spider, he waits this long before he gets off to drag them out
        private static float netLogAt = -99f;
        // every game that asks (the ogre spider's own checks): once in a while, say the net was refused for Bob's sake
        internal static void NoteNetRefused(PlayerControllerB p)
        {
            if (Time.time - netLogAt < 5f) return;
            netLogAt = Time.time;
            Plugin.Log.LogInfo("[OGRE] [BOBWARD] net refused: " + p.playerUsername + " has Bob on their head.");
        }
        // Would a web spider go for that player where they are now, if Bob were not on their head? The spiders' own tests.
        internal static bool Threatened(PlayerControllerB p)
        {
            foreach (OrbWeaverAI o in OrbWeaverAI.All.Values) if (o != null && o.Threatens(p)) return true;
            foreach (OgreSpiderAI g in OgreSpiderAI.All.Values) if (g != null && g.Threatens(p)) return true;
            return false;
        }
        internal static bool IsWardTarget(EnemyAI e) { return e is OrbWeaverAI || e is OgreSpiderAI; }
    }

    public partial class JumpingSpiderAI
    {
        private PlayerControllerB wardFor; private EnemyAI wardAt; private int wardStage; private float wardUntil, wardNextAt, wardRemountUntil, wardProtectUntil, wardStartedAt;
        private PlayerControllerB wardRider;                   // who he leapt off, kept after wardFor is cleared: protected until wardProtectUntil (PetOn)

        // owner game of the orb weaver, from its Look: it would have struck this rider. Tell the named Bob riding them.
        internal static void WardAlarm(PlayerControllerB p, OrbWeaverAI o)
        {
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && a.IsOwner && !a.isEnemyDead && a.mood == Mood.Latch && a.victim == p && SpiderPet.Is(a)) { a.WardLeap(p, o); return; }
        }

        private void WardLeap(PlayerControllerB p, OrbWeaverAI o)
        {
            if (wardStage != 0 || Time.time < wardNextAt || rescueState != 0) return;
            wardNextAt = Time.time + Ward.Rest;
            o.WardOff();   // once a ward, not at every look: its rest blinds it to everyone else too
            Vector3 from = transform.position, pp = p.transform.position;
            Vector3 toward = o.transform.position - pp; toward.y = 0f;
            if (toward.sqrMagnitude < 0.25f) toward = p.transform.forward;
            Vector3 to;
            if (!WardGround(pp + toward.normalized * Ward.LeapOut, out to) || Mathf.Abs(to.y - pp.y) > Ward.LevelTol || Vector3.Distance(from, to) > Ward.LeapMax)    // no floor at the rider's level there (a catwalk edge: BelowRider found the pit 21 m down, round 8): stay on the head and hiss from there
            {
                stareAt = o; stareUntil = Time.time + StareSeconds; SendMood();
                Plugin.Log.LogInfo("[BOBWARD] no floor at the rider's level (" + (pp.y - to.y).ToString("0.0") + " m down, or none, or too far to leap): hisses from their head instead.");
                return;
            }
            wardFor = p; wardRider = p; wardAt = o; wardStage = 1; wardStartedAt = Time.time; wardProtectUntil = Time.time + 30f;
            float len = Vector3.Distance(from, to);
            StartExit(from, to, Mathf.Clamp(len / LeapSpeed, 0.45f, 0.8f), 0.8f + 0.1f * len);
            Plugin.Log.LogInfo("[BOBWARD] leaps off " + p.playerUsername + " to face the orb weaver (" + len.ToString("0.0") + " m).");
        }

        // The floor straight under a spot by the rider: the first thing hit, then navigation mesh within 2.5 m of that only. (BelowRider ends in
        // Ground(at, 8f), which can snap 8 m up or down to other floor: on Rend it put a safe landing above the rider.)
        private static bool WardGround(Vector3 at, out Vector3 floor)
        {
            floor = at;
            RaycastHit h; UnityEngine.AI.NavMeshHit n;
            if (!Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out h, 400f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            if (!UnityEngine.AI.NavMesh.SamplePosition(h.point, out n, 2.5f, UnityEngine.AI.NavMesh.AllAreas)) return false;
            floor = n.position; return true;
        }

        // host, every frame: 1 = in the air or just landed, then 2 = the display on the ground, then back on the head. True while he stands there.
        private bool WardTick()
        {
            if (wardStage == 0) return false;
            if (isEnemyDead || wardFor == null || !wardFor.isPlayerControlled || wardFor.isPlayerDead) { WardEnd(false); return false; }
            if (wardStage == 1)
            {
                if (Time.time - wardStartedAt > Ward.Stage1Max) { Plugin.Log.LogInfo("[BOBWARD] gives up: not landed after " + Ward.Stage1Max.ToString("0") + " s (" + mood + ")."); WardEnd(false); return false; }   // something else took him (hide, rescue)
                if (mood != Mood.Calm) return false;                // still in the air
                wardStage = 2; wardUntil = Time.time + Ward.HissSeconds;
                moveTowardsDestination = false; movingTowardsTargetPlayer = false; watching = null;
                if (agent != null && agent.enabled) { agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath(); }
                SetMood(Mood.Ward);
                return true;
            }
            if (mood != Mood.Ward) { WardEnd(false); return false; }
            if (wardAt != null)
            {
                Vector3 d = wardAt.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.04f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 6f * Time.deltaTime);
            }
            if (Time.time >= wardUntil || stunNormalizedTimer > 0f) WardEnd(true);
            return mood == Mood.Ward;
        }

        private void WardEnd(bool remount)
        {
            PlayerControllerB p = wardFor;
            wardFor = null; wardAt = null; wardStage = 0;
            if (mood == Mood.Ward) SetMood(Mood.Calm);
            ignored = null;
            wardProtectUntil = remount ? Time.time + 4f : 0f;   // the hop back on takes a second or two: still protected until he is latched
            if (remount) wardRemountUntil = Time.time + 3f;   // ReadyUpdate lets a rider inside the facility count (JumpingSpiderLatch.cs)
            if (remount && p != null && BeginLatch(p)) Plugin.Log.LogInfo("[BOBWARD] back on " + p.playerUsername + "'s head.");
        }

        // host, riding (named only): a web spider close to the rider gets stared down for StareSeconds
        private bool WardLook(PlayerControllerB p)
        {
            EnemyAI hit = WebSpiderNear(p.transform.position);
            if (hit == null) return false;
            stareAt = hit; stareUntil = Time.time + StareSeconds; stareLookAt = stareUntil + StareRest;
            SendMood();
            Plugin.Log.LogInfo("[BOBWARD] stares down " + hit.GetType().Name + " over " + p.playerUsername + ".");
            return true;
        }

        // the orb weavers first, then the ogre-faced spiders
        private static EnemyAI WebSpiderNear(Vector3 at)
        {
            foreach (OrbWeaverAI o in OrbWeaverAI.All.Values)
            {
                if (o == null || o.isEnemyDead || o.Now == OrbWeaverAI.Phase.Hub) continue;   // only away from its hub: dropping, hoisting, hiding...
                if (OrbWeaverAI.HorizontalAway(o.transform.position, at) <= Ward.OrbStare) return o;
            }
            foreach (OgreSpiderAI g in OgreSpiderAI.All.Values)
            {
                if (g == null || g.isEnemyDead) continue;
                Vector3 pos = g.transform.position;
                if (OrbWeaverAI.HorizontalAway(pos, at) <= Ward.OgreRange && Mathf.Abs(pos.y - at.y) < 6f) return g;
            }
            return null;
        }
    }
}
