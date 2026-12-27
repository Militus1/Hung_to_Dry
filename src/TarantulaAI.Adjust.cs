using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // Its eyes need time for the ship's lights (Militus, 25 Dec 2026: "it could wait by the ship rear for its eyes to adjust to
    // the ships lights before boarding"). Under the back railing it stands with its front legs over its eyes (the pose of
    // TarantulaAI.Shade.cs), lowers them at the end, then leaps. That is the crew's time to shut the doors. No wait with the
    // ship's lights off, or when the one it is after has only just run aboard. Owner only. Log tag [TAIADJUST].
    public partial class TarantulaAI
    {
        internal static float AdjustSeconds = 8f, AdjustLower = 2f, AdjustLasts = 30f, AdjustFreshRun = 4f;   // s; the legs come down over the last AdjustLower
        private float adjustLeft, adjustSeen = -9f, adjustedUntil = -9f, outsideAt = -9f;
        private PlayerControllerB outsideWho;

        // Owner, from Hunt: who it is after, while they are outside the ship.
        private void AdjustNote(PlayerControllerB who)
        {
            if (who != null && !who.isInHangarShipRoom) { outsideWho = who; outsideAt = Time.time; }
        }

        // Owner, at the foot of the railing. True while it is still waiting.
        private bool Adjusting(PlayerControllerB who)
        {
            if (AdjustSeconds <= 0f || Time.time < adjustedUntil) return false;
            ShipLights lights = StartOfRound.Instance.shipRoomLights;
            if (lights != null && !lights.areLightsOn) return false;
            if (Time.time - adjustSeen > 1f)      // newly there (or back after a torch or anything else took it away): from the start
            {
                if (who == outsideWho && Time.time - outsideAt < AdjustFreshRun) return false;      // hot on their heels
                adjustLeft = AdjustSeconds;
                Plugin.Log.LogInfo("[TAIADJUST] waits at the railing for its eyes to adjust (" + AdjustSeconds.ToString("0") + " s).");
            }
            else adjustLeft -= Time.time - adjustSeen;
            adjustSeen = Time.time;
            if (adjustLeft <= 0f) { adjustedUntil = Time.time + AdjustLasts; Plugin.Log.LogInfo("[TAIADJUST] its eyes have adjusted."); return false; }
            if (adjustLeft > AdjustLower) Shade(ShadeKeep);
            hasGoal = false; speedNow = 0f;
            if (agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
            return true;
        }

        // Owner, every frame: it keeps facing the ship while it waits.
        private void AdjustFace(float dt)
        {
            if (boarded || Time.time - adjustSeen > 0.5f || Time.time < adjustedUntil) return;
            Vector3 way = bDoorIn - transform.position; way.y = 0f;
            FaceTo(way, dt);
        }
    }
}
