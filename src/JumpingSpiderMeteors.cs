// Meteor showers (host). The game rolls one on a few days (TimeOfDay.meteorShowerAtTime); when it starts, the host plans every
// meteor at once (MeteorShowers.BeginDay: a landing spot on the ground near an outdoor AI node, away from the ship and the main
// entrance, and a landing time in the day) and switches meteorsEnabled on in every game. Each one shows in the sky a while before
// it lands. What kills creatures is the falling meteor itself: its object carries a kill trigger that destroys enemies (on the host),
// scaled with the meteor, measured in game at about the meteor's size in metres across its middle (extents 13.8 at size 14), all
// the way down its fall line and for 0.6 s after it lands (its landing blast, Landmine.SpawnExplosion, only reaches 4.5 m).
// While a shower is on, jumpers keep out of it like a storm (JumpingSpiderWeather.cs: the stowaway stays aboard, the one that got
// off runs home, wild ones shelter), and any jumper leaps clear of a meteor about to land near it (JumpingSpiderMines.cs).
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class MeteorWatch
    {
        internal static float Warn = 4f;            // tuning: a meteor landing within this many seconds counts (its fall is in sight by then)
        internal static float Margin = 2f;          // tuning: metres kept beyond a meteor's kill zone

        private static MeteorShowers Shower
        {
            get { TimeOfDay t = TimeOfDay.Instance; return t != null ? t.MeteorWeather : null; }
        }

        // every game: a shower is going on, on a moon
        internal static bool Showering
        {
            get
            {
                MeteorShowers m = Shower; StartOfRound s = StartOfRound.Instance;
                return m != null && m.meteorsEnabled && s != null && s.shipHasLanded && !s.inShipPhase;
            }
        }

        // how fast the day's clock runs (normalized day per second), measured: the game works the day out from the moon's own
        // speed, so it is read off the clock rather than worked out
        private static float rate, rateT = -1f, rateN;
        internal static float Rate { get { return rate; } }             // (0 until measured)
        private static void Measure(TimeOfDay t)
        {
            float n = t.normalizedTimeOfDay;
            if (rateT < 0f || n < rateN) { rateT = Time.time; rateN = n; return; }       // (a new day: start again)
            float dt = Time.time - rateT;
            if (dt < 1f) return;
            if (n > rateN) rate = (n - rateN) / dt;
            rateT = Time.time; rateN = n;
        }

        // host: where the meteors about to land will land (looked at 6 times a second at most)
        private struct Fall { public Vector3 At, Up; public float R; public string What; }
        private static readonly List<Fall> soon = new List<Fall>();
        private static float lookedAt = -10f;
        internal static bool Any()
        {
            if (Time.time - lookedAt < 0.15f) return soon.Count > 0;
            lookedAt = Time.time; soon.Clear();
            if (!Net.IsHost) { rateT = -1f; return false; }
            Vector3 spot; float clear;      // the delivery ship coming down counts the same (JumpingSpiderLanding.cs)
            if (LandingWatch.Coming(out spot, out clear)) soon.Add(new Fall { At = spot, Up = Vector3.up, R = clear, What = "the delivery ship" });
            if (!Showering) { rateT = -1f; return soon.Count > 0; }
            TimeOfDay t = TimeOfDay.Instance; MeteorShowers m = Shower;
            Measure(t);
            if (rate <= 0f || m.meteors == null) return soon.Count > 0;
            float fall = m.landingSpeed > 0f ? 1f / m.landingSpeed : 1f;      // after its landing time it takes this long to hit the ground
            foreach (Meteor x in m.meteors)
            {
                if (x == null || x.landed) continue;
                float secs = (x.normalizedLandingTime - t.normalizedTimeOfDay) / rate + fall;
                if (secs <= Warn) soon.Add(new Fall { At = x.landingPosition, Up = x.skyDirection.sqrMagnitude > 0.01f ? x.skyDirection.normalized : Vector3.up, R = x.scale + Margin, What = "a meteor" });
            }
            return soon.Count > 0;
        }

        internal static string LastWhat;    // what Near last found coming down

        // p is inside the kill zone of a meteor about to land: within its size (plus Margin) of where it lands, or of the line it
        // comes down along. at = where that one lands; safe = how far from there a spot must be.
        internal static bool Near(Vector3 p, out Vector3 at, out float safe)
        {
            at = Vector3.zero; safe = 0f; float worst = 0f; bool found = false;
            foreach (Fall f in soon)
            {
                Vector3 d = p - f.At; float along = Vector3.Dot(d, f.Up);
                float dist = along <= 0f ? d.magnitude : (d - f.Up * along).magnitude;
                if (dist < f.R && f.R - dist > worst) { worst = f.R - dist; at = f.At; safe = f.R; found = true; LastWhat = f.What; }
            }
            return found;
        }

        // host: p is inside the kill zone of a meteor about to land (so not somewhere to leap or climb to now)
        internal static bool Unsafe(Vector3 p) { Vector3 at; float safe; return Any() && Near(p, out at, out safe); }
    }
}
