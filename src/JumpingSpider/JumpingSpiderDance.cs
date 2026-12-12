// The jumping spider dances. A player doing the dance emote in front of it gets a partner for a few seconds; a boombox playing nearby
// sets it off on a dance of its own (after the peacock spider: abdomen up and wagging, third legs waving). Each of the two has its own
// five-minute rest. The host decides and announces it as a mood; every game draws the steps (JumpingSpiderLife.cs and ...Legs.cs).
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // what both the creature and the stowaway need to know
    internal static class SpiderDancing
    {
        internal const byte None = 0, Partner = 1, Jam = 2;

        // The game tells the other players that somebody is emoting but not which emote (the pose reaches them as bare animation), so each
        // game tells the host while its own player is doing the dance.
        internal const string DancerName = "HungToDry.JumpingSpiderDancer";
        private static readonly System.Collections.Generic.Dictionary<ulong, float> Told = new System.Collections.Generic.Dictionary<ulong, float>();
        private static float nextTell; private static bool telling;

        private static bool OwnDance(PlayerControllerB p)
        {
            return p.performingEmote && p.playerBodyAnimator != null && p.playerBodyAnimator.GetInteger("emoteNumber") == 1;          // 1 = the dance, 2 = pointing
        }

        internal static bool Dancing(PlayerControllerB p)
        {
            if (p == null || !p.isPlayerControlled || p.isPlayerDead) return false;
            if (GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController) return OwnDance(p);
            float when;
            // a joiner says so every 0.4 s while dancing (Tick), so nothing for 1.5 s means they have stopped
            return p.performingEmote && Told.TryGetValue(p.actualClientId, out when) && Time.time - when < 1.5f && Time.time >= when;
        }

        // every frame (the runner): on a joined game, tell the host while this player dances, and once when they stop
        internal static void Tick()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.IsServer || !nm.IsConnectedClient || nm.CustomMessagingManager == null) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool now = me != null && me.isPlayerControlled && !me.isPlayerDead && OwnDance(me);
            if (now == telling && (!now || Time.time < nextTell)) return;
            telling = now; nextTell = Time.time + 0.4f;
            using (var w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(now);
                nm.CustomMessagingManager.SendNamedMessage(DancerName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        internal static void OnDancer(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                bool now; reader.ReadValueSafe(out now);
                if (now) Told[sender] = Time.time; else Told.Remove(sender);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Jumping Spider dancer message failed: " + e.Message); }
        }

        private static BoomboxItem[] boxes = new BoomboxItem[0];
        private static float nextFind;

        // the nearest boombox that is playing within range of a spot (looked for afresh once a second)
        internal static BoomboxItem Music(Vector3 at, float range)
        {
            if (Time.time >= nextFind || nextFind > Time.time + 1f) { nextFind = Time.time + 1f; boxes = Object.FindObjectsOfType<BoomboxItem>(); }
            BoomboxItem best = null; float bd = range;
            foreach (BoomboxItem b in boxes)
            {
                if (b == null || !b.isPlayingMusic) continue;
                float d = Vector3.Distance(b.transform.position, at);
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }
    }

    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit on the host: 'set JumpingSpiderAI.DanceCooldown 10'
        internal static float DanceCooldown = 300f;                          // 5 minutes, for each kind of dance
        internal static float DanceSeconds = 8f, JamSeconds = 10f;
        internal static float DanceRange = 7f, DanceAngle = 70f, JamRange = 9f;
        private const float DanceNotice = 0.6f, DanceGone = 1.2f;            // watched this long before joining in / gone this long ends it

        private float danceReadyAt, jamReadyAt, seenDancing, danceMissing, nextDanceLook;
        private PlayerControllerB dancer;
        private BoomboxItem jamBox;

        // hit: it is in no mood for either dance for a whole rest (and stays so if it gets aboard the ship meanwhile)
        internal float SoreUntil { get; private set; }
        private void NoDancingAfterHit() { SoreUntil = danceReadyAt = jamReadyAt = Time.time + DanceCooldown; seenDancing = 0f; }

        private bool InDance { get { return mood == Mood.Dance || mood == Mood.Jam; } }

        private PlayerControllerB DancerInFront()
        {
            if (StartOfRound.Instance == null) return null;
            Vector3 f = transform.forward; f.y = 0f;
            PlayerControllerB best = null; float bd = DanceRange;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!SpiderDancing.Dancing(p) || !Fair(p) || Avoiding(p)) continue;
                Vector3 to = p.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 3f) continue;
                to.y = 0f; float d = to.magnitude;
                if (d < bd && Vector3.Angle(f, to) <= DanceAngle && Clear(p)) { bd = d; best = p; }
            }
            return best;
        }

        private bool Hears(BoomboxItem b)
        {
            return !Physics.Linecast(transform.position + Vector3.up * 0.9f, b.transform.position + Vector3.up * 0.3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // Host, while calm or greeting. True = it has started to dance.
        private bool LookForDance()
        {
            if (Time.time < nextDanceLook) return false;
            nextDanceLook = Time.time + 0.2f;
            if (Time.time < fleeUntil || stunNormalizedTimer > 0f || agent == null || !agent.enabled || !agent.isOnNavMesh) { seenDancing = 0f; return false; }
            PlayerControllerB p = Time.time >= danceReadyAt ? DancerInFront() : null;
            if (p == null) seenDancing = 0f;
            else
            {
                if (seenDancing <= 0f) seenDancing = Time.time;
                else if (Time.time - seenDancing >= DanceNotice)
                {
                    victim = p; dancer = p; watching = p; danceReadyAt = Time.time + DanceCooldown;
                    StartDance(Mood.Dance);
                    Plugin.Dbg("Jumping Spider: dances with " + p.playerUsername + ".");
                    return true;
                }
                return false;                                               // about to join in: a boombox can wait
            }
            if (Time.time < jamReadyAt) return false;
            BoomboxItem b = SpiderDancing.Music(transform.position, JamRange);
            if (b == null || !Hears(b)) return false;
            jamBox = b; watching = null; jamReadyAt = Time.time + DanceCooldown;
            StartDance(Mood.Jam);
            Plugin.Dbg("Jumping Spider: dances to the boombox.");
            return true;
        }

        private void StartDance(Mood kind)
        {
            if (mood == Mood.Greet) greetReadyAt = Time.time + GreetCooldown;
            seenDancing = 0f; danceMissing = 0f; looking = null; hopping = false;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath();
            SetMood(kind);
        }

        private void DanceUpdate()
        {
            bool on;
            if (mood == Mood.Dance)
            {
                on = SpiderDancing.Dancing(dancer) && Fair(dancer) && Vector3.Distance(dancer.transform.position, transform.position) < DanceRange + 2f;
                watching = dancer;
            }
            else
            {
                on = jamBox != null && jamBox.isPlayingMusic && Vector3.Distance(jamBox.transform.position, transform.position) < JamRange + 3f;
                watching = null;
            }
            danceMissing = on ? 0f : danceMissing + Time.deltaTime;
            if (stunNormalizedTimer <= 0f && danceMissing < DanceGone && Time.time - moodAt < (mood == Mood.Dance ? DanceSeconds : JamSeconds)) return;
            if (mood == Mood.Dance) { ignored = dancer; ignoreSince = Time.time; }
            dancer = null; jamBox = null; watching = null; nextMove = 0f;
            SetMood(Mood.Calm);
            Plugin.Dbg("Jumping Spider: done dancing.");
        }
    }
}
