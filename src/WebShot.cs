// Bob's web shot (the named jumping spider only): a line of silk spat from its mouth at an enemy. The host decides and applies the
// effect (the enemy is stunned: it stops where it is, and a stunned enemy cannot touch-hurt a player, EnemyAI.MeetsStandardPlayerCollisionConditions);
// every game draws the silk (a line from the mouth with a few loops of web round the target) from one named message.
// Two users: (1) the crew guard (JumpingSpiderDamsel.cs, WebUpdate): a hoarding bug or snare flea that is going for a player next to it;
// (2) the damselfly hunt (JumpingSpiderDamsel.cs): the same shot webs a damselfly. Only enemy API calls are used (no reflection).
// Log tag: [HTD-WEB].
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class WebShot
    {
        internal const string Name = "HungToDry.WebShot";
        // tuning, live with the kit on the host: 'set WebShot.Range 20'
        internal static float Range = 16f;              // m, mouth to target
        internal static float Cooldown = 20f;           // s between two guard shots
        internal static float Seconds = 6f;             // s a guard shot holds its target
        internal static float Menace = 10f;             // m: the target must be this near a living player to be worth a shot
        internal static float FlyOut = 0.18f;           // s the silk takes to reach the target

        // the damselfly (AlterKI's ExplosiveDamselfly): found by its enemy type's name, never by its class (no reference to that mod)
        internal static bool IsDamselfly(EnemyAI e)
        {
            return e != null && e.enemyType != null && e.enemyType.enemyName == "Explosive Damselfly";
        }

        // what a guard shot goes for: a hoarding bug that is angry, a snare flea that is after someone (loose, not clinging)
        internal static bool GuardTarget(EnemyAI e)
        {
            if (e == null || e.isEnemyDead || e.stunNormalizedTimer > 0f) return false;
            HoarderBugAI bug = e as HoarderBugAI;
            if (bug != null) return bug.currentBehaviourStateIndex == 2;
            CentipedeAI flea = e as CentipedeAI;
            return flea != null && flea.currentBehaviourStateIndex == 2 && !flea.clingingToCeiling && flea.clingingToPlayer == null;
        }

        // Host: spit at 'target' for 'seconds'. The target's owner must be this game (the host owns the game's enemies).
        internal static bool Fire(JumpingSpiderAI from, EnemyAI target, float seconds, string why)
        {
            if (from == null || target == null || target.isEnemyDead || !Net.IsHost) return false;
            if (!target.IsOwner) { Plugin.Dbg("[HTD-WEB] cannot web " + target.enemyType.enemyName + ": the host does not own it."); return false; }
            Hold(target, seconds);
            Plugin.Dbg("[HTD-WEB] spits at " + target.enemyType.enemyName + " " + Vector3.Distance(from.MouthPoint(), target.transform.position).ToString("0.0") + " m away for " + seconds.ToString("0.0") + " s (" + why + ").");
            Tell(from, target, seconds);
            Draw(from, target, seconds);
            return true;
        }

        // Host: keep the target stunned for 'seconds' from now (the timer counts down by 1 / stunTimeMultiplier a second)
        internal static void Hold(EnemyAI target, float seconds)
        {
            float mult = target.enemyType != null && target.enemyType.stunTimeMultiplier > 0.05f ? target.enemyType.stunTimeMultiplier : 1f;
            target.stunNormalizedTimer = Mathf.Max(target.stunNormalizedTimer, seconds / mult);
        }

        internal static void Release(EnemyAI target)
        {
            if (target != null && !target.isEnemyDead) target.stunNormalizedTimer = 0f;
        }

        private static void Tell(JumpingSpiderAI from, EnemyAI target, float seconds)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(from.NetworkObjectId); w.WriteValueSafe(target.NetworkObjectId); w.WriteValueSafe(seconds);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-WEB] could not tell the others about the shot: " + e.Message); }
        }

        internal static void OnShot(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong spider, target; float seconds;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out target); reader.ReadValueSafe(out seconds);
                JumpingSpiderAI a; EnemyAI t = Net.Find<EnemyAI>(target);
                if (JumpingSpiderAI.All.TryGetValue(spider, out a) && a != null && t != null) Draw(a, t, Mathf.Clamp(seconds, 0.5f, 60f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-WEB] shot message failed: " + e.Message); }
        }

        private static void Draw(JumpingSpiderAI from, EnemyAI target, float seconds)
        {
            if (!Net.IsHost) Plugin.Dbg("[HTD-WEB] draws the silk at " + target.enemyType.enemyName + " " + target.NetworkObjectId + " for " + seconds.ToString("0.0") + " s.");
            GameObject g = new GameObject("HungToDry_webshot");
            WebShotLine l = g.AddComponent<WebShotLine>();
            l.Spider = from; l.Target = target; l.Until = Time.time + seconds; l.Born = Time.time;
        }
    }

    // every game: the silk from the spider's mouth to the target and the web loops round it, until the hold is over or the target dies
    internal class WebShotLine : MonoBehaviour
    {
        internal JumpingSpiderAI Spider; internal EnemyAI Target; internal float Until, Born;
        private LineRenderer line; private readonly List<LineRenderer> loops = new List<LineRenderer>();
        private static Material silk;
        private const int Points = 14, LoopCount = 5, LoopPoints = 18;

        internal static Material SilkMaterial() { return Silk(); }

        private static Material Silk()
        {
            if (silk != null) return silk;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) if (WebSilk.IsGameSilk(m)) { silk = m; break; }
            return silk;
        }

        private LineRenderer NewLine(Transform parent, int n, bool loop, float w0, float w1)
        {
            GameObject o = new GameObject("silk"); o.transform.SetParent(parent, false);
            LineRenderer l = o.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.loop = loop; l.positionCount = n; l.generateLightingData = true;
            l.sharedMaterial = Silk(); l.startWidth = w0; l.endWidth = w1;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            WebSilk.Dress(l, w0, w1);
            return l;
        }

        private void LateUpdate()
        {
            if (Spider == null || Target == null || Target.isEnemyDead || Time.time >= Until || Silk() == null) { Destroy(gameObject); return; }
            if (line == null)
            {
                line = NewLine(transform, Points, false, 0.09f, 0.05f);
                for (int i = 0; i < LoopCount; i++) loops.Add(NewLine(transform, LoopPoints, true, 0.04f, 0.04f));
            }
            Vector3 a = Spider.MouthPoint(), b = Target.transform.position;
            float reach = Mathf.Clamp01((Time.time - Born) / WebShot.FlyOut);
            Vector3 end = Vector3.Lerp(a, b, reach);
            float sag = Mathf.Min(0.6f, Vector3.Distance(a, b) * 0.04f) * (1f - reach * 0.5f);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                line.SetPosition(i, Vector3.Lerp(a, end, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag));
            }
            bool wrapped = reach >= 1f;
            for (int k = 0; k < loops.Count; k++)
            {
                loops[k].enabled = wrapped;
                if (!wrapped) continue;
                Quaternion turn = Quaternion.Euler(k * 37f, k * 71f, k * 23f);
                float r = 0.32f * Target.transform.localScale.x * (0.8f + 0.1f * k);
                for (int i = 0; i < LoopPoints; i++)
                {
                    float ang = i * Mathf.PI * 2f / LoopPoints;
                    loops[k].SetPosition(i, b + turn * new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f));
                }
            }
        }
    }
}
