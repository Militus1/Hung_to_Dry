// The fetch toy: a plush fly from the ship's store. Throw it (the grenade's throw, about 12 m) and the named jumping spider brings it
// back to whoever threw it, with the same walking, mouth carrying and syncing as its scrap fetching (JumpingSpiderFetch.cs).
// The throw itself is the game's own (PlayerControllerB.DiscardHeldObject), so every game sees it without messages of our own.
// The item is built in code, like the festive hats, and registered with DawnLib.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class FetchToy
    {
        internal const string ItemName = "Fetch toy";
        internal const float ThrowRange = 12f;
        internal const float ThrownOver = 2.5f;     // moved further than this on leaving a hand = thrown, not just dropped

        internal static ConfigEntry<bool> ForSale;
        internal static ConfigEntry<int> Price;

        internal static Item Item;
        // host: toys that were thrown and not picked up since
        internal static readonly List<FetchToyItem> Thrown = new List<FetchToyItem>();

        internal static void Bind(ConfigFile c)
        {
            ForSale = c.BindDoc("Fetch toy", "FetchToy", true,
                "Sell a throwable fetch toy (a plush fly) in the ship's store. The named jumping spider brings a thrown one back to whoever threw it. Needs DawnLib. The toy is always loaded, so every game has the same item list and saved ships keep their toys; this setting only decides whether it is sold. The host's setting decides for everyone.");
            Price = c.BindDoc("Fetch toy", "FetchToyPrice", 20,
                new ConfigDescription("What the fetch toy costs in the store. Only the host's setting matters.", new AcceptableValueRange<int>(0, 500)));
        }

        // Plugin.Awake
        internal static void Register()
        {
            // Always registered (not only when it is for sale), so every game has the same item list and toys already on a ship load
            // whatever this setting says. The setting only decides whether the store sells it (FetchToyDawn.SaleRule).
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid) || !PropAssets.Load()) return;     // (no DawnLib or no htd_props file: no toy)
            try
            {
                Item = FetchToyMaker.Make();
                FetchToyDawn.Define(Item);
                Plugin.Log.LogInfo("Fetch toy: registered with DawnLib.");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E005] Fetch toy: could not register it: " + e); Problems.Report("the fetch toy"); }
        }
    }

    // only this class touches DawnLib's types (see FestiveHatsDawn)
    internal static class FetchToyDawn
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Define(Item item)
        {
            TerminalNode info = ScriptableObject.CreateInstance<TerminalNode>();
            info.name = "HungToDry_FetchToyInfo";
            info.displayText = "A plush fly. Throw it and your jumping spider may bring it back.\n\n";
            info.clearPreviousText = true;
            info.maxCharactersToType = 25;

            Dawn.DawnLib.RegisterNetworkPrefab(item.spawnPrefab);
            Dawn.DawnLib.DefineItem(Dawn.NamespacedKey<Dawn.DawnItemInfo>.From("hung_to_dry", "fetch_toy"), item,
                b => b.DefineShop(s => s.OverrideCost(new PriceNow()).SetPurchasePredicate(new SaleRule()).OverrideInfoNode(info)));
        }

        // read each time the terminal asks, so a joiner sees the host's price and the host's on/off
        private sealed class PriceNow : Dawn.IProvider<int> { public int Provide() { return FetchToy.Price.Value; } }
        private sealed class SaleRule : Dawn.ITerminalPurchasePredicate
        {
            public Dawn.TerminalPurchaseResult CanPurchase() { return FetchToy.ForSale.Value ? (Dawn.TerminalPurchaseResult)Dawn.TerminalPurchaseResult.Success() : Dawn.TerminalPurchaseResult.Hidden(); }
        }
    }

    internal static class FetchToyMaker
    {
        private static GameObject holder;

        internal static Item Make()
        {
            holder = new GameObject("HungToDry_FetchToyPrefab");
            holder.SetActive(false);                       // the prefab lives here, never started itself
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.hideFlags = HideFlags.HideAndDontSave;

            const string id = "HungToDry_fetch_toy";
            Item item = ScriptableObject.CreateInstance<Item>();
            item.name = id;
            item.itemName = FetchToy.ItemName;
            item.isScrap = false;
            item.creditsWorth = FetchToy.Price.Value;
            item.weight = 1.01f;                                 // 1 lb
            item.meshVariants = new Mesh[0]; item.materialVariants = new Material[0];
            item.canBeGrabbedBeforeGameStart = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.syncUseFunction = false;                        // the throw is synced by the game's own drop
            item.requiresBattery = false;                        // the game's default is true: the toy then went flat after 15 s
            item.verticalOffset = 0.06f;
            item.restingRotation = Vector3.zero;
            item.rotationOffset = Vector3.zero;
            item.positionOffset = new Vector3(0f, 0.08f, 0.08f);
            item.toolTips = new[] { "Throw : [RMB]" };     // the game shows this as [LMB] on a mouse, [R-Trigger] on a controller
            item.spawnPositionTypes = new List<ItemGroup>();

            GameObject p = new GameObject(id);
            p.transform.SetParent(holder.transform, false);
            p.layer = LayerMask.NameToLayer("Props");
            p.tag = "PhysicsProp";
            NetworkObject no = p.AddComponent<NetworkObject>();
            no.AutoObjectParentSync = false;
            no.GlobalObjectIdHash = HatItemMaker.Hash("Militus.HungToDry." + id);     // the same in every game

            GameObject model = new GameObject("model");
            model.transform.SetParent(p.transform, false);
            model.layer = p.layer;
            Mesh mesh = HatModels.ToyFly();
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = model.AddComponent<MeshRenderer>();

            BoxCollider box = p.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center; box.size = mesh.bounds.size;
            p.AddComponent<AudioSource>().playOnAwake = false;

            FetchToyItem toy = p.AddComponent<FetchToyItem>();
            toy.itemProperties = item;
            toy.grabbable = true;
            toy.mainObjectRenderer = r;

            GameObject scan = new GameObject("ScanNode");
            scan.transform.SetParent(p.transform, false);
            scan.transform.localPosition = box.center;
            scan.layer = LayerMask.NameToLayer("ScanNode");
            BoxCollider sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.3f;
            ScanNodeProperties node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = item.itemName; node.subText = ""; node.nodeType = 0; node.maxRange = 13; node.minRange = 1; node.requiresLineOfSight = true; node.creatureScanID = -1;

            item.spawnPrefab = p;
            return item;
        }

        // the game's own icon and sounds, once its items are loaded
        internal static void FillFromGame(StartOfRound s)
        {
            Item it = FetchToy.Item;
            if (it == null || s == null || s.allItemsList == null) return;
            Item donor = s.allItemsList.itemsList.Find(i => i != null && i.itemName == "Rubber Ducky");
            if (donor == null) return;
            if (it.itemIcon == null) it.itemIcon = donor.itemIcon;
            it.grabSFX = donor.grabSFX; it.dropSFX = donor.dropSFX; it.pocketSFX = donor.pocketSFX; it.throwSFX = donor.throwSFX;
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class FetchToyFillPatch
    {
        private static void Postfix(StartOfRound __instance) { try { FetchToyMaker.FillFromGame(__instance); } catch (Exception e) { Plugin.Log.LogWarning("Fetch toy: " + e.Message); } }
    }

    public class FetchToyItem : PhysicsProp
    {
        internal PlayerControllerB thrownBy;      // whoever last threw it (null once it is picked up, or if it was only dropped)
        private PlayerControllerB holder;
        private bool inHand, settle;

        public override void Start()
        {
            base.Start();
            Material m = HatModels.Solid();
            if (mainObjectRenderer != null && m != null) mainObjectRenderer.sharedMaterial = m;
        }

        public override void ItemActivate(bool used, bool buttonDown = true)
        {
            base.ItemActivate(used, buttonDown);
            if (buttonDown) Throw();             // the use button (left mouse, a controller's trigger), as the grenade has it
        }

        private void Throw()
        {
            if (IsOwner && playerHeldBy != null && !playerHeldBy.isGrabbingObjectAnimation) playerHeldBy.DiscardHeldObject(true, null, ThrowDestination());
        }

        // StunGrenadeItem.GetGrenadeThrowDestination, with the toy's range
        private Vector3 ThrowDestination()
        {
            const int Mask = 268437761;
            Transform cam = playerHeldBy.gameplayCamera.transform;
            Ray ray = new Ray(cam.position, cam.forward);
            RaycastHit hit;
            float reach = Physics.Raycast(ray, out hit, FetchToy.ThrowRange, Mask, QueryTriggerInteraction.Ignore) ? hit.distance - 0.05f : FetchToy.ThrowRange;
            Vector3 at = ray.GetPoint(reach);
            ray = new Ray(at, Vector3.down);
            return Physics.Raycast(ray, out hit, 30f, Mask, QueryTriggerInteraction.Ignore) ? hit.point + Vector3.up * 0.05f : ray.GetPoint(30f);
        }

        private float FlightLength()
        {
            Vector3 d = targetFloorPosition - startFallingPosition;
            d.y = 0f;
            return d.magnitude;
        }

        // a thrown toy flies in an arc; a dropped one falls like anything else
        public override void FallWithCurve()
        {
            float far = FlightLength();
            if (far <= FetchToy.ThrownOver) { base.FallWithCurve(); return; }
            float t = Mathf.Clamp01(fallTime);
            transform.localPosition = Vector3.Lerp(startFallingPosition, targetFloorPosition, t) + Vector3.up * (4f * t * (1f - t) * Mathf.Min(far * 0.15f, 1.6f));
            transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);
            fallTime += Time.deltaTime / (0.25f + far / 16f);
        }

        public override void Update()
        {
            base.Update();
            if (isHeld)
            {
                if (playerHeldBy != null) holder = playerHeldBy;
                inHand = true; settle = false;
                if (thrownBy != null) { thrownBy = null; FetchToy.Thrown.Remove(this); }
            }
            else if (inHand)
            {
                inHand = false; settle = true;
                float far = FlightLength();
                if (far > FetchToy.ThrownOver && !isHeldByEnemy && Net.IsHost && holder != null)
                {
                    thrownBy = holder;
                    SpiderHabits.Add(holder, SpiderHabits.Fetch, SpiderSchool.Rate(holder));
                    if (!FetchToy.Thrown.Contains(this)) FetchToy.Thrown.Add(this);
                    Plugin.Dbg("Fetch toy: " + holder.playerUsername + " threw it " + far.ToString("0.0") + " m.");
                }
            }
            else if (settle && reachedFloorTarget) { settle = false; Settle(); }   // not fallTime: that passes 1 a frame before it is on its spot
        }

        // The game marks a thrown thing with where the thrower stood (in the ship or not). Put right where it actually came down,
        // so that a toy thrown out of the ship doesn't leave with it. Every game does this.
        private void Settle()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s == null || isHeldByEnemy || parentObject != null || s.shipBounds == null || s.shipInnerRoomBounds == null) return;
            Vector3 at = transform.position;
            bool inShip = s.shipBounds.bounds.Contains(at);
            if (inShip == isInElevator) return;
            transform.SetParent(inShip ? s.elevatorTransform : s.propsContainer, true);
            EnemyAI.SetItemInElevatorNonPlayer(s.shipInnerRoomBounds.bounds.Contains(at), inShip, this);
            startFallingPosition = targetFloorPosition = transform.localPosition;
        }

        public override void OnDestroy()
        {
            FetchToy.Thrown.Remove(this);
            base.OnDestroy();
        }
    }
}
