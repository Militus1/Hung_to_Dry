// Terrain detection for one spider leg (Matthew, 7 Dec 2026: "add procedural terrain detection to each leg for the spiders").
// Shared by the tarantula's legs and the jumping spider's legs, which both plant every foot on its own.
//
// Before this a foot was put down by one ray straight down onto the spot it was aimed at. That is right on open ground and wrong
// in three places, each of which now has its own check:
//   1. a wall, rock face or crate between the hip and the spot: the foot went inside it, or on top of it. Now a line from the hip
//      to the spot is tried first; if something steep is in the way the foot is braced against that face.
//   2. a low roof over the spot (a pipe, a shelf, the floor above): the ray started above it and the foot landed on top of it. Now
//      the ray starts below whatever is over the spot.
//   3. no ground under the spot (the edge of a drop): the foot hung in the air level with the body. Now it is drawn in towards the
//      hip until there is ground, so the foot grips the edge.
// And one for the step itself: a foot swinging to its new spot is lifted over any rise between the two (Over).
using UnityEngine;

namespace SpiderCocoon
{
    internal static class LegGround
    {
        internal static float StepUp = 0.3f, StepDown = 0.5f;   // how far up and down from its usual spot a foot looks for ground (model units)
        internal static float Walkable = 0.7f;                   // a surface whose normal is less than this much 'up' (steeper than 45 degrees) is not stood on
        // The tarantula's feet stand on anything up to 60 degrees steep (Matthew pointed to the Arachnid-dev spider, 7 Dec 2026, whose feet
        // take the first surface their rays find and whose body is then carried on the feet): on a steep bank a foot is put on the bank's
        // face, where before it was left at its usual spot inside the bank or folded at the bank's foot.
        internal static float BankWalkable = 0.5f;
        internal static bool LastOnGround;          // the last Plant found ground to stand on (false: the foot was left at its usual spot or tucked in)
        internal static bool LastBraced;             // the last Plant put the foot at a wall (for the test read-out)
        internal static float Steep = 0.5f;          // a face whose normal is less than this much 'up' is a wall, not ground (60 degrees)
        // Trees: the game keeps trees (and snowmen) on their own layer, 25 (RoundManager.DestroyTreeAtPosition looks for them there).
        // The tarantula's feet do not see that layer (Matthew, 7 Dec 2026: "able to make it ignore trees?"): no tucking in beside a
        // trunk and no reaching for roots. The jumping spider's feet still see trees.
        internal const int TreeLayerMask = 1 << 25;
        private static int MaskFor(bool trees) { int m = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : ~0; return trees ? m : m & ~TreeLayerMask; }

        // Where the foot goes for a spot it is aimed at. hip: the leg's root (world). scale: metres per model unit.
        // Matthew's method (7 Dec 2026, after the legs "spazzed out trying to find a higher spot to latch to" on roots, path edges and
        // stairs): the look-down starts only one step's height above the spot, so anything higher than the leg can step onto is not
        // seen at all; a surface too steep to stand on is ignored and the foot keeps its usual spot; walls are never stood on or braced
        // against. Where there is no ground under the spot (the edge of a drop) the foot is drawn in towards the hip until there is.
        // root: the spider's own base (where it stands). The look-down starts one step above THAT level at the leg's spot, whatever height
        // the spot itself is at (a leaning body lifts the spots on one side), so nothing more than a step above the spider is ever seen.
        internal static Vector3 Plant(Vector3 hip, Vector3 p, Vector3 up, float scale, Vector3 root, bool trees = true)
        {
            int mask = MaskFor(trees); RaycastHit h;
            float walk = trees ? Walkable : BankWalkable;
            float skin = 0.03f * scale, reach = (StepUp + StepDown) * scale;
            // One step above the leg's own resting spot. The spots lie in the body's plane, and the body leans with the slope it stands on,
            // so on a hillside "one step up" is measured from the slope and not from level ground. (Measured from the spider's base on
            // level ground, as it was for an hour on 7 Dec 2026, every uphill foot on a slope found its ground "too high" and was pulled
            // in: Matthew, "its pulling the legs in on sloped terrain and it looks wrong".)
            float upBy = StepUp * scale;
            LastBraced = false; LastOnGround = true;
            Vector3 flatHip = hip - up * Vector3.Dot(hip - p, up);
            // a wall between the body and the spot: the look-down is pulled in to just short of it, so the leg tucks in beside the wall
            // instead of reaching through it
            Vector3 o = p + up * upBy, from = flatHip + up * upBy;
            if (Physics.Linecast(from, o, out h, mask, QueryTriggerInteraction.Ignore) && Vector3.Dot(h.normal, up) < walk)
            {
                LastBraced = true;
                Vector3 back = (from - o).normalized;
                o = h.point + back * Mathf.Min(0.12f * scale, h.distance);
                p = o - up * upBy;
            }
            if (Physics.Raycast(o, -up, out h, reach, mask, QueryTriggerInteraction.Ignore))
                { if (Vector3.Dot(h.normal, up) >= walk) return h.point + up * skin; LastOnGround = false; return p; }
            // nothing found: the spot may be under a slope steeper than the body leans. One more look from half a step higher, for ground
            // the foot can stand on.
            if (!LastBraced && Physics.Raycast(o + up * (0.5f * upBy), -up, out h, 0.5f * upBy + 0.02f * scale, mask, QueryTriggerInteraction.Ignore) && Vector3.Dot(h.normal, up) >= walk)
                return h.point + up * skin;
            // no ground under the spot (an edge): drawn in towards the body until there is
            for (int i = 1; i <= 3; i++)
            {
                Vector3 q = Vector3.Lerp(p, flatHip, i * 0.25f);
                if (Physics.Raycast(q + up * upBy, -up, out h, reach, mask, QueryTriggerInteraction.Ignore) && Vector3.Dot(h.normal, up) >= walk) return h.point + up * skin;
            }
            // no ground at all: tucked in half way to the body at its usual height, not left stuck where it was
            LastOnGround = false;
            return Vector3.Lerp(p, flatHip, 0.5f);
        }

        // How much higher than its usual arc a swinging foot must go to clear the ground between where it leaves and where it lands.
        internal static float Over(Vector3 from, Vector3 to, Vector3 up, float scale, float usual, bool trees = true)
        {
            int mask = MaskFor(trees); RaycastHit h; float need = 0f;
            for (int i = 1; i <= 3; i++)
            {
                float k = i * 0.25f;
                Vector3 on = Vector3.Lerp(from, to, k);
                float arc = Mathf.Sin(k * Mathf.PI) * usual;
                if (!Physics.Raycast(on + up * (1.1f * scale), -up, out h, 1.1f * scale + arc, mask, QueryTriggerInteraction.Ignore)) continue;
                float ground = Vector3.Dot(h.point - on, up);                     // how far the ground there is above the straight line
                float shortBy = ground + 0.05f * scale - arc;
                if (shortBy > 0f) need = Mathf.Max(need, shortBy / Mathf.Max(0.3f, Mathf.Sin(k * Mathf.PI)));
            }
            return Mathf.Min(need, 1.2f * scale);
        }
    }
}
