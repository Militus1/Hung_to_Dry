// Utility-score picker for Bob's idle choices. Pure logic, no Unity types, so it can be tested outside the game.
//
// Before: a due hop ran a chain of independent rolls in a fixed order (cruiser, roof, chain, wall, climb), and fell through to the
// next roll when an attempt could not be done. This picker holds the same options in the same order, each with a score. Phase 1:
// a score is the old roll's chance, so the odds are exactly the old ones. Phase 2 (Adjust) makes the scores depend on the situation.
// How a pick works: option i is picked with weight p[i] * product of (1 - p[j]) for the options j before it, and "plain hop" with
// the weight left over. That is the distribution the old chain of rolls had. When the picked attempt fails, the options before it
// stay out (they already "missed") and the pick runs again over the ones after it.
using System;
using System.Text;

namespace SpiderCocoon
{
    internal static class IdlePicker
    {
        // scores: chance (0..1) that option i is tried, in priority order. attempt(i): true when option i went through.
        // Returns the index of the option that went, or -1 for the plain hop. 'trace' (optional) gets one line of what happened.
        internal static int Pick(string[] names, float[] scores, Func<int, bool> attempt, Func<float> rand, StringBuilder trace = null)
        {
            if (trace != null)
            {
                trace.Append("scores");
                for (int i = 0; i < names.Length; i++) trace.Append(' ').Append(names[i]).Append('=').Append(Clamp(scores[i]).ToString("0.00"));
            }
            int from = 0;
            while (from < names.Length)
            {
                float u = rand();
                float miss = 1f;                        // chance that every option before i missed
                int picked = -1;
                for (int i = from; i < names.Length; i++)
                {
                    float p = Clamp(scores[i]);
                    if (u < miss * p) { picked = i; break; }
                    u -= miss * p;                      // u now counts from the start of the weight that is left
                    miss *= 1f - p;
                }
                if (picked < 0) break;                  // none of them: the plain hop
                bool went = attempt(picked);
                if (trace != null) trace.Append(" | ").Append(names[picked]).Append(went ? " ok" : " failed");
                if (went) return picked;
                from = picked + 1;
            }
            if (trace != null) trace.Append(" | plain");
            return -1;
        }

        // Phase 2: scores that depend on the situation. Pure logic. 'last' = index of the move made last (-1 none), 'sinceLast' = seconds
        // since it, 'plainRun' = plain hops in a row since the last other move. A move just made again is less likely (fatigue, fades
        // over FatigueSeconds); after two or more plain hops in a row every move gets a little likelier (boredom, at most x2).
        internal const float FatigueSeconds = 90f, FatigueFactor = 0.4f, BoredomStep = 0.25f, BoredomMax = 2f;
        internal static void Adjust(float[] scores, int last, float sinceLast, int plainRun)
        {
            float bored = Math.Min(BoredomMax, 1f + BoredomStep * Math.Max(0, plainRun - 1));
            for (int i = 0; i < scores.Length; i++)
            {
                float s = Math.Max(0f, scores[i]) * bored;
                if (i == last && sinceLast < FatigueSeconds) s *= FatigueFactor + (1f - FatigueFactor) * (sinceLast / FatigueSeconds);
                scores[i] = Math.Min(1f, s);
            }
        }

        private static float Clamp(float p) { return Math.Max(0f, Math.Min(1f, p)); }
    }
}
