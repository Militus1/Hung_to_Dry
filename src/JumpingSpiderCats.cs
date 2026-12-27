// NeedyCats (Jordo.NeedyCats): its cats are scrap items that meow now and then, and each meow is a noise the game's monsters hear.
// With the mod installed, a jumper that hears a cat meow close by stops, faces the cat and tilts its head (the same tilt it makes
// when studying the crew, JumpingSpiderFetch.cs), then moves away from the cat for a while. The cats are never fetched (a cat
// is an item that walks and meows by itself). Without NeedyCats nothing here does anything; its types are looked up by name.
// Host-driven: every game hears the meow (PlayCatNoise runs on all of them) but only the host's AI acts on it, and the tilt goes to the
// other games with the study message that already exists. Setting: JumpingSpiderCatMeows.
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class CatWatch
    {
        internal const string Guid = "Jordo.NeedyCats";
        private static bool tried;
        private static Type catType;

        internal static Vector3 MeowAt;            // where the latest audible cat sound came from (this game)
        internal static float MeowTime = -99f;     // when
        internal static int MeowCount;             // how many so far (so each is acted on once)

        // Called once, as the ship scene starts: every plugin has loaded by then.
        internal static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                BepInEx.PluginInfo pi;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
                catType = pi.Instance.GetType().Assembly.GetType("NeedyCats.NeedyCatProp", false);
                MethodInfo noise = catType != null ? AccessTools.Method(catType, "PlayCatNoise", new[] { typeof(AudioClip[]), typeof(bool) }) : null;
                if (noise == null) { Plugin.Log.LogWarning("NeedyCats found, but not its meow: the jumper will not react to the cats."); Problems.Report("NeedyCats support"); catType = null; return; }
                new Harmony("Militus.HungToDry.NeedyCats").Patch(noise, postfix: new HarmonyMethod(typeof(CatWatch), nameof(NoisePostfix)));
                Plugin.Log.LogInfo("NeedyCats found: jumping spiders look at a meowing cat and keep away from it, and never fetch one.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("NeedyCats patch failed: " + e.Message); Problems.Report("NeedyCats support"); catType = null; }
        }

        // a cat (its scrap item), so fetch leaves it alone
        internal static bool IsCat(UnityEngine.Object g) { return catType != null && g != null && catType.IsInstanceOfType(g); }

        // every game: a cat made a sound others can hear (audible = false is a sound only the cat's own game plays)
        private static void NoisePostfix(GrabbableObject __instance, bool audible)
        {
            if (!audible || __instance == null) return;
            MeowAt = __instance.transform.position; MeowTime = Time.time; MeowCount++;
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class CatWatchStartPatch
    {
        private static void Prefix() { CatWatch.Apply(); }
    }

    public partial class JumpingSpiderAI
    {
        internal static float CatRange = 20f;      // a meow this near (flat) catches its attention
        internal static float CatLookFor = 2.2f;   // seconds it stands, faces the cat and tilts its head
        internal static float CatKeepAway = 6f;    // seconds it then moves off

        private float catLookUntil, catRestUntil;
        private bool catMoveOff;                   // the look is on: it moves off from the cat once the look ends
        private int catSeen;
        private Vector3 catAt;

        // every frame (StudyTick, the Update turn): standing and looking at a cat
        private bool CatLooking { get { return Time.time < catLookUntil; } }

        private string CatWho { get { return SpiderPet.Is(this) ? SpiderPet.Name : "a jumper"; } }

        private bool CatCalm()
        {
            return IsOwner && mood == Mood.Calm && !isEnemyDead && !stowed && !Recalled && !InFlight && !Posed && !InDance && fetchStep == FetchStep.None
                && stunNormalizedTimer <= 0f && agent != null && agent.enabled && agent.isOnNavMesh;
        }

        // host: a place straight away from the cat (not past it: the plain flee takes any node 10 m off, and one can lie behind the cat)
        private void WalkAwayFrom(Vector3 cat)
        {
            if (allAINodes == null || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            Vector3 me = transform.position;
            Vector3 away = me - cat; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();
            float cd = Flat(me, cat), bestD = float.MaxValue; GameObject best = null;
            foreach (GameObject n in allAINodes)
            {
                if (n == null) continue;
                Vector3 to = n.transform.position - me; to.y = 0f;
                float d = to.magnitude;
                if (d < 8f || d > 30f || Mathf.Abs(n.transform.position.y - me.y) > 6f) continue;
                if (Flat(n.transform.position, cat) < cd + 6f || Vector3.Dot(to / d, away) < 0.5f || d >= bestD) continue;
                best = n; bestD = d;
            }
            if (best != null && SetDestinationToPosition(best.transform.position, true)) Plugin.Dbg("Jumping Spider: walks " + bestD.ToString("0") + " m straight away from the cat.");
        }

        // host, every AI interval (JumpingSpiderAttack.cs, AttackInterval). True = it has dealt with this interval itself.
        private bool CatInterval()
        {
            if (!Plugin.JumpingSpiderCatMeows.Value) { catLookUntil = 0f; catMoveOff = false; return false; }
            if (catMoveOff && !CatLooking)
            {   // the look is over: it moves off from the cat (the same walk away as from a player it avoids)
                catMoveOff = false;
                if (CatCalm())
                {
                    fleeUntil = Time.time + CatKeepAway; fleeFrom = catAt; nextTry = Mathf.Max(nextTry, Time.time + CatKeepAway);
                    WalkAwayFrom(catAt);
                    Plugin.Dbg("Jumping Spider: " + CatWho + " moves away from the cat.");
                }
                return false;
            }
            if (CatLooking)
            {
                if (!CatCalm()) { catLookUntil = 0f; catMoveOff = false; return false; }
                watching = null; looking = null;
                moveTowardsDestination = false; movingTowardsTargetPlayer = false;
                agent.speed = 0f; if (agent.hasPath) agent.ResetPath();
                base.DoAIInterval();
                return true;
            }
            if (CatWatch.MeowCount == catSeen) return false;
            catSeen = CatWatch.MeowCount;
            if (Time.time - CatWatch.MeowTime > 1.5f || Time.time < catRestUntil || !CatCalm()) return false;
            Vector3 d = CatWatch.MeowAt - transform.position;
            if (Mathf.Abs(d.y) > 6f) return false;
            d.y = 0f;
            if (d.magnitude > CatRange) return false;
            catAt = CatWatch.MeowAt;
            catLookUntil = Time.time + CatLookFor; catMoveOff = true; catRestUntil = Time.time + Plugin.JumpingSpiderCatCooldown.Value;
            Plugin.Dbg("Jumping Spider: " + CatWho + " hears a cat meow " + d.magnitude.ToString("0.0") + " m away: it looks, tilts its head, then moves off.");
            return false;      // (the next interval stops it; this one carries on as it was)
        }
    }
}
