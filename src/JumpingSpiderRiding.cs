// The named jumper looking after the crew member it rides on. It stays on their head into the facility until they come back out, no
// snare flea can latch on to them, and a Bracken creeping up behind them is stared down from the helmet until it backs off. The host
// decides; the stare goes to the other games with the mood message, and each game swivels its own drawn spider (never the camera).
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        internal static float StareRange = 9f, StareSeconds = 3f, StareRest = 8f;   // a Bracken this close behind; stare this long; then not again for this long
        internal static float StareLift = 0.15f;       // swivelled round it sits this much higher, clear of the helmet (metres)
        private EnemyAI stareAt;                       // what it is staring down (null = nothing)
        private float stareUntil, stareLookAt;         // host
        private float stareW; private Vector3 stareDir;   // each game: how far it has swivelled (0-1), and which way
        private bool beamed; private float beamingAt = -99f;   // host: it stays on through a teleport; when they were last beaming
        private Vector3 beamSpot;
        private const float BeamSettle = 1.5f;

        // the named one stays on when its player goes into the facility (the others get off at the door)
        private bool StaysOnInside(PlayerControllerB p) { return p != null && p.isInsideFactory && SpiderPet.Is(this); }

        // host, from LatchUpdate, its player in the facility: nothing gets it off in there, and the ride's time stands still
        // (with a few seconds left over once they are out)
        private void InsideRide() { HoldOn(); leanSince = Time.time; }

        // host: nothing gets it off, and the ride's time stands still (with a few seconds left over afterwards)
        private void HoldOn()
        {
            moodAt += Time.deltaTime;
            latchLen = Mathf.Max(latchLen, Time.time - moodAt + 3f);
            dislodged = false;
        }

        // host: the ship teleporter moves the player with the named one on their head: it stays on, until they lean forward
        // (crouched), the ship leaves, or they walk out again (and the ride goes on)
        private void TrackBeam(PlayerControllerB p)
        {
            if (p.shipTeleporterId == 1 && SpiderPet.Is(this))           // 1 while they are being beamed up
            {
                if (!beamed) Plugin.Dbg("Jumping Spider: stays on " + p.playerUsername + " through the teleport.");
                beamed = true; beamingAt = Time.time;
            }
            if (!beamed) return;
            riderOutside = p.transform.position;                         // where it gets off if they die
            // position updates they sent before the jump may still be arriving: note where they are once those are through
            if (Time.time - beamingAt < BeamSettle) { beamSpot = p.serverPlayerPosition; return; }
            // Until another player moves, the host's "in the ship" flags for them can be the old ones, and their body drifts off the
            // pad (the game's teleport stores a world position where it later reads a ship-relative one): don't believe either yet
            bool unmoved = p != GameNetworkManager.Instance.localPlayerController && p.serverPlayerPosition == beamSpot;
            if (p.isInsideFactory || (!unmoved && !p.isInHangarShipRoom))
            {
                beamed = false;
            }
        }

        // host, riding: a Bracken sneaking up behind them? Turn on it, and it takes that as being looked at.
        private void WatchBack(PlayerControllerB p)
        {
            if (stareAt != null)
            {
                if (Time.time >= stareUntil || stareAt.isEnemyDead || (stareAt is PumaAI && !SpiderWarn.Stalks(stareAt, p, SpiderFavourite.Player))) { stareAt = null; SendMood(); }
                return;
            }
            if (Time.time < stareLookAt || !SpiderPet.Is(this)) return;
            stareLookAt = Time.time + 0.25f;
            PumaAI puma = SpiderWarn.Find(HeadOf(p) + Vector3.up * 0.3f, p, SpiderFavourite.Player);   // a feiopar stalking them (JumpingSpiderWarn.cs)
            if (puma != null)
            {
                stareAt = puma; stareUntil = Time.time + SpiderWarn.Most; stareLookAt = stareUntil + SpiderWarn.Rest;
                SendMood();
                Plugin.Dbg("[HTD-WARN] Jumping Spider: warns " + p.playerUsername + " of a feiopar stalking them or the favourite.");
                return;
            }
            if (WardLook(p)) return;                                                             // an orb weaver or ogre-faced spider near (JumpingSpiderWard.cs)
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                FlowermanAI b = e as FlowermanAI;
                if (b == null || b.isEnemyDead || b.currentBehaviourStateIndex != 0) continue;   // 0 = sneaking
                Vector3 to = b.transform.position - p.transform.position;
                if (Mathf.Abs(to.y) > 2.5f || to.magnitude > StareRange) continue;
                to.y = 0f;
                if (Vector3.Angle(p.transform.forward, to) < 100f) continue;                     // only from behind
                if (Physics.Linecast(HeadOf(p) + Vector3.up * 0.2f, b.transform.position + Vector3.up * 1.5f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                stareAt = b; stareUntil = Time.time + StareSeconds; stareLookAt = stareUntil + StareRest * SpiderManners.StareAgain;
                SpiderManners.Did("watch");
                b.SwitchToBehaviourState(1);                                                     // 1 = backing off
                SendMood();
                Plugin.Dbg("Jumping Spider: stares down a Bracken behind " + p.playerUsername + " (" + to.magnitude.ToString("0.0") + " m), which backs off.");
                return;
            }
        }

        // every game, from LatchDraw: swivel on the helmet towards what it stares at, and back
        private void Swivel(ref Vector3 at, ref Quaternion rot)
        {
            if (stareAt != null)
            {
                Vector3 d = stareAt.transform.position - at; d.y = 0f;
                if (d.sqrMagnitude > 0.04f) stareDir = d.normalized;
            }
            stareW = Mathf.MoveTowards(stareW, stareAt != null ? 1f : 0f, Time.deltaTime * 4f);
            if (stareW <= 0f || stareDir == Vector3.zero) return;
            float w = stareW * stareW * (3f - 2f * stareW);
            rot = Quaternion.Slerp(rot, Quaternion.LookRotation(stareDir, Vector3.up), w);
            at += Vector3.up * (StareLift * w);
        }

        // hopping up on to a head, or sitting on it
        internal bool GoingWithRider { get { return mood == Mood.Mount || mood == Mood.Latch; } }

        // the named one is on this player's head (every game knows: the mood and the pet are synced)
        internal static bool PetOn(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && !a.isEnemyDead && ((a.mood == Mood.Latch && a.victim == p) || (a.wardRider == p && Time.time < a.wardProtectUntil)) && SpiderPet.Is(a)) return true;   // (leapt off to ward a web spider off them: still theirs to protect)
            return false;
        }
    }

    // A jumper on a head opens no facility door: the door is the player's to open. The game (host only) opens one for any enemy
    // trigger that stays at it, and the rider's head carries the jumper's trigger right up to the panel.
    [HarmonyPatch(typeof(DoorLock), nameof(DoorLock.OnTriggerStay))]
    internal static class RidingJumperOpensNoDoorPatch
    {
        private static float nextLog;

        private static bool Prefix(DoorLock __instance, Collider other, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            if (other == null || !other.CompareTag("Enemy")) return true;
            EnemyAICollisionDetect hit = other.GetComponent<EnemyAICollisionDetect>();
            JumpingSpiderAI jumper = hit != null ? hit.mainScript as JumpingSpiderAI : null;
            if (jumper == null || !jumper.GoingWithRider) return true;
            if (!__instance.isDoorOpened && !__instance.isLocked && Time.time >= nextLog)
            {
                nextLog = Time.time + 2f;
                Plugin.Dbg("Jumping Spider: [HTD-RIDERDOOR] at a shut door on a head, it does not open it.");
            }
            return false;
        }
    }

    // a snare flea cannot latch on to a head Bob is sitting on (the game decides this in the game of the player it touches)
    [HarmonyPatch(typeof(CentipedeAI), nameof(CentipedeAI.OnCollideWithPlayer))]
    internal static class BobGuardsHeadPatch
    {
        private static bool Prefix(Collider other, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            PlayerControllerB p = other != null ? other.GetComponent<PlayerControllerB>() : null;
            return p == null || !JumpingSpiderAI.PetOn(p);
        }
    }
}
