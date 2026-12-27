// The named jumper's favourite crew member: whoever has petted it most (JumpingSpiderStowaway.cs, petting after a fetch). It greets
// them first and turns to them in the ship, and scanning it names them. If they die and their body is brought into the ship, it goes
// and sits by the body, drooped, until the ship is back in orbit and they are alive again; then it runs to them. If the body never
// comes back it is not sad on the moon (it does not know); back in orbit it waits by the doors for a while, drooped, then cheers up.
// If they are brought back to life mid-round (a revive mod's defibrillator or the like), the sadness ends there and then.
// The counts are kept per save (DawnLib, like the name) against each crewmate's Steam account, and go with the spider if it dies.
// The host decides; the others are told who the favourite is.
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderFavourite
    {
        internal static ConfigEntry<bool> On;
        internal static ConfigEntry<int> MopeFor;
        internal static ConfigEntry<bool> ComfortCounts;
        internal static ConfigEntry<bool> FiredRide;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PetFavourite", true,
                "The named jumping spider has a favourite crew member: whoever has petted it most (a tie keeps the old favourite). It greets them first, and if they die and their body is brought into the ship it sits by the body, drooped, until the ship is back in orbit and they are alive again.");
            MopeFor = c.BindDoc("Jumping", "PetFavouriteMopeSeconds", 60,
                "If the favourite died and their body was never brought back: how many seconds it waits by the doors, drooped, once the ship is back in orbit (0 = it does not).");
            ComfortCounts = c.BindDoc("Jumping", "PetFavouriteComfortCounts", true,
                "While it is sad, comforting it (E: Comfort) counts toward who its favourite is (once per crewmate each time it is sad; the favourite only changes on a later pet). It does not end the sadness.");
        }
        internal static void BindFired(ConfigFile c)
        {
            FiredRide = c.BindDoc("Jumping", "StowawayRidesOutWhenFired", true,
                "When the crew is fired (the quota was not met), the stowaway aboard leaps on to a crewmate's head and goes out of the airlock with them: the named one picks its favourite (the most-petted crewmate there if they are not), an unnamed one the nearest crewmate.");
        }

        // host, when the crew is fired: whose head it leaps on to (null: nobody, or switched off)
        internal static PlayerControllerB RideTarget(Vector3 from)
        {
            if (FiredRide != null && !FiredRide.Value) return null;
            StartOfRound s = StartOfRound.Instance; if (s == null) return null;
            PlayerControllerB best = null; int bestN = -1; float bestD = float.MaxValue;
            bool counts = SpiderPet.Named && Enabled;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || SpiderGrudge.Against(p)) continue;
                int n = 0;
                if (counts) { string k = KeyOf(p); if (Has && k == Key) n = int.MaxValue; else Count.TryGetValue(k, out n); }
                float d = Vector3.Distance(p.transform.position, from);
                if (n > bestN || (n == bestN && d < bestD)) { best = p; bestN = n; bestD = d; }
            }
            return best;
        }

        internal static bool Enabled { get { return On == null || On.Value; } }

        // tuning, live with the kit (host)
        internal static float ComeRange = 40f;      // out on the moon this near the doors: it comes in to the body
        internal static float Clear = 1.0f;         // its middle at least this far (flat) from every part of the body: its front legs reach about that far
        internal static float Settle = 0.35f;       // sitting there, a part of the body this much nearer than that (it was still falling, or was moved): it shifts
        internal static float CheerFor = 3f;        // back in orbit (or revived): how long it stands greeting the favourite
        internal static float ReviveSettle = 1.5f;  // a revive mod may move the player just after marking them alive

        internal const string Name = "HungToDry.JumpingSpiderFavourite";

        // every game: who the favourite is (a key that does not change with the player's name) and what they are called
        internal static string Key = "", Who = "";
        // host: everyone's pets, and the names they had when they last petted it
        private static readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>();
        // host: today
        private static bool diedToday, mourned; private static float nextTick, nextSend, nextShift, backAt;

        internal static bool Has { get { return Enabled && Key.Length > 0; } }

        internal static string KeyOf(PlayerControllerB p)
        {
            if (p == null) return "";
            if (p.playerSteamId != 0) return "s" + p.playerSteamId;
            return "n" + p.playerUsername;
        }

        // every game: the favourite's player, alive or dead (null if they are not in this game, or it holds a grudge against them)
        internal static PlayerControllerB Player
        {
            get
            {
                if (!Has || StartOfRound.Instance == null) return null;
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (p != null && (p.isPlayerControlled || p.isPlayerDead) && KeyOf(p) == Key) return SpiderGrudge.Against(p) ? null : p;
                return null;
            }
        }

        // every game: the favourite, alive, within this distance of 'at'
        internal static PlayerControllerB Near(Vector3 at, float range)
        {
            PlayerControllerB p = Player;
            return p != null && p.isPlayerControlled && !p.isPlayerDead && Vector3.Distance(p.transform.position, at) < range ? p : null;
        }

        // every game: where the favourite's body lies in the ship (false if it does not; 'inShip' false: wherever it is, for looking at it,
        // since each game works out isInShip for itself and a joiner's copy can lag)
        internal static bool BodyAt(out Vector3 at) { return BodyAt(out at, true); }
        internal static bool BodyAt(out Vector3 at, bool inShip)
        {
            at = Vector3.zero;
            PlayerControllerB p = Player;
            DeadBodyInfo d = p != null && p.isPlayerDead ? p.deadBody : null;
            if (d == null || d.deactivated || (inShip && !d.isInShip) || d.bodyParts == null || d.bodyParts.Length == 0) return false;
            foreach (Rigidbody r in d.bodyParts) at += r.position;
            at /= d.bodyParts.Length;
            return true;
        }

        // ---- host ----
        internal static void Petted(PlayerControllerB p, bool comfort)
        {
            if (!comfort) SpiderManners.Praised(p);      // (JumpingSpiderManners.cs)
            if (!Net.IsHost || !Enabled || p == null || SpiderGrudge.Against(p) || (comfort && ComfortCounts != null && !ComfortCounts.Value)) return;
            string k = KeyOf(p);
            int n; Count.TryGetValue(k, out n); Count[k] = ++n; Names[k] = p.playerUsername;
            int best; Count.TryGetValue(Key, out best);
            if (Key == k) { Who = p.playerUsername; Send(); }
            else if (!comfort && (Key.Length == 0 || n > best))                 // comforting counts, but only a pet can change who it is (a new favourite would end the sad spell)
            {
                Key = k; Who = p.playerUsername; Send();
                Net.Chat(Who + " is " + SpiderPet.Name + "'s favourite now.");
            }
            Plugin.Dbg("Jumping Spider: " + p.playerUsername + " has petted " + SpiderPet.Name + " " + n + " time(s); favourite " + (Who.Length > 0 ? Who : "-") + " (" + best + ").");
        }

        internal static void Tick(StartOfRound s)
        {
            if (!Net.IsHost || s == null) return;
            if (Time.time >= nextSend && (Has || SpiderGrudge.Any)) { nextSend = Time.time + 5f; Send(); }       // for anyone who joined since
            if (Time.time < nextTick) return;
            nextTick = Time.time + 0.25f;
            SpiderGrudge.Tick(s);
            if (!Has || !SpiderPet.Named) { diedToday = mourned = false; return; }
            PlayerControllerB f = Player;
            if (!s.inShipPhase) TickOnMoon(s, f);
            else TickInOrbit(f);
        }

        // host: on a moon (or leaving it)
        private static void TickOnMoon(StartOfRound s, PlayerControllerB f)
        {
            if (f != null && f.isPlayerDead) diedToday = true;
            // alive again with the ship still down: revived by a mod (the game's own revive comes after ShipLeave)
            if (diedToday && s.shipHasLanded && !s.shipIsLeaving && f != null && f.isPlayerControlled && !f.isPlayerDead)
            {
                Revived(s, f);
                return;
            }
            backAt = 0f;
            Vector3 body;
            if (!mourned && BodyAt(out body) && !s.shipIsLeaving)
            {
                Vector3 spot = BesideBody(body);
                if (Stowaway.MournAboard(spot) || Stowaway.MournFrom(SpiderPet.Roamer, spot, ComeRange))
                {
                    mourned = true;
                    Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " goes and sits by " + Who + "'s body.");
                }
            }
            else if (mourned && Stowaway.Mourning && !BodyAt(out body)) Stowaway.MournHome();   // the body was taken away again: back to its corner, still sad
            else if (mourned && Stowaway.MournSettled && Time.time >= nextShift && BodyAt(out body))
            {
                // sitting by it: the body may have rolled since (it was still falling when it picked the spot, or someone moved it)
                nextShift = Time.time + 1f;
                Vector3 at = Stowaway.MournSpot;
                if (NearestPart(at) < Clear - Settle) { Vector3 spot = BesideBody(body); if ((spot - at).sqrMagnitude > 0.04f) Stowaway.MournShift(spot); }
            }
        }

        // host: back in orbit
        private static void TickInOrbit(PlayerControllerB f)
        {
            if (Stowaway.Mourning)
            {
                if (Stowaway.Moping) return;                                    // waiting by the doors (it cheers up by itself)
                if (f == null || !f.isPlayerDead) { Stowaway.Cheer(f); diedToday = mourned = false; Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " cheers up" + (f != null ? " and runs to " + f.playerUsername : "") + "."); }
                return;
            }
            if (diedToday && !mourned)
            {
                if (MopeFor == null || MopeFor.Value <= 0) { diedToday = false; return; }
                if (Stowaway.Mope(MopeFor.Value)) { mourned = true; Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " waits by the doors for " + Who + "."); }
                return;
            }
            if (mourned && !Stowaway.Mourning) diedToday = mourned = false;
        }

        // host: the favourite was brought back to life mid-round
        private static void Revived(StartOfRound s, PlayerControllerB f)
        {
            if (backAt <= 0f) backAt = Time.time + ReviveSettle;
            if (Time.time < backAt || (Stowaway.Mourning && !Stowaway.MournSettled)) return;   // still walking to the body: there first
            Bounds room = s.shipInnerRoomBounds.bounds;
            Vector3 at = f.transform.position;
            bool aboard = room.Contains(new Vector3(at.x, room.center.y, at.z)) && Mathf.Abs(at.y - Stowaway.FloorY) < 3f;
            if (Stowaway.Mourning) Stowaway.Cheer(aboard ? f : null);
            diedToday = mourned = false; backAt = 0f;
            Plugin.Dbg("Jumping Spider: " + f.playerUsername + " is alive again, " + SpiderPet.Name + " is not sad any more" + (aboard ? "." : " (they are not in the ship)."));
        }

        // how far (flat) the nearest part of the favourite's body is from 'at' (99 if there is no body)
        internal static float NearestPart(Vector3 at)
        {
            PlayerControllerB p = Player; DeadBodyInfo d = p != null ? p.deadBody : null;
            if (d == null || d.bodyParts == null) return 99f;
            float best = 99f;
            foreach (Rigidbody r in d.bodyParts) { if (r == null) continue; Vector3 v = r.position - at; v.y = 0f; best = Mathf.Min(best, v.magnitude); }
            return best;
        }

        // beside the body (world): the nearest spot round it in the room that is clear of every part of it (the ragdoll can lie any way,
        // so a fixed distance toward the middle of the room can land on its legs), with nothing in the way; toward the room if that ties
        private static Vector3 BesideBody(Vector3 body)
        {
            StartOfRound s = StartOfRound.Instance;
            Bounds room = s.shipInnerRoomBounds.bounds; room.Expand(new Vector3(-0.5f, 0f, -0.5f));
            Vector3 mid = s.middleOfShipNode.position, toMid = mid - body; toMid.y = 0f; toMid = toMid.sqrMagnitude > 0.01f ? toMid.normalized : Vector3.left;
            int mask = s.collidersAndRoomMaskAndDefault;
            float floorY = Stowaway.FloorY;                          // the ship's floor (a spot up on a ledge or a crate will not do)
            Vector3 best = Vector3.zero; float bestScore = float.MinValue, bestClear = 0f;
            for (float r = Clear; r <= Clear + 1.6f; r += 0.2f)
                for (int k = 0; k < 24; k++)
                {
                    Vector3 dir = Quaternion.Euler(0f, k * 15f, 0f) * toMid;
                    Vector3 spot = body + dir * r; spot.y = body.y;
                    if (!room.Contains(new Vector3(spot.x, room.center.y, spot.z))) continue;
                    float clear = NearestPart(spot);
                    if (clear < Clear) continue;
                    float ground = Stowaway.FloorAt(spot).y;
                    if (Mathf.Abs(ground - floorY) > 0.15f) continue;                                     // not the floor: a ledge, the desk, a crate
                    if (Physics.CheckSphere(new Vector3(spot.x, ground + 0.6f, spot.z), 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;   // too close to a wall or furniture to sit
                    float knee = ground + 0.4f;
                    Vector3 eye = new Vector3(spot.x, knee, spot.z), aim = new Vector3(body.x, knee, body.z);
                    if (Physics.Linecast(eye, eye + (aim - eye).normalized * Mathf.Max(0.1f, clear - 0.3f), mask, QueryTriggerInteraction.Ignore)) continue;   // a wall or the desk between
                    float score = -r + 0.25f * Vector3.Dot(dir, toMid);   // the nearest ring wins; facing into the room adds up to 0.25 m, so it settles ties
                    if (score > bestScore) { bestScore = score; best = spot; bestClear = clear; }
                }
            if (bestScore == float.MinValue)
            {
                best = Vector3.Lerp(body, mid, 0.6f);                  // nowhere clear: well toward the middle
                bestClear = NearestPart(best);
            }
            Plugin.Dbg("Jumping Spider: sits " + bestClear.ToString("F2") + " m from the nearest part of " + Who + "'s body (its middle " + Flat(best - body).ToString("F2") + " m away; the old spot 1.1 m toward the room was " + NearestPart(body + toMid * 1.1f).ToString("F2") + " m from it; floor " + floorY.ToString("F2") + ", spot " + best.ToString("F2") + (bestScore == float.MinValue ? ", nowhere clear" : "") + ").");
            return Stowaway.FloorAt(best);
        }
        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // every game: the stowaway figure's E prompt and the creature's greeting are worked out from these
        internal static void Forget()
        {
            Key = ""; Who = ""; Count.Clear(); Names.Clear();
            SpiderGrudge.Clear(); SpiderHabits.Clear(); SpiderSulk.Clear(); SpiderManners.Clear(); SpiderLeftBehind.Clear();
            diedToday = mourned = false; backAt = 0f;
            SpiderFetch.ForgetRewards();
        }

        // ---- the save (host; DawnLib, beside the name) ----
        // Save format: first line "fav<TAB>key", then one line per crewmate "key<TAB>pets<TAB>name" (and the grudge lines, JumpingSpiderGrudge.cs). Tabs and newlines are taken out
        // of keys and names so the split can't break. Also "treats<TAB>count" and "knows<TAB>1" for its fetch lesson
        // (two fields, so older versions skip them). Change it only in a way FromBlob can still read old saves.
        internal static string Blob()
        {
            var b = new StringBuilder();
            b.Append("fav\t").Append(Key).Append('\n');
            b.Append("treats\t").Append(SpiderFetch.Treats).Append('\n');
            if (SpiderFetch.KeepsLesson) b.Append("knows\t1\n");
            if (SpiderFetch.Pats > 0) b.Append("pats\t").Append(SpiderFetch.Pats).Append('\n');     // (two fields: older versions skip it)
            if (SpiderFetch.Overnight > 0) b.Append("rem\t").Append(SpiderFetch.Overnight).Append('\n');
            foreach (KeyValuePair<string, int> kv in Count)
            {
                string n; Names.TryGetValue(kv.Key, out n);
                b.Append(kv.Key.Replace('\t', ' ').Replace('\n', ' ')).Append('\t').Append(kv.Value).Append('\t').Append((n ?? "").Replace('\t', ' ').Replace('\n', ' ')).Append('\n');
            }
            SpiderGrudge.Save(b);
            SpiderHabits.Save(b);
            SpiderSulk.Save(b);
            SpiderManners.Save(b);
            if (SpiderLeftBehind.Waiting || SpiderGrudge.Furious) b.Append("left\t").Append(SpiderLeftBehind.Moon).Append('\t').Append(SpiderLeftBehind.Treats).Append('\t').Append(SpiderLeftBehind.Craving).Append('\n');
            return b.ToString();
        }

        internal static void FromBlob(string blob)
        {
            Forget();
            if (string.IsNullOrEmpty(blob)) return;
            string fav = "";
            bool knows = false;
            int rem = 0;
            foreach (string line in blob.Split('\n'))
            {
                string[] w = line.Split('\t');
                if (w.Length >= 2 && w[0] == "fav") { fav = w[1]; continue; }
                if (w.Length == 2 && w[0] == "treats") { int.TryParse(w[1], out SpiderFetch.Treats); continue; }
                if (w.Length == 2 && w[0] == "knows") { knows = true; continue; }
                if (w.Length == 2 && w[0] == "pats") { int.TryParse(w[1], out SpiderFetch.Pats); continue; }
                if (w.Length == 2 && w[0] == "rem") { int.TryParse(w[1], out rem); continue; }
                if (SpiderGrudge.Load(w) || SpiderSulk.Load(w) || SpiderHabits.Load(w) || SpiderManners.Load(w)) continue;
                if (w.Length >= 3 && w[0] == "left") { SpiderLeftBehind.Moon = w[1]; int.TryParse(w[2], out SpiderLeftBehind.Treats); if (w.Length > 3) SpiderLeftBehind.Craving = w[3]; continue; }
                int n;
                if (w.Length >= 3 && w[0].Length > 0 && int.TryParse(w[1], out n) && n > 0) { Count[w[0]] = n; Names[w[0]] = w[2]; }
            }
            if (knows) SpiderFetch.Recall();                    // (after the count, which says how long the lesson is)
            SpiderFetch.RecallOvernight(rem);
            if (fav.Length > 0 && Count.ContainsKey(fav)) { Key = fav; Who = Names[fav]; }
            Plugin.Dbg("Jumping Spider: " + Count.Count + " crewmate(s) have petted " + SpiderPet.Name + "; favourite " + (Who.Length > 0 ? Who + " (" + Count[Key] + ")" : "none") + ".");
            Send();
        }

        // ---- telling the others ----
        internal static void Send()
        {
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(256, Unity.Collections.Allocator.Temp, 4096))
                {
                    w.WriteValueSafe(Key); w.WriteValueSafe(Who); w.WriteValueSafe(SpiderGrudge.Keys());
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: favourite message not sent (" + e.Message + ")"); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                string k, w, cross; reader.ReadValueSafe(out k); reader.ReadValueSafe(out w); reader.ReadValueSafe(out cross);
                Key = k ?? ""; Who = w ?? ""; SpiderGrudge.SetKeys(cross);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: favourite message failed (" + e.Message + ")"); }
        }

        internal static string Report()
        {
            string r = "fav=" + (Who.Length > 0 ? Who : "-") + " key=" + Key + " died=" + diedToday + " mourned=" + mourned + " counts:";
            foreach (KeyValuePair<string, int> kv in Count) r += " " + kv.Key + "=" + kv.Value;
            return r;
        }
    }
}
