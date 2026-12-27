// The named jumper waits beside a crewmate it has learned throws the fetch toy (SpiderHabits, JumpingSpiderHabits.cs): once that
// person is holding the toy outdoors, it trots over and sits close by, watching them, until they put it away, go inside, or a
// throw starts the fetch itself (JumpingSpiderFetch.cs). Host only, like all the AI. Log tag: [HABITS].
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        private const float WaitNear = 2.2f, WaitSeeRange = 40f, WaitMaxSeconds = 120f, WaitPutAwaySeconds = 8f;
        private PlayerControllerB waitFor;
        private FetchToyItem waitToy;   // the toy waitFor was last seen holding, so WaitInterval need not search the scene every tick
        private float waitStarted, waitSawToyAt, nextWaitLook;

        // host, while calm: is there somebody holding the toy that this one has learned throws it?
        private bool LookForThrower()
        {
            if (Time.time < nextWaitLook || LightGameOn) return false;
            nextWaitLook = Time.time + 1f;
            StartOfRound s = StartOfRound.Instance;
            if (waitFor != null || !SpiderHabits.Active || !SpiderPet.Is(this) || Recalled || stowed || Guarding || stunNormalizedTimer > 0f || !isOutside
                || fetchStep != FetchStep.None || followStep != FollowStep.None || !s.shipHasLanded || s.shipIsLeaving) return false;
            PlayerControllerB p = Thrower(transform.position);
            if (p == null) return false;
            waitFor = p; waitStarted = waitSawToyAt = Time.time; watching = null;
            Plugin.Dbg("Jumping Spider: [HABITS] " + SpiderPet.Name + " goes to wait beside " + p.playerUsername + ", who is holding the toy.");
            return true;
        }

        // the nearest crewmate outdoors, within range, holding the fetch toy, who has thrown it often enough for it to know
        private static PlayerControllerB Thrower(Vector3 from)
        {
            PlayerControllerB nearest = null;
            float nearestDistance = WaitSeeRange;
            foreach (FetchToyItem toy in Object.FindObjectsOfType<FetchToyItem>())
            {
                if (toy == null || !toy.isHeld || toy.isPocketed) continue;
                PlayerControllerB p = toy.playerHeldBy;
                if (p == null || p.isPlayerDead || p.isInsideFactory || p.isInHangarShipRoom) continue;
                float distance = Vector3.Distance(p.transform.position, from);
                if (distance >= nearestDistance || SpiderHabits.Share(p, SpiderHabits.Fetch) <= 0f) continue;
                nearest = p;
                nearestDistance = distance;
            }
            return nearest;
        }

        // host, from the AI interval: the walk over, then sitting by them
        private bool WaitInterval()
        {
            if (waitFor == null) return false;
            StartOfRound s = StartOfRound.Instance;
            if (WaitForHoldsToy()) waitSawToyAt = Time.time;
            string why = null;
            if (mood != Mood.Calm || fetchStep != FetchStep.None || Recalled || stowed || stunNormalizedTimer > 0f) why = "something else took it over";
            else if (waitFor.isPlayerDead || waitFor.isInsideFactory || waitFor.isInHangarShipRoom || s.shipIsLeaving) why = "they went in";
            else if (Time.time - waitSawToyAt > WaitPutAwaySeconds) why = "the toy was put away";
            else if (Time.time - waitStarted > WaitMaxSeconds) why = "it has waited long enough";
            if (why != null)
            {
                Plugin.Dbg("Jumping Spider: [HABITS] stops waiting beside " + waitFor.playerUsername + " (" + why + ").");
                waitFor = null;
                return false;
            }
            watching = waitFor;
            float far = Vector3.Distance(transform.position, waitFor.transform.position);
            if (far > WaitNear) FollowWalk(waitFor.transform.position, far > 10f ? 6f : 3.6f);
            else FollowHold();
            base.DoAIInterval();
            return true;
        }

        // checks the remembered toy first; searches the scene only when waitFor is not holding that one
        private bool WaitForHoldsToy()
        {
            if (HeldByWaitFor(waitToy)) return true;
            waitToy = null;
            foreach (FetchToyItem toy in Object.FindObjectsOfType<FetchToyItem>())
                if (HeldByWaitFor(toy)) { waitToy = toy; return true; }
            return false;
        }

        private bool HeldByWaitFor(FetchToyItem toy) { return toy != null && toy.isHeld && !toy.isPocketed && toy.playerHeldBy == waitFor; }
    }
}
