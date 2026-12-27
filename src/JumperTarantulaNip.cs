using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    // Bob goes for its legs (Militus, 25 Dec 2026: teach players through the spiders). In a fight he darts to the nearer front
    // foot and nips it, and that leg is yanked up: as he arrives to save someone (it drops them as he lands), and after each
    // of its lunges. Looks only: no damage, and the lunges, clips and timings are the fight's own. The host hops him; every
    // game sees him beside a foot and yanks that leg itself, so nothing new is sent. Log tag [TAINIP].
    internal static partial class SpiderFight
    {
        internal static float NipReach = 7f, NipShort = 0.3f;   // m: the furthest he darts from; how far short of the foot he lands

        // host: the drop waits for the nip's hop to land. Should the fight end first, or the landing never come (the jumper
        // killed or busy), the tarantula drops them all the same.
        private static void LetFall(Bout b)
        {
            if (!b.Nipped || b.Turned || b.T == null || b.T.isEnemyDead || !b.T.IsOwner || b.Saved == null || b.T.Mouthed != b.Saved) return;
            b.Turned = true; b.T.FightTurnOnPet();
        }

        internal static float NipWait = 1f;     // s: longer than the hop
        internal static void NipOverdue(TarantulaAI t)
        {
            Bout b = Of(t);
            if (b != null && Time.time - b.NippedAt > NipWait) LetFall(b);
        }

        // every game: the named spider, if it is the one fighting this tarantula at a moment it could nip
        internal static JumpingSpiderAI Nipper(TarantulaAI t)
        {
            View v = ViewOf(t);
            if (v == null || (v.P != Phase.Run && v.P != Phase.Square && v.P != Phase.Recover)) return null;
            NetworkObject no; NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(v.J, out no) || no == null) return null;
            JumpingSpiderAI j = no.GetComponentInChildren<JumpingSpiderAI>();
            return j != null && SpiderPet.Is(j) ? j : null;
        }
    }

    public partial class JumpingSpiderAI
    {
        // Host: from beside it, back out to about where the fight's own hop back would leave him.
        private bool NipHopBack(Vector3 from)
        {
            Vector3 away = transform.position - from, spot; away.y = 0f;
            if (away.sqrMagnitude < 0.01f || !HopSpot(away.normalized, SpiderFight.BackMin + 2f, SpiderFight.BackFar + 2f, out spot)) return false;
            HopTo(spot, from, 0f, 0f);
            return true;
        }

        // Host: a hop to the tarantula's nearer front foot. False when it is too far or there is no level ground to it.
        private bool NipLeg(SpiderFight.Bout b)
        {
            Vector3 foot; bool left;
            if (!b.T.NearFoot(transform.position, out foot, out left)) return false;
            Vector3 off = transform.position - foot; off.y = 0f;
            if (off.magnitude > SpiderFight.NipReach) return false;
            NavMeshHit me, there, cut;
            if (!NavMesh.SamplePosition(transform.position, out me, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(foot + off.normalized * SpiderFight.NipShort, out there, 1f, NavMesh.AllAreas)) return false;
            if (Mathf.Abs(there.position.y - me.position.y) > 1.5f || NavMesh.Raycast(me.position, there.position, out cut, NavMesh.AllAreas)) return false;
            HopTo(there.position, SpiderFight.At(b.T), 0f, 0f);
            Plugin.Log.LogInfo("[TAINIP] " + SpiderPet.Name + " goes for its " + (left ? "left" : "right") + " front leg (" + off.magnitude.ToString("0.0") + " m).");
            return true;
        }
    }

    public partial class TarantulaAI
    {
        internal static float NipNear = 1.5f, NipHold = 0.5f, NipAgain = 1.5f;   // m from a front foot; s the leg stays up; s between yanks
        private float nipAt = -9f, nipW;
        private bool nipLeft;

        internal bool NearFoot(Vector3 to, out Vector3 foot, out bool left)
        {
            foot = Vector3.zero; left = false;
            Vector3 l, r;
            if (legs == null || !legs.FrontFeet(out l, out r)) return false;
            left = (l - to).sqrMagnitude < (r - to).sqrMagnitude;
            foot = left ? l : r;
            return true;
        }

        // Every game, every frame.
        private void NipFrame(float dt)
        {
            if (legs == null) return;
            if (!isEnemyDead && Time.time - nipAt > NipAgain)
            {
                JumpingSpiderAI j = SpiderFight.Nipper(this);
                Vector3 foot; bool left;
                if (j != null && NearFoot(j.transform.position, out foot, out left))
                {
                    Vector3 gap = j.transform.position - foot; float up = Mathf.Abs(gap.y); gap.y = 0f;
                    if (gap.magnitude <= NipNear && up <= 1.5f)
                    {
                        nipAt = Time.time; nipLeft = left; hurtAt = Time.time;
                        Plugin.Log.LogInfo("[TAINIP] its " + (left ? "left" : "right") + " front leg is yanked up.");
                    }
                }
            }
            nipW = Mathf.MoveTowards(nipW, !isEnemyDead && Time.time - nipAt < NipHold ? 1f : 0f, 8f * dt);
            legs.NipLeft = nipLeft; legs.NipW = Mathf.SmoothStep(0f, 1f, nipW);
        }
    }
}
