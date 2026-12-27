// Orb weaver evening rebuild (Trello "Orb weaver rebuilds its web each evening"). Once the in-game clock reaches OrbEveningHour (6 PM by
// default) the host starts a rebuild of every web whose spider is sitting idle at the hub: the old web is rolled up toward the hub, then a
// fresh one (new seed, so different torn gaps) is spun outward. While it is happening the web cannot be touched and the spider does not
// drop. Late joiners are sent the web as it stands (current seed, full size). One rebuild per web per round.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OrbEvening
    {
        internal const string Name = "HungToDry.OrbRebuild";
        private const float TearSecs = 4f, SpinSecs = 25f, MinScale = 0.04f;
        private static readonly HashSet<int> done = new HashSet<int>();
        private static bool initDone;
        private static float lastTick;

        internal static void Reset() { done.Clear(); initDone = false; }

        // The game clock, as the tarantula's hunt hour reads it (HUDManager.SetClock): normalizedTimeOfDay * 60 * numberOfHours + 360 minutes.
        private static bool IsEvening()
        {
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) return false;
            float n = TarantulaHunt.DayOverride >= 0f ? TarantulaHunt.DayOverride : t.normalizedTimeOfDay;   // (DayOverride: the test hook `Tune dayat`)
            return n * 60f * t.numberOfHours + 360f >= OrbWeaverSettings.EveningHour.Value * 60f;
        }

        // Host only; called from every web's view component, so it throttles itself.
        internal static void Tick()
        {
            if (!Net.IsHost || OrbWeaverSettings.RebuildEvening == null || !OrbWeaverSettings.RebuildEvening.Value) return;
            if (Time.time - lastTick < 1f) return;
            lastTick = Time.time;
            try
            {
                if (OrbWebs.All.Count == 0) return;
                // The webs are placed while the ship is still in its landing phase (inShipPhase true), when IsEvening() always says no: wait for
                // the crew to be on the moon before the first reading, or a landing after the hour would look like a day that turns to evening.
                if (StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) return;
                bool evening = IsEvening();
                if (!initDone)
                {
                    initDone = true;
                    Plugin.Log.LogInfo("[ORBEVE] first reading on the moon: evening=" + evening + ", day fraction " + (TimeOfDay.Instance != null ? TimeOfDay.Instance.normalizedTimeOfDay.ToString("0.00") : "?") + ".");
                    if (evening)   // landed after the hour: the webs are fresh, nothing to rebuild
                    {
                        foreach (int id in OrbWebs.All.Keys) done.Add(id);
                        Plugin.Log.LogInfo("[ORBEVE] landed after the evening hour: webs left as they are.");
                        return;
                    }
                }
                if (!evening) return;
                OrbWeaverAI[] spiders = UnityEngine.Object.FindObjectsOfType<OrbWeaverAI>();
                foreach (OrbWeb w in new List<OrbWeb>(OrbWebs.All.Values))
                {
                    if (done.Contains(w.Id) || w.Rebuilding) continue;
                    if (!SpiderReady(w, spiders)) continue;   // away, hiding or dead: it rebuilds when it is back at the hub
                    done.Add(w.Id);
                    w.Seed = UnityEngine.Random.Range(1, int.MaxValue);
                    Plugin.Log.LogInfo("[ORBEVE] web " + w.Id + ": evening, spider starts rebuilding (new seed " + w.Seed + ").");
                    Send(w);
                    Begin(w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ORBEVE] tick failed: " + e.Message); }
        }

        // Is this web's spider sitting idle at the hub?
        private static bool SpiderReady(OrbWeb w, OrbWeaverAI[] spiders)
        {
            foreach (OrbWeaverAI s in spiders)
                if (s.Web == w && s.IdleAtHub) return true;
            return false;
        }

        private static void Send(OrbWeb w)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter wr = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    wr.WriteValueSafe(w.Id); wr.WriteValueSafe(w.Seed);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, wr);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ORBEVE] could not tell the joiners: " + e.Message); }
        }

        internal static void OnRebuild(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                int id, seed; reader.ReadValueSafe(out id); reader.ReadValueSafe(out seed);
                OrbWeb w;
                if (!OrbWebs.All.TryGetValue(id, out w)) return;
                w.Seed = seed;
                Plugin.Log.LogInfo("[ORBEVE] web " + id + ": the host says evening, rebuilding (seed " + seed + ").");
                Begin(w);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ORBEVE] rebuild message failed: " + e.Message); }
        }

        private static void Begin(OrbWeb w)
        {
            if (w.Rebuilding) return;
            CocoonRunner.Ensure();
            CocoonRunner.Run(Rebuild(w));
        }

        private static IEnumerator Rebuild(OrbWeb w)
        {
            w.Rebuilding = true;
            // 1. the old web is rolled up toward the hub
            for (float t = 0f; t < TearSecs; t += Time.deltaTime)
            {
                if (!Alive(w)) { w.Rebuilding = false; yield break; }
                SetScale(w, Mathf.Lerp(1f, MinScale, Mathf.SmoothStep(0f, 1f, t / TearSecs)));
                yield return null;
            }
            if (!Alive(w)) { w.Rebuilding = false; yield break; }
            // 2. the new one (new seed) is built and spun outward from the hub
            bool built = false;
            try { OrbWebs.Build(w); built = true; }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E012] [ORBEVE] web " + w.Id + ": building the new web failed: " + e); }
            if (!built) { SetScale(w, 1f); w.Rebuilding = false; yield break; }   // never leave the web flagged (untouchable, spider frozen) for the rest of the round; the old web, still rolled up, is put back to full size
            SetScale(w, MinScale);
            for (float t = 0f; t < SpinSecs; t += Time.deltaTime)
            {
                if (!Alive(w)) { w.Rebuilding = false; yield break; }
                SetScale(w, Mathf.Lerp(MinScale, 1f, Mathf.SmoothStep(0f, 1f, t / SpinSecs)));
                yield return null;
            }
            SetScale(w, 1f);
            w.Rebuilding = false;
            Plugin.Log.LogInfo("[ORBEVE] web " + w.Id + ": rebuilt.");
        }

        private static bool Alive(OrbWeb w) { OrbWeb cur; return OrbWebs.All.TryGetValue(w.Id, out cur) && cur == w && w.Root != null; }
        private static void SetScale(OrbWeb w, float s) { if (w.Root != null) w.Root.transform.localScale = Vector3.one * s; }
    }
}
