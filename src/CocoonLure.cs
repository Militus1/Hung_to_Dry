// A webbed victim hanging in the spider's web can still wriggle. Each press of the struggle key shakes the web; a few presses in a
// row make the silk hum, and a bunker spider that is not busy walks back to the cocoon to see what is moving, then stands under
// it for a while. This is a risk, not a rescue: the wriggling does not free the victim, it tells the spider where they are.
//
// Who does what:
// - The victim's own game reads the struggle key (like Cocoon.TickStruggle) and tells the host with one small named message.
// - The host counts presses in a short window, and when there are enough (and the cooldown is over) picks a spider to send:
//   the one that hung the victim if it is free, else the nearest free bunker spider within LureRange. It walks over using the
//   same per-frame steering override as Cocoon's go-back-for-the-cocoon walk (SpiderAvoidWeaponPatch.Hold / Release), stands under the
//   cocoon for LureStaySeconds (more shaking extends it) and then goes back to the game's own behaviour.
// - "Free" = alive, ours to steer (host owns it), searching (state 0), not carrying anyone, not a plain/infected or baby spider.
// - Nothing is drawn if a Bracken or loot bug is carrying the cocoon off.
using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class CocoonLure
    {
        internal const string Name = "HungToDry.CocoonShake";
        private static ConfigEntry<bool> Enabled;
        private static ConfigEntry<int> Presses;
        private static ConfigEntry<float> Range, Cooldown, StaySeconds;

        private const float Window = 4f;          // the presses must fall inside this many seconds
        private const float MinGap = 0.12f;       // a held key repeating faster than this does not count
        private static float lastSent;
        private static readonly Dictionary<int, List<float>> Shakes = new Dictionary<int, List<float>>();
        private static readonly Dictionary<int, float> LastLure = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> LastShake = new Dictionary<int, float>();
        private static readonly HashSet<SandSpiderAI> Busy = new HashSet<SandSpiderAI>();
        private static readonly Dictionary<SandSpiderAI, float> Failed = new Dictionary<SandSpiderAI, float>();   // a spider that did not move when sent: skipped until this time
        private const float FailedSkipSeconds = 15f;

        private static void Log(string s) { Plugin.Log.LogInfo("[COCOONLURE] " + s); }

        internal static void BindConfig(ConfigFile cfg)
        {
            Enabled = cfg.BindDoc("Defend", "StruggleDrawsSpider", true,
                "A victim hanging in the web can wriggle (the struggle key). A few wriggles shake the web and draw a free bunker spider back to the cocoon. Host decides.");
            Presses = cfg.BindDoc("Defend", "StruggleDrawPresses", 4,
                new ConfigDescription("Advanced. Struggle presses within 4 seconds that shake the web hard enough to draw a spider.", new AcceptableValueRange<int>(1, 20)));
            Range = cfg.BindDoc("Defend", "StruggleDrawRange", 45f,
                new ConfigDescription("Advanced. How far away (metres) a spider can feel the web shake. The spider that hung the victim counts at any distance up to twice this.", new AcceptableValueRange<float>(5f, 120f)));
            Cooldown = cfg.BindDoc("Defend", "StruggleDrawCooldown", 20f,
                new ConfigDescription("Advanced. Seconds before the same hanging victim can draw a spider again.", new AcceptableValueRange<float>(0f, 120f)));
            StaySeconds = cfg.BindDoc("Defend", "StruggleDrawStaySeconds", 8f,
                new ConfigDescription("Advanced. Seconds the spider waits under the cocoon once it gets there (more wriggling extends it).", new AcceptableValueRange<float>(1f, 60f)));
        }

        // ---- the victim's own game: every frame ----
        internal static void Tick()
        {
            if (Enabled == null || !Enabled.Value) return;
            GameNetworkManager gnm = GameNetworkManager.Instance;
            PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
            if (me == null || me.isPlayerDead) return;
            CocoonState s;
            if (!Cocoon.ActiveStates.TryGetValue((int)me.playerClientId, out s) || !s.Hung) return;
            if (me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen)) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb[Plugin.StruggleKey.Value].wasPressedThisFrame) return;
            SendPress(me);
        }

        // one press of the struggle key, from this game to the host (or straight into the host logic on the host)
        internal static void SendPress(PlayerControllerB me)
        {
            if (Time.time - lastSent < MinGap) return;
            lastSent = Time.time;
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { Shake((int)me.playerClientId); return; }
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(1, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)me.playerClientId);
                nm.CustomMessagingManager.SendNamedMessage(Name, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        // ---- host: a press arrives ----
        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte id; reader.ReadByteSafe(out id);
                StartOfRound sor = StartOfRound.Instance;
                int idx;
                // only the victim's own game may shake its cocoon
                if (sor == null || sor.ClientPlayerList == null || !sor.ClientPlayerList.TryGetValue(sender, out idx) || idx != id) return;
                Shake(id);
            }
            catch (Exception e) { Plugin.Log.LogError("[COCOONLURE] message failed: " + e); }
        }

        internal static void Shake(int id)
        {
            if (Enabled == null || !Enabled.Value) return;
            CocoonState s;
            if (!Cocoon.ActiveStates.TryGetValue(id, out s) || !s.Hung || s.Player == null || s.Player.isPlayerDead) return;
            if (s.Thief != null || s.BugThief != null) return; // being carried off: the web is not what moves
            float now = Time.time;
            LastShake[id] = now;
            List<float> recent;
            if (!Shakes.TryGetValue(id, out recent))
            {
                recent = new List<float>();
                Shakes[id] = recent;
            }
            recent.RemoveAll(t => now - t > Window);
            recent.Add(now);
            if (recent.Count < Presses.Value) return;
            float last;
            if (LastLure.TryGetValue(id, out last) && now - last < Cooldown.Value) return;
            Vector3 at;
            if (!CocoonPoint(s, out at)) return;
            SandSpiderAI spider = PickSpider(s, at);
            if (spider == null) { Log("player " + id + " shakes the web but no free spider is in range." + WhyNot()); return; }
            LastLure[id] = now;
            recent.Clear();
            Log("the web shakes: spider " + spider.NetworkObjectId + " (" + Vector3.Distance(spider.transform.position, at).ToString("0") + " m away) goes to player " + id + "'s cocoon.");
            CocoonRunner.Run(GoTo(s, spider, id, at));
        }

        // The point on the floor under the hanging cocoon.
        private static bool CocoonPoint(CocoonState s, out Vector3 p)
        {
            p = Vector3.zero;
            DeadBodyInfo body = s.StandIn;
            if (body == null && s.Player != null) body = s.Player.deadBody;
            if (body == null) return false;
            bool hasHip = body.bodyParts != null && body.bodyParts.Length > 5 && body.bodyParts[5] != null;
            Vector3 hip = hasHip ? body.bodyParts[5].transform.position : body.transform.position;
            // the cocoon hangs high: drop to the floor below it
            RaycastHit down;
            Vector3 floor = hip;
            if (Physics.Raycast(hip, Vector3.down, out down, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) floor = down.point;
            UnityEngine.AI.NavMeshHit hit;
            p = UnityEngine.AI.NavMesh.SamplePosition(floor, out hit, 6f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : floor;
            return true;
        }

        // Not chasing, carrying or wrapping. State 1 counts too: after it has hung a victim the game sends the spider "home" in state 1
        // with nothing in its legs, which is exactly when a victim is most likely to start wriggling.
        private static bool Idle(SandSpiderAI sp)
        {
            int state = sp.currentBehaviourStateIndex;
            return (state == 0 || state == 1) && sp.currentlyHeldBody == null && !sp.spoolingPlayerBody;
        }

        // Why this spider cannot be sent (also goes in the log); null = it is free.
        private static string Reason(SandSpiderAI sp)
        {
            if (sp == null) return "gone";
            if (sp.isEnemyDead) return "dead";
            if (!sp.IsOwner) return "owned by another game";
            if (PlainSpider.Is(sp)) return "another mod's spider (left alone)";
            if (Spiderling.Is(sp)) return "a hatchling";
            if (!Idle(sp)) return "busy (state " + sp.currentBehaviourStateIndex + (sp.currentlyHeldBody != null ? ", carrying" : "") + (sp.spoolingPlayerBody ? ", wrapping" : "") + ")";
            if (Busy.Contains(sp)) return "already answering a lure";
            if (Ceiling.Ambushing(sp)) return "waiting in its ceiling ambush (cannot walk)";
            if (Trapdoor.Ambushing(sp)) return "waiting in its burrow ambush (cannot walk)";
            if (SpiderAvoidWeaponPatch.Steered(sp)) return "already being steered (backing off from an armed victim, or walking to a cocoon)";
            float until;
            if (Failed.TryGetValue(sp, out until))
            {
                if (Time.time < until) return "did not move when sent last time (skipped for a while)";
                Failed.Remove(sp);
            }
            return null;
        }

        // for the log when nothing can be sent: each spider and why not
        private static string WhyNot()
        {
            string r = "";
            foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                r += " [spider " + sp.NetworkObjectId + ": " + (Reason(sp) ?? "free, but out of range or no walkable route") + "]";
            return r;
        }

        private static bool Free(SandSpiderAI sp) { return Reason(sp) == null; }

        private static SandSpiderAI PickSpider(CocoonState s, Vector3 at)
        {
            float range = Range.Value;
            SandSpiderAI own = s.Spider;
            if (Free(own) && Vector3.Distance(own.transform.position, at) <= range * 2f && Cocoon.SpiderCanWalkTo(own, at)) return own;
            SandSpiderAI best = null;
            float bestDistance = range;
            foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
            {
                if (!Free(sp)) continue;
                float d = Vector3.Distance(sp.transform.position, at);
                if (d >= bestDistance || !Cocoon.SpiderCanWalkTo(sp, at)) continue;
                best = sp;
                bestDistance = d;
            }
            return best;
        }

        // Walk to the cocoon, wait under it while the shaking goes on, then hand the spider back to the game.
        private static IEnumerator GoTo(CocoonState s, SandSpiderAI spider, int id, Vector3 at)
        {
            Busy.Add(spider);
            float t = 0f, stayUntil = -1f;
            Vector3 progressPos = spider.transform.position; float progressAt = Time.time;
            string end = "done";
            try
            {
                while (true)
                {
                    CocoonState cur;
                    if (spider == null || spider.isEnemyDead || !spider.IsOwner) { end = "spider gone"; break; }
                    if (!Cocoon.ActiveStates.TryGetValue(id, out cur) || cur != s || !s.Hung || s.Player == null || s.Player.isPlayerDead) { end = "victim freed or gone"; break; }
                    if (!Idle(spider)) { end = "spider got busy"; break; }
                    if (stayUntil < 0f)
                    {
                        if (t > 40f) { end = "took too long"; break; }
                        // Not getting anywhere (pinned by another of our poses, stuck, no path): give up, skip this spider for a while and
                        // give the cooldown back, so the shaking can send one that can come.
                        if (Time.time - progressAt >= 5f)
                        {
                            if (Vector3.Distance(spider.transform.position, progressPos) < 0.75f)
                            {
                                end = "not moving";
                                LastLure.Remove(id);
                                Failed[spider] = Time.time + FailedSkipSeconds;
                                break;
                            }
                            progressPos = spider.transform.position; progressAt = Time.time;
                        }
                        Vector3 p = spider.transform.position;
                        float flat = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(at.x, at.z));
                        if (flat < 3.2f) { stayUntil = Time.time + StaySeconds.Value; Log("the spider is under player " + id + "'s cocoon."); }
                        else Steer(spider, at, 5f);
                    }
                    else
                    {
                        float lastShake;
                        if (LastShake.TryGetValue(id, out lastShake)) stayUntil = Mathf.Max(stayUntil, lastShake + StaySeconds.Value);
                        if (Time.time >= stayUntil) break;
                        Steer(spider, spider.transform.position, 0f);   // stand still
                    }
                    t += 0.2f;
                    yield return new WaitForSeconds(0.2f);
                }
            }
            finally
            {
                Busy.Remove(spider);
                SpiderAvoidWeaponPatch.Release(spider);
            }
            Log("spider leaves the cocoon alone again (" + end + ").");
        }

        private static void Steer(SandSpiderAI spider, Vector3 dest, float speed)
        {
            spider.SetDestinationToPosition(dest, true);
            SpiderAvoidWeaponPatch.Hold(spider, dest, speed);
        }

        internal static void Forget() { Shakes.Clear(); LastLure.Clear(); LastShake.Clear(); Busy.Clear(); Failed.Clear(); }
    }
}
