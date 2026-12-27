// The named spider's catches: now and then, when not very hungry, it keeps one instead of eating it where it caught it. It carries the
// body home to its store (JumpingSpiderGift.cs: wrapped, and eaten later), or to its favourite's feet, where it waits to see what they
// make of it (a pet there counts as praise). Carried by the fetch steps (JumpingSpiderFetch.cs), so whatever stops a fetch stops this
// too. The host decides everything.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.CatchChance 1'
        internal static float CatchChance = 0.35f, CatchHungerMax = 75f, FeetChance = 0.4f, FeetRange = 30f;
        internal static float CatchHold = 2.5f, ShownSeconds = 6f, PetReach = 3f;
        private const float BodySettles = 0.7f;     // the new body gets this long before it is picked up (its own Start runs first)

        private bool keepCatch, catchRun;           // this catch is for keeping; a kept one is being carried
        private GrabbableObject catchBody;
        private float catchBodyAt, keptAt;          // keptAt: when the meal it is holding on to began

        // at the catch: does it keep this one?
        private bool KeepsThis(EnemyAI caughtOne)
        {
            StartOfRound s = StartOfRound.Instance;
            return SpiderPet.Is(this) && SpiderGift.CanKeep(caughtOne) && s != null && s.shipHasLanded && !s.shipIsLeaving && !Recalled && isOutside
                && (!Plugin.JumpingSpiderHunger.Value || hunger < CatchHungerMax)
                && fetchStep == FetchStep.None && !SpiderFetch.Carrying(this) && !Stowaway.Taken && !StowWeather.Seeks(this)
                && Stowaway.DoorsOpen && Stowaway.HomeSpot() != Vector3.zero && Stowaway.StoreRoom()
                && Random.value < CatchChance;
        }

        // from EatUpdate: it holds the catch a moment, then there is a body to carry and it sets off
        private void CatchUpdate()
        {
            if (Time.time - moodAt < eatFor) return;
            if (catchBody == null)
            {
                if (prey != null) catchBody = SpiderGift.CatchBody(prey, transform.position + transform.forward * 0.6f + Vector3.up * 0.3f);
                catchBodyAt = Time.time;
                if (catchBody != null) SpiderGift.PutBy(catchBody);      // (broken off before he picks it up, it is still no gift)
                else { keepCatch = false; Plugin.Log.LogWarning("[HTD-CATCH] no body for the catch, so nothing is carried."); }
                return;
            }
            if (Time.time - catchBodyAt < BodySettles) return;
            GrabbableObject body = catchBody;
            keepCatch = false; catchBody = null; prey = null; nextMove = 0f;
            huntAt = Time.time + Random.Range(HuntRestMin, HuntRestMax);      // (it has not eaten: without a rest it would hunt at once)
            SetMood(Mood.Calm);
            if (body.isHeld || body.isPocketed || body.isHeldByEnemy) return;  // somebody was quicker
            SpiderFetch.Take(this, body);
            catchRun = true; fetchItem = body; fetchFor = ShowTo();
            fetchStep = FetchStep.Home; fetchSince = Time.time; nextHop = Time.time + 999f;
            Plugin.Dbg("[HTD-CATCH] " + SpiderPet.Name + " takes the " + body.itemProperties.itemName
                + (fetchFor != null ? " to " + fetchFor.playerUsername + "." : " home."));
        }

        // sometimes its favourite, if they are out here and near; else null (home)
        private PlayerControllerB ShowTo()
        {
            PlayerControllerB p = SpiderFavourite.Player;
            if (p == null || !CanBeShown(p) || Vector3.Distance(transform.position, p.transform.position) > FeetRange) return null;
            return Random.value < FeetChance ? p : null;
        }

        private static bool CanBeShown(PlayerControllerB p) { return p.isPlayerControlled && !p.isPlayerDead && !p.isInsideFactory && !Cocoon.IsCocooned(p); }

        // from ToyReturn, at the favourite's feet: down it goes, and it waits
        private void ShowCatch()
        {
            SpiderFetch.SetDown(transform.position + transform.forward * 0.55f);
            fetchStep = FetchStep.Show; fetchSince = Time.time;
            Plugin.Dbg("[HTD-CATCH] " + SpiderPet.Name + " leaves it at " + fetchFor.playerUsername + "'s feet and waits.");
        }

        private bool ShowUpdate()
        {
            if (fetchFor != null && CanBeShown(fetchFor) && !StartOfRound.Instance.shipIsLeaving && Time.time - fetchSince < ShownSeconds) return true;
            FetchStop("done showing it", false);
            return false;
        }

        // host: the named one, waiting by what it left at someone's feet, near enough to 'at' to be petted (or null)
        internal static JumpingSpiderAI ShowingNear(Vector3 at)
        {
            foreach (JumpingSpiderAI a in All.Values)
                if (a != null && !a.isEnemyDead && a.fetchStep == FetchStep.Show && SpiderPet.Is(a) && Vector3.Distance(at, a.transform.position) < PetReach) return a;
            return null;
        }

        internal void CatchPraised() { FetchStop("praised", false); }
    }
}
