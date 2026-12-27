// The safety release for a dead player's body (26 Dec). The game picks up whoever a spider was chasing when they died, and only
// wraps and hangs them once the spider is within 7 m of its home node. A bunker spider outdoors has its home node inside the
// facility, so it never gets there and stood holding the body. Cocoon.WatchSpiders frees a cocoon from such a stall; this does
// the same for a body that is no cocoon, with the same two settings (StuckSeconds, CarryTimeoutSeconds).
using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Cocoon
    {
        private class CorpseCarry { public DeadBodyInfo Body; public float Since, StillSince; public Vector3 At; }
        private static readonly ConditionalWeakTable<SandSpiderAI, CorpseCarry> CorpseCarries = new ConditionalWeakTable<SandSpiderAI, CorpseCarry>();

        // Owner only, after the spider's own AI step.
        internal static void WatchCorpse(SandSpiderAI s)
        {
            if (!s.IsOwner || PlainSpider.Is(s)) return;
            CorpseCarry c = CorpseCarries.GetOrCreateValue(s);
            DeadBodyInfo held = s.currentlyHeldBody;
            if (s.isEnemyDead || !SpiderVenomStore.Corpse(held) || Spiderling.Is(s) || TarantulaSpider.Is(s)) { c.Body = null; return; }

            Vector3 pos = s.meshContainer != null ? s.meshContainer.position : s.transform.position;
            if (c.Body != held) { c.Body = held; c.Since = Time.time; c.StillSince = Time.time; c.At = pos; return; }
            // Wrapping the body (and being stunned) are legitimate reasons to stand still.
            bool busy = s.spoolingPlayerBody || s.stunNormalizedTimer > 0f;
            if (busy || Vector3.Distance(pos, c.At) > 0.5f) { c.At = pos; c.StillSince = Time.time; }
            if (busy) return;
            bool stuckStill = Time.time - c.StillSince >= Plugin.StuckSeconds.Value;
            bool carriedLong = Plugin.CarryTimeoutSeconds.Value > 0f && Time.time - c.Since >= Plugin.CarryTimeoutSeconds.Value
                && !HangHeight.InGrace(s);
            if (!stuckStill && !carriedLong) return;

            c.StillSince = Time.time;
            // as for a cocoon: wrap first, then hang (outdoors "hang" lets the body go, SpiderHangPatch)
            if (!s.spooledPlayerBody && s.turnBodyIntoWebCoroutine == null) { StartWrap(s, "(a dead body) because it stalled"); return; }
            if (HangHeight.Redirect(s, stuckStill ? "stood still" : "carried its victim too long")) return;
            Plugin.Log.LogWarning("[HTD-CORPSE] " + (stuckStill ? "spider stuck" : "spider carrying too long") + " with a dead body: it gives it up where it stands.");
            s.HangBodyFromCeiling();
            s.SpiderHangBodyServerRpc();
            s.targetPlayer = null;
            if (s.currentBehaviourStateIndex == 2) s.SwitchToBehaviourState(0);
        }
    }

    // guardcheck: ok - Cocoon.WatchCorpse asks PlainSpider.Is itself
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class CorpseReleasePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { Cocoon.WatchCorpse(__instance); }
            catch (Exception e) { CaughtLog.Once(e, "corpse release"); }
        }
    }
}
