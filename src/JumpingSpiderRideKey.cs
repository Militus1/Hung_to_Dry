// Testing only (Militus, 25 Dec 2026): a key that puts the named jumping spider on your own head, or gets it off again, so a ride can be
// looked at without waiting for its chance roll after a greeting. Under the testing keys (EnableDebugSpawnKey) on the game that presses
// it and on the host. The host does the moving; a joiner's press is sent to it. Log tag: [BOBRIDEKEY].
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class BobRideKey
    {
        internal const string AskName = "HungToDry.BobRideKey", AnswerName = "HungToDry.BobRideKeyAnswer";

        // the presser's game
        internal static void Press()
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (me == null || me.isTypingChat || me.inTerminalMenu || nm == null || nm.CustomMessagingManager == null) return;
            if (Net.IsHost) { Tell(Toggle(me)); return; }
            using (var w = new Unity.Netcode.FastBufferWriter(4, Unity.Collections.Allocator.Temp))
                nm.CustomMessagingManager.SendNamedMessage(AskName, Unity.Netcode.NetworkManager.ServerClientId, w);
        }

        internal static void OnAsk(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            if (!Net.IsHost || StartOfRound.Instance == null) return;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.actualClientId != sender) continue;
                string answer = Plugin.EnableDebugSpawn.Value ? Toggle(p) : "The host has the testing keys off (EnableDebugSpawnKey).";
                using (var w = new Unity.Netcode.FastBufferWriter(512, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(answer);
                    Unity.Netcode.NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(AnswerName, sender, w);
                }
                return;
            }
        }

        internal static void OnAnswer(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            if (sender != Unity.Netcode.NetworkManager.ServerClientId) return;
            string answer; reader.ReadValueSafe(out answer);
            Tell(answer);
        }

        private static void Tell(string text)
        {
            Plugin.Log.LogInfo("[BOBRIDEKEY] " + text);
            if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Bob ride key", text);
        }

        // host
        private static string Toggle(PlayerControllerB p)
        {
            JumpingSpiderAI bob = null;
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                if (a != null && !a.isEnemyDead && SpiderPet.Is(a)) { bob = a; break; }
            if (bob == null) return "Bob is not out (no named jumping spider roaming).";
            return bob.RideKey(p);
        }
    }

    public partial class JumpingSpiderAI
    {
        private bool forcedRide;      // host: put there by the test key: no time limit

        // host
        internal string RideKey(PlayerControllerB p)
        {
            if (victim == p && (mood == Mood.Ready || mood == Mood.Mount || mood == Mood.Latch))
            {
                if (rescueState != 0) return "Bob is busy rescuing you.";
                forcedRide = false;
                if (mood == Mood.Latch) GetOff("the test key");
                else if (mood == Mood.Mount) dislodged = true;                 // in the air on the way up: off as it arrives
                else { watching = null; SetMood(Mood.Calm); }
                return "Bob gets off.";
            }

            if (p.isPlayerDead || !p.isPlayerControlled || Cocoon.IsCocooned(p) || ReportsCrawling(p)) return "No ride: you are dead, wrapped or downed.";
            if (p.isInHangarShipRoom) return "No ride from inside the ship: step outside.";
            if (p.inVehicleAnimation) return "No ride while you sit in a vehicle.";
            if (p.isInsideFactory == isOutside) return "Bob is on the other side of the facility doors.";
            if (stowed || Recalled) return "Bob is heading to (or aboard) the ship.";
            if (Saving || rescueState != 0) return "Bob is busy helping someone.";
            if (stunNormalizedTimer > 0f) return "Bob is stunned.";
            if (Ridden(p)) return "Another jumping spider is on your head.";

            bool near = agent.enabled && agent.isOnNavMesh && Vector3.Distance(p.transform.position, transform.position) <= LeapReach && Clear(p);
            Vector3 spot = transform.position;
            if (!near && !SpotBy(p, out spot)) return "No floor near you for Bob to jump from.";

            // drop whatever he was up to
            HoistSnap("the ride key");
            if (Guarding) EndGuard("the ride key", false);
            if (Jumping) EndJumps(false, "the ride key");
            FetchStop("the ride key", true);
            FollowStop("the ride key");
            TripStop("the ride key");
            Unburden();
            helping = false; hopping = false; pouncing = false; prey = null; dancer = null; jamBox = null; victim = null; watching = null;
            fleeUntil = 0f; hornUntil = 0f; onWall = false; scaling = false; descending = false; highWatch = false;
            onHull = hullHas = shelterHas = shelterIn = false;
            SetMood(Mood.Calm);
            SetEnemyOutside(!p.isInsideFactory);

            if (!near)
            {
                agent.enabled = false; transform.position = spot; serverPosition = spot; agent.enabled = true; agent.Warp(spot);
                snaps.Clear(); SendMove();
            }
            if (!agent.enabled || !agent.isOnNavMesh) return "Bob could not get on to the floor near you.";
            StartLatch(p);
            forcedRide = true;
            return "Bob is coming. Press again to get him off.";
        }

        // walkable floor about 2.5 m from them, level with their feet and in plain sight; in front first, so he is seen hopping up
        private bool SpotBy(PlayerControllerB p, out Vector3 spot)
        {
            Vector3 at = p.transform.position;
            Vector3 fwd = p.transform.forward; fwd.y = 0f; fwd.Normalize();
            for (int i = 0; i < 8; i++)
            {
                NavMeshHit h;
                if (!NavMesh.SamplePosition(at + Quaternion.Euler(0f, 45f * i, 0f) * fwd * 2.5f, out h, 1.5f, agent.areaMask) || Mathf.Abs(h.position.y - at.y) > 2f) continue;
                if (Physics.Linecast(h.position + Vector3.up * 0.9f, at + Vector3.up * 1.2f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                spot = h.position; return true;
            }
            spot = at; return false;
        }
    }
}
