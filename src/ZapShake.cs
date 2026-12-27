// A mod spider shakes while it is zapped (Militus, 25 Dec 2026), as the game's bunker spider does with its "stunned" animation: that one
// plays for any stun (SandSpiderAI sets it from stunNormalizedTimer), so a stun grenade shakes these too. Bob's web net does not.
// Looks only, worked out on each game from the stun the game already gives it. Call it after the frame's pose has been written:
// it adds to that pose, so whatever writes the pose must write it afresh every frame.
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class ZapShake
    {
        private const float In = 12f, Out = 4f;                         // per second: on almost at once, dies away in a quarter second
        private const float Pitch = 2.5f, Yaw = 3f, Roll = 4.5f;        // degrees at full strength
        private float strength;

        // body: the drawn body (never the spider's own transform). metres: how far it is thrown each way at full strength.
        internal void Apply(EnemyAI spider, Transform body, float metres)
        {
            bool stunned = !spider.isEnemyDead && (spider.stunnedIndefinitely > 0                  // a zap gun's beam is on it
                || (spider.stunNormalizedTimer > 0f && !BobNet.IsNetted(spider)));
            if (spider.isEnemyDead) strength = 0f;                      // the death pose takes over at once
            if ((!stunned && strength <= 0f) || body == null) return;
            strength = Mathf.MoveTowards(strength, stunned ? 1f : 0f, (stunned ? In : Out) * Time.deltaTime);

            // fast uneven beats, about 13 a second; the id keeps two spiders out of step
            float t = Time.time + (spider.NetworkObjectId % 97UL) * 0.37f;
            float x = Mathf.Sin(t * 83f), y = Mathf.Sin(t * 97f + 1.3f), z = Mathf.Sin(t * 71f + 2.6f);
            body.position += body.parent.rotation * new Vector3(x, y * 0.6f, z * 0.5f) * (metres * strength);
            body.localRotation *= Quaternion.Euler(Pitch * y * strength, Yaw * z * strength, Roll * x * strength);
        }
    }
}
