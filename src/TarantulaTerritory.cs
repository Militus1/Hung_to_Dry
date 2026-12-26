// Tarantula territory (Militus, 14 Dec 2026: "make the bigger predators respect the tarantulas territory? Unless a player is running
// right through with them in tow"). Eyeless Dogs, Forest Keepers, Baboon Hawks and Feiopars (puma) that are not chasing keep out of a circle round
// each live tarantula's burrow and walk round it. A chase goes straight through; a few seconds after it ends they leave again.
// Every monster's wish to move goes through EnemyAI.DoAIInterval (agent.SetDestination(destination)), so one prefix there swaps the
// destination for a point round the edge. It runs on whoever owns the monster (not only the host: a dog changes owner when it hears
// somebody), and every game already knows where the burrows are, so nothing is sent over the network.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class TarantulaTerritory
    {
        private const float Grace = 3f;          // s after a chase ends before the territory counts again
        private const float Berth = 3f;          // m outside the edge it walks round at
        private const float Band = 12f;          // m above or below the burrow that the territory reaches

        private enum Doing { Free, Chasing, Leaving, Edge, Round, Through }

        private sealed class S
        {
            public Vector3 Wanted, Given;        // what its own AI asked for, and what we gave it instead
            public bool Has;
            public float ChaseAt = -100f, LogAt;
            public int Side;                     // which way round it is going (kept, so it does not change its mind halfway)
            public Doing Now = Doing.Free;
        }

        private static readonly ConditionalWeakTable<EnemyAI, S> states = new ConditionalWeakTable<EnemyAI, S>();
        private static readonly List<Vector3> burrows = new List<Vector3>();
        private static NavMeshPath path;

        private static float Radius { get { return Mathf.Clamp(Plugin.TarantulaTerritoryRadius.Value, 5f, 40f); } }

        private static bool Respects(EnemyAI e) { return e is MouthDogAI || e is ForestGiantAI || e is BaboonBirdAI || e is PumaAI; }

        private static bool Chasing(EnemyAI e)
        {
            if (e is MouthDogAI) return e.currentBehaviourStateIndex >= 2;       // enraged or lunging
            if (e is ForestGiantAI) return e.currentBehaviourStateIndex == 1;
            if (e is PumaAI) return e.currentBehaviourStateIndex != 0;         // anything but moving between its trees
            BaboonBirdAI b = e as BaboonBirdAI;
            return b != null && b.currentBehaviourStateIndex == 2 && b.aggressiveMode == 2;
        }

        // is a big predator after this player, close enough to be seen with them? (the tarantula's standoff)
        internal static bool Chased(GameNetcodeStuff.PlayerControllerB p)
        {
            if (RoundManager.Instance == null) return false;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (e != null && !e.isEnemyDead && Respects(e) && Chasing(e) && Vector3.Distance(e.transform.position, p.transform.position) < 20f) return true;
            return false;
        }

        private static bool Gather()
        {
            burrows.Clear();
            if (Plugin.TarantulaTerritory == null || !Plugin.TarantulaTerritory.Value) return false;
            foreach (TarantulaAI t in TarantulaAI.All.Values)
                if (t != null && !t.isEnemyDead) burrows.Add(t.Home);
            return burrows.Count > 0;
        }

        private static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        // for the public API: the radius as this game has it (0: territories off), and whether a spot is inside one
        internal static float ApiRadius { get { return Plugin.TarantulaTerritory != null && Plugin.TarantulaTerritory.Value ? Radius : 0f; } }
        internal static bool Inside(Vector3 p) { return Gather() && Holding(p, Radius) >= 0; }

        // the burrow whose circle holds 'p', or -1
        private static int Holding(Vector3 p, float r)
        {
            int best = -1; float bd = r;
            for (int i = 0; i < burrows.Count; i++)
            {
                float d = Flat(p, burrows[i]);
                if (d < bd && Mathf.Abs(p.y - burrows[i].y) < Band) { bd = d; best = i; }
            }
            return best;
        }

        // the first burrow whose circle the straight line a -> b passes through, or -1
        private static int Crossed(Vector3 a, Vector3 b, float r)
        {
            int best = -1; float bt = float.MaxValue;
            Vector2 p = new Vector2(a.x, a.z), q = new Vector2(b.x, b.z), line = q - p;
            for (int i = 0; i < burrows.Count; i++)
            {
                if (Mathf.Abs(a.y - burrows[i].y) >= Band && Mathf.Abs(b.y - burrows[i].y) >= Band) continue;
                Vector2 c = new Vector2(burrows[i].x, burrows[i].z);
                float t = line.sqrMagnitude < 0.01f ? 0f : Mathf.Clamp01(Vector2.Dot(c - p, line) / line.sqrMagnitude);
                if (t < bt && (p + line * t - c).magnitude < r - 0.5f) { bt = t; best = i; }
            }
            return best;
        }

        private static Vector3 Outward(Vector3 centre, Vector3 towards, float far)
        {
            Vector3 dir = towards - centre; dir.y = 0f;
            if (dir.sqrMagnitude < 0.25f) dir = Vector3.forward;
            return centre + dir.normalized * far;
        }

        // a spot on the monster's own navmesh near 'p', outside every circle, that it can walk to
        private static bool Walkable(EnemyAI e, Vector3 p, float r, out Vector3 spot)
        {
            spot = p;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(p, out hit, 8f, e.agent.areaMask) || Holding(hit.position, r - 0.5f) >= 0) return false;
            if (path == null) path = new NavMeshPath();
            if (!e.agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            spot = hit.position;
            return true;
        }

        // Where it should head instead of 'want'.
        private static Vector3 Steer(EnemyAI e, S s, Vector3 want, out Doing doing)
        {
            float r = Radius;
            Vector3 at = e.transform.position, spot;
            doing = Doing.Free;

            int inside = Holding(at, r);
            if (inside >= 0)
            {
                doing = Doing.Leaving;
                if (Walkable(e, Outward(burrows[inside], at, r + Berth + 1f), r, out spot)) return spot;
                if (Walkable(e, Outward(burrows[inside], want, r + Berth + 1f), r, out spot)) return spot;
                doing = Doing.Through;
                return want;
            }

            Vector3 goal = want;
            int held = Holding(want, r);
            if (held >= 0 && Walkable(e, Outward(burrows[held], want, r + 2f), r, out spot)) { goal = spot; doing = Doing.Edge; }
            else if (held >= 0 && Walkable(e, Outward(burrows[held], at, r + 2f), r, out spot)) { goal = spot; doing = Doing.Edge; }

            int crossed = Crossed(at, goal, r);
            if (crossed < 0) { s.Side = 0; return goal; }

            // round the edge: step along the circle from where it is towards where it wants to be
            Vector3 c = burrows[crossed], from = at - c, to = goal - c;
            float a = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg, b = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(a, b), rr = r + Berth, d = Flat(at, c);
            int side = s.Side != 0 ? s.Side : (delta < 0f ? -1 : 1);
            float step = (d > rr ? Mathf.Acos(rr / d) * Mathf.Rad2Deg : 0f) + 25f;
            for (int k = 0; k < 2; k++, side = -side)
            {
                float turn = side * delta > 0f ? Mathf.Min(step, Mathf.Abs(delta)) : step;
                Vector3 wp = c + Quaternion.Euler(0f, a + side * turn, 0f) * Vector3.forward * rr;
                if (!Walkable(e, wp, r, out spot)) continue;
                s.Side = side; doing = Doing.Round;
                return spot;
            }
            doing = Doing.Through;   // no way round on this ground: better through than stuck
            return want;
        }

        // Owner, just before the game hands the monster its destination.
        internal static void Before(EnemyAI e)
        {
            if (!Respects(e) || !e.IsOwner || !e.isOutside || e.isEnemyDead || e.inSpecialAnimation || HungToDry.HungToDryAPI.Tarantula.IgnoresTerritory(e)) return;
            if (e.agent == null || !e.agent.enabled || !e.agent.isOnNavMesh || !e.moveTowardsDestination) return;
            S s = states.GetOrCreateValue(e);
            if (!s.Has || e.destination != s.Given) s.Wanted = e.destination;   // its own AI has asked for somewhere new
            s.Has = true;

            bool on = Gather();
            if (on && e is BaboonBirdAI) MoveCamp(e);
            if (Chasing(e)) s.ChaseAt = Time.time;

            Doing doing = Doing.Free;
            Vector3 go = s.Wanted;
            if (on && Time.time - s.ChaseAt < Grace) doing = Doing.Chasing;
            else if (on) go = Steer(e, s, s.Wanted, out doing);

            e.destination = s.Given = go;
            Note(e, s, doing, on);
        }

        // A baboon pack whose camp is inside a territory camps outside it instead (every hawk works out the same spot).
        private static void MoveCamp(EnemyAI e)
        {
            float r = Radius;
            int i = Holding(BaboonBirdAI.baboonCampPosition, r);
            Vector3 spot;
            if (i < 0 || !Walkable(e, Outward(burrows[i], BaboonBirdAI.baboonCampPosition, r + 8f), r, out spot)) return;
            Plugin.Log.LogInfo("[TERRITORY] the baboon hawks' camp " + BaboonBirdAI.baboonCampPosition.ToString("F1") + " is in a tarantula's territory; it moves to " + spot.ToString("F1") + ".");
            BaboonBirdAI.baboonCampPosition = spot;
        }

        // Its patrol does not pick places inside a territory (called while the search is between two choices).
        internal static void Trim(EnemyAI e)
        {
            if (!Respects(e) || !e.IsOwner || !e.isOutside || Chasing(e) || !Gather() || HungToDry.HungToDryAPI.Tarantula.IgnoresTerritory(e)) return;
            AISearchRoutine search = e.currentSearch;
            if (search == null || search.calculatingNodeInSearch || search.unsearchedNodes == null) return;
            float r = Radius;
            int inside = 0;
            foreach (GameObject n in search.unsearchedNodes)
                if (n != null && Holding(n.transform.position, r) >= 0) inside++;
            if (inside == 0 || inside >= search.unsearchedNodes.Count) return;   // never leave it with nowhere to go
            search.unsearchedNodes.RemoveAll(n => n != null && Holding(n.transform.position, r) >= 0);
        }

        // The puma (Feiopar) travels from tree to tree, so while it is calm the trees inside a territory are not offered to it: they join
        // the game's own excluded trees for the length of one choice. 'added' is what to take out again.
        internal static void HideTrees(PumaAI puma, List<GameObject> added)
        {
            if (!puma.IsOwner || Chasing(puma) || !Gather() || HungToDry.HungToDryAPI.Tarantula.IgnoresTerritory(puma) || PumaAI.AllTreeNodes == null || PumaAI.excludeTrees == null) return;
            float r = Radius;
            int left = 0;
            Vector3 at = puma.transform.position;
            foreach (GameObject tree in PumaAI.AllTreeNodes)
            {
                if (tree == null || PumaAI.excludeTrees.Contains(tree)) continue;
                int i = Holding(tree.transform.position, r);
                // one already inside keeps the trees further out than itself, so it can leap its way out
                if (i >= 0 && !(Flat(at, burrows[i]) < r && Flat(tree.transform.position, burrows[i]) > Flat(at, burrows[i]) + 3f)) added.Add(tree); else left++;
            }
            if (left < 4) added.Clear();   // hardly a tree outside: the game's own code breaks with none to choose from
            PumaAI.excludeTrees.AddRange(added);
        }

        internal static void ShowTrees(List<GameObject> added)
        {
            if (added != null && PumaAI.excludeTrees != null)
                foreach (GameObject tree in added) PumaAI.excludeTrees.Remove(tree);
        }

        private static void Note(EnemyAI e, S s, Doing doing, bool on)
        {
            bool changed = doing != s.Now;
            s.Now = doing;
            if (!Plugin.DebugLogging.Value || !on || (!changed && Time.time < s.LogAt)) return;
            s.LogAt = Time.time + 2f;
            float nearest = 999f;
            foreach (Vector3 c in burrows) nearest = Mathf.Min(nearest, Flat(e.transform.position, c));
            Plugin.Log.LogInfo("[TERRITORY] " + e.enemyType.enemyName + " #" + e.thisEnemyIndex + " " + doing + ", " + nearest.ToString("0.0") + " m from the nearest burrow (state " + e.currentBehaviourStateIndex + ").");
        }
    }

    [HarmonyPatch(typeof(EnemyAI), "DoAIInterval")]
    internal static class TarantulaTerritoryPatch
    {
        private static bool warned;
        private static void Prefix(EnemyAI __instance)
        {
            try { TarantulaTerritory.Before(__instance); }
            catch (Exception e) { if (!warned) { warned = true; Plugin.Log.LogWarning("[TERRITORY] " + e); } }
        }
    }

    [HarmonyPatch]
    internal static class TarantulaTerritoryTreePatch
    {
        private static bool warned;
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "GetTargetTree", "GetEndTargetTree", "GetEndTargetTreeHiding", "StartLeapToTree", "StartTreeDropOnLocalClient" })
            {
                System.Reflection.MethodInfo m = AccessTools.Method(typeof(PumaAI), name);
                if (m != null) yield return m;
                else Plugin.Log.LogWarning("[TERRITORY] PumaAI." + name + " not found: the puma may still use trees in a tarantula's territory.");
            }
        }
        private static void Prefix(PumaAI __instance, out List<GameObject> __state)
        {
            __state = new List<GameObject>();
            try { TarantulaTerritory.HideTrees(__instance, __state); }
            catch (Exception e) { if (!warned) { warned = true; Plugin.Log.LogWarning("[TERRITORY] " + e); } }
        }
        private static void Finalizer(List<GameObject> __state) { TarantulaTerritory.ShowTrees(__state); }
    }

    [HarmonyPatch(typeof(EnemyAI), "StartCalculatingNextTargetNode")]
    internal static class TarantulaTerritorySearchPatch
    {
        private static bool warned;
        private static void Prefix(EnemyAI __instance)
        {
            try { TarantulaTerritory.Trim(__instance); }
            catch (Exception e) { if (!warned) { warned = true; Plugin.Log.LogWarning("[TERRITORY] " + e); } }
        }
    }
}
