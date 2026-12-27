// Infected hatchlings: with Wesley's Enemy Variants installed, some abandoned cocoons that hold spiders hatch tiny infected spiders
// (his Infected Bunker Spider, shrunk like the normal hatchlings) instead. Militus, 5 Dec: the infection leaves them nothing but the
// urge to attack, so they rush the nearest crew member and never give up, bite harder (AbandonedCocoonInfectedBite), cannot wrap
// anyone (they are Spiderlings, like the normal hatchlings) and burn out after about a minute. Without his mod nothing changes.
// His spider is found through DawnLib (magicwesleysmod:infected_bunker_spider), else by its asset name; no hard dependency.
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class InfectedSpiderlings
    {
        private const string WesleyNamespace = "magicwesleysmod";
        private const string WesleyKey = "infected_bunker_spider";
        private const string WesleyAssetName = "InfectedSandSpider";
        internal const float BurnOutSeconds = 60f;   // each one dies this long after hatching (plus up to 8 s, so they do not all drop at once)

        private static EnemyType cached; private static float nextLook;

        // Wesley's Infected Bunker Spider type, or null when his mod is not installed.
        internal static EnemyType Type()
        {
            if (cached != null && cached.enemyPrefab != null) return cached;
            if (Time.unscaledTime < nextLook) return null;
            nextLook = Time.unscaledTime + 5f;
            EnemyType found = null;
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid))
            {
                try { found = FromDawn(); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            }
            if (found == null)
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                    if (BunkerSpiderType.HasSpiderAI(t) && t.name == WesleyAssetName) { found = t; break; }
            cached = found;
            return found;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static EnemyType FromDawn()
        {
            if (!Dawn.LethalContent.Enemies.IsFrozen) return null;
            Dawn.DawnEnemyInfo info;
            if (!Dawn.LethalContent.Enemies.TryGetValue(Dawn.NamespacedKey<Dawn.DawnEnemyInfo>.From(WesleyNamespace, WesleyKey), out info) || info == null) return null;
            return BunkerSpiderType.HasSpiderAI(info.EnemyType) ? info.EnemyType : null;
        }

        // Host, when a cocoon full of spiders is cut open: the type its swarm hatches as.
        internal static EnemyType PickSwarm(EnemyType normal, out bool infected)
        {
            infected = false;
            int chance = Mathf.Clamp(Plugin.AbandonedCocoonInfectedChance.Value, 0, 100);
            if (chance <= 0) return normal;
            EnemyType inf = Type();
            if (inf == null) return normal;
            if (UnityEngine.Random.Range(0, 100) >= chance) return normal;
            infected = true;
            return inf;
        }

        // On every game: an infected hatchling (a Spiderling of Wesley's type).
        internal static bool Is(SandSpiderAI s)
        {
            if (s == null || s.enemyType == null || !Spiderling.Is(s)) return false;
            EnemyType v = BunkerSpiderType.Get();
            return v != null && s.enemyType != v;
        }

        internal static int Bite(SandSpiderAI s)
        {
            return Is(s) ? Plugin.AbandonedCocoonInfectedBite.Value : Plugin.AbandonedCocoonSpiderBite.Value;
        }

        // On every game, for a hatchling: Wesley's infected spider carries mold spikes that hurt on touch (JLL DamageTriggers, 4 damage
        // many times a second). On a swarm of tiny ones that killed a player in half a second, so on the hatchlings they are blunted and
        // the bite (AbandonedCocoonInfectedBite) is all they do. Found by type name: no dependency on JLL. A normal spider has none.
        internal static void Blunt(GameObject spider)
        {
            try
            {
                int n = 0;
                foreach (MonoBehaviour m in spider.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (m == null || m.GetType().Name != "DamageTrigger") continue;
                    if (m.GetComponent<Renderer>() == null) m.gameObject.SetActive(false); // its own object (the spike itself stays visible)
                    else
                    {
                        m.enabled = false;
                        foreach (Collider c in m.GetComponents<Collider>()) if (c.isTrigger) c.enabled = false; // trigger events reach disabled scripts too
                    }
                    n++;
                }
                if (n > 0) Plugin.Dbg("Infected hatchling: " + n + " mold spike(s) blunted.");
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // Host: keeps an infected hatchling on the nearest living crew member until it burns out.
        internal static IEnumerator Rage(SandSpiderAI s)
        {
            float dieAt = Time.time + BurnOutSeconds + UnityEngine.Random.Range(0f, 8f);
            while (s != null && !s.isEnemyDead)
            {
                if (Time.time >= dieAt)
                {
                    try { s.KillEnemyOnOwnerClient(false); Plugin.Dbg("Infected hatchling: burnt out."); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                    yield break;
                }
                try
                {
                    PlayerControllerB best = null; float bd = 1e9f;
                    foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    {
                        if (p == null || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                        if (p.isInsideFactory == s.isOutside) continue; // on the other side of the doors: it cannot reach them
                        float d = Vector3.Distance(p.transform.position, s.transform.position);
                        if (d < bd) { bd = d; best = p; }
                    }
                    if (best != null)
                    {
                        s.watchFromDistance = false;
                        if (s.targetPlayer != best || !s.movingTowardsTargetPlayer) s.SetMovingTowardsTargetPlayer(best);
                        if (s.currentBehaviourStateIndex != 2) s.SwitchToBehaviourState(2);
                    }
                }
                catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                yield return new WaitForSeconds(0.5f);
            }
        }
    }
}
