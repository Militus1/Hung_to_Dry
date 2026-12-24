using System;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // The bitten player's own walking slows down gradually while the venom works (no slow at the bite, full slow at the collapse).
    // Local player only. Uses the game's own hindrance (the one webs use): while isMovementHindered is on, the game walks at
    // 1 / (2 x hinderedMultiplier) of normal speed (PlayerControllerB.Update; OrbSlow in OrbWeaverAI.cs relies on the same rule and was tested).
    // So the hindrance halves the speed by itself, and scaling the multiplier by 1 / (2 x share) gives exactly 'share' of normal speed.
    // Only the CHANGE is applied each frame, so other slow-downs on the player stay.
    internal static class VenomWalkSlow
    {
        private static bool on;
        private static float appliedFactor = 1f;     // the part of hinderedMultiplier that is ours (1 = none)
        private static float startAt = -1f, span = 1f;
        private static bool logged;
        internal static bool Holding { get { return on; } }

        // The bite: the slowdown ramps up over the venom time. Called on every game; only the bitten local player is affected.
        internal static void Begin(PlayerControllerB victim, float seconds)
        {
            try
            {
                if (victim == null || !Cocoon.IsLocal(victim)) return;
                startAt = Time.time;
                span = Mathf.Max(0.5f, seconds);
                logged = false;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[VENOMSLOW] could not start: " + e.Message); }
        }

        // Every frame, local player. Wanted slow = full strength x eased progress while venomed and not yet collapsed; nothing otherwise.
        internal static void Tick()
        {
            PlayerControllerB me = StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null;
            if (me == null)
            {
                if (on) { on = false; appliedFactor = 1f; startAt = -1f; }
                return;
            }
            float pct = Plugin.VenomWalkSlowPercent.Value;
            bool venomed = pct > 0.5f && startAt >= 0f && me.isPlayerControlled && !me.isPlayerDead && Cocoon.IsVenomed(me) && !Cocoon.IsCocooned(me);
            if (!venomed)
            {
                if (on) Release(me, me.isPlayerDead || !me.isPlayerControlled ? "player gone" : "venom over");
                return;
            }
            float k = Mathf.Clamp01((Time.time - startAt) / span);
            k = k * k * (3f - 2f * k);                               // eases in: barely noticeable at first, strongest at the collapse
            float share = 1f - Mathf.Clamp(pct, 0f, 90f) / 100f * k;  // share of normal walking speed
            float factor = 1f / (2f * share);                        // 0.5 at the start: cancels the halving the hindrance itself brings
            if (!on)
            {
                on = true;
                me.isMovementHindered++;
                appliedFactor = 1f;
            }
            float delta = factor / appliedFactor;
            if (Mathf.Abs(delta - 1f) > 0.0005f)
            {
                me.hinderedMultiplier *= delta;
                appliedFactor = factor;
            }
            if (!logged)
            {
                logged = true;
                Plugin.Log.LogInfo("[VENOMSLOW] venom walk slowdown starts: up to " + pct.ToString("0") + "% slower over " + span.ToString("0.0") + " s.");
            }
        }

        private static void Release(PlayerControllerB me, string why)
        {
            on = false;
            me.isMovementHindered = Mathf.Clamp(me.isMovementHindered - 1, 0, 1000);
            me.hinderedMultiplier = me.isPlayerDead ? 1f : me.hinderedMultiplier / Mathf.Max(0.01f, appliedFactor);
            if (me.isMovementHindered == 0 && Mathf.Abs(me.hinderedMultiplier - 1f) < 0.02f) me.hinderedMultiplier = 1f;
            appliedFactor = 1f;
            startAt = -1f;
            Plugin.Log.LogInfo("[VENOMSLOW] walk slowdown over (" + why + ").");
        }
    }
}
