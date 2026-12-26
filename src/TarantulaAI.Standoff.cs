// The standoff (Militus, 14 Dec 2026: "If the tarantula sees a player being followed by another large predator it will not leave it's
// burrow, it will do a hiss plus threat pose and then stay in the mouth of it's burrow holding it's ground"). The owner decides while it
// waits at home; the pose goes out with the movement as Attack.Threat, so every game rears it up and plays the hiss itself.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        private const float StandFor = 3f;          // s it keeps the pose after the chase has gone from its sight
        internal static float ThreatOut = 1.3f;     // m it comes forward in the mouth while it rears
        private float standUntil, threatW;
        private bool threatPosed;

        // Owner: someone it can see (by its own look-out rules) who has a big predator after them.
        private PlayerControllerB ChasedInSight()
        {
            Vector3 eye = transform.position + Vector3.up * 1.0f + transform.forward * 1.5f, ahead = transform.forward;
            if (den != null) { eye = MouthCentre + MouthAxis * 0.4f; ahead = den.transform.forward; }
            ahead.y = 0f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p)) continue;
                float d;
                if (!InLookOut(eye, ahead, p, out d)) continue;
                if (Plugin.TarantulaTerritory.Value && TarantulaTerritory.Chased(p)) return p;
                if (Menacing(p, d)) { WaryOfWeapon(p); return p; }
            }
            return null;
        }

        // Its look-out, as TarantulaSit.Watch has it: felt close up whatever the way; further out, only in the cone ahead (flat
        // `ahead`) and with a clear line from the eye to the chest. d is the eye-to-chest distance.
        private static bool InLookOut(Vector3 eye, Vector3 ahead, PlayerControllerB p, out float d)
        {
            Vector3 chest = p.transform.position + Vector3.up, to = chest - eye;
            d = to.magnitude;
            if (d >= TarantulaSit.SeeFar) return false;
            if (d <= TarantulaSit.FeelNear) return true;
            Vector3 flat = to; flat.y = 0f;
            if (Mathf.Abs(to.y) > 5f || Vector3.Angle(ahead, flat) > TarantulaSit.SeeHalfAngle) return false;
            return !Physics.Linecast(eye, chest, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        private bool StartStandoff()
        {
            PlayerControllerB p = ChasedInSight();
            if (p == null) return false;
            threatFace = p;
            alert = 0f; standUntil = Time.time + StandFor;
            SetPhase(Attack.Threat);
            Plugin.Log.LogInfo("[TAISTAND] player " + p.playerClientId + " comes with a predator after them: it holds its burrow.");
            return true;
        }

        private void HoldGround()
        {
            if (stunNormalizedTimer <= 0f)
            {
                PlayerControllerB again = ChasedInSight() ?? Menaced();
                if (again != null) { standUntil = Time.time + StandFor; threatFace = again; }
            }
            if (stunNormalizedTimer <= 0f && Time.time < standUntil) return;
            Plugin.Log.LogInfo("[TAISTAND] it settles back down.");
            EndAttack(1f);
        }

        // Every game, the moment the pose begins.
        private void Hiss()
        {
            Plugin.Log.LogInfo("[TAISTAND] hisses.");
            if (creatureVoice != null) SpiderHiss.Play(creatureVoice);
        }
    }
}
