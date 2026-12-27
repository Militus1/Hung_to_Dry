// Bob watches the ship's radar (Militus, 25 Dec 2026). While he is aboard on a moon and somebody is out, he now and then goes and sits
// where he can see the monitor. A crewmate dying while he watches makes him jump back and sit drooped for a while.
// The host decides. Both are ship-roam trips of their own kind, so every game gets the way and the pauses from the stowaway message.
// Log tag: [BOBRADAR].
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderRadarWatch
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetWatchesRadar", true,
                "Aboard the ship while somebody is out, the named jumping spider goes and watches the radar monitor, and is startled and downcast if a crewmate dies while it is watching.");
        }
    }

    internal static partial class Stowaway
    {
        // trip kinds (13, 14: clear of the other roam kinds)
        private const byte RoamRadar = 13, RoamRadarLost = 14;
        internal static float RadarOut = 1.8f;                                   // how far out from the screen he sits
        internal static float RadarStayMin = 40f, RadarStayMax = 90f, RadarRestMin = 15f, RadarRestMax = 30f;
        internal static float RadarHopBack = 0.45f, RadarDroopFor = 12f;
        private static float radarNext, radarRest;
        private static bool radarHome;                                           // sent home early
        private static ulong radarAlive;                                         // who was alive at the last tick (by player slot)

        private static bool RadarScreen(out Vector3 at)
        {
            at = Vector3.zero;
            ManualCameraRenderer m = StartOfRound.Instance != null ? StartOfRound.Instance.mapScreen : null;
            if (m == null || m.mesh == null) return false;
            // the monitor wall is one mesh; the radar is the part wearing the material the game switches
            MeshFilter f = m.mesh.GetComponent<MeshFilter>();
            Mesh shared = f != null ? f.sharedMesh : null;
            at = shared != null && m.materialIndex >= 0 && m.materialIndex < shared.subMeshCount
                ? m.mesh.transform.TransformPoint(shared.GetSubMesh(m.materialIndex).bounds.center)
                : m.mesh.bounds.center;
            return true;
        }

        // the floor spot in front of the screen, towards the middle of the ship
        private static bool RadarSpot(out Vector3 spot)
        {
            spot = Vector3.zero;
            Vector3 screen;
            if (!RadarScreen(out screen)) return false;
            Vector3 from = Ship.InverseTransformPoint(screen);
            Vector3 into = Ship.InverseTransformPoint(StartOfRound.Instance.middleOfShipNode.position) - from; into.y = 0f;
            if (into.sqrMagnitude < 0.01f) return false;
            Vector3 at = from + into.normalized * RadarOut; at.y = SpotY;
            spot = FloorAt(Ship.TransformPoint(at));
            return true;
        }

        private static bool OnRadarTrip { get { return state == State.Roam && (roamKind == RoamRadar || roamKind == RoamRadarLost); } }

        // host, every tick
        private static void RadarWatchTick(StartOfRound s)
        {
            ulong alive = 0; bool out_ = false;
            for (int i = 0; i < s.allPlayerScripts.Length && i < 64; i++)
            {
                PlayerControllerB p = s.allPlayerScripts[i];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                alive |= 1UL << i;
                if (!p.isInHangarShipRoom) out_ = true;
            }
            bool died = false;
            for (int i = 0; i < s.allPlayerScripts.Length && i < 64; i++)
                if ((radarAlive & (1UL << i)) != 0 && s.allPlayerScripts[i] != null && s.allPlayerScripts[i].isPlayerDead) died = true;
            radarAlive = alive;

            bool may = SpiderRadarWatch.On != null && SpiderRadarWatch.On.Value && SpiderPet.Named && !hidden && !Sulking && prop != null && Ship != null
                && dance == SpiderDancing.None && fetchDone == null && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase;

            if (OnRadarTrip)
            {
                radarNext = Time.time + radarRest;                                   // (the rest counts from when he is back)
                if (roamKind != RoamRadar) return;
                float into; int leg = Time.time - since < WayTime() ? LegAt(Time.time - since, out into) : -1;
                bool sitting = leg >= 0 && arcs[leg] < 0f && !AtDenMouth(pts[leg]);
                if (died && sitting && may) RadarStartle();
                else if (!radarHome && (!may || !out_) && dance != SpiderDancing.Threat)   // (rearing at something aboard: it stays to finish)
                {
                    radarHome = true;
                    SetPath(State.Roam, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
                    Plugin.Dbg("Jumping Spider: [BOBRADAR] stops watching (" + (out_ ? "something else to do" : "everybody is in") + ").");
                }
                return;
            }
            if (state != State.Aboard) { radarNext = Mathf.Max(radarNext, Time.time + 3f); return; }
            if (!may || !out_ || warnId != 0UL || Time.time < radarNext) return;
            Vector3 spot;
            if (!RadarSpot(out spot)) return;
            float stay = Random.Range(RadarStayMin, RadarStayMax);
            Vector3 corner = Ship.TransformPoint(Corner());
            roamKind = RoamRadar; roamWho = NoRider; greet = false;
            radarHome = false; radarRest = Random.Range(RadarRestMin, RadarRestMax);
            SetPath(State.Roam, new[] { corner, spot, spot + Ship.up * 0.001f, corner }, new[] { 0f, -stay, 0f });
            Plugin.Dbg("Jumping Spider: [BOBRADAR] goes to watch the radar for " + stay.ToString("0") + " s, at " + Ship.InverseTransformPoint(spot).ToString("F2") + " (ship), " + pts.Length + " points.");
        }

        // host: a dot went out: a jump back from the screen, then low and still, then home
        private static void RadarStartle()
        {
            Vector3 screen;
            if (!RadarScreen(out screen)) return;
            Vector3 here = prop.transform.position, away = here - screen; away.y = 0f;
            Vector3 back = FloorAt(here + away.normalized * RadarHopBack);
            roamKind = RoamRadarLost; roamWho = NoRider; greet = false;
            SetPath(State.Roam, new[] { here, back, back + Ship.up * 0.001f, Ship.TransformPoint(Corner()) }, new[] { 0.3f, -RadarDroopFor, 0f });
            Plugin.Dbg("Jumping Spider: [BOBRADAR] a crewmate died while he watched.");
        }

        // every game: sitting at the screen, or jumping back from it, he faces it
        private static void RadarWatchLook(Transform ship, int leg, ref Vector3 look)
        {
            if (!OnRadarTrip || leg < 0 || AtDenMouth(pts[leg]) || (arcs[leg] >= 0f && !(roamKind == RoamRadarLost && arcs[leg] > 0f))) return;
            Vector3 screen;
            if (RadarScreen(out screen)) look = ship.InverseTransformPoint(screen) - prop.transform.localPosition;
        }

        // every game
        private static bool RadarDroop(int leg) { return state == State.Roam && roamKind == RoamRadarLost && leg >= 0 && arcs[leg] < 0f && !AtDenMouth(pts[leg]); }
    }
}
