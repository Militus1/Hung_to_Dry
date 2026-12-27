// Hard mode's extras ([Difficulty] HardMode): a shorter death timer, slower cutting by hand, shorter safety after a rescue, the
// tarantula out earlier, and no distance limit on a spider coming for a poisoned player. Each is read here in place of the
// setting it belongs to and never written into it, so the host's own values are back the moment hard mode is off. None of
// them ever makes the game easier than the host's own setting, or turns back on what the host has switched off.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    // Which spider takes over a poisoned player in hard mode, as the host decided it.
    internal static class HardHeir
    {
        internal const string Name = "HungToDry.HardHeir";
        internal const float WaitSeconds = 5f;    // how long a joiner waits for the host's pick before it goes without one
        private const float KeepSeconds = 10f;    // an older pick belongs to an earlier bite

        private struct Pick { internal bool Any; internal ulong Spider; internal float At; }
        private static readonly Dictionary<int, Pick> Picks = new Dictionary<int, Pick>();

        internal static void Send(int playerId, SandSpiderAI heir)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(playerId); w.WriteValueSafe(heir != null); w.WriteValueSafe(heir != null ? heir.NetworkObjectId : 0UL);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e, "hard mode heir"); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != Unity.Netcode.NetworkManager.ServerClientId) return;
                int playerId; Pick p = new Pick { At = Time.time };
                reader.ReadValueSafe(out playerId); reader.ReadValueSafe(out p.Any); reader.ReadValueSafe(out p.Spider);
                Picks[playerId] = p;
            }
            catch (Exception e) { CaughtLog.Once(e, "hard mode heir read"); }
        }

        internal static bool Arrived(int playerId)
        {
            Pick p;
            return Picks.TryGetValue(playerId, out p) && Time.time - p.At < KeepSeconds;
        }

        internal static SandSpiderAI Take(int playerId)
        {
            if (!Arrived(playerId)) return null;
            Pick p = Picks[playerId];
            Picks.Remove(playerId);
            return p.Any ? Net.Find<SandSpiderAI>(p.Spider, true) : null;
        }
    }

    internal static class Hard
    {
        private const float DeathSeconds = 30f, HandCutSeconds = 8f, SafetySeconds = 5f;
        private const int HuntHour = 15;   // 3 PM

        internal static bool On => Plugin.HardMode.Value;
        internal static float HangSeconds => On ? Mathf.Min(DeathSeconds, Plugin.HangSeconds.Value) : Plugin.HangSeconds.Value;
        internal static float ImmunitySeconds => On ? Mathf.Min(SafetySeconds, Plugin.ImmunitySeconds.Value) : Plugin.ImmunitySeconds.Value;
        // 24 = it never comes out: the host's off switch, left alone
        internal static int TarantulaHuntHour => On && Plugin.TarantulaHuntHour.Value < 24 ? Mathf.Min(HuntHour, Plugin.TarantulaHuntHour.Value) : Plugin.TarantulaHuntHour.Value;

        // reach 0 = no limit; handover 0 = off, the host's off switch, left alone (as FindHeir reads it: 0.5 or less)
        internal static float VenomReachMeters => On ? 0f : Plugin.VenomReachMeters.Value;
        internal static float VenomHandoverMeters => On && Plugin.VenomHandoverMeters.Value > 0.5f ? float.MaxValue : Plugin.VenomHandoverMeters.Value;

        // How much longer cutting by hand takes (1 = no change). A knife, digging and pulling keep their own times.
        internal static float HandCutFactor
        {
            get
            {
                float own = Mathf.Max(0.5f, Plugin.CutDownSeconds.Value);
                return On ? Mathf.Max(1f, HandCutSeconds / own) : 1f;
            }
        }
    }
}
