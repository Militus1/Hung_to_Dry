// ProperBritishButler (plugin id "ProperButler") compatibility: its Butler cuts wrapped players down, but only stands there for
// the four seconds it takes. While he does, he takes his knife out and slashes twice.
//
// His mod already shows a knife for its bug fights and tells the other games about it (its own "ProperButler.Swat" message), so
// that is what is used here: the cut runs on the host only, and the knife and slashes reach everyone without a message of ours.
// The mod's members are looked up by name (no reference to its DLL); without it nothing here does anything.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class ButlerKnife
    {
        internal const string Guid = "ProperButler";
        private const float FirstSlash = 1f, SecondSlash = 3.1f;    // seconds into the four the cut takes: each swing ends before he does
        private const float Stale = 0.5f;                           // no cut step for this long: something else took him over

        internal sealed class Cut { public object State; public float Seen; public int Slashes; }
        internal static readonly Dictionary<ButlerEnemyAI, Cut> Cuts = new Dictionary<ButlerEnemyAI, Cut>();

        private static FieldInfo cutFor, cutBegan;
        private static MethodInfo setKnife, playSwat, sendSwat;

        internal static void Apply(Harmony harmony)
        {
            BepInEx.PluginInfo pi;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
            Type mod = pi.Instance.GetType();
            Type state = mod.GetNestedType("ButlerState", BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo step = AccessTools.Method(mod, "CocoonStep");
            setKnife = AccessTools.Method(mod, "SetBugKnife");
            playSwat = AccessTools.Method(mod, "PlaySwat");
            sendSwat = AccessTools.Method(mod, "SendSwat");
            if (state != null) { cutFor = AccessTools.Field(state, "CutFor"); cutBegan = AccessTools.Field(state, "CutBegan"); }
            if (step == null || setKnife == null || playSwat == null || sendSwat == null || cutFor == null || cutBegan == null)
            {
                Plugin.Log.LogWarning("ProperBritishButler found, but not the parts needed: its Butler will cut cocoons without showing his knife.");
                return;
            }
            if (!SafeStart.Group("ProperBritishButler knife", ref PatchGroup.ButlerKnife, () =>
            {
                harmony.Patch(step, postfix: new HarmonyMethod(typeof(ButlerKnife), nameof(AfterCocoonStep)));
                harmony.Patch(playSwat, postfix: new HarmonyMethod(typeof(ButlerKnife), nameof(AfterPlaySwat)));
                harmony.Patch(AccessTools.Method(typeof(ButlerEnemyAI), nameof(ButlerEnemyAI.Update)), postfix: new HarmonyMethod(typeof(ButlerKnife), nameof(AfterUpdate)));
            })) return;
            Plugin.Log.LogInfo("ProperBritishButler found: its Butler shows his knife while he cuts a cocoon open.");
        }

        // Host: the Butler mod's own "go and cut that cocoon" step. CutBegan is set once he is standing at it.
        private static void AfterCocoonStep(ButlerEnemyAI __0, object __1)
        {
            if (!PatchGroup.ButlerKnife) return;
            if (cutFor.GetValue(__1) == null) return;       // nobody to cut down, or just done: AfterUpdate puts the knife away
            float began = (float)cutBegan.GetValue(__1);
            if (began <= 0f) return;                        // still walking over
            Cut cut;
            if (!Cuts.TryGetValue(__0, out cut))
            {
                // a Butler removed in the middle of a cut (the ship leaving) gets no more Updates to take him off the list
                foreach (ButlerEnemyAI gone in Cuts.Keys.Where(b => b == null).ToList()) Cuts.Remove(gone);
                Cuts[__0] = cut = new Cut { State = __1 };
                setKnife.Invoke(null, new object[] { __0, __1, true });
                Plugin.Dbg("[BUTLERKNIFE] knife out to cut a cocoon.");
            }
            cut.Seen = Time.time;
            float t = Time.time - began;
            if ((cut.Slashes == 0 && t >= FirstSlash) || (cut.Slashes == 1 && t >= SecondSlash))
            {
                cut.Slashes++;
                playSwat.Invoke(null, new object[] { __0, 0, null });
                sendSwat.Invoke(null, new object[] { __0, 0, null });
                Plugin.Dbg("[BUTLERKNIFE] slash " + cut.Slashes + " at " + t.ToString("0.0") + " s.");
            }
        }

        // Host, every frame of a Butler: the cut is over (done, given up, or he was taken over by something else or killed).
        private static void AfterUpdate(ButlerEnemyAI __instance)
        {
            if (!PatchGroup.ButlerKnife) return;
            if (Cuts.Count == 0) return;
            Cut cut;
            if (!Cuts.TryGetValue(__instance, out cut)) return;
            if (!__instance.isEnemyDead && cutFor.GetValue(cut.State) != null && Time.time - cut.Seen < Stale) return;
            Cuts.Remove(__instance);
            setKnife.Invoke(null, new object[] { __instance, cut.State, false });
            Plugin.Dbg("[BUTLERKNIFE] knife away.");
        }

        // Every game. "Knife away" puts the broom back in his hand; if he has just gone for somebody, that must not take the
        // murder knife off him.
        private static void AfterPlaySwat(ButlerEnemyAI __0, int __1)
        {
            if (!PatchGroup.ButlerKnife) return;
            if (__1 == 3 && __0 != null && __0.currentBehaviourStateIndex == 2 && __0.creatureAnimator != null)
                __0.creatureAnimator.SetInteger("HeldItem", 2);
        }
    }
}
