// True Terror Inside (TempcyMods, plugin id TrueTerrorInside) compatibility: its monsters and wrapped players.
// Its Pianist picks players with PlayerIsTargetable, which SpiderTargetPatch already covers. The others pick them from their
// own lists, so a wrapped player (alive, hidden, unable to move) was eaten, hugged or killed (game test, 1.2.0). Spared here:
// a wrapped player, and one just freed (same immunity as against every other monster). Setting General/TrueTerrorInsideGuard
// turns all of it off.
//   TTIMonsterAI.InsidePlayers / Affects - not on its target lists, and dropped if already picked
//   WickAI.LitLights                     - their light does not count
//   GrinnerAI.DoHunt                     - a hunt already on them moves to someone else
//   every DamagePlayer / KillPlayer call in the mod - does nothing to them (the Grinner's slam and charge skip the lists)
// Its types are looked up by name (no reference to its DLL); without the mod nothing here does anything.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class TrueTerrorCompat
    {
        internal const string Guid = "TrueTerrorInside";
        private static bool tried;
        internal static BepInEx.Configuration.ConfigEntry<bool> Enabled; // bound in Plugin.Awake; read live, so it can be flipped mid-game

        private static readonly MethodInfo GameDamage = SymbolExtensions.GetMethodInfo(
            (PlayerControllerB p) => p.DamagePlayer(0, true, true, CauseOfDeath.Unknown, 0, false, default(Vector3)));
        private static readonly MethodInfo GameKill = SymbolExtensions.GetMethodInfo(
            (PlayerControllerB p) => p.KillPlayer(default(Vector3), true, CauseOfDeath.Unknown, 0, default(Vector3), false));

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || (object)pi.Instance == null) return;
                Assembly asm = pi.Instance.GetType().Assembly;
                Type monster = asm.GetType("TrueTerrorInside.TTIMonsterAI", false);
                Harmony harmony = new Harmony("Militus.HungToDry.TrueTerror");

                // damage first: it is the part that matters if the lists ever change their names
                int redirected = 0;
                HarmonyMethod redirect = new HarmonyMethod(typeof(TrueTerrorCompat), nameof(Redirect));
                foreach (Type type in AccessTools.GetTypesFromAssembly(asm))
                    foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                    {
                        try
                        {
                            if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                            if (!PatchProcessor.ReadMethodBody(method).Any(i => GameDamage.Equals(i.Value) || GameKill.Equals(i.Value))) continue;
                            harmony.Patch(method, transpiler: redirect);
                            redirected++;
                        }
                        catch (Exception e) { Plugin.Log.LogWarning("True Terror Inside: could not guard " + type.Name + "." + method.Name + ": " + e.Message); }
                    }

                int lists = 0;
                lists += Patch(harmony, monster, "InsidePlayers", postfix: nameof(ListPostfix));
                lists += Patch(harmony, monster, "Affects", postfix: nameof(AffectsPostfix));
                lists += Patch(harmony, asm.GetType("TrueTerrorInside.WickAI", false), "LitLights", postfix: nameof(LightsPostfix));
                lists += Patch(harmony, asm.GetType("TrueTerrorInside.GrinnerAI", false), "DoHunt", prefix: nameof(HuntPrefix));
                if (lists < 4 || redirected == 0)
                    Plugin.Log.LogWarning("True Terror Inside found, but not all of it could be guarded (" + lists + " of 4 target checks, " + redirected + " damage methods): its monsters may hurt a wrapped player.");
                else
                    Plugin.Log.LogInfo("True Terror Inside found: " + redirected + " damage methods guarded; setting TrueTerrorInsideGuard is " + (Enabled.Value ? "on" : "off") + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("True Terror Inside patch failed: " + e.Message); Problems.Report("True Terror Inside support"); }
        }

        private static int Patch(Harmony harmony, Type type, string name, string prefix = null, string postfix = null)
        {
            try
            {
                MethodInfo target = type != null ? AccessTools.Method(type, name) : null;
                if (target == null) return 0;
                harmony.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(TrueTerrorCompat), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(TrueTerrorCompat), postfix) : null);
                return 1;
            }
            catch (Exception e) { Plugin.Log.LogWarning("True Terror Inside: could not patch " + name + ": " + e.Message); Problems.Report("True Terror Inside support"); return 0; }
        }

        private static bool Spared(PlayerControllerB p)
        {
            return Enabled.Value && p != null && (Cocoon.IsCocooned(p) || Cocoon.IsImmune(p));
        }

        private static IEnumerable<PlayerControllerB> ListPostfix(IEnumerable<PlayerControllerB> players)
        {
            foreach (PlayerControllerB p in players)
                if (!Spared(p)) yield return p;
        }

        private static void AffectsPostfix(PlayerControllerB __0, ref bool __result)
        {
            if (__result && Spared(__0)) __result = false;
        }

        private static IEnumerable<(FlashlightItem, PlayerControllerB)> LightsPostfix(IEnumerable<(FlashlightItem, PlayerControllerB)> lights)
        {
            foreach ((FlashlightItem, PlayerControllerB) light in lights)
                if (!Spared(light.Item2)) yield return light;
        }

        // The Grinner only drops a target that died or left. With none, its own code picks another or goes back to wandering.
        private static void HuntPrefix(EnemyAI __instance)
        {
            if (Spared(__instance.targetPlayer)) __instance.targetPlayer = null;
        }

        private static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction i in instructions)
            {
                string wrapper = null;
                if (i.Calls(GameDamage)) wrapper = nameof(Damage);
                else if (i.Calls(GameKill)) wrapper = nameof(Kill);
                if (wrapper != null)
                {
                    i.opcode = OpCodes.Call;
                    i.operand = AccessTools.Method(typeof(TrueTerrorCompat), wrapper);
                }
                yield return i;
            }
        }

        private static void Damage(PlayerControllerB p, int damage, bool sfx, bool callRpc, CauseOfDeath cause, int animation, bool fall, Vector3 force)
        {
            if (Spared(p)) { Plugin.Log.LogInfo("True Terror Inside: " + damage + " " + cause + " damage to a wrapped or just-freed player ignored."); return; }
            p.DamagePlayer(damage, sfx, callRpc, cause, animation, fall, force);
        }

        private static void Kill(PlayerControllerB p, Vector3 velocity, bool body, CauseOfDeath cause, int animation, Vector3 offset, bool overrideDrop)
        {
            if (Spared(p)) { Plugin.Log.LogInfo("True Terror Inside: a " + cause + " kill of a wrapped or just-freed player ignored."); return; }
            p.KillPlayer(velocity, body, cause, animation, offset, overrideDrop);
        }
    }
}
