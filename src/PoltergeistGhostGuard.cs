// Poltergeist (coderCleric) turns its ghost mode on whenever the game switches to the spectate camera. The Poltergeist Possession add-on
// shows its "Possess ..." prompt from that mode without checking whether the player is dead. A living player wrapped in a cocoon uses the
// spectate camera too (Plugin.StartCamera), so without this they got the ghost prompt (24 Dec, confirmed in game: alive, hp 100, the prompt shown).
// Here we switch that ghost mode back off, but only for a living player and only when Poltergeist is installed. A dead player (a real death)
// keeps Poltergeist's ghost mode untouched.
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using GameNetcodeStuff;

namespace SpiderCocoon
{
    internal static class PoltergeistGhostGuard
    {
        internal const string PoltergeistGuid = "coderCleric.Poltergeist";   // also the soft dependency on Plugin, so Poltergeist loads first
        private static bool looked;
        private static FieldInfo instanceField;
        private static MethodInfo disableCam;

        // Called once from Plugin.Awake. Logs one warning if Poltergeist is installed but the members we use are missing (for example after a Poltergeist update).
        internal static void CheckAtStartup()
        {
            Lookup();
        }

        // Call right after StartOfRound.SwitchCamera(spectateCamera). Does nothing if the player is dead.
        internal static void AfterLivingCameraSwitch(PlayerControllerB p)
        {
            if (p == null || p.isPlayerDead) return;
            if (!Lookup()) return;
            try
            {
                object controller = instanceField.GetValue(null);
                if (controller == null) return;
                disableCam.Invoke(controller, null);
                Plugin.Log.LogInfo("[POLTGHOST] living player " + p.playerClientId + " is in a cocoon: Poltergeist ghost mode switched off for this camera.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[POLTGHOST] could not switch Poltergeist's ghost mode off (" + e.Message + ").");
            }
        }

        // Finds Poltergeist's members once. Returns true when both were found. Logs a warning once if Poltergeist is installed but they are missing.
        private static bool Lookup()
        {
            if (looked) return instanceField != null && disableCam != null;
            looked = true;
            if (!Chainloader.PluginInfos.ContainsKey(PoltergeistGuid)) return false;   // Poltergeist not installed: nothing to do, no warning
            try
            {
                Type t = Type.GetType("Poltergeist.SpectatorCamController, Poltergeist");
                if (t != null)
                {
                    instanceField = t.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    disableCam = t.GetMethod("DisableCam", BindingFlags.Public | BindingFlags.Instance);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[POLTGHOST] could not read Poltergeist's members (" + e.Message + ").");
            }
            if (instanceField == null || disableCam == null)
            {
                Plugin.Log.LogWarning("[POLTGHOST] Poltergeist is installed but SpectatorCamController.instance or DisableCam was not found (Poltergeist changed?). Its ghost mode will not be switched off for living players.");
                return false;
            }
            return true;
        }
    }
}
