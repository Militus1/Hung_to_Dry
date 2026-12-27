// When the player Bob is with goes through the main entrance or a fire exit, he goes too, both ways, whatever he is doing (Militus,
// 25 Dec 2026: "it shouldn't be a choice for bob"). Only helping someone whose life may be on it comes first (and curled up with the cold, or gone in alone to get warm, he stays where he is), and guarding a body keeps him
// in with it until the ship's horn or takeoff (Militus, 26 Dec 2026). "Who he is with" is the
// crew member he was last close to on his own side of the doors. The walking and crossing are in JumpingSpiderFollowIn.cs. Host only.
// Log tag: [FOLLOWIN].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        internal static float WithRange = 15f;       // within this of him, on his side of the doors: he is with them
        internal static float DoorSpeed = 9f;        // m/s on the way to the door
        internal static float DoorSettle = 0.5f;     // the sides must differ this long before he sets off
        internal static float DoorCatchUp = 8f;      // not through after this long, and nobody close to see: he goes through anyway
        internal static float DoorMost = 20f;        // not through after this long: he goes through even if someone is watching
        private const float DoorSeen = 12f;          // "close to see"

        private int withWho = -1;                    // player index he is with
        private bool doorDue;                        // they are through a door and he is not
        private float doorDiffers = -1f, doorSince, doorRetry;
        private readonly Dictionary<int, Vector3> lastOut = new Dictionary<int, Vector3>();   // per player index: last spot seen outside
        private readonly Dictionary<int, Vector3> lastIn = new Dictionary<int, Vector3>();    // and inside

        private static bool Living(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead; }

        // he has a door to get through now
        private bool DoorBound
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                return doorDue && followDoor != null && Time.time >= doorRetry && !(stunNormalizedTimer > 0f) && SpiderFollowIn.On != null && SpiderFollowIn.On.Value && SpiderPet.Is(this) && !Recalled && !HornBound && !stowed && !warmingInside && !curled
                    && mood != Mood.Latch && s.shipHasLanded && !s.shipIsLeaving;
            }
        }

        // a life may be on what he is doing: that is finished first
        private bool Saving
        {
            get { return Living(medicFor) || digFor >= 0 || lassoFor != null || rescueFor != null || wardStage != 0 || SpiderFight.Of(this) != null; }
        }

        // who he is with, and whether they are on the other side of the doors
        private void DoorTick()
        {
            PlayerControllerB[] all = StartOfRound.Instance.allPlayerScripts;
            bool mineIn = !isOutside;
            int inside = 0, outside = 0;
            for (int i = 0; i < all.Length; i++)
            {
                PlayerControllerB p = all[i];
                if (!Living(p)) { lastOut.Remove(i); lastIn.Remove(i); continue; }
                if (p.isInsideFactory) { inside++; lastIn[i] = p.transform.position; }
                else { outside++; lastOut[i] = p.transform.position; }
            }

            PlayerControllerB with = withWho >= 0 && withWho < all.Length && Living(all[withWho]) ? all[withWho] : null;
            if (mood == Mood.Latch && Living(victim)) with = victim;
            // someone who has gone through a door stays the one until he has caught up; otherwise, once out of range, whoever is near
            else if (with == null || (with.isInsideFactory == mineIn && Vector3.Distance(with.transform.position, transform.position) > WithRange))
            {
                PlayerControllerB fav = SpiderFavourite.Player, best = null;
                float bestD = float.MaxValue;
                foreach (PlayerControllerB p in all)
                {
                    if (!Living(p) || p.isInsideFactory != mineIn) continue;
                    float d = Vector3.Distance(p.transform.position, transform.position);
                    if (d > WithRange) continue;
                    if (p == fav) d = -1f;
                    else if (SpiderGrudge.Against(p)) d += WithRange;
                    if (d < bestD) { bestD = d; best = p; }
                }
                if (best != null) with = best;
            }
            int was = withWho;
            withWho = with == null ? -1 : System.Array.IndexOf(all, with);

            // nobody to be with (he has not been near anyone, or they died): in when the whole crew is in, out when nobody is
            bool wantIn;
            if (with != null) wantIn = with.isInsideFactory;
            else if (inside > 0 && outside == 0) wantIn = true;
            else if (inside == 0 && outside > 0) wantIn = false;
            else wantIn = mineIn;
            if (wantIn == mineIn) { doorDiffers = -1f; doorDue = false; return; }
            if (doorDiffers < 0f) doorDiffers = Time.time;
            if (Time.time - doorDiffers < DoorSettle) return;
            if (doorDue && was == withWho && followDoor != null) return;
            doorDue = true; doorSince = Time.time;
            followDoor = DoorFor(with);
        }

        // the door they used: the one nearest to where they were last seen on his side
        private EntranceTeleport DoorFor(PlayerControllerB with)
        {
            Vector3 at;
            if (with != null && (isOutside ? lastOut : lastIn).TryGetValue(withWho, out at)) return DoorCrossing.Nearest(isOutside, at);
            EntranceTeleport near = DoorCrossing.Nearest(isOutside, transform.position);
            return isOutside ? SpiderHabits.PreferDoor(near) : near;
        }

        // Host, every frame, from AttackUpdate. True = going after them has dealt with this frame.
        private bool DoorUpdate()
        {
            DoorTick();
            // guarding a body he stays in with it; the ship's horn still calls him out (JumpingSpiderHorn.cs)
            if (Guarding) { doorDue = false; doorDiffers = -1f; return false; }
            if (!DoorBound || Saving || InFlight || mood == Mood.Landed) return false;   // (a leap, or helping someone, finishes first)
            if (DropForDoor()) return true;
            // someone drowning, carried off, dragged under or badly hurt on this side still gets him first
            if (LassoUpdate() || RescueUpdate() || DigUpdate() || MedicUpdate()) return true;
            if (QuakeUpdate() || MooseUpdate() || MineUpdate()) return true;
            CatchUp();
            return true;
        }

        // whatever else he was doing stops here. True = it takes a moment (he is leaping or fading back in).
        private bool DropForDoor()
        {
            const string why = "off after them";
            if (mood == Mood.Unhide) { HideUpdate(); return true; }
            if (mood == Mood.Hidden) { SetMood(Mood.Unhide); return true; }       // fades back in, not a pop
            if (ambush != Ambush.None)
            {
                Ambush was = ambush;
                ambush = Ambush.None; ambushed = null; victim = null; nextMove = 0f;
                if (was != Ambush.Walking) { AmbushHopDown(); return true; }
            }
            if (onRoof) { RoofDown(why); return true; }
            if (mood == Mood.Perch) { ComeDown(why); onHull = hullHas = shelterHas = shelterIn = false; return true; }
            if (fetchStep != FetchStep.None || SpiderFetch.Carrying(this)) FetchStop(why, true);
            TripStop(why);
            if (mood == Mood.Calm || CutOffAiming) return false;   // (a crouch to leap off a cut-off patch finishes first)
            helping = false; hopping = false; pouncing = false; prey = null; dancer = null; jamBox = null;
            victim = null; watching = null; looking = null; fleeUntil = 0f;
            SetMood(Mood.Calm);
            shelterHas = hullHas = onHull = shelterIn = false;
            return false;
        }

        // the walk has taken too long (too far back, or no way to the door on the nav mesh): he is put through it
        private void CatchUp()
        {
            float waited = Time.time - doorSince;
            if (waited < DoorCatchUp || followDoor == null) return;
            if (waited < DoorMost)
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (Living(p) && p.isInsideFactory != isOutside && Vector3.Distance(p.transform.position, transform.position) < DoorSeen) return;
            Plugin.Dbg("Jumping Spider: [FOLLOWIN] " + waited.ToString("0") + " s and not through, he catches up.");
            if (!FollowCross(followDoor)) doorRetry = doorSince = Time.time + 20f;    // (no way through: he gets on with things and tries again)
        }
    }
}
