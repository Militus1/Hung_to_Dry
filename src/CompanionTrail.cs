// The path the named jumper has just taken, for the little one behind him to walk (CompanionJumper.cs). No Unity objects in here
// (tested on its own: handoff_companion\trailtest). The points not yet walked are kept; walking uses them up.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class CompanionTrail
    {
        internal const int Most = 512;              // points kept; the oldest go first
        private const float Step = 0.1f;            // closer than this to the last point: not worth keeping
        private const float Gap = 6f;               // further than this in one go: he went through a door or was moved, there is no path

        private struct Point { public Vector3 At; public Quaternion Rot; public bool Air; }
        private readonly List<Point> points = new List<Point>();
        private Vector3 last;
        private bool any;

        internal int Count { get { return points.Count; } }
        internal bool Broken { get; private set; }  // the path has a jump in it: put the little one straight at the end, then Clear

        internal void Add(Vector3 at, Quaternion rot, bool air = false)        // air: no floor under him there
        {
            if (any)
            {
                float d = Vector3.Distance(last, at);
                if (d < Step) return;
                if (d > Gap) { points.Clear(); Broken = true; }
            }
            any = true; last = at;
            if (points.Count >= Most) points.RemoveAt(0);
            points.Add(new Point { At = at, Rot = rot, Air = air });
        }

        internal void Clear() { points.Clear(); any = false; Broken = false; }

        // kept off a body standing at 'foot', 'tall' high: 'me' is moved out sideways until it is 'gap' from it ('aside': which
        // way, when it is dead centre). True if it had to move.
        internal static bool KeepOff(ref Vector3 me, Vector3 foot, float tall, float gap, Vector3 aside)
        {
            Vector3 off = Off(me, foot, tall);
            if (off.sqrMagnitude >= gap * gap) return false;
            Vector3 flat = new Vector3(off.x, 0f, off.z);
            Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : new Vector3(aside.x, 0f, aside.z).normalized;
            if (dir == Vector3.zero) dir = Vector3.forward;
            me = new Vector3(foot.x, me.y, foot.z) + dir * Mathf.Sqrt(gap * gap - off.y * off.y);
            return true;
        }

        // the points next to be walked that lie inside such a body are passed over
        internal void Skip(Vector3 foot, float tall, float gap)
        {
            while (points.Count > 0 && Off(points[0].At, foot, tall).sqrMagnitude < gap * gap) points.RemoveAt(0);
        }

        // from the nearest point of such a body (its upright middle line) to 'p'
        private static Vector3 Off(Vector3 p, Vector3 foot, float tall)
        {
            return p - (foot + Vector3.up * Mathf.Clamp(p.y - foot.y, 0f, tall));
        }

        private const float Steps = 0.6f;           // higher or lower than this from one point to the next is not walked
        private static bool Leapt(Point p, Vector3 from) { return p.Air || Mathf.Abs(p.At.y - from.y) > Steps; }
        internal bool NeedsLeap(Vector3 from) { return points.Count > 0 && Leapt(points[0], from); }

        // the stretch without floor in front, taken as one leap: where it comes down and how far it rises above the higher end.
        // False (nothing used up) while he has not come down yet.
        internal bool TakeLeap(Vector3 from, out Vector3 land, out float rise)
        {
            float top = from.y;
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].Air) { top = Mathf.Max(top, points[i].At.y); continue; }
                land = points[i].At;
                rise = Mathf.Max(0f, top - Mathf.Max(from.y, land.y));
                points.RemoveRange(0, i + 1);
                return true;
            }
            land = from; rise = 0f;
            return false;
        }

        // back to following after going her own way: from about the newest floor point she can walk straight to. False: none
        // (every fourth point is tried, about half a metre apart)
        internal bool SkipTo(System.Predicate<Vector3> inReach)
        {
            for (int i = points.Count - 1; i >= 0; i -= 4)
            {
                if (points[i].Air || !inReach(points[i].At)) continue;
                points.RemoveRange(0, i);
                return true;
            }
            return false;
        }

        // how far it is from 'from' along the points to the end
        internal float Length(Vector3 from)
        {
            float sum = 0f;
            foreach (Point p in points) { sum += Vector3.Distance(from, p.At); from = p.At; }
            return sum;
        }

        // 'far' metres further along from 'from'; rot becomes that of the last point passed or being made for
        internal Vector3 Walk(Vector3 from, float far, ref Quaternion rot)
        {
            while (points.Count > 0 && !Leapt(points[0], from))                 // never out over nothing: that stretch is leapt
            {
                Point p = points[0];
                rot = p.Rot;
                // measured flat: the floor sets her height every frame, so a step up or down toward a point is undone and,
                // with the point right over her feet, she would walk at it for ever
                float d = new Vector2(p.At.x - from.x, p.At.z - from.z).magnitude;
                if (d > far) return Vector3.Lerp(from, p.At, far / d);
                far -= d; from = p.At;
                points.RemoveAt(0);
            }
            return from;
        }
    }
}
