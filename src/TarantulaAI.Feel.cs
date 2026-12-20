// By day, footsteps wake it in its burrow (Matthew, 19 Dec 2026; a player circled one and it never reacted, because in the burrow only
// the look-out cone, TarantulaSit.Watch, was running; the vibration sense only ran once it was already hunting). Same numbers as
// Notices(): walking 1x, sprinting 2x, crouched 0.2x TarantulaFeelRange, a still player nothing, walls do not matter. The footsteps have to
// go on FeltFor seconds, so one step past does not wake it. Groups it will not charge do not count (Fair). [TAFEEL] in the log.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        private const float FeltFor = 1.5f;
        private const float FeltGap = 0.6f;   // a gap of a look or two does not start the count over
        private float feltSince = -1f, feltLastAt;

        // How far off its body hairs feel this player's footsteps (walls do not matter). Also used by Notices().
        private static float FootstepReach(PlayerControllerB p)
        {
            return Plugin.TarantulaFeelRange.Value * GaitScale(p, 2f, 0.2f);
        }

        // Owner, in Lurk (about five times a second): someone it has felt walking for FeltFor seconds, else null.
        private PlayerControllerB FeltAtHome()
        {
            PlayerControllerB best = null;
            float bd = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p) || !Fair(p) || SpeedOf(p) <= MoveSpeed) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d <= FootstepReach(p) && d < bd) { bd = d; best = p; }
            }
            if (best == null)
            {
                if (feltSince >= 0f && Time.time - feltLastAt > FeltGap) feltSince = -1f;
                return null;
            }
            feltLastAt = Time.time;
            if (feltSince < 0f) { feltSince = Time.time; Plugin.Log.LogInfo("[TAFEEL] feels player " + best.playerClientId + " walking at " + bd.ToString("0") + " m."); }
            if (Time.time - feltSince < FeltFor) return null;
            feltSince = -1f;
            return best;
        }
    }
}
