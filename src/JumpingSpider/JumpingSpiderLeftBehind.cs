// The named jumper left behind: the ship goes while it is still in the facility. It stays the crew's spider (no other can stow away or
// take the name meanwhile) and waits on that moon. When the crew lands there again it is at the main entrance, furious with all of them
// (a grudge against everyone, JumpingSpiderGrudge.cs), and only treats win it round. It craves one kind at a time, picked at random, which counts double. Kept with the save; lost if the crew is fired.
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderLeftBehind
    {
        internal static string Moon = "";          // host: the moon it waits on ("" = it is not waiting)
        internal static int Treats;                // host: treats given since it came back angry
        internal static string Craving = "";       // host: the kind it is after just now
        internal static readonly string[] Kinds = { "snare flea", "tulip snake", "manticoil" };

        internal static bool Waiting { get { return SpiderPet.Named && Moon.Length > 0; } }

        private static int Wanted { get { return SpiderGrudge.TreatsWanted != null ? SpiderGrudge.TreatsWanted.Value : 5; } }

        internal static void Clear() { Moon = Craving = ""; Treats = 0; }

        private static void Crave() { Craving = Kinds[UnityEngine.Random.Range(0, Kinds.Length)]; }

        // host, as the ship leaves with it still inside
        internal static void Leave()
        {
            StartOfRound s = StartOfRound.Instance;
            if (!Net.IsHost || s == null || s.currentLevel == null) return;
            Moon = s.currentLevel.PlanetName;
            string news = SpiderPet.Name + " was left behind on " + Moon + ".";
            Net.Chat(news);
            Plugin.Dbg("Jumping Spider: " + news);
            SpiderPet.Boarded();                   // no creature carries the name now
        }

        // host, every frame: back on that moon, there it is
        internal static void Tick(StartOfRound s)
        {
            if (!Waiting || !s.shipHasLanded || s.shipIsLeaving || s.inShipPhase || s.currentLevel == null || s.currentLevel.PlanetName != Moon) return;
            JumpingSpiderAI spider = JumpingSpiderEntity.SpawnArrival(JumpingSpiderAI.OutsideMainEntrance(), 0f);
            if (spider == null) return;
            Clear();
            if (Wanted > 0) { SpiderGrudge.Everyone(true); Crave(); }
            SpiderPet.Adopt(spider);
            Net.Chat(SpiderPet.Name + " has been waiting." + (Wanted > 0 ? " " + SpiderPet.Name + " is furious, and wants a " + Craving + "." : ""));
        }

        // host: a treat (a gift of prey, one of Kinds). The kind it craves counts double. True if it was one it needed.
        internal static bool Treat(string prey)
        {
            if (!Net.IsHost || !SpiderGrudge.Furious) return false;
            bool craved = prey == Craving;
            Treats += craved ? 2 : 1;
            if (Treats < Wanted)
            {
                Crave();
                Net.Chat(SpiderPet.Name + (craved ? " wanted just that" : " takes it") + ", still cross (" + Treats + " of " + Wanted + "). Now it wants a " + Craving + ".");
                return true;
            }
            Treats = 0; Craving = "";
            SpiderGrudge.Everyone(false);
            Net.Chat(SpiderPet.Name + " forgives you all.");
            return true;
        }
    }
}
