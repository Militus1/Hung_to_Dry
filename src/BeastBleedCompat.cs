// Injury Overhaul 1.4.0 makes monsters bleed (InjuryOverhaul.Beasts): a hit leaves a wound that goes on taking health. Its classes are
// found through its plugin, so with 1.3.0 or older, or without it, nothing here is patched. The host's "Monsters bleed" setting stays
// in charge: this only ever takes a wound away.
//   The named (tame) jumping spider does not bleed: its 3 health would otherwise run out from a single hard blow.
//   A blow our own code turns aside (a trapdoor spider holding its lid, a jumping spider just clear of a blast) leaves no wound.
//   The tarantula gives up and goes home when bleeding takes it to its retreat health, not only when a blow does. Once settled in
//   its burrow it stops bleeding, so the mending it already does can work; on the way there it can still bleed out.
using System;
using System.Collections;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BeastBleedCompat
    {
        internal const string StaunchName = "HungToDry_Staunch";

        private static Type woundsType;
        private static FieldInfo cutsField, debtField;

        internal static void Register(Harmony harmony)
        {
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(InjuryOverhaulCompat.Guid, out PluginInfo pi) || pi == null || pi.Instance == null) return;   // not installed
                Type beasts = pi.Instance.GetType().Assembly.GetType("InjuryOverhaul.Beasts");
                if (beasts == null) return;   // before 1.4.0 monsters don't bleed

                Patch(harmony, beasts, "Bleeds", new[] { typeof(EnemyAI) }, nameof(BleedsPostfix),
                    "Injury Overhaul monster bleeding", "the named jumping spider may bleed to death.");
                Patch(harmony, beasts, "Drained", null, nameof(DrainedPostfix),
                    "Injury Overhaul tarantula bleeding", "a bleeding tarantula may not retreat until it is hit again.");
                SafeStart.Step("Injury Overhaul spiders plugging wounds", () => SpiderPlug.Setup(beasts.Assembly));

                RegisterBurrowStaunch(harmony, beasts.Assembly);

                Plugin.Dbg("[HTD-BLEED] patched Injury Overhaul's monster bleeding.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul monster bleeding", "Could not read Injury Overhaul: " + e.Message); }
        }

        // BeastWounds.Count is the host's per-frame drain of one monster's wounds
        private static void RegisterBurrowStaunch(Harmony harmony, Assembly injuryOverhaul)
        {
            const string name = "Injury Overhaul tarantula mending", without = "a bleeding tarantula may die in its burrow.";
            try
            {
                Type wounds = injuryOverhaul.GetType("InjuryOverhaul.BeastWounds");
                MethodInfo count = wounds != null ? AccessTools.DeclaredMethod(wounds, "Count") : null;
                cutsField = wounds != null ? AccessTools.Field(wounds, "cuts") : null;
                debtField = wounds != null ? AccessTools.Field(wounds, "debt") : null;
                if (count == null || cutsField == null || debtField == null || AccessTools.Field(wounds, "ai") == null)
                { SafeStart.Warn(name, "Injury Overhaul's wounds are not as expected; " + without); return; }
                harmony.Patch(count, prefix: Hook(nameof(CountPrefix)));
                woundsType = wounds;
            }
            catch (Exception e) { SafeStart.Warn(name, "Could not patch Injury Overhaul's wounds (" + e.Message + "); " + without); }
        }

        private static void CountPrefix(EnemyAI ___ai)
        {
            try
            {
                TarantulaAI tarantula = ___ai as TarantulaAI;
                if (tarantula == null || !tarantula.SettledToMend || !Staunch(tarantula)) return;
                Plugin.Dbg("[HTD-BLEED] the tarantula has stopped bleeding in its burrow at " + tarantula.enemyHP + " health.");
                Tell(tarantula);   // every game keeps its own copy of the wounds, for the drips
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // closes every wound on this game; true if there was one
        private static bool Staunch(EnemyAI e)
        {
            Component wounds = woundsType != null && e != null ? e.GetComponent(woundsType) : null;
            IList cuts = wounds != null ? (IList)cutsField.GetValue(wounds) : null;
            if (cuts == null || cuts.Count == 0) return false;
            cuts.Clear();
            debtField.SetValue(wounds, 0f);
            return true;
        }

        private static void Tell(EnemyAI e)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            using (FastBufferWriter w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe(e.NetworkObjectId);
                foreach (ulong id in nm.ConnectedClientsIds)
                    if (id != NetworkManager.ServerClientId) nm.CustomMessagingManager.SendNamedMessage(StaunchName, id, w);
            }
        }

        internal static void OnStaunch(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (sender != NetworkManager.ServerClientId || NetworkManager.Singleton.IsServer) return;
                reader.ReadValueSafe(out ulong id);
                if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject no) && no != null) Staunch(no.GetComponent<EnemyAI>());
            }
            catch (Exception e) { Plugin.Dbg("[HTD-BLEED] message read failed: " + e.Message); }
        }

        // one try each, so a warning names only what failed
        private static void Patch(Harmony harmony, Type beasts, string method, Type[] args, string postfix, string name, string without)
        {
            try
            {
                MethodInfo m = AccessTools.DeclaredMethod(beasts, method, args);
                if (m != null) harmony.Patch(m, postfix: Hook(postfix));
                else SafeStart.Warn(name, "Injury Overhaul is installed but Beasts." + method + " was not found; " + without);
            }
            catch (Exception e) { SafeStart.Warn(name, "Could not patch Injury Overhaul's Beasts." + method + " (" + e.Message + "); " + without); }
        }

        private static HarmonyMethod Hook(string method)
        {
            return new HarmonyMethod(typeof(BeastBleedCompat), method);
        }

        // asked on the host for every blow, before the wound is made
        private static void BleedsPostfix(EnemyAI e, ref bool __result)
        {
            try
            {
                if (!__result) return;
                JumpingSpiderAI jumper = e as JumpingSpiderAI;
                TrapdoorSpiderAI trapdoor = e as TrapdoorSpiderAI;
                if ((jumper != null && (SpiderPet.Is(jumper) || jumper.BlowTurnedAside)) || (trapdoor != null && trapdoor.BlowTurnedAside))
                {
                    __result = false;
                    Plugin.Dbg("[HTD-BLEED] no wound for " + e.enemyType.enemyName + ".");
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // parameter names are Injury Overhaul's own (Beasts.Drained(ulong id, int n)): health has just been taken from that monster
        private static void DrainedPostfix(ulong id)
        {
            try
            {
                if (NetworkManager.Singleton == null || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject no) || no == null) return;
                TarantulaAI tarantula = no.GetComponent<TarantulaAI>();
                if (tarantula != null) tarantula.BledDown();
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }
}
