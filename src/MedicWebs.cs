// Bob's web first aid, the part that touches Injury Overhaul (MadHacker_999.InjuryOverhaul 1.1.0, read from its decompile, 21 Dec):
//   A wound's bleeding comes from Wound.Bleed (0 once Bandaged; total = Body.BleedRate; Blood -= BleedRate * dt on the player's own game).
//   Its own bandage (Injured.Dress) sets Bandaged and stops a wound dead, so Bob's webbing can't use it: gauze and bandage only slow a wound and the
//   tourniquet stops it, and all three give out. So a postfix on Wound.Bleed multiplies each wound by the cover Bob put on it, looked up by wound object.
//   Nothing of Injury Overhaul is referenced by type; without the mod none of this runs.
// Each game keeps its own table and applies it to the wounds it holds (the patient's own game is the one that drains blood).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class MedicWebs
    {
        internal const byte Gauze = 0, Bandage = 1, Tourniquet = 2;
        // how much each cover leaves and how long it holds are the host's settings, sent with each cover (SpiderMedic in JumpingSpiderMedic.cs)
        private class Cover { internal float gauzeUntil, bandageUntil, tourniquetUntil, gauzeLeft = 1f, bandageLeft = 1f; }
        private static ConditionalWeakTable<object, Cover> covers = new ConditionalWeakTable<object, Cover>();
        internal static void Reset() { covers = new ConditionalWeakTable<object, Cover>(); byBob = new ConditionalWeakTable<object, object>(); openStump.Clear(); }      // a new lobby: no wound is covered any more

        private static MethodInfo injuredOf;                    // Injured.Of(PlayerControllerB)
        private static FieldInfo injuredBody, bodyWounds;       // Injured.Body, Body.Wounds
        private static FieldInfo woundPart, woundBandaged;      // Wound.Part (enum Part: Head, Torso, ArmL, ArmR, LegL, LegR), Wound.Bandaged
        private static PropertyInfo woundBleed, bodyCrawling;
        private static FieldInfo bodyChest, bodySkull, innerStage;   // Injury Overhaul 1.3.0 bleeding inside; null on older versions
        internal static bool Ready { get; private set; }
        // A lost limb (Injury Overhaul: Body.Limbs[part] == Gone) leaves a wound of kind Stump: the fastest bleed, and it never clots.
        // Injury Overhaul's bandage roll sets Wound.Bandaged on the patient's own game and calls Injured.Changed(), which sends their
        // body to everyone (Injured.Dress); it then draws its own stump wrap and stops the spray. Bob does the same for a stump.
        internal const byte Stump = 3;                          // a cover kind: the stump wrapped for good
        internal const byte Dress = 4;                          // a cover kind: a real bandage over a limb's tourniquet (MedicStraps)
        private static FieldInfo bodyLimbs, woundKind; private static MethodInfo injuredChanged;
        private static FieldInfo bodyBlood, bleedSpeed;
        private static ConditionalWeakTable<object, object> byBob = new ConditionalWeakTable<object, object>();   // wounds his real bandages are on
        internal static bool StumpReady { get; private set; }
        internal static bool StumpForGood = true;               // false: no lasting stump wrap; a stump gets gauze, bandage and tourniquet that wear off, like any wound

        internal static void Register(Harmony harmony)
        {
            try
            {
                PluginInfo pi;
                if (!Chainloader.PluginInfos.TryGetValue(InjuryOverhaulCompat.Guid, out pi) || pi == null || pi.Instance == null) return;
                Assembly asm = pi.Instance.GetType().Assembly;
                Type injuredType = asm.GetType("InjuryOverhaul.Injured"), bodyType = asm.GetType("InjuryOverhaul.Body"), woundType = asm.GetType("InjuryOverhaul.Wound");
                if (injuredType == null || bodyType == null || woundType == null) { SafeStart.Warn("Injury Overhaul web first aid", "Injury Overhaul types not found; Bob will not give first aid."); return; }
                injuredOf = AccessTools.Method(injuredType, "Of", new[] { typeof(PlayerControllerB) });
                injuredBody = AccessTools.Field(injuredType, "Body"); bodyWounds = AccessTools.Field(bodyType, "Wounds");
                woundPart = AccessTools.Field(woundType, "Part"); woundBandaged = AccessTools.Field(woundType, "Bandaged");
                woundBleed = AccessTools.Property(woundType, "Bleed"); bodyCrawling = AccessTools.Property(bodyType, "Crawling");
                MethodInfo getter = woundBleed != null ? woundBleed.GetGetMethod() : null;
                if (injuredOf == null || injuredBody == null || bodyWounds == null || woundPart == null || woundBandaged == null || bodyCrawling == null || getter == null)
                { SafeStart.Warn("Injury Overhaul web first aid", "Injury Overhaul members not found; Bob will not give first aid."); return; }
                harmony.Patch(getter, postfix: new HarmonyMethod(typeof(MedicWebs), nameof(BleedPostfix)));
                Ready = true;
                // looked up quietly: before 1.3.0 there is no bleeding inside, and that is no fault
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                bodyChest = bodyType.GetField("Chest", any); bodySkull = bodyType.GetField("Skull", any);
                innerStage = bodyChest != null ? bodyChest.FieldType.GetField("Stage", any) : null;
                Plugin.Log.LogInfo("[HTD-MEDIC] bleeding inside: Chest " + (bodyChest != null) + ", Skull " + (bodySkull != null) + ", Stage " + (innerStage != null) + " (needs Injury Overhaul 1.3.0).");
                bodyLimbs = AccessTools.Field(bodyType, "Limbs"); woundKind = AccessTools.Field(woundType, "Kind"); injuredChanged = AccessTools.Method(injuredType, "Changed", Type.EmptyTypes);
                StumpReady = bodyLimbs != null && woundKind != null && injuredChanged != null;
                if (!StumpReady) Plugin.Log.LogWarning("[HTD-MEDIC] Injury Overhaul's lost-limb members were not found: Bob treats a stump like any other wound (gauze, bandage, tourniquet).");
                MedicStraps.Register(asm, injuredType, bodyType);
                bodyBlood = AccessTools.Field(bodyType, "Blood");
                Type rules = asm.GetType("InjuryOverhaul.Rules");
                FieldInfo speed = rules != null ? rules.GetField("Bleed", any) : null;      // bleed speed as a factor (100 % = 1), the host's
                if (speed != null && speed.IsStatic && speed.FieldType == typeof(float)) bleedSpeed = speed;
                GameObject runner = new GameObject("HtdMedicUpkeep");
                UnityEngine.Object.DontDestroyOnLoad(runner); runner.hideFlags = HideFlags.HideAndDontSave;
                runner.AddComponent<Driver>();
                Plugin.Dbg("[HTD-MEDIC] patched Wound.Bleed for web first aid.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul web first aid", "Could not patch Injury Overhaul: " + e.Message); }
        }

        // His covers outlive him: this runs their upkeep in every game whether or not a jumping spider is alive (SpiderMedic.Upkeep).
        private sealed class Driver : MonoBehaviour { private void LateUpdate() { try { SpiderMedic.Upkeep(); } catch (Exception e) { if (!upkeepSaid) { upkeepSaid = true; Plugin.Log.LogWarning("[HTD-MEDIC] cover upkeep failed: " + e); } } } }
        private static bool upkeepSaid;

        private static void BleedPostfix(object __instance, ref float __result)
        {
            try
            {
                if (__result <= 0f) return;
                Cover c;
                if (!covers.TryGetValue(__instance, out c)) return;
                float now = Time.time;
                if (c.tourniquetUntil > now) { __result = 0f; return; }
                if (c.gauzeUntil > now) __result *= c.gauzeLeft;
                if (c.bandageUntil > now) __result *= c.bandageLeft;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        private static IEnumerable Wounds(PlayerControllerB p, out object body)
        {
            object inj = injuredOf.Invoke(null, new object[] { p });
            body = inj != null ? injuredBody.GetValue(inj) : null;
            return body != null ? bodyWounds.GetValue(body) as IEnumerable : null;
        }

        // for MedicStraps: that player's Injured and Body (null without them), their bandaged wounds, and telling everyone
        internal static object BodyOf(PlayerControllerB p, out object inj)
        {
            inj = injuredOf.Invoke(null, new object[] { p });
            return inj != null ? injuredBody.GetValue(inj) : null;
        }

        internal static int BandageAll(object body, int part)
        {
            int n = 0;
            foreach (object w in (IEnumerable)bodyWounds.GetValue(body))
            {
                if ((bool)woundBandaged.GetValue(w) || Convert.ToInt32(woundPart.GetValue(w)) != part) continue;
                woundBandaged.SetValue(w, true);
                byBob.GetOrCreateValue(w);
                n++;
            }
            return n;
        }

        internal static void Changed(object inj) { injuredChanged.Invoke(inj, null); }

        // that player's own game: too low on blood to have anything opened or uncovered (more so when wounds bleed faster)
        internal static bool Weak(PlayerControllerB p)
        {
            if (!Ready) return false;
            try { object inj; object body = BodyOf(p, out inj); return body != null && Weak(body); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        private static bool Weak(object body)
        {
            float speed = bleedSpeed != null ? (float)bleedSpeed.GetValue(null) : 1f;
            return bodyBlood == null || (float)bodyBlood.GetValue(body) < MedicShipAid.WeakBlood * Mathf.Max(1f, speed);
        }

        // the patient's own game: a crewmate takes his first aid off. Web covers stop counting, his real tourniquet comes off and his
        // real bandages open again. Too weak for that (Weak), everything that holds their blood in stays (the host asks first).
        internal static void Unwrap(PlayerControllerB p)
        {
            if (!Ready) return;
            try
            {
                object inj; object body = BodyOf(p, out inj);
                if (body == null) return;
                if (Weak(body)) { Plugin.Log.LogInfo("[HTD-SHIPAID] too weak: the spider's first aid keeps holding."); return; }
                int n = 0;
                foreach (object w in (IEnumerable)bodyWounds.GetValue(body))
                {
                    covers.Remove(w);
                    object mark;
                    if (!byBob.TryGetValue(w, out mark)) continue;
                    woundBandaged.SetValue(w, false);
                    byBob.Remove(w);
                    n++;
                }
                MedicStraps.Untie(body);
                openStump.Clear();
                if (injuredChanged != null) Changed(inj);
                Plugin.Log.LogInfo("[HTD-SHIPAID] my first aid from the spider is off: " + n + " real bandage(s) opened.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-SHIPAID] could not take the first aid off: " + e.Message); }
        }

        // any game (Injury Overhaul sends every player's body to everyone): is that limb gone?
        internal static bool Gone(PlayerControllerB p, int part)
        {
            if (!StumpReady || p == null) return false;
            try
            {
                object body; Wounds(p, out body);
                Array limbs = body != null ? bodyLimbs.GetValue(body) as Array : null;
                return limbs != null && part >= 0 && part < limbs.Length && limbs.GetValue(part).ToString() == "Gone";
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return false; }
        }

        // any game: has that part a stump nobody has bandaged yet? (A real bandage on it is left alone.)
        // Asked every frame while he treats, carries or guards, so the answer is kept for OpenStumpKeep seconds.
        private const float OpenStumpKeep = 0.25f;
        private static readonly Dictionary<int, KeyValuePair<float, bool>> openStump = new Dictionary<int, KeyValuePair<float, bool>>();
        internal static bool OpenStump(PlayerControllerB p, int part)
        {
            if (!StumpReady || !StumpForGood || p == null) return false;
            int key = (int)p.playerClientId * 10 + part;
            KeyValuePair<float, bool> kept;
            if (openStump.TryGetValue(key, out kept) && Time.time < kept.Key && Time.time >= kept.Key - OpenStumpKeep) return kept.Value;
            bool open = Stumps(p, part, false) > 0;
            openStump[key] = new KeyValuePair<float, bool>(Time.time + OpenStumpKeep, open);
            return open;
        }

        // the patient's own game: wrap that part's stump for good, Injury Overhaul's own way. How many it wrapped.
        internal static int DressStump(PlayerControllerB p, int part) { openStump.Clear(); return Stumps(p, part, true); }

        private static int Stumps(PlayerControllerB p, int part, bool dress)
        {
            if (!StumpReady || !StumpForGood || p == null) return 0;
            int n = 0;
            try
            {
                object inj = injuredOf.Invoke(null, new object[] { p });
                object body = inj != null ? injuredBody.GetValue(inj) : null;
                IEnumerable wounds = body != null ? bodyWounds.GetValue(body) as IEnumerable : null;
                if (wounds == null) return 0;
                foreach (object w in wounds)
                {
                    if ((bool)woundBandaged.GetValue(w) || Convert.ToInt32(woundPart.GetValue(w)) != part || woundKind.GetValue(w).ToString() != "Stump") continue;
                    if (dress) { woundBandaged.SetValue(w, true); byBob.GetOrCreateValue(w); }
                    n++;
                }
                if (dress && n > 0) injuredChanged.Invoke(inj, null);
            }
            catch (Exception e) { Plugin.Dbg("[HTD-MEDIC] stump check failed: " + e.Message); return 0; }
            return n;
        }

        // this game's own reading of a player (right for the player this game owns: their game is the one that bleeds them):
        // crawling, and how fast each part (0..5: head, torso, left arm, right arm, left leg, right leg) is bleeding with the covers on
        internal static bool Status(PlayerControllerB p, float[] bleed, out bool crawling)
        {
            crawling = false;
            for (int i = 0; i < bleed.Length; i++) bleed[i] = 0f;
            if (!Ready || p == null) return false;
            try
            {
                object body; IEnumerable wounds = Wounds(p, out body);
                if (body == null) return false;
                crawling = (bool)bodyCrawling.GetValue(body, null);
                if (wounds != null)
                    foreach (object w in wounds)
                    {
                        if ((bool)woundBandaged.GetValue(w)) continue;
                        int part = Convert.ToInt32(woundPart.GetValue(w));
                        if (MedicStraps.Left(p, part) < 0f) continue;      // a dead limb does not bleed (Body.BleedRate), and nothing helps it
                        if (part >= 0 && part < bleed.Length) bleed[part] += (float)woundBleed.GetValue(w, null);
                    }
                return true;
            }
            catch (Exception e) { Plugin.Dbg("[HTD-MEDIC] Status failed: " + e.Message); return false; }
        }

        // whether Injury Overhaul has this player crawling (every game can tell, for any player)
        // Asked every frame for someone he rides, so the answer is kept for CrawlKeep seconds.
        private const float CrawlKeep = 0.25f;
        private static readonly Dictionary<int, KeyValuePair<float, bool>> crawls = new Dictionary<int, KeyValuePair<float, bool>>();
        internal static bool Crawling(PlayerControllerB p)
        {
            if (!Ready || p == null) return false;
            int key = (int)p.playerClientId;
            KeyValuePair<float, bool> kept;
            if (crawls.TryGetValue(key, out kept) && Time.time < kept.Key && Time.time >= kept.Key - CrawlKeep) return kept.Value;
            bool crawling = false;
            try
            {
                object body; Wounds(p, out body);
                crawling = body != null && (bool)bodyCrawling.GetValue(body, null);
            }
            catch (Exception e) { Plugin.Dbg("[HTD-MEDIC] Crawling failed: " + e.Message); }
            crawls[key] = new KeyValuePair<float, bool>(Time.time + CrawlKeep, crawling);
            return crawling;
        }

        // the worse of the two bleeds inside, chest and head: 0 none, 1 slow (closes by itself), 2 steady, 3 heavy (both only heal
        // with rest in the ship or a trauma kit). 0 without Injury Overhaul 1.3.0, -1 if
        // the reading failed.
        internal static int Inside(PlayerControllerB p)
        {
            if (!Ready || p == null || bodySkull == null || innerStage == null) return 0;
            try
            {
                object body; Wounds(p, out body);
                if (body == null) return 0;
                int chest = Convert.ToInt32(innerStage.GetValue(bodyChest.GetValue(body))), skull = Convert.ToInt32(innerStage.GetValue(bodySkull.GetValue(body)));
                return Math.Max(chest, skull);
            }
            catch (Exception e) { Plugin.Dbg("[HTD-MEDIC] Inside failed: " + e.Message); return -1; }
        }

        // every game: put (or renew) a cover on every open wound of that part; 'left' = how much of the bleeding it leaves
        internal static int Apply(PlayerControllerB p, int part, byte kind, float seconds, float left)
        {
            if (!Ready || p == null || kind > Tourniquet || (kind == Tourniquet && part < 2)) return 0;
            int n = 0;
            try
            {
                object body; IEnumerable wounds = Wounds(p, out body);
                if (wounds == null) return 0;
                float until = Time.time + seconds;
                foreach (object w in wounds)
                {
                    if ((bool)woundBandaged.GetValue(w) || Convert.ToInt32(woundPart.GetValue(w)) != part) continue;
                    Cover c = covers.GetOrCreateValue(w);
                    if (kind == Gauze) { c.gauzeUntil = until; c.gauzeLeft = left; }
                    else if (kind == Bandage) { c.bandageUntil = until; c.bandageLeft = left; }
                    else c.tourniquetUntil = until;
                    n++;
                }
            }
            catch (Exception e) { Plugin.Dbg("[HTD-MEDIC] Apply failed: " + e.Message); }
            return n;
        }
    }

    // Covers end with their wearer: on every game when a player dies or leaves, and for everyone when the round ends (all the dead are
    // revived then, and a cover still counting would be carried to the next landing). Patched with the mod's other patch classes at start;
    // without Injury Overhaul (MedicWebs.Ready false) they do nothing.
    [HarmonyPatch]
    internal static class MedicForget
    {
        [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.KillPlayerClientRpc)), HarmonyPostfix]
        private static void Died(int playerId) { Safely(0, () => SpiderMedic.Forget(playerId, "they died")); }

        [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.OnPlayerDC)), HarmonyPostfix]
        private static void Left(int playerObjectNumber) { Safely(1, () => SpiderMedic.Forget(playerObjectNumber, "they left")); }

        [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.ReviveDeadPlayers)), HarmonyPostfix]
        private static void RoundOver() { Safely(2, () => SpiderMedic.ForgetAll("the round ended")); }

        // these run inside the game's own death, disconnect and end-of-round code: nothing of ours may break that. Each kind of failure
        // is logged once.
        private static readonly bool[] told = new bool[3];
        private static void Safely(int which, Action forget)
        {
            if (!MedicWebs.Ready) return;
            try { forget(); }
            catch (Exception e)
            {
                if (told[which]) return;
                told[which] = true;
                Plugin.Log.LogWarning("[HTD-MEDIC] could not forget web covers (" + (which == 0 ? "a death" : which == 1 ? "a player leaving" : "the round's end") + "): " + e.Message);
            }
        }
    }
}
