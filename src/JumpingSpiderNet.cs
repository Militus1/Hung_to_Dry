// The net throw: after the named jumping spider has watched the ogre-faced spider net the crew a few times, it has worked out how to
// do it. It throws a net over a monster that is going for the crew (never a player): the monster is blinded and slowed for a few
// seconds, then there is a long wait before the next net. It is NOT stunned: a stunned enemy does no touch damage, and two of them
// should still be dangerous up close (a netted butler turns on the spot stabbing, a netted nutcracker fires blind at whoever touches it).
// Big monsters shrug it off, and the ghost girl and the coil-head are not netted at all.
// The host decides who is netted and tells every game; blinding has to run everywhere (the Nutcracker looks for the player on each
// player's own game). Speed, spin and shots are the enemy's owner's job. Log tag [HTD-NET].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BobNet
    {
        internal const string Name = "HungToDry.BobNet";

        // the lesson (JumpingSpiderSchool.cs keeps the count and saves it): three nets seen. Not one of the first aid lessons.
        internal static readonly SpiderSchool.Trick Lesson = new SpiderSchool.Trick("net", "The net throw", 3, false);
        private static ConfigEntry<bool> knowsAlready;

        internal static bool Knows { get { return (knowsAlready != null && knowsAlready.Value) || Lesson.Seen >= Lesson.Watches; } }   // never from moons alone

        // host: the ogre's net has just landed on that player
        private static void Saw(PlayerControllerB victim)
        {
            // two lessons in one sight: the net throw, and (with a web patch learnt) how to wrap a wound
            bool net = On && !Knows;
            bool wrap = SpiderMedic.Enabled && SpiderSchool.Knows(SpiderSchool.Plain) && !SpiderSchool.Knows(SpiderSchool.Wrap);
            if (!SpiderPet.Named || (!net && !wrap)) return;
            if (!SpiderSchool.Watches(victim)) { Plugin.Dbg("[HTD-NET] a net on player " + victim.playerClientId + " that he did not see."); return; }
            if (wrap) SpiderSchool.Saw(SpiderSchool.Wrap);
            if (net) SpiderSchool.Saw(Lesson);
        }

        // the BOB page (BobLearnt.cs, host). null = switched off
        internal static List<string> PageLines()
        {
            if (!On) return null;
            var lines = new List<string>();
            if (SpiderPet.Named && Knows) lines.Add(Lesson.Page);
            return lines;
        }

        // tuning, live with the kit on the host
        internal static float Range = 10f;          // m, mouth to monster
        internal static float Seconds = 7f;         // s a net blinds and slows
        internal static float ButlerSeconds = 5f;   // s a netted butler spins and stabs
        internal static float Cooldown = 60f;       // s between two nets
        internal static float SlowSpeed = 1.5f;     // m/s at most while netted
        internal static float StabReach = 2f, StabEvery = 0.8f, SpinDegrees = 300f;
        internal static float TouchReach = 1.3f;    // m: this close to a netted nutcracker and it fires
        internal static float HoldMost = 5f;        // s he stands in the open waiting for one monster to come into range
        internal static float HoldAgain = 30f;      // s before he will stand waiting for that same one again

        private static ConfigEntry<bool> enabled;
        internal static bool On { get { return enabled != null && enabled.Value; } }

        internal static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Jumping", "PetNet", true,
                "The named jumping spider can learn to throw a net. Host's setting.");
            knowsAlready = c.Bind("Jumping", "PetNetKnowsAlready", false,
                "The named jumping spider can throw a net from the start. Off: it has to learn it. Host's setting.");
        }

        internal sealed class Netted
        {
            internal EnemyAI Enemy;
            internal float Until, Born, NextStab, NextShot, SpeedBefore;
            internal GameObject Mesh; internal Mesh Shape;
            internal Vector3 From;
        }

        private static readonly Dictionary<ulong, Netted> netted = new Dictionary<ulong, Netted>();
        private static readonly List<ulong> over = new List<ulong>();
        private static readonly HashSet<int> onHead = new HashSet<int>();    // host: players under an ogre net at the last look
        private static BobNetRunner runner;
        private static float nextLook;

        internal static bool IsNetted(EnemyAI e) { return e != null && netted.Count > 0 && netted.ContainsKey(e.NetworkObjectId); }
        internal static int Count { get { return netted.Count; } }

        // every game, once a frame (Plugin's tick)
        internal static void Tick()
        {
            if (!Net.IsHost || (!On && SpiderSchool.Knows(SpiderSchool.Wrap)) || Time.time < nextLook) return;
            nextLook = Time.time + 0.25f;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.allPlayerScripts == null) return;
            for (int slot = 0; slot < s.allPlayerScripts.Length; slot++)
            {
                if (!OgreNet.IsNetted(s.allPlayerScripts[slot])) onHead.Remove(slot);
                else if (onHead.Add(slot)) Saw(s.allPlayerScripts[slot]);
            }
        }

        // ---- who is worth a net (host) ----
        internal static bool ShrugsOff(EnemyAI e)
        {
            // SpringManAI: only the players' eyes hold a coil-head back, a net would slow it (Militus, 24 Dec)
            return e is ForestGiantAI || e is RadMechAI || e is SandWormAI || e is GiantKiwiAI || e is DressGirlAI || e is JumpingSpiderAI || e is SpringManAI;
        }

        private static bool Living(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead; }

        private static bool PlayerWithin(Vector3 at, float range)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (Living(p) && Vector3.Distance(p.transform.position, at) < range) return true;
            return false;
        }

        // is it going for someone? threat = one of the big or nasty ones (JumpingSpiderHide.cs)
        internal static bool GoingForCrew(EnemyAI e, bool threat)
        {
            if (e is ButlerEnemyAI) return e.currentBehaviourStateIndex == 2;      // only one that is already stabbing: a calm one is left alone
            if (e is NutcrackerEnemyAI)                                             // 1 = popped up to look around, 2 = shooting
                return (e.currentBehaviourStateIndex == 1 || e.currentBehaviourStateIndex == 2) && PlayerWithin(e.transform.position, 15f);
            PlayerControllerB t = e.targetPlayer;
            if (!Living(t) || Vector3.Distance(t.transform.position, e.transform.position) > 20f) return false;
            return e.movingTowardsTargetPlayer || (threat && e.currentBehaviourStateIndex > 0);
        }

        // ---- throwing it (host decides) ----
        internal static void Throw(JumpingSpiderAI from, EnemyAI target)
        {
            float seconds = target is ButlerEnemyAI ? ButlerSeconds : Seconds;
            Plugin.Dbg("[HTD-NET] throws a net over " + target.enemyType.enemyName + " " + target.NetworkObjectId + " (state " + target.currentBehaviourStateIndex + ") for " + seconds.ToString("0.0") + " s.");
            Add(from, target, seconds);
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(from.NetworkObjectId); w.WriteValueSafe(target.NetworkObjectId); w.WriteValueSafe(seconds);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-NET] could not tell the others about the net: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
                ulong spider, target; float seconds;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out target); reader.ReadValueSafe(out seconds);
                EnemyAI e = Net.Find<EnemyAI>(target);
                if (e == null) return;
                JumpingSpiderAI from; JumpingSpiderAI.All.TryGetValue(spider, out from);
                Plugin.Dbg("[HTD-NET] a net lands on " + e.enemyType.enemyName + " " + target + " for " + seconds.ToString("0.0") + " s.");
                Add(from, e, Mathf.Clamp(seconds, 0.5f, 30f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-NET] net message failed: " + e.Message); }
        }

        private static void Add(JumpingSpiderAI from, EnemyAI target, float seconds)
        {
            if (runner == null)
            {
                GameObject g = new GameObject("HungToDry_BobNet");
                UnityEngine.Object.DontDestroyOnLoad(g);
                runner = g.AddComponent<BobNetRunner>();
            }
            Netted old;
            if (netted.TryGetValue(target.NetworkObjectId, out old)) Drop(old);
            netted[target.NetworkObjectId] = new Netted
            {
                Enemy = target, Born = Time.time, Until = Time.time + seconds,
                SpeedBefore = target.agent != null ? target.agent.speed : 0f,
                From = from != null ? from.MouthPoint() : target.transform.position + Vector3.up * 2f
            };
        }

        private static void Drop(Netted n)
        {
            if (n.Mesh != null) UnityEngine.Object.Destroy(n.Mesh);
            if (n.Shape != null) UnityEngine.Object.Destroy(n.Shape);
            EnemyAI e = n.Enemy;
            // some enemies set their speed only when their state changes: give it back if it still carries our cap
            if (e != null && e.IsOwner && !e.isEnemyDead && e.agent != null && e.agent.enabled && Mathf.Approximately(e.agent.speed, SlowSpeed) && n.SpeedBefore > SlowSpeed)
                e.agent.speed = n.SpeedBefore;
        }

        // every game, after all the enemies have had their Update
        internal static void Late()
        {
            if (netted.Count == 0) return;
            over.Clear();
            foreach (KeyValuePair<ulong, Netted> kv in netted)
            {
                Netted n = kv.Value;
                if (n.Enemy == null || n.Enemy.isEnemyDead || Time.time >= n.Until) { over.Add(kv.Key); continue; }
                try { Hamper(n); Drape(n); }
                catch (Exception e) { Plugin.Log.LogWarning("[HTD-NET] " + e.Message); over.Add(kv.Key); }
            }
            foreach (ulong id in over)
            {
                Netted n = netted[id];
                netted.Remove(id);
                Drop(n);
                Plugin.Dbg("[HTD-NET] the net on " + id + " is gone.");
            }
        }

        private static void Hamper(Netted n)
        {
            EnemyAI e = n.Enemy;
            ButlerEnemyAI butler = e as ButlerEnemyAI;
            if (butler != null) { Stabbing(n, butler); return; }
            if (!e.IsOwner) return;
            if (e.agent != null && e.agent.enabled && e.agent.speed > SlowSpeed) e.agent.speed = SlowSpeed;
            NutcrackerEnemyAI nut = e as NutcrackerEnemyAI;
            if (nut != null && Time.time >= n.NextShot && nut.gun != null && nut.gun.shellsLoaded > 0 && Touched(e.transform.position, TouchReach))
            {
                n.NextShot = Time.time + 2f;
                Plugin.Dbg("[HTD-NET] someone bumps into the netted nutcracker: it fires blind.");
                nut.FireGunServerRpc();
            }
        }

        private static bool Touched(Vector3 at, float reach)
        {
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Living(p)) continue;
                Vector3 to = p.transform.position - at;
                if (Mathf.Abs(to.y) < 2f && new Vector2(to.x, to.z).magnitude < reach) return true;
            }
            return false;
        }

        // the netted butler: stands, turns, and cuts whoever is in reach (each player's own game decides about that player)
        private static void Stabbing(Netted n, ButlerEnemyAI butler)
        {
            if (butler.IsOwner)
            {
                if (butler.agent != null && butler.agent.enabled) butler.agent.speed = 0f;
                butler.transform.Rotate(0f, SpinDegrees * Time.deltaTime, 0f, Space.World);
            }
            if (Time.time < n.NextStab) return;
            n.NextStab = Time.time + StabEvery;
            butler.creatureAnimator.SetTrigger("Stab");
            if (butler.enemyType.audioClips.Length > 0) butler.creatureSFX.PlayOneShot(butler.enemyType.audioClips[0]);
            PlayerControllerB me = StartOfRound.Instance.localPlayerController;
            if (!Living(me)) return;
            Vector3 to = me.transform.position - butler.transform.position;
            if (Mathf.Abs(to.y) >= 2f || new Vector2(to.x, to.z).magnitude >= StabReach) return;
            if (!ClearBetween(butler.transform.position + Vector3.up, me.transform.position + Vector3.up)) return;
            me.DamagePlayer(10, true, true, CauseOfDeath.Stabbing);
        }

        // nothing solid and no shut door between them. A facility door's panel is on layer 9 (InteractableObject), which the level
        // mask leaves out; on that layer only a shut door counts (as the ogre-faced spider does it, OgreSpiderAI.ClearTo).
        private static bool ClearBetween(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) && !ShutDoorBetween(from, to);
        }

        private static float nextDoorSay;

        // Only the shut-door half of the check, for callers that keep their own wall mask or have none.
        internal static bool ShutDoorBetween(Vector3 from, Vector3 to, string what = null)
        {
            Vector3 d = to - from;
            foreach (RaycastHit h in Physics.RaycastAll(from, d.normalized, d.magnitude, 1 << 9, QueryTriggerInteraction.Ignore))
            {
                DoorLock door = h.collider.GetComponentInParent<DoorLock>();
                if (door == null && h.collider.transform.parent != null) door = h.collider.transform.parent.GetComponentInChildren<DoorLock>();
                if (door == null || door.isDoorOpened) continue;
                if (what != null && Time.time >= nextDoorSay) { nextDoorSay = Time.time + 2f; Plugin.Log.LogInfo("[SHUTDOOR] " + what + " stopped by a shut door."); }
                return true;
            }
            return false;
        }

        // ---- the look: the ogre's own net, flung from the mouth and then draped over the head ----
        private static void Drape(Netted n)
        {
            if (n.Mesh == null)
            {
                n.Mesh = new GameObject("HungToDry_bobnet_mesh");
                n.Shape = new Mesh { name = "HungToDry bob net" }; n.Shape.MarkDynamic();
                n.Shape.vertices = new Vector3[9];
                Vector2[] uv = new Vector2[9];
                for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) uv[j * 3 + i] = new Vector2(i * 0.5f, j * 0.5f);
                n.Shape.uv = uv;
                int[] tr = new int[2 * 4 * 6]; int k = 0;
                for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                {
                    int a = j * 3 + i, b = a + 1, c = a + 3, d = a + 4;
                    tr[k++] = a; tr[k++] = c; tr[k++] = b; tr[k++] = b; tr[k++] = c; tr[k++] = d;
                    tr[k++] = a; tr[k++] = b; tr[k++] = c; tr[k++] = b; tr[k++] = d; tr[k++] = c;
                }
                n.Shape.triangles = tr;
                n.Mesh.AddComponent<MeshFilter>().sharedMesh = n.Shape;
                MeshRenderer r = n.Mesh.AddComponent<MeshRenderer>();
                r.sharedMaterial = OgreSpiderModel.ClothMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            EnemyAI e = n.Enemy;
            Vector3 head = e.eye != null ? e.eye.position : e.transform.position + Vector3.up * 1.8f;
            float fly = Mathf.Clamp01((Time.time - n.Born) / 0.25f);
            Vector3 centre = Vector3.Lerp(n.From, head + Vector3.up * 0.2f, fly);
            float half = Mathf.Lerp(0.1f, 0.55f, fly), hang = 0.6f * fly;
            Quaternion turn = Quaternion.Euler(0f, e.transform.eulerAngles.y, 0f);
            Vector3[] v = new Vector3[9];
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    float x = i - 1f, z = j - 1f;
                    float fall = (x * x + z * z) * 0.5f;           // 0 in the middle, 1 at the corners
                    v[j * 3 + i] = centre + turn * new Vector3(x * half, -hang * fall, z * half);
                }
            n.Shape.vertices = v; n.Shape.RecalculateNormals(); n.Shape.RecalculateBounds();
        }
    }

    internal class BobNetRunner : MonoBehaviour
    {
        private void LateUpdate() { BobNet.Late(); }
    }

    public partial class JumpingSpiderAI
    {
        private float netReady, nextNetLook;
        private readonly Dictionary<ulong, float> netWaits = new Dictionary<ulong, float>();   // by monster: when he first stood waiting for it

        // the net is charged and he is free to throw it
        private bool NetFree
        {
            get
            {
                if (!BobNet.On || !Bob || Time.time < netReady) return false;
                if ((mood != Mood.Calm && mood != Mood.Latch && mood != Mood.Perch) || Jumping || Recalled || stunNormalizedTimer > 0f) return false;
                return medicFor == null && medicBoss == null && rescueFor == null && guardFor == null && foe == null && waitFor == null;   // else somebody needs him
            }
        }

        // may he throw at this one, range and sight aside
        private bool WorthANet(EnemyAI e, bool threat)
        {
            return !BobNet.ShrugsOff(e) && !BobNet.IsNetted(e) && e.stunNormalizedTimer <= 0f && BobNet.GoingForCrew(e, threat);
        }

        private bool InNetSight(EnemyAI e) { return Sees(e.transform.position + Vector3.up * 1.2f); }

        // On foot, asked before he hides from that threat (JumpingSpiderHide.cs). True = not yet: it is going for the crew and his
        // net is charged, so he stands until it is in range and throws (NetUpdate), then hides. In range but out of sight, he hides,
        // and so he does if it has not come into range after a while.
        private bool NetFirst(EnemyAI e)
        {
            if (mood != Mood.Calm || !NetFree || !BobNet.Knows || !WorthANet(e, true)) return false;
            return Vector3.Distance(MouthPoint(), e.transform.position) < BobNet.Range ? InNetSight(e) : StillWaiting(e.NetworkObjectId);
        }

        private bool StillWaiting(ulong monster)
        {
            float since;
            if (!netWaits.TryGetValue(monster, out since) || Time.time - since >= BobNet.HoldAgain) netWaits[monster] = since = Time.time;
            return Time.time - since < BobNet.HoldMost;
        }

        // Host, every frame, from AttackUpdate. True = it has just thrown a net.
        private bool NetUpdate()
        {
            if (Time.time < nextNetLook || !NetFree) return false;
            nextNetLook = Time.time + 0.3f;
            if (!BobNet.Knows || RoundManager.Instance == null) return false;
            Vector3 mouth = MouthPoint();
            EnemyAI best = null; float bd = BobNet.Range;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (e == null || e.isEnemyDead || e.isOutside != isOutside) continue;
                float d = Vector3.Distance(mouth, e.transform.position);
                if (d >= bd || !WorthANet(e, IsThreat(e)) || !InNetSight(e)) continue;
                bd = d; best = e;
            }
            if (best == null) return false;
            if (mood == Mood.Calm)          // on the ground he turns to it; riding or perched he throws from where he sits
            {
                Vector3 face = best.transform.position - transform.position; face.y = 0f;
                if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face, Vector3.up);
                if (agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.velocity = Vector3.zero; }
                nextMove = Time.time + 1f;
            }
            BobNet.Throw(this, best);
            netReady = Time.time + BobNet.Cooldown * SpiderManners.NetRest;
            SpiderManners.Did("net");
            return true;
        }
    }

    // ---- the blinding (every game): a netted monster sees nobody ----
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.CheckLineOfSightForPosition))]
    internal static class NettedSeesNoSpotPatch
    {
        private static void Postfix(EnemyAI __instance, ref bool __result) { if (__result && BobNet.IsNetted(__instance)) __result = false; }
    }

    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.CheckLineOfSightForPlayer))]
    internal static class NettedSeesNoPlayerPatch
    {
        private static void Postfix(EnemyAI __instance, ref PlayerControllerB __result) { if (BobNet.IsNetted(__instance)) __result = null; }
    }

    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.CheckLineOfSightForClosestPlayer))]
    internal static class NettedSeesNoClosestPatch
    {
        private static void Postfix(EnemyAI __instance, ref PlayerControllerB __result) { if (BobNet.IsNetted(__instance)) __result = null; }
    }

    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.GetAllPlayersInLineOfSight))]
    internal static class NettedSeesNoPlayersPatch
    {
        private static void Postfix(EnemyAI __instance, ref PlayerControllerB[] __result) { if (BobNet.IsNetted(__instance)) __result = null; }
    }

    [HarmonyPatch(typeof(NutcrackerEnemyAI), nameof(NutcrackerEnemyAI.CheckLineOfSightForLocalPlayer))]
    internal static class NettedNutcrackerBlindPatch
    {
        private static void Postfix(NutcrackerEnemyAI __instance, ref bool __result) { if (__result && BobNet.IsNetted(__instance)) __result = false; }
    }

    // a netted nutcracker does not kick: it fires instead (BobNet.Hamper)
    [HarmonyPatch(typeof(NutcrackerEnemyAI), nameof(NutcrackerEnemyAI.OnCollideWithPlayer))]
    internal static class NettedNutcrackerNoKickPatch
    {
        private static bool Prefix(NutcrackerEnemyAI __instance) { return !BobNet.IsNetted(__instance); }
    }

    // a netted butler's cuts come from the spin only (BobNet.Stabbing), or one touching him would be cut twice
    [HarmonyPatch(typeof(ButlerEnemyAI), nameof(ButlerEnemyAI.OnCollideWithPlayer))]
    internal static class NettedButlerStabPatch
    {
        private static bool Prefix(ButlerEnemyAI __instance) { return !BobNet.IsNetted(__instance); }
    }
}
