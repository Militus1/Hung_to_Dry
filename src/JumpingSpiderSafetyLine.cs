// Bob's safety line over death pits (the named jumping spider only, riding a head in the facility). Militus, 26 Dec 2026.
// While he rides, a slack thread already runs from him to the air tank on their back (not drawn on the rider's own screen).
// The falling player's own game notices the deadly drop and asks the host (HungToDry.PitFall). The host's Bob, if rested, leaps to
// the ledge and every game draws the line (HungToDry.PitLine). The player's own game does the moving: brake, swing, haul up over
// the edge; their position reaches the others the usual way. Too heavy (the game's lb) and the strands snap one by one; dropping
// loot in time saves them. No ledge to reach = no save; nobody is teleported. While he rests there is no thread.
// Near such a drop he grips tighter and leans back (worked out on every game, nothing sent). Log tag: [HTD-PITLINE].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SafetyLine
    {
        internal const string FallName = "HungToDry.PitFall", LineName = "HungToDry.PitLine", StrandName = "HungToDry.PitStrand";
        internal static ConfigEntry<bool> On;
        internal static ConfigEntry<int> MaxLb;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "JumpingSpiderSafetyLine", true,
                "When you fall into a death pit with your named jumping spider on your head, it leaps to the ledge and hauls you up on a silk line, then rests for a while. It also grips tighter near deadly edges. Host's setting.");
            MaxLb = c.BindDoc("Jumping", "SafetyLineMaxLb", 60,
                new ConfigDescription("The most you can carry (in the game's lb) for a new spider's three-strand safety line to hold you. Over the line's limit its strands snap one by one. With practice it weaves a fourth and a fifth strand, each holding a third of this again (60 becomes 80, then 100). Host's setting.", new AcceptableValueRange<int>(0, 200)));
        }

        // tuning, live with the kit
        internal static float RestSeconds = 480f;    // s after a catch before he can save again
        internal static float FallStart = 1.5f;      // m below the ledge before it can be called a fall
        internal static float MaxLine = 20f;         // m: the longest line from the ledge
        internal static float Brake = 0.35f;         // s to stop the fall
        internal static float SwingSeconds = 1.2f, SwingWidth = 0.6f, HaulSpeed = 3f, OverLip = 1.3f;

        // stronger as he practises: three strands to five, each holding a third of the setting (JumpingSpiderLineCraft.cs)
        internal static int Strands() { return LineCraft.Strands; }
        internal static int LimitLb() { return LineCraft.LimitLb(MaxLb.Value); }

        internal static int Pounds(PlayerControllerB p) { return Mathf.RoundToInt(Mathf.Clamp(p.carryWeight - 1f, 0f, 100f) * 105f); }

        // the air tank on their back: where his thread is fixed, and what they hang from
        internal static Vector3 Tank(PlayerControllerB p) { return p.transform.position + p.transform.up * 1.35f - p.transform.forward * 0.3f; }

        private static int Mask { get { return StartOfRound.Instance.collidersAndRoomMaskAndDefault; } }

        // ---- the ground ----
        private static bool Floor(Vector3 at, float down, out RaycastHit h)
        {
            return Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out h, 0.8f + down, Mask, QueryTriggerInteraction.Ignore);
        }

        private static bool Kills(KillLocalPlayer k) { return k != null && !k.justDamage && !k.disallowKillingInShip; }

        internal static bool Kills(Collider c)
        {
            if (Kills(c.GetComponent<KillLocalPlayer>())) return true;
            OutOfBoundsTrigger o = c.GetComponent<OutOfBoundsTrigger>();
            if (o != null && (!o.disableWhenRoundStarts || StartOfRound.Instance.inShipPhase)) return true;   // (its own test)
            InteractTrigger t = c.GetComponent<InteractTrigger>();
            if (t != null && t.onInteract != null)
                for (int i = 0; i < t.onInteract.GetPersistentEventCount(); i++)
                    if (Kills(t.onInteract.GetPersistentTarget(i) as KillLocalPlayer)) return true;
            return false;
        }

        // How far this player must fall on to solid floor to die of it. The game (PlayerHitGroundEffects) takes 100 landing faster
        // than 48.5, 80 over 45, 50 over 40, 30 over 38; a walk off an edge starts at 7 and gains 38 a second, so drop = (v*v - 49) / 76.
        // (30 alone only kills someone already critically injured.) A metre in hand.
        internal static float DeadlyDrop(PlayerControllerB p)
        {
            float v;
            if (p.health > 80) v = 48.5f;
            else if (p.health > 50) v = 45f;
            else if (p.health <= 30 && p.criticallyInjured) v = 38f;
            else v = 40f;
            return (v * v - 49f) / 76f - 1f;
        }

        // is it death to fall from here? 'fromY' = the height the fall began at. killY = the top of what kills (MinValue = not known).
        // 'say' collects what was under them, for the log (to check the game's pits against this rule).
        internal static bool Deadly(Vector3 at, float fromY, float deadlyDrop, out float killY, System.Text.StringBuilder say = null)
        {
            killY = float.MinValue;
            RaycastHit[] hits = Physics.RaycastAll(at + Vector3.up * 0.3f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));     // (RaycastAll's order is not defined)
            foreach (RaycastHit h in hits)
            {
                Collider c = h.collider;
                if (c.GetComponentInParent<PlayerControllerB>() != null || c.GetComponentInParent<EnemyAI>() != null) continue;
                bool kills = Kills(c);
                if (say != null && (c.isTrigger || kills)) say.Append(" [").Append(c.name).Append(kills ? " KILLS" : "").Append(" y ").Append(h.point.y.ToString("0.0")).Append(']');
                if (kills) { killY = h.point.y; return true; }
                if (c.isTrigger || ((1 << c.gameObject.layer) & Mask) == 0) continue;
                if (say != null) say.Append(" floor ").Append(c.name).Append(" y ").Append(h.point.y.ToString("0.0"));
                if (fromY - h.point.y <= deadlyDrop) return false;
                killY = h.point.y; return true;
            }
            if (say != null) say.Append(" nothing below");
            return true;
        }

        // once per level, the first time he rides in there: every kill trigger, to check the game's pits against the rule above
        private static int listed = int.MinValue;
        private static void ListKillers()
        {
            if (listed == StartOfRound.Instance.randomMapSeed) return;
            listed = StartOfRound.Instance.randomMapSeed;
            foreach (KillLocalPlayer k in UnityEngine.Object.FindObjectsOfType<KillLocalPlayer>())
                Say(k, "KillLocalPlayer cause " + k.causeOfDeath + (k.dontSpawnBody ? ", no body" : ", body") + (k.destroyEnemies ? ", kills enemies" : "") + (k.justDamage ? ", damage only" : "") + (k.disallowKillingInShip ? ", not indoors" : ""));
            foreach (OutOfBoundsTrigger o in UnityEngine.Object.FindObjectsOfType<OutOfBoundsTrigger>())
                Say(o, "OutOfBoundsTrigger" + (o.disableWhenRoundStarts ? ", off in a round" : ""));
        }
        private static void Say(Component k, string what)
        {
            Collider c = k.GetComponent<Collider>();
            Plugin.Dbg("[HTD-PITLINE] pit map: " + k.name + " (" + (k.transform.parent != null ? k.transform.parent.name : "-") + ") " + what
                + (c != null ? ", top y " + c.bounds.max.y.ToString("0.0") + " at " + c.bounds.center.ToString("F0") + " size " + c.bounds.size.ToString("F0") : ", no collider"));
        }

        // ---- every game: who is on a line, and when each spider is rested ----
        private static float restUntil;     // one for the pet: he is a new object each time he comes out of the ship
        private static int restRound;       // ...and only for the landing it was earned in (a new day, save or lobby starts him rested)
        private static int Round() { StartOfRound r = StartOfRound.Instance; return r == null ? 0 : r.GetInstanceID() ^ (r.randomMapSeed * 397); }
        private static readonly Dictionary<int, SafetyLineDraw> lines = new Dictionary<int, SafetyLineDraw>();
        internal static bool Resting() { return Time.time < restUntil && restRound == Round(); }
        internal static bool Held(int slot) { SafetyLineDraw d; return lines.TryGetValue(slot, out d) && d != null; }

        private static void Apply(JumpingSpiderAI spider, int slot, int strands, int limit)
        {
            SafetyLineDraw d;
            lines.TryGetValue(slot, out d);
            if (strands > 0 && spider == null && IsMe(slot) && !Net.IsHost)
            {
                PlayerControllerB self = Net.Player(slot);
                if (mine != Phase.None) Stop("this game cannot find him", true);
                if (self != null) SendStrands(self, -2);
                return;
            }
            if (strands <= 0 || spider == null)
            {
                if (d != null) { if (strands == 0) d.Keep(0); d.Finish(); if (strands == -2) restUntil = 0f; }
                lines.Remove(slot);
                // (my own game already ended it if it was the one that reported; else the host has: refused, or Bob cannot hold)
                if (IsMe(slot) && mine != Phase.None) Stop("the host ended it", true);
                return;
            }
            PlayerControllerB p = Net.Player(slot);
            if (p == null) return;
            if (d == null)
            {
                restUntil = Time.time + RestSeconds; restRound = Round();
                d = new GameObject("HungToDry_safetyline").AddComponent<SafetyLineDraw>();
                d.Init(spider, p, strands);
                lines[slot] = d;
                if (IsMe(slot)) Caught(p, strands, limit);
            }
            else d.Keep(strands);
        }

        private static PlayerControllerB Me() { return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null; }

        private static bool IsMe(int slot)
        {
            PlayerControllerB me = Me();
            return me != null && (int)me.playerClientId == slot;
        }

        // ---- the falling player's own game ----
        private enum Phase { None, Brake, Wait, Strain, Swing, Out, Up, In }
        private static Phase mine;
        private static readonly List<Vector3> trail = new List<Vector3>();   // solid ground they stood on, newest last
        private static Vector3 anchor, hang, from, outWay, at;
        private static float since, v0, killY, nextSnap, nextLook, snapDrop;
        private static int strandsLeft, limitLb, tickFrame = -1;
        private static bool refused;                                        // asked once this fall
        private static bool granted; private static float askedAt, stuck;
        private static float fellAt, fellAtUncapped;                        // their fall speed when caught
        internal static float HoldSeconds = 18f;                            // s after the catch: a pull not done by then breaks
        internal static float AnswerSeconds = 3f;                           // s hanging with no answer before the line is let go

        // my own game, the moment the fall is seen: stop it now, so a slow answer cannot kill
        private static void Catch(PlayerControllerB p)
        {
            mine = Phase.Brake; granted = false; since = askedAt = Time.time; stuck = 0f; at = from = p.transform.position;
            fellAt = p.fallValue; fellAtUncapped = p.fallValueUncapped;
            v0 = Mathf.Clamp(-p.fallValueUncapped, 4f, 20f);
            float dist = v0 * Brake * 0.5f;                                 // (never braking into what kills)
            if (killY > float.MinValue) dist = Mathf.Clamp(at.y - killY - 1f, 0f, dist);
            v0 = dist * 2f / Brake;
        }

        // the host's answer: he has it
        private static void Caught(PlayerControllerB p, int strands, int limit)
        {
            if (mine == Phase.None) return;
            strandsLeft = strands; limitLb = limit; granted = true;
            Plugin.Dbg("[HTD-PITLINE] caught " + (anchor.y - at.y).ToString("0.0") + " m below the ledge after " + (Time.time - askedAt).ToString("0.00")
                + " s, carrying " + Pounds(p) + " lb (limit " + limit + ").");
        }

        // every game, once a frame (from a jumper's LateUpdate)
        internal static void Tick()
        {
            if (tickFrame == Time.frameCount) return;
            tickFrame = Time.frameCount;
            PlayerControllerB p = Me();
            if (p == null || StartOfRound.Instance == null || On == null) return;
            if (mine != Phase.None) { Drive(p); return; }
            JumpingSpiderAI bob = On.Value && p.isPlayerControlled && !p.isPlayerDead && p.isInsideFactory ? BobOn(p) : null;
            if (bob == null) { trail.Clear(); return; }
            ListKillers();
            if (p.jetpackControls || p.inVehicleAnimation || p.isClimbingLadder || p.inAnimationWithEnemy != null || Cocoon.IsCocooned(p)) return;
            Vector3 pos = p.transform.position;
            RaycastHit h;
            if (p.thisController.isGrounded && Floor(pos, 0.6f, out h) && h.collider.GetComponentInParent<BridgeTrigger>() == null)
            {
                refused = false;
                if (trail.Count == 0 || (trail[trail.Count - 1] - pos).sqrMagnitude > 0.16f) { trail.Add(pos); if (trail.Count > 24) trail.RemoveAt(0); }
                return;
            }
            if (refused || trail.Count == 0 || Time.time < nextLook) return;
            Vector3 last = trail[trail.Count - 1];
            if (last.y - pos.y < FallStart || p.fallValue > -5f || Flat(pos, last) > 8f) return;
            nextLook = Time.time + 0.08f;
            System.Text.StringBuilder say = new System.Text.StringBuilder();
            if (!Deadly(pos, last.y, DeadlyDrop(p), out killY, say)) return;
            refused = true;
            Plugin.Dbg("[HTD-PITLINE] deadly fall from " + last.ToString("F1") + " at " + pos.ToString("F1") + ", under them:" + say + " (health " + p.health + ", deadly over " + DeadlyDrop(p).ToString("0.0") + " m)");
            if (Resting()) { Plugin.Dbg("[HTD-PITLINE] no save: he is still resting."); return; }
            if (!Ledge(p, pos)) { Plugin.Dbg("[HTD-PITLINE] no save: no ledge he can reach."); return; }
            Catch(p);
            Ask(p, anchor);
        }

        // every frame, from the mod's own runner. Tick above is driven by the jumpers, so with none left (Bob vanished and no
        // other jumper about, or the round over) nothing else would end a catch under way, or give them their fall speed back
        internal static void EndStranded()
        {
            if (mine == Phase.None || Time.frameCount - tickFrame <= 1) return;
            PlayerControllerB p = Me();
            if (p == null) { mine = Phase.None; trail.Clear(); return; }     // left the game: nothing to carry into the next one
            // (moved well away, as by a teleporter or the round ending: their old fall speed is not theirs any more)
            Let(p, "no jumper left to hold the line", granted ? 0 : -2, Vector3.Distance(p.transform.position, at) <= 4f);
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = b.y; return Vector3.Distance(a, b); }

        // the ledge they came off (newest solid spot in the trail that still has floor): its edge, where to set them down, where they hang
        private static bool Ledge(PlayerControllerB p, Vector3 pos)
        {
            RaycastHit h;
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                Vector3 start = trail[i];
                if (!Floor(start, 0.6f, out h)) continue;
                Vector3 way = pos - start; way.y = 0f;
                if (way.sqrMagnitude < 0.04f) continue;
                way.Normalize();
                Vector3 edge = start;
                for (float d = 0.2f; d <= 8f; d += 0.2f)
                {
                    if (!Floor(start + way * d, 0.8f, out h) || h.collider.GetComponentInParent<BridgeTrigger>() != null) break;
                    edge = h.point;
                }
                if (!Floor(edge - way * 0.8f, 0.8f, out h)) continue;
                Vector3 land = h.point, over = edge + way * 0.7f, top = new Vector3(over.x, edge.y + OverLip, over.z);
                if (Vector3.Distance(land, pos) > MaxLine) continue;
                // nothing solid between the ledge and the space above the edge (a railing is lower than this)
                if (Physics.Linecast(land + Vector3.up * OverLip, top, Mask, QueryTriggerInteraction.Ignore)) continue;
                // the whole way up must be open: across to under the hang point, straight up, then over to the ledge
                Vector3 low = pos + Vector3.down * 2f, under = new Vector3(over.x, low.y, over.z);
                if (!Clear(p, low, under) || !Clear(p, under, top) || !Clear(p, top, land + Vector3.up * 0.6f)) continue;
                anchor = land; outWay = way; hang = new Vector3(over.x, edge.y, over.z);
                return true;
            }
            return false;
        }

        private static void Drive(PlayerControllerB p)
        {
            // Bob gone, stunned or dead: the line is gone on every game, so this one lets go too
            if (granted && !Held((int)p.playerClientId)) { Stop("the line is gone", true); return; }
            // dead, taken by something, or moved elsewhere (a teleporter): the line is off
            if (p.isPlayerDead || !p.isPlayerControlled || p.inAnimationWithEnemy != null || Cocoon.IsCocooned(p) || Vector3.Distance(p.transform.position, at) > 4f) { Let(p, "they are gone", granted ? 0 : -2, false); return; }
            float t = Time.time - since, dt = Time.deltaTime;
            switch (mine)
            {
                case Phase.Brake:
                    at.y -= v0 * Mathf.Clamp01(1f - t / Brake) * dt;
                    if (t >= Brake) mine = Phase.Wait;
                    break;
                case Phase.Wait:
                    if (granted) { from = at; since = Time.time; mine = Pounds(p) > limitLb ? Phase.Strain : Phase.Swing; nextSnap = Time.time + SnapGap(p); snapDrop = 0f; }
                    else if (Time.time - askedAt > AnswerSeconds) { Let(p, "no answer from the host", -2); return; }
                    break;
                case Phase.Strain:
                    if (Pounds(p) <= limitLb) { from = at; since = Time.time; mine = Phase.Swing; break; }   // they dropped loot in time
                    if (Time.time >= nextSnap)
                    {
                        strandsLeft--;
                        Plugin.Dbg("[HTD-PITLINE] a strand snaps (" + Pounds(p) + " lb), " + strandsLeft + " left.");
                        if (strandsLeft <= 0) { Let(p, "too heavy, the line broke"); return; }
                        SendStrands(p, strandsLeft);
                        nextSnap = Time.time + SnapGap(p); snapDrop += 0.3f;
                    }
                    // each snap: a small drop, never down into what kills
                    float fall = Mathf.Min(snapDrop, 1.5f * dt);
                    snapDrop -= fall;
                    at.y = Mathf.Max(at.y - fall, Mathf.Min(at.y, killY + 0.5f));
                    break;
                case Phase.Swing:
                    {
                        float k = Mathf.Clamp01(t / SwingSeconds);
                        Vector3 to = from - outWay * (Mathf.Sin(k * Mathf.PI * 2f) * SwingWidth * (1f - k));
                        if (!Physics.Linecast(from + Vector3.up, to + Vector3.up, Mask, QueryTriggerInteraction.Ignore)) at = to;
                        if (k >= 1f) mine = Phase.Out;
                    }
                    break;
                case Phase.Out:       // under the spot just out from the lip
                    {
                        Vector3 to = new Vector3(hang.x, at.y, hang.z);
                        if (Step(p, Vector3.MoveTowards(at, to, HaulSpeed * dt)) && at == to) mine = Phase.Up;
                    }
                    break;
                case Phase.Up:        // straight up, clear of the edge and any railing
                    {
                        Vector3 to = new Vector3(hang.x, hang.y + OverLip, hang.z);
                        if (Step(p, Vector3.MoveTowards(at, to, HaulSpeed * dt)) && at == to) { mine = Phase.In; from = at; since = Time.time; }
                    }
                    break;
                case Phase.In:        // over and down onto the ledge
                    {
                        float k = Mathf.Clamp01(t * HaulSpeed / Mathf.Max(0.5f, Flat(from, anchor)));
                        Vector3 to = Vector3.Lerp(from, anchor, k);
                        to.y = Mathf.Lerp(from.y, anchor.y + 0.05f, k * k);
                        if (!Step(p, to)) since += dt;       // (held up: the way over waits)
                        else if (k >= 1f) { Move(p, at); Let(p, "hauled up", -1); return; }
                    }
                    break;
            }
            if (stuck > 3f || Time.time - askedAt > HoldSeconds) { Let(p, "the pull is snagged, the line broke", 0); return; }
            Move(p, at);
        }

        // is the way clear for their body? (chest and head only: the floor they are set down on does not count)
        private static bool Clear(PlayerControllerB p, Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            float len = way.magnitude;
            if (len < 0.001f) return true;
            float r = p.thisController.radius * 0.8f;
            return !Physics.CapsuleCast(a + Vector3.up * (0.5f + r), a + Vector3.up * (1.8f - r), r, way / len, len, Mask, QueryTriggerInteraction.Ignore);
        }

        // one step of the pull. Blocked: edge out from the lip and try again; 'stuck' adds up.
        private static bool Step(PlayerControllerB p, Vector3 to)
        {
            if (Clear(p, at, to)) { at = to; stuck = 0f; return true; }
            stuck += Time.deltaTime;
            Vector3 aside = at + outWay * (HaulSpeed * 0.5f * Time.deltaTime);
            if (Clear(p, at, aside)) at = aside;
            return false;
        }

        private static float SnapGap(PlayerControllerB p)
        {
            float over = (Pounds(p) - limitLb) / Mathf.Max(20f, (float)limitLb);
            return Mathf.Clamp(1.1f - over * 0.8f, 0.35f, 1.1f);      // about a second just over, quicker the heavier
        }

        // 'falls': they go on falling as fast as they were when caught, so a catch that failed saves nobody from a deep floor
        private static void Stop(string why, bool falls)
        {
            Plugin.Dbg("[HTD-PITLINE] over: " + why + ".");
            mine = Phase.None; trail.Clear(); refused = true;
            PlayerControllerB p = Me();
            if (!falls || p == null || p.isPlayerDead) return;
            p.fallValue = Mathf.Min(p.fallValue, fellAt); p.fallValueUncapped = Mathf.Min(p.fallValueUncapped, fellAtUncapped);
        }

        // end: 0 = the line broke, -1 = hauled up, -2 = a catch nobody used
        private static void Let(PlayerControllerB p, string why, int end = 0, bool falls = true)
        {
            Stop(why, falls && end != -1);
            SendStrands(p, end);
        }

        // as a teleport moves them (see JumpingSpiderRide.cs), with no fall speed left to hurt them
        private static void Move(PlayerControllerB p, Vector3 to)
        {
            bool was = p.thisController.enabled;
            p.thisController.enabled = false;
            p.transform.position = to;
            p.thisController.enabled = was;
            p.fallValue = 0f; p.fallValueUncapped = 0f; p.takingFallDamage = false;
        }

        // ---- messages ----
        private static JumpingSpiderAI BobOn(PlayerControllerB p)
        {
            foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null && !a.isEnemyDead && SpiderPet.Is(a) && a.Rider == p) return a;
            return null;
        }

        private static void Send(string name, Action<Unity.Netcode.FastBufferWriter> write, string what)
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsClient) return;
                using (var w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    write(w);
                    nm.CustomMessagingManager.SendNamedMessage(name, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-PITLINE] could not " + what + ": " + e.Message); }
        }

        private static void Ask(PlayerControllerB p, Vector3 ledge)
        {
            if (Net.IsHost) HostCatch(p, ledge);
            else Send(FallName, w => w.WriteValueSafe(ledge), "ask the host");
        }

        internal static void OnFall(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                Vector3 ledge; reader.ReadValueSafe(out ledge);
                PlayerControllerB p = Net.Player(Net.SlotOf(sender));
                if (p != null) HostCatch(p, ledge);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-PITLINE] fall message failed: " + e.Message); }
        }

        private static void HostCatch(PlayerControllerB p, Vector3 ledge)
        {
            JumpingSpiderAI bob = On.Value && !p.isPlayerDead ? BobOn(p) : null;
            if (bob == null || Resting() || bob.stunNormalizedTimer > 0f || !Net.Finite(ledge) || Vector3.Distance(ledge, p.transform.position) > MaxLine + 5f)
            {
                Plugin.Dbg("[HTD-PITLINE] host: no save for " + p.playerUsername + (bob == null ? " (switched off or he is not on their head)." : " (resting, stunned or too far)."));
                Tell(null, (int)p.playerClientId, -2, 0);
                return;
            }
            Plugin.Dbg("[HTD-PITLINE] host: " + SpiderPet.Name + " catches " + p.playerUsername + " from " + ledge.ToString("F1") + ".");
            bob.SafetyCatch(p, ledge);
            Tell(bob, (int)p.playerClientId, Strands(), LimitLb());
        }

        private static void Tell(JumpingSpiderAI spider, int slot, int strands, int limit)
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer && nm.ConnectedClientsIds.Count >= 2)
                    using (var w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(spider != null ? spider.NetworkObjectId : 0UL); w.WriteValueSafe(slot); w.WriteValueSafe(strands); w.WriteValueSafe(limit);
                        nm.CustomMessagingManager.SendNamedMessageToAll(LineName, w);
                    }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-PITLINE] could not tell the others: " + e.Message); }
            Apply(spider, slot, strands, limit);
        }

        internal static void OnLine(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender) || Net.IsHost) return;
                ulong id; int slot, strands, limit;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out slot); reader.ReadValueSafe(out strands); reader.ReadValueSafe(out limit);
                JumpingSpiderAI a; JumpingSpiderAI.All.TryGetValue(id, out a);
                Apply(a, slot, strands, limit);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-PITLINE] line message failed: " + e.Message); }
        }

        // the held player's game says how many strands are left (0 = the line is off)
        private static void SendStrands(PlayerControllerB p, int strands)
        {
            if (Net.IsHost) Strand((int)p.playerClientId, strands);
            else Send(StrandName, w => w.WriteValueSafe(strands), "report the line");
        }

        internal static void OnStrand(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                int strands; reader.ReadValueSafe(out strands);
                Strand(Net.SlotOf(sender), strands);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-PITLINE] strand message failed: " + e.Message); }
        }

        private static void Strand(int slot, int strands)
        {
            SafetyLineDraw d;
            if (!lines.TryGetValue(slot, out d) || d == null) return;
            if (strands == -1) LineCraft.Practised(true);   // hauled up: practice (once a catch: the line is gone after this)
            Tell(d.Spider, slot, Mathf.Clamp(strands, -2, d.Count), LimitLb());
        }

        internal static void Drop(JumpingSpiderAI spider, int slot, int end = 0) { Tell(spider, slot, end, 0); }

        // a silk strand of the game's own web material, for this line and the slack thread
        internal static LineRenderer Silk(Transform parent, int points, float w0, float w1)
        {
            Material m = WebShotLine.SilkMaterial();
            if (m == null) return null;
            GameObject o = new GameObject("silk"); o.transform.SetParent(parent, false);
            LineRenderer l = o.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.positionCount = points; l.generateLightingData = true;
            l.sharedMaterial = m; l.startWidth = w0; l.endWidth = w1;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            WebSilk.Dress(l, w0, w1);
            return l;
        }
    }

    // every game: the strands from Bob's mouth to the tank on their back
    internal class SafetyLineDraw : MonoBehaviour
    {
        internal JumpingSpiderAI Spider; private PlayerControllerB player; private float born; private int count;
        private readonly List<LineRenderer> strands = new List<LineRenderer>(); private const int Points = 12;
        private static AudioClip twang;
        internal int Count { get { return count; } }

        internal void Init(JumpingSpiderAI s, PlayerControllerB p, int n) { Spider = s; player = p; count = n; born = Time.time; }

        internal void Keep(int n)
        {
            if (n >= count) return;   // (hauled up safely does not come here: that is no snap)
            Twang();
            count = n;
            while (strands.Count > n) { Destroy(strands[strands.Count - 1].gameObject); strands.RemoveAt(strands.Count - 1); }
        }

        internal void Finish() { Destroy(gameObject); }

        private void Twang()
        {
            if (twang == null)
                foreach (SandSpiderAI s in Resources.FindObjectsOfTypeAll<SandSpiderAI>()) if (s.breakWebSFX != null) { twang = s.breakWebSFX; break; }
            if (twang != null && player != null && player.movementAudio != null) player.movementAudio.PlayOneShot(twang);
        }

        private void LateUpdate()
        {
            if (Spider == null || player == null || player.isPlayerDead || Time.time - born > 30f) { Destroy(gameObject); return; }
            while (strands.Count < count)
            {
                LineRenderer l = SafetyLine.Silk(transform, Points, 0.045f, 0.03f);
                if (l == null) return;
                strands.Add(l);
            }
            Vector3 a = Spider.MouthPoint(), b = SafetyLine.Tank(player);
            Vector3 side = Vector3.Cross(b - a, Vector3.up); side = side.sqrMagnitude > 0.001f ? side.normalized : Vector3.right;
            for (int s = 0; s < strands.Count; s++)
            {
                Vector3 apart = side * ((s - (strands.Count - 1) * 0.5f) * 0.09f);
                for (int i = 0; i < Points; i++)
                {
                    float t = i / (float)(Points - 1);
                    strands[s].SetPosition(i, Vector3.Lerp(a, b, t) + apart * Mathf.Sin(t * Mathf.PI));   // joined at both ends, apart between
                }
            }
        }
    }

    public partial class JumpingSpiderAI
    {
        private PlayerControllerB safetyFor; private float safetyUntil;   // host: who he is holding
        private float tenseW, nextEdgeLook; private Vector3 edgeAway; private bool edgeNear;   // each game: nerves at a deadly edge
        private LineRenderer slack; private const int SlackPoints = 8;

        // every game, from LateUpdate: riding in the facility and rested, a slack thread runs from him to their tank.
        // Not on the rider's own screen. None while he rests, so the crew can see the line is not ready.
        private void SlackThread()
        {
            PlayerControllerB p = Rider;
            bool show = p != null && !isEnemyDead && p.isInsideFactory && SafetyLine.On != null && SafetyLine.On.Value && SpiderPet.Is(this)
                && p != GameNetworkManager.Instance.localPlayerController && !SafetyLine.Resting();
            if (!show) { if (slack != null) slack.enabled = false; return; }
            if (slack == null) slack = SafetyLine.Silk(transform, SlackPoints, 0.02f, 0.015f);
            if (slack == null) return;
            slack.enabled = true;
            Vector3 a = MouthPoint(), b = SafetyLine.Tank(p), back = -p.transform.forward;
            for (int i = 0; i < SlackPoints; i++)
            {
                float t = i / (float)(SlackPoints - 1), belly = Mathf.Sin(t * Mathf.PI);
                slack.SetPosition(i, Vector3.Lerp(a, b, t) + (back * 0.22f + Vector3.down * 0.08f) * belly);   // hangs loose behind the helmet
            }
        }

        // host: off their head on to the ledge, and hold
        internal void SafetyCatch(PlayerControllerB p, Vector3 ledge)
        {
            Vector3 side = ledge - p.transform.position; side.y = 0f;
            side = side.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, side.normalized) : transform.right;
            NavMeshHit n;
            Vector3 to = NavMesh.SamplePosition(ledge + side * 0.8f, out n, 1f, NavMesh.AllAreas) && Mathf.Abs(n.position.y - ledge.y) < 0.6f ? n.position : ledge;
            SetEnemyOutside(false);
            StartExit(transform.position, to, 0.35f, 0.5f);
            safetyFor = p; safetyUntil = Time.time + 20f;
        }

        // host, every frame, before anything that takes the frame: stunned, killed or stowed, he cannot hold
        private void SafetyWatch()
        {
            if (safetyFor == null || !(isEnemyDead || stowed || stunNormalizedTimer > 0f)) return;
            SafetyLine.Drop(this, (int)safetyFor.playerClientId);
            if (!isEnemyDead && !stowed) { safetyLost = safetyFor; safetyLostUntil = Time.time + 8f; }   // stunned: he guards them once he comes to, if they died
            safetyFor = null; watching = null;
        }

        private PlayerControllerB safetyLost; private float safetyLostUntil;   // host: who he has just stopped holding

        // host: they died on the line, or as it broke: he guards their body, as when a rider dies (they are no longer his rider,
        // so LatchUpdate never sees it, and with nobody else in there he would follow the crew out)
        private void GuardTheFallen()
        {
            if (safetyLost == null) return;
            if (stunNormalizedTimer > 0f) { safetyLostUntil = Mathf.Max(safetyLostUntil, Time.time + 2f); return; }
            if (Time.time > safetyLostUntil || !SpiderPet.Is(this) || Guarding || isOutside || Recalled || HornCalled || mood == Mood.Latch) { safetyLost = null; return; }
            if (!safetyLost.isPlayerDead || InFlight || mood == Mood.Landed) return;       // (a leap finishes first)
            Plugin.Dbg("Jumping Spider: [BOBGUARD] " + safetyLost.playerUsername + " died off the safety line, he guards the body.");
            StartGuardHere(safetyLost);
            safetyLost = null;
        }

        // host, every frame. True = he is standing on the ledge holding the line.
        private bool SafetyUpdate()
        {
            if (safetyFor == null) { GuardTheFallen(); return false; }
            int slot = (int)safetyFor.playerClientId;
            bool gone = safetyFor.isPlayerDead || !safetyFor.isPlayerControlled;
            if (gone || Time.time > safetyUntil || !SafetyLine.Held(slot))
            {
                // (they died or left, or it took too long: the silk comes down on every game)
                if (SafetyLine.Held(slot)) SafetyLine.Drop(this, slot, gone ? -1 : 0);
                safetyLost = safetyFor; safetyLostUntil = Time.time + 8f;   // (their death may be told a moment after the line)
                safetyFor = null; watching = null; nextMove = Time.time + 1f;
                GuardTheFallen();
                return false;
            }
            if (mood != Mood.Calm) return false;      // still leaping or landing
            Vector3 to = safetyFor.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
            watching = safetyFor;
            return true;
        }

        private bool SafetyInterval()
        {
            if (safetyFor == null || mood != Mood.Calm) return false;
            if (agent != null && agent.enabled && agent.isOnNavMesh) { moveTowardsDestination = false; agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath(); }
            base.DoAIInterval();
            return true;
        }

        // every game, riding: how tense he is (0-1), looking for a deadly drop within reach a few times a second
        private float EdgeNerves(PlayerControllerB p)
        {
            if (Time.time >= nextEdgeLook)
            {
                nextEdgeLook = Time.time + 0.25f;
                edgeNear = SafetyLine.On != null && SafetyLine.On.Value && p.isInsideFactory && SpiderPet.Is(this) && DropNear(p.transform.position, SafetyLine.DeadlyDrop(p), ref edgeAway);
            }
            if (edgeNear && edgeAway == Vector3.zero)        // a narrow walkway: back from the way they face
            {
                Vector3 back = -p.transform.forward; back.y = 0f;
                edgeAway = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
            }
            tenseW = Mathf.MoveTowards(tenseW, edgeNear ? 1f : 0f, Time.deltaTime * 2.5f);
            return tenseW;
        }

        private static bool DropNear(Vector3 feet, float deadly, ref Vector3 away)
        {
            Vector3 sum = Vector3.zero; bool any = false;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            float kill;
            for (int k = 0; k < 8; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward, spot = feet + dir * 1.3f;
                if (Physics.Linecast(feet + Vector3.up * 1.6f, spot + Vector3.up * 1.6f, mask, QueryTriggerInteraction.Ignore)) continue;   // a wall, not an edge
                if (Physics.Raycast(spot + Vector3.up, Vector3.down, 4f, mask, QueryTriggerInteraction.Ignore)) continue;                  // floor, a stair, a step
                if (SafetyLine.Deadly(spot, feet.y, deadly, out kill)) { sum -= dir; any = true; }
            }
            if (any) away = sum.sqrMagnitude > 0.01f ? sum.normalized : Vector3.zero;   // (zero: drops on both sides)
            return any;
        }

        // leaning back from the drop and pressed low (after Seat)
        private void EdgeSeat(float w, ref Vector3 at, ref Quaternion rot)
        {
            if (w <= 0f) return;
            rot = Quaternion.AngleAxis(14f * w, Vector3.Cross(Vector3.up, edgeAway)) * rot;
            at += edgeAway * (0.08f * w) + Vector3.down * (0.06f * w);
        }
    }
}
