// The bunker spider picks its bite by how many crew are near it (setting [Venom] VenomByCrew, on by default): alone = venom,
// two = a coin toss, three or more = an ordinary damage bite. The bitten player's game picks, because that is where the bite
// happens; a damage bite is then marked for every other game the same way a spent spider's bite is (SpiderVenomStore).
// What the spider does about the others after a venom bite: CrewFollowUp.cs.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class CrewBite
    {
        // The same spiders as venom build-up: not the tarantula, the trapdoor spider, spiderlings or another mod's spiders.
        internal static bool Applies(SandSpiderAI s)
        {
            return s != null && Plugin.VenomByCrew.Value && !PlainSpider.Is(s) && !Spiderling.Is(s) && !TarantulaSpider.Is(s) && !Trapdoor.Applies(s);
        }

        // Living, unwrapped players within VenomCrewMeters of the spider. The victim is always one of them.
        private static int Near(SandSpiderAI s, PlayerControllerB victim)
        {
            float range = Plugin.VenomCrewMeters.Value;
            int near = 1;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || p == victim || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                if (Vector3.Distance(p.transform.position, s.transform.position) <= range) near++;
            }
            return near;
        }

        // Rolled once for each bite that gets through. True = this one is a damage bite.
        internal static bool PicksDamage(SandSpiderAI s, PlayerControllerB victim)
        {
            if (!Applies(s)) return false;
            int near = Near(s, victim);
            int chance;
            if (near <= 1) chance = Plugin.VenomChanceAlone.Value;
            else if (near == 2) chance = Plugin.VenomChanceTwo.Value;
            else chance = Plugin.VenomChanceMore.Value;
            bool damage = Random.Range(0, 100) >= chance;
            string outcome;
            if (damage) outcome = "damage bite.";
            else if (SpiderVenomStore.Spent(s)) outcome = "venom picked, but it is empty: spent bite.";
            else outcome = "venom bite.";
            Plugin.Log.LogInfo("[HTD-CREWBITE] " + near + " crew near, venom chance " + chance + "%: " + outcome);
            return damage;
        }
    }
}
