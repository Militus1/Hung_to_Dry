// The tarantula and players it treats as scenery (Trello "Path around still players that are treated as scenery", 21 Dec 2026).
// A motionless, silent player is a rock to it while it is after someone else (Notices in TarantulaAI.Hunt.cs), and it never bites a
// rock, but it used to walk straight through that player's spot and brush against them. Now the way it walks is bent sideways round
// any other player on its path, the way it already bends away from walls (TarantulaGap.cs).
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static float StillClear = 1.9f;   // metres it keeps between its middle and another player's (its own radius is 1.2)
        internal static float StillLook = 3.5f;    // metres ahead it looks for one

        // The way it is walking, bent round players in front of it that are neither its target nor the one it bit.
        private Vector3 AroundOthers(Vector3 way)
        {
            float len = way.magnitude;
            if (len < 0.01f) return way;
            Vector3 dir = way / len, right = Vector3.Cross(Vector3.up, dir), push = Vector3.zero;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p == target || p == prey) continue;
                Vector3 off = p.transform.position - transform.position; off.y = 0f;
                float ahead = Vector3.Dot(off, dir), side = Vector3.Dot(off, right);
                if (ahead < -0.5f || ahead > StillLook || Mathf.Abs(side) >= StillClear) continue;
                // the nearer across its path they are, the harder it bends; dead ahead it picks the left
                push += right * (side > 0f ? -1f : 1f) * (StillClear - Mathf.Abs(side)) / StillClear * 2f;
            }
            return push == Vector3.zero ? way : (dir + push).normalized * len;
        }
    }
}
