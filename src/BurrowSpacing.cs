using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    // One spacing rule for every outdoor burrow: the old trapdoor spider (a bunker spider), the tarantula and the real
    // trapdoor spider. A new burrow keeps BurrowMinDistanceMeters from all the others; when no spot can, the roomiest one
    // that is still Floor metres away is used. Floor is wide so that two lids are not seen together (Militus, 26 Dec 2026);
    // a moon with too little room gets fewer lids or burrows.
    internal static class BurrowSpacing
    {
        internal const float Floor = 25f;
        internal static float Wanted { get { return Mathf.Max(Floor, Plugin.BurrowMinDistanceMeters.Value); } }

        // Flat distance from this point to the nearest burrow (dug or being walked to) of any spider but `self`.
        // `extra`: spots taken a moment ago by spiders that are not in the lists yet.
        internal static float Nearest(Vector3 p, SandSpiderAI self = null, List<Vector3> extra = null, TrapdoorSpiderAI skip = null)
        {
            float best = float.MaxValue;
            foreach (Trapdoor.TD td in Trapdoor.AllStates())
            {
                if (td == null || td.Spider == null || td.Spider == self) continue;
                if (td.HasHome) best = Mathf.Min(best, Flat(td.Home, p));   // a dead spider's burrow is still there
                else if (td.HasNode && !td.Spider.isEnemyDead) best = Mathf.Min(best, Flat(td.Node, p));
            }
            foreach (TarantulaAI a in TarantulaAI.All.Values)
                if (a != null) best = Mathf.Min(best, Flat(a.Home, p));
            foreach (TrapdoorSpiderAI a in TrapdoorSpiderAI.All.Values)
                if (a != null && a != skip) best = Mathf.Min(best, a.NearestLid(p));
            if (extra != null)
                foreach (Vector3 v in extra) best = Mathf.Min(best, Flat(v, p));
            return best;
        }

        // Sorts candidate spots into those with full spacing (kept in the given order) and the fallbacks (roomiest first);
        // spots closer than Floor are left out of both.
        internal static List<Vector3>[] Tiers(List<Vector3> cands, SandSpiderAI self = null, List<Vector3> extra = null)
        {
            List<Vector3> spaced = new List<Vector3>();
            List<KeyValuePair<float, Vector3>> close = new List<KeyValuePair<float, Vector3>>();
            foreach (Vector3 c in cands)
            {
                float d = Nearest(c, self, extra);
                if (d >= Wanted) spaced.Add(c);
                else if (d >= Floor) close.Add(new KeyValuePair<float, Vector3>(d, c));
            }
            close.Sort((x, y) => y.Key.CompareTo(x.Key));
            return new[] { spaced, close.ConvertAll(k => k.Value) };
        }

        private static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }
    }
}
