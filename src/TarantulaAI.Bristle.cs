// Cornered, it kicks bristles at whoever has it (Trello 9kYRPaki): rearing its threat pose or fleeing wounded, with a player right
// up close, its back legs scrape its abdomen and the bristles stick to that player's visor (TarantulaBristles.cs). No damage and no
// itch: they wear suits. [TABRISTLE] in the log.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        private const float BristleCool = 20f, BristleHigh = 2.5f, KickFor = 0.9f;
        private float bristleReady, kickAt = -10f;

        // Owner, every frame.
        private void BristleCheck()
        {
            if (Plugin.TarantulaBristleSeconds.Value <= 0f || Time.time < bristleReady || isEnemyDead || stunNormalizedTimer > 0f) return;
            if (Phase != Attack.Threat && !(Retreating && Phase == Attack.None)) return;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p) || TarantulaVenom.Busy(p) || p.isInHangarShipRoom) continue;
                Vector3 to = p.transform.position - transform.position; float dy = Mathf.Abs(to.y); to.y = 0f;
                if (dy > BristleHigh || to.magnitude > Plugin.TarantulaBristleRange.Value) continue;
                if (Walled(transform.position + Vector3.up * 0.8f, p.transform.position + Vector3.up)) continue;
                bristleReady = Time.time + BristleCool;
                Plugin.Log.LogInfo("[TABRISTLE] cornered by player " + p.playerClientId + " (" + to.magnitude.ToString("0.0") + " m): it kicks bristles.");
                TarantulaBristles.Throw(NetworkObjectId, p, Plugin.TarantulaBristleSeconds.Value);
                return;
            }
        }

        internal void KickBristles() { kickAt = Time.time; }

        // Every game: the back legs scraping.
        private void BristleLegs(float dt)
        {
            if (legs == null) return;
            float t = Time.time - kickAt;
            legs.KickW = Mathf.MoveTowards(legs.KickW, t < KickFor ? 1f : 0f, dt * 7f);
            legs.KickT = t;
        }
    }
}
