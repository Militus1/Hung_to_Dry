// Danger spots. Once one of the crew has died to a turret, a mine or a burrow, the named jumping spider remembers the place for the
// rest of that landing, and rears up and hisses when one of the crew comes close to it again. It has to learn this first: from the
// crew dying that way, or by itself after enough moons with them (JumpingSpiderSchool.cs). Host decides; the pose is sent to the
// other games. Log tag: [HTD-DANGER].
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderDanger
    {
        internal const string Name = "HungToDry.BobDanger";
        internal static readonly SpiderSchool.Trick Lesson = new SpiderSchool.Trick("danger", "Danger spots", 2, false);

        internal static float Near = 7f;            // m: a crew member this close to the spot sets him off
        internal static float FromHim = 12f;        // m: and he has to be this close to them
        internal static float Show = 3f, Rest = 12f;
        private const float TurretFar = 30f, MineNear = 6f, BurrowNear = 3.5f, SameFloor = 3f, LookEvery = 0.5f;

        internal sealed class Spot { internal Vector3 At; internal string What; internal float Next; }
        internal static readonly List<Spot> Spots = new List<Spot>();    // host, this landing

        private static readonly Dictionary<int, Vector3> alive = new Dictionary<int, Vector3>();   // where each living player last stood
        private static float nextLook;

        // every game, once a frame
        internal static void Tick()
        {
            if (!Net.IsHost || Time.time < nextLook) return;
            nextLook = Time.time + LookEvery;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null || s.inShipPhase) { Spots.Clear(); alive.Clear(); return; }
            for (int i = 0; i < s.allPlayerScripts.Length; i++)
            {
                PlayerControllerB p = s.allPlayerScripts[i];
                if (p == null) continue;
                if (p.isPlayerControlled && !p.isPlayerDead) { alive[i] = p.transform.position; continue; }
                Vector3 at;
                if (!alive.TryGetValue(i, out at)) continue;
                alive.Remove(i);
                if (p.isPlayerDead && SpiderPet.Named) Died(p, at);
            }
        }

        private static void Died(PlayerControllerB p, Vector3 at)
        {
            Vector3 spot; string what;
            if (!Cause(p.causeOfDeath, at, out spot, out what)) { Plugin.Dbg("[HTD-DANGER] " + p.playerUsername + " died (" + p.causeOfDeath + "), not to a turret, mine or burrow."); return; }
            Spots.Add(new Spot { At = spot, What = what });
            Plugin.Dbg("[HTD-DANGER] " + p.playerUsername + " died to a " + what + " at " + spot.ToString("F1") + "; " + Spots.Count + " spot(s) this landing.");
            SpiderSchool.Saw(Lesson);
        }

        // gunshots only count with a turret within range: a Nutcracker's shotgun damage can give the same cause
        private static bool Cause(CauseOfDeath c, Vector3 at, out Vector3 spot, out string what)
        {
            spot = at;
            var burrows = new List<Vector3>();
            TrapdoorBurrow.Spots(burrows);
            foreach (TrapdoorSpiderAI t in UnityEngine.Object.FindObjectsOfType<TrapdoorSpiderAI>()) burrows.Add(t.Home);
            foreach (TarantulaAI t in UnityEngine.Object.FindObjectsOfType<TarantulaAI>()) burrows.Add(t.Home);
            foreach (Vector3 b in burrows)
                if (Close(at, b, BurrowNear)) { spot = b; what = "burrow"; return true; }
            if (c == CauseOfDeath.Gunshots)
                foreach (Turret g in UnityEngine.Object.FindObjectsOfType<Turret>())
                    if (Vector3.Distance(at, g.transform.position) < TurretFar) { what = "turret"; return true; }
            if (c == CauseOfDeath.Blast)
                foreach (Landmine m in UnityEngine.Object.FindObjectsOfType<Landmine>())
                    if (Close(at, m.transform.position, MineNear)) { spot = m.transform.position; what = "mine"; return true; }
            what = null; return false;
        }

        // level with each other and within 'range' on the ground plane
        internal static bool Close(Vector3 a, Vector3 b, float range)
        {
            return Mathf.Abs(a.y - b.y) < SameFloor && new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < range * range;
        }

        // ---- the BOB page (BobLearnt.cs, host) ----
        internal static List<string> PageLines()
        {
            var lines = new List<string>();
            if (SpiderPet.Named && SpiderSchool.Knows(Lesson)) lines.Add(Lesson.Page);
            return lines;
        }

        // ---- the pose on the other games ----
        internal static void Send(ulong spider, float seconds)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (var w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider); w.WriteValueSafe(seconds);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-DANGER] message not sent: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
                ulong spider; float seconds;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out seconds);
                JumpingSpiderAI a = Net.Find<EnemyAI>(spider, true) as JumpingSpiderAI;
                if (a != null) a.Alarm(seconds);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-DANGER] message failed: " + e.Message); }
        }
    }

    public partial class JumpingSpiderAI
    {
        private float alarmUntil, nextDangerLook;
        private Vector3 dangerAt;                    // host: the spot he is rearing at

        internal void Alarm(float seconds) { alarmUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f); }

        // every game: rearing now (standing, or on a head)
        private bool DangerShown
        {
            get { return Time.time < alarmUntil && !isEnemyDead && (mood == Mood.Calm || mood == Mood.Greet || mood == Mood.Latch); }
        }

        // host: rearing on the ground, so he stays put and faces the spot
        private bool DangerStands { get { return DangerShown && mood != Mood.Latch; } }

        // host, from AttackUpdate after the rescues and first aid. True = the warning has this frame.
        private bool DangerUpdate()
        {
            if (DangerStands) return true;
            if (Time.time < nextDangerLook) return false;
            nextDangerLook = Time.time + 0.5f;
            bool riding = mood == Mood.Latch;
            if (!(riding || mood == Mood.Calm || mood == Mood.Greet) || SpiderDanger.Spots.Count == 0 || Time.time < alarmUntil) return false;
            if (!SpiderPet.Is(this) || stowed || stunNormalizedTimer > 0f || !SpiderSchool.Knows(SpiderDanger.Lesson)) return false;
            if (!riding && (agent == null || !agent.enabled || !agent.isOnNavMesh)) return false;
            foreach (SpiderDanger.Spot spot in SpiderDanger.Spots)
            {
                if (Time.time < spot.Next) continue;
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead || !SpiderDanger.Close(p.transform.position, spot.At, SpiderDanger.Near)) continue;
                    if (Vector3.Distance(p.transform.position, transform.position) > SpiderDanger.FromHim) continue;
                    spot.Next = Time.time + SpiderDanger.Rest;
                    dangerAt = spot.At;
                    Alarm(SpiderDanger.Show);
                    SpiderDanger.Send(NetworkObjectId, SpiderDanger.Show);
                    Plugin.Dbg("[HTD-DANGER] " + SpiderPet.Name + " rears up: " + p.playerUsername + " is close to the " + spot.What + " spot" + (riding ? " (from their head)." : "."));
                    if (riding) return false;
                    watching = null; hopping = false; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                    agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
                    return true;
                }
            }
            return false;
        }
    }
}
