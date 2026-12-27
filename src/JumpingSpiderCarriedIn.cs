using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // The named one, aboard with the day still young (carried home on a head, or in by himself: the doors, a storm, a lost rider): he goes out
    // again. Without this he stays until the next moon, since only a take-off marks him as having somewhere to get out at (Board sets
    // flown false, Tick needs it true). Host only. Log tag: [BOBCARRIED].
    internal static partial class Stowaway
    {
        internal static float CarriedStayMin = 5f, CarriedStayMax = 60f;   // s aboard after a ride: at least, and at most while his carrier stays in
        internal static float HopInStay = 90f;                              // s aboard after coming in by himself
        private const float CarriedLateHour = 18f;                          // from 6 PM on the ship's clock he stays in

        private static bool goingOut, setOff;                              // setOff: on his way to the doors, not out yet
        private static PlayerControllerB carriedBy;                         // null: he came in by himself
        private static float cameInAt;

        private static void CameIn(PlayerControllerB by) { goingOut = true; setOff = false; carriedBy = by; cameInAt = Time.time; }

        private static void CarriedTick(StartOfRound s)
        {
            if (!goingOut) return;
            TimeOfDay t = TimeOfDay.Instance;
            bool late = t != null && t.normalizedTimeOfDay * t.numberOfHours + 6f >= CarriedLateHour;
            // nothing left to do: he is out or gone, the ship has flown or is leaving, or a horn recall is running
            if (state == State.None || state == State.Leaving || s == null || !s.shipHasLanded || s.shipIsLeaving || s.inShipPhase || hornStayUntil > 0f) { goingOut = false; return; }
            // the horn while he waits: from here it is an ordinary horn recall (HornTick)
            if (SpiderHorn.On != null && SpiderHorn.On.Value && SpiderHorn.Sounding) { goingOut = false; hornStayUntil = Time.time + HornStay; return; }
            bool hiding = StowWeather.Flooded || StowWeather.Eclipsed;
            if (setOff)
            {
                // still aboard, the doors may be shut a while: late, flood and eclipse call it off (storm, horn and take-off are seen to already)
                if (!late && !hiding) return;
                setOff = false; flown = false; openSince = 0f;
                if (state == State.ToDoor && prop != null) SetPath(State.Entering, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
                Plugin.Dbg("Jumping Spider: [BOBCARRIED] " + (late ? "too late in the day" : StowWeather.Why) + ", stays in.");
            }
            if (late || flown) { goingOut = false; return; }
            if (hiding || StowWeather.Hazard) return;                            // what he hid from: waits for it to pass
            float waited = Time.time - cameInAt;
            if (carriedBy == null ? waited < HopInStay : waited < CarriedStayMin || (IsAboard(carriedBy) && waited < CarriedStayMax)) return;
            setOff = true; flown = true; openSince = Time.time;
            Plugin.Dbg("Jumping Spider: [BOBCARRIED] in with time left, off out again.");
        }
    }
}
