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
            When = c.Bind("Festive", "FestiveHats", FestiveWhen.December,
                "When the five little festive hats (pudding, Santa, elf, reindeer antlers, snowman's top hat) can turn up as scrap: December = only in December (by the host's clock), Always, or Never. Needs DawnLib. Only the host's setting matters.");
            Rarity = c.Bind("Festive", "FestiveHatRarity", 8,
                new ConfigDescription("How often each festive hat turns up as scrap (the game's own scrap rarity; most scrap is between 5 and 100). Only the host's setting matters.", new AcceptableValueRange<int>(1, 100)));
            Wear = c.Bind("Festive", "StowawayWearsHats", true,
                "A jumping spider that has stowed away on the ship takes a festive hat dropped in the ship and wears it. Only the host's setting matters.");
            SwapCooldown = c.Bind("Festive", "HatSwapCooldown", 60,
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
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid)) { Plugin.Log.LogInfo("Festive hats: DawnLib is not installed, so there are no festive hats."); return; }
            try
            {
                foreach (HatKind k in All) Items[k] = HatItemMaker.Make(k);
                FestiveHatsDawn.Define();
                Registered = true;
                Plugin.Log.LogInfo("Festive hats: registered " + Items.Count + " hats with DawnLib.");
            }
            catch (Exception e) { Plugin.Log.LogError("Festive hats: could not register them: " + e); }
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
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("Festive hats: wearing stopped (" + e.Message + ")"); }
        }

        internal static bool IsWorn(GrabbableObject g) { return g != null && g == worn; }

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
        private static void Prefix(out Vector3? __state) { __state = null; try { __state = HatWear.SaveMoveOut(); } catch (Exception) { } }
        private static void Postfix(Vector3? __state) { HatWear.SaveMoveBack(__state); }
    }

    // ---------------------------------------------------------------- the models
    // The shape numbers here (sizes, offsets, angles) are hand-set to look right in game.
    internal static class HatModels
    {
        private const int Brown = 0, Currant = 1, White = 2, Holly = 3, Berry = 4, BandRed = 5, SantaRed = 6, ElfGreen = 7, Gold = 8, Antler = 9, Black = 10, Headband = 11, Teal = 12, Navy = 13, FaceRed = 14, Russet = 15, Amber = 16, Pale = 17, Chitin = 18, MarkOrange = 19, BlueGrey = 20, Cream = 21, Olive = 22, Tan = 23, Silver = 24, ChitinBrown = 25, Colours = 26;
        private static readonly Color[] Palette = {
            new Color(0.40f, 0.20f, 0.07f), new Color(0.22f, 0.10f, 0.04f), new Color(0.95f, 0.95f, 0.93f), new Color(0.04f, 0.36f, 0.12f),
            new Color(0.80f, 0.04f, 0.05f), new Color(0.72f, 0.05f, 0.06f), new Color(0.62f, 0.04f, 0.05f), new Color(0.10f, 0.45f, 0.12f),
            new Color(0.85f, 0.65f, 0.15f), new Color(0.45f, 0.30f, 0.16f), new Color(0.05f, 0.05f, 0.06f), new Color(0.35f, 0.08f, 0.06f), new Color(0.06f, 0.42f, 0.52f),
            new Color(0.112f, 0.152f, 0.260f), new Color(0.896f, 0.260f, 0.070f), new Color(0.449f, 0.253f, 0.133f), new Color(0.634f, 0.417f, 0.190f),
            new Color(0.832f, 0.735f, 0.556f), new Color(0.143f, 0.123f, 0.112f), new Color(0.810f, 0.449f, 0.172f), new Color(0.349f, 0.437f, 0.584f), new Color(0.906f, 0.748f, 0.437f),
            new Color(0.293f, 0.260f, 0.160f), new Color(0.584f, 0.473f, 0.349f), new Color(0.896f, 0.916f, 0.955f), new Color(0.3035f, 0.2209f, 0.1601f) };
        private const int Cells = 16;

        // where each hat sits on the jumper's 'body' bone (model units) and how far it tips forward (degrees)
        internal static void WornAt(HatKind k, out Vector3 at, out float tilt)
        {
            at = new Vector3(0f, 0.35f, 0.14f); tilt = -8f;
            if (k == HatKind.Antlers) { at = new Vector3(0f, 0.36f, 0.10f); tilt = -4f; }
            else if (k == HatKind.TopHat) { at = new Vector3(0f, 0.36f, 0.12f); tilt = -6f; }
        }
        // how far below its own origin the lowest part reaches (hat units), so it rests on the floor
        internal static float FloorOffset(HatKind k) { return k == HatKind.TopHat || k == HatKind.Antlers ? 0.02f : 0.03f; }

        private static readonly Dictionary<HatKind, Mesh> meshes = new Dictionary<HatKind, Mesh>();
        internal static Mesh MeshFor(HatKind k)
        {
            Mesh m; if (meshes.TryGetValue(k, out m) && m != null) return m;
            var b = new Builder();
            switch (k)
            {
                case HatKind.Pudding: Pudding(b); break;
                case HatKind.Santa: Santa(b); break;
                case HatKind.Elf: Elf(b); break;
                case HatKind.Antlers: Antlers(b); break;
                case HatKind.TopHat: TopHat(b); break;
            }
            m = b.Done("HungToDry_hat_" + k);
            meshes[k] = m;
            return m;
        }

        // not a hat: the fetch toy (FetchToy.cs), a plush fly. Metres, +z its head, about 0.24 long.
        internal static Mesh ToyFly()
        {
            var b = new Builder();
            b.Sphere(Black, new Vector3(0f, 0f, -0.035f), 0.06f, 10, 14);       // abdomen
            b.Sphere(Antler, new Vector3(0f, 0.008f, 0.035f), 0.042f, 9, 12);   // furry middle
            b.Sphere(Black, new Vector3(0f, 0.01f, 0.085f), 0.033f, 8, 12);     // head
            foreach (float s in new[] { -1f, 1f })
            {
                b.Sphere(Berry, new Vector3(s * 0.022f, 0.022f, 0.105f), 0.019f, 7, 10);
                // a rounded wing, swept back from the middle
                Vector3 root = new Vector3(s * 0.012f, 0.047f, 0.03f), mid = new Vector3(s * 0.066f, 0.066f, -0.02f);
                Vector3 along = new Vector3(s * 0.062f, 0.022f, -0.058f), across = new Vector3(s * 0.022f, 0f, 0.024f);
                Vector3 up = new Vector3(-s * 0.25f, 1f, 0f).normalized;
                const int rim = 14;
                for (int k = 0; k < rim; k++)
                {
                    float a0 = 2f * Mathf.PI * k / rim, a1 = 2f * Mathf.PI * (k + 1) / rim;
                    b.TwoSided(White, mid, mid + along * Mathf.Cos(a0) + across * Mathf.Sin(a0), mid + along * Mathf.Cos(a1) + across * Mathf.Sin(a1), up);
                }
                b.Tube(White, t => Vector3.Lerp(root, mid - along * 0.8f, t), t => 0.004f, 2, 6, true);
                for (int leg = 0; leg < 3; leg++)
                {
                    Vector3 from = new Vector3(s * 0.025f, -0.025f, 0.05f - leg * 0.04f), to = new Vector3(s * 0.075f, -0.058f, 0.065f - leg * 0.06f);
                    b.Tube(Black, t => Vector3.Lerp(from, to, t), t => 0.006f, 3, 6, true);
                }
            }
            return b.Done("HungToDry_toyfly");
        }

        // not a hat: the spider plushies (Plushie.cs): Bob's own shape (body, chelicerae, eyes and leg joints from jumper_parts.txt),
        // stuffed and sewn: seams stitched with pale thread. Two colourings: the regal Bob (black, teal fangs, white marks) and the
        // old Bob (red face, russet legs with amber and pale bands, navy fangs, orange marks). In the jumper's model units (the item
        // scales it down to the stowaway's den size), +z its head, feet at y = 0.03. Its front right leg is up, waving.
        // the old Bob plush's palps are not in its mesh: each is two stuffed cream segments that the plush hangs on a little spring chain
        // (PlushPalps in Plushie.cs). Their joints, in model units, for the left (-1) or right (+1) side: where it joins the head, the middle, the tip.
        internal static Vector3[] PlushPalpJoints(float s)
        {
            Vector3 p0 = new Vector3(s * 0.20f, 0.72f, 0.30f), p1 = new Vector3(s * 0.25f, 0.70f, 0.55f), p2 = new Vector3(s * 0.22f, 0.64f, 0.80f);
            return new[] { p0, 0.25f * p0 + 0.5f * p1 + 0.25f * p2, p2 };
        }
        private static float PlushPalpRadius(float t) { return Mathf.Lerp(0.075f, 0.105f, Mathf.Sin(t * 2.2f) * 0.8f + t * 0.2f); }
        private static readonly Mesh[] palpSeg = new Mesh[2];
        // one segment, straight along +z from its own origin: the upper one (0) or the lower one with the fluffy silver tip (1)
        internal static Mesh PlushPalpSegment(int which)
        {
            if (palpSeg[which] != null) return palpSeg[which];
            Vector3[] j = PlushPalpJoints(1f);
            float len = (which == 0 ? j[1] - j[0] : j[2] - j[1]).magnitude, t0 = which * 0.5f;
            var b = new Builder();
            Func<float, float> R = t => PlushPalpRadius(t0 + 0.5f * t);
            b.Sphere(Cream, Vector3.zero, R(0f), 4, 10);                                      // a round joint at the start, so a bent pair has no gap
            b.Tube(Cream, t => new Vector3(0f, 0f, len * t), R, 5, 10, which == 0);
            for (float t = 0.15f; t < 0.85f; t += 0.3f)                                       // stitches along the top
                b.Tube(Tan, u => new Vector3(0f, R(t) + 0.004f, len * (t + 0.12f * u)), u => 0.014f, 2, 4, false);
            if (which == 1) b.Ellipsoid(Silver, new Vector3(0f, 0.005f, len + 0.035f), new Vector3(0.105f, 0.105f, 0.095f), 6, 10);
            return palpSeg[which] = b.Done("HungToDry_plush_palp" + which);
        }
        private static int PlushMap(char c)
        {
            switch (c)
            {
                case 'r': return FaceRed;
                case 'u': return Russet;
                case 'c': return Cream;
                case 't': return Tan;
                case 'o': return Olive;
                case 'm': return MarkOrange;
                case 'b': return ChitinBrown;
                case 'a': return Amber;
                case 'p': return Pale;
                default: return Chitin;
            }
        }
        internal static Mesh PlushBob(bool old)
        {
            var b = new Builder();
            int body = old ? Chitin : Black, mark = old ? MarkOrange : White, fang = old ? Navy : Teal, tip = old ? Chitin : Black;
            int leg = old ? Russet : Black, band = old ? Pale : White, thread = old ? Cream : White;
            // body: a broad flat-topped head and chest, a long abdomen, spots on its back
            Vector3 head = new Vector3(0f, 0.86f, 0.06f), abd = new Vector3(0f, 0.70f, -0.42f);
            Vector3 headR = new Vector3(0.31f, 0.25f, 0.30f), abdR = new Vector3(0.34f, 0.31f, 0.50f);
            // the old Bob's carapace and abdomen are painted from the live model (PlushieMaps: its colour on every patch); the regal one is plain
            if (old) { b.EllipsoidMap(PlushieMaps.Body, PlushMap, head, headR, PlushieMaps.Lat, PlushieMaps.Lon); b.EllipsoidMap(PlushieMaps.Abdomen, PlushMap, abd, abdR, PlushieMaps.Lat, PlushieMaps.Lon); }
            else { b.Ellipsoid(body, head, headR, 10, 16); b.Ellipsoid(body, abd, abdR, 10, 16); }
            if (!old)
                foreach (float sz in new[] { -0.3f, -0.55f, -0.78f })
                {
                    float yy = abd.y + abdR.y * Mathf.Sqrt(Mathf.Max(0f, 1f - ((sz - abd.z) / abdR.z) * ((sz - abd.z) / abdR.z)));
                    float w = 0.16f - (sz < -0.5f ? 0.04f : 0f);
                    b.Ellipsoid(mark, new Vector3(0f, yy - 0.01f, sz), new Vector3(w, 0.05f, 0.07f), 4, 8);
                }
            foreach (float s in new[] { -1f, 1f })
            {
                // eyes: dark and glossy, the big pair in front, three smaller pairs up and back, a spark in each big one
                b.Ellipsoid(Black, head + new Vector3(s * 0.12f, 0.05f, 0.255f), new Vector3(0.115f, 0.115f, 0.10f), 7, 10);
                b.Sphere(White, head + new Vector3(s * 0.095f, 0.095f, 0.345f), 0.022f, 4, 6);
                b.Sphere(Black, head + new Vector3(s * 0.27f, 0.13f, 0.17f), 0.052f, 5, 7);
                b.Sphere(Black, head + new Vector3(s * 0.22f, 0.20f, -0.02f), 0.04f, 5, 7);
                b.Sphere(Black, head + new Vector3(s * 0.26f, 0.14f, -0.14f), 0.04f, 5, 7);
                // chelicerae: two plates under the eyes with dark fang tips; pedipalps
                b.Ellipsoid(fang, new Vector3(s * 0.095f, 0.74f, 0.37f), new Vector3(0.095f, 0.16f, 0.075f), 6, 10);
                b.Sphere(tip, new Vector3(s * 0.095f, 0.57f, 0.38f), 0.03f, 4, 6);
                if (!old) b.Ellipsoid(Black, new Vector3(s * 0.23f, 0.72f, 0.40f), new Vector3(0.06f, 0.07f, 0.09f), 5, 8);   // the old Bob's palps are PlushPalpSegment, not in this mesh
            }
            if (old)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    // the old Bob's big front eyes: larger, with a big and a small glint, and a little eye between them
                    b.Ellipsoid(Black, head + new Vector3(s * 0.125f, 0.055f, 0.29f), new Vector3(0.145f, 0.145f, 0.11f), 8, 12);
                    b.Sphere(White, head + new Vector3(s * 0.10f, 0.115f, 0.395f), 0.036f, 4, 6);
                    b.Sphere(White, head + new Vector3(s * 0.155f, 0.02f, 0.40f), 0.017f, 4, 6);
                    b.Sphere(Black, head + new Vector3(s * 0.04f, 0.08f, 0.36f), 0.032f, 4, 6);
                }
            }
            Action<Vector3, Vector3> Dash = (p, q) => b.Tube(thread, t => Vector3.Lerp(p, q, t), t => 0.02f, 2, 4, false);
            // the seam down the middle of the back and of the head (dashes on the surface)
            Action<Vector3, Vector3, float, float> TopSeam = (c, r, z0, z1) =>
            {
                Func<float, Vector3> P = zz => new Vector3(0f, c.y + r.y * 1.02f * Mathf.Sqrt(Mathf.Max(0.02f, 1f - ((zz - c.z) / r.z) * ((zz - c.z) / r.z))), zz);
                for (float z = z0; z < z1 - 0.1f; z += 0.13f) Dash(P(z), P(z + 0.075f));
            };
            TopSeam(abd, abdR, abd.z - abdR.z * 0.92f, abd.z + abdR.z * 0.9f);
            TopSeam(head, headR, head.z - headR.z * 0.85f, head.z + headR.z * 0.6f);
            // a ring seam where the head meets the abdomen
            Func<float, Vector3> Ring = an => new Vector3(Mathf.Cos(an) * abdR.x * 0.93f, abd.y + Mathf.Sin(an) * abdR.y * 0.93f, abd.z + abdR.z * 0.36f);
            for (int k = 0; k < 18; k++)
            {
                float a0 = 2f * Mathf.PI * k / 18f;
                Dash(Ring(a0), Ring(a0 + 0.16f));
            }
            // legs (the four pairs' joints from jumper_parts.txt): thick stuffed tubes root -> knee -> foot, pale bands, a seam along the top
            float[][] legs =
            {
                new[] { 0.26f, 0.7045f, 0.22f,   0.44140f, 0.9555f, 0.51907f,   0.42660f, 0.03f, 0.88267f },
                new[] { 0.30f, 0.6945f, 0.07f,   0.68680f, 0.8655f, 0.21817f,   0.84220f, 0.03f, 0.43633f },
                new[] { 0.29f, 0.6945f, -0.09f,  0.65200f, 0.8655f, -0.32362f,  0.82220f, 0.03f, -0.65086f },
                new[] { 0.23f, 0.7045f, -0.23f,  0.49280f, 0.9455f, -0.60634f,  0.58900f, 0.03f, -1.12447f },
            };
            for (int i = 0; i < 4; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    float[] l = legs[i];
                    Vector3 root = new Vector3(s * l[0], l[1], l[2]), knee = new Vector3(s * l[3], l[4], l[5]), foot = new Vector3(s * l[6], l[7], l[8]);
                    if (i == 0 && s > 0f) { knee = new Vector3(0.52f, 1.12f, 0.50f); foot = new Vector3(0.40f, 1.34f, 0.90f); }     // the wave
                    Func<float, Vector3> Path = t => (1f - t) * (1f - t) * root + 2f * (1f - t) * t * knee + t * t * foot;
                    Func<float, float> Rad = t => Mathf.Lerp(0.085f, 0.06f, t);
                    if (old)   // the live one: amber upper leg (femur), russet below the knee
                    {
                        b.Tube(Amber, t => Path(0.5f * t), t => Rad(0.5f * t), 4, 8, false);
                        b.Tube(Russet, t => Path(0.5f + 0.5f * t), t => Rad(0.5f + 0.5f * t), 4, 8, true);
                    }
                    else b.Tube(leg, Path, Rad, 8, 8, true);
                    float bandAt = old ? 0.74f : 0.62f;
                    b.Tube(band, t => Path(bandAt + 0.1f * t), t => Rad(bandAt + 0.1f * t) * 1.13f, 2, 8, false);                  // the pale band
                    if (old) b.Tube(Pale, t => Path(0.14f + 0.07f * t), t => Rad(0.14f + 0.07f * t) * 1.1f, 2, 8, false);               // and a thin pale ring on the upper leg
                    if (old) b.Tube(BlueGrey, t => Path(0.90f + 0.10f * t), t => Rad(0.90f + 0.10f * t) * 1.08f, 2, 8, true);       // blue-grey feet
                    for (float t = 0.12f; t < 0.58f; t += 0.14f)
                    {
                        Vector3 p0 = Path(t) + Vector3.up * Rad(t) * 1.02f, p1 = Path(t + 0.07f) + Vector3.up * Rad(t + 0.07f) * 1.02f;
                        Dash(p0, p1);
                    }
                }
            return b.Done(old ? "HungToDry_plushie_old" : "HungToDry_plushie");
        }

        // not a hat: the locust the jumper holds in its mouth (JumpingSpiderLocusts.cs). Metres, +z its head, about 0.26 long.
        private static Mesh locustMesh;
        internal static Mesh Locust()
        {
            if (locustMesh != null) return locustMesh;
            var b = new Builder();
            Action<int, Vector3, Vector3, float, float> Limb = (colour, from, to, r0, r1) => b.Tube(colour, t => Vector3.Lerp(from, to, t), t => Mathf.Lerp(r0, r1, t), 3, 6, true);
            b.Tube(ElfGreen, t => new Vector3(0f, 0f, Mathf.Lerp(-0.10f, 0.06f, t)), t => 0.008f + 0.022f * Mathf.Sin(Mathf.PI * (0.15f + 0.75f * t)), 10, 10, true);
            b.Sphere(ElfGreen, new Vector3(0f, 0.008f, 0.082f), 0.026f, 7, 10);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Sphere(Black, new Vector3(s * 0.02f, 0.018f, 0.092f), 0.009f, 5, 8);
                Limb(Antler, new Vector3(s * 0.01f, 0.025f, 0.10f), new Vector3(s * 0.045f, 0.075f, 0.15f), 0.003f, 0.0015f);      // feelers
                // a folded wing along its back
                b.TwoSided(Antler, new Vector3(s * 0.006f, 0.032f, 0.045f), new Vector3(s * 0.04f, 0.02f, -0.05f), new Vector3(s * 0.008f, 0.03f, -0.135f), new Vector3(s * 0.3f, 1f, 0f).normalized);
                // the big jumping legs, knees up, and two small pairs
                Vector3 knee = new Vector3(s * 0.065f, 0.055f, -0.075f);
                Limb(Holly, new Vector3(s * 0.02f, 0f, -0.01f), knee, 0.01f, 0.005f);
                Limb(Holly, knee, new Vector3(s * 0.07f, -0.04f, -0.13f), 0.004f, 0.003f);
                Limb(Holly, new Vector3(s * 0.018f, -0.012f, 0.045f), new Vector3(s * 0.055f, -0.045f, 0.075f), 0.004f, 0.0025f);
                Limb(Holly, new Vector3(s * 0.018f, -0.014f, 0.02f), new Vector3(s * 0.065f, -0.048f, 0.02f), 0.004f, 0.0025f);
            }
            locustMesh = b.Done("HungToDry_locust");
            return locustMesh;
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
                    try { if (m.HasProperty(tex)) m.SetTexture(tex, null); } catch (Exception) { }
                foreach (string key in new[] { "_MASKMAP", "_NORMALMAP", "_NORMALMAP_TANGENT_SPACE", "_EMISSIVE_COLOR_MAP", "_DETAIL_MAP" }) m.DisableKeyword(key);
                Texture2D pal = new Texture2D(Colours, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HungToDry_festive_hats_palette" };
                for (int i = 0; i < Colours; i++) pal.SetPixel(i, 0, Palette[i]); pal.Apply(false, false);
                foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                    try { if (m.HasProperty(tex)) { m.SetTexture(tex, pal); m.SetTextureScale(tex, Vector2.one); m.SetTextureOffset(tex, Vector2.zero); } } catch (Exception) { }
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
                Texture2D speck = new Texture2D(Colours * Cells, Cells, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HungToDry_festive_hats_speckle" };
                System.Random noise = new System.Random(2512);   // a fixed seed: the same speckle pattern on every game, every time
                for (int y = 0; y < Cells; y++)
                    for (int x = 0; x < Colours * Cells; x++) { Color c = Palette[x / Cells]; c.a = (float)noise.NextDouble(); speck.SetPixel(x, y, c); }
                speck.Apply(false, false);
                fadeMat = SpiderFadePatch.DissolveFrom(donor, "HungToDry_festive_hats (dissolve)", speck, SpiderFadePatch.FlatMask("HungToDry_festive_hats_flatmask"), 0.3f);
            }
            catch (Exception e) { fadeFailed = true; Plugin.Log.LogWarning("Festive hats: cannot fade (" + e.Message + ")"); }
            return fadeMat;
        }

        // ---- mesh building: every triangle one colour (its UVs are random spots inside that colour's square), faces turned to their normals
        private sealed class Builder
        {
            private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); private readonly List<Vector2> uv = new List<Vector2>(); private readonly List<int> tri = new List<int>();
            private readonly System.Random rng = new System.Random(1225);   // a fixed seed: the same hats on every game, every time
            internal double Roll() { return rng.NextDouble(); }

            internal void Tri(int colour, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0f) { Vector3 t = b; b = c; c = t; t = nb; nb = nc; nc = t; }
                Add(colour, a, na); Add(colour, b, nb); Add(colour, c, nc);
            }
            private void Add(int colour, Vector3 p, Vector3 nn)
            {
                tri.Add(v.Count); v.Add(p); n.Add(nn.normalized);
                uv.Add(new Vector2((colour + 0.15f + 0.7f * (float)rng.NextDouble()) / Colours, 0.15f + 0.7f * (float)rng.NextDouble()));
            }
            internal void Quad(int colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
            { Tri(colour, a, b, c, na, nb, nc); Tri(colour, b, d, c, nb, nd, nc); }
            internal void TwoSided(int colour, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            { Tri(colour, a, b, c, normal, normal, normal); Tri(colour, a, c, b, -normal, -normal, -normal); }

            internal void Sphere(int colour, Vector3 at, float r, int lat = 7, int lon = 12)
            {
                for (int i = 0; i < lat; i++)
                    for (int k = 0; k < lon; k++)
                    {
                        Vector3 a = S(i, k, lat, lon), b = S(i, k + 1, lat, lon), c = S(i + 1, k, lat, lon), d = S(i + 1, k + 1, lat, lon);
                        Quad(colour, at + a * r, at + b * r, at + c * r, at + d * r, a, b, c, d);
                    }
            }
            // a sphere stretched by r on each axis (plush bodies)
            internal void Ellipsoid(int colour, Vector3 at, Vector3 r, int lat = 8, int lon = 14)
            {
                EllipsoidPatches(patch => colour, at, r, lat, lon);
            }
            // the same, each patch coloured from a lat x lon grid of letters (row 0 at the top, column = longitude)
            internal void EllipsoidMap(string map, Func<char, int> colourOf, Vector3 at, Vector3 r, int lat, int lon)
            {
                EllipsoidPatches(patch => colourOf(map[patch]), at, r, lat, lon);
            }
            // colourOfPatch gets the patch's index, row * lon + column
            private void EllipsoidPatches(Func<int, int> colourOfPatch, Vector3 at, Vector3 r, int lat, int lon)
            {
                Vector3 inv = new Vector3(1f / r.x, 1f / r.y, 1f / r.z);
                for (int i = 0; i < lat; i++)
                    for (int k = 0; k < lon; k++)
                    {
                        Vector3 a = S(i, k, lat, lon), b = S(i, k + 1, lat, lon), c = S(i + 1, k, lat, lon), d = S(i + 1, k + 1, lat, lon);
                        Quad(colourOfPatch(i * lon + k), at + Vector3.Scale(a, r), at + Vector3.Scale(b, r), at + Vector3.Scale(c, r), at + Vector3.Scale(d, r),
                            Vector3.Scale(a, inv), Vector3.Scale(b, inv), Vector3.Scale(c, inv), Vector3.Scale(d, inv));
                    }
            }
            private static Vector3 S(int i, int k, int lat, int lon)
            {
                float t = Mathf.PI * i / lat, p = 2f * Mathf.PI * k / lon;
                return new Vector3(Mathf.Sin(t) * Mathf.Cos(p), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(p));
            }

            // a ring lying flat at height y
            internal void Torus(int colour, float y, float R, float r, float squashY = 1f, int around = 28, int tube = 9)
            {
                for (int i = 0; i < around; i++)
                    for (int j = 0; j < tube; j++)
                    {
                        float a0 = 2f * Mathf.PI * i / around, a1 = 2f * Mathf.PI * (i + 1) / around, b0 = 2f * Mathf.PI * j / tube, b1 = 2f * Mathf.PI * (j + 1) / tube;
                        Quad(colour, TP(a0, b0, y, R, r, squashY), TP(a1, b0, y, R, r, squashY), TP(a0, b1, y, R, r, squashY), TP(a1, b1, y, R, r, squashY),
                             TN(a0, b0), TN(a1, b0), TN(a0, b1), TN(a1, b1));
                    }
            }
            private static Vector3 TP(float a, float b, float y, float R, float r, float sq) { return new Vector3(Mathf.Cos(a) * (R + r * Mathf.Cos(b)), y + r * sq * Mathf.Sin(b), Mathf.Sin(a) * (R + r * Mathf.Cos(b))); }
            private static Vector3 TN(float a, float b) { return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)); }

            // a surface of revolution round the y axis; profile = (radius, height) going round the outside counterclockwise
            internal void Lathe(int colour, Vector2[] profile, int sides = 28)
            {
                for (int s = 0; s + 1 < profile.Length; s++)
                {
                    Vector2 p0 = profile[s], p1 = profile[s + 1], d = p1 - p0;
                    Vector2 out2 = new Vector2(d.y, -d.x).normalized;          // outward in the (radius, height) plane
                    for (int k = 0; k < sides; k++)
                    {
                        float a0 = 2f * Mathf.PI * k / sides, a1 = 2f * Mathf.PI * (k + 1) / sides;
                        Vector3 r0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), r1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                        Vector3 n0 = r0 * out2.x + Vector3.up * out2.y, n1 = r1 * out2.x + Vector3.up * out2.y;
                        Quad(colour, r0 * p0.x + Vector3.up * p0.y, r1 * p0.x + Vector3.up * p0.y, r0 * p1.x + Vector3.up * p1.y, r1 * p1.x + Vector3.up * p1.y, n0, n1, n0, n1);
                    }
                }
            }

            // a tube along a path, its radius changing, the far end rounded off
            internal void Tube(int colour, Func<float, Vector3> path, Func<float, float> radius, int rings = 12, int sides = 12, bool roundEnd = true)
            {
                Vector3 prevSide = Vector3.right;
                var ringP = new Vector3[rings + 1, sides + 1]; var ringN = new Vector3[rings + 1, sides + 1];
                for (int i = 0; i <= rings; i++)
                {
                    float t = (float)i / rings;
                    Vector3 c = path(t), tan = (path(Mathf.Min(1f, t + 0.01f)) - path(Mathf.Max(0f, t - 0.01f))).normalized;
                    Vector3 side = prevSide - Vector3.Dot(prevSide, tan) * tan;
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.forward);
                    side.Normalize(); prevSide = side;
                    Vector3 up2 = Vector3.Cross(side, tan).normalized;
                    float rad = radius(t);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = 2f * Mathf.PI * k / sides;
                        Vector3 dir = side * Mathf.Cos(a) + up2 * Mathf.Sin(a);
                        ringP[i, k] = c + dir * rad; ringN[i, k] = dir;
                    }
                }
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < sides; k++)
                        Quad(colour, ringP[i, k], ringP[i, k + 1], ringP[i + 1, k], ringP[i + 1, k + 1], ringN[i, k], ringN[i, k + 1], ringN[i + 1, k], ringN[i + 1, k + 1]);
                if (roundEnd) Sphere(colour, path(1f), radius(1f), 4, sides);
            }

            // holly: leaves round a centre in the plane across 'normal' (t1, t2 span it), sloping 'slope' toward -normal, berries in the middle
            internal void HollySprig(Vector3 centre, Vector3 normal, Vector3 t1, Vector3 t2, float size, float[] dirs, float slope, int berries)
            {
                foreach (float dir in dirs)
                {
                    Vector3 along = (t1 * Mathf.Cos(dir) + t2 * Mathf.Sin(dir) - normal * slope).normalized, across = Vector3.Cross(along, normal).normalized;
                    Vector3 up = Vector3.Cross(across, along).normalized;
                    float L = size, W = size * 0.37f;
                    Vector3[] edge = {
                        centre, centre + along * L * 0.25f + across * W * 0.8f, centre + along * L * 0.45f + across * W * 0.55f, centre + along * L * 0.65f + across * W, centre + along * L * 0.82f + across * W * 0.45f,
                        centre + along * L,
                        centre + along * L * 0.82f - across * W * 0.45f, centre + along * L * 0.65f - across * W, centre + along * L * 0.45f - across * W * 0.55f, centre + along * L * 0.25f - across * W * 0.8f };
                    Vector3 mid = centre + along * L * 0.5f + up * size * 0.08f;
                    for (int j = 0; j < edge.Length; j++) TwoSided(Holly, mid, edge[j], edge[(j + 1) % edge.Length], up);
                }
                float br = size * 0.25f;
                for (int i = 0; i < berries; i++)
                {
                    float a = 2f * Mathf.PI * i / berries + 0.5f;
                    Sphere(Berry, centre + normal * br * 0.9f + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * br * 0.9f, br, 5, 8);
                }
            }

            internal Mesh Done(string name)
            {
                Mesh m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        // ---- the five hats (hat units; base at the origin, +y up, +z the wearer's front; about 0.13 across the bottom)

        // a pudding hat: a brown dome with white icing running down in drips, a red band round the bottom, holly and berries on top
        private static void Pudding(Builder b)
        {
            const float R = 0.10f, squash = 1.05f; Vector3 lift = new Vector3(0f, R * 0.22f, 0f);
            Func<float, float, float, Vector3> Dome = (th, ph, rr) => lift + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * rr, Mathf.Cos(th) * rr * squash, Mathf.Sin(th) * Mathf.Sin(ph) * rr);
            Func<float, float, Vector3> DomeN = (th, ph) => new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th) / squash, Mathf.Sin(th) * Mathf.Sin(ph)).normalized;
            Func<float, float> Edge = ph => 0.78f + 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(6f * ph + 0.4f)), 2f) + 0.08f * Mathf.Cos(3f * ph + 1.1f);
            const int lat = 12, lon = 28; const float bottom = 1.62f;
            for (int i = 0; i < lat; i++)
                for (int k = 0; k < lon; k++)
                {
                    float t0 = bottom * i / lat, t1 = bottom * (i + 1) / lat, p0 = 2f * Mathf.PI * k / lon, p1 = 2f * Mathf.PI * (k + 1) / lon;
                    b.Tri(b.Roll() < 0.05 ? Currant : Brown, Dome(t0, p0, R), Dome(t0, p1, R), Dome(t1, p0, R), DomeN(t0, p0), DomeN(t0, p1), DomeN(t1, p0));
                    b.Tri(b.Roll() < 0.05 ? Currant : Brown, Dome(t0, p1, R), Dome(t1, p1, R), Dome(t1, p0, R), DomeN(t0, p1), DomeN(t1, p1), DomeN(t1, p0));
                }
            const int clat = 10, clon = 40; float CR = R * 1.06f;
            for (int k = 0; k < clon; k++)
            {
                float p0 = 2f * Mathf.PI * k / clon, p1 = 2f * Mathf.PI * (k + 1) / clon, e0 = Edge(p0), e1 = Edge(p1);
                for (int i = 0; i < clat; i++)
                {
                    float a0 = e0 * i / clat, a1 = e0 * (i + 1) / clat, b0 = e1 * i / clat, b1 = e1 * (i + 1) / clat;
                    b.Tri(White, Dome(a0, p0, CR), Dome(b0, p1, CR), Dome(a1, p0, CR), DomeN(a0, p0), DomeN(b0, p1), DomeN(a1, p0));
                    b.Tri(White, Dome(b0, p1, CR), Dome(b1, p1, CR), Dome(a1, p0, CR), DomeN(b0, p1), DomeN(b1, p1), DomeN(a1, p0));
                }
                // the icing's rim, folded in to the pudding so it has some thickness
                Vector3 o0 = Dome(e0, p0, CR), o1 = Dome(e1, p1, CR), i0 = Dome(e0, p0, R * 0.99f), i1 = Dome(e1, p1, R * 0.99f);
                Vector3 down0 = -DomeN(e0 + 1.4f, p0), down1 = -DomeN(e1 + 1.4f, p1);
                b.TwoSided(White, o0, o1, i0, down0); b.TwoSided(White, o1, i1, i0, down1);
            }
            b.Torus(BandRed, R * 0.12f, R, R * 0.26f, 1.1f, 32, 10);
            Vector3 top = lift + new Vector3(0f, CR * squash, 0f);
            b.HollySprig(top, Vector3.up, Vector3.right, Vector3.forward, R * 0.75f, new[] { 0.3f, 2.5f, 4.5f }, 0.35f, 3);
        }

        // a Santa hat: a red cone flopping backward on a white fur band, a white bobble at the tip
        private static void Santa(Builder b)
        {
            Vector3 p0 = new Vector3(0f, 0.02f, 0f), p1 = new Vector3(0f, 0.27f, 0.02f), p2 = new Vector3(0f, 0.23f, -0.15f);
            b.Tube(SantaRed, t => (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2, t => Mathf.Lerp(0.115f, 0.014f, t), 14, 16, false);
            b.Torus(White, 0.02f, 0.115f, 0.035f, 1f, 28, 9);
            b.Sphere(White, p2, 0.042f, 7, 12);
        }

        // an elf hat: a tall green cone curling forward with a gold bell, a red band with a green zigzag cuff
        private static void Elf(Builder b)
        {
            Vector3 p0 = new Vector3(0f, 0.02f, 0f), p1 = new Vector3(0f, 0.36f, -0.03f), p2 = new Vector3(0f, 0.33f, 0.13f);
            b.Tube(ElfGreen, t => (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2, t => Mathf.Lerp(0.11f, 0.01f, t), 16, 14, true);
            b.Torus(BandRed, 0.03f, 0.11f, 0.025f, 1f, 28, 8);
            const int points = 10;
            for (int i = 0; i < points; i++)
            {
                float a0 = 2f * Mathf.PI * i / points, a1 = 2f * Mathf.PI * (i + 1) / points, am = (a0 + a1) * 0.5f;
                Vector3 r0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), r1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)), rm = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                b.TwoSided(ElfGreen, r0 * 0.13f + Vector3.up * 0.035f, r1 * 0.13f + Vector3.up * 0.035f, rm * 0.165f - Vector3.up * 0.01f, (rm + Vector3.down * 0.4f).normalized);
            }
            b.Sphere(Gold, p2 + new Vector3(0f, -0.02f, 0.01f), 0.026f, 6, 10);
        }

        // reindeer antlers on a dark red headband
        private static void Antlers(Builder b)
        {
            b.Torus(Headband, 0.01f, 0.10f, 0.02f, 1f, 28, 8);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p0 = new Vector3(s * 0.095f, 0.01f, 0f), p1 = new Vector3(s * 0.14f, 0.19f, 0.01f), p2 = new Vector3(s * 0.22f, 0.27f, -0.05f);
                Func<float, Vector3> beam = t => (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
                b.Tube(Antler, beam, t => Mathf.Lerp(0.02f, 0.009f, t), 12, 9, true);
                Vector3 f0 = beam(0.45f), f1 = f0 + new Vector3(s * 0.01f, 0.08f, 0.06f);
                b.Tube(Antler, t => Vector3.Lerp(f0, f1, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.01f), t => Mathf.Lerp(0.013f, 0.007f, t), 6, 8, true);
                Vector3 g0 = beam(0.72f), g1 = g0 + new Vector3(s * -0.02f, 0.08f, 0.03f);
                b.Tube(Antler, t => Vector3.Lerp(g0, g1, t), t => Mathf.Lerp(0.011f, 0.006f, t), 6, 8, true);
            }
        }

        // a snowman's top hat: black, a red band, a sprig of holly on the front
        private static void TopHat(Builder b)
        {
            b.Lathe(Black, new[] { new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.175f, 0.012f), new Vector2(0.095f, 0.015f), new Vector2(0.09f, 0.20f), new Vector2(0f, 0.20f) }, 30);
            b.Lathe(BandRed, new[] { new Vector2(0.0975f, 0.02f), new Vector2(0.0955f, 0.06f) }, 30);
            b.HollySprig(new Vector3(0f, 0.04f, 0.098f), Vector3.forward, Vector3.right, Vector3.up, 0.05f, new[] { 0.5f, 2.6f }, 0.2f, 2);
        }
    }
}
