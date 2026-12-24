// Bob's tourniquet with Injury Overhaul 1.8.0 or later: a real one, by that mod's own rules, in our silk.
//   Its tourniquet is Body.Strap[part] (seconds left; 0 none, -1 the limb is dead). It stops the limb bleeding, must be bandaged within
//   Rules.StrapMinutes or the limb dies for the day, and comes off by itself once nothing under it bleeds. So once Bob has tied one (or
//   finds a player's), his next wrap on that limb is a real bandage (Wound.Bandaged). Older versions have no Strap field: nothing here
//   runs and he keeps his own web tourniquet. Members are looked up once; if any is missing, the same.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class MedicStraps
    {
        private static FieldInfo strap, strapMinutes, hostHasStraps, tipped;
        private static FieldInfo rig, chains, chainStrap, chainWrap, chainFractureWrap;   // only for the look: null = Injury Overhaul's own look stays
        private static bool ready, looksFound;
        internal static bool Ready { get { return ready && (bool)hostHasStraps.GetValue(null); } }
        internal static float Seconds { get { return Mathf.Max(1, (int)strapMinutes.GetValue(null)) * 60f; } }

        private static bool Static(FieldInfo f, Type type) { return f != null && f.IsStatic && f.FieldType == type; }

        internal static void Register(Assembly asm, Type injured, Type body)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            strap = body.GetField("Strap", any);
            if (strap == null) { Plugin.Log.LogInfo("[HTD-STRAP] no tourniquets in this Injury Overhaul (before 1.8.0): Bob uses his own web one."); return; }
            Type rules = asm.GetType("InjuryOverhaul.Rules"), limbs = asm.GetType("InjuryOverhaul.Limbs");
            Type chain = limbs != null ? limbs.GetNestedType("Chain", any) : null;
            strapMinutes = rules != null ? rules.GetField("StrapMinutes", any) : null;
            hostHasStraps = rules != null ? rules.GetField("HostHasStraps", any) : null;
            tipped = injured.GetField("tipped", any);
            ready = strap.FieldType == typeof(float[]) && !strap.IsStatic && Static(strapMinutes, typeof(int)) && Static(hostHasStraps, typeof(bool)) && MedicWebs.StumpReady;
            if (!ready) { Plugin.Log.LogWarning("[HTD-STRAP] Injury Overhaul's tourniquet members were not found: Bob uses his own web one."); return; }
            rig = injured.GetField("rig", any);
            chains = limbs != null ? limbs.GetField("chains", any) : null;
            chainStrap = chain != null ? chain.GetField("Strap", any) : null;
            chainWrap = chain != null ? chain.GetField("Wrap", any) : null;
            chainFractureWrap = chain != null ? chain.GetField("FractureWrap", any) : null;
            looksFound = rig != null && chains != null && chainStrap != null && chainWrap != null;
            if (!looksFound) Plugin.Log.LogWarning("[HTD-STRAP] Injury Overhaul's limb models were not found: Bob's tourniquet and bandage show its look as well as silk.");
            Plugin.Log.LogInfo("[HTD-STRAP] Injury Overhaul tourniquets: Bob ties real ones.");
        }

        // any game: seconds left on that limb's tourniquet; 0 none (or not known), below 0 the limb is dead
        internal static float Left(PlayerControllerB p, int part)
        {
            if (!ready || p == null || part < 2 || part >= SpiderMedic.Parts) return 0f;
            try
            {
                object body = MedicWebs.BodyOf(p, out _);
                float[] s = body != null ? strap.GetValue(body) as float[] : null;
                return s != null && part < s.Length ? s[part] : 0f;
            }
            catch (Exception e) { Plugin.Dbg("[HTD-STRAP] reading failed: " + e.Message); return 0f; }
        }

        // the patient's own game: tie it (Injured.TieOff picks its own limb, so this does for one limb what it does)
        private static void Tie(PlayerControllerB p, int part)
        {
            object inj; object body = MedicWebs.BodyOf(p, out inj);
            if (body == null) return;
            float[] s = (float[])strap.GetValue(body);
            if (s[part] != 0f) return;
            s[part] = Seconds;
            HashSet<string> tips = tipped != null ? tipped.GetValue(inj) as HashSet<string> : null;
            if (tips != null) tips.Remove("strap" + part);      // its one-minute warning shows again
            MedicWebs.Changed(inj);
        }

        // the patient's own game: a real bandage on every wound of that limb, which takes the tourniquet off (as Injured.Dress does)
        private static void Dress(PlayerControllerB p, int part)
        {
            object inj; object body = MedicWebs.BodyOf(p, out inj);
            if (body == null) return;
            float[] s = (float[])strap.GetValue(body);
            if (s[part] < 0f) return;                // dead: a bandage does not bring it back
            int n = MedicWebs.BandageAll(body, part);
            s[part] = 0f;
            MedicWebs.Changed(inj);
            Plugin.Dbg("[HTD-STRAP] " + n + " wound(s) on part " + part + " bandaged for good, tourniquet off.");
        }

        // ---- what Bob has put on: every game, for the look; the host also for what he still owes ----
        private class Mine { internal PlayerControllerB On; internal int Part; internal bool Dressed, Warned; internal float At; }
        private static readonly Dictionary<int, Mine> mine = new Dictionary<int, Mine>();     // key: player slot * 10 + part
        private static readonly Dictionary<int, Renderer[]> hidden = new Dictionary<int, Renderer[]>();
        private const float SyncGrace = 3f;          // s: the patient's game has not told the others about its tourniquet yet
        private const float LongTime = 100000f;      // a silk bandage stays until death, the round's end or a new lobby
        private static float nextCheck;

        private static int Id(PlayerControllerB p, int part) { return (int)p.playerClientId * 10 + part; }

        // every game: his real tourniquet goes on
        internal static void Tied(PlayerControllerB p, int part)
        {
            Unhide(Id(p, part));           // the strap and the wrap are different models
            if (p == GameNetworkManager.Instance.localPlayerController)
                try { Tie(p, part); }
                catch (Exception e) { Plugin.Log.LogWarning("[HTD-STRAP] could not change the patient's limb: " + e.Message); }
            mine[Id(p, part)] = new Mine { On = p, Part = part, At = Time.time };
            MedicVisuals.Show(p, part, MedicWebs.Tourniquet, Seconds);
        }

        // every game: his real bandage goes on
        internal static void Dressed(PlayerControllerB p, int part)
        {
            Unhide(Id(p, part));           // the strap and the wrap are different models
            if (p == GameNetworkManager.Instance.localPlayerController)
                try { Dress(p, part); }
                catch (Exception e) { Plugin.Log.LogWarning("[HTD-STRAP] could not change the patient's limb: " + e.Message); }
            mine[Id(p, part)] = new Mine { On = p, Part = part, Dressed = true, At = Time.time };
            MedicVisuals.Show(p, part, MedicWebs.Bandage, LongTime);
        }

        // host: he tied a tourniquet on them that still waits for its bandage, so he comes back whoever is near
        internal static bool Owes(PlayerControllerB p)
        {
            foreach (Mine m in mine.Values) if (!m.Dressed && m.On == p) return true;
            return false;
        }

        internal static bool Any(int slot)
        {
            for (int part = 0; part < SpiderMedic.Parts; part++) if (mine.ContainsKey(slot * 10 + part)) return true;
            return false;
        }

        // the patient's own game: a tourniquet of his that still waits for its bandage comes off (a player's own stays)
        internal static void Untie(object body)
        {
            float[] s = ready ? strap.GetValue(body) as float[] : null;
            if (s == null) return;
            foreach (Mine m in mine.Values)
                if (!m.Dressed && m.On == GameNetworkManager.Instance.localPlayerController && s[m.Part] > 0f) s[m.Part] = 0f;
        }

        internal static void Forget(int slot)
        {
            for (int part = 0; part < SpiderMedic.Parts; part++) Remove(slot * 10 + part);
        }

        internal static void Clear() { foreach (int id in new List<int>(mine.Keys)) Remove(id); }

        private static void Remove(int id) { mine.Remove(id); Unhide(id); }

        // every game, once a frame (SpiderMedic.Upkeep)
        internal static void Upkeep()
        {
            if (mine.Count == 0) return;
            bool check = Time.time >= nextCheck;
            if (check) nextCheck = Time.time + 0.5f;
            foreach (int id in new List<int>(mine.Keys))
            {
                Mine m = mine[id];
                if (m.On == null) { Remove(id); continue; }
                if (check && !m.Dressed && Time.time - m.At > SyncGrace)
                {
                    float left = Left(m.On, m.Part);
                    if (left <= 0f)      // off (nothing under it bleeds, or it slipped off) or the limb is dead: Injury Overhaul's look again
                    {
                        int slot = (int)m.On.playerClientId;
                        MedicVisuals.Drop(SpiderMedic.Key(slot, m.Part, MedicWebs.Tourniquet));
                        SpiderMedic.Uncover(slot, m.Part, MedicWebs.Tourniquet);
                        Remove(id);
                        continue;
                    }
                    Warn(m);
                }
                Hide(id, m);
            }
        }

        // host, once: a minute to go and he has not been back to bandage it (busy, driven off or dead)
        private static void Warn(Mine m)
        {
            if (m.Warned || !Net.IsHost || Time.time - m.At < Seconds - Mathf.Min(60f, Seconds / 2f)) return;
            m.Warned = true;
            string who = SpiderPet.Named ? SpiderPet.Name : "the spider";
            Net.Chat("Bandage " + m.On.playerUsername + "'s " + LimbName(m.Part) + ": the tourniquet " + who + " tied is nearly out of time.");
        }

        private static string LimbName(int part)
        {
            switch (part)
            {
                case 2: return "left arm";
                case 3: return "right arm";
                case 4: return "left leg";
                default: return "right leg";
            }
        }

        // Injury Overhaul's own tourniquet or wrap on the body others see is not drawn while our silk one is. The wearer's first-person
        // arms keep its look (our pieces are not drawn there).
        private static void Hide(int id, Mine m)
        {
            try
            {
                if (!looksFound) return;
                byte kind = m.Dressed ? MedicWebs.Bandage : MedicWebs.Tourniquet;
                if (!MedicVisuals.Has(SpiderMedic.Key((int)m.On.playerClientId, m.Part, kind))) { Unhide(id); return; }
                Renderer[] rs;
                if (!hidden.TryGetValue(id, out rs) || rs.Length == 0 || rs[0] == null)
                {
                    object inj; MedicWebs.BodyOf(m.On, out inj);
                    object limbs = inj != null ? rig.GetValue(inj) : null;
                    Array all = limbs != null ? chains.GetValue(limbs) as Array : null;
                    object chain = all != null && m.Part < all.Length ? all.GetValue(m.Part) : null;
                    if (chain == null) return;
                    List<Renderer> found = new List<Renderer>();
                    foreach (FieldInfo look in m.Dressed ? new[] { chainWrap, chainFractureWrap } : new[] { chainStrap })
                        if (look != null && look.GetValue(chain) is GameObject model && model != null) found.AddRange(model.GetComponentsInChildren<Renderer>(true));
                    if (found.Count == 0) return;       // not drawn by it yet
                    hidden[id] = rs = found.ToArray();
                }
                foreach (Renderer r in rs) if (r != null) r.enabled = false;
            }
            catch (Exception e) { Plugin.Dbg("[HTD-STRAP] look failed: " + e.Message); }
        }

        private static void Unhide(int id)
        {
            Renderer[] rs;
            if (!hidden.TryGetValue(id, out rs)) return;
            hidden.Remove(id);
            foreach (Renderer r in rs) if (r != null) r.enabled = true;
        }
    }
}
