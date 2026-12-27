// Burrows go on natural ground only (Militus, 22 Dec 2026: a tarantula mound on the ship's catwalk). The game already
// tags walkable colliders for its footstep sounds; Unity Terrain counts whatever its tag is (Vow's and Adamance's are
// "Untagged"). Anything else is taken as man-made (dump of all vanilla moons: Concrete, Catwalk, Aluminum, Wood, Carpet).
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class NaturalGround
    {
        private const float Above = 3f;      // the same height the tarantula's burrow casts its texture ray from
        private const float Round = 1.8f;    // m: how far round the centre the mound must not lap onto something built
        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

        // The first hit that is not one of our own burrows (their rim and mound are untagged, and are dug before later spots are picked).
        private static bool Down(Vector3 from, int mask, out RaycastHit first)
        {
            first = default(RaycastHit);
            float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 10f, mask, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || h.collider.transform.root.name.StartsWith("HungToDry")) continue;
                best = h.distance; first = h;
            }
            return best < float.MaxValue;
        }

        // Test builds only (no body in a release): pretend a moon's ground is tagged some other way.
        static partial void Pretend(ref string tag, ref bool terrain);

        // 'loose' is for a moon that does not tag its ground the way the game's own moons do: only what is known to be built is
        // turned down there, and everything of the ship's.
        private static bool Natural(RaycastHit h, bool loose)
        {
            string tag = h.collider.tag;
            bool terrain = h.collider is TerrainCollider;
            Pretend(ref tag, ref terrain);
            if (loose)
            {
                StartOfRound sor = StartOfRound.Instance;
                if (h.collider.transform.IsChildOf(sor.elevatorTransform) || sor.shipBounds.bounds.Contains(h.point)) return false;
            }
            if (terrain) return true;
            switch (tag)
            {
                case "Dirt": case "Grass": case "Gravel": case "Rock": case "Snow": return true;
                case "Concrete": case "Catwalk": case "Aluminum": case "Wood": case "Carpet": case "Tiles":
                case "Puddle": case "Slime": case "Tree": return false;
                default: return loose;
            }
        }

        private static int moonKey = int.MinValue;
        private static bool moonLoose;

        // Decided once a moon visit: loose when fewer than 1 in 10 of the outdoor AI nodes stand on ground that passes the
        // strict rule (the game's own moons: 6 in 10 or more).
        private static bool Loose()
        {
            StartOfRound sor = StartOfRound.Instance;
            int key = sor.randomMapSeed * 31 + sor.currentLevelID;
            if (key == moonKey) return moonLoose;
            GameObject[] nodes = GameObject.FindGameObjectsWithTag("OutsideAINode");
            if (nodes.Length == 0) return false;   // the moon is not there yet: ask again later
            int passed = 0;
            foreach (GameObject n in nodes)
                if (At(n.transform.position, false, out _)) passed++;
            moonKey = key;
            moonLoose = passed * 10 < nodes.Length;
            if (moonLoose) Plugin.Log.LogInfo("[NATGROUND] only " + passed + " of " + nodes.Length + " outdoor nodes here are on ground tagged as natural: burrows are only kept off built surfaces and the ship.");
            return moonLoose;
        }

        private static string Describe(Collider c) { return "'" + c.name + "' (" + c.tag + ")"; }

        // 'why' names the surface that turned the spot down, for the log.
        internal static bool At(Vector3 spot, out string why)
        {
            why = "no ground";
            return StartOfRound.Instance != null && OpenSky(spot, out why) && At(spot, Loose(), out why);
        }

        private const float Sky = 200f;       // m: how far up a roof is looked for (Experimentation's is 60 m up)
        private const float Overhead = 0.8f;  // over the middle: the same headroom the ground test allows
        private const float BankTop = 3f;     // over the rim: anything lower is a bank beside the burrow, not a roof (a Dine spot)
        internal static int Roofed;           // spots turned down for a roof, for the burrow log

        // Open sky over the whole burrow (Militus, 27 Dec 2026: burrows under the Experimentation building threaten nobody).
        // The rays come down from the sky: a roof's collider often faces up only, and a ray from below passes through it.
        internal static bool OpenSky(Vector3 spot, out string why)
        {
            why = null;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            for (int k = 0; k < 9; k++)   // the middle, then eight points round the rim
            {
                float a = k * Mathf.PI / 4f;
                Vector3 at = k == 0 ? spot : spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Round;
                foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * Sky, Vector3.down, Sky - (k == 0 ? Overhead : BankTop), mask, QueryTriggerInteraction.Ignore))
                {
                    Transform root = h.collider.transform.root;
                    // our own burrows do not count, nor the ship on its way down
                    if (root.name.StartsWith("HungToDry") || h.collider.transform.IsChildOf(StartOfRound.Instance.elevatorTransform)) continue;
                    why = "under " + Describe(h.collider);
                    Roofed++;
                    return false;
                }
            }
            return true;
        }

        private static bool At(Vector3 spot, bool loose, out string why)
        {
            why = "no ground";
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            RaycastHit h;
            if (!Down(spot + Vector3.up * Above, mask, out h)) return false;
            why = Describe(h.collider);
            // something overhead would be what the burrow sits on
            if (h.point.y - spot.y > 0.8f || !Natural(h, loose)) return false;
            float y = h.point.y;
            foreach (Vector3 side in Sides)
            {
                if (!Down(spot + side * Round + Vector3.up * Above, mask, out h)) continue;
                // only what lies level with the ground: a trunk, a boulder or a roof beside the spot is not under the mound
                if (Mathf.Abs(h.point.y - y) < 0.5f && !Natural(h, loose)) { why = "beside " + Describe(h.collider); return false; }
            }
            return true;
        }
    }
}
