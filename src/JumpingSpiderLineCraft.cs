// How strong Bob's safety line is (JumpingSpiderSafetyLine.cs): it grows with practice. Militus, 26 Dec 2026.
// A new pet weaves three strands; with practice four, then five, and never more. Every strand holds the same share, a third of
// SafetyLineMaxLb (60 lb as shipped: 60, 80, then 100 lb), so a full haul of loot still snaps his best line.
// Practice = people he got out. A pit save that brought them back up counts the most; a lasso rescue from water
// (JumpingSpiderLasso.cs) counts a little, and water alone never teaches the fifth strand.
// Only the host counts. The host's numbers go out with every catch (SafetyLine.Tell), so every game draws the same strands whenever
// it joined. Kept with the rest of what he has learnt, as rows of his school's save (JumpingSpiderSchool.cs Blob): a save from
// before this has no rows and starts at three, and a new pet starts from scratch (SpiderSchool.Reset).
// Nothing is said and nothing is on the BOB page: the crew sees it in the line. Log tag: [HTD-LINELEARN].
using System;
using System.Text;

namespace SpiderCocoon
{
    internal static class LineCraft
    {
        internal const int BaseStrands = 3, MostStrands = 5;

        // tuning, live with the kit
        internal static int PitWorth = 3;                   // one pit save teaches as much as this many water rescues
        internal static int WaterMost = 6;                  // water rescues that teach anything (enough for the fourth strand, never the fifth)
        internal static int FourthAt = 6, FifthAt = 15;     // practice for the fourth and the fifth strand (two pit saves, five pit saves)

        private const string KeyPit = "linepit", KeyWater = "linewater";
        private const int MostKept = 999;
        private static int pitSaves, waterRescues;

        internal static int PracticeFor(int pits, int waters) { return Math.Max(0, pits) * PitWorth + Math.Min(Math.Max(0, waters), WaterMost); }
        internal static int StrandsFor(int practice)
        {
            if (practice >= FifthAt) return MostStrands;
            if (practice >= FourthAt) return BaseStrands + 1;
            return BaseStrands;
        }
        internal static int LimitFor(int baseLb, int strands) { return baseLb * strands / BaseStrands; }

        internal static int Practice { get { return PracticeFor(pitSaves, waterRescues); } }
        internal static int Strands { get { return StrandsFor(Practice); } }
        internal static int LimitLb(int baseLb) { return LimitFor(baseLb, Strands); }

        // host: he got someone out. pit = hauled back up on the safety line; otherwise pulled out of water on the lasso.
        internal static void Practised(bool pit)
        {
            if (!Net.IsHost || !SpiderPet.Named) return;
            int before = Strands;
            if (pit) pitSaves = Math.Min(MostKept, pitSaves + 1);
            else waterRescues = Math.Min(MostKept, waterRescues + 1);
            Plugin.Dbg("[HTD-LINELEARN] " + (pit ? "a pit save" : "a water rescue") + ": " + Say() + (Strands > before ? " (one more strand from now on)" : "") + ".");
        }

        internal static string Say()
        {
            return "pit saves " + pitSaves + ", water rescues " + waterRescues + " (" + Math.Min(waterRescues, WaterMost) + " count), practice " + Practice
                + ", strands " + Strands;
        }

        // ---- the save: two rows among his school's (JumpingSpiderSchool.cs Blob / FromBlob / Reset) ----
        internal static void Save(StringBuilder b)
        {
            b.Append(KeyPit).Append('\t').Append(pitSaves).Append('\n');
            b.Append(KeyWater).Append('\t').Append(waterRescues).Append('\n');
        }

        internal static bool Load(string key, int n)
        {
            if (key == KeyPit) pitSaves = Math.Min(MostKept, Math.Max(0, n));
            else if (key == KeyWater) waterRescues = Math.Min(MostKept, Math.Max(0, n));
            else return false;
            return true;
        }

        internal static void Clear() { pitSaves = waterRescues = 0; }
    }
}
