// The stowaway's courtship is danced in the open. He rests in his web under the desk, where nobody can see him, so when its favourite
// comes back he first walks out (ShipWalk.cs, so wider and two-storey ships work) to a clear bit of floor beside them, dances there, and
// walks home. No such spot, or no way to it: no dance, and another try a little later.
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Stowaway
    {
        // tuning, live with the kit on the host
        internal static float CourtStand = 1.4f, CourtStandMin = 0.9f, CourtStandMax = 2.6f;   // m from the favourite
        internal static float CourtOpen = 0.45f;                                                // m clear all round the spot
        internal static float CourtRetry = 30f;
        internal static int CourtTries = 3;

        private static bool courtOut;          // host: on the way out to dance, or dancing out there
        private static byte courtSerial;       // that walk; anything else that moves him since replaces it
        private static int courtFailed;

        // host: set off to dance beside them. False: nowhere to do it where they could see him.
        private static bool WalkOutToCourt(PlayerControllerB fav)
        {
            StartOfRound s = StartOfRound.Instance;
            // not on the way down: he is due at the door (Arriving stays true all the while on a moon, so ask for the landing too)
            if (Ship == null || s.shipIsLeaving || (Arriving(s) && !s.shipHasLanded)) return false;
            Vector3 spot = CourtSpot(fav);
            if (spot == Vector3.zero) return false;
            greet = false; fetchDone = null; dancer = fav;
            // the still leg is the dance itself; the hair's breadth sideways makes him face them across it
            Vector3 face = fav.transform.position - spot; face.y = 0f;
            SetPath(State.Fetch, new[] { prop.transform.position, spot, spot + face.normalized * 0.01f, Ship.TransformPoint(Corner()) },
                new[] { 0f, -(JumpingSpiderAI.CourtSeconds + 0.2f), 0f });
            courtOut = true; courtSerial = serial;
            Plugin.Dbg("Jumping Spider: the stowaway walks out to court " + fav.playerUsername + " at " + Ship.InverseTransformPoint(spot).ToString("F1") + ".");
            return true;
        }

        // host: nowhere to dance just now, try again a little later
        private static void CourtLater(string why)
        {
            courtAt = ++courtFailed < CourtTries ? Time.time + CourtRetry : 0f;
            Plugin.Dbg("Jumping Spider: no courtship dance, " + why + (courtAt > 0f ? " (tries again in " + CourtRetry.ToString("0") + " s)." : " (gives up until next time)."));
        }

        // host, every tick
        private static void TickCourtWalk()
        {
            if (!courtOut) return;
            if (state != State.Fetch || serial != courtSerial || prop == null || hidden)     // something else has him now, or he is home
            {
                courtOut = false;
                if (dance == SpiderDancing.Court) { dance = SpiderDancing.None; dancer = null; nextSend = 0f; }
                return;
            }
            float t = Time.time - since - UntilCourt();
            if (t < 0f) return;                                                              // still walking out
            if (dance == SpiderDancing.None)
            {
                if (t > 1f) return;                                                          // it has danced: walking home
                if (IsAboard(dancer) && Seen(dancer, prop.transform.position))
                {
                    StartDance(SpiderDancing.Court);
                    Plugin.Dbg("Jumping Spider: the stowaway courts its favourite, " + dancer.playerUsername + ", in the open.");
                }
                else { GoHome(); CourtLater("they cannot see him from where they are now"); }
                return;
            }
            if (dance != SpiderDancing.Court) return;                                        // rearing up at something: that goes first
            if (!IsAboard(dancer)) { dance = SpiderDancing.None; GoHome(); }
            else if (t >= JumpingSpiderAI.CourtSeconds) { dance = SpiderDancing.None; nextSend = 0f; }
        }

        // seconds into the way at which he gets there: up to the long still leg (his den's mouth adds short ones before it)
        private static float UntilCourt()
        {
            float t = 0f;
            for (int k = 0; k < arcs.Length && arcs[k] > -JumpingSpiderAI.CourtSeconds; k++) t += LegTime(k);
            return t;
        }

        private static void GoHome()
        {
            courtOut = false; dancer = null;
            SetPath(State.Fetch, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
        }

        private static bool Seen(PlayerControllerB p, Vector3 at)
        {
            return !Physics.Linecast(p.gameplayCamera.transform.position, at + Vector3.up * 0.25f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // a floor spot he can walk to, a step or so from them, with room round and over it (not under the desk), that they can see
        private static Vector3 CourtSpot(PlayerControllerB fav)
        {
            Vector3 home = Ship.TransformPoint(Corner()), them = fav.transform.position;
            var near = new List<KeyValuePair<float, Vector3>>();
            foreach (Vector3 w in ShipWalk.FloorSpots())
            {
                Vector3 to = w - them;
                if (Mathf.Abs(to.y) > 0.6f) continue;
                float flat = new Vector2(to.x, to.z).magnitude;
                if (flat < CourtStandMin || flat > CourtStandMax || Vector3.Distance(w, home) < 1.5f) continue;
                if (!OpenFloor(w) || !Seen(fav, w) || OnSomeone(w)) continue;
                near.Add(new KeyValuePair<float, Vector3>(Mathf.Abs(flat - CourtStand), w));
            }
            near.Sort((x, y) => x.Key.CompareTo(y.Key));
            for (int k = 0; k < near.Count && k < 8; k++)
                if (ShipWalk.Reaches(home, near[k].Value)) return near[k].Value;
            return Vector3.zero;
        }

        private static bool OpenFloor(Vector3 w)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            if (Physics.Raycast(w + Vector3.up * 0.05f, Vector3.up, 1.2f, mask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 at = w + Vector3.up * 0.25f;
            foreach (Vector3 d in new[] { Ship.forward, -Ship.forward, Ship.right, -Ship.right })
                if (Physics.Raycast(at, d, CourtOpen, mask, QueryTriggerInteraction.Ignore)) return false;
            return true;
        }

        private static bool OnSomeone(Vector3 w)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && Vector3.Distance(p.transform.position, w) < 0.7f) return true;
            return false;
        }
    }
}
