// Performance: spiders that sit in their burrows are not drawn or posed for nothing. Purely visual and local to each game:
// no AI, sync, radar or scan change. Setting CullHiddenSpiders (General, default on, each player's own).
//  - Trapdoor spider: its body sits under the lid with all its renderers on (about 64k triangles, measured 19 Dec). While it is
//    hidden and settled (phase Hidden, not out at all, 0.5 s after it went in) the body renderers go off and its pose is no longer
//    recalculated; both come back the frame it leaves Hidden (a peek included), moves out at all (rise > 0) or dies.
//  - Tarantula: it sits VISIBLE in its mound's mouth, so nothing is switched off. While it sits more than 90 m from the camera this game looks through, its
//    legs and body follow-up run every 4th frame instead of every frame.
//  - Funnel web: already switches its body off while hidden (FunnelWebSpiderAI.Visuals), nothing needed.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BurrowCull
    {
        internal static ConfigEntry<bool> Enabled;

        private const float SettleSecs = 0.5f;
        private const float CheckEvery = 0.25f;
        private const float FarMetres = 90f;
        private const int SittingEvery = 4;

        private sealed class TrapState
        {
            public float QuietSince = -1f;
            public bool Off;
            public List<Renderer> Turned = new List<Renderer>();
        }

        private sealed class TarState
        {
            public float CheckedAt = -10f;
            public bool Near = true;
            public int Frame;
        }

        private static readonly ConditionalWeakTable<TrapdoorSpiderAI, TrapState> trap = new ConditionalWeakTable<TrapdoorSpiderAI, TrapState>();
        private static readonly ConditionalWeakTable<TarantulaAI, TarState> tar = new ConditionalWeakTable<TarantulaAI, TarState>();

        private static bool On { get { return Enabled == null || Enabled.Value; } }

        // after the spider's own Visuals: switch its body off or back on
        internal static void TrapdoorAfterVisuals(TrapdoorSpiderAI s, Transform body, TrapdoorSpiderPose pose, float rise, TrapdoorSpiderAI.Phase phase)
        {
            TrapState st = trap.GetOrCreateValue(s);
            // (a peek lifts the lid with the body still at rise 0: it is drawn then)
            bool hidden = On && body != null && pose != null && phase == TrapdoorSpiderAI.Phase.Hidden && !s.isEnemyDead && rise <= 0.001f;
            if (!hidden)
            {
                st.QuietSince = -1f;
                if (st.Off) TurnBackOn(st);
                return;
            }

            if (st.QuietSince < 0f) st.QuietSince = Time.time;
            if (st.Off || Time.time - st.QuietSince < SettleSecs) return;

            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                r.enabled = false;
                st.Turned.Add(r);
            }
            st.Off = true;
        }

        private static void TurnBackOn(TrapState st)
        {
            foreach (Renderer r in st.Turned)
            {
                if (r != null) r.enabled = true;
            }
            st.Turned.Clear();
            st.Off = false;
        }

        // before the spider's own PoseModel: true = it is hidden and settled, so leave the pose as it is
        internal static bool TrapdoorSettled(TrapdoorSpiderAI s, TrapdoorSpiderAI.Phase phase)
        {
            TrapState st;
            return On && trap.TryGetValue(s, out st) && st.Off && phase == TrapdoorSpiderAI.Phase.Hidden && !s.isEnemyDead;
        }

        // before the tarantula's LateUpdate: false = skip this frame (it sits far from the camera this game is looking through)
        internal static bool TarantulaRuns(TarantulaAI s)
        {
            if (!On || s.isEnemyDead || s.SitWeight <= 0.95f) return true;

            TarState st = tar.GetOrCreateValue(s);
            if (Time.time - st.CheckedAt >= CheckEvery)
            {
                st.CheckedAt = Time.time;
                Camera cam = StartOfRound.Instance != null ? StartOfRound.Instance.activeCamera : null;
                st.Near = cam == null || (cam.transform.position - s.transform.position).sqrMagnitude < FarMetres * FarMetres;
            }
            if (st.Near) return true;

            st.Frame++;
            return st.Frame % SittingEvery == 0;
        }
    }

    [HarmonyPatch(typeof(TrapdoorSpiderAI), "Visuals")]
    internal static class TrapdoorCullVisuals
    {
        private static void Postfix(TrapdoorSpiderAI __instance, Transform ___body, TrapdoorSpiderPose ___pose, float ___rise, TrapdoorSpiderAI.Phase ___phase)
        {
            BurrowCull.TrapdoorAfterVisuals(__instance, ___body, ___pose, ___rise, ___phase);
        }
    }

    [HarmonyPatch(typeof(TrapdoorSpiderAI), "PoseModel")]
    internal static class TrapdoorCullPose
    {
        private static bool Prefix(TrapdoorSpiderAI __instance, TrapdoorSpiderAI.Phase ___phase)
        {
            return !BurrowCull.TrapdoorSettled(__instance, ___phase);
        }
    }

    [HarmonyPatch(typeof(TarantulaAI), "LateUpdate")]
    internal static class TarantulaCullLate
    {
        private static bool Prefix(TarantulaAI __instance)
        {
            return BurrowCull.TarantulaRuns(__instance);
        }
    }
}
