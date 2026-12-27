// Jumper against tarantula (Militus, 7 Dec 2026). A wild jumping spider that meets a Tarantula Wolf Spider out of its burrow (within
// MeetRange, in sight) squares up to it: both rear up in their threat displays for a couple of seconds (the tarantula right up, front two pairs of legs
// and pedipalps flared, fangs bared). Then, two or three times
// (at random):
//   coil    both come down out of their displays (Militus, 7 Dec 2026); the tarantula draws back and down, low, quivering, fangs
//           working, and gathers itself (CoilTime), the jumper low and still, watching it;
//   lunge   it springs, fast and low, at where the jumper stands, front legs raised, and strikes down as it lands, with a thud;
//           the jumper leaves it late and leaps well clear to one side. One time in three (FeintChance) it feints first: a quick
//           short hop one way just before the spring, which the tarantula goes for, then its real leap the other way;
//   recover the tarantula gathers itself where it landed; the jumper, landed low and turned to it, rears up and hisses;
//   circle  the jumper hops back out of reach and circles it slowly, watching it, and the tarantula turns to keep it in front.
// Then both back off to ApartRange and that jumper keeps away from that tarantula for ApartFor seconds.
// The named pet keeps clear of tarantulas, unless its favourite crew member is being hunted, pounced on or carried off by one and it
// is within PetRange: then it runs in and starts the same fight. The tarantula is busy with it, so the favourite can get away; one
// it was carrying is dropped, still wrapped. Someone the pet is treating, escorting or guarding
// (JumpingSpiderMedic.cs) counts in the same way, in place of the favourite; it goes back to them after.
// After the fight the tarantula leaves that crewmate alone for SpareFor seconds. On the
// last lunge the pet is clipped one time in five (ClipChance): knocked back (no damage), it scuttles back to the ship (looking after someone: it only flinches, and goes back to them).
// The host decides (it owns both creatures; a fight only starts when it owns both). The jumper's part goes out with its own mood
// messages (the threat display, its hops), where the tarantula is with its movement (TarantulaAI), and what it is doing with this
// file's message, so every game poses it. The tarantula's side of the moving is in TarantulaAI.Fight.cs.
// Nothing leaves the ground it can stand on (Militus, 7 Dec 2026): the lunge is checked against walls when it is aimed and against
// the ground under it every frame; every hop of the jumper's lands on the navmesh, with nothing between and its arc clear.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static partial class SpiderFight
    {
        internal static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "JumperTarantulaFights", true,
                "A wild jumping spider that meets a Tarantula Wolf Spider squares up to it: both rear up, the tarantula lunges, the jumper side-steps, two or three times, then they back off and keep apart for a while. The named spider only steps in when its favourite crew member is being hunted, pounced on or carried off by one (the tarantula drops a carried crewmate, still wrapped). Only the host's setting matters.");
        }
        internal static bool Enabled { get { return On == null || On.Value; } }

        // tuning, live with the kit on the host: 'set SpiderCocoon.SpiderFight.ClipChance 1'
        internal static float MeetRange = 8f;         // m: a wild jumper this near a tarantula (in sight) squares up to it
        internal static float SquareTime = 2f;        // s: both rear up this long before the first coil
        internal static float AgainMin = 1.6f, AgainMax = 2.8f;   // s: then the jumper circles this long between lunges
        internal static float CoilTime = 1.1f;        // s: the tell: the tarantula rears right up, draws back and gathers itself
        internal static float LungeSpeed = 22f;       // m/s: the lunge (its pounce: about 15)
        internal static float LungeMinTime = 0.22f, LungeMaxTime = 0.42f;   // s: in the air, at least and at most
        internal static float LungeHigh = 0.7f;       // m: how high the lunge goes (its pounce: 1.3)
        internal static float LungeShort = 0.6f;      // it lands this far short of where the jumper stood (times the tarantula's size, TarantulaHunt.K)
        internal static float LungeMost = 10f;        // m: further off than this the tarantula steps closer before it coils
        internal static float RecoverTime = 1.4f;     // s: after it lands it gathers itself; the jumper hisses at it
        internal static float DodgeLate = 0.06f;      // s: into the lunge before the jumper leaps aside
        internal static float SideMin = 4.5f, SideFar = 6f;        // m: how far the jumper leaps aside (a tarantula's legs reach about 3 m)
        internal static float BackMin = 2.5f, BackFar = 3.5f;      // m: then it hops back this far (Militus, 7 Dec 2026), unless it is BackUntil away already
        internal static float BackUntil = 7.5f;
        internal static float CircleSpeed = 1.8f, CircleNear = 5.5f;   // m/s, m: circling between lunges, no nearer than this
        internal static float FeintChance = 0.33f;    // a dodge starts with a feint the other way this often (Militus, 7 Dec 2026)
        internal static float FeintHop = 0.9f, FeintTime = 0.16f, FeintEarly = 0.22f;   // m, s: the feint's hop, and how long before the spring it starts
        internal static float FeintLead = 4f;         // m: the tarantula goes for a spot this far to the feint's side
        internal static float ApartRange = 12f;       // m: after the fight both back off to this
        internal static float ApartMost = 8f;         // s: (or for this long at most)
        internal static float ApartFor = 30f;         // s: then that jumper keeps this far from that tarantula for this long
        internal static float PetRange = 15f;         // m: the pet steps in when it is this near its favourite (or the tarantula)
        internal static float RunMost = 15f;          // s: running in that long without getting there: it gives up
        internal static float RunStop = 6f;           // m: it stops running in this near the tarantula and squares up
        internal static float RunSpeed = 8f;          // m/s
        internal static float SpareFor = 10f;         // s: after the fight the tarantula leaves the favourite alone this long
        internal static float ClipChance = 0.2f;      // the last lunge clips the pet one time in five
        internal static float PetClear = 10f;         // m: otherwise the pet keeps at least this far from a tarantula out of its burrow
        internal static float StepSpeed = 3f, BackSpeed = 4f;      // m/s: the tarantula stepping closer, and backing off
        internal const string Name = "HungToDry.SpiderFight";

        // Sent over the network as a byte: add new phases at the end only.
        internal enum Phase : byte { None, Run, Square, Lunge, Apart, Coil, Recover }

        // host: one fight
        internal sealed class Bout
        {
            public JumpingSpiderAI J; public TarantulaAI T; public bool Pet, Turned; public PlayerControllerB Saved;
            public bool Nipped, BackedOff; public int NipRound; public float NippedAt;   // JumperTarantulaNip.cs
            public Phase P; public float At, Hold, Ticked, NextSend, Dur; public int Left, Round; public bool Clip, Dodged;
            public bool Decided, HasDodge, Feint, Went; public Vector3 DodgeDir, FeintTo, Origin; public float CircleDir = 1f;
            public Vector3 From, To;                 // the lunge under way (the tarantula's body, take-off and landing)
            public ulong JId, TId;
        }

        // every game: what each tarantula in a fight is doing (host: from its fights; the others: from the message)
        private sealed class View { public ulong J; public Phase P; public float At, Dur; }

        private static readonly Dictionary<ulong, View> views = new Dictionary<ulong, View>();       // by the tarantula's network id
        private static readonly Dictionary<ulong, Bout> byT = new Dictionary<ulong, Bout>();          // host
        private static readonly Dictionary<ulong, Bout> byJ = new Dictionary<ulong, Bout>();          // host
        private static readonly Dictionary<ulong, float> spare = new Dictionary<ulong, float>();       // host: crewmate -> left alone until
        private static readonly Dictionary<KeyValuePair<ulong, ulong>, float> apart = new Dictionary<KeyValuePair<ulong, ulong>, float>();   // host: (jumper, tarantula) -> apart until
        private static readonly HashSet<ulong> hurt = new HashSet<ulong>();                            // host: clipped pets, running home

        // ---- asked by the rest of the mod ----
        internal static Bout Of(JumpingSpiderAI j)
        {
            Bout b;
            if (j == null || j.NetworkObject == null || !byJ.TryGetValue(j.NetworkObjectId, out b)) return null;
            return BothThere(b);
        }
        internal static Bout Of(TarantulaAI t)
        {
            Bout b;
            if (t == null || t.NetworkObject == null || !byT.TryGetValue(t.NetworkObjectId, out b)) return null;
            return BothThere(b);
        }

        // a fight that has lost one of its two is dropped
        private static Bout BothThere(Bout b)
        {
            if (b.J == null || b.T == null) { Drop(b); return null; }
            return b;
        }

        // host (TarantulaHunt.Prey): the tarantula leaves this crewmate alone for now
        internal static bool Spared(PlayerControllerB p)
        {
            float until; return p != null && spare.TryGetValue(p.playerClientId, out until) && Time.time < until;
        }

        internal static void Spare(PlayerControllerB p, float seconds) { if (p != null) spare[p.playerClientId] = Time.time + seconds; }
        internal static void Unspare(PlayerControllerB p) { if (p != null) spare.Remove(p.playerClientId); }   // (grabbed all the same)

        // host (SpiderPet.Tick): a pet clipped by a tarantula runs back to the ship
        internal static bool Hurt(JumpingSpiderAI j) { return j != null && j.NetworkObject != null && hurt.Contains(j.NetworkObjectId); }
        internal static void Forget(JumpingSpiderAI j) { if (j != null) hurt.Remove(j.NetworkObjectId); }   // gone: nothing left to remember

        // every game (TarantulaAI): in a fight / rearing up at a jumper / lunging at it
        internal static bool InView(TarantulaAI s) { View v = ViewOf(s); return v != null && v.P >= Phase.Square; }
        internal static bool Rearing(TarantulaAI s) { View v = ViewOf(s); return v != null && v.P == Phase.Square && v.Dur > 0.5f; }   // (the display: only before the first lunge; it comes down out of it before it coils. Militus, 7 Dec 2026)
        internal static bool Lunging(TarantulaAI s) { View v = ViewOf(s); return v != null && v.P == Phase.Lunge && Time.time - v.At < v.Dur + 0.05f; }
        // how high the lunge has it off the ground; 'late' = how far behind the other games play its position
        internal static float LungeHeight(TarantulaAI s, float late)
        {
            View v = ViewOf(s);
            if (v == null || v.P != Phase.Lunge) return 0f;
            return Mathf.Sin(Mathf.Clamp01((Time.time - v.At - late) / Mathf.Max(0.05f, v.Dur)) * Mathf.PI) * LungeHigh;
        }
        private static View ViewOf(TarantulaAI s)
        {
            View v;
            if (s == null || s.NetworkObject == null || !views.TryGetValue(s.NetworkObjectId, out v)) return null;
            if (Time.time - v.At > 20f) { views.Remove(s.NetworkObjectId); return null; }   // (a lost end message: no phase lasts this long)
            return v;
        }

        internal static Vector3 At(TarantulaAI t) { return t.transform.position; }

        // a tarantula out of its burrow, free to fight (owner)
        private static bool Free(TarantulaAI t)
        {
            return t.IsOwner && t.NetworkObject != null && Of(t) == null && t.OutOfBurrow && !t.Busy;
        }

        private static IEnumerable<TarantulaAI> Tarantulas()
        {
            foreach (TarantulaAI t in TarantulaAI.All.Values)
                if (t != null && !t.isEnemyDead) yield return t;
        }

        private static bool InSight(Vector3 a, Vector3 b)
        {
            return !Physics.Linecast(a + Vector3.up * 0.9f, b + Vector3.up * 0.9f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        static partial void TestNoRoom(ref bool none);

        // host: room for the lunges (Militus, 7 Dec 2026): the two of them on one level, with ground to walk on all the way between them
        // (no ledge, drop, wall or gap). Without it no lunge: they stand and display at each other, then go their separate ways.
        internal static bool Room(TarantulaAI t, JumpingSpiderAI j)
        {
            Vector3 a = t.transform.position, b = j.transform.position;
            bool none = false;
            TestNoRoom(ref none);                       // (only test builds have a body for it: FightTest.cs)
            if (none || Mathf.Abs(a.y - b.y) > 1.5f) return false;
            NavMeshHit ha, hb, cut;
            if (!NavMesh.SamplePosition(a, out ha, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out hb, 1f, NavMesh.AllAreas)) return false;
            return !NavMesh.Raycast(ha.position, hb.position, out cut, NavMesh.AllAreas);
        }

        // host: a tarantula a wild jumper squares up to, or null
        internal static TarantulaAI Meet(JumpingSpiderAI j)
        {
            TarantulaAI best = null; float bd = MeetRange;
            Vector3 me = j.transform.position;
            foreach (TarantulaAI t in Tarantulas())
            {
                if (!Free(t) || Apart(j, t)) continue;
                Vector3 d = At(t) - me;
                if (Mathf.Abs(d.y) > 3f || d.magnitude > bd || !InSight(me, At(t))) continue;
                bd = d.magnitude; best = t;
            }
            return best;
        }

        // host: a tarantula out of its burrow within 'range' of 'at' (alive, any owner), or null
        internal static TarantulaAI Near(Vector3 at, float range, JumpingSpiderAI onlyApartFrom)
        {
            TarantulaAI best = null; float bd = range;
            foreach (TarantulaAI t in Tarantulas())
            {
                if (!t.OutOfBurrow) continue;
                if (onlyApartFrom != null && !Apart(onlyApartFrom, t)) continue;
                float d = Vector3.Distance(At(t), at);
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

        internal static bool Apart(JumpingSpiderAI j, TarantulaAI t)
        {
            float until; var k = new KeyValuePair<ulong, ulong>(j.NetworkObjectId, t.NetworkObjectId);
            if (!apart.TryGetValue(k, out until)) return false;
            if (Time.time < until) return true;
            apart.Remove(k); return false;
        }

        // host: a tarantula after 'fav', the pet's favourite or the one it is looking after (hunting them, rearing or leaping at them,
        // or with its venom in them) with the pet near enough to step in, or null
        internal static TarantulaAI Endangering(JumpingSpiderAI pet, PlayerControllerB fav)
        {
            if (fav == null || Spared(fav)) return null;
            Vector3 me = pet.transform.position;
            foreach (TarantulaAI t in Tarantulas())
            {
                if (!t.IsOwner || t.NetworkObject == null || Of(t) != null || t.Retreating || t.Boarded) continue;   // (aboard there is no nav mesh to fight on)
                bool hunted = fav.isPlayerControlled && !fav.isPlayerDead && t.After(fav);
                if (!hunted && !t.Holds(fav)) continue;
                float d = Mathf.Min(Vector3.Distance(me, fav.transform.position), Vector3.Distance(me, At(t)));
                if (d > PetRange || Mathf.Abs(At(t).y - me.y) > 6f) continue;
                return t;
            }
            return null;
        }

        // host: a tarantula within 'range' of 'at' that is after 'p' (hunting, rearing or leaping at them), or null
        internal static TarantulaAI Charging(PlayerControllerB p, Vector3 at, float range)
        {
            foreach (TarantulaAI t in Tarantulas())
                if (t.IsOwner && !t.Retreating && t.After(p) && Vector3.Distance(At(t), at) <= range) return t;
            return null;
        }

        // host: a tarantula near the pet with anyone at all in its mouth (Militus, 23 Dec), and who, or null. Not held back by the
        // spared time or by having just fought that one (someone grabbed again is saved again): only by MouthPause after any pet fight.
        internal static float MouthPause = 3f;        // s
        internal static TarantulaAI Mouthful(JumpingSpiderAI pet, out PlayerControllerB who)
        {
            Vector3 me = pet.transform.position;
            who = null;
            if (Time.time < pet.mouthAfter) return null;
            foreach (TarantulaAI t in Tarantulas())
            {
                who = t.Mouthed;
                if (who == null || !t.IsOwner || t.NetworkObject == null || Of(t) != null || t.Retreating || t.Boarded) continue;
                if (Vector3.Distance(At(t), me) <= PetRange && Mathf.Abs(At(t).y - me.y) <= 6f) return t;
            }
            who = null;
            return null;
        }

        // ---- host: starting, moving on and ending a fight ----
        // ward: a wild jumper running in to take the tarantula off 'saved', as the pet does, but never clipped
        internal static Bout Begin(JumpingSpiderAI j, TarantulaAI t, bool pet, PlayerControllerB saved, bool ward = false)
        {
            Bout b = new Bout { J = j, T = t, Pet = pet, Saved = saved, JId = j.NetworkObjectId, TId = t.NetworkObjectId, Left = UnityEngine.Random.Range(2, 4), Ticked = Time.time };
            byJ[b.JId] = b; byT[b.TId] = b;
            j.MedicLeftOff();
            Set(b, pet || ward ? Phase.Run : Phase.Square, SquareTime);
            Plugin.Log.LogInfo("Spider fight: " + (pet || ward ? (pet ? SpiderPet.Name : "a wild jumping spider") + " runs in to save " + (saved != null ? saved.playerUsername : "its favourite") + " from" : "a jumping spider squares up to") + " a tarantula " + Vector3.Distance(j.transform.position, At(t)).ToString("0.0") + " m away (" + b.Left + " lunges).");
            return b;
        }

        internal static void Set(Bout b, Phase p, float hold)
        {
            b.P = p; b.At = Time.time; b.Hold = hold;
            if (p == Phase.Square) b.Dur = b.Round == 0 ? 1f : 0f;      // (sent along: 1 = the two of them displaying, 0 = circling)
            if (p >= Phase.Square) b.T.FightTakeOver();         // the tarantula is busy: nothing of its own hunt carries on
            View v; if (!views.TryGetValue(b.TId, out v)) views[b.TId] = v = new View();
            v.J = b.JId; v.P = p; v.At = b.At; v.Dur = b.Dur;
            if (p == Phase.Recover) Thud(b.T);
            Send(b);
        }

        // the fight is over (or broken off)
        internal static void End(Bout b, string why)
        {
            if (b.J != null && b.T != null && b.P >= Phase.Square) apart[new KeyValuePair<ulong, ulong>(b.JId, b.TId)] = Time.time + ApartFor;
            if (b.Saved != null && b.P >= Phase.Square) Spare(b.Saved, SpareFor);
            if (b.Pet && b.J != null) b.J.mouthAfter = Time.time + MouthPause;
            Plugin.Log.LogInfo("Spider fight over: " + why + ".");
            Drop(b);
        }

        private static void Drop(Bout b)
        {
            if (b.J != null) b.J.MedicLeftOff();               // every way a fight ends comes through here
            Bout o;
            if (byJ.TryGetValue(b.JId, out o) && o == b) byJ.Remove(b.JId);
            if (byT.TryGetValue(b.TId, out o) && o == b) byT.Remove(b.TId);
            views.Remove(b.TId);
            LetFall(b);                                         // (cut short during the nip: it still drops them)
            b.P = Phase.None; Send(b);
        }

        internal static void Clipped(JumpingSpiderAI j) { if (j != null && j.NetworkObject != null) hurt.Add(j.NetworkObjectId); }

        // why a fight can't go on (null: it can)
        internal static string Broken(Bout b)
        {
            if (b.J == null || b.J.isEnemyDead) return "the jumper is gone";
            if (b.T == null || b.T.isEnemyDead || !b.T.IsOwner) return "the tarantula is gone";
            if (b.T.Retreating) return "the tarantula was driven off";
            if (b.P == Phase.Run)
            {
                // (spared a moment, so it does not set off after the same one again straight away)
                if (Time.time - b.At > RunMost) { Spare(b.Saved, 3f); return "it could not get to the tarantula"; }
                if (b.Saved == null || Spared(b.Saved)) return "nobody to save";
                if (!b.Turned && !b.T.After(b.Saved) && !b.T.Holds(b.Saved)) return "the tarantula has let its favourite be";
                return null;
            }
            if (b.P == Phase.Square && Vector3.Distance(b.J.transform.position, At(b.T)) > MeetRange + 10f) return "they drifted apart";
            return null;
        }

        // host: the lunge. From the tarantula's body to just short of 'at' (where the jumper stands, or where its feint sends the
        // tarantula); never through a wall or a hillside (as TarantulaHunt.Frame's pounce: a line at body height, landing a step short
        // of anything solid).
        internal static string Stopped;              // what the last lunge aimed was cut short by (for the log), or null
        internal static void AimLunge(Bout b, Vector3 at, float shortBy)
        {
            Vector3 from = b.T.transform.position;
            Vector3 to = at - from; to.y = 0f;
            float far = to.magnitude; Vector3 d0 = far > 0.01f ? to / far : b.T.transform.forward;
            Vector3 land = from + d0 * Mathf.Max(1f, far - shortBy); land.y = at.y;
            // it lands on ground it could have walked to in a straight line (Militus, 7 Dec 2026): the line is followed over the navmesh
            // from where it stands, and stops a step short of any ledge, drop or wall on the way. Never a level below or above.
            Stopped = null;
            NavMeshHit start, edge, nh;
            Vector3 flat = new Vector3(land.x, from.y, land.z);
            if (NavMesh.SamplePosition(from, out start, 2f, NavMesh.AllAreas))
            {
                if (NavMesh.Raycast(start.position, flat, out edge, NavMesh.AllAreas))
                {
                    Vector3 stop = edge.position - d0 * 0.8f;
                    if (Vector3.Dot(stop - from, d0) < 0f) stop = start.position;
                    land = NavMesh.SamplePosition(stop, out nh, 1f, NavMesh.AllAreas) ? nh.position : start.position;
                    Stopped = "a ledge or wall";
                }
                else land = edge.position;                       // (the end of the line, on the navmesh)
            }
            else { land = from; Stopped = "no ground"; }
            Vector3 lift = Vector3.up * 1.5f; RaycastHit wall;
            if (Physics.Linecast(from + lift, land + lift, out wall, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
            {
                Stopped = wall.collider != null ? wall.collider.name : "something";
                Vector3 stop = wall.point - d0 * 1f; stop.y = land.y;
                if (Vector3.Dot(stop - from, d0) < 0f) stop = from;
                land = stop;
            }
            b.From = from; b.To = land;
            b.Dur = Mathf.Clamp(Vector3.Distance(from, land) / Mathf.Max(1f, LungeSpeed), LungeMinTime, LungeMaxTime);
        }

        // the lunge's point k (0-1) of the way, kept on or above the ground under it (as TarantulaHunt.Frame does)
        internal static Vector3 LungePoint(Vector3 from, Vector3 to, float k, out Vector3 ground)
        {
            Vector3 at = Vector3.Lerp(from, to, k);
            RaycastHit under;
            if (Physics.Raycast(new Vector3(at.x, Mathf.Max(from.y, to.y) + 3f, at.z), Vector3.down, out under, 12f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore) && under.point.y > at.y)
                at.y = under.point.y;
            ground = at;
            return at + Vector3.up * (Mathf.Sin(k * Mathf.PI) * LungeHigh);
        }

        // ---- how the tarantula looks (every game) ----
        // tuning, live with the kit: 'set SpiderCocoon.SpiderFight.RearPitch 30'
        // The display (Militus, 7 Dec 2026, with a photo of a rearing tarantula): the front legs lift straight up, no twisting at the
        // joints (TarantulaLegs.RearUp), and the body lifts a bit, front end up, to make room for them; the abdomen stays low.
        internal static float RearPitch = 38f;        // degrees: its front end comes up this far
        internal static float RearLift = 0.22f;       // model units: and the body rises
        internal static float RearPivotY = 0.30f, RearPivotZ = 0.05f;   // model units: it tips about this point (between its back legs)
        internal static float AbdomenStay = 0.8f;     // how much of the tip the abdomen does not follow (it stays low, near the ground)
        internal static float CoilBack = 0.26f, CoilDown = 0.14f, CoilNose = 7f;   // coiling (out of the display, low): it draws back and down, nose a little down
        internal static float PalpUp = 55f, PalpOut = 28f;         // degrees: the pedipalps flare up and apart
        internal static float FangUp = 26f, FangWork = 9f, FangRate = 13f;   // degrees, per second: the fangs bared, and working
        private sealed class Stance { public float Rear; public Transform ChelL, ChelR, Abdomen; public TarantulaPalps Palps; }
        private static readonly Dictionary<ulong, Stance> stances = new Dictionary<ulong, Stance>();

        // From TarantulaAI, after it has set its model for this frame and before the legs are worked out: the coil (reared right up,
        // pedipalps flared, fangs working, then down out of it and drawn back low), the strike as the lunge lands, and gathering itself
        // after. It adds to the model's own place and lean.
        internal static void Pose(TarantulaAI s, Transform model, TarantulaLegs legs)
        {
            if (s == null || model == null || s.NetworkObject == null) return;
            ulong id = s.NetworkObjectId;
            View v = ViewOf(s);
            Stance st;
            if (!stances.TryGetValue(id, out st))
            {
                if (v == null) return;
                stances[id] = st = new Stance { Palps = model.GetComponent<TarantulaPalps>() };
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "chelicera_L") st.ChelL = t; else if (t.name == "chelicera_R") st.ChelR = t; else if (t.name == "abdomen") st.Abdomen = t;
                }
            }
            float since = v != null ? Time.time - v.At : 0f, dt = Time.deltaTime;
            float rear = 0f, coil = 0f, strike = 0f, down = 0f, low = 0f;
            if (v != null && v.P == Phase.Square && v.Dur > 0.5f) rear = 1f;                                                   // the display: reared right up
            else if (v != null && v.P == Phase.Coil) coil = Mathf.Clamp01((since - 0.2f) / Mathf.Max(0.1f, CoilTime - 0.2f));   // down out of it first, then it gathers itself, low
            else if (v != null && v.P == Phase.Lunge) strike = Mathf.Clamp01((since / Mathf.Max(0.05f, v.Dur) - 0.35f) / 0.35f);     // front legs up over it as it comes
            else if (v != null && v.P == Phase.Recover)
            {
                strike = since < 0.5f ? 1f : Mathf.Clamp01(1f - (since - 0.5f) / 0.3f);
                down = Mathf.Clamp01(since / 0.09f);                                                                           // and struck down where the jumper was
                low = since < 0.12f ? since / 0.12f : Mathf.Clamp01(1f - (since - 0.12f) / 0.9f);
            }
            st.Rear = Mathf.MoveTowards(st.Rear, rear, dt * (rear > st.Rear ? 3.5f : 7f));
            if (legs != null) { legs.RearUp = st.Rear; legs.StrikeW = strike; legs.StrikeK = down; }
            if (v == null && st.Rear <= 0f) { Unpose(s, legs); return; }
            float w = st.Rear, ease = coil * coil * (3f - 2f * coil), shake = 0.004f * w + 0.014f * coil * coil;
            float scale = TarantulaModel.WearScale;
            float sw = w * w * (3f - 2f * w);                                     // (eased: it swings up, it does not slide)
            Quaternion tip = Quaternion.Euler(-RearPitch * sw + CoilNose * ease + 9f * low, 0f, 0f);
            Vector3 pivot = new Vector3(0f, RearPivotY, RearPivotZ);
            Vector3 shift = pivot - tip * pivot + new Vector3(Mathf.Sin(Time.time * 47f) * shake, RearLift * sw - CoilDown * ease - 0.09f * low + Mathf.Sin(Time.time * 53f) * shake, -CoilBack * ease);
            model.localPosition += model.localRotation * (shift * scale);
            model.localRotation *= tip;
            if (st.Abdomen != null) st.Abdomen.localRotation = Quaternion.Euler(RearPitch * AbdomenStay * sw, 0f, 0f);
            float work = Mathf.Sin(Time.time * FangRate);
            if (st.Palps != null) st.Palps.Flare = w;                             // (the pedipalps move themselves: TarantulaPalps)
            float bare = Mathf.Max(w, Mathf.Max(strike, 0.6f * coil));
            if (st.ChelL != null) st.ChelL.localRotation = Quaternion.Euler((-FangUp + FangWork * work) * bare, -6f * bare, 0f);
            if (st.ChelR != null) st.ChelR.localRotation = Quaternion.Euler((-FangUp - FangWork * work) * bare, 6f * bare, 0f);
        }

        // every game: the fight is over for this one (or it died in it): the parts the pose moved go back
        internal static void Unpose(TarantulaAI s, TarantulaLegs legs)
        {
            Stance st;
            if (s == null || s.NetworkObject == null || !stances.TryGetValue(s.NetworkObjectId, out st)) return;
            foreach (Transform t in new[] { st.ChelL, st.ChelR, st.Abdomen }) if (t != null) t.localRotation = Quaternion.identity;
            if (st.Palps != null) st.Palps.Flare = 0f;
            if (legs != null) { legs.RearUp = 0f; legs.StrikeW = 0f; legs.StrikeK = 0f; }
            stances.Remove(s.NetworkObjectId);
        }

        // every game: the lunge has landed. A heavy thud from it, and the ground shakes for whoever stands near.
        private static void Thud(TarantulaAI s)
        {
            try
            {
                if (s == null || s.isEnemyDead || StartOfRound.Instance == null) return;
                AudioClip clip = StartOfRound.Instance.playerHitGroundHard;
                if (clip != null && s.creatureSFX != null) s.creatureSFX.PlayOneShot(clip, 1f);
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me != null && !me.isPlayerDead && HUDManager.Instance != null && Vector3.Distance(me.transform.position, At(s)) < 10f) HUDManager.Instance.ShakeCamera(ScreenShakeType.Small);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider fight thud failed (" + e.Message + ")"); }
        }

        // ---- telling the others ----
        internal static void Send(Bout b)
        {
            b.NextSend = Time.time + 1f;
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(64, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(b.TId); w.WriteValueSafe(b.JId); w.WriteValueSafe((byte)b.P);
                    w.WriteValueSafe(b.From); w.WriteValueSafe(b.To); w.WriteValueSafe(Time.time - b.At); w.WriteValueSafe(b.Dur);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider fight message not sent (" + e.Message + ")"); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost) return;
                ulong t, j; byte p; Vector3 from, to; float since, dur;     // (from/to: still in the message, no longer drawn from)
                reader.ReadValueSafe(out t); reader.ReadValueSafe(out j); reader.ReadValueSafe(out p);
                reader.ReadValueSafe(out from); reader.ReadValueSafe(out to); reader.ReadValueSafe(out since); reader.ReadValueSafe(out dur);
                if ((Phase)p == Phase.None) { views.Remove(t); return; }
                View v; bool had = views.TryGetValue(t, out v);
                if (had && v.P == (Phase)p && v.J == j) return;          // the once-a-second resend of what it already draws
                if (!had) views[t] = v = new View();
                v.J = j; v.P = (Phase)p; v.Dur = dur; v.At = Time.time - Mathf.Max(0f, since);
                if (v.P == Phase.Recover && since < 0.5f)
                {
                    Unity.Netcode.NetworkObject no;
                    var nm = Unity.Netcode.NetworkManager.Singleton;
                    if (nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.TryGetValue(t, out no) && no != null) Thud(no.GetComponent<TarantulaAI>());
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider fight message failed (" + e.Message + ")"); }
        }
    }

    public partial class JumpingSpiderAI
    {
        private TarantulaAI foe;            // host: the tarantula it is facing (Update turns it to face it)
        private float nextFoeLook;

        // Host, every frame, from AttackUpdate (after hiding and dodging, before the jump queue). True = the fight has this frame.
        private bool FightUpdate()
        {
            SpiderFight.Bout b = SpiderFight.Of(this);
            if (b == null) { foe = null; return FightLook(); }
            b.Ticked = Time.time;
            if (Time.time >= b.NextSend) SpiderFight.Send(b);
            string why = SpiderFight.Broken(b);
            if (why == null && (stowed || Recalled || Hiding || stunNormalizedTimer > 0f || rescueFor != null)) why = "the jumper has something else to do";
            if (why != null)
            {
                bool flying = InFlight || mood == Mood.Landed;
                SpiderFight.End(b, why); foe = null;
                if (!flying && mood == Mood.Threat) { watching = null; SetMood(Mood.Calm); }
                return false;
            }
            foe = b.P == SpiderFight.Phase.Apart ? null : b.T;
            bool busy = InFlight || (mood == Mood.Landed && Time.time - moodAt < LandTime);   // a leap finishes first (and it lands low)
            Vector3 there = SpiderFight.At(b.T);
            float d = Vector3.Distance(transform.position, there);
            switch (b.P)
            {
                case SpiderFight.Phase.Run:
                {
                    if (busy && !(b.Nipped && !b.Turned && !InFlight)) return false;   // (landed from the nip: it lets go at once)
                    if (d > SpiderFight.RunStop && !b.Nipped) { if (mood != Mood.Calm) { hopping = false; SetMood(Mood.Calm); } return true; }   // running in (FightInterval)
                    if (mood != Mood.Threat) { hopping = false; victim = null; watching = null; looking = null; SetMood(Mood.Threat); }
                    // someone in its mouth: the pet darts at a front leg first, and it drops them as he lands (JumperTarantulaNip.cs)
                    if (!b.Turned && !b.Nipped && b.Pet && b.Saved != null && b.T.Mouthed == b.Saved && NipLeg(b)) { b.Nipped = true; b.NippedAt = Time.time; return false; }
                    if (!b.Turned) { b.Turned = true; b.T.FightTurnOnPet(); }    // (it drops what it has bitten)
                    if (b.T.ClearOfMouth) SpiderFight.Set(b, SpiderFight.Phase.Square, SpiderFight.SquareTime);
                    return true;                                    // (still coming out of its burrow: the pet stands there displaying at it)
                }
                case SpiderFight.Phase.Square:
                {
                    // first both rear up at each other; between lunges the jumper circles, low, watching it (FightInterval walks it)
                    if (busy) return false;
                    if (b.Nipped && !b.BackedOff) { b.BackedOff = true; if (NipHopBack(there)) return false; }
                    if (b.Round == 0) FightRear();
                    else FightCrouch();
                    if (Time.time - b.At < b.Hold) return true;
                    Vector3 gap = there - transform.position; gap.y = 0f;
                    if (gap.magnitude > SpiderFight.LungeMost)
                    {
                        if (Time.time - b.At > b.Hold + 6f) SpiderFight.End(b, "the tarantula never got close enough to lunge");
                        return true;                                // the tarantula steps closer (SpiderFight.Steer)
                    }
                    if (!SpiderFight.Room(b.T, this) || !FightRoom(there))
                    {
                        Plugin.Log.LogInfo("Spider fight: no room for a lunge here (a ledge, a wall or a drop too near); after their display they go their separate ways.");
                        SpiderFight.Set(b, SpiderFight.Phase.Apart, SpiderFight.ApartMost);
                        return true;
                    }
                    b.Decided = false; b.HasDodge = false; b.Feint = false; b.Went = false; b.Clip = false; b.Dodged = false;
                    FightStand();
                    FightCrouch();                                  // down out of its display before the lunge comes (Militus, 7 Dec 2026)
                    SpiderFight.Set(b, SpiderFight.Phase.Coil, SpiderFight.CoilTime);
                    return true;
                }
                case SpiderFight.Phase.Coil:
                {
                    // the tarantula's tell. The jumper holds still, watching; just before the spring it settles what it will do, and a
                    // feint goes now: a quick short hop to one side for the tarantula to go for
                    if (InFlight) return false;
                    float into = Time.time - b.At;
                    if (!b.Decided && into >= SpiderFight.CoilTime - SpiderFight.FeintEarly)
                    {
                        b.Decided = true; b.Origin = transform.position;
                        b.Clip = b.Pet && b.Left <= 1 && !(medicFor != null && medicClipped) &&   // (tending: once, not over and over
                             UnityEngine.Random.value < SpiderFight.ClipChance;
                        Vector3 to = there - transform.position; to.y = 0f;
                        Vector3 side = to.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, to.normalized) : transform.right, spot;
                        if (UnityEngine.Random.value < 0.5f) side = -side;
                        if (!b.Clip && mood != Mood.Landed)
                        {
                            if (HopSpot(side, SpiderFight.SideMin, SpiderFight.SideFar, out spot)) { b.HasDodge = true; b.DodgeDir = side; }
                            else if (HopSpot(-side, SpiderFight.SideMin, SpiderFight.SideFar, out spot)) { b.HasDodge = true; b.DodgeDir = -side; }
                            else if (to.sqrMagnitude > 0.01f)
                            {
                                // no room to either side: aside and back, or straight back
                                foreach (Vector3 way in new[] { (side - to.normalized).normalized, (-side - to.normalized).normalized, -to.normalized })
                                    if (HopSpot(way, SpiderFight.SideMin, SpiderFight.SideFar, out spot)) { b.HasDodge = true; b.DodgeDir = way; break; }
                            }
                            if (b.HasDodge && UnityEngine.Random.value < SpiderFight.FeintChance && HopSpot(-b.DodgeDir, SpiderFight.FeintHop, SpiderFight.FeintHop, out spot))
                            {
                                b.Feint = true; b.FeintTo = spot;
                                HopTo(spot, there, SpiderFight.FeintTime, 0.22f);
                                Plugin.Log.LogInfo("Spider fight: the jumper feints " + (Vector3.Dot(-b.DodgeDir, transform.right) > 0f ? "right" : "left") + ".");
                                return false;
                            }
                        }
                    }
                    if (into < SpiderFight.CoilTime) return true;
                    float shortBy = SpiderFight.LungeShort * TarantulaHunt.K;
                    if (b.Feint) SpiderFight.AimLunge(b, b.Origin - b.DodgeDir * SpiderFight.FeintLead, shortBy);          // it goes for where the feint was headed
                    else SpiderFight.AimLunge(b, transform.position, shortBy + (b.HasDodge || b.Clip ? 0f : 2f));         // (no room to leap aside: it falls well short)
                    SpiderFight.Set(b, SpiderFight.Phase.Lunge, b.Dur);
                    Plugin.Log.LogInfo("Spider fight: the tarantula lunges (" + Vector3.Distance(b.From, b.To).ToString("0.0") + " m in " + b.Dur.ToString("0.00") + " s); the jumper " + (b.Clip ? "is too slow" : b.Feint ? "has sent it the wrong way" : b.HasDodge ? "leaps aside" : "has no room to leap aside, it falls short") + (SpiderFight.Stopped != null ? " (cut short by " + SpiderFight.Stopped + ")" : "") + ".");
                    return true;
                }
                case SpiderFight.Phase.Lunge:
                {
                    // the jumper leaves it late, then leaps well clear (after a feint: the other way, the moment the feint lands)
                    if (InFlight) return false;
                    float into = Time.time - b.At;
                    if (b.HasDodge && !b.Went && into >= SpiderFight.DodgeLate)
                    {
                        b.Went = true;
                        float more = b.Feint ? SpiderFight.FeintHop : 0f; Vector3 spot;
                        if (HopSpot(b.DodgeDir, SpiderFight.SideMin + more, SpiderFight.SideFar + more, out spot)) { b.Dodged = true; HopTo(spot, there, 0f, 0f); return false; }
                        Plugin.Log.LogInfo("Spider fight: the jumper found no room to leap aside after all.");
                    }
                    if (into < b.Dur) return true;
                    SpiderFight.Set(b, SpiderFight.Phase.Recover, SpiderFight.RecoverTime);
                    if (b.Clip)
                    {
                        // looking after someone (JumpingSpiderMedic.cs), it only flinches back and returns to them: it is not hurt enough to go home
                        bool tending = medicFor != null;
                        if (tending) medicClipped = true; else SpiderFight.Clipped(this);
                        Knocked(there);
                        Plugin.Log.LogInfo("Spider fight: the lunge clips " + SpiderPet.Name + (tending ? "; it flinches back, then returns to the one it is looking after." : "; it scuttles back to the ship."));
                        SpiderFight.End(b, SpiderPet.Name + " was clipped");
                        foe = null;
                        return !InFlight;
                    }
                    return true;
                }
                case SpiderFight.Phase.Recover:
                {
                    // the tarantula gathers itself where it struck; the jumper, landed low and turned to it, rears up and hisses
                    if (busy) return !InFlight;
                    FightRear();
                    if (b.Pet && b.NipRound <= b.Round && Time.time - b.At >= 0.25f) { b.NipRound = b.Round + 1; if (NipLeg(b)) return false; }
                    if (Time.time - b.At < SpiderFight.RecoverTime) return true;
                    bool nipped = b.NipRound > b.Round;
                    b.Left--; b.Round++;
                    if (b.Left <= 0) { SpiderFight.Set(b, SpiderFight.Phase.Apart, SpiderFight.ApartMost); return true; }
                    b.CircleDir = UnityEngine.Random.value < 0.5f ? 1f : -1f;
                    SpiderFight.Set(b, SpiderFight.Phase.Square, UnityEngine.Random.Range(SpiderFight.AgainMin, SpiderFight.AgainMax));
                    // back out of reach first (so the next lunge has further to come)
                    Vector3 away = transform.position - there; away.y = 0f; Vector3 back;
                    if (nipped && NipHopBack(there)) return false;      // further, from right beside it
                    if (away.magnitude < SpiderFight.BackUntil && away.sqrMagnitude > 0.01f && HopSpot(away.normalized, SpiderFight.BackMin, SpiderFight.BackFar, out back))
                    {
                        HopTo(back, there, 0f, 0f);
                        return false;
                    }
                    return true;
                }
                case SpiderFight.Phase.Apart:
                {
                    if (d >= SpiderFight.ApartRange || Time.time - b.At >= SpiderFight.ApartMost) { SpiderFight.End(b, "they backed off (" + d.ToString("0.0") + " m apart)"); foe = null; }
                    if (busy) return false;
                    FightCrouch();
                    fleeUntil = Mathf.Max(fleeUntil, Time.time + 1.5f); fleeFrom = there; nextTry = Mathf.Max(nextTry, Time.time + 3f);
                    return true;
                }
            }
            return false;
        }

        // Host: up into the threat display at the tarantula, if it is not in it already
        private void FightRear()
        {
            if (mood == Mood.Threat) return;
            hopping = false; skitterBack = Mood.Calm; victim = null; watching = null; looking = null;
            SetMood(Mood.Threat);
        }

        // Host: down low and calm, if it is not already
        private void FightCrouch()
        {
            if (mood == Mood.Calm) return;
            hopping = false; skitterBack = Mood.Calm; watching = null;
            SetMood(Mood.Calm);
        }

        // Host: not fighting. The pet: its favourite in trouble? Otherwise it keeps clear. A wild one: a tarantula to square up to, or
        // one it fought lately to keep away from.
        internal float mouthAfter;                          // host: the pet's short rest before it goes for a mouthful again
        private bool FightLook()
        {
            // with a patient on his head he starts no fight, he gets them away (JumpingSpiderFlee.cs) unless cornered; towing, he lets go and faces it off
            if (medicOnHead && medicHolding && medicStage == MedicCarry && !SpiderRide.Tow && Time.time >= medicCorneredUntil) return false;
            if (!SpiderFight.Enabled || isEnemyDead || stowed || Recalled || rescueFor != null || Jumping || Hiding || stunNormalizedTimer > 0f || !Settled
                || agent == null || !agent.enabled || !agent.isOnNavMesh || Time.time < nextFoeLook || TarantulaEntity.Type == null) return false;
            nextFoeLook = Time.time + 0.4f;
            bool calm = mood == Mood.Calm || mood == Mood.Greet;
            if (SpiderPet.Is(this))
            {
                PlayerControllerB fav = medicFor;                 // the one it is looking after comes before its favourite
                if (fav == null && SpiderFavourite.Has) fav = SpiderFavourite.Player;
                TarantulaAI t = SpiderFight.Endangering(this, fav);
                bool mouthCatch = false;
                // or anyone being carried off in its mouth (not while his own patient is on his head)
                if (t == null && !(medicOnHead && medicHolding)) { PlayerControllerB caught; t = SpiderFight.Mouthful(this, out caught); if (t != null) { fav = caught; mouthCatch = true; } }
                if (t != null && (calm || mood == Mood.Threat || mood == Mood.Annoyed || (medicFor != null && mood == Mood.Guard)))
                {
                    helping = false; victim = null; watching = null; looking = null; fleeUntil = 0f;
                    if (mood != Mood.Calm) SetMood(Mood.Calm);
                    if (mouthCatch) SpiderFight.Unspare(fav);      // (else the fight ends at once: "nobody to save")
                    SpiderFight.Begin(this, t, true, fav);
                    foe = t;
                    return true;
                }
                TarantulaAI near = calm ? SpiderFight.Near(transform.position, SpiderFight.PetClear, null) : null;
                if (near != null) KeepClear(near);
                return false;
            }
            if (!calm) return false;
            TarantulaAI fought = SpiderFight.Near(transform.position, SpiderFight.ApartRange, this);
            if (fought != null) { KeepClear(fought); return false; }
            TarantulaAI m = SpiderFight.Meet(this);
            if (m == null) return false;
            if (mood == Mood.Greet) greetReadyAt = Time.time + GreetCooldown;
            helping = false; hopping = false; victim = null; watching = null; looking = null; fleeUntil = 0f; skitters = 0;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
            SpiderFight.Begin(this, m, false, null);
            foe = m;
            SetMood(Mood.Threat);
            return true;
        }

        // Host: back away from a tarantula it is not going to fight
        private void KeepClear(TarantulaAI t)
        {
            if (mood == Mood.Greet) SetMood(Mood.Calm);
            watching = null; fleeUntil = Mathf.Max(fleeUntil, Time.time + 2.5f); fleeFrom = SpiderFight.At(t);
        }

        // Host: a wild jumper asked to step in while the medic gets 'p' away. True = it has taken the tarantula on.
        private bool WardOff(TarantulaAI t, PlayerControllerB p)
        {
            if (SpiderPet.Is(this) || !IsOwner || NetworkObject == null || isEnemyDead || stowed || Recalled || rescueFor != null || Jumping || Hiding
                || stunNormalizedTimer > 0f || !Settled || agent == null || !agent.enabled || !agent.isOnNavMesh
                || (mood != Mood.Calm && mood != Mood.Greet && !(medicBoss != null && mood == Mood.Guard)) || SpiderFight.Of(this) != null || SpiderFight.Apart(this, t) || !t.OutOfBurrow || t.Holds(p)) return false;   // (just fought it: it stays away)
            // one helping him carry is the nearest wild one there is: it lets go and goes (as in HelperUpdate, JumpingSpiderMedic.cs)
            if (medicBoss != null) { medicBoss = null; medicFor = null; medicStage = 0; hasGoal = false; MedicSend(); SetMood(Mood.Calm); }
            if (mood == Mood.Greet) { greetReadyAt = Time.time + GreetCooldown; SetMood(Mood.Calm); }
            helping = false; hopping = false; victim = null; watching = null; looking = null; fleeUntil = 0f; skitters = 0;
            SpiderFight.Begin(this, t, false, p, true);
            foe = t;
            return true;
        }

        // Host: room for the jumper's part (Militus, 7 Dec 2026): somewhere to leap clear of a lunge from 'there'
        private bool FightRoom(Vector3 there)
        {
            Vector3 to = there - transform.position, spot; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return false;
            to.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, to);
            foreach (Vector3 way in new[] { side, -side, (side - to).normalized, (-side - to).normalized, -to })
                if (HopSpot(way, SpiderFight.SideMin, SpiderFight.SideFar, out spot)) return true;
            return false;
        }

        // Host: standing still where it is
        private void FightStand()
        {
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (agent != null && agent.enabled) { agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath(); }
        }

        // Host: somewhere to hop to, min to far metres from here along 'dir' (flat, a unit), tried shorter twice. Checked as a
        // side-step is (JumpingSpiderSideways.cs): ground to walk on there, no wall or edge between, not into water or a hazard, the
        // arc clear.
        private bool HopSpot(Vector3 dir, float min, float far, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || stunNormalizedTimer > 0f) return false;
            Vector3 from = transform.position;
            float len = UnityEngine.Random.Range(min, Mathf.Max(min, far));
            for (int i = 0; i < 3; i++, len *= 0.8f)
            {
                NavMeshHit h, hit;
                if (!NavMesh.SamplePosition(from + dir * len, out h, 1f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(h.position.y - from.y) > 1.2f || Flat(h.position, from) < min * 0.6f) continue;
                if (NavMesh.Raycast(from, h.position, out hit, NavMesh.AllAreas)) continue;       // a wall or an edge in between
                if (StowWeather.Wet(h.position) || AvoidAt(h.position)) continue;
                if (!ArcClear(from, h.position, 0.35f + 0.1f * Vector3.Distance(from, h.position))) continue;
                spot = h.position; return true;
            }
            return false;
        }

        // Host: the hop there, facing 'watch' all the way (dur, arc: 0 = as a side-step's)
        private void HopTo(Vector3 spot, Vector3 watch, float dur, float arc)
        {
            Vector3 from = transform.position; float len = Vector3.Distance(from, spot);
            leapFrom = from; leapTo = spot;
            leapDur = dur > 0f ? dur : Mathf.Clamp(len / LeapSpeed, 0.3f, 0.5f); leapArc = arc > 0f ? arc : 0.35f + 0.1f * len;
            hopping = true; skitterBack = Mood.Calm; skitterTo = leapTo; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false;
            FaceWhileLeaping(watch);
            SetMood(Mood.Hop);
        }

        // Host, from the AI interval: the pet running in to its favourite's rescue, and the circling between lunges. True = handled.
        private bool FightInterval()
        {
            SpiderFight.Bout b = SpiderFight.Of(this);
            if (b == null || mood != Mood.Calm || b.P == SpiderFight.Phase.Apart || b.P == SpiderFight.Phase.None) return false;
            watching = null;
            if (b.P == SpiderFight.Phase.Run) FightRunIn(SpiderFight.At(b.T));
            else FightCircle(b);
            base.DoAIInterval();
            return true;
        }

        private void FightRunIn(Vector3 there)
        {
            if (Vector3.Distance(there, transform.position) > SpiderFight.RunStop) { agent.speed = SpiderFight.RunSpeed; SetDestinationToPosition(there, false); }
            else { moveTowardsDestination = false; agent.speed = 0f; if (agent.hasPath) agent.ResetPath(); }
        }

        // between lunges it walks round the tarantula; otherwise (or with nowhere to go) it stands
        private void FightCircle(SpiderFight.Bout b)
        {
            Vector3 mid = SpiderFight.At(b.T), r = transform.position - mid; r.y = 0f;
            NavMeshHit h;
            if (b.P == SpiderFight.Phase.Square && b.Round > 0 && r.sqrMagnitude > 0.01f
                && NavMesh.SamplePosition(mid + Quaternion.AngleAxis(30f * b.CircleDir, Vector3.up) * r.normalized * Mathf.Clamp(r.magnitude, SpiderFight.CircleNear, SpiderFight.LungeMost - 1f), out h, 2f, NavMesh.AllAreas)
                && !StowWeather.Wet(h.position))
            { agent.speed = SpiderFight.CircleSpeed; SetDestinationToPosition(h.position, false); }
            else FightStand();
        }

        // Host: clipped by the lunge, a low hop back away from it, still facing it (checked against the ground and walls like a side-step:
        // somewhere to walk at the end, nothing in the way, the arc clear). Nowhere to go: it stays where it is.
        private void Knocked(Vector3 from)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            Vector3 me = transform.position, away = me - from; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            foreach (float len in new[] { 3f, 2f, 1.2f })
            {
                NavMeshHit h, hit;
                if (!NavMesh.SamplePosition(me + away * len, out h, 1.5f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(h.position.y - me.y) > 1.5f || NavMesh.Raycast(me, h.position, out hit, NavMesh.AllAreas)) continue;
                if (StowWeather.Wet(h.position) || !ArcClear(me, h.position, 0.6f)) continue;
                leapFrom = me; leapTo = h.position; leapDur = 0.5f; leapArc = 0.6f;
                hopping = true; skitterBack = Mood.Calm; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); agent.enabled = false;
                FaceWhileLeaping(from);
                SetMood(Mood.Hop);
                return;
            }
        }
    }
}
