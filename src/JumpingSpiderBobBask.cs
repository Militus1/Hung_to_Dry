// Basking (Militus, 26 Dec 2026): now and then he curls up against the apparatus by his home, in his nap pose. One more trip kind, so
// every game gets it with the rest of his movement. He is up at once if it is picked up or moved, or anything else wants him. The host
// decides. To take it out: this file, and in JumpingSpiderStowaway.cs the BaskTick line, RoamBask and Basks (and Basks in JumpingSpiderWarn.cs). Log tag: [HTD-BOBHEAT].
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Stowaway
    {
        private const byte RoamBask = 18;                  // (16 and 17 are the haul, JumpingSpiderBobHeat.cs)
        internal static float BaskMin = 30f, BaskMax = 90f;              // s curled up
        internal static float BaskGapMin = 180f, BaskGapMax = 420f;      // s from one to the next
        private const float BaskFirstMin = 30f, BaskFirstMax = 90f;
        private const float BaskBy = 2.3f;                 // only one this near his home
        private const float BaskOut = 0.5f;                // m from the middle of it to the middle of him

        private static StartOfRound basksFor;
        private static float nextBask, baskCheckAt, baskedUntil;
        private static LungProp basked;                    // host: the one he is at
        private static Vector3 baskedAt;                   // ship's own: where it was when he set off

        private static bool Basks { get { return state == State.Roam && roamKind == RoamBask; } }

        // host, every tick
        private static void BaskTick()
        {
            if (!Net.IsHost) return;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || Ship == null) return;
            if (s != basksFor) { basksFor = s; basked = null; nextBask = Time.time + Random.Range(BaskFirstMin, BaskFirstMax); }
            if ((object)basked != null) { Bask(s); return; }
            if (Time.time < baskCheckAt) return;
            baskCheckAt = Time.time + 1f;
            if (Time.time < nextBask || !DragsApparatus.Value || !SpiderHammock.Finished || !NapFree(s)) return;
            if (!StartBask(s)) nextBask = Time.time + 30f;
        }

        private static bool StartBask(StartOfRound s)
        {
            Vector3 corner = Ship.TransformPoint(Corner());
            Vector3 home = SpiderHammock.Den ? corner : Ship.TransformPoint(SpiderHammock.Foot);
            if (Mathf.Abs(home.y - corner.y) > 0.5f) return false;
            foreach (LungProp l in Object.FindObjectsOfType<LungProp>())
            {
                if (!Loose(s, l) || l.transform.position.y - corner.y > l.itemProperties.verticalOffset + 0.3f) continue;
                Vector3 at = l.transform.position;
                at.y = corner.y;
                if (FlatFar(at, home) > BaskBy) continue;
                // round it, from the side his home is on
                Vector3 toward = home - at; toward.y = 0f;
                toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
                for (int turn = 0; turn < 8; turn++)
                {
                    Vector3 out_ = Quaternion.Euler(0f, turn * 45f, 0f) * toward, spot = at + out_ * BaskOut;
                    if (!FloorAlike(spot) || Physics.CheckSphere(spot + Vector3.up * 0.3f, 0.2f, Mask, QueryTriggerInteraction.Ignore) || !ShipWalk.Reaches(corner, spot)) continue;
                    float stay = Random.Range(BaskMin, BaskMax);
                    basked = l; baskedAt = Ship.InverseTransformPoint(l.transform.position);
                    roamKind = RoamBask; roamWho = NoRider; greet = false;
                    // (the still leg faces along its side, so he lies against it)
                    SetPath(State.Roam, new[] { corner, spot, spot + Vector3.Cross(Vector3.up, out_) * 0.01f, corner }, new[] { 0f, -(stay + 10f), 0f });
                    baskedUntil = Time.time + UntilStand() + stay;
                    nextBask = Time.time + Random.Range(BaskGapMin, BaskGapMax);
                    Plugin.Log.LogInfo("[HTD-BOBHEAT] off to bask against the apparatus for " + stay.ToString("0") + " s.");
                    return true;
                }
            }
            return false;
        }

        private static void Bask(StartOfRound s)
        {
            string why = null;
            if (!Basks) why = "something else came up";
            else if (basked == null || Held(basked) || (Ship.InverseTransformPoint(basked.transform.position) - baskedAt).sqrMagnitude > 0.02f) why = "the apparatus was moved";
            else if (s.shipIsLeaving) why = "the ship is leaving";
            else if (!DragsApparatus.Value) why = "switched off";
            else if (Sulking || dance != SpiderDancing.None || warnId != 0UL || hornStayUntil > 0f || MonsterAboard()) why = "trouble";
            else if (Time.time >= baskedUntil) why = "warm enough";
            if (why == null) return;
            basked = null;
            Plugin.Log.LogInfo("[HTD-BOBHEAT] up from basking: " + why + ".");
            if (!Basks || prop == null) return;
            roamKind = RoamLook;
            SetPath(State.Roam, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
        }
    }
}
