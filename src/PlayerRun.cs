// Is a player running, as seen from this game?
// PlayerControllerB.isSprinting is only set on the player's own game, so for anybody else the body animator's "Sprinting" state is
// read instead: the game's own PlayFootstepSound judges other players that way. Not judged by speed on purpose: webs and a heavy load
// slow a sprinter down, and a joiner's walk can spike above a slow sprint (JumpingSpiderHabits.cs).
// The [GAITLOG] part is test logging for [JOINERSPRINT]: it only writes with DebugLogging on.
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class PlayerRun
    {
        internal static bool IsRunning(PlayerControllerB p)
        {
            return p.IsOwner ? p.isSprinting : TaggedSprinting(p);
        }

        private static bool TaggedSprinting(PlayerControllerB p)
        {
            return p.playerBodyAnimator != null && p.playerBodyAnimator.GetCurrentAnimatorStateInfo(0).IsTag("Sprinting");
        }

        // ---- [GAITLOG]: one line a second for each player a sense is watching ----
        private const float LogEvery = 1f;

        private sealed class Window
        {
            public float Since, MaxRaw;
            public int Samples, Cuts, Running, Tagged, Sprinting, Over6;
        }

        private static readonly Dictionary<string, Window> windows = new Dictionary<string, Window>();

        // Call with each new speed sample, before the sense's own cut-off is applied.
        internal static void Sample(string sense, PlayerControllerB p, float raw, float cutOff)
        {
            if (Plugin.DebugLogging == null || !Plugin.DebugLogging.Value) return;
            string key = sense + " player " + p.playerClientId;
            Window w;
            if (!windows.TryGetValue(key, out w)) windows[key] = w = new Window { Since = Time.time };
            w.Samples++;
            w.MaxRaw = Mathf.Max(w.MaxRaw, raw);
            if (raw > cutOff) w.Cuts++;
            if (raw > 6f) w.Over6++;
            if (IsRunning(p)) w.Running++;
            if (TaggedSprinting(p)) w.Tagged++;
            if (p.isSprinting) w.Sprinting++;
            if (Time.time - w.Since < LogEvery) return;
            if (w.MaxRaw > 1.2f || w.Running > 0 || w.Tagged > 0)
                Plugin.Log.LogInfo("[GAITLOG] " + key + (p.IsOwner ? " (this game's own)" : " (remote)") + ": raw " + raw.ToString("0.0")
                    + " m/s, max " + w.MaxRaw.ToString("0.0") + ", over " + cutOff.ToString("0") + " cut-off " + w.Cuts + "/" + w.Samples
                    + ", over 6 " + w.Over6 + "/" + w.Samples + ", judged running " + w.Running + "/" + w.Samples
                    + ", tag Sprinting " + w.Tagged + "/" + w.Samples + ", isSprinting " + w.Sprinting + "/" + w.Samples
                    + ", crouching " + p.isCrouching + ".");
            windows[key] = new Window { Since = Time.time };
        }
    }
}
