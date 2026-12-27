// Bob hears what the crew cannot see yet: indoors, a monster near him that is moving or sounding off while no player has it in view.
// He stops and stares toward it; if it is close he also gets low. A reaction only: nothing on screen. Host only; the turn reaches the
// other games with his movement, the low pose with its own small message. Log tag: [LISTEN].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderListen
    {
        internal const string Name = "HungToDry.JumperListen";
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetListens", true,
                "Indoors, your named jumping spider stops and stares toward a monster it can hear but nobody can see yet, and gets low if it is close.");
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != NetworkManager.ServerClientId) return;
                ulong id; bool low; reader.ReadValueSafe(out id); reader.ReadValueSafe(out low);
                JumpingSpiderAI a = JumpingSpiderAI.Find(id);
                if (a != null) a.ListenLow = low;
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }
    }

    public partial class JumpingSpiderAI
    {
        private const float HearRange = 18f, HearClose = 8f;       // metres
        private const float HearEvery = 1f, HearFor = 3f, HearRest = 6f, HearSame = 20f;
        private const float HearStirred = 0.4f;                    // it has moved this much since the last listen

        internal bool ListenLow;                                   // every game
        private EnemyAI heard;                                     // host: what he is staring toward (null: nothing)
        private Vector3 listenAt;
        private float listenLookAt, listenUntil, listenRestUntil, listenBeat;
        private readonly Dictionary<EnemyAI, Vector3> hearSpots = new Dictionary<EnemyAI, Vector3>();
        private readonly Dictionary<EnemyAI, float> heardBefore = new Dictionary<EnemyAI, float>();

        private bool ListenStaring { get { return heard != null && mood == Mood.Calm && Time.time - listenBeat < ClaimStale; } }   // (Update turns him to it)

        // every frame after AttackDraw (the hiding pose sets Duck there first)
        private void ListenDraw()
        {
            // host: the monster is gone or something else has him: up again, here and on the joiners
            if (IsOwner && ListenLow && Time.time - listenBeat > ClaimStale) ListenStop("something else took over");
            if (ListenLow && life != null && !isEnemyDead) life.Duck = Mathf.Max(life.Duck, 0.12f);
        }

        private void SetListenLow(bool low)
        {
            if (ListenLow == low) return;
            ListenLow = low;
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId); w.WriteValueSafe(low);
                    nm.CustomMessagingManager.SendNamedMessageToAll(SpiderListen.Name, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        private void ListenStop(string why)
        {
            SetListenLow(false);
            if (heard == null) return;
            Plugin.Dbg("[LISTEN] he stops (" + why + ").");
            heard = null; listenRestUntil = Time.time + HearRest;
        }

        // host, every AI interval (AttackInterval). True = it has dealt with this interval itself.
        private bool ListenInterval()
        {
            if (SpiderListen.On == null || !SpiderListen.On.Value) { ListenStop("switched off"); return false; }
            // (not LightCalm: that also stops for any dangerous monster nearby, which is what he is listening for)
            if (isOutside || !NoticeCalm() || runWhoSpeed > PlayerRuns) { ListenStop("something else"); return false; }
            if (Time.time >= listenLookAt)
            {
                if (Time.time - listenLookAt > HearEvery) hearSpots.Clear();     // not listening for a while: old spots say nothing
                listenLookAt = Time.time + HearEvery;
                Listen();
            }
            if (heard == null) return false;
            if (heard.isEnemyDead) { ListenStop("it is dead"); return false; }
            if (Time.time >= listenUntil) { ListenStop("long enough"); return false; }
            listenBeat = Time.time;
            LightStop("he heard something", LightShortRest);
            watching = null; looking = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; if (agent.hasPath) agent.ResetPath();
            nextHop = Mathf.Max(nextHop, Time.time + 2f);
            base.DoAIInterval();
            return true;
        }

        // once a second: the nearest thing that stirred out of everyone's sight (never the ghost girl: only the one she haunts
        // sees her, and his stare would give her away)
        private void Listen()
        {
            if (RoundManager.Instance == null) return;
            if (heard != null)                                      // still on it: keep the stare on it, and the pose to match
            {
                if (InSomeonesView(heard)) { ListenStop("they can see it"); return; }
                listenAt = heard.transform.position;
                SetListenLow(Vector3.Distance(listenAt, transform.position) < HearClose);
                return;
            }
            EnemyAI best = null; float bestD = HearRange;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (e == null || e.isEnemyDead || e.isOutside || e is JumpingSpiderAI || e is DressGirlAI || (e.enemyType != null && e.enemyType.isDaytimeEnemy)) continue;
                Vector3 at = e.transform.position;
                float d = Vector3.Distance(at, transform.position);
                if (d > HearRange) continue;
                if (!Stirs(e, at) || d >= bestD || Mathf.Abs(at.y - transform.position.y) > 6f) continue;
                float last;
                if (heardBefore.TryGetValue(e, out last) && Time.time - last < HearSame) continue;
                if (InSomeonesView(e)) continue;
                best = e; bestD = d;
            }
            if (best == null || Time.time < listenRestUntil) return;
            heard = best; heardBefore[best] = listenBeat = Time.time;
            listenAt = best.transform.position; listenUntil = Time.time + HearFor;
            SetListenLow(bestD < HearClose);
            Plugin.Dbg("[LISTEN] " + SpiderPet.Name + " hears " + (best.enemyType != null ? best.enemyType.enemyName : best.name) + " " + bestD.ToString("0") + " m away, unseen" + (ListenLow ? ": he gets low." : "."));
        }

        // has it moved since the last listen, or is it making a sound? (also notes where it is now, for the next listen)
        private bool Stirs(EnemyAI e, Vector3 at)
        {
            Vector3 was;
            bool moved = hearSpots.TryGetValue(e, out was) && Vector3.Distance(was, at) > HearStirred;
            hearSpots[e] = at;
            return moved || (e.creatureVoice != null && e.creatureVoice.isPlaying) || (e.creatureSFX != null && e.creatureSFX.isPlaying);
        }

        // is any living player looking its way with nothing solid between?
        private static bool InSomeonesView(EnemyAI e)
        {
            Vector3 it = e.transform.position + Vector3.up * 0.6f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !p.isInsideFactory || p.gameplayCamera == null) continue;
                Transform eyes = p.gameplayCamera.transform;
                Vector3 to = it - eyes.position;
                if (to.magnitude > 30f || Vector3.Angle(eyes.forward, to) > 60f) continue;
                if (!Physics.Linecast(eyes.position, it, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
