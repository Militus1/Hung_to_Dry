// CeilingLurkers (EverydayXP, plugin id EverydayXP.CeilingLurkers) compatibility: its monsters and wrapped players.
// A wrapped player is alive, hidden and unable to move, and their hidden body stays where they were caught. The mod picks its
// grabs from its own checks, not PlayerIsTargetable, so a lurker passing over that spot strangled them and the matriarch could
// hit them or drag them off (read from its 1.0.0 code). Spared here: a wrapped player, and one just freed (same immunity as
// against every other monster).
//   SombraAI.BuscarPresaDebajo       - the lurker's grab: each game looks for its own player below
//   MatriarcaAI.Viva                 - who she may hit or hunt for revenge
//   MatriarcaAI.ContarTiempoEnNave   - time camped in the ship, which picks who she kidnaps
//   MatriarcaAI.DoAIInterval         - a kidnap already on its way to them is called off
// Its types are looked up by name (no reference to its DLL); without the mod nothing here does anything.
using System;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;

namespace SpiderCocoon
{
    internal static class CeilingLurkersCompat
    {
        internal const string Guid = "EverydayXP.CeilingLurkers";
        private static bool tried;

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
                Type lurker = asm.GetType("EverydayXP.CeilingLurkers.SombraAI", false);
                Type mother = asm.GetType("EverydayXP.CeilingLurkers.MatriarcaAI", false);
                Harmony harmony = new Harmony("Militus.HungToDry.CeilingLurkers");

                int done = 0;
                done += Patch(harmony, lurker, "BuscarPresaDebajo", prefix: nameof(GrabPrefix));
                done += Patch(harmony, mother, "Viva", postfix: nameof(AlivePostfix));
                done += Patch(harmony, mother, "ContarTiempoEnNave", postfix: nameof(ShipTimePostfix));
                done += Patch(harmony, mother, "DoAIInterval", prefix: nameof(KidnapPrefix));
                if (done < 4)
                    Plugin.Log.LogWarning("CeilingLurkers found, but not all of it could be guarded (" + done + " of 4 checks): its monsters may hurt a wrapped player.");
                else
                    Plugin.Log.LogInfo("CeilingLurkers found: its monsters leave wrapped players alone.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("CeilingLurkers patch failed: " + e.Message); Problems.Report("CeilingLurkers support"); }
        }

        private static int Patch(Harmony harmony, Type type, string name, string prefix = null, string postfix = null)
        {
            try
            {
                MethodInfo target = type != null ? AccessTools.DeclaredMethod(type, name) : null;
                if (target == null) return 0;
                harmony.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(CeilingLurkersCompat), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(CeilingLurkersCompat), postfix) : null);
                return 1;
            }
            catch (Exception e) { Plugin.Log.LogWarning("CeilingLurkers: could not patch " + name + ": " + e.Message); Problems.Report("CeilingLurkers support"); return 0; }
        }

        private static bool Spared(PlayerControllerB p)
        {
            return p != null && (Cocoon.IsCocooned(p) || Cocoon.IsImmune(p));
        }

        private static bool GrabPrefix()
        {
            return !Spared(GameNetworkManager.Instance.localPlayerController);
        }

        private static void AlivePostfix(PlayerControllerB __0, ref bool __result)
        {
            if (__result && Spared(__0)) __result = false;
        }

        // enNave runs in player order; a slot at zero is never picked.
        private static void ShipTimePostfix(float[] ___enNave)
        {
            PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
            for (int i = 0; ___enNave != null && i < ___enNave.Length && i < players.Length; i++)
                if (Spared(players[i])) ___enNave[i] = 0f;
        }

        // With no prey, her own code gives up the kidnap and goes back.
        private static void KidnapPrefix(ref PlayerControllerB ___presa)
        {
            if (Spared(___presa)) ___presa = null;
        }
    }
}
