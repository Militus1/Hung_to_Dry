// Other mods' spider webs and wrapped players.
// Boom's Velvet-family spiders (SpectreLib, Spectre.Enemy.VelvetAI) lay webs of their own: VelvetWebScript, a near copy of the game's
// SandSpiderWebTrap. WebIgnorePatch only covers SandSpiderWebTrap, so a Velvet web slowed a wrapped player's hidden body (x2.5) and
// told the Velvet to chase them; after a cut-down the player stayed slowed until the hinder watchdog put it right (seen in game, 6 Dec).
// The same three rules as for the game's webs: the web's trigger ignores a wrapped player, a player being wrapped is let go of
// by every web, and the watchdog's clean-up also lets go of a web that still thinks it holds them.
// The types are looked up by name (no reference to SpectreLib); without it nothing here does anything.
using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OtherModWebs
    {
        // Web scripts built like SandSpiderWebTrap: OnTriggerStay(Collider), bool hinderingLocalPlayer,
        // PlayerControllerB currentTrappedPlayer, PlayerLeaveWeb(PlayerControllerB).
        private static readonly string[] Names = { "Spectre.Enemy.VelvetWebScript" };

        private sealed class Web
        {
            internal Type T;
            internal FieldInfo Hindering, Trapped;
            internal MethodInfo Leave;
        }

        private static readonly List<Web> Found = new List<Web>();
        private static bool tried;

        // Called once, as the ship scene starts: every plugin has loaded by then, whatever the load order was.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            Harmony harmony = null;
            foreach (string name in Names)
            {
                try
                {
                    Type t = Find(name);
                    if (t == null) continue;
                    MethodInfo stay = AccessTools.Method(t, "OnTriggerStay", new[] { typeof(Collider) });
                    Web w = new Web
                    {
                        T = t,
                        Hindering = AccessTools.Field(t, "hinderingLocalPlayer"),
                        Trapped = AccessTools.Field(t, "currentTrappedPlayer"),
                        Leave = AccessTools.Method(t, "PlayerLeaveWeb", new[] { typeof(PlayerControllerB) }),
                    };
                    if (stay == null || w.Hindering == null || w.Hindering.FieldType != typeof(bool) || w.Trapped == null || w.Leave == null)
                    {
                        Plugin.Log.LogWarning("Found " + name + ", but not the parts it needs: its webs may still slow a wrapped player.");
                        continue;
                    }
                    if (harmony == null) harmony = new Harmony("Militus.HungToDry.OtherWebs");
                    harmony.Patch(stay, prefix: new HarmonyMethod(typeof(WebIgnorePatch), "Prefix"));
                    Found.Add(w);
                    Plugin.Log.LogInfo("Found another mod's spider webs (" + t.Name + "): they ignore wrapped players.");
                }
                catch (Exception e) { Plugin.Log.LogWarning("Web patch for " + name + " failed: " + e.Message); }
            }
        }

        private static Type Find(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType(name, false); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                if (t != null) return t;
            }
            return null;
        }

        // The victim is being wrapped: every such web lets go of them (webs only ever hold the local player).
        internal static void LeaveAll(PlayerControllerB victim)
        {
            foreach (Web w in Found)
            {
                try
                {
                    foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(w.T))
                    {
                        if (o == null) continue;
                        if ((bool)w.Hindering.GetValue(o)) w.Leave.Invoke(o, new object[] { victim });
                        else if ((PlayerControllerB)w.Trapped.GetValue(o) == victim) w.Trapped.SetValue(o, null);
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Could not free the victim from " + w.T.Name + ": " + e.Message); }
            }
        }

        // Hinder watchdog: a web that thinks it holds the player but no longer touches them lets go.
        // Returns true if one really still holds them (the player stands in it), so their slow-down is left alone.
        internal static bool StillHeld(PlayerControllerB p)
        {
            bool held = false;
            foreach (Web w in Found)
            {
                try
                {
                    foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(w.T))
                    {
                        Component c = o as Component;
                        if (c == null || !(bool)w.Hindering.GetValue(o)) continue;
                        Collider area = c.GetComponent<Collider>() ?? c.GetComponentInChildren<Collider>();
                        if (area != null && p.thisController != null && area.bounds.Intersects(p.thisController.bounds)) { held = true; continue; }
                        w.Leave.Invoke(o, new object[] { p });
                        Plugin.Log.LogInfo("Freed the player from a " + w.T.Name + " that was still slowing them after they had left it.");
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Could not check " + w.T.Name + " for a stuck slow-down: " + e.Message); }
            }
            return held;
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class OtherModWebsStartPatch
    {
        private static void Prefix() { OtherModWebs.Apply(); }
    }
}
