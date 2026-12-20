// Stops a wrapped (cocooned) player from doing anything with their hands or body.
//
// When a player is wrapped, Cocoon only sets disableMoveInput and disableLookInput on their own game. The game checks neither
// of those when you press E, use an item, jump, crouch or emote: each input handler (Interact_performed, ActivateItem_performed,
// Jump_performed, ...) only checks things like IsOwner, isPlayerControlled, isTypingChat and inSpecialInteractAnimation. And
// SetHoverTipAndCurrentInteractTrigger keeps casting the interact ray from the hidden body's camera every frame, so a wrapped
// player could still open doors, use lockers, pull the ship lever, grab items and so on.
//
// These prefixes skip each of those handlers while the LOCAL player is wrapped (Cocoon.IsCocooned) and alive. Notes:
// - The struggle key is read straight from the keyboard in Cocoon.TickStruggle, not through these handlers, so struggling free
//   still works (its default key is E, the same as Interact).
// - A dead player's presses are let through, because the game uses Interact / ActivateItem to switch who you spectate.
// - Hold-to-use triggers (ClickHoldInteraction) need no patch: it stops as soon as hoveringOverTrigger is null, which the hover
//   prefix below makes it every frame.
// - The *_canceled handlers are left alone: they only end something that was already started.
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine.InputSystem;

namespace SpiderCocoon
{
    internal static class CocoonInputLock
    {
        // True when this is the local player's own controller, they are wrapped and they are not dead.
        internal static bool Locked(PlayerControllerB p)
        {
            return p != null && p.IsOwner && !p.isPlayerDead && Cocoon.IsCocooned(p);
        }
    }

    // No interact ray while wrapped: clear the hover tip and the trigger being looked at, the same way the game does when the ray
    // hits nothing, so nothing is highlighted and no trigger can be used.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.SetHoverTipAndCurrentInteractTrigger))]
    internal static class CocoonHoverLockPatch
    {
        private static bool Prefix(PlayerControllerB __instance, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            if (!CocoonInputLock.Locked(__instance)) return true;
            if (__instance.cursorIcon != null) __instance.cursorIcon.enabled = false;
            if (__instance.cursorTip != null) __instance.cursorTip.text = "";
            if (__instance.hoveringOverTrigger != null)
            {
                __instance.hoveringOverTrigger.StopInteraction();
                __instance.hoveringOverTrigger.isBeingHeldByPlayer = false;
                __instance.previousHoveringOverTrigger = __instance.hoveringOverTrigger;
            }
            __instance.hoveringOverTrigger = null;
            return false;
        }
    }

    // Every "do something" button. One prefix for all of them: skip the game's handler while wrapped.
    [HarmonyPatch]
    internal static class CocoonActionLockPatch
    {
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.Interact_performed))]          // E: doors, lockers, lever, terminal, grab items
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.ActivateItem_performed))]      // use the held item
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.ItemSecondaryUse_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.ItemTertiaryUse_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.QEItemInteract_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.InspectItem_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.Discard_performed))]           // drop the held item
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.ScrollMouse_performed))]       // switch item slot
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.UseUtilitySlot_performed))]    // belt slot
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.Jump_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.Crouch_performed))]
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.PerformEmote))]                // both emote keys go through this
        [HarmonyPrefix]
        private static bool Prefix(PlayerControllerB __instance, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            return !CocoonInputLock.Locked(__instance);
        }
    }
}
