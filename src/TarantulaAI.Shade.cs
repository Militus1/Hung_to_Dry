using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // It hates a torch in its eyes, and shows it (Militus, 25 Dec 2026: teach players through the spiders, not with on-screen
    // hints). While it is dazzled it flinches and puts its front legs over its face; holding someone by day it does the same and
    // their head slips out a little (a torch only makes it let go at night: nothing here changes that). The owner decides and
    // sends one bit with the movement message, so every game poses the same. Log tag [TAISHADE].
    public partial class TarantulaAI
    {
        internal static float ShadeKeep = 0.5f, ShadeSpeed = 4f, ShadeSlipOut = 0.5f;    // s the last beam still counts; pose eased per second; how far of the way out the head slips (0..1)
        private float shadeUntil = -9f, shadeW;
        private bool shadeRemote, shadeWas;

        private bool Shading { get { return !isEnemyDead && (IsOwner ? Time.time < shadeUntil : shadeRemote); } }

        // Owner: cover its eyes for this long.
        private void Shade(float seconds) { shadeUntil = Mathf.Max(shadeUntil, Time.time + seconds); }

        // Owner, while it holds someone and no torch can free them (day).
        private void ShadeHeld()
        {
            PlayerControllerB shiner;
            if (!TarantulaHunt.Night() && TarantulaHunt.InTorchBeam(transform.position + Vector3.up * 0.6f, out shiner)) Shade(ShadeKeep);
        }

        // Every game, every frame.
        private void ShadeFrame(float dt)
        {
            bool on = Shading;
            if (on && !shadeWas) { hurtAt = Time.time; Plugin.Log.LogInfo("[TAISHADE] covers its eyes (holding " + (carriedId != Nobody) + ")."); }   // the jolt of a hit, once
            shadeWas = on;
            shadeW = Mathf.MoveTowards(shadeW, on && Phase == Attack.None ? 1f : 0f, ShadeSpeed * dt);
            if (legs != null) legs.ShadeW = Mathf.SmoothStep(0f, 1f, shadeW);
        }
    }
}
