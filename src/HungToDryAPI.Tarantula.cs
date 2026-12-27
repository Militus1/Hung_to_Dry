using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HungToDry;
using SpiderCocoon;
using UnityEngine;

namespace HungToDry
{
    /// <summary>What a tarantula is doing right now. New values are only ever added at the end.</summary>
    public enum TarantulaActivity
    {
        /// <summary>Walking or standing about.</summary>
        Idle,
        /// <summary>At its burrow, watching.</summary>
        Lurking,
        /// <summary>On its way back to its burrow.</summary>
        Returning,
        /// <summary>Out after somebody (or, at night, out looking).</summary>
        Hunting,
        /// <summary>Front legs up, just before it leaps or bites.</summary>
        RearingUp,
        /// <summary>In its leap.</summary>
        Leaping,
        /// <summary>Going to pick up somebody it has bitten.</summary>
        Fetching,
        /// <summary>Carrying its victim home.</summary>
        Dragging,
        /// <summary>Holding its victim in the mouth of its burrow while their time runs.</summary>
        Holding,
        /// <summary>Badly hurt: gone home to mend.</summary>
        Retreating,
        /// <summary>Fighting a jumping spider.</summary>
        Fighting,
        /// <summary>Dead.</summary>
        Dead
    }

    /// <summary>Where a player is in the tarantula's bite. New values are only ever added at the end.</summary>
    public enum TarantulaVenomState
    {
        /// <summary>Not bitten, or over it.</summary>
        None,
        /// <summary>Just bitten, still on their feet.</summary>
        Stumbling,
        /// <summary>Down and helpless. A tarantula may be dragging them.</summary>
        Collapsed,
        /// <summary>Held at its burrow; they are eaten when the time runs out.</summary>
        HeldAtBurrow,
        /// <summary>Let go: a crewmate can pull them, or they come round by themselves.</summary>
        LetGo,
        /// <summary>Pulled out, about to get up.</summary>
        PulledOut
    }

    public static partial class HungToDryAPI
    {
        /// <summary>
        /// The tarantula. It is an <see cref="EnemyAI"/>. Queries and events work on every player's game; requests work on the
        /// host only. A player who joins in the middle of a bite is not told about that bite.
        /// </summary>
        public static class Tarantula
        {
            // ---------------- Queries ----------------

            /// <summary>The health of an unhurt tarantula.</summary>
            public static int FullHealth { get { return TarantulaHunt.FullHP; } }

            /// <summary>This enemy is a tarantula.</summary>
            public static bool IsTarantula(EnemyAI enemy) { return enemy is TarantulaAI; }

            /// <summary>Every tarantula there is right now, dead ones included. A new list each call.</summary>
            public static List<EnemyAI> GetAll()
            {
                List<EnemyAI> list = new List<EnemyAI>();
                foreach (TarantulaAI a in TarantulaAI.All.Values) if (a != null) list.Add(a);
                return list;
            }

            /// <summary>What this tarantula is doing. Idle for anything that is not a tarantula.</summary>
            public static TarantulaActivity GetActivity(EnemyAI tarantula)
            {
                TarantulaAI a = tarantula as TarantulaAI;
                return a != null ? a.ApiActivity : TarantulaActivity.Idle;
            }

            /// <summary>This tarantula's health (see <see cref="FullHealth"/>); 0 for anything else.</summary>
            public static int GetHealth(EnemyAI tarantula)
            {
                TarantulaAI a = tarantula as TarantulaAI;
                return a != null ? a.ApiHealth : 0;
            }

            /// <summary>Where this tarantula's burrow is; null if it has none.</summary>
            public static Vector3? GetBurrowPosition(EnemyAI tarantula)
            {
                TarantulaAI a = tarantula as TarantulaAI;
                return a != null && a.HasDen ? a.Den.position : (Vector3?)null;
            }

            /// <summary>The player in this tarantula's jaws (being dragged or held), or null.</summary>
            public static PlayerControllerB GetVictim(EnemyAI tarantula)
            {
                TarantulaAI a = tarantula as TarantulaAI;
                return a != null ? a.ApiCarried : null;
            }

            /// <summary>The tarantula that has this player in its jaws, or null.</summary>
            public static EnemyAI GetCaptor(PlayerControllerB player)
            {
                if (player == null) return null;
                foreach (TarantulaAI a in TarantulaAI.All.Values) if (a != null && a.ApiCarried == player) return a;
                return null;
            }

            /// <summary>Where this player is in the tarantula's bite.</summary>
            public static TarantulaVenomState GetVenomState(PlayerControllerB player) { return TarantulaVenom.ApiState(player); }

            /// <summary>Seconds this player has left while held at a burrow; -1 when they are not held there.</summary>
            public static float GetBurrowSecondsLeft(PlayerControllerB player)
            {
                return TarantulaVenom.ApiState(player) == TarantulaVenomState.HeldAtBurrow ? TarantulaVenom.SecondsLeft((int)player.playerClientId) : -1f;
            }

            /// <summary>
            /// How far round each live tarantula's burrow the big predators (eyeless dogs, forest keepers, baboon hawks and
            /// feiopars) keep out when they are not chasing, in metres; 0 when territories are switched off in the settings.
            /// </summary>
            public static float TerritoryRadius { get { return TarantulaTerritory.ApiRadius; } }

            /// <summary>This spot is inside a live tarantula's territory.</summary>
            public static bool IsInTerritory(Vector3 spot) { return TarantulaTerritory.Inside(spot); }

            // ---------------- Territory (call on every player's game: a monster is steered by whichever game owns it) ----------------

            /// <summary>
            /// This monster walks through tarantula territories as if there were none. Pass false to have it keep out again.
            /// Only the four kinds listed under <see cref="TerritoryRadius"/> (and types made from them) ever keep out.
            /// Call it on every player's game. Forgotten when the monster is gone.
            /// </summary>
            public static void IgnoreTerritory(EnemyAI monster, bool ignore = true)
            {
                if (monster == null) return;
                if (ignore) through.Add(monster);
                else through.Remove(monster);
            }

            private static readonly HashSet<EnemyAI> through = new HashSet<EnemyAI>();
            internal static bool IgnoresTerritory(EnemyAI monster) { return through.Count > 0 && through.Contains(monster); }

            /// <summary>
            /// The tug of war over this player's head is on: the last seconds at the burrow, in which they (and a crewmate) can
            /// pull free.
            /// </summary>
            public static bool IsTugOfWar(PlayerControllerB player) { return player != null && TarantulaVenom.Tugging((int)player.playerClientId) && TarantulaVenom.ApiState(player) == TarantulaVenomState.HeldAtBurrow; }

            /// <summary>Who is winning the tug of war: 1 = the head is in its fangs, 0 = torn free; -1 when there is none.</summary>
            public static float GetTugGrip(PlayerControllerB player) { return IsTugOfWar(player) ? TarantulaVenom.Grip((int)player.playerClientId) : -1f; }

            // ---------------- Requests (host only) ----------------

            /// <summary>
            /// Host only. The tarantula that bit this player gives them up: it drops them, backs off and leaves them for a while.
            /// The venom still has to wear off. Returns false on a joiner's game or when no tarantula has them.
            /// </summary>
            public static bool LetGo(PlayerControllerB player)
            {
                if (!Net.IsHost || player == null) return false;
                bool any = false;
                foreach (TarantulaAI a in TarantulaAI.All.Values) if (a != null) any |= a.ApiLetGo(player);
                return any;
            }

            /// <summary>
            /// Host only. This tarantula drops what it is doing (letting go of anyone it has) and goes home; it can set out again
            /// after a little while. Returns false on a joiner's game, for a dead one, or while it is fighting a jumping spider.
            /// </summary>
            public static bool SendHome(EnemyAI tarantula)
            {
                TarantulaAI a = tarantula as TarantulaAI;
                return Net.IsHost && a != null && a.ApiSendHome();
            }

            /// <summary>
            /// Host only. Tarantulas do not see, chase or pounce on this player. Pass false to allow it again. It does not free
            /// someone already bitten (see <see cref="LetGo"/>). Forgotten when they leave the lobby. Returns false on a joiner's game.
            /// </summary>
            public static bool LeaveAlone(PlayerControllerB player, bool leave = true)
            {
                if (!Net.IsHost || player == null) return false;
                if (leave) leftAlone.Add(player);
                else leftAlone.Remove(player);
                return true;
            }

            /// <summary>
            /// Host only. Tarantulas do not see, chase or pounce on a player standing where your test returns true (the test is
            /// given the player's position, in world space). The test is called often, so keep it cheap. Kept until you remove
            /// it; it has no effect on a joiner's game.
            /// </summary>
            public static void AddNoHuntZone(Func<Vector3, bool> zone) { if (zone != null && !zones.Contains(zone)) zones.Add(zone); }

            /// <summary>Takes away a test added with <see cref="AddNoHuntZone"/>.</summary>
            public static void RemoveNoHuntZone(Func<Vector3, bool> zone) { zones.Remove(zone); }

            private static readonly HashSet<PlayerControllerB> leftAlone = new HashSet<PlayerControllerB>();
            private static readonly List<Func<Vector3, bool>> zones = new List<Func<Vector3, bool>>();

            // one test that throws counts as "not here", and the others are still asked
            internal static bool Spared(PlayerControllerB player)
            {
                if (player == null) return false;
                if (leftAlone.Contains(player)) return true;
                foreach (Func<Vector3, bool> zone in zones)
                {
                    try { if (zone(player.transform.position)) return true; }
                    catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                }
                return false;
            }

            // ---------------- Events (every player's game, main thread) ----------------

            /// <summary>A tarantula started doing something else (see <see cref="TarantulaActivity"/>).</summary>
            public static event Action<EnemyAI, TarantulaActivity> OnActivityChanged;
            /// <summary>A player was bitten.</summary>
            public static event Action<PlayerControllerB> OnBitten;
            /// <summary>A bitten player went down.</summary>
            public static event Action<PlayerControllerB> OnCollapsed;
            /// <summary>A player is now held at a burrow and their time is running.</summary>
            public static event Action<PlayerControllerB> OnHeld;
            /// <summary>A tarantula let a collapsed player go.</summary>
            public static event Action<PlayerControllerB> OnLetGo;
            /// <summary>A crewmate pulled a let-go player out.</summary>
            public static event Action<PlayerControllerB> OnPulledOut;
            /// <summary>The bite is over and the player is alive: they got up, or something else ended it.</summary>
            public static event Action<PlayerControllerB> OnRecovered;
            /// <summary>A tarantula ate the player.</summary>
            public static event Action<PlayerControllerB> OnEaten;
            /// <summary>A held player won the tug of war on their own: they are still held, with more time.</summary>
            public static event Action<PlayerControllerB> OnReprieved;

            /// <summary>A badly hurt tarantula's front legs caught the player and sent them flying. Raised as they leave the
            /// ground, on every game; they get up where they come down a few seconds later.</summary>
            public static event Action<PlayerControllerB> OnFlicked;

            internal enum Bite { Bitten, Collapsed, Held, LetGo, PulledOut, Recovered, Eaten, Reprieved, Flicked }

            // The bite code only notes what happened; the listeners run from Tick, so one that calls back into this API cannot
            // change the tarantula's state in the middle of the code that was changing it.
            private static readonly Queue<KeyValuePair<Bite, PlayerControllerB>> happened = new Queue<KeyValuePair<Bite, PlayerControllerB>>();
            internal static void Note(Bite what, PlayerControllerB player) { if (player != null) happened.Enqueue(new KeyValuePair<Bite, PlayerControllerB>(what, player)); }

            private static readonly Dictionary<EnemyAI, TarantulaActivity> doing = new Dictionary<EnemyAI, TarantulaActivity>();
            private static readonly List<EnemyAI> removed = new List<EnemyAI>();

            internal static void Tick()
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsListening)   // out of a lobby: nothing carries over
                {
                    doing.Clear(); happened.Clear(); leftAlone.Clear(); through.Clear();
                    return;
                }
                through.RemoveWhere(e => e == null);   // monsters from earlier moons
                leftAlone.RemoveWhere(p => p == null || (!p.isPlayerControlled && !p.isPlayerDead));

                while (happened.Count > 0)
                {
                    KeyValuePair<Bite, PlayerControllerB> e = happened.Dequeue();
                    switch (e.Key)
                    {
                        case Bite.Bitten: Raise(OnBitten, e.Value, "Tarantula.OnBitten"); break;
                        case Bite.Collapsed: Raise(OnCollapsed, e.Value, "Tarantula.OnCollapsed"); break;
                        case Bite.Held: Raise(OnHeld, e.Value, "Tarantula.OnHeld"); break;
                        case Bite.LetGo: Raise(OnLetGo, e.Value, "Tarantula.OnLetGo"); break;
                        case Bite.PulledOut: Raise(OnPulledOut, e.Value, "Tarantula.OnPulledOut"); break;
                        case Bite.Recovered: Raise(OnRecovered, e.Value, "Tarantula.OnRecovered"); break;
                        case Bite.Eaten: Raise(OnEaten, e.Value, "Tarantula.OnEaten"); break;
                        case Bite.Reprieved: Raise(OnReprieved, e.Value, "Tarantula.OnReprieved"); break;
                        case Bite.Flicked: Raise(OnFlicked, e.Value, "Tarantula.OnFlicked"); break;
                    }
                }

                foreach (TarantulaAI a in TarantulaAI.All.Values)
                {
                    if (a == null) continue;
                    TarantulaActivity now = a.ApiActivity, was;
                    if (!doing.TryGetValue(a, out was)) was = TarantulaActivity.Idle;
                    doing[a] = now;
                    if (now != was) Raise(OnActivityChanged, (EnemyAI)a, now, "Tarantula.OnActivityChanged");
                }
                removed.Clear();
                foreach (EnemyAI e in doing.Keys) if (e == null) removed.Add(e);
                foreach (EnemyAI e in removed) doing.Remove(e);
            }
        }
    }
}

namespace SpiderCocoon
{
    // What the public API reads and asks of a tarantula. Kept here so the rest of its code stays free of it.
    public partial class TarantulaAI
    {
        private byte apiDoing;                  // the owner's activity and health, as last told to this game
        private int apiHp = -1;                 // -1: not told yet

        internal TarantulaActivity ApiActivity
        {
            get
            {
                if (isEnemyDead) return TarantulaActivity.Dead;
                if (!IsOwner) return (TarantulaActivity)apiDoing;
                if (InFight) return TarantulaActivity.Fighting;
                if (Phase == Attack.Tell) return TarantulaActivity.RearingUp;
                if (Phase == Attack.Pounce) return TarantulaActivity.Leaping;
                if (carriedId != Nobody) return TarantulaVenom.SecondsLeft(carriedId) >= 0f ? TarantulaActivity.Holding : TarantulaActivity.Dragging;
                if (Now == State.Fetch) return TarantulaActivity.Fetching;
                if (Retreating) return TarantulaActivity.Retreating;
                if (Now == State.Hunt) return TarantulaActivity.Hunting;
                if (Now == State.Lurk) return FlatSqrFromHome() < HomeWithin * HomeWithin ? TarantulaActivity.Lurking : TarantulaActivity.Returning;
                return TarantulaActivity.Idle;
            }
        }

        internal int ApiHealth { get { return IsOwner || apiHp < 0 ? enemyHP : apiHp; } }

        internal PlayerControllerB ApiCarried
        {
            get
            {
                StartOfRound s = StartOfRound.Instance;
                return !isEnemyDead && carriedId != Nobody && s != null && carriedId < s.allPlayerScripts.Length ? s.allPlayerScripts[carriedId] : null;
            }
        }

        // host
        internal bool ApiLetGo(PlayerControllerB p)
        {
            if (!IsOwner || isEnemyDead || prey != p) return false;
            LetGo("another mod asked");
            return true;
        }

        // host
        internal bool ApiSendHome()
        {
            if (!IsOwner || isEnemyDead || FightHasIt) return false;
            if (prey != null) LetGo("another mod asked");
            SetPhase(Attack.None);
            CancelFeel();
            GoHome("another mod asked");
            coolUntil = Time.time + BackOffFor;
            return true;
        }
    }

    internal static partial class TarantulaVenom
    {
        internal static TarantulaVenomState ApiState(PlayerControllerB p)
        {
            Victim s = Find(p);
            if (s == null) return TarantulaVenomState.None;
            switch (s.Stage)
            {
                case Kind.Bitten: return TarantulaVenomState.Stumbling;
                case Kind.Held: return TarantulaVenomState.HeldAtBurrow;
                case Kind.Freed: return TarantulaVenomState.LetGo;
                case Kind.Pulled: return TarantulaVenomState.PulledOut;
                default: return TarantulaVenomState.Collapsed;
            }
        }
    }
}
