// Festive hats: five little hats (Christmas pudding, Santa hat, elf hat, reindeer antlers, snowman's top hat) that turn up as scrap in
// December. They are ordinary scrap items, registered with DawnLib and sold like any other. Drop one in the ship and the stowaway
// jumper takes it and wears it; given another it drops the old one beside its spot; when it leaves the ship it leaves its hat in its
// sitting area under the desk. A hat put away in the ship's cupboard is left alone.
// The hat it wears is still the real item, placed on its head every frame on every game (so saving, selling
// and syncing stay the game's own), made ungrabbable while it is worn.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal enum FestiveWhen { December, Always, Never }
    internal enum HatKind : byte { None, Pudding, Santa, Elf, Antlers, TopHat }

    // marks a hat item (on its prefab, so on every copy)
    internal class FestiveHatItem : MonoBehaviour { public HatKind Kind; }

    // ---------------------------------------------------------------- settings and registration
    internal static class FestiveHats
    {
        internal static ConfigEntry<FestiveWhen> When;
        internal static ConfigEntry<int> Rarity;
        internal static ConfigEntry<bool> Wear;
        internal static readonly Dictionary<HatKind, Item> Items = new Dictionary<HatKind, Item>();
        internal static bool Registered;

        internal static readonly HatKind[] All = { HatKind.Pudding, HatKind.Santa, HatKind.Elf, HatKind.Antlers, HatKind.TopHat };
        internal static string NameOf(HatKind k)
        {
            switch (k)
            {
                case HatKind.Pudding: return "Pudding hat";
                case HatKind.Santa: return "Santa hat";
                case HatKind.Elf: return "Elf hat";
                case HatKind.Antlers: return "Reindeer antlers";
                case HatKind.TopHat: return "Snowman's top hat";
            }
            return "Hat";
        }
        internal static string KeyOf(HatKind k)
        {
            switch (k)
            {
                case HatKind.Pudding: return "pudding_hat";
                case HatKind.Santa: return "santa_hat";
                case HatKind.Elf: return "elf_hat";
                case HatKind.Antlers: return "reindeer_antlers";
                case HatKind.TopHat: return "snowman_top_hat";
            }
            return "hat";
        }

        internal static ConfigEntry<int> SwapCooldown;

        internal static void Bind(ConfigFile c)
        {
            When = c.BindDoc("Festive", "FestiveHats", FestiveWhen.December,
                "When the five little festive hats (pudding, Santa, elf, reindeer antlers, snowman's top hat) can turn up as scrap: December = only in December (by the host's clock), Always, or Never. Needs DawnLib. Only the host's setting matters.");
            Rarity = c.BindDoc("Festive", "FestiveHatRarity", 8,
                new ConfigDescription("How often each festive hat turns up as scrap (the game's own scrap rarity; most scrap is between 5 and 100). Only the host's setting matters.", new AcceptableValueRange<int>(1, 100)));
            Wear = c.BindDoc("Festive", "StowawayWearsHats", true,
                "A jumping spider that has stowed away on the ship takes a festive hat dropped in the ship and wears it. Only the host's setting matters.");
            SwapCooldown = c.BindDoc("Festive", "HatSwapCooldown", 60,
                new ConfigDescription("Seconds a stowaway keeps the hat it just put on before it will swap it for another hat dropped in the ship. Only the host's setting matters.", new AcceptableValueRange<int>(0, 600)));
        }

        internal static bool InSeason()
        {
            FestiveWhen w = When != null ? When.Value : FestiveWhen.December;
            return w == FestiveWhen.Always || (w == FestiveWhen.December && DateTime.Now.Month == 12);
        }

        // Plugin.Awake: build the five items and hand them to DawnLib (only if it is installed)
        internal static void Register()
        {
            if (!PropAssets.Load()) return;     // no htd_props file next to the mod: no hats (logged)
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid)) { Plugin.Log.LogInfo("Festive hats: DawnLib is not installed, so there are no festive hats."); return; }
            try
            {
                foreach (HatKind k in All) Items[k] = HatItemMaker.Make(k);
                FestiveHatsDawn.Define();
                Registered = true;
                Plugin.Log.LogInfo("Festive hats: registered " + Items.Count + " hats with DawnLib.");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E008] Festive hats: could not register them: " + e); Problems.Report("the festive hats"); }
        }
    }

    // Only this class touches DawnLib's types, so the mod still loads without DawnLib (each method is only compiled when called;
    // NoInlining keeps a DawnLib call from being pulled into a method that runs without it).
    internal static class FestiveHatsDawn
    {
        private sealed class Season : Dawn.IWeighted
        {
            public int GetWeight() { return FestiveHats.InSeason() ? (FestiveHats.Rarity != null ? FestiveHats.Rarity.Value : 8) : 0; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Define()
        {
            foreach (var kv in FestiveHats.Items)
            {
                Dawn.DawnLib.RegisterNetworkPrefab(kv.Value.spawnPrefab);
                Dawn.DawnLib.DefineItem(Dawn.NamespacedKey<Dawn.DawnItemInfo>.From("hung_to_dry", FestiveHats.KeyOf(kv.Key)), kv.Value,
                    b => b.DefineScrap(s => s.SetWeights(w => w.SetGlobalWeight(new Season()))));
            }
        }
    }

    // ---------------------------------------------------------------- the items
    internal static class HatItemMaker
    {
        internal const float ItemScale = 0.9f;     // world size of one hat unit, lying about or held
        private static GameObject holder;

        internal static Item Make(HatKind k)
        {
            if (holder == null)
            {
                holder = new GameObject("HungToDry_HatPrefabs");
                holder.SetActive(false);                       // the prefabs live here, never started themselves
                UnityEngine.Object.DontDestroyOnLoad(holder);
                holder.hideFlags = HideFlags.HideAndDontSave;
            }
            string id = "HungToDry_" + FestiveHats.KeyOf(k);
            Item item = ScriptableObject.CreateInstance<Item>();
            item.name = id;
            item.toolTips = new string[0];                  // left null, LunarConfig throws on the item and cannot configure it
            item.itemName = FestiveHats.NameOf(k);
            item.isScrap = true;
            item.requiresBattery = false;                    // the game's default is true: it showed a battery meter and the charger took it
            item.minValue = 50; item.maxValue = 100;            // the game takes 40 %: 20 to 40 credits
            item.weight = 1.02f;                                 // 2 lb
            item.meshVariants = new Mesh[0]; item.materialVariants = new Material[0];   // the game reads .Length when it sets scrap values
            item.twoHanded = false;
            item.canBeGrabbedBeforeGameStart = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.isConductiveMetal = false;
            item.highestSalePercentage = 80;
            item.verticalOffset = HatModels.FloorOffset(k) * ItemScale;
            item.restingRotation = Vector3.zero;
            item.rotationOffset = new Vector3(0f, 0f, 0f);
            item.positionOffset = new Vector3(0f, 0.05f, 0.08f);
            // spawn spots: groups of the same names as the game's own (DawnLib swaps in the game's groups when they load)
            item.spawnPositionTypes = new List<ItemGroup>();
            foreach (string g in new[] { "GeneralItemClass", "SmallItems" })
            {
                ItemGroup ig = ScriptableObject.CreateInstance<ItemGroup>(); ig.name = g; ig.itemSpawnTypeName = g;
                item.spawnPositionTypes.Add(ig);
            }

            GameObject p = new GameObject(id);
            p.transform.SetParent(holder.transform, false);
            p.layer = LayerMask.NameToLayer("Props");
            p.tag = "PhysicsProp";
            NetworkObject no = p.AddComponent<NetworkObject>();
            no.AutoObjectParentSync = false;     // like the game's own items: lets a dropped hat be parented to the ship so it rides along when the ship takes off
            // Every game builds this prefab itself, so they must all give it the same network id or a spawned hat can't be matched up.
            // The id is an MD5 of a fixed name: the same on every game and every build. (GlobalObjectIdHash is internal in Netcode;
            // the csproj publicizes Netcode so it can be set directly.)
            uint hash = Hash("Militus.HungToDry." + id);
            no.GlobalObjectIdHash = hash;

            GameObject model = new GameObject("model");
            model.transform.SetParent(p.transform, false);
            model.transform.localScale = Vector3.one * ItemScale;
            model.layer = p.layer;
            Mesh mesh = HatModels.MeshFor(k);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = model.AddComponent<MeshRenderer>();

            BoxCollider box = p.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center * ItemScale; box.size = Vector3.Max(mesh.bounds.size * ItemScale, Vector3.one * 0.12f);
            p.AddComponent<AudioSource>().playOnAwake = false;

            PhysicsProp prop = p.AddComponent<PhysicsProp>();
            prop.itemProperties = item;
            prop.grabbable = true;
            prop.mainObjectRenderer = r;
            p.AddComponent<FestiveHatItem>().Kind = k;

            GameObject scan = new GameObject("ScanNode");
            scan.transform.SetParent(p.transform, false);
            scan.transform.localPosition = box.center;
            scan.layer = LayerMask.NameToLayer("ScanNode");
            BoxCollider sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.3f;
            ScanNodeProperties node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = item.itemName; node.subText = "Value: "; node.nodeType = 2; node.maxRange = 13; node.minRange = 1; node.requiresLineOfSight = true; node.creatureScanID = -1;

            item.spawnPrefab = p;
            return item;
        }

        internal static uint Hash(string s)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] b = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s));
                return BitConverter.ToUInt32(b, 0);
            }
        }

        // the game's own sounds and icon for scrap, once its items are loaded
        private static AudioClip silent;
        private static AudioClip Silent()
        {
            if (silent == null) { silent = AudioClip.Create("HungToDryHatSilence", 64, 1, 44100, false); silent.SetData(new float[64], 0); }
            return silent;
        }

        internal static void FillFromGame(StartOfRound s)
        {
            if (s == null || s.allItemsList == null) return;
            Item donor = null;
            foreach (Item i in s.allItemsList.itemsList)
                if (i != null && i.isScrap && i.itemIcon != null && i.dropSFX != null && (donor == null || i.itemName == "Rubber Ducky" || i.itemName == "Toy cube")) { donor = i; if (i.itemName == "Rubber Ducky") break; }
            if (donor == null) return;
            foreach (Item it in FestiveHats.Items.Values)
            {
                if (it.itemIcon == null) it.itemIcon = donor.itemIcon;
                // no sound when a hat is picked up, pocketed or dropped (user asked): a silent clip, not null, so nothing that plays it breaks
                it.grabSFX = Silent(); it.dropSFX = Silent(); it.pocketSFX = Silent();
                if (it.throwSFX == null) it.throwSFX = donor.throwSFX;
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class FestiveHatFillPatch
    {
        private static void Postfix(StartOfRound __instance) { try { HatItemMaker.FillFromGame(__instance); } catch (Exception e) { Plugin.Log.LogWarning("Festive hats: " + e.Message); } }
    }

    // every hat that appears gets its look (the materials need the game's own loaded first)
    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.Start))]
    internal static class FestiveHatStartPatch
    {
        private static void Postfix(GrabbableObject __instance)
        {
            FestiveHatItem tag = __instance.GetComponent<FestiveHatItem>();
            if (tag == null) return;
            MeshRenderer r = __instance.GetComponentInChildren<MeshRenderer>();
            Material m = HatModels.Solid();
            if (r != null && m != null) r.sharedMaterial = m;
        }
    }

    // ---------------------------------------------------------------- wearing
    internal static class HatWear
    {
        internal const string Name = "HungToDry.FestiveHatWear";
        internal static float WearSize = 1.4f;               // on the jumper, in its model units per hat unit

        private static bool failed;                          // an error stopped the wearing for this session

        private static GrabbableObject worn;                 // every game: the hat on its head
        private static ulong wornId;
        private static Material[] fade;                      // the worn hat's own fading copy
        private static bool fadeFailed;

        // host only
        private static float nextLook, nextSend, fetching;
        private static readonly HashSet<ulong> declined = new HashSet<ulong>();   // hats it has taken off: left alone until somebody picks them up
        internal static float Rest = 6f;                     // seconds between one hat and the next
        private static float restUntil;
        private static float swapUntil;                          // wearing a hat: no swapping before this (HatSwapCooldown)
        private static readonly Dictionary<ulong, float> stillSince = new Dictionary<ulong, float>();
        private static readonly Dictionary<ulong, Vector3> lastSeen = new Dictionary<ulong, Vector3>();

        // its sitting area
        private static Vector3 Spot() { return Stowaway.Ship.TransformPoint(Stowaway.Corner()); }

        // every game, right after the stowaway is drawn (and again after the hat's own LateUpdate)
        internal static void Tick()
        {
            if (failed) return;
            if (Stowaway.Ship == null) { if (worn != null || wornId != 0) { worn = null; wornId = 0; } return; }   // between games: nothing to wear it on (a stale hat would fail the host's tick)
            try
            {
                if (Net.IsHost) HostTick();
                Place();
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("Festive hats: wearing stopped (" + e.Message + ")"); Problems.Report("the festive hats"); }
        }

        internal static bool IsWorn(GrabbableObject g) { return g != null && g == worn; }

        // the name of the hat on its head ("" = none); the terminal's BOB page shows it
        internal static string WornName { get { HatKind k = KindOf(worn); return k == HatKind.None ? "" : FestiveHats.NameOf(k); } }

        // the worn hat on the jumper's head, showing as much as the jumper does
        internal static void Place()
        {
            if (worn == null) return;
            GameObject prop = Stowaway.Prop;
            SkinnedMeshRenderer skin = Stowaway.Skin;
            MeshRenderer r = worn.mainObjectRenderer as MeshRenderer;
            Transform body = null;
            if (prop != null) foreach (Transform k in prop.GetComponentsInChildren<Transform>(true)) if (k.name == "body") { body = k; break; }
            if (body == null || skin == null) { if (r != null) r.enabled = false; return; }   // not drawn right now (sneaking aboard, or in stealth)
            HatKind kind = KindOf(worn);
            Vector3 at; float tilt; HatModels.WornAt(kind, out at, out tilt);
            worn.transform.position = body.TransformPoint(at);
            worn.transform.rotation = body.rotation * Quaternion.Euler(-tilt, 0f, 0f);
            float parent = worn.transform.parent != null ? worn.transform.parent.lossyScale.x : 1f;
            worn.transform.localScale = Vector3.one * (body.lossyScale.x * WearSize / HatItemMaker.ItemScale / parent);
            if (r != null) Follow(r, skin);
        }

        private static HatKind KindOf(GrabbableObject g) { FestiveHatItem t = g != null ? g.GetComponent<FestiveHatItem>() : null; return t != null ? t.Kind : HatKind.None; }

        private static void Follow(MeshRenderer r, SkinnedMeshRenderer skin)
        {
            float shown;
            if (!skin.enabled) shown = 0f;
            else if (skin.sharedMesh != null && skin.sharedMesh.name.EndsWith("_dissolve") && skin.sharedMaterial != null && skin.sharedMaterial.HasProperty("_AlphaCutoff"))
                shown = 1f - skin.sharedMaterial.GetFloat("_AlphaCutoff");
            else shown = 1f;
            Material solid = HatModels.Solid();
            if (shown >= 0.995f || !MakeFade())
            {
                if (solid != null && r.sharedMaterial != solid) r.sharedMaterial = solid;
                r.enabled = shown > 0.01f;
                return;
            }
            if (r.sharedMaterial != fade[0]) r.sharedMaterials = fade;
            fade[0].SetFloat("_AlphaCutoff", Mathf.Clamp(1f - shown, 0f, 0.99f));
            r.enabled = shown > 0.01f;
        }

        private static bool MakeFade()
        {
            if (fade != null) return true;
            if (fadeFailed) return false;
            Material m = HatModels.Fade();
            if (m == null) { fadeFailed = true; return false; }
            fade = new[] { new Material(m) };
            return true;
        }

        // ---- host ----
        private static void HostTick()
        {
            string st = Stowaway.StateName;
            bool hidden = Stowaway.Hidden;
            // it is going (or gone): the hat stays in its sitting area
            if (worn != null && (st == "None" || st == "ToDoor" || st == "Leaving"))
            {
                Plugin.Dbg("Festive hats: the stowaway left its " + worn.itemProperties.itemName + " in its spot.");
                SetWorn(null, Spot(), false);
            }
            if (worn == null && wornId != 0) SetWorn(null, Spot(), false);      // its hat was taken away somehow (sold, destroyed)
            if (Time.time >= nextSend && wornId != 0) { nextSend = Time.time + 1f; Send(wornId, 0, Vector3.zero); }

            if (FestiveHats.Wear != null && !FestiveHats.Wear.Value) return;
            if (st != "Aboard" || hidden || Time.time < nextLook || Time.time < fetching || Time.time < restUntil) return;
            if (worn != null && Time.time < swapUntil) return;
            nextLook = Time.time + 0.5f;
            if (Stowaway.Prop == null) return;

            GrabbableObject best = null; float bd = 999f; Vector3 home = Spot();
            foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
            {
                if (g == null || g == worn || g.GetComponent<FestiveHatItem>() == null || g.NetworkObject == null || !g.NetworkObject.IsSpawned) continue;
                ulong id = g.NetworkObjectId;
                if (g.isHeld || g.isPocketed || g.isHeldByEnemy || !g.isInShipRoom || InCupboard(g)) { stillSince.Remove(id); if ((g.isHeld || g.isPocketed) && declined.Remove(id)) Plugin.Dbg("Festive hats: somebody picked up the " + g.itemProperties.itemName + ", so the stowaway may take it again."); continue; }
                Vector3 pos = g.transform.position, was;
                if (!lastSeen.TryGetValue(id, out was) || (was - pos).sqrMagnitude > 0.0025f) { lastSeen[id] = pos; stillSince[id] = Time.time; continue; }
                float since; if (!stillSince.TryGetValue(id, out since) || Time.time - since < 1.5f) continue;   // let it settle first
                if (declined.Contains(id)) continue;
                float d = Vector3.Distance(pos, home);
                if (d < bd) { bd = d; best = g; }
            }
            if (best == null) return;
            GrabbableObject take = best;
            bool going = Stowaway.Fetch(take.transform.position, () => { if (take != null && !take.isHeld && !take.isPocketed && !InCupboard(take)) SetWorn(take, take.transform.position, true); });
            if (going) { fetching = Time.time + 20f; Plugin.Dbg("Festive hats: the stowaway goes to fetch a " + take.itemProperties.itemName + " (" + bd.ToString("F1") + " m)."); }
        }

        // Put away in the ship's cupboard. The game parents a stored item to the cupboard, but loads it from a save as a loose
        // ship item on the same spot, so its place on the shelves counts too.
        private static bool InCupboard(GrabbableObject g)
        {
            AnimatedObjectTrigger door = StartOfRound.Instance.closetLeftDoor;
            NetworkObject cupboard = door != null ? door.GetComponentInParent<NetworkObject>() : null;
            if (cupboard == null) return false;
            if (g.transform.parent == cupboard.transform) return true;
            Vector3 at = g.transform.position;
            foreach (PlaceableObjectsSurface shelf in cupboard.GetComponentsInChildren<PlaceableObjectsSurface>())
                if (shelf.placeableBounds.enabled && Vector3.Distance(shelf.placeableBounds.ClosestPoint(at), at) < 0.15f) return true;
            return false;
        }

        // host: put this hat on (null = take the current one off), the old one going to 'dropAt'
        private static void SetWorn(GrabbableObject g, Vector3 dropAt, bool swap)
        {
            fetching = 0f;
            ulong old = wornId, now = g != null ? g.NetworkObjectId : 0UL;
            if (old == now) return;
            if (swap && old != 0) declined.Add(old);
            if (g != null)
            {
                restUntil = Time.time + Rest;
                swapUntil = Time.time + (FestiveHats.SwapCooldown != null ? FestiveHats.SwapCooldown.Value : 60);
                foreach (GrabbableObject o in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
                    if (o != null && o != g && o.GetComponent<FestiveHatItem>() != null && o.NetworkObject != null && o.NetworkObject.IsSpawned && !o.isHeld && !o.isPocketed && o.isInShipRoom) declined.Add(o.NetworkObjectId);
            }
            Apply(now, old, dropAt);
            Send(now, old, dropAt);
            if (g != null) Plugin.Dbg("Festive hats: the stowaway put on the " + g.itemProperties.itemName + (old != 0 ? " and took its old hat off" : "") + ".");
        }

        // every game
        private static void Apply(ulong now, ulong released, Vector3 dropAt)
        {
            if (released != 0)
            {
                GrabbableObject r = Net.Find<GrabbableObject>(released);
                if (r != null) Release(r, dropAt);
                if (worn != null && worn.NetworkObjectId == released) { worn = null; }
            }
            if (worn != null && worn.NetworkObjectId != now) { Release(worn, worn.transform.position); worn = null; }
            wornId = now;
            if (now != 0 && worn == null)
            {
                worn = Net.Find<GrabbableObject>(now);
                if (worn != null) { worn.grabbable = false; worn.EnablePhysics(false); ToShipFloor(worn, worn.transform.position); }
            }
        }

        private static void Release(GrabbableObject g, Vector3 at)
        {
            g.grabbable = true;
            g.EnablePhysics(true);
            ToShipFloor(g, at);
            g.transform.localScale = g.originalScale != Vector3.zero ? g.originalScale : Vector3.one;
            g.transform.rotation = Quaternion.Euler(g.itemProperties.restingRotation.x, g.transform.eulerAngles.y, g.itemProperties.restingRotation.z);
            MeshRenderer r = g.mainObjectRenderer as MeshRenderer;
            Material solid = HatModels.Solid();
            if (r != null) { if (solid != null) r.sharedMaterial = solid; r.enabled = true; }
            Vector3 start = at + Vector3.up * 0.25f;
            g.startFallingPosition = g.transform.parent != null ? g.transform.parent.InverseTransformPoint(start) : start;
            g.hasHitGround = false;
            g.FallToGround();
        }

        // like the game's own drop: a hat let go inside the ship is parented to the ship, so it moves with it
        internal static void ToShipFloor(GrabbableObject g, Vector3 at)
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || s.elevatorTransform == null || s.shipBounds == null || !s.shipBounds.bounds.Contains(at)) return;
            if (g.transform.parent != s.elevatorTransform) g.transform.SetParent(s.elevatorTransform, true);
            g.isInElevator = true;
            g.isInShipRoom = s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(at);
        }

        private static void Send(ulong now, ulong released, Vector3 dropAt)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;
                using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(now); w.WriteValueSafe(released); w.WriteValueSafe(dropAt);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Festive hats: message failed: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
                ulong now, released; Vector3 dropAt;
                reader.ReadValueSafe(out now); reader.ReadValueSafe(out released); reader.ReadValueSafe(out dropAt);
                if (failed) return;
                if (now == wornId && released == 0) { if (worn == null && now != 0) Apply(now, 0, dropAt); return; }
                Apply(now, released, dropAt);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Festive hats: message read failed: " + e.Message); }
        }

        internal static void Reset() { worn = null; wornId = 0; declined.Clear(); restUntil = 0f; swapUntil = 0f; stillSince.Clear(); lastSeen.Clear(); fetching = 0f; }

        // the host's save: a worn hat is saved lying in its sitting area, not floating at head height
        internal static Vector3? SaveMoveOut()
        {
            if (worn == null || !Net.IsHost) return null;
            Vector3 was = worn.transform.position;
            RaycastHit h; Vector3 floor = Spot();
            // 268437760: the mask the game's own items fall to the floor with (GrabbableObject's drop ray): layers 8, 11 and 28.
            if (Physics.Raycast(floor + Vector3.up * 0.3f, Vector3.down, out h, 2f, 268437760, QueryTriggerInteraction.Ignore)) floor = h.point;
            worn.transform.position = floor + Vector3.up * worn.itemProperties.verticalOffset;
            return was;
        }
        internal static void SaveMoveBack(Vector3? was) { if (was.HasValue && worn != null) worn.transform.position = was.Value; }

        internal static string Report()
        {
            return "worn=" + (worn != null ? worn.itemProperties.itemName + " at " + worn.transform.position.ToString("F2") : "none") + " id=" + wornId + " declined=" + declined.Count + " failed=" + failed + " season=" + FestiveHats.InSeason() + " registered=" + FestiveHats.Registered;
        }
    }

    [HarmonyPatch(typeof(Stowaway), nameof(Stowaway.Draw))]
    internal static class HatWearDrawPatch { private static void Postfix() { HatWear.Tick(); } }

    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.LateUpdate))]
    internal static class HatWearLatePatch { private static void Postfix(GrabbableObject __instance) { if (HatWear.IsWorn(__instance)) HatWear.Place(); } }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Start))]
    internal static class HatWearResetPatch { private static void Postfix() { HatWear.Reset(); } }

    [HarmonyPatch(typeof(GameNetworkManager), nameof(GameNetworkManager.SaveItemsInShip))]
    internal static class HatWearSavePatch
    {
        private static void Prefix(out Vector3? __state) { __state = null; try { __state = HatWear.SaveMoveOut(); } catch (Exception swallowed) { CaughtLog.Once(swallowed); } }
        private static void Postfix(Vector3? __state) { HatWear.SaveMoveBack(__state); }
    }

    // ---------------------------------------------------------------- the models
    // The hats, the fetch toy fly and the locust are meshes in the htd_props AssetBundle (PropAssets.cs), built in Unity from the shapes
    // the mod used to make in code (hat units: base at the origin, +y up, +z the wearer's front, about 0.13 across the bottom). One
    // palette picture colours all of them (every triangle's UVs sit inside the square of its colour).
    internal static class HatModels
    {
        // where each hat sits on the jumper's 'body' bone (model units) and how far it tips forward (degrees)
        internal static void WornAt(HatKind k, out Vector3 at, out float tilt)
        {
            at = new Vector3(0f, 0.35f, 0.14f); tilt = -8f;
            if (k == HatKind.Antlers) { at = new Vector3(0f, 0.36f, 0.10f); tilt = -4f; }
            else if (k == HatKind.TopHat) { at = new Vector3(0f, 0.36f, 0.12f); tilt = -6f; }
        }
        // how far below its own origin the lowest part reaches (hat units), so it rests on the floor
        internal static float FloorOffset(HatKind k) { return k == HatKind.TopHat || k == HatKind.Antlers ? 0.02f : 0.03f; }

        internal static Mesh MeshFor(HatKind k) { return PropAssets.Mesh("hat_" + (int)k); }
        // not a hat: the fetch toy (FetchToy.cs), a plush fly. Metres, +z its head, about 0.24 long.
        internal static Mesh ToyFly() { return PropAssets.Mesh("toyfly"); }
        // not a hat: the locust the jumper holds in its mouth (JumpingSpiderLocusts.cs). Metres, +z its head, about 0.26 long.
        internal static Mesh Locust() { return PropAssets.Mesh("locust"); }

        // not a hat: the spider plushies (Plushie.cs). Their meshes and colour palette are in the htd_plush AssetBundle (PlushAssets in
        // Plushie.cs), built in Unity from the shapes the mod used to make in code. In the jumper's model units (the item scales them down
        // to the stowaway's den size), +z the head, feet at y = 0.03; the front right leg is up, waving. The old Bob plush's palps are not in its
        // mesh: each is two stuffed cream segments (also in the bundle) that the plush hangs on a little spring chain (PlushPalps in Plushie.cs).
        // Their joints, in model units, for the left (-1) or right (+1) side: where it joins the head, the middle, the tip.
        internal static Vector3[] PlushPalpJoints(float s)
        {
            Vector3 p0 = new Vector3(s * 0.20f, 0.72f, 0.30f), p1 = new Vector3(s * 0.25f, 0.70f, 0.55f), p2 = new Vector3(s * 0.22f, 0.64f, 0.80f);
            return new[] { p0, 0.25f * p0 + 0.5f * p1 + 0.25f * p2, p2 };
        }

        // ---- materials (shared by every hat: one palette picture) ----
        private static Material solid, fadeMat; private static bool solidFailed, fadeFailed;
        internal static Material Solid()
        {
            if (solid != null || solidFailed) return solid;
            try
            {
                Material template = null;
                foreach (SandSpiderAI x in Resources.FindObjectsOfTypeAll<SandSpiderAI>()) if (x != null && x.spiderNormalMesh != null && x.spiderNormalMesh.sharedMaterial != null) { template = x.spiderNormalMesh.sharedMaterial; break; }
                if (template == null) return null;   // not loaded yet: try again later
                Material m = new Material(template) { name = "HungToDry_festive_hats" };
                foreach (string tex in new[] { "_NormalMap", "_MaskMap", "_EmissiveColorMap", "_DetailMap" })
                    if (m.HasProperty(tex)) m.SetTexture(tex, null);
                foreach (string key in new[] { "_MASKMAP", "_NORMALMAP", "_NORMALMAP_TANGENT_SPACE", "_EMISSIVE_COLOR_MAP", "_DETAIL_MAP" }) m.DisableKeyword(key);
                Texture2D pal = PropAssets.Texture("props_palette");
                if (pal != null)
                    foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                        if (m.HasProperty(tex)) { m.SetTexture(tex, pal); m.SetTextureScale(tex, Vector2.one); m.SetTextureOffset(tex, Vector2.zero); }
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                SpiderFadePatch.NoGlow(m);
                solid = m;
            }
            catch (Exception e) { solidFailed = true; Plugin.Log.LogWarning("Festive hats: no material (" + e.Message + ")"); }
            return solid;
        }

        // the Barber's dissolve material (as the jumper's cloak uses) with the palette speckled
        internal static Material Fade()
        {
            if (fadeMat != null || fadeFailed) return fadeMat;
            try
            {
                Material donor = SpiderFadePatch.FindDissolveDonor();
                if (donor == null) { fadeFailed = true; return null; }
                Texture2D speck = PropAssets.Texture("props_speckle");
                if (speck == null) { fadeFailed = true; return null; }
                fadeMat = SpiderFadePatch.DissolveFrom(donor, "HungToDry_festive_hats (dissolve)", speck, SpiderFadePatch.FlatMask("HungToDry_festive_hats_flatmask"), 0.3f);
            }
            catch (Exception e) { fadeFailed = true; Plugin.Log.LogWarning("Festive hats: cannot fade (" + e.Message + ")"); }
            return fadeMat;
        }
    }
}
