using UnityEngine;

namespace SpiderCocoon
{
    // It shows being hurt: a short flinch at a hit, and it sags while stunned. Every game poses it: HitEnemy runs on every game, and
    // the owner also sends whether it is stunned with its movement.
    public partial class TarantulaAI
    {
        internal static float FlinchTime = 0.3f, FlinchDip = 0.12f, FlinchPitch = 7f, StunDip = 0.18f, StunPitch = 8f;   // seconds; model units; degrees
        private float hurtAt = -9f, stunW;
        private bool stunRemote;
        private readonly ZapShake zap = new ZapShake();   // ZapShake.cs

        // dip: model units down (negative); pitch: degrees the front goes down (negative: the jerk up of a flinch)
        private void HurtPose(float dt, out float dip, out float pitch)
        {
            bool stunned = stunNormalizedTimer > 0f || (!IsOwner && stunRemote);
            stunW = Mathf.MoveTowards(stunW, stunned ? 1f : 0f, 4f * dt);
            float t = (Time.time - hurtAt) / FlinchTime;
            float jolt = t < 1f ? Mathf.Sin(t * Mathf.PI) : 0f;
            dip = -(FlinchDip * jolt + StunDip * stunW);
            pitch = StunPitch * stunW - FlinchPitch * jolt;
        }
    }
}
