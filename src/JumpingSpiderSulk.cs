// Bob sulks when he is kept aboard (Trello "Bob sulks when left aboard for moons"): only landings where he wanted to go out but
// could not count (a storm, a meteor shower or a tornado outside, or he could not get off). After PetSulkAfterMoons of them in a
// row he sulks like a grudge holder does (drooped at his spot, no greeting, dancing or roaming; JumpingSpiderStowaway.Sulking) until
// he gets out on a moon or someone gives him a treat. The sulk is the "~sulk" entry in the grudge list (JumpingSpiderGrudge.cs), so
// it is saved and sent to joiners with the grudges; the count is saved as a "sulk<TAB>n" line in the favourite's blob.
using System.Text;
using BepInEx.Configuration;

namespace SpiderCocoon
{
    internal static class SpiderSulk
    {
        internal static ConfigEntry<int> AfterMoons;
        internal static int Held;            // host: landings in a row where he wanted out and could not
        private static bool wanted;          // host: he wants out this landing and has not got out yet

        internal static void Bind(ConfigFile c)
        {
            AfterMoons = c.BindDoc("Jumping", "PetSulkAfterMoons", 3,
                "If the named jumping spider wants to go out but is kept aboard (a storm, meteor shower or tornado outside) for this many moons in a row, it sulks: drooped at its spot, no greeting or dancing, until it gets out on a moon or you give it a treat (0 = it never sulks this way).");
        }

        private static bool Enabled { get { return Net.IsHost && SpiderPet.Named && AfterMoons != null && AfterMoons.Value > 0; } }

        // host, every tick while he is held aboard this landing
        internal static void Wanted() { if (Enabled) wanted = true; }

        // host: he is on the moon at last
        internal static void GotOut()
        {
            if (!Net.IsHost) return;
            wanted = false;
            bool was = SpiderGrudge.Sulky;
            if (Held == 0 && !was) return;
            Held = 0; SpiderGrudge.Sulk(false);
            if (was && SpiderPet.Named) Net.Chat(SpiderPet.Name + " bounds out of the ship and perks right up.");
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " got out, the sulk count is back to 0.");
        }

        // host: the ship is taking off and he never got out this landing
        internal static void Missed()
        {
            if (!wanted) return;
            wanted = false;
            if (!Enabled) return;
            Held++;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " wanted out but stayed aboard (" + Held + " of " + AfterMoons.Value + ").");
            if (Held >= AfterMoons.Value && !SpiderGrudge.Sulky)
            {
                SpiderGrudge.Sulk(true);
                Net.Chat(SpiderPet.Name + " has been kept in too long and sulks.");
            }
        }

        // host: a treat (or anything else that cheers him)
        internal static void Cheer()
        {
            if (!Net.IsHost || !SpiderGrudge.Sulky) return;
            Held = 0; SpiderGrudge.Sulk(false);
            if (SpiderPet.Named) Net.Chat(SpiderPet.Name + " cheers up.");
        }

        internal static void Clear() { Held = 0; wanted = false; }

        internal static void Save(StringBuilder b) { if (Held > 0) b.Append("sulk\t").Append(Held).Append('\n'); }
        internal static bool Load(string[] w)
        {
            if (w.Length != 2 || w[0] != "sulk") return false;
            int n; if (int.TryParse(w[1], out n) && n > 0) Held = n;
            return true;
        }
    }
}
