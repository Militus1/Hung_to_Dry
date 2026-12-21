// Sinking out of sight from a group (Matthew, 19 Dec 2026: "when multiple people approach it while its in the burrow, make it go further
// down into the burrow, so noone will assume its broken"). A group it will not charge (TarantulaLonersOnly) used to leave it sitting in
// the mouth doing nothing, which looked like a bug (a player reported it on March). Now, at home, when a group it can see or feel is
// at its burrow, the owner sets Attack.Sink; every game lowers the body down the tunnel and brings it back when they have gone.
// [TASINK] in the log.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static float SinkDepth = 2.6f;    // m down the tunnel
        private const float SinkStay = 2.5f;       // s it stays down after the group has gone from its sight
        private float sinkUntil, sinkW;

        // Owner: someone in a group, within its look-out (same range, cone and line as the loners' look-out).
        private bool GroupInSight()
        {
            if (den == null || !Plugin.TarantulaLonersOnly.Value) return false;
            Vector3 eye = MouthCentre + MouthAxis * 0.4f, ahead = den.transform.forward; ahead.y = 0f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                float d;
                if (TarantulaHunt.Prey(this, p) && !Fair(p) && Grouped(p) && InLookOut(eye, ahead, p, out d)) return true;
            }
            return false;
        }

        // Owner, at home, about five times a second. True while it is (or has just gone) down.
        private bool SinkFromGroup()
        {
            bool seen = GroupInSight() || (Retreating && den != null);   // (or it is mending: the same sink)
            if (seen) sinkUntil = Time.time + SinkStay;
            if (Phase == Attack.Sink)
            {
                if (seen || Time.time < sinkUntil) return true;
                Plugin.Log.LogInfo("[TASINK] the group has gone: it comes back up.");
                SetPhase(Attack.None);
                return false;
            }
            if (!seen) return false;
            alert = 0f; SetPhase(Attack.Sink);
            Plugin.Log.LogInfo("[TASINK] a group is at its burrow: it sinks down out of sight.");
            return true;
        }
    }
}
