// Beanie's Enemy Variants (Beanie_Lib, BepInEx guid "LethalGravityControl") and wrapped players (18 Dec, found in game on the test course):
//   Lepocanth / vanilla Feiopar (PumaAI): the Feiopar overrides EnemyAI.PlayerIsTargetable without calling the base method, so our postfix on
//     the base method never ran for it: it chased a wrapped player's hidden body and scratched it (12 hits of 7). The same postfix is now
//     put on PumaAI's own override (this fixes the vanilla Feiopar too).
//   Oiler (ExplosiveButler): it has its own copy of the Butler's CheckLOS, which counts every alive, controlled player it can see. The
//     Butler fix (ButlerIgnoreWrappedPatch) only hooked ButlerEnemyAI, so the same transpiler is put on the Oiler's CheckLOS.
//   Oiler fire: its death pool is a JLL DamageTrigger (Burning, 5 damage every 0.3 s) that hurt the hidden body. Militus (18 Dec): the fire
//     may hurt a wrapped player, but only where the cocoon is, not where the ghosted body stands (same rule as the Old Bird stomp and
//     explosions). So the burn on the hidden body is refused, and while the cocoon (bodyParts[6]) is inside such a fire it burns the player.
// Nothing of Beanie's or JLL's is referenced by type: the fire is recognised by the name of its prefab root ("Boomler") and by carrying a
// component called DamageTrigger, and the Oiler's class is found through its plugin, so this costs nothing when those mods aren't installed.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BeanieCompat
    {
        internal const string Guid = "LethalGravityControl";

        internal static void Register(Harmony harmony)
        {
            try
            {
                MethodInfo puma = AccessTools.DeclaredMethod(typeof(PumaAI), nameof(EnemyAI.PlayerIsTargetable));
                if (puma != null)
                {
                    harmony.Patch(puma, postfix: new HarmonyMethod(typeof(SpiderTargetPatch), "Postfix"));
                    Plugin.Dbg("Patched PumaAI.PlayerIsTargetable so Feiopars skip wrapped players.");
                }
                else SafeStart.Warn("Feiopar skips wrapped players", "Could not find PumaAI.PlayerIsTargetable; Feiopars may still attack a wrapped player.");
            }
            catch (Exception e) { SafeStart.Warn("Feiopar skips wrapped players", "Could not patch PumaAI: " + e.Message); }
            try
            {
                PluginInfo pi;
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;   // Beanie_Lib not installed
                Type oiler = pi.Instance.GetType().Assembly.GetType("ExplosiveButler");
                MethodInfo los = oiler != null ? AccessTools.DeclaredMethod(oiler, "CheckLOS") : null;
                if (los == null) { SafeStart.Warn("Oiler ignores wrapped players", "Beanie_Lib is installed but the Oiler's CheckLOS was not found; the Oiler may still count wrapped players."); return; }
                harmony.Patch(los, transpiler: new HarmonyMethod(typeof(ButlerIgnoreWrappedPatch), "Transpiler"));
                Plugin.Dbg("Patched the Oiler's CheckLOS so it ignores wrapped players.");
            }
            catch (Exception e) { SafeStart.Warn("Oiler ignores wrapped players", "Could not patch the Oiler: " + e.Message); }
        }

        // true when an Oiler's live fire (a DamageTrigger whose prefab root is "Boomler") is within reach of a point
        private static readonly Collider[] Hits = new Collider[64];
        private static readonly List<MonoBehaviour> Scripts = new List<MonoBehaviour>();
        internal static bool OilerFireWithin(Vector3 at, float reach)
        {
            int n = Physics.OverlapSphereNonAlloc(at, reach, Hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (!c.transform.root.name.StartsWith("Boomler", StringComparison.Ordinal)) continue;
                c.GetComponents(Scripts);
                foreach (MonoBehaviour b in Scripts)
                    if (b != null && b.GetType().Name == "DamageTrigger") return true;
            }
            return false;
        }
    }

    // The fire's hit on the hidden body is refused (the cocoon is what burns, see OilerFireAtCocoon).
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.DamagePlayer))]
    internal static class OilerFireBodyPatch
    {
        internal static bool FromCocoon;   // true only while OilerFireAtCocoon itself is hurting the player

        private static bool Prefix(PlayerControllerB __instance, CauseOfDeath causeOfDeath, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            try
            {
                if (causeOfDeath != CauseOfDeath.Burning || FromCocoon || __instance == null || !Cocoon.IsCocooned(__instance)) return true;
                if (!BeanieCompat.OilerFireWithin(__instance.transform.position, 2f)) return true;
                Plugin.Verbose("[BEANIEFIX] An Oiler's fire burned a wrapped player's hidden body: ignored (only the cocoon burns).");
                return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }
    }

    // While this game's player is wrapped and their cocoon touches an Oiler's fire, they burn as the fire does (5 every 0.3 s, the values on
    // the Oiler's own fire area in its asset bundle).
    internal static class OilerFireAtCocoon
    {
        private const float Interval = 0.3f;
        private const int Damage = 5;
        private const float CocoonReach = 0.6f;   // the cocoon is about a metre across
        private static float next;

        internal static void Tick()
        {
            if (Time.time < next) return;
            next = Time.time + Interval;
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || me.isPlayerDead || !Cocoon.IsCocooned(me)) return;
                Transform part = me.deadBody != null && me.deadBody.bodyParts != null && me.deadBody.bodyParts.Length > 6 ? me.deadBody.bodyParts[6].transform : null;
                if (part == null || !BeanieCompat.OilerFireWithin(part.position, CocoonReach)) return;
                Plugin.Log.LogInfo("[BEANIEFIX] Oiler fire at player " + me.playerClientId + "'s cocoon: " + Damage + " damage.");
                OilerFireBodyPatch.FromCocoon = true;
                try { me.DamagePlayer(Damage, hasDamageSFX: true, callRPC: true, CauseOfDeath.Burning); }
                finally { OilerFireBodyPatch.FromCocoon = false; }
            }
            catch (Exception e) { CaughtLog.Once(e, "Oiler fire at the cocoon failed"); }
        }
    }
}
