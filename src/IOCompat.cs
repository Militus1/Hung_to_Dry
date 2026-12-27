// MadHacker_999's Injury Overhaul 1.1.0 (BepInEx guid "MadHacker_999.InjuryOverhaul") and Hung to Dry (21 Dec), from a read of its decompile:
//   Carry: a crewmate can press [E] on a crawling player to lift them (Carry.FindHover -> Carry.Set teleports the carried player and sets
//     disableMoveInput = false). It only checks isPlayerControlled / not dead / Crawling, so a wrapped player with broken legs could be lifted
//     out of their cocoon. FindHover now skips a wrapped player.
//   Our own exact damage: its DamagePlayer prefix turns every hit into wounds and scales the number (damage * Trauma * Rules.Hit). The venom's
//     "drop to 5 health" hit (health - 5) would then leave the victim well above 5. Calls that must land exactly are made with Who.Ours set,
//     which is the flag Injury Overhaul uses to skip its own prefix for its own hits.
//   Crawl legs (Militus, 21 Dec): in its crawl pose (Injured.Pose, run from Injured.LateUpdate on every game) it lays the root bone flat and poses
//     the arms and head by hand, but never touches the legs, so the game's animator keeps playing the walk cycle on them. A postfix on Pose now
//     drags both legs limp behind a crawling player who isn't being carried, after the animator and after its own pose, on every game but the
//     crawler's own. On the crawler's own game the prone third-person model is not rendered at all (HideOwnBody).
//   Bleeding in a cocoon (Militus, 21 Dec): blood lost in a wrapped player's own OwnerTick is cut by CocoonBleedSlow (80% slower), so a hung
//     player lasts long enough to be rescued. Done after its tick by putting back 80% of what that tick took; clotting, regen and the HUD are untouched.
//   Bleeding out in a cocoon (Militus, 21 Dec): its Hurt.Kill ends a bled-out player with an ordinary KillPlayer (and a body). For a player hung in
//     their cocoon that would end the cocoon (RemoveDeadVictims tidies a wrapped victim who died by outside means); it now goes the DeadStayHanging
//     way instead: the victim dies, no second body, and the cocoon stays hanging until it is cut open (Cocoon.DieHanging, as DormantDeath).
//   Blood in a cocoon (Militus, 21 Dec): its drips and splats (Injured.Bleeding, and the hit burst in Injured.PlayFx) come from the wounded
//     player's bones, which stand hidden where they were caught. Same rule as explosions and fire on a wrapped player: it counts where the cocoon
//     is. A wrapped player's drips and splats now fall from the hanging cocoon (their stand-in's bodyParts[6]); hit bursts on the hidden body are dropped.
// Nothing of Injury Overhaul is referenced by type: its classes are found through its plugin, so this costs nothing when it isn't installed.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpiderCocoon
{
    internal static class InjuryOverhaulCompat
    {
        internal const string Guid = "MadHacker_999.InjuryOverhaul";

        internal const float CocoonBleedSlow = 0.8f;   // fraction of bleeding removed while wrapped

        // Injury Overhaul's members, found by reflection in Register
        private static FieldInfo oursField;                                     // Who.Ours (internal static bool)
        private static FieldInfo bodyField, rigField, playerField, bloodField;   // Injured.Body / rig / Player, Body.Blood
        private static PropertyInfo crawlingProp, indexProp;                     // Body.Crawling, Injured.Index
        private static PropertyInfo gamePoseProp;                                // Injured.GamePose: 1.5.0 and later, else null
        private static MethodInfo chainMethod, carrierOf;                        // Limbs.GetChain(Part, out, out, out), Carry.CarrierOf(int)
        private static MethodInfo goreDrops, goreSplat, bleedRateGetter;         // Gore.Drops, Gore.Splat, Body.BleedRate getter
        private static object legL, legR;                                        // Part.LegL, Part.LegR

        internal static int DripCount; internal static Vector3 LastDrip;   // test only (IOTest)

        // ---- Registration ----

        internal static void Register(Harmony harmony)
        {
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out PluginInfo pi) || pi == null || pi.Instance == null) return;   // not installed
                Assembly asm = pi.Instance.GetType().Assembly;

                Type who = asm.GetType("InjuryOverhaul.Who");
                oursField = who != null ? AccessTools.Field(who, "Ours") : null;
                if (oursField == null) SafeStart.Warn("Injury Overhaul exact damage", "Injury Overhaul is installed but Who.Ours was not found; the venom may leave a victim above 5 health.");

                // order matters: RegisterCrawlLegs finds the Injured fields the next three rely on
                RegisterCrawlLegs(harmony, asm);
                RegisterCocoonBleed(harmony, asm);
                RegisterCocoonBlood(harmony, asm);
                RegisterCocoonWake(harmony, asm);
                RegisterDressed(harmony, asm);

                MethodInfo kill = AccessTools.DeclaredMethod(asm.GetType("InjuryOverhaul.Hurt"), "Kill");
                if (kill != null) harmony.Patch(kill, prefix: Hook(nameof(KillPrefix)));
                else SafeStart.Warn("Injury Overhaul bleeding out in a cocoon", "Injury Overhaul is installed but Hurt.Kill was not found; a player who bleeds out in a cocoon may take the cocoon with them.");

                Type carry = asm.GetType("InjuryOverhaul.Carry");
                MethodInfo hover = carry != null ? AccessTools.DeclaredMethod(carry, "FindHover") : null;
                if (hover == null) { SafeStart.Warn("Injury Overhaul carry", "Injury Overhaul is installed but Carry.FindHover was not found; a crewmate may be able to lift a wrapped player."); return; }
                harmony.Patch(hover, postfix: Hook(nameof(HoverPostfix)));
                Plugin.Dbg("Patched Injury Overhaul's Carry.FindHover so wrapped players can't be lifted.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul compatibility", "Could not patch Injury Overhaul: " + e.Message); }
        }

        private static HarmonyMethod Hook(string method)
        {
            return new HarmonyMethod(typeof(InjuryOverhaulCompat), method);
        }

        // Bob learns first aid by watching (JumpingSpiderSchool.cs): Dress runs on the patient's own game when a bandage goes on
        private static void RegisterDressed(Harmony harmony, Assembly asm)
        {
            try
            {
                Type injured = asm.GetType("InjuryOverhaul.Injured");
                MethodInfo dress = injured != null ? AccessTools.DeclaredMethod(injured, "Dress") : null;
                if (dress == null) { SafeStart.Warn("Injury Overhaul bandaging", "Injury Overhaul is installed but Injured.Dress was not found; the pet spider cannot learn first aid by watching (it still works it out after a few moons)."); return; }
                harmony.Patch(dress, postfix: Hook(nameof(DressPostfix)));
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul bandaging", "Could not watch Injury Overhaul's bandaging: " + e.Message); }
        }

        private static void DressPostfix(object __instance, int medic, string __result)
        {
            try
            {
                if (string.IsNullOrEmpty(__result) || indexProp == null) return;
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || (int)indexProp.GetValue(__instance, null) != (int)me.playerClientId) return;
                SpiderSchool.Dressed(medic);
                if (medic != (int)me.playerClientId) MedicShipAid.BandagedBy(me, medic);    // a crewmate's roll: he may have earned a pet (MedicShipAid.cs)
            }
            catch (Exception e) { Plugin.Dbg("[HTD-SCHOOL] bandage not noted: " + e.Message); }
        }

        // the player slot of whoever is carrying that one, or -1
        internal static int CarrierOf(int slot)
        {
            return carrierOf == null ? -1 : (int)carrierOf.Invoke(null, new object[] { slot });
        }

        private static void RegisterCrawlLegs(Harmony harmony, Assembly asm)
        {
            try
            {
                Type injured = asm.GetType("InjuryOverhaul.Injured"), body = asm.GetType("InjuryOverhaul.Body"), limbs = asm.GetType("InjuryOverhaul.Limbs");
                Type part = asm.GetType("InjuryOverhaul.Part"), carry = asm.GetType("InjuryOverhaul.Carry");
                MethodInfo pose = injured != null ? AccessTools.DeclaredMethod(injured, "Pose") : null;
                bodyField = AccessTools.Field(injured, "Body");
                rigField = AccessTools.Field(injured, "rig");
                playerField = AccessTools.Field(injured, "Player");
                indexProp = AccessTools.Property(injured, "Index");
                crawlingProp = AccessTools.Property(body, "Crawling");
                gamePoseProp = injured != null ? injured.GetProperty("GamePose", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                chainMethod = AccessTools.DeclaredMethod(limbs, "GetChain");
                carrierOf = AccessTools.DeclaredMethod(carry, "CarrierOf");
                legL = Enum.Parse(part, "LegL");
                legR = Enum.Parse(part, "LegR");
                if (pose == null || bodyField == null || rigField == null || playerField == null || indexProp == null || crawlingProp == null || chainMethod == null || carrierOf == null)
                { SafeStart.Warn("Injury Overhaul crawl legs", "Injury Overhaul is installed but its crawl pose was not found; a crawling player's legs may keep the walk animation."); return; }
                poseLastPos = AccessTools.Field(injured, "poseLastPos");
                harmony.Patch(pose, prefix: Hook(nameof(PosePrefix)), postfix: Hook(nameof(PosePostfix)));
                SpiderRide.Ready = poseLastPos != null;
                Plugin.Dbg("Patched Injury Overhaul's Injured.Pose so crawling players' legs trail still.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul crawl legs", "Could not patch the crawl pose: " + e.Message); }
        }

        private static void RegisterCocoonBleed(Harmony harmony, Assembly asm)
        {
            try
            {
                Type injured = asm.GetType("InjuryOverhaul.Injured"), body = asm.GetType("InjuryOverhaul.Body");
                MethodInfo tick = injured != null ? AccessTools.DeclaredMethod(injured, "OwnerTick") : null;
                bloodField = body != null ? AccessTools.Field(body, "Blood") : null;
                if (tick == null || bloodField == null || bodyField == null || playerField == null)
                { SafeStart.Warn("Injury Overhaul bleeding in a cocoon", "Injury Overhaul is installed but its bleeding tick was not found; a wrapped player will bleed at the normal speed."); return; }
                harmony.Patch(tick, prefix: Hook(nameof(TickPrefix)), postfix: Hook(nameof(TickPostfix)));
                Plugin.Dbg("Patched Injury Overhaul's OwnerTick so bleeding is slower in a cocoon.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul bleeding in a cocoon", "Could not patch the bleeding tick: " + e.Message); }
        }

        private static void RegisterCocoonBlood(Harmony harmony, Assembly asm)
        {
            try
            {
                Type injured = asm.GetType("InjuryOverhaul.Injured"), gore = asm.GetType("InjuryOverhaul.Gore"), body = asm.GetType("InjuryOverhaul.Body");
                MethodInfo bleeding = injured != null ? AccessTools.DeclaredMethod(injured, "Bleeding") : null;
                MethodInfo playFx = injured != null ? AccessTools.DeclaredMethod(injured, "PlayFx") : null;
                goreDrops = gore != null ? AccessTools.DeclaredMethod(gore, "Drops") : null;
                goreSplat = gore != null ? AccessTools.DeclaredMethod(gore, "Splat") : null;
                bleedRateGetter = body != null ? AccessTools.PropertyGetter(body, "BleedRate") : null;
                if (bleeding == null || playFx == null || goreDrops == null || goreSplat == null || bleedRateGetter == null || bodyField == null || playerField == null)
                { SafeStart.Warn("Injury Overhaul blood in a cocoon", "Injury Overhaul is installed but its blood effects were not found; a wrapped player's blood may still come from the hidden body."); return; }
                harmony.Patch(bleeding, prefix: Hook(nameof(BleedingPrefix)));
                harmony.Patch(playFx, prefix: Hook(nameof(PlayFxPrefix)));
                Plugin.Dbg("Patched Injury Overhaul's blood effects so a wrapped player's blood falls from the cocoon.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul blood in a cocoon", "Could not patch the blood effects: " + e.Message); }
        }

        // Since 1.8.0: getting up from CPR gives movement back (Injured.HeartWatch, on the patient's own game, the frame after their heart
        // starts again), so a player still in a cocoon could walk off while it stays hanging. Older versions have no CPR: nothing to patch.
        private static void RegisterCocoonWake(Harmony harmony, Assembly asm)
        {
            try
            {
                Type injured = asm.GetType("InjuryOverhaul.Injured");
                MethodInfo watch = injured != null ? injured.GetMethod("HeartWatch", AccessTools.allDeclared) : null;   // not AccessTools.DeclaredMethod: it logs a warning when missing
                if (watch == null) return;
                if (playerField == null) { SafeStart.Warn("Injury Overhaul CPR in a cocoon", "Injury Overhaul is installed but its player was not found; a player brought back by CPR in a cocoon can walk."); return; }
                harmony.Patch(watch, postfix: Hook(nameof(HeartWatchPostfix)));
                Plugin.Dbg("Patched Injury Overhaul's Injured.HeartWatch so CPR leaves a cocooned player held.");
            }
            catch (Exception e) { SafeStart.Warn("Injury Overhaul CPR in a cocoon", "Could not patch the CPR wake-up: " + e.Message); }
        }

        // runs every frame: a cocooned player of this game is held whatever it did
        private static void HeartWatchPostfix(object __instance)
        {
            try
            {
                PlayerControllerB p = PlayerOf(__instance);
                if (CocoonInputLock.Locked(p)) p.disableMoveInput = true;   // being cut down gives it back (Cocoon.End)
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        private static PlayerControllerB PlayerOf(object injured)
        {
            return (PlayerControllerB)playerField.GetValue(injured);
        }

        // ---- Blood in a cocoon ----

        private const int CocoonPartIndex = 6;                                    // the stand-in's bodyParts entry for the cocoon
        private const float NoBleedRate = 0.01f;                                  // at or below this, no drips at all
        private const float DripIntervalSlow = 2.4f, DripIntervalFast = 0.28f;   // seconds between drips, from barely bleeding to FastBleedRate
        private const float FastBleedRate = 1.1f;
        private const float DripJitterMin = 0.75f, DripJitterMax = 1.25f;
        private const float HeavyBleedRate = 0.5f;                                // above this, three drops a drip instead of one
        private static readonly Dictionary<int, float> DripTimers = new Dictionary<int, float>();

        // the hanging cocoon (the stand-in's bodyParts[6], as WrappedBlastPatch measures); null when there is none yet
        private static Transform CocoonPart(PlayerControllerB p)
        {
            return p != null && Cocoon.IsCocooned(p) && p.deadBody != null && p.deadBody.bodyParts != null && p.deadBody.bodyParts.Length > CocoonPartIndex
                ? p.deadBody.bodyParts[CocoonPartIndex].transform
                : null;
        }

        // its Bleeding(dt): same rhythm of drips and splats, from the cocoon
        private static bool BleedingPrefix(object __instance, float dt)
        {
            try
            {
                PlayerControllerB p = PlayerOf(__instance);
                Transform part = CocoonPart(p);
                if (part == null) return true;
                float rate = (float)bleedRateGetter.Invoke(bodyField.GetValue(__instance), null);
                if (rate <= NoBleedRate) return false;
                int id = (int)p.playerClientId;
                DripTimers.TryGetValue(id, out float t);
                t -= dt;
                if (t <= 0f)
                {
                    t = Mathf.Lerp(DripIntervalSlow, DripIntervalFast, Mathf.Clamp01(rate / FastBleedRate)) * UnityEngine.Random.Range(DripJitterMin, DripJitterMax);
                    Vector3 at = part.position;
                    DripCount++;
                    LastDrip = at;
                    goreDrops.Invoke(null, new object[] { at, rate > HeavyBleedRate ? 3 : 1 });
                    goreSplat.Invoke(null, new object[] { p, at + Vector3.up * 0.2f, Vector3.down + UnityEngine.Random.insideUnitSphere * 0.12f, Mathf.Lerp(0.35f, 0.85f, Mathf.Clamp01(rate)), 3.5f });
                }
                DripTimers[id] = t;
                return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // its PlayFx(fx, part, dir, size): a burst of blood on the hidden body is dropped while a cocoon hangs
        private static bool PlayFxPrefix(object __instance)
        {
            try { return CocoonPart(PlayerOf(__instance)) == null; }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // ---- Bleeding (out) in a cocoon ----

        // parameter names are Injury Overhaul's own (Hurt.Kill(PlayerControllerB p, CauseOfDeath cause))
        private static bool KillPrefix(PlayerControllerB p, CauseOfDeath cause)
        {
            try { return !Cocoon.DieHanging(p, cause, Exact); }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // __state: the wrapped player's blood before the tick, or -1 when not wrapped
        private static void TickPrefix(object __instance, out float __state)
        {
            __state = -1f;
            try
            {
                PlayerControllerB p = PlayerOf(__instance);
                if (p != null && Cocoon.IsCocooned(p)) __state = (float)bloodField.GetValue(bodyField.GetValue(__instance));
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        private static void TickPostfix(object __instance, float __state)
        {
            if (__state < 0f) return;
            try
            {
                object body = bodyField.GetValue(__instance);
                float now = (float)bloodField.GetValue(body);
                if (now > 0f && now < __state) bloodField.SetValue(body, now + (__state - now) * CocoonBleedSlow);   // only loss is slowed, never regen
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // ---- Crawl legs ----

        // Limp legs for a crawling player: each leg's foot is a spring-damper point that trails the hip, so the legs drag behind, lag when the
        // player moves, swing when they turn and settle when they stop. Every game except the crawler's own runs it for each crawling player (nothing to sync: the
        // movement and the crawl are already on every game). Spring numbers are guesses to be tuned by eye.
        private const float LegSpring = 28f, LegDamping = 5.5f, LegSide = 0.1f, LegFloorLift = 0.1f;
        private const float LegReach = 0.95f;      // the resting foot sits this fraction of the leg's length behind the hip
        private const float MaxLegStep = 0.05f;    // longest frame the spring is stepped over, so a hitch can't fling the legs
        private static FieldInfo poseLastPos;
        private sealed class LegSim { public Vector3[] Tip = new Vector3[2]; public Vector3[] Vel = new Vector3[2]; }
        private static readonly Dictionary<int, LegSim> LegSims = new Dictionary<int, LegSim>();
        private static readonly object[] ChainArgs = new object[4];

        // The crawler's own camera sits 0.62 m above the floor, inside the prone third-person model. For the local player the game keeps
        // that model's first LOD shadows-only, so a prone body's shadow falls as a dark head-and-shoulders shape across the view (screenshot,
        // 21 Dec). Its shadow mode must not be set to Off for that: Off draws the mesh itself, and the crawler then looks out through their
        // own suit and air tanks (Militus, 22 Dec; confirmed by switching it off and on). While crawling, the model's renderers are not
        // rendered at all on the crawler's own game (forceRenderingOff: no mesh, no shadow, and nothing the game sets each frame undoes
        // it); others still see the body.
        internal static readonly List<Renderer> OwnBodyHidden = new List<Renderer>();
        private static PlayerControllerB ownBodyOf;   // whose renderers the list holds: a new lobby brings a new local player

        private static void ShowOwnBody()
        {
            foreach (Renderer r in OwnBodyHidden) if (r != null) r.forceRenderingOff = false;
            OwnBodyHidden.Clear();
        }

        private static void HideOwnBody(PlayerControllerB p, bool crawling)
        {
            if (OwnBodyHidden.Count > 0 && (p != ownBodyOf || OwnBodyHidden[0] == null)) ShowOwnBody();   // left over from another lobby, or the model was rebuilt
            if (crawling == OwnBodyHidden.Count > 0) return;
            if (!crawling) { ShowOwnBody(); return; }
            ownBodyOf = p;
            foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("LOD", StringComparison.Ordinal) && !r.forceRenderingOff) { r.forceRenderingOff = true; OwnBodyHidden.Add(r); }
        }

        // Before the pose: a crawler the medic holds is put on his head, so the pose (all of it relative to the player) goes with them.
        private static void PosePrefix(object __instance, bool alive)
        {
            try
            {
                PlayerControllerB p = PlayerOf(__instance);
                if (p == null) return;
                bool crawling = alive && (bool)crawlingProp.GetValue(bodyField.GetValue(__instance), null);
                if (SpiderRide.Place(p, crawling)) poseLastPos.SetValue(__instance, p.transform.position);   // lying still on him: no crawl stroke
            }
            catch (Exception e) { if (!rideFailed) { rideFailed = true; Plugin.Log.LogWarning("[HTD-RIDE] could not place the patient: " + e); } }
        }
        private static bool rideFailed;

        private static void PosePostfix(object __instance, bool alive)
        {
            try
            {
                PlayerControllerB p = PlayerOf(__instance);
                if (p == null) return;
                int id = (int)p.playerClientId;
                object body = bodyField.GetValue(__instance), rig = rigField.GetValue(__instance);
                // GamePose: Injury Overhaul leaves this player to the game's own animation (a legless climber on a ladder), so we do too
                bool crawling = alive && rig != null && (bool)crawlingProp.GetValue(body, null)
                    && !(gamePoseProp != null && (bool)gamePoseProp.GetValue(__instance, null))
                    && (int)carrierOf.Invoke(null, new object[] { (int)indexProp.GetValue(__instance, null) }) < 0;   // carried: its own pose
                if (GameNetworkManager.Instance != null && p == GameNetworkManager.Instance.localPlayerController)
                { HideOwnBody(p, crawling); return; }   // the crawler can't see their own legs (Militus): only the others' games pose them
                if (!crawling) { LegSims.Remove(id); return; }

                bool fresh = !LegSims.TryGetValue(id, out LegSim sim);
                if (fresh) LegSims[id] = sim = new LegSim();
                float dt = Mathf.Min(Time.deltaTime, MaxLegStep);
                Transform root = p.transform;
                float floorY = root.position.y + (SpiderRide.OnHead(id) ? -SpiderRide.LegDroop : LegFloorLift);   // on his head they hang behind him
                for (int i = 0; i < 2; i++)
                {
                    ChainArgs[0] = i == 0 ? legL : legR; ChainArgs[1] = null; ChainArgs[2] = null; ChainArgs[3] = 0f;
                    chainMethod.Invoke(rig, ChainArgs);
                    Transform upper = ChainArgs[1] as Transform, lower = ChainArgs[2] as Transform;
                    if (upper == null || lower == null) continue;

                    Vector3 hip = upper.position;
                    float thigh = (hip - lower.position).magnitude;
                    float len = thigh + (lower.childCount > 0 ? (lower.position - lower.GetChild(0).position).magnitude : thigh);
                    Vector3 rest = hip - root.forward * len * LegReach + root.right * (i == 0 ? -LegSide : LegSide);
                    rest.y = floorY;
                    if (fresh) sim.Tip[i] = rest;

                    Vector3 acc = (rest - sim.Tip[i]) * LegSpring - sim.Vel[i] * LegDamping;
                    sim.Vel[i] += acc * dt;
                    sim.Tip[i] += sim.Vel[i] * dt;
                    Vector3 off = sim.Tip[i] - hip;
                    if (off.magnitude > len) sim.Tip[i] = hip + off.normalized * len;
                    if (sim.Tip[i].y < floorY) { sim.Tip[i].y = floorY; if (sim.Vel[i].y < 0f) sim.Vel[i].y = 0f; }

                    Vector3 dir = (sim.Tip[i] - hip).normalized;
                    Aim(upper, dir);
                    Aim(lower, dir);
                }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // limb bones point along their local up, as in Injury Overhaul
        private static void Aim(Transform bone, Vector3 dir)
        {
            if (bone != null) bone.rotation = Quaternion.FromToRotation(bone.up, dir) * bone.rotation;
        }

        // ---- Carry ----

        private static void HoverPostfix(ref PlayerControllerB __result)
        {
            try { if (__result != null && Cocoon.IsCocooned(__result)) __result = null; }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // ---- Exact damage ----

        // Runs a damage call so Injury Overhaul leaves it alone (no wounds, no scaling). Without the mod this just runs the call.
        internal static void Exact(Action damage)
        {
            if (oursField == null) { damage(); return; }
            bool before = false;
            try { before = (bool)oursField.GetValue(null); oursField.SetValue(null, true); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            try { damage(); }
            finally { try { oursField.SetValue(null, before); } catch (Exception swallowed) { CaughtLog.Once(swallowed); } }
        }
    }

    internal static partial class Cocoon
    {
        // A hung player bled out (Injury Overhaul): die like DormantDeath does when the time runs out, so the cocoon stays until it is cut open.
        // Returns true when handled (the caller must not kill them again). Only the victim's own game kills; anything not hung is left alone.
        internal static bool DieHanging(PlayerControllerB p, CauseOfDeath cause, Action<Action> exact)
        {
            if (p == null || !IsLocal(p) || !Plugin.DeadStayHanging.Value) return false;
            int id = (int)p.playerClientId;
            if (!Active.TryGetValue(id, out CocoonState s) || s.Player != p || !s.Hung) return false;
            if (s.KillFailed) return true;   // already refused to die: they are struggling free
            DormantMove(id);
            Plugin.Log.LogInfo("Player " + id + " bled out in the cocoon: they die and the cocoon stays hanging until it is cut open.");
            CocoonNet.RequestDormant(id);
            StopCamera(s, false);
            p.disableMoveInput = false;
            p.disableLookInput = false;
            exact(() => RunKillPlayer(p, false, DeathCause(), s.MaskTypeId));   // our own cause, as DormantDeath: any other leaves no corpse when cut open
            if (!p.isPlayerDead) FreeSurvivor(id, s, p);
            return true;
        }
    }
}
