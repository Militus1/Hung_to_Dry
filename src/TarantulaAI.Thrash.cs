using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // Whoever it holds kicks and thrashes harder when a crewmate is close (Militus, 25 Dec 2026: teach through the spiders):
    // it draws the eye and says they can still be saved. Ragdoll only, on every game by itself. Log tag [TAIKICK].
    public partial class TarantulaAI
    {
        internal static float ThrashNear = 8f, ThrashPush = 3.5f, ThrashEveryLow = 0.35f, ThrashEveryHigh = 0.7f;   // m; m/s; s
        private float thrashAt;
        private bool thrashing;

        private void ThrashFrame()
        {
            if (carriedId == Nobody || isEnemyDead) { thrashing = false; return; }
            if (Time.time < thrashAt) return;
            thrashAt = Time.time + Random.Range(ThrashEveryLow, ThrashEveryHigh);
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || carriedId >= sor.allPlayerScripts.Length) return;
            DeadBodyInfo body = sor.allPlayerScripts[carriedId].deadBody;
            if (body == null || body.bodyParts == null || body.bodyParts.Length == 0) return;
            if (!CrewmateNear(sor, body)) { thrashing = false; return; }
            int limbs = 0; string names = "";
            foreach (Rigidbody part in body.bodyParts)
            {
                if (part == null || part == body.bodyParts[0]) continue;     // (the head is what it holds)
                string n = part.name.ToLowerInvariant();
                if (n.IndexOf("leg") < 0 && n.IndexOf("shin") < 0 && n.IndexOf("thigh") < 0 && n.IndexOf("arm") < 0) continue;
                limbs++; if (!thrashing) names += part.name + " ";
                if (Random.value < 0.6f) part.AddForce((Random.onUnitSphere + Vector3.up * 0.6f).normalized * ThrashPush, ForceMode.VelocityChange);
            }
            if (!thrashing) Plugin.Log.LogInfo("[TAIKICK] player " + carriedId + " kicks, a crewmate is near (" + limbs + " limbs: " + names.Trim() + "; parts " + body.bodyParts.Length + ").");
            thrashing = true;
        }

        // A free, living crewmate within ThrashNear of the held player's head.
        private bool CrewmateNear(StartOfRound sor, DeadBodyInfo body)
        {
            foreach (PlayerControllerB p in sor.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && (int)p.playerClientId != carriedId && !TarantulaVenom.Busy(p)
                    && (p.transform.position - body.bodyParts[0].position).sqrMagnitude < ThrashNear * ThrashNear) return true;
            return false;
        }
    }
}
