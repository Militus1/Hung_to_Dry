// Venom and rescue improvements (21 Dec 2026, Militus: "implement all the ideas"):
//   1 Bite cues: the bitten player's screen darkens at the edges and the sound muffles as the venom builds (VenomCues).
//   2 Teammates see it: a bitten player trembles and leans forward on everyone else's screen (VenomTremble).
//   3 Snap-out stagger: a venomed rescuer's hands shake and cost progress now and then, instead of a flat slower cut (Plugin.cs cut loop).
//   4 Rescue grace made visible: a freed player glows faintly, and sees a countdown (RescueGlow).
//   5 Antidote: a store item that stops the venom before the collapse (Antidote*, message HungToDry.Antidote).
// Each one has its own setting and is wrapped so a failure only loses that effect. All of it is local to each game except the antidote.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SpiderCocoon
{
    internal static class VenomIdeas
    {
        internal static ConfigEntry<bool> Cues, Tremble, Glow, RescueStagger, AntidoteForSale;
        internal static ConfigEntry<int> AntidotePrice;

        internal static void Bind(ConfigFile c)
        {
            Cues = c.BindDoc("Venom", "VenomCues", true, "A bitten player's screen darkens at the edges and the sound muffles as the venom takes hold (the walk slowdown, sway and heartbeat are separate). Only changes your own screen and sound.");
            Tremble = c.BindDoc("Venom", "VenomTremble", true, "A player under the venom's grip trembles and leans forward on other players' screens, so teammates can see what is wrong. Only changes how you see others.");
            Glow = c.BindDoc("Rescue", "RescueGlow", true, "For the seconds after a rescue (ImmunitySeconds) the freed player gives off a faint glow, and sees a countdown. Only changes what you see.");
            RescueStagger = c.BindDoc("Rescue", "VenomedRescueStagger", true, "A venomed player trying to cut a friend down has shaking hands: every second or so they lose some progress and stall for a moment. When on, this replaces the flat VenomedCutMultiplier. Off = the flat multiplier. Only a venomed rescuer is affected.");
            AntidoteForSale = c.BindDoc("Antidote", "Antidote", true, "Lets the ship's store sell the antidote and lets it be used: use it (left mouse) while the venom is working on you, before you collapse, and the venom stops and you are not wrapped. The item itself is always loaded when DawnLib is installed, so saved ships keep working; this setting only decides whether it can be bought and used. The host's setting decides for everyone.");
            AntidotePrice = c.BindDoc("Antidote", "AntidotePrice", 60, new ConfigDescription("What the antidote costs in the store. Only the host's setting matters.", new AcceptableValueRange<int>(0, 1000)));
        }

        internal static PlayerControllerB Me
        {
            get { GameNetworkManager g = GameNetworkManager.Instance; return g != null ? g.localPlayerController : null; }
        }

        // Called on every game when a bite starts, so every game knows how far along each bitten player's venom is.
        internal static readonly Dictionary<int, float[]> Marks = new Dictionary<int, float[]>();   // id -> { started, seconds }
        internal static void Mark(PlayerControllerB victim, float seconds)
        {
            if (victim != null) Marks[(int)victim.playerClientId] = new[] { Time.time, Mathf.Max(0.5f, seconds) };
        }
        // 0 at the bite to 1 at the collapse (eased); -1 when this player is not under the venom's stagger.
        internal static float Progress(PlayerControllerB p)
        {
            float[] m;
            if (p == null || !Cocoon.IsVenomed(p) || Cocoon.IsCocooned(p) || !Marks.TryGetValue((int)p.playerClientId, out m)) return -1f;
            float k = Mathf.Clamp01((Time.time - m[0]) / m[1]);
            return k * k * (3f - 2f * k);
        }
    }

    // The overlay shared by the cues and the rescue countdown.
    internal static class VenomUi
    {
        private static Canvas canvas; private static RawImage vignette; private static TextMeshProUGUI line; private static Texture2D tex;

        internal static void Ensure()
        {
            if (canvas != null) return;
            GameObject go = new GameObject("HungToDry_VenomUi");
            UnityEngine.Object.DontDestroyOnLoad(go);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            CanvasScaler cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
            GameObject gv = new GameObject("vignette"); gv.transform.SetParent(go.transform, false);
            vignette = gv.AddComponent<RawImage>(); vignette.raycastTarget = false; vignette.texture = Vignette();
            RectTransform rt = vignette.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            GameObject gt = new GameObject("line"); gt.transform.SetParent(go.transform, false);
            line = gt.AddComponent<TextMeshProUGUI>(); line.raycastTarget = false; line.alignment = TextAlignmentOptions.Center; line.fontSize = 26; line.color = new Color(0.7f, 0.95f, 1f, 0f);
            RectTransform lt = line.rectTransform; lt.anchorMin = lt.anchorMax = new Vector2(0.5f, 1f); lt.pivot = new Vector2(0.5f, 1f); lt.anchoredPosition = new Vector2(0f, -150f); lt.sizeDelta = new Vector2(800f, 50f);
        }

        // a dark ring: clear in the middle, black at the edges
        private static Texture2D Vignette()
        {
            if (tex != null) return tex;
            const int n = 64;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, r));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        internal static void Show(float darkness, string text, float textAlpha)
        {
            if (darkness <= 0.002f && textAlpha <= 0.002f)
            {
                if (canvas != null && canvas.enabled) canvas.enabled = false;
                return;
            }
            Ensure();
            canvas.enabled = true;
            vignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(darkness));
            line.text = text ?? ""; line.color = new Color(0.7f, 0.95f, 1f, Mathf.Clamp01(textAlpha));
        }
    }

    // Idea 1.
    internal static class VenomCues
    {
        private static float level;                    // 0..1, what is shown now (follows the venom smoothly, fades after it)
        private static AudioLowPassFilter lp; private static bool lpAdded; private static float nextFind;

        internal static void Tick()
        {
            PlayerControllerB me = VenomIdeas.Me;
            float k = VenomIdeas.Cues.Value && me != null && !me.isPlayerDead ? VenomIdeas.Progress(me) : -1f;
            if (k < 0f && level <= 0f) return;
            level = Mathf.MoveTowards(level, Mathf.Max(0f, k), (k >= 0f ? 3f : 0.7f) * Time.deltaTime);
            RescueGlow.CuesDarkness = 0.8f * level;
            if (level <= 0.001f) { level = 0f; Release(); return; }
            if (lp == null && Time.time >= nextFind)
            {
                nextFind = Time.time + 1f;
                AudioListener l = UnityEngine.Object.FindObjectOfType<AudioListener>();
                if (l != null)
                {
                    lp = l.GetComponent<AudioLowPassFilter>();
                    lpAdded = lp == null;
                    if (lpAdded) lp = l.gameObject.AddComponent<AudioLowPassFilter>();
                }
            }
            if (lp != null) { lp.enabled = true; lp.cutoffFrequency = Mathf.Lerp(22000f, 1600f, level); }
        }

        private static void Release()
        {
            RescueGlow.CuesDarkness = 0f;
            if (lp == null) return;
            if (lpAdded) UnityEngine.Object.Destroy(lp);
            else lp.cutoffFrequency = 22000f;
            lp = null;
            lpAdded = false;
        }
    }

    // Idea 2: undone at the start of the game's own Update and redone after it, so the game's rotation smoothing never sees it.
    internal static class VenomTremble
    {
        private static readonly Dictionary<int, Quaternion> applied = new Dictionary<int, Quaternion>();

        internal static void Undo(PlayerControllerB p)
        {
            Quaternion off;
            if (p == null || applied.Count == 0 || !applied.TryGetValue((int)p.playerClientId, out off)) return;
            applied.Remove((int)p.playerClientId);
            if (p.thisPlayerBody != null) p.thisPlayerBody.rotation = p.thisPlayerBody.rotation * Quaternion.Inverse(off);
        }

        internal static void Apply(PlayerControllerB p)
        {
            if (p == null || !VenomIdeas.Tremble.Value || p.thisPlayerBody == null || p.isPlayerDead || p == VenomIdeas.Me) return;
            float k = VenomIdeas.Progress(p);
            if (k < 0f) return;
            float t = Time.time + p.playerClientId * 1.7f;
            Quaternion off = Quaternion.Euler(6f * k + Mathf.Sin(t * 4.1f) * 3f * k, 0f, Mathf.Sin(t * 6.5f) * 6f * k);
            p.thisPlayerBody.rotation = p.thisPlayerBody.rotation * off;
            applied[(int)p.playerClientId] = off;
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "Update")]
    internal static class VenomTrembleUndoPatch
    {
        private static void Prefix(PlayerControllerB __instance) { try { VenomTremble.Undo(__instance); } catch (Exception swallowed) { CaughtLog.Once(swallowed); } }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "LateUpdate")]
    internal static class VenomTrembleApplyPatch
    {
        private static void Postfix(PlayerControllerB __instance) { try { VenomTremble.Apply(__instance); } catch (Exception swallowed) { CaughtLog.Once(swallowed); } }
    }

    // Idea 4: every game knows who is in their rescue grace (Cocoon.End sets it on all of them).
    internal static class RescueGlow
    {
        internal static float CuesDarkness;
        private static readonly Dictionary<int, Light> lights = new Dictionary<int, Light>();
        private static readonly List<int> gone = new List<int>();

        internal static void Tick()
        {
            try
            {
                PlayerControllerB me = VenomIdeas.Me;
                StartOfRound sor = StartOfRound.Instance;
                if (sor != null && VenomIdeas.Glow.Value)
                {
                    LightFreedPlayers(sor, me);
                    RemoveOldLights();
                }
                // the local player's own countdown, together with the venom's dark edges
                float mine = me != null && VenomIdeas.Glow.Value && !me.isPlayerDead ? Cocoon.ImmuneLeft((int)me.playerClientId) : -1f;
                VenomUi.Show(CuesDarkness, mine > 0f ? "Protected for " + Mathf.CeilToInt(mine) + " s" : "", mine > 0f ? Mathf.Clamp01(mine) : 0f);
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        private static void LightFreedPlayers(StartOfRound sor, PlayerControllerB me)
        {
            foreach (KeyValuePair<int, float> kv in Cocoon.ImmuneList())
            {
                float left = kv.Value - Time.time;
                PlayerControllerB p = kv.Key >= 0 && kv.Key < sor.allPlayerScripts.Length ? sor.allPlayerScripts[kv.Key] : null;
                if (left <= 0f || p == null || p.isPlayerDead || !p.isPlayerControlled || Cocoon.IsCocooned(p) || p == me) continue;
                Light l;
                if (!lights.TryGetValue(kv.Key, out l) || l == null)
                {
                    l = MakeLight(p);
                    lights[kv.Key] = l;
                }
                float pulse = left < 2.5f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 9f) : 1f;     // flickers as it runs out
                l.intensity = 1.1f * pulse;
            }
        }

        private static Light MakeLight(PlayerControllerB p)
        {
            GameObject go = new GameObject("HungToDry_RescueGlow");
            go.transform.SetParent(p.transform, false);
            go.transform.localPosition = Vector3.up * 1.1f;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.6f, 0.9f, 1f);
            l.range = 4.5f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void RemoveOldLights()
        {
            gone.Clear();
            foreach (KeyValuePair<int, Light> kv in lights)
            {
                if (kv.Value != null && Cocoon.ImmuneLeft(kv.Key) > 0f) continue;
                if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value.gameObject);
                gone.Add(kv.Key);
            }
            foreach (int id in gone) lights.Remove(id);
        }
    }

    internal static partial class Cocoon
    {
        internal static float ImmuneLeft(int id) { float until; return ImmuneUntil.TryGetValue(id, out until) ? until - Time.time : -1f; }
        internal static IEnumerable<KeyValuePair<int, float>> ImmuneList() { return ImmuneUntil; }

        // ---- idea 5: the antidote ----
        internal const string AntidoteName = "HungToDry.Antidote";
        internal static readonly HashSet<int> AntidoteIds = new HashSet<int>();   // bunker spider venom: the routine reads this

        // The local player asks for the cure (the host checks, then tells everyone).
        private static AntidoteItem pendingAntidote; private static float pendingAt;
        internal const string AntidoteNoName = "HungToDry.AntidoteNo";   // host -> asker: "not cured", with a reason

        internal static void AskAntidote(PlayerControllerB me, AntidoteItem item)
        {
            if (pendingAntidote != null && Time.time - pendingAt < 3f) return;      // already asked: wait for the answer
            pendingAntidote = item; pendingAt = Time.time;
            NetworkManager nm = NetworkManager.Singleton;
            if (me == null || item == null || nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            int id = (int)me.playerClientId;
            ulong itemId = item.NetworkObjectId;      // the exact item they asked with
            if (nm.IsServer) { Cure(id, itemId, true, nm.LocalClientId); return; }      // (the host asks itself)
            using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            { w.WriteValueSafe(id); w.WriteValueSafe(itemId); nm.CustomMessagingManager.SendNamedMessage(AntidoteName, NetworkManager.ServerClientId, w); }
        }

        internal static void OnAntidote(ulong sender, FastBufferReader reader)
        {
            try
            {
                int id; ulong itemId; reader.ReadValueSafe(out id); reader.ReadValueSafe(out itemId);
                bool asking = Net.JoinerToHost(sender);
                if (asking && Net.SlotOf(sender) != id) return;      // only ever cures the sender's own player
                Cure(id, itemId, asking, sender);                    // not asking: the host told everyone
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ANTIDOTE] message failed: " + e.Message); }
        }

        // The host says no: the asker gets a short tip with the reason (0 not poisoned, 1 switched off, 2 item not theirs).
        private static void Refuse(ulong asker, int reason)
        {
            Plugin.Log.LogInfo("[ANTIDOTE] refused (reason " + reason + ").");
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || asker == nm.LocalClientId) { ShowRefusal(reason); return; }
            using (FastBufferWriter w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            { w.WriteValueSafe(reason); nm.CustomMessagingManager.SendNamedMessage(AntidoteNoName, asker, w); }
        }

        internal static void OnAntidoteNo(ulong sender, FastBufferReader reader)
        {
            try { if (Net.JoinerToHost(sender)) return; int reason; reader.ReadValueSafe(out reason); ShowRefusal(reason); }
            catch (Exception e) { Plugin.Log.LogWarning("[ANTIDOTE] refusal message failed: " + e.Message); }
        }

        private static void ShowRefusal(int reason)
        {
            pendingAntidote = null;      // the item stays with the player
            string tip;
            if (reason == 0) tip = "You are not poisoned any more, so the antidote was not used.";
            else if (reason == 1) tip = "The antidote is switched off in this game.";
            else tip = "The antidote could not be checked, so it was not used.";
            try { HUDManager.Instance.DisplayTip("Antidote", tip, false, false, "HtDAntidoteNo"); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // Runs on every game. The host (fromHost, only ever true there) checks the venom and the item, then tells the others.
        private static void Cure(int id, ulong itemId, bool fromHost, ulong asker)
        {
            PlayerControllerB[] ps = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            PlayerControllerB p = ps != null && id >= 0 && id < ps.Length ? ps[id] : null;
            bool venomWorking = Venomed.Contains(id) && !Active.ContainsKey(id);      // not venomed, or already collapsed: nothing to cure
            GrabbableObject item = null;
            if (fromHost)
            {
                if (!Antidote.Offered) { Refuse(asker, 1); return; }
                if (!venomWorking) { Refuse(asker, 0); return; }
                NetworkObject no;
                if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(itemId, out no) && no != null) item = no.GetComponent<GrabbableObject>();
                if (p == null || !(item is AntidoteItem) || !AskerHadIt(p, item)) { Refuse(asker, 2); return; }
                using (FastBufferWriter w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                { w.WriteValueSafe(id); w.WriteValueSafe(itemId); NetworkManager.Singleton.CustomMessagingManager.SendNamedMessageToAll(AntidoteName, w); }
            }
            else if (!venomWorking) return;
            bool local = IsLocal(p);
            Plugin.Log.LogInfo("[ANTIDOTE] player " + id + " cured of the venom before the collapse.");
            if (TarantulaVenom.Bitten(id))
            {
                TarantulaVenom.Cure(id);      // only acts on the host, which stands them up for everyone (Kind.Up)
                if (local) CocoonRunner.Run(VenomFade(p, ++VenomEpoch, Plugin.VenomRecoverySeconds.Value));
            }
            else AntidoteIds.Add(id);                          // VenomRoutine sees it on its next frame (it fades the screen itself)
            if (local) UseUpAntidote(p);
            if (fromHost) CocoonRunner.Run(RemoveLeftover(item));
        }

        // The asked-with item is theirs if they hold it, carry it in a slot, or let go of it last (they dropped it while the answer was on its way).
        private static bool AskerHadIt(PlayerControllerB p, GrabbableObject item)
        {
            if (item.playerHeldBy == p || SlotOf(p, item) >= 0) return true;
            AntidoteItem a = item as AntidoteItem;
            return item.playerHeldBy == null && a != null && a.LastHolder == p;
        }

        // Where the item sits for this player: 0..n-1 = ItemSlots, 50 = the utility slot (ItemOnlySlot), -1 = in none.
        private static int SlotOf(PlayerControllerB p, GrabbableObject item)
        {
            if (p.ItemOnlySlot == item) return 50;
            return Array.IndexOf(p.ItemSlots, item);
        }

        // The cure is confirmed: the exact item they asked with is used up, held or in another slot (never before the cure).
        private static void UseUpAntidote(PlayerControllerB me)
        {
            AntidoteItem it = pendingAntidote;
            pendingAntidote = null;
            if (it == null || Time.time - pendingAt > 5f) return;
            int slot = SlotOf(me, it);
            if (slot >= 0) me.DestroyItemInSlotAndSync(slot);      // wherever it is now, utility slot (50) included
            else Plugin.Log.LogInfo("[ANTIDOTE] the antidote is not in their slots (dropped), so the host removes it.");
        }

        // Host only, safety net, a moment after the cure if the used antidote is still there:
        // dropped -> the host removes it for everyone; still in a slot -> the owner's game is asked to run its own removal once more
        // (a despawn here could leave an empty slot, the carry weight and the HUD icon stuck), and one line is logged if it still survives.
        internal const string AntidoteRetryName = "HungToDry.AntidoteRetry";      // host -> owner: "remove this item from your slots"

        private static System.Collections.IEnumerator RemoveLeftover(GrabbableObject item)
        {
            yield return new WaitForSeconds(1.5f);
            if (!StillSpawned(item)) yield break;      // already used up
            PlayerControllerB holder = item.playerHeldBy;
            if (holder == null) { item.NetworkObject.Despawn(true); Plugin.Log.LogInfo("[ANTIDOTE] the used antidote was dropped, the host removed it."); yield break; }
            ulong itemId = item.NetworkObjectId;
            NetworkManager nm = NetworkManager.Singleton;
            if (holder.OwnerClientId == nm.LocalClientId) RemoveFromSlots(holder, item);
            else using (FastBufferWriter w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            { w.WriteValueSafe(itemId); nm.CustomMessagingManager.SendNamedMessage(AntidoteRetryName, holder.OwnerClientId, w); }
            yield return new WaitForSeconds(1.5f);
            if (!StillSpawned(item)) yield break;
            if (item.playerHeldBy == null) { item.NetworkObject.Despawn(true); Plugin.Log.LogInfo("[ANTIDOTE] the used antidote was dropped meanwhile, the host removed it."); }
            else Plugin.Log.LogInfo("[ANTIDOTE] the used antidote is still in a slot after a second removal try.");
        }

        private static bool StillSpawned(GrabbableObject item) { return item != null && item.NetworkObject != null && item.NetworkObject.IsSpawned; }

        // Owner's game, from the host only: run the removal again for the item the host names.
        internal static void OnAntidoteRetry(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender)) return;      // only the host may ask
                ulong itemId; reader.ReadValueSafe(out itemId);
                NetworkObject no;
                if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(itemId, out no) || no == null) return;
                RemoveFromSlots(GameNetworkManager.Instance.localPlayerController, no.GetComponent<GrabbableObject>());
            }
            catch (Exception e) { Plugin.Log.LogWarning("[ANTIDOTE] retry message failed: " + e.Message); }
        }

        private static void RemoveFromSlots(PlayerControllerB me, GrabbableObject it)
        {
            int slot = me != null && it != null ? SlotOf(me, it) : -1;
            if (slot >= 0) me.DestroyItemInSlotAndSync(slot);
        }
    }

    // ---- the item ----
    internal static class Antidote
    {
        internal const string ItemName = "Antidote";
        internal static Item Item;
        internal static bool Unavailable;       // the game's pill bottle (the model) was not found: the item is not offered
        // The host's setting (the joiner has it from the config sync) decides whether the antidote can be bought and used.
        internal static bool Offered { get { return VenomIdeas.AntidoteForSale.Value && !Unavailable; } }

        internal static void Register()
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid)) return;      // always registered, so every game has the same item list
            try
            {
                Item = AntidoteMaker.Make();
                AntidoteDawn.Define(Item);
                Plugin.Log.LogInfo("Antidote: registered with DawnLib.");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E091] Antidote: could not register it: " + e); }
        }
    }

    internal static class AntidoteDawn
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Define(Item item)
        {
            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.name = "HungToDry_AntidoteInfo";
            info.displayText = "A syringe that stops a spider's venom. Use it while the venom is working on you, before you collapse.\n\n";
            info.clearPreviousText = true;
            info.maxCharactersToType = 25;
            Dawn.DawnLib.RegisterNetworkPrefab(item.spawnPrefab);
            Dawn.DawnLib.DefineItem(Dawn.NamespacedKey<Dawn.DawnItemInfo>.From("hung_to_dry", "antidote"), item,
                b => b.DefineShop(s => s.OverrideCost(new PriceNow()).SetPurchasePredicate(new SaleRule()).OverrideInfoNode(info)));
        }

        // read each time the terminal asks, so a joiner sees the host's price and the host's on/off
        private sealed class PriceNow : Dawn.IProvider<int> { public int Provide() { return VenomIdeas.AntidotePrice.Value; } }
        private sealed class SaleRule : Dawn.ITerminalPurchasePredicate
        {
            public Dawn.TerminalPurchaseResult CanPurchase() { return Antidote.Offered ? (Dawn.TerminalPurchaseResult)Dawn.TerminalPurchaseResult.Success() : Dawn.TerminalPurchaseResult.Hidden(); }
        }
    }

    internal static class AntidoteMaker
    {
        private static GameObject holder;

        internal static Item Make()
        {
            holder = new GameObject("HungToDry_AntidotePrefab");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.hideFlags = HideFlags.HideAndDontSave;

            const string id = "HungToDry_antidote";
            Item item = ScriptableObject.CreateInstance<Item>();
            item.name = id;
            item.itemName = Antidote.ItemName;
            item.isScrap = false;
            item.creditsWorth = VenomIdeas.AntidotePrice.Value;
            item.weight = 1.02f;
            item.meshVariants = new Mesh[0]; item.materialVariants = new Material[0];
            item.canBeGrabbedBeforeGameStart = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.syncUseFunction = true;
            item.requiresBattery = false;
            item.verticalOffset = 0.05f;
            item.restingRotation = Vector3.zero;
            item.rotationOffset = Vector3.zero;
            item.positionOffset = new Vector3(0f, 0.05f, 0.05f);
            item.toolTips = new[] { "Use antidote : [LMB]" };
            item.spawnPositionTypes = new List<ItemGroup>();

            GameObject p = new GameObject(id);
            p.transform.SetParent(holder.transform, false);
            p.layer = LayerMask.NameToLayer("Props");
            p.tag = "PhysicsProp";
            NetworkObject no = p.AddComponent<NetworkObject>();
            no.AutoObjectParentSync = false;
            no.GlobalObjectIdHash = HatItemMaker.Hash("Militus.HungToDry." + id);

            // an empty model: the game's own pill bottle mesh is put in by FillFromGame, nothing is built in code
            GameObject model = new GameObject("model");
            model.transform.SetParent(p.transform, false); model.layer = p.layer;
            model.AddComponent<MeshFilter>();
            MeshRenderer r = model.AddComponent<MeshRenderer>();

            BoxCollider box = p.AddComponent<BoxCollider>();
            box.center = Vector3.zero; box.size = new Vector3(0.1f, 0.18f, 0.1f);
            p.AddComponent<AudioSource>().playOnAwake = false;

            AntidoteItem it = p.AddComponent<AntidoteItem>();
            it.itemProperties = item;
            it.grabbable = true;
            it.mainObjectRenderer = r;

            GameObject scan = new GameObject("ScanNode");
            scan.transform.SetParent(p.transform, false);
            scan.layer = LayerMask.NameToLayer("ScanNode");
            BoxCollider sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.3f;
            ScanNodeProperties node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = item.itemName; node.subText = ""; node.nodeType = 0; node.maxRange = 13; node.minRange = 1; node.requiresLineOfSight = true; node.creatureScanID = -1;

            item.spawnPrefab = p;
            return item;
        }

        // The game's own pill bottle gives the antidote its model, icon and sounds once its items are loaded. Without it the item is not offered.
        internal static void FillFromGame(StartOfRound s)
        {
            Item it = Antidote.Item;
            if (it == null || s == null || s.allItemsList == null) return;
            Item pills = s.allItemsList.itemsList.Find(i => i != null && i.itemName == "Pill bottle");
            MeshFilter from = pills != null && pills.spawnPrefab != null ? pills.spawnPrefab.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer fromR = from != null ? from.GetComponent<MeshRenderer>() : null;
            Transform model = it.spawnPrefab != null ? it.spawnPrefab.transform.Find("model") : null;
            MeshFilter to = model != null ? model.GetComponent<MeshFilter>() : null;
            if (from == null || from.sharedMesh == null || fromR == null || to == null)
            {
                Antidote.Unavailable = true;
                Plugin.Log.LogWarning("Antidote: the game's pill bottle model was not found, so the antidote is not offered.");
                return;
            }
            Antidote.Unavailable = false;
            to.sharedMesh = from.sharedMesh;
            model.GetComponent<MeshRenderer>().sharedMaterials = fromR.sharedMaterials;
            model.localScale = from.transform.localScale; model.localRotation = from.transform.localRotation;
            if (it.itemIcon == null) it.itemIcon = pills.itemIcon;
            it.grabSFX = pills.grabSFX; it.dropSFX = pills.dropSFX; it.pocketSFX = pills.pocketSFX; it.throwSFX = pills.throwSFX;
            Plugin.Log.LogInfo("Antidote: using the game's pill bottle model.");
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class AntidoteFillPatch
    {
        private static void Postfix(StartOfRound __instance) { try { AntidoteMaker.FillFromGame(__instance); } catch (Exception e) { Plugin.Log.LogWarning("Antidote: " + e.Message); } }
    }

    public class AntidoteItem : PhysicsProp
    {
        internal PlayerControllerB LastHolder;      // who had it in hand last (the host uses it when the item was dropped while the answer was on its way)
        public override void EquipItem() { base.EquipItem(); if (playerHeldBy != null) LastHolder = playerHeldBy; }

        public override void ItemActivate(bool used, bool buttonDown = true)
        {
            base.ItemActivate(used, buttonDown);
            if (!buttonDown || !IsOwner || playerHeldBy == null || playerHeldBy.isGrabbingObjectAnimation) return;
            PlayerControllerB me = playerHeldBy;
            string tip = null;
            if (!Antidote.Offered) tip = "The antidote is switched off in this game.";
            else if (!Cocoon.IsVenomed(me) || Cocoon.IsCocooned(me)) tip = "There is no venom in you. Keep it for when you are bitten.";
            if (tip != null)
            {
                try { HUDManager.Instance.DisplayTip("Antidote", tip, false, false, "HtDAntidoteNone"); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
                return;
            }
            Cocoon.AskAntidote(me, this);      // it is used up only when the host confirms the cure
        }
    }
}
