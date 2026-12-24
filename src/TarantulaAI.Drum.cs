// Leg drumming (Trello N8Qu71Qx): before it charges from its burrow it drums its front legs on the ground, as a warning. The owner
// sets Attack.Drum; the phase goes out with the movement, so every game moves the legs and plays the taps itself. [TAIDRUM] in the log.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        private PlayerControllerB drumAt;
        private string drumWhy;

        // Owner, from Lurk: it has noticed somebody and would charge.
        private void DrumThenCharge(PlayerControllerB p, string why)
        {
            if (Plugin.TarantulaDrumSeconds.Value <= 0f) { StartHunt(true, why); return; }
            drumAt = p; drumWhy = why; hasGoal = false; speedNow = 0f; CancelFeel();
            SetPhase(Attack.Drum);
            Plugin.Log.LogInfo("[TAIDRUM] " + why + ": it drums its legs.");
        }

        // Owner, every frame while it drums.
        private void DrumFrame(float dt)
        {
            if (stunNormalizedTimer > 0f) { EndAttack(1f); return; }
            if (drumAt != null && !drumAt.isPlayerDead && !AtDen) FaceTo(Flat(drumAt.transform.position - transform.position), dt);
            if (Time.time - phaseAt < Plugin.TarantulaDrumSeconds.Value) return;
            SetPhase(Attack.None);
            StartHunt(true, drumWhy);
        }

        // Owner, after a hit it lives through: the warning is over, it charges at once (badly hurt, Wounded has already sent it
        // home and there is no drum left to end). The phase going out ends the drumming legs on every game.
        private void DrumHit()
        {
            if (Phase != Attack.Drum) return;
            SetPhase(Attack.None);
            StartHunt(true, "hit while it drummed");
        }

        // Every game: how far the front legs are into the drumming.
        private void DrumLegs(float dt)
        {
            if (legs == null) return;
            bool on = Phase == Attack.Drum;
            legs.DrumW = Mathf.MoveTowards(legs.DrumW, on ? 1f : 0f, dt * 8f);
            if (on) legs.DrumT = Time.time - phaseAt;
        }
    }
}
