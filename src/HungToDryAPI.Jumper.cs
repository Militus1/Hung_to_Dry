using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HungToDry;
using SpiderCocoon;
using UnityEngine;

namespace HungToDry
{
    /// <summary>What a jumping spider is doing right now. New values are only ever added at the end.</summary>
    public enum JumperActivity
    {
        /// <summary>Roaming or standing about.</summary>
        Idle,
        /// <summary>Stopped to greet a player.</summary>
        Greeting,
        /// <summary>Rearing up just before it lunges.</summary>
        Warning,
        /// <summary>In a hop or climb, or just landed from one.</summary>
        Leaping,
        /// <summary>Going to pull a tulip snake off a player.</summary>
        Helping,
        /// <summary>Creeping up on or pouncing at prey.</summary>
        Hunting,
        /// <summary>Eating what it caught.</summary>
        Eating,
        /// <summary>Riding on a player's head.</summary>
        Riding,
        /// <summary>Sitting on a trunk, wall or ledge.</summary>
        Perched,
        /// <summary>Dancing, or going to a boombox.</summary>
        Dancing,
        /// <summary>Hiding from something big.</summary>
        Hiding,
        /// <summary>Rearing up at somebody who is bothering it.</summary>
        Threatening,
        /// <summary>Annoyed at having been hit.</summary>
        Annoyed,
        /// <summary>Dead.</summary>
        Dead
    }

    public static partial class HungToDryAPI
    {
        /// <summary>
        /// The jumping spider. A jumper is an <see cref="EnemyAI"/>. The "pet" is the stowaway the crew has named: out on a
        /// moon it is a jumper like any other, but aboard the ship it is not an enemy, so it has a name and a position and
        /// no EnemyAI. Queries and events work on every player's game; requests work on the host only.
        /// </summary>
        public static class Jumper
        {
            // ---------------- Queries ----------------

            /// <summary>This enemy is a jumping spider.</summary>
            public static bool IsJumper(EnemyAI enemy) { return enemy is JumpingSpiderAI; }

            /// <summary>Every jumper enemy there is right now, dead ones included. A new list each call.</summary>
            public static List<EnemyAI> GetAll()
            {
                List<EnemyAI> list = new List<EnemyAI>();
                foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null) list.Add(a);
                return list;
            }

            /// <summary>What this jumper is doing. Idle for anything that is not a jumper.</summary>
            public static JumperActivity GetActivity(EnemyAI jumper)
            {
                JumpingSpiderAI a = jumper as JumpingSpiderAI;
                return a != null ? a.ApiActivity : JumperActivity.Idle;
            }

            /// <summary>The player whose head this jumper is riding, or null.</summary>
            public static PlayerControllerB GetRiddenPlayer(EnemyAI jumper)
            {
                JumpingSpiderAI a = jumper as JumpingSpiderAI;
                return a != null ? a.ApiRidden : null;
            }

            /// <summary>A jumper is riding this player's head: a wild one, or the pet going out of the airlock with them.</summary>
            public static bool IsBeingRidden(PlayerControllerB player)
            {
                return player != null && (Stowaway.ApiRidden == player || GetRider(player) != null);
            }

            /// <summary>The jumper enemy riding this player's head, or null (also null for the pet's ride when the crew is fired).</summary>
            public static EnemyAI GetRider(PlayerControllerB player)
            {
                if (player == null) return null;
                foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null && a.ApiRidden == player) return a;
                return null;
            }

            /// <summary>The pet's name, or "" when the crew has no named jumper.</summary>
            public static string PetName { get { return SpiderPet.Name; } }

            /// <summary>This enemy is the named pet, out on the moon.</summary>
            public static bool IsPet(EnemyAI enemy) { return SpiderPet.Is(enemy as JumpingSpiderAI); }

            /// <summary>The pet's enemy while it is out on the moon; null when there is no pet or it is aboard the ship.</summary>
            public static EnemyAI GetPet()
            {
                foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null && SpiderPet.Is(a)) return a;
                return null;
            }

            /// <summary>The pet is the stowaway aboard the ship (or on its short trips to and from it).</summary>
            public static bool IsPetAboard { get { return SpiderPet.Named && Stowaway.Taken; } }

            /// <summary>Where the pet is, out on the moon or aboard; null when there is no pet, or it is out of sight in stealth.</summary>
            public static Vector3? GetPetPosition()
            {
                if (!SpiderPet.Named) return null;
                EnemyAI pet = GetPet();
                if (pet != null) return pet.transform.position;
                GameObject aboard = Stowaway.Prop;
                return aboard != null ? aboard.transform.position : (Vector3?)null;
            }

            /// <summary>The pet's favourite crew member (alive or dead), or null.</summary>
            public static PlayerControllerB GetFavourite() { return SpiderFavourite.Player; }

            /// <summary>The pet is aboard the ship, sad that its favourite has died (see <see cref="OnMourningStarted"/>).</summary>
            public static bool IsMourning { get { return SpiderPet.Named && Stowaway.Mourning; } }

            /// <summary>The player this jumper is putting on a threat display at (rearing up at someone who rushed it), or null.</summary>
            public static PlayerControllerB GetThreatenedPlayer(EnemyAI jumper)
            {
                JumpingSpiderAI a = jumper as JumpingSpiderAI;
                return a != null ? a.ApiThreatened : null;
            }

            // ---------------- Requests (host only) ----------------

            /// <summary>
            /// Host only. A jumper riding this player, or about to hop on, gets off. It does not come back for a few minutes.
            /// The pet's ride out of the airlock is not affected. Returns false on a joiner's game or when there is none.
            /// </summary>
            public static bool HopOff(PlayerControllerB player)
            {
                if (!Net.IsHost || player == null) return false;
                bool any = false;
                foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values) if (a != null) any |= a.ApiHopOff(player);
                return any;
            }

            /// <summary>
            /// Host only. Jumpers stop hunting this creature (manticoils, snare fleas, and tulip snakes they would pull off a
            /// player). Pass false to allow it again. A pounce already in the air still lands. Returns false on a joiner's game.
            /// </summary>
            public static bool LeaveAlone(EnemyAI creature, bool leave = true)
            {
                if (!Net.IsHost || creature == null) return false;
                JumpingSpiderAI.ApiLeftAlone.RemoveWhere(e => e == null);     // creatures from earlier moons
                if (leave) JumpingSpiderAI.ApiLeftAlone.Add(creature);
                else JumpingSpiderAI.ApiLeftAlone.Remove(creature);
                return true;
            }

            /// <summary>
            /// Host only. Jumpers will not choose to leap to any spot for which your test returns true (the test is given the
            /// landing spot, in world space). It covers hops, pounces and planned leaps. It does not stop one walking in, or
            /// dropping there as it gets off a player's head. The test is called often, so keep it cheap. Kept until you remove it;
            /// it has no effect on a joiner's game.
            /// </summary>
            public static void AddNoLandingZone(Func<Vector3, bool> zone) { if (zone != null && !zones.Contains(zone)) zones.Add(zone); }

            /// <summary>Takes away a test added with <see cref="AddNoLandingZone"/>.</summary>
            public static void RemoveNoLandingZone(Func<Vector3, bool> zone) { zones.Remove(zone); }

            private static readonly List<Func<Vector3, bool>> zones = new List<Func<Vector3, bool>>();

            // one test that throws counts as "not here", and the others are still asked
            internal static bool NoLanding(Vector3 at)
            {
                foreach (Func<Vector3, bool> zone in zones)
                {
                    try { if (zone(at)) return true; }
                    catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                }
                return false;
            }

            // ---------------- Events (every player's game, main thread) ----------------

            /// <summary>A jumper started doing something else (see <see cref="JumperActivity"/>).</summary>
            public static event Action<EnemyAI, JumperActivity> OnActivityChanged;
            /// <summary>A jumper got on to a player's head.</summary>
            public static event Action<PlayerControllerB> OnRideStarted;
            /// <summary>The jumper got off that player's head.</summary>
            public static event Action<PlayerControllerB> OnRideEnded;
            /// <summary>The crew has a pet with this name: newly named, renamed, loaded from the save, or heard of on joining.</summary>
            public static event Action<string> OnPetNamed;
            /// <summary>The pet of this name is gone: it died or was left behind, or the crew was fired.</summary>
            public static event Action<string> OnPetLost;
            /// <summary>The pet has a new favourite crew member (null: none now, or they are not in this game).</summary>
            public static event Action<PlayerControllerB> OnFavouriteChanged;
            /// <summary>A jumper crouched and launched itself at prey (a bird, a snare flea, or a creature it spotted from a player's head). Every game.</summary>
            public static event Action<EnemyAI> OnPounce;
            /// <summary>
            /// HOST ONLY. A jumper caught something: the prey it pounced on (second argument), or a tulip snake it pulled off a player.
            /// It is the moment the catch is made, so the prey may take a moment to die. Joiners do not get this one.
            /// </summary>
            public static event Action<EnemyAI, EnemyAI> OnPreyCaught;
            /// <summary>A jumper started a threat display (rearing up) at this player, who rushed it. Every game.</summary>
            public static event Action<EnemyAI, PlayerControllerB> OnThreatDisplay;
            /// <summary>HOST ONLY. The pet fetched something and left it in the ship. Passes the item. Joiners do not get this one.</summary>
            public static event Action<GrabbableObject> OnFetchDelivered;
            /// <summary>The pet is sad about its favourite's death and waits by the body or the doors. Passes the favourite (a dead player). Every game.</summary>
            public static event Action<PlayerControllerB> OnMourningStarted;
            /// <summary>The pet stopped mourning: it cheered up, its favourite was revived, or the crew was fired. Passes the favourite, or null if they are gone. Every game.</summary>
            public static event Action<PlayerControllerB> OnMourningEnded;

            // Called from the spider's own code, on the host (the one place that knows the prey or the item).
            internal static void PreyCaught(EnemyAI jumper, EnemyAI prey)
            {
                if (!Net.IsHost) return;
                Plugin.Dbg("[JUMPERAPI] OnPreyCaught " + (prey != null ? prey.enemyType.enemyName : "?"));
                Raise(OnPreyCaught, jumper, prey, "Jumper.OnPreyCaught");
            }

            internal static void FetchDelivered(GrabbableObject item)
            {
                Plugin.Dbg("[JUMPERAPI] OnFetchDelivered " + (item != null ? item.itemProperties.itemName : "?"));
                Raise(OnFetchDelivered, item, "Jumper.OnFetchDelivered");
            }

            // What we last saw, so each event fires once per change (compared once a frame, like the cocoon events).
            private static readonly Dictionary<EnemyAI, JumperActivity> doing = new Dictionary<EnemyAI, JumperActivity>();
            private static readonly HashSet<PlayerControllerB> ridden = new HashSet<PlayerControllerB>();
            private static readonly HashSet<PlayerControllerB> riddenNow = new HashSet<PlayerControllerB>();
            private static readonly List<EnemyAI> removed = new List<EnemyAI>();
            private static readonly HashSet<EnemyAI> pouncing = new HashSet<EnemyAI>();
            private static readonly HashSet<EnemyAI> threatening = new HashSet<EnemyAI>();
            private static bool mourning;
            private static string petName = "", favourite = "";

            internal static void Tick()
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound s = StartOfRound.Instance;
                if (nm == null || !nm.IsListening || s == null || s.localPlayerController == null)   // out of a lobby: nothing carries over
                {
                    doing.Clear(); ridden.Clear(); pouncing.Clear(); threatening.Clear();
                    mourning = false; petName = ""; favourite = "";
                    JumpingSpiderAI.ApiLeftAlone.Clear();
                    return;
                }

                riddenNow.Clear();
                if (Stowaway.ApiRidden != null) riddenNow.Add(Stowaway.ApiRidden);
                foreach (JumpingSpiderAI a in JumpingSpiderAI.All.Values)
                {
                    if (a == null) continue;
                    PlayerControllerB on = a.ApiRidden;
                    if (on != null) riddenNow.Add(on);
                    JumperActivity now = a.ApiActivity;
                    JumperActivity was;
                    if (!doing.TryGetValue(a, out was)) was = JumperActivity.Idle;
                    doing[a] = now;
                    if (now != was) Raise(OnActivityChanged, (EnemyAI)a, now, "Jumper.OnActivityChanged");
                    if (!a.ApiPouncing) pouncing.Remove(a);
                    else if (pouncing.Add(a)) Raise(OnPounce, (EnemyAI)a, "Jumper.OnPounce");
                    PlayerControllerB at = a.ApiThreatened;
                    if (at == null) threatening.Remove(a);
                    else if (threatening.Add(a)) Raise(OnThreatDisplay, (EnemyAI)a, at, "Jumper.OnThreatDisplay");
                }
                removed.Clear();
                foreach (EnemyAI e in doing.Keys) if (e == null) removed.Add(e);
                foreach (EnemyAI e in removed) { doing.Remove(e); pouncing.Remove(e); threatening.Remove(e); }

                bool sad = IsMourning;
                if (sad != mourning)
                {
                    mourning = sad;
                    Plugin.Dbg("[JUMPERAPI] mourning " + (sad ? "started" : "ended"));
                    if (sad) Raise(OnMourningStarted, SpiderFavourite.Player, "Jumper.OnMourningStarted");
                    else Raise(OnMourningEnded, SpiderFavourite.Player, "Jumper.OnMourningEnded");
                }

                foreach (PlayerControllerB p in riddenNow) if (!ridden.Contains(p)) Raise(OnRideStarted, p, "Jumper.OnRideStarted");
                foreach (PlayerControllerB p in ridden) if (p != null && !riddenNow.Contains(p)) Raise(OnRideEnded, p, "Jumper.OnRideEnded");
                ridden.Clear(); ridden.UnionWith(riddenNow);

                if (SpiderPet.Name != petName)
                {
                    string before = petName;
                    petName = SpiderPet.Name;
                    if (petName.Length > 0) Raise(OnPetNamed, petName, "Jumper.OnPetNamed");
                    else Raise(OnPetLost, before, "Jumper.OnPetLost");
                }
                string key = SpiderFavourite.Has ? SpiderFavourite.Key : "";
                if (key != favourite)
                {
                    favourite = key;
                    Raise(OnFavouriteChanged, SpiderFavourite.Player, "Jumper.OnFavouriteChanged");
                }
            }
        }
    }
}

namespace SpiderCocoon
{
    // What the public API reads and asks of a jumper. Kept here so the rest of the spider's code stays free of it.
    public partial class JumpingSpiderAI
    {
        internal static readonly HashSet<EnemyAI> ApiLeftAlone = new HashSet<EnemyAI>();

        internal JumperActivity ApiActivity
        {
            get
            {
                if (isEnemyDead) return JumperActivity.Dead;
                switch (mood)
                {
                    case Mood.Greet: return JumperActivity.Greeting;
                    case Mood.Tell: return JumperActivity.Warning;
                    case Mood.Air: case Mood.Landed: case Mood.Drop: case Mood.Aim: case Mood.Hop:
                    case Mood.Ready: case Mood.Mount: case Mood.Climb: return JumperActivity.Leaping;
                    case Mood.Help: return JumperActivity.Helping;
                    case Mood.Stalk: case Mood.Coil: case Mood.Pounce: return JumperActivity.Hunting;
                    case Mood.Eat: return JumperActivity.Eating;
                    case Mood.Latch: return JumperActivity.Riding;
                    case Mood.Perch: return JumperActivity.Perched;
                    case Mood.Dance: case Mood.Jam: case Mood.Court: case Mood.Jig: return JumperActivity.Dancing;
                    case Mood.Droop: return JumperActivity.Idle;
                    case Mood.Hide: case Mood.Hidden: case Mood.Unhide: case Mood.Lurk: return JumperActivity.Hiding;
                    case Mood.Threat: case Mood.Boo: return JumperActivity.Threatening;
                    case Mood.Annoyed: return JumperActivity.Annoyed;
                    default: return JumperActivity.Idle;
                }
            }
        }

        internal bool ApiPouncing { get { return !isEnemyDead && mood == Mood.Pounce; } }
        internal PlayerControllerB ApiThreatened { get { return !isEnemyDead && mood == Mood.Threat ? victim : null; } }

        internal PlayerControllerB ApiRidden { get { return !isEnemyDead && mood == Mood.Latch ? victim : null; } }

        // host
        internal bool ApiHopOff(PlayerControllerB p)
        {
            if (isEnemyDead || victim != p) return false;
            if (mood == Mood.Latch) GetOff("another mod asked");
            else if (mood == Mood.Mount) dislodged = true;                       // in the air on the way up: off as it arrives
            else if (mood == Mood.Ready) { watching = null; SetMood(Mood.Calm); }
            else return false;
            latchReadyAt = Time.time + LatchRest;
            return true;
        }
    }

    internal static partial class Stowaway
    {
        // every game: whose head the pet (or unnamed stowaway) rides out of the airlock on
        internal static PlayerControllerB ApiRidden
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                return state == State.Ride && s != null && rider != NoRider && rider < s.allPlayerScripts.Length ? s.allPlayerScripts[rider] : null;
            }
        }
    }
}
