// The named jumper's manners (Trello "Bob learns from praise and 'No, Bob'"). Mischief: riding, a front leg now and then crosses its
// rider's view while it finds its balance, and it drums on their helmet; sulking in the ship, it webs a piece of scrap to the floor.
// He also holds his front legs in their view till shaken off (JumpingSpiderVisor.cs).
// A pet or treat soon after something helpful makes it keener on that; holding the head-pet key says "no" to the mischief. It all
// changes slowly, fades a little each day and is saved in the favourite's blob. The host decides; every game draws.
// Nothing here hurts anyone: no mischief near a monster, on a ladder, in the air or to a hurt player, and webbed scrap stays aboard,
// keeps its value and can always be torn free (nothing about it is saved, so a reload frees it too).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class SpiderManners
    {
        internal const string Name = "HungToDry.Manners";
        private const byte MsgLeg = 1, MsgDrum = 2, MsgWeb = 3, MsgFree = 4, MsgNo = 5, MsgTear = 6;

        internal static ConfigEntry<bool> Mischief;

        // tuning, live with the kit (seconds, metres)
        internal static float LegMin = 25f, LegMax = 55f, LegFor = 1.1f, DrumMin = 40f, DrumMax = 90f;
        internal static float WebMin = 25f, WebMax = 45f, WebReach = 7f, MonsterNear = 12f, NoNear = 6f;
        internal static float PraiseWithin = 90f, ReactWithin = 10f, QuietAfterNo = 300f, TearSeconds = 2f;
        internal static int WebMost = 3;

        // ---- what has been taught (host, saved) ----
        // "drum" and "web": -90..0 or a little above for drum (how much more or less than usual). The helpful ones: 0..100, never
        // below 0, so a rescue is never worse than it is for a spider nobody has taught anything.
        private static readonly Dictionary<string, int> taught = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> steady = new Dictionary<string, int>();   // per crewmate: seconds ridden
        private static int day = -1;
        private static readonly string[] Helpful = { "net", "dig", "medic", "watch" };

        private static int Taught(string k) { int v; return taught.TryGetValue(k, out v) ? v : 0; }
        private static void Teach(string k, int by)
        {
            bool helpful = Array.IndexOf(Helpful, k) >= 0;
            int most = 0;
            if (helpful) most = 100;
            else if (k == "drum") most = 60;
            taught[k] = Mathf.Clamp(Taught(k) + by, helpful ? 0 : -90, most);
            Plugin.Dbg("[HTD-MANNERS] " + k + " is now " + taught[k]);
        }
        private static float Keen(string k) { return Mathf.Clamp01(Taught(k) / 100f); }
        private static float Often(string k) { return Mathf.Clamp(1f + Taught(k) / 100f, 0.1f, 1.6f); }

        // what the helpful behaviours multiply their own times and reaches by (1 = untaught)
        internal static float NetRest { get { return 1f - 0.4f * Keen("net"); } }
        internal static float DigHear { get { return 1f + 0.5f * Keen("dig"); } }
        internal static float DigTakes { get { return 1f - 0.3f * Keen("dig"); } }
        internal static float WeaveTakes { get { return 1f - 0.3f * Keen("medic"); } }
        internal static float StareAgain { get { return 1f - 0.4f * Keen("watch"); } }

        private static string lastAct = ""; private static float actAt = -999f, drumAt = -999f, quietUntil;
        private static bool praisedRide;
        private static float praisedAt = -1f;

        // host: it has just done something helpful; a pet or treat soon after is for that
        internal static void Did(string act) { if (Net.IsHost) { lastAct = act; actAt = Time.time; } }

        // host: petted or given a treat
        internal static void Praised(PlayerControllerB by)
        {
            if (!Net.IsHost || !SpiderPet.Named || SpiderGrudge.Against(by) || Time.time == praisedAt) return;
            praisedAt = Time.time;
            if (lastAct.Length > 0 && Time.time - actAt <= PraiseWithin) { Teach(lastAct, 12); lastAct = ""; praisedRide = true; }
            else if (Time.time - drumAt <= ReactWithin) { Teach("drum", 15); drumAt = -999f; }
        }

        internal static void Bind(ConfigFile c)
        {
            Mischief = c.BindDoc("Jumping", "JumpingSpiderMischief", true,
                "The named jumping spider gets up to mischief: riding on a head, a leg sometimes crosses its rider's view, it drums on their helmet and now and then holds its front legs across their view till they shake it off; when it is sulking it webs scrap to the ship floor (hold interact to tear it free). Pets, treats and telling it off change how it behaves over time (host).");
        }
        private static bool On { get { return Mischief != null && Mischief.Value; } }

        // ---- host: deciding ----
        private sealed class Ride { internal float LegAt, DrumAt, LastY, LastLeg; }
        private static readonly Dictionary<ulong, Ride> rides = new Dictionary<ulong, Ride>();
        private static float nextThink, webAt, nextResend, rideClock;
        private static int webbedThisSulk;

        internal static void Tick()
        {
            TickWebs();
            if (!Net.IsHost || Time.time < nextThink) return;
            float dt = Mathf.Min(1f, Time.time - rideClock); rideClock = Time.time;
            nextThink = Time.time + 0.2f;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || !SpiderPet.Named) return;
            Fade(s);
            if (Time.time >= nextResend)
            {
                nextResend = Time.time + 10f;                          // for anyone who joined since
                foreach (ulong id in new List<ulong>(webs.Keys)) SendWeb(id, Vector3.zero);
                foreach (ulong id in new List<ulong>(visors.Keys)) if (Covering(id)) Tell(MsgCover, id, CoverStart);
            }
            TickCovers();
            if (!On) { FreeAll(); rides.Clear(); return; }
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
            {
                if (a == null || a.isEnemyDead || !SpiderPet.Is(a)) continue;
                PlayerControllerB p = a.Rider;
                if (p == null) { rides.Remove(a.NetworkObjectId); continue; }
                RideThink(a.NetworkObjectId, p, dt, a.OnShoulder);
            }
            WebThink(s);
        }

        private static bool MonsterBy(Vector3 at, float range, IEnumerable<EnemyAI> among = null)
        {
            if (RoundManager.Instance == null) return false;
            foreach (EnemyAI e in among ?? RoundManager.Instance.SpawnedEnemies)
                if (e != null && !(e is JumpingSpiderAI) && !e.isEnemyDead && e.enemyType != null && !e.enemyType.isDaytimeEnemy
                    && (e.transform.position - at).sqrMagnitude < range * range) return true;
            return false;
        }

        // is this a moment a leg or a knock could do no harm? (each game asks again about its own player)
        private static bool Safe(PlayerControllerB p)
        {
            return p != null && p.isPlayerControlled && !p.isPlayerDead && !p.isClimbingLadder && !p.inSpecialInteractAnimation && !p.inVehicleAnimation
                && p.health >= 60 && !Cocoon.IsCocooned(p);
        }

        private static void RideThink(ulong id, PlayerControllerB p, float dt, bool onShoulder)
        {
            Ride r;
            if (!rides.TryGetValue(id, out r))
                rides[id] = r = new Ride { LegAt = Time.time + UnityEngine.Random.Range(LegMin, LegMax) * 0.5f, DrumAt = Time.time + UnityEngine.Random.Range(DrumMin, DrumMax) * 0.5f, LastY = p.transform.position.y };
            string key = SpiderFavourite.KeyOf(p);
            float had; steadyPart.TryGetValue(key, out had); had += dt;
            if (had >= 1f) { int sec; steady.TryGetValue(key, out sec); steady[key] = Mathf.Min(sec + (int)had, 100000); had -= (int)had; }
            steadyPart[key] = had;
            // a jump or a drop unsettles it
            float y = p.transform.position.y;
            if (Mathf.Abs(y - r.LastY) > 0.35f && Time.time - r.LastLeg > 12f && UnityEngine.Random.value < 0.3f) r.LegAt = Mathf.Min(r.LegAt, Time.time + 0.6f);
            r.LastY = y;
            if (Covering(id)) { r.LegAt = Mathf.Max(r.LegAt, Time.time + 8f); r.DrumAt = Mathf.Max(r.DrumAt, Time.time + 8f); return; }
            if (!Safe(p) || MonsterBy(p.transform.position, MonsterNear)) return;
            if (!onShoulder && CoverDue(dt))
            {
                HostCover(id, CoverStart);
                Plugin.Dbg("[HTD-MANNERS] holds his legs in " + p.playerUsername + "'s view");
                return;
            }
            int ridden; steady.TryGetValue(key, out ridden);
            float surer = 1f + Mathf.Min(3f, ridden / 600f);      // the longer it has ridden with them, the steadier
            if (Time.time >= r.LegAt)
            {
                r.LegAt = Time.time + UnityEngine.Random.Range(LegMin, LegMax) * surer; r.LastLeg = Time.time;
                byte side = (byte)UnityEngine.Random.Range(0, 2);
                Gesture(MsgLeg, id, side);
                Plugin.Dbg("[HTD-MANNERS] a leg across " + p.playerUsername + "'s view (rides with them " + ridden + " s)");
                r.DrumAt = Mathf.Max(r.DrumAt, Time.time + 4f);
                return;
            }
            if (praisedRide || Time.time >= r.DrumAt)
            {
                bool slow = SpiderGrudge.Any;
                r.DrumAt = Time.time + UnityEngine.Random.Range(DrumMin, DrumMax) / Often("drum");
                praisedRide = false; drumAt = Time.time;
                Gesture(MsgDrum, id, (byte)(slow ? 1 : 0));
                Plugin.Dbg("[HTD-MANNERS] drums on " + p.playerUsername + "'s helmet" + (slow ? ", slowly" : ""));
            }
        }
        private static readonly Dictionary<string, float> steadyPart = new Dictionary<string, float>();

        // one piece at a time, a few per sulk, while he sits in the ship in a mood
        private static void WebThink(StartOfRound s)
        {
            if (!SpiderGrudge.Any) { webbedThisSulk = 0; webAt = 0f; return; }
            if (!Stowaway.Home || Stowaway.Prop == null) return;
            if (webAt <= 0f) webAt = Time.time + UnityEngine.Random.Range(WebMin, WebMax) * 0.5f;
            if (Time.time < webAt || Time.time < quietUntil) return;
            webAt = Time.time + UnityEngine.Random.Range(WebMin, WebMax);
            if (webbedThisSulk >= Mathf.Max(1, Mathf.RoundToInt(WebMost * Often("web")))) return;
            Vector3 from = Stowaway.Prop.transform.position + Vector3.up * 0.3f;
            if (MonsterBy(from, MonsterNear)) return;
            // (he sits under the desk: look from a little way out toward the room)
            Vector3 toRoom = s.middleOfShipNode.position - from; toRoom.y = 0f;
            Vector3 look = from + Vector3.ClampMagnitude(toRoom, 0.8f) + Vector3.up * 0.3f;
            var near = new List<GrabbableObject>();
            foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
            {
                if (g == null || g.itemProperties == null || !g.itemProperties.isScrap || !g.isInShipRoom || !g.grabbable
                    || g.isHeld || g.isHeldByEnemy || g.isPocketed || g.deactivated || !g.IsSpawned || g is RagdollGrabbableObject
                    || g is Shovel || g is KnifeItem || g is ShotgunItem) continue;   // never a weapon: two seconds can matter
                Vector3 to = g.transform.position + Vector3.up * 0.15f;
                if ((to - from).sqrMagnitude > WebReach * WebReach || Physics.Linecast(look, to, s.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                near.Add(g);
            }
            if (near.Count == 0) return;
            GrabbableObject pick = near[UnityEngine.Random.Range(0, near.Count)];
            webbedThisSulk++;
            Web(pick.NetworkObjectId, from);
            if (!webs.ContainsKey(pick.NetworkObjectId)) return;   // (it failed, and said why in the log: nothing to announce)
            SendWeb(pick.NetworkObjectId, from);
            Net.Chat(SpiderPet.Name + " webs the " + pick.itemProperties.itemName + " to the floor.");
        }

        // host: "No" from this player
        private static void No(PlayerControllerB by)
        {
            if (by == null || !by.isPlayerControlled || by.isPlayerDead || !SpiderPet.Named) return;
            bool heard = false;
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
            {
                if (a == null || a.isEnemyDead || !SpiderPet.Is(a) || a.Rider == null) continue;
                if (a.Rider != by && (a.transform.position - by.transform.position).sqrMagnitude > NoNear * NoNear) continue;
                heard = true;
                Ride r;
                if (rides.TryGetValue(a.NetworkObjectId, out r)) r.DrumAt = Time.time + DrumMax / Often("drum");
                if (Time.time - drumAt <= ReactWithin) { Teach("drum", -25); drumAt = -999f; }
                if (coverUntold && (Covering(a.NetworkObjectId) || Time.time - coverOverAt <= ReactWithin)) { Teach("cover", -25); coverUntold = false; }
            }
            if (Stowaway.Home && Stowaway.Prop != null && SpiderGrudge.Any && (Stowaway.Prop.transform.position - by.transform.position).sqrMagnitude <= NoNear * NoNear)
            {
                heard = true;
                if (webbedThisSulk > 0 && Time.time >= quietUntil) Teach("web", -25);
                quietUntil = Time.time + QuietAfterNo;
            }
            if (heard) Net.Chat(by.playerUsername + ": \"No, " + SpiderPet.Name + "!\"");
        }

        // every game: the local player says it
        internal static void SayNo(PlayerControllerB me)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { No(me); return; }
            using (var w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(MsgNo);
                nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
            }
        }

        // ---- the gestures, every game ----
        private sealed class Move { internal byte Kind, Arg; internal float At, LookAt, Out; internal int Beat; }
        private static readonly Dictionary<ulong, Move> moves = new Dictionary<ulong, Move>();
        private static readonly float[] Happy = { 0f, 0.16f, 0.32f, 0.6f, 0.76f, 0.92f, 1.2f }, Slow = { 0f, 0.75f, 1.5f };

        private static void Gesture(byte kind, ulong id, byte arg)
        {
            moves[id] = new Move { Kind = kind, Arg = arg, At = Time.time };
            Tell(kind, id, arg);
        }

        // host: to every other game
        private static void Tell(byte kind, ulong id, byte arg)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
            using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(kind); w.WriteValueSafe(id); w.WriteValueSafe(arg);
                nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
        }

        // every game, while it sits on a head: move the two front feet (0 = left, 4 = right) from where they grip
        internal static void Feet(ulong id, PlayerControllerB p, Vector3[] feet)
        {
            Move m;
            if (!moves.TryGetValue(id, out m)) return;
            float t = Time.time - m.At;
            float[] beats = m.Arg == 1 ? Slow : Happy;
            float length = m.Kind == MsgLeg ? LegFor : beats[beats.Length - 1] + 0.3f;
            if (t > length || !Safe(p)) { moves.Remove(id); return; }
            // a monster turning up stops it at once, on every screen (all creatures: the spawn list is only filled on the host)
            if (m.Out <= 0f && Time.time >= m.LookAt)
            {
                m.LookAt = Time.time + 0.2f;
                if (MonsterBy(p.transform.position, MonsterNear, UnityEngine.Object.FindObjectsOfType<EnemyAI>())) { m.Out = Time.time; Plugin.Dbg("[HTD-MANNERS] stops: a monster near " + p.playerUsername); }
            }
            // a drum ends there; a leg across the view is drawn back over 0.15 s, so it does not jump back to its grip
            float fade = m.Out > 0f ? 1f - (Time.time - m.Out) / 0.15f : 1f;
            if (fade <= 0f || m.Out > 0f && m.Kind != MsgLeg) { moves.Remove(id); return; }
            if (m.Kind == MsgLeg) LegAcross(m.Arg, p, feet, t, length, fade);
            else Drum(m, p, feet, beats, t);
        }

        // one front leg (arg: 0 = left, 1 = right) reaches across the rider's view
        private static void LegAcross(byte arg, PlayerControllerB p, Vector3[] feet, float t, float length, float fade)
        {
            Vector3 up = p.transform.up, fwd = p.transform.forward, right = p.transform.right;
            int i = arg * 4; float side = arg == 0 ? -1f : 1f;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.25f, (length - t) / 0.35f)) * fade;
            bool mine = GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController && p.gameplayCamera != null;
            if (mine && !p.thisController.isGrounded) return;   // never across their view in the air (it shows if they land in time)
            Transform eye = mine ? p.gameplayCamera.transform : null;
            Vector3 before = mine ? eye.position + eye.forward * 0.3f + eye.right * (side * 0.07f) - eye.up * 0.03f
                                  : p.playerGlobalHead.position + fwd * 0.3f + right * (side * 0.07f) + up * 0.1f;
            feet[i] = Vector3.Lerp(feet[i], before, w);
        }

        // drumming: each beat one foot, turn about, lifted and brought down on the helmet
        private static void Drum(Move m, PlayerControllerB p, Vector3[] feet, float[] beats, float t)
        {
            Vector3 up = p.transform.up, fwd = p.transform.forward, right = p.transform.right;
            Vector3 head = p.playerGlobalHead.position;
            for (int k = 0; k < 2; k++)
            {
                float lift = 0f;
                for (int b = k; b < beats.Length; b += 2)
                {
                    float d = beats[b] - t;                                  // until it lands
                    if (d > 0f && d < 0.14f) lift = Mathf.Sin(Mathf.PI * d / 0.14f);
                }
                feet[k * 4] = head + up * (JumpingSpiderAI.GripHelmetUp + 0.04f + 0.14f * lift) + right * (k == 0 ? -0.09f : 0.09f) + fwd * 0.04f;
            }
            while (m.Beat < beats.Length && t >= beats[m.Beat]) { Knock(head + up * 0.25f, m.Arg == 1, m.Beat); m.Beat++; }
        }

        private static AudioClip knock; private static AudioSource knocker;
        // a finger-drum on a hollow shell, made in code like the hiss
        private static void Knock(Vector3 at, bool slow, int beat)
        {
            try
            {
                if (knock == null)
                {
                    const int Rate = 22050;
                    var s = new float[Rate / 8];
                    for (int i = 0; i < s.Length; i++)
                    {
                        float t = i / (float)Rate;
                        s[i] = 0.55f * Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 38f) * (Mathf.Sin(2f * Mathf.PI * 210f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 560f * t));
                    }
                    knock = AudioClip.Create("HungToDryHelmetKnock", s.Length, 1, Rate, false);
                    knock.SetData(s, 0);
                }
                if (knocker == null)
                {
                    knocker = new GameObject("HtdKnock").AddComponent<AudioSource>();
                    knocker.spatialBlend = 1f; knocker.minDistance = 1f; knocker.maxDistance = 14f; knocker.rolloffMode = AudioRolloffMode.Linear;
                    if (SoundManager.Instance != null && SoundManager.Instance.diageticMixer != null)
                    {
                        var groups = SoundManager.Instance.diageticMixer.FindMatchingGroups("Master");
                        if (groups.Length > 0) knocker.outputAudioMixerGroup = groups[0];
                    }
                }
                knocker.transform.position = at;
                if (slow) knocker.pitch = 0.65f;
                else knocker.pitch = beat % 2 == 0 ? 1f : 1.3f;
                knocker.PlayOneShot(knock, 0.8f);
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // ---- webbed scrap, every game ----
        private sealed class Webbed { internal GrabbableObject Item; internal GameObject All; internal InteractTrigger Trigger; }
        private static readonly Dictionary<ulong, Webbed> webs = new Dictionary<ulong, Webbed>();
        private static float nextHands;

        private static GrabbableObject ItemOf(ulong id)
        {
            NetworkManager nm = NetworkManager.Singleton; NetworkObject n;
            return nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.TryGetValue(id, out n) && n != null ? n.GetComponent<GrabbableObject>() : null;
        }

        private static LineRenderer Silk(Transform on, Material m, float width, params Vector3[] points)
        {
            var o = new GameObject("silk"); o.transform.SetParent(on, true);
            LineRenderer l = o.AddComponent<LineRenderer>();
            l.useWorldSpace = on == null;                      // on a web: local, so the strands move with it
            if (on != null) for (int i = 0; i < points.Length; i++) points[i] = o.transform.InverseTransformPoint(points[i]);
            l.positionCount = points.Length; l.SetPositions(points); l.generateLightingData = true;
            l.sharedMaterial = m; l.startWidth = width; l.endWidth = width;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            WebSilk.Dress(l, width, width);
            return l;
        }

        private static void Web(ulong id, Vector3 from)
        {
            if (webs.ContainsKey(id)) return;
            GrabbableObject g = ItemOf(id);
            if (g == null || g.isHeld) return;
            try
            {
                Bounds b = g.mainObjectRenderer != null ? g.mainObjectRenderer.bounds : new Bounds(g.transform.position, Vector3.one * 0.4f);
                var all = new GameObject("HtdWebbed");
                all.transform.position = b.center;
                all.transform.SetParent(g.transform.parent, true);   // rides with the ship, as the item does
                Material m = WebShotLine.SilkMaterial();
                if (m != null)
                {
                    float r = Mathf.Max(b.extents.x, b.extents.z) + 0.22f;
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k * Mathf.PI * 2f / 7f + (id % 6);
                        var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 foot = new Vector3(b.center.x, b.min.y + 0.01f, b.center.z) + way * r;
                        Vector3 top = new Vector3(b.center.x, b.max.y + 0.02f, b.center.z) - way * (r * 0.15f);
                        Vector3 mid = Vector3.Lerp(foot, top, 0.55f) + way * (r * 0.2f);
                        Silk(all.transform, m, 0.018f, foot, mid, top);
                    }
                    if (from != Vector3.zero) UnityEngine.Object.Destroy(Silk(null, m, 0.02f, from, b.center).gameObject, 0.5f);   // the shot
                }
                var t = new GameObject("TearTrigger");
                t.layer = LayerMask.NameToLayer("InteractableObject"); t.tag = "InteractTrigger";
                t.transform.SetParent(all.transform, false);
                BoxCollider c = t.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = b.size + Vector3.one * 0.25f;
                InteractTrigger it = t.AddComponent<InteractTrigger>();
                StartMatchLever lever = UnityEngine.Object.FindObjectOfType<StartMatchLever>();
                if (lever != null && lever.triggerScript != null) it.hoverIcon = lever.triggerScript.hoverIcon;
                it.hoverTip = "Tear the web off : [Hold E]"; it.disabledHoverTip = ""; it.interactable = true;
                it.holdInteraction = true; it.timeToHold = TearSeconds; it.oneHandedItemAllowed = true; it.twoHandedItemAllowed = true;
                it.onInteract = new InteractEvent(); it.onInteractEarly = new InteractEvent(); it.onInteractEarlyOtherClients = new InteractEvent();
                it.onStopInteract = new InteractEvent(); it.onCancelAnimation = new InteractEvent(); it.holdingInteractEvent = new InteractEventFloat();
                it.onInteract.AddListener(p => Tear(id));
                g.grabbable = false;
                webs[id] = new Webbed { Item = g, All = all, Trigger = it };
                Plugin.Dbg("[HTD-MANNERS] webbed " + g.itemProperties.itemName + " (" + id + ")");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MANNERS] could not web the scrap: " + e.Message); }
        }

        private static void Free(ulong id)
        {
            Webbed w;
            if (!webs.TryGetValue(id, out w)) return;
            webs.Remove(id);
            if (w.Item != null) w.Item.grabbable = true;
            if (w.All != null) UnityEngine.Object.Destroy(w.All);
            Plugin.Dbg("[HTD-MANNERS] web off " + id);
        }

        private static void FreeAll()
        {
            if (webs.Count == 0) return;
            foreach (ulong id in new List<ulong>(webs.Keys)) { Free(id); if (Net.IsHost) Send(MsgFree, id); }
        }

        internal static void Tear(ulong id)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;
            if (nm.IsServer) { Free(id); Send(MsgFree, id); }
            else Send(MsgTear, id);
        }

        // a knife cuts it at once; something that took it anyway (another mod, a destroyed item) clears the web
        private static void TickWebs()
        {
            if (webs.Count == 0 || Time.time < nextHands) return;
            nextHands = Time.time + 0.2f;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool knife = me != null && me.currentlyHeldObjectServer is KnifeItem;
            foreach (ulong id in new List<ulong>(webs.Keys))
            {
                Webbed w = webs[id];
                if (w.Item == null || w.Item.isHeld || w.Item.isHeldByEnemy || (Net.IsHost && !w.Item.isInShipRoom)) { Free(id); if (Net.IsHost) Send(MsgFree, id); continue; }
                if (w.Trigger != null) w.Trigger.timeToHold = knife ? 0.15f : TearSeconds;
            }
        }

        private static void Send(byte kind, ulong id)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(kind); w.WriteValueSafe(id);
                if (nm.IsServer) { if (nm.ConnectedClientsIds.Count > 1) nm.CustomMessagingManager.SendNamedMessageToAll(Name, w); }
                else nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
            }
        }

        private static void SendWeb(ulong id, Vector3 from)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
            using (var w = new FastBufferWriter(48, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(MsgWeb); w.WriteValueSafe(id); w.WriteValueSafe(from);
                nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (StartOfRound.Instance == null) return;
                byte kind; reader.ReadValueSafe(out kind);
                if (Net.IsHost) { FromJoiner(sender, reader, kind); return; }
                if (sender != NetworkManager.ServerClientId) return;
                ulong id; reader.ReadValueSafe(out id);
                if (kind == MsgLeg || kind == MsgDrum) { byte arg; reader.ReadValueSafe(out arg); moves[id] = new Move { Kind = kind, Arg = arg, At = Time.time }; }
                else if (kind == MsgWeb) { Vector3 from; reader.ReadValueSafe(out from); Web(id, from); }
                else if (kind == MsgFree) Free(id);
                else if (kind == MsgCover) { byte step; reader.ReadValueSafe(out step); if (!OwnShake(id, step)) Apply(id, step); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-MANNERS] message failed: " + e.Message); }
        }

        // host: what a joiner asks for (called from OnMessage, which catches what goes wrong)
        private static void FromJoiner(ulong sender, FastBufferReader reader, byte kind)
        {
            if (sender == NetworkManager.ServerClientId) return;       // our own "to all" comes back to us
            PlayerControllerB by = Net.Player(Net.SlotOf(sender));
            if (kind == MsgNo) No(by);
            else if (kind == MsgCover)
            {
                ulong on; byte step; reader.ReadValueSafe(out on); reader.ReadValueSafe(out step);
                if (by != null && step != CoverStart && RiderOf(on) == by) HostCover(on, step);   // only its rider can shake it
            }
            else if (kind == MsgTear)
            {
                ulong torn; reader.ReadValueSafe(out torn);
                GrabbableObject g = ItemOf(torn);
                if (by != null && g != null && (by.transform.position - g.transform.position).sqrMagnitude < 36f) { Free(torn); Send(MsgFree, torn); }
            }
        }

        // ---- the slow part ----
        private static void Fade(StartOfRound s)
        {
            if (s.gameStats == null) return;
            int today = s.gameStats.daysSpent;
            if (day < 0 || today < day) { day = today; return; }
            for (; day < today; day++)
                foreach (string k in new List<string>(taught.Keys)) taught[k] = (int)Mathf.MoveTowards(taught[k], 0f, 3f);
        }

        // two fields each, so older versions skip them: "manners<TAB>name=value"; a crewmate's ride time is "+key=seconds"
        internal static void Save(StringBuilder b)
        {
            foreach (KeyValuePair<string, int> kv in taught) if (kv.Value != 0) b.Append("manners\t").Append(kv.Key).Append('=').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (KeyValuePair<string, int> kv in steady) b.Append("manners\t+").Append(kv.Key.Replace('\t', ' ').Replace('\n', ' ')).Append('=').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        internal static bool Load(string[] w)
        {
            if (w.Length != 2 || w[0] != "manners") return false;
            int eq = w[1].LastIndexOf('='), v;
            if (eq > 0 && int.TryParse(w[1].Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
            {
                if (w[1][0] == '+') steady[w[1].Substring(1, eq - 1)] = v;
                else taught[w[1].Substring(0, eq)] = v;
            }
            return true;
        }

        internal static void Clear()
        {
            taught.Clear(); steady.Clear(); steadyPart.Clear(); rides.Clear(); moves.Clear(); visors.Clear(); FreeAll();
            day = -1; webbedThisSulk = 0; webAt = quietUntil = 0f; coverLeft = -1f; coverUntold = false; coverOverAt = -999f; lastAct = ""; praisedRide = false; actAt = drumAt = -999f;
        }

        // for the terminal's "bob" page
        internal static List<string> PageLines()
        {
            var l = new List<string>();
            if (Taught("net") >= 20) l.Add("Keener with his net");
            if (Taught("dig") >= 20) l.Add("Keener to dig you out");
            if (Taught("medic") >= 20) l.Add("Quicker at first aid");
            if (Taught("watch") >= 20) l.Add("Watches your back more");
            if (Taught("drum") <= -20) l.Add("Drums on helmets less");
            if (Taught("drum") >= 20) l.Add("Loves a drum on a helmet");
            if (Taught("cover") <= -20) l.Add("Holds his legs in your view less");
            if (Taught("web") <= -20) l.Add("Webs less scrap when cross");
            return l.Count > 0 ? l : null;
        }
    }

    public partial class JumpingSpiderAI
    {
        // who it is sitting on (every game knows: the mood is synced)
        internal PlayerControllerB Rider { get { return mood == Mood.Latch && victim != null && !victim.isPlayerDead ? victim : null; } }
    }
}
