// Where should the ogre-faced spider wait next? (Militus 20 Dec: "probability fields ... to have the chance of a successful ambush")
// A host-only footfall field: a coarse grid of 2 m cells over the facility; a cell gains 1 point for every second a player stands in it and
// the whole field fades over a few minutes. Every hiding spot is scored from the heat under it plus a small prior (doorways, near an
// entrance early in the day) times a darkness factor and a recent-trouble penalty, and the next spot is picked in proportion to its score.
// Log tag: [OGREHEAT].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OgreHeat
    {
        internal const float Cell = 2f;             // metres per grid cell
        internal const float HalfLife = 120f;       // seconds for the field to fall to half
        internal const float TickEvery = 1f;
        internal const float SpookSeconds = 150f;   // a spot where the spider was hurt is shunned, then forgiven over this long
        private static readonly Dictionary<long, float> heat = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> spooked = new Dictionary<long, float>();   // spot key -> time it was spooked
        private static readonly Dictionary<long, Vector3> floorUnder = new Dictionary<long, Vector3>();
        private static float nextTick;
        private static EntranceTeleport[] exits = new EntranceTeleport[0];   // the doors inside the facility, looked up once per pick

        internal static void Reset() { heat.Clear(); spooked.Clear(); floorUnder.Clear(); nextTick = 0f; }

        private static long CellKey(Vector3 p)
        {
            long x = Mathf.FloorToInt(p.x / Cell), z = Mathf.FloorToInt(p.z / Cell), y = Mathf.RoundToInt(p.y / 4f);
            return ((x & 0xFFFFF) << 40) | ((z & 0xFFFFF) << 20) | (y & 0xFFFFF);
        }

        private static long SpotKey(Vector3 p) { return CellKey(new Vector3(Mathf.Round(p.x), p.y, Mathf.Round(p.z))); }

        // Host: call every frame from any ogre spider; counts footfall once a second.
        internal static void Tick()
        {
            if (Time.time < nextTick) return;
            float dt = TickEvery;
            nextTick = Time.time + dt;
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.allPlayerScripts == null) return;
            float keep = Mathf.Pow(0.5f, dt / HalfLife);
            List<long> dead = null;
            foreach (long k in new List<long>(heat.Keys))
            {
                float v = heat[k] * keep;
                if (v < 0.02f)
                {
                    if (dead == null) dead = new List<long>();
                    dead.Add(k);
                }
                else
                {
                    heat[k] = v;
                }
            }
            if (dead != null)
            {
                foreach (long k in dead) heat.Remove(k);
            }
            foreach (PlayerControllerB p in sor.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !p.isInsideFactory || p.isInHangarShipRoom) continue;
                long k = CellKey(p.transform.position);
                float v;
                heat.TryGetValue(k, out v);
                heat[k] = v + 1f;
            }
        }

        // The spider was hurt or driven off at this spot: players know about it.
        internal static void Spooked(Vector3 anchor) { spooked[SpotKey(anchor)] = Time.time; }

        private static float HeatAround(Vector3 floorPoint)
        {
            float sum = 0f;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    float v;
                    if (!heat.TryGetValue(CellKey(floorPoint + new Vector3(dx * Cell, 0f, dz * Cell)), out v)) continue;
                    float weight = dx == 0 && dz == 0 ? 1f : 0.4f;   // the cell itself counts full, its eight neighbours 0.4
                    sum += v * weight;
                }
            return sum;
        }

        private static Vector3 FloorUnder(Vector3 anchor)
        {
            long k = SpotKey(anchor);
            Vector3 f;
            if (floorUnder.TryGetValue(k, out f)) return f;
            RaycastHit h;
            if (Physics.Raycast(anchor + Vector3.down * 0.3f, Vector3.down, out h, 9f, OgrePlacement.Mask(), QueryTriggerInteraction.Ignore))
                f = h.point;
            else
                f = anchor + Vector3.down * 3.5f;   // no floor within 9 m: assume it is 3.5 m below
            floorUnder[k] = f;
            return f;
        }

        // The score of one hiding spot (bigger = more likely a player walks under it).
        internal static float Score(OgrePlacement.Spot s, out string why)
        {
            Vector3 floor = FloorUnder(s.Anchor);
            float h = HeatAround(floor);
            // before there is any footfall, doorways between rooms and spots not far from an entrance (where the crew starts) are favoured
            float prior = s.Door ? 1.0f : 0.5f;
            float near = 99f;
            foreach (EntranceTeleport e in exits)
            {
                if (e != null && !e.isEntranceToBuilding) near = Mathf.Min(near, Vector3.Distance(e.transform.position, floor));
            }
            prior += 1.5f * Mathf.Exp(-near / 25f);
            float dark = s.Door ? 1f : 1.3f;   // a dark corner hides it better than a lit doorway
            float trouble = 1f;
            float when;
            if (spooked.TryGetValue(SpotKey(s.Anchor), out when))
                trouble = Mathf.Lerp(0.1f, 1f, Mathf.Clamp01((Time.time - when) / SpookSeconds));
            why = "heat " + h.ToString("0.0") + " prior " + prior.ToString("0.0")
                + " dark " + dark.ToString("0.0") + " trouble " + trouble.ToString("0.00");
            return (h + prior) * dark * trouble;
        }

        // Picks one of the candidates with odds in proportion to its score.
        internal static OgrePlacement.Spot Pick(List<OgrePlacement.Spot> candidates)
        {
            exits = Object.FindObjectsOfType<EntranceTeleport>();
            float[] w = new float[candidates.Count];
            string[] why = new string[candidates.Count];
            float total = 0f;
            int best = 0;
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = Mathf.Max(0.01f, Score(candidates[i], out why[i]));
                total += w[i];
                if (w[i] > w[best]) best = i;
            }
            float r = Random.value * total;
            int pick = w.Length - 1;
            for (int i = 0; i < w.Length; i++)
            {
                r -= w[i];
                if (r <= 0f)
                {
                    pick = i;
                    break;
                }
            }
            Plugin.Log.LogInfo("[OGREHEAT] " + candidates.Count + " spots, field of " + heat.Count + " cells: picked "
                + candidates[pick].Anchor.ToString("F1") + " (" + why[pick] + ", chance " + (100f * w[pick] / total).ToString("0") + "%); hottest "
                + candidates[best].Anchor.ToString("F1") + " (" + why[best] + ", " + (100f * w[best] / total).ToString("0") + "%).");
            return candidates[pick];
        }
    }
}
