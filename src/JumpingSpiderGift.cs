// Giving prey to the spider. A snare flea, tulip snake or manticoil the crew kills leaves a small body that can be carried (our own item;
// if SellBodiesFixed is installed its bodies are used instead for the kinds it has switched on, so there is never two per kill). Holding one, E on the stowaway puts it
// down: the spider pounces on it, picks it up in its front legs and pedipalps, eats it, and bobs happily (longer for its favourite). It counts like a pet toward who
// its favourite is. A spider that is not hungry never eats it: it wraps it in silk, stashes it by its spot and eats it once it is hungry. The host decides; the pounce, meal and bobbing are an ordinary stowaway way
// (JumpingSpiderStowaway.cs), so every game draws them.
using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderGift
    {
        internal const string Name = "HungToDry.JumpingSpiderGift";
        private const string SellBodiesGuid = "Entity378.sellbodies";
        private const float BodyAfter = 3f;          // seconds after the kill (the death animation plays first)

        internal static ConfigEntry<bool> On, BringCatches;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "PreyBodies", true,
                "Once the crew has a stowaway jumping spider, the snare fleas, tulip snakes and manticoils they kill leave a small body that can be carried (worth nothing). Hold one and press E on the spider aboard the ship to give it to them: they pounce on it, pick it up and eat it, and it counts toward who their favourite is. If they are not hungry they wrap it in silk and store it by their spot for later instead. With SellBodiesFixed installed, its bodies are used instead, so its settings decide what they sell for; a kind switched off there leaves this mod's worthless body. Only the host's setting matters.");
            BringCatches = c.BindDoc("Jumping", "JumpingSpiderBringsCatches", true,
                "Now and then the named jumping spider keeps a catch instead of eating it on the spot: it carries it home to save for later, or leaves it at its favourite's feet. Needs PreyBodies, and does nothing with SellBodiesFixed installed. Only the host's setting matters.");
        }

        // host: the crew's spider's appetite, kept while it is aboard and while it is out (0 = full, 100 = starving; -1 = not known yet)
        private static float appetite = -1f;
        private static float Appetite { get { if (appetite < 0f) appetite = 60f; return appetite; } }
        internal static bool Full { get { return Plugin.JumpingSpiderHunger.Value && Appetite < JumpingSpiderAI.HungryAt; } }
        internal static void ForgetAppetite() { appetite = -1f; }
        internal static void GoingOut(JumpingSpiderAI spider) { spider.Appetite = Appetite; }

        // host, every frame: out, the creature's own appetite is the one; aboard, it grows at the same rate
        internal static void AppetiteTick()
        {
            JumpingSpiderAI roamer = SpiderPet.Roamer;
            if (roamer != null) { if (roamer.Appetite >= 0f) appetite = roamer.Appetite; }
            else appetite = Mathf.Min(100f, Appetite + Time.deltaTime * Plugin.JumpingSpiderHungerPerMinute.Value / 60f);
        }
        private static readonly HashSet<EnemyAI> spared = new HashSet<EnemyAI>();   // host: our own spider's catches leave no body
        private static readonly HashSet<EnemyAI> dead = new HashSet<EnemyAI>();
        private static readonly Dictionary<string, Item> items = new Dictionary<string, Item>();
        private static IDictionary<string, Item> sellBodies;

        // the three the spider eats, by the game's enemy name
        private static readonly string[] Kinds = { "Centipede", "Tulip Snake", "Manticoil" };
        private static string Called(string kind)
        {
            switch (kind)
            {
                case "Centipede": return "snare flea";
                case "Tulip Snake": return "tulip snake";
                default: return "manticoil";
            }
        }
        private static float WeightOf(string kind)
        {
            switch (kind)
            {
                case "Centipede": return 1.33f;
                case "Manticoil": return 1.11f;
                default: return 1.07f;
            }
        }

        internal static void OurCatch(EnemyAI e) { if (e != null) spared.Add(e); }
        internal static void NewMoon() { spared.Clear(); dead.Clear(); }

        // ---- the named spider's own kept catches (JumpingSpiderCatch.cs) ----
        internal static bool OwnBody(GrabbableObject g) { return g != null && g.GetComponent<PreyBody>() != null; }

        // not with SellBodiesFixed: it leaves a priced body of its own on a kill, and there must never be two
        internal static bool CanKeep(EnemyAI e)
        {
            return e != null && e.enemyType != null && items.ContainsKey(e.enemyType.enemyName) && On != null && On.Value && BringCatches.Value
                && Plugin.JumpingSpiderStowaway.Value && !BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(SellBodiesGuid);
        }

        // host: the body of its own catch, in place of the corpse (null if it could not be made)
        internal static GrabbableObject CatchBody(EnemyAI e, Vector3 at)
        {
            Item item;
            if (e == null || e.enemyType == null || !items.TryGetValue(e.enemyType.enemyName, out item)) return null;
            try { return Leave(e, item, at); }
            catch (Exception x) { Plugin.Log.LogWarning("[HTD-CATCH] no body was made (" + x.Message + ")"); return null; }
        }

        private static GrabbableObject Leave(EnemyAI e, Item item, Vector3 at)
        {
            StartOfRound s = StartOfRound.Instance;
            bool aboard = s.shipBounds != null && s.shipBounds.bounds.Contains(at);
            Transform under = aboard ? s.elevatorTransform : RoundManager.Instance.spawnedScrapContainer;
            if (under == null) under = s.propsContainer;
            GameObject g = UnityEngine.Object.Instantiate(item.spawnPrefab, at, Quaternion.Euler(0f, e.transform.eulerAngles.y, 0f), under);
            g.GetComponent<NetworkObject>().Spawn();
            if (e.NetworkObject != null && e.NetworkObject.IsSpawned) e.NetworkObject.Despawn();   // the body replaces the corpse
            return g.GetComponent<GrabbableObject>();
        }

        // ---- the items (every game; only called when LethalLib is loaded) ----
        internal static void Register()
        {
            foreach (string kind in Kinds)
            {
                string id = "HungToDryPrey_" + kind.Replace(" ", "");
                GameObject p = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(id);
                p.layer = LayerMask.NameToLayer("Props");
                p.tag = "PhysicsProp";
                p.GetComponent<NetworkObject>().AutoObjectParentSync = false;   // as the game's own items: it can ride with the ship

                Item item = ScriptableObject.CreateInstance<Item>();
                item.name = id;
                item.toolTips = new string[0];                  // left null, LunarConfig throws on the item and cannot configure it
                item.itemName = "Dead " + Called(kind);
                item.isScrap = false;                                           // worth nothing: it is the spider's food
                item.requiresBattery = false;                    // the game's default is true: it showed a battery meter and the charger took it
                item.weight = WeightOf(kind);
                item.canBeGrabbedBeforeGameStart = true;
                item.itemSpawnsOnGround = true;
                item.allowDroppingAheadOfPlayer = true;
                item.verticalOffset = 0.02f;
                item.restingRotation = Vector3.zero;
                item.positionOffset = new Vector3(0f, 0.05f, 0.08f);
                item.meshVariants = new Mesh[0]; item.materialVariants = new Material[0];
                item.spawnPositionTypes = new List<ItemGroup>();
                item.spawnPrefab = p;

                GameObject model = new GameObject("model");
                model.transform.SetParent(p.transform, false);
                model.layer = p.layer;
                model.AddComponent<MeshFilter>();
                MeshRenderer r = model.AddComponent<MeshRenderer>();

                BoxCollider box = p.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.12f, 0f); box.size = new Vector3(0.45f, 0.24f, 0.45f);
                p.AddComponent<AudioSource>().playOnAwake = false;

                PhysicsProp prop = p.AddComponent<PhysicsProp>();
                prop.itemProperties = item; prop.grabbable = true; prop.mainObjectRenderer = r;
                p.AddComponent<PreyBody>().Kind = kind;

                GameObject scan = new GameObject("ScanNode");
                scan.transform.SetParent(p.transform, false);
                scan.transform.localPosition = box.center;
                scan.layer = LayerMask.NameToLayer("ScanNode");
                BoxCollider sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.3f;
                ScanNodeProperties node = scan.AddComponent<ScanNodeProperties>();
                node.headerText = item.itemName; node.subText = ""; node.nodeType = 0; node.maxRange = 13; node.minRange = 1; node.requiresLineOfSight = true; node.creatureScanID = -1;

                LethalLib.Modules.Items.RegisterItem(item);
                items[kind] = item;
            }
        }

        // the icon is borrowed from the game's own scrap, once it is loaded; the sounds are our own soft thud (the game's scrap clatters)
        internal static void FillFromGame(StartOfRound s)
        {
            if (s == null || s.allItemsList == null) return;
            Item donor = s.allItemsList.itemsList.Find(i => i != null && i.isScrap && i.itemIcon != null && i.dropSFX != null);
            if (donor == null) return;
            AudioClip soft = SoftThud();
            foreach (Item it in items.Values)
            {
                it.itemIcon = donor.itemIcon;
                it.grabSFX = soft; it.dropSFX = soft; it.pocketSFX = soft; it.throwSFX = soft;
            }
        }

        // a small dead thing landing: a dull low bump with a little muffled noise, gone in a fifth of a second
        private static AudioClip thud;
        private static AudioClip SoftThud()
        {
            if (thud != null) return thud;
            const int Rate = 22050;
            var s = new float[Rate / 5];
            var random = new System.Random(7);
            float low = 0f, peak = 0.001f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                low += 0.09f * ((float)(random.NextDouble() * 2.0 - 1.0) - low);       // muffled noise: the soft part
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 26f);
                s[i] = env * (low * 2.2f + 0.5f * Mathf.Sin(Mathf.PI * 2f * 85f * t));
                peak = Mathf.Max(peak, Mathf.Abs(s[i]));
            }
            for (int i = 0; i < s.Length; i++) s[i] *= 0.45f / peak;
            thud = AudioClip.Create("HungToDryPreyThud", s.Length, 1, Rate, false);
            thud.SetData(s, 0);
            return thud;
        }

        // SellBodiesFixed's enemy name -> body item (null when it is not installed)
        private static IDictionary<string, Item> SellBodies
        {
            get
            {
                BepInEx.PluginInfo info;
                if (sellBodies == null && BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(SellBodiesGuid, out info) && !ReferenceEquals(info.Instance, null))
                {
                    var f = info.Instance.GetType().GetField("BodySpawns");       // (another mod's own field, not the game's)
                    sellBodies = f != null ? f.GetValue(info.Instance) as IDictionary<string, Item> : null;
                }
                return sellBodies;
            }
        }

        // bundles it has wrapped and put away: taking one back and handing it over again is no new gift (noted on every game)
        private static readonly HashSet<GrabbableObject> putBy = new HashSet<GrabbableObject>();
        internal static void PutBy(GrabbableObject g) { putBy.Add(g); }

        // what kind of body this is if it can still be given as a gift, or null
        internal static string GiftOf(GrabbableObject g) { return g == null || putBy.Contains(g) ? null : PreyOf(g); }

        // what kind of prey this item is the body of ("snare flea"...), or null
        internal static string PreyOf(GrabbableObject g)
        {
            if (g == null || g.itemProperties == null) return null;
            PreyBody own = g.GetComponent<PreyBody>();
            if (own != null) return Called(own.Kind);
            IDictionary<string, Item> theirs = SellBodies;
            if (theirs == null) return null;
            foreach (string kind in Kinds) { Item i; if (theirs.TryGetValue(kind, out i) && i == g.itemProperties) return Called(kind); }
            return null;
        }

        // ---- the drop (host) ----
        internal static void Killed(EnemyAI e)
        {
            if (!Net.IsHost || e == null || !e.isEnemyDead || e.enemyType == null) return;
            Item item;
            if (!items.TryGetValue(e.enemyType.enemyName, out item) || !dead.Add(e)) return;
            if (On == null || !On.Value || !Plugin.JumpingSpiderStowaway.Value || !(SpiderPet.Named || Stowaway.Taken)) return;
            // SellBodiesFixed leaves its own (priced) body for the kinds switched on in its settings; for a kind switched off there, ours
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(SellBodiesGuid) && (SellBodies == null || SellBodies.ContainsKey(e.enemyType.enemyName))) return;
            RoundManager.Instance.StartCoroutine(Drop(e, item));
        }

        private static IEnumerator Drop(EnemyAI e, Item item)
        {
            yield return new WaitForSeconds(BodyAfter);
            StartOfRound s = StartOfRound.Instance;
            if (e == null || s == null || s.inShipPhase || spared.Contains(e)) yield break;
            try
            {
                Leave(e, item, e.transform.position + Vector3.up * 0.5f);
                Plugin.Dbg("Jumping Spider gift: a " + item.itemName + " is left where it died.");
            }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: no body was left (" + x.Message + ")"); }
        }

        // ---- giving it (every game asks, the host decides) ----
        // E on the stowaway with a body in hand: put it down and tell the host. False: not holding one, or it cannot eat now.
        internal static bool Offer(PlayerControllerB me)
        {
            GrabbableObject g = me != null ? me.currentlyHeldObjectServer : null;
            if (GiftOf(g) == null || !Stowaway.CanEat) return false;
            ulong id = g.NetworkObjectId;
            me.DiscardHeldObject();
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm.IsServer) { Given(g, me); return true; }
                using (var w = new FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id);
                    nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: not given (" + x.Message + ")"); }
            return true;
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                ulong id; reader.ReadValueSafe(out id);
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (p != null && p.isPlayerControlled && !p.isPlayerDead && p.actualClientId == sender) { Given(Net.Find<GrabbableObject>(id), p); return; }
            }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift message failed: " + x.Message); }
        }

        private static void Given(GrabbableObject g, PlayerControllerB by)
        {
            if (GiftOf(g) == null || (g.isHeld && g.playerHeldBy != by)) return;
            Stowaway.Eat(g, by);
        }

        // host: it has eaten one: less hungry
        internal static void Ate(GrabbableObject g)
        {
            string prey = PreyOf(g);
            float fills;
            switch (prey)
            {
                case "snare flea": fills = JumpingSpiderAI.FleaFills; break;
                case "tulip snake": fills = JumpingSpiderAI.SnakeFills; break;
                default: fills = JumpingSpiderAI.BirdFills; break;
            }
            appetite = Mathf.Max(0f, Appetite - fills);
            if (g.NetworkObject != null && g.NetworkObject.IsSpawned) g.NetworkObject.Despawn();
        }

        // host: somebody's gift has been taken in, eaten or put by
        internal static void Thank(string prey, PlayerControllerB by, bool favourite, bool stored)
        {
            if (by == null) return;                              // one it had put by
            SpiderGrudge.Forgive(SpiderFavourite.KeyOf(by));
            SpiderSulk.Cheer();                                   // (a sulk from being kept aboard: JumpingSpiderSulk.cs)
            if (stored || !Plugin.JumpingSpiderHunger.Value) SpiderSchool.WrappedTreat();     // (never too full to wrap one with hunger off: any gift)
            if (SpiderLeftBehind.Treat(prey)) return;                  // it was left behind and is still cross (JumpingSpiderLeftBehind.cs)
            if (SpiderPet.Named) SpiderFavourite.Petted(by, false);
            string spider = SpiderPet.Named ? SpiderPet.Name : "the jumping spider";
            string spiderStart = SpiderPet.Named ? SpiderPet.Name : "The jumping spider";    // (starts the second sentence)
            Net.Chat(by.playerUsername + " gave " + spider + " a " + prey + ". " + spiderStart + (favourite ? " is overjoyed!" : " is delighted!")
                + (stored ? " Too full to eat it, it wraps it up for later." : ""));
        }
    }

    // on our own body items: it takes its look from the enemy's model when it appears (so a joiner or a loaded save has it too)
    internal class PreyBody : MonoBehaviour
    {
        public string Kind;                                             // (public: copied from the prefab)
        private static readonly Dictionary<string, KeyValuePair<Mesh, Material[]>> looks = new Dictionary<string, KeyValuePair<Mesh, Material[]>>();

        private GameObject wrap;
        private GrabbableObject item;
        private static Material silk;
        private const float BundleSize = 0.65f, ShrinkSeconds = 1.5f;      // wrapped, it is drawn up to this size
        private bool wrapped;
        private float shrink = 1f;
        private Vector3 boxCentre, boxSize;

        // put by for later: wrapped in silk and drawn up small, from when it is wrapped until a player takes it
        // (every game works this out for itself)
        private void Update()
        {
            try
            {
                if (item == null) item = GetComponent<GrabbableObject>();
                // a spawned copy keeps the hidden prefab's flags, and then no search for items finds it: not this spider's, and not
                // the game's own when it saves the ship's items or clears a moon
                if (gameObject.hideFlags != HideFlags.None && item.NetworkObject != null && item.NetworkObject.IsSpawned)
                {
                    foreach (Component part in GetComponents<Component>()) part.hideFlags = HideFlags.None;
                    gameObject.hideFlags = HideFlags.None;
                }
                if (item.isHeld || item.isPocketed) wrapped = false;
                else if (Stowaway.Stored(item) || Stowaway.Wrapping(item)) wrapped = true;
                Transform model = transform.Find("model");
                if (wrapped && wrap == null && (wrap = Wrap()) != null) wrap.transform.SetParent(model, true);     // (shrinks with it)
                if (wrap != null && wrap.activeSelf != wrapped) wrap.SetActive(wrapped);

                BoxCollider box = GetComponent<BoxCollider>();
                float small = Mathf.Min(1f, BundleSize / Mathf.Max(0.01f, Mathf.Max(boxSize.x, boxSize.y, boxSize.z)));
                float target = wrapped ? small : 1f;
                if (shrink == target) return;
                // wrapping it draws it up bit by bit; taken back, it is full size at once
                shrink = wrapped ? Mathf.MoveTowards(shrink, target, (1f - small) * Time.deltaTime / ShrinkSeconds) : 1f;
                model.localScale = Vector3.one * shrink;
                box.center = boxCentre * shrink; box.size = boxSize * shrink;
            }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: no silk wrap (" + x.Message + ")"); enabled = false; }
        }

        // loops of the spider's silk round the body
        private GameObject Wrap()
        {
            if (silk == null)
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) if (WebSilk.IsGameSilk(m)) { silk = m; break; }
            if (silk == null) return null;                       // (not loaded yet: looked for again)
            var all = new GameObject("silk wrap");
            all.transform.SetParent(transform, false); all.transform.localPosition = boxCentre;
            Vector3 half = boxSize * 0.55f;
            var random = new System.Random(5);
            for (int k = 0; k < 14; k++)
            {
                var g = new GameObject("strand"); g.transform.SetParent(all.transform, false);
                LineRenderer l = g.AddComponent<LineRenderer>();
                l.useWorldSpace = false; l.loop = true; l.positionCount = 20;
                l.generateLightingData = true;          // (the silk is a lit material: without normals it draws black)
                l.sharedMaterial = silk; l.startWidth = 0.025f; l.endWidth = 0.025f;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Quaternion turn = Quaternion.Euler(random.Next(-70, 70), random.Next(0, 360), random.Next(-70, 70));
                for (int i = 0; i < 20; i++)
                {
                    float a = i * Mathf.PI * 2f / 20f;
                    Vector3 p = turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    l.SetPosition(i, Vector3.Scale(p, half));
                }
                WebSilk.Dress(l, 0.05f, 0.05f);
            }
            return all;
        }

        private void Start()
        {
            BoxCollider full = GetComponent<BoxCollider>();
            boxCentre = full.center; boxSize = full.size;
            try
            {
                KeyValuePair<Mesh, Material[]> look;
                if (!looks.TryGetValue(Kind, out look) || look.Key == null) { look = Bake(Kind); if (look.Key == null) return; looks[Kind] = look; }
                Transform model = transform.Find("model");
                model.GetComponent<MeshFilter>().sharedMesh = look.Key;
                model.GetComponent<MeshRenderer>().sharedMaterials = look.Value;
                BoxCollider box = GetComponent<BoxCollider>();
                box.center = look.Key.bounds.center; box.size = Vector3.Max(look.Key.bounds.size, Vector3.one * 0.2f);
                boxCentre = box.center; boxSize = box.size;
            }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: the " + Kind + " body has no model (" + x.Message + ")"); }
        }

        // the body's longest side, in model units (SellBodiesFixed's sizes)
        private static float LengthOf(string kind)
        {
            switch (kind)
            {
                case "Tulip Snake": return 1.67f;
                case "Centipede": return 2.76f;
                default: return 2.87f;
            }
        }

        private static int Lod(string name)
        {
            if (name.Contains("LOD2")) return 2;
            if (name.Contains("LOD1")) return 1;
            return 0;
        }

        // one mesh from the enemy prefab's renderers: fleas and manticoils on their backs, lowest point at the item's origin, at SellBodiesFixed's sizes
        private static KeyValuePair<Mesh, Material[]> Bake(string kind)
        {
            GameObject prefab = null;
            foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                if (t.enemyName == kind && t.enemyPrefab != null) { prefab = t.enemyPrefab; break; }
            if (prefab == null) return default(KeyValuePair<Mesh, Material[]>);

            var parts = new List<CombineInstance>(); var mats = new List<Material>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
            var seen = new List<Renderer>();
            int finest = int.MaxValue;                          // the best level of detail there is (the snare flea has no LOD0)
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.gameObject.layer == LayerMask.NameToLayer("MapRadar") || r.gameObject.layer == LayerMask.NameToLayer("ScanNode")
                    || !(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                seen.Add(r);
                finest = Mathf.Min(finest, Lod(r.name));
            }
            foreach (Renderer r in seen)
            {
                if (Lod(r.name) > finest) continue;
                Mesh mesh = null;
                var skin = r as SkinnedMeshRenderer;
                if (skin != null && skin.sharedMesh != null) { mesh = new Mesh(); skin.BakeMesh(mesh); }
                else { MeshFilter f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null && f.sharedMesh.isReadable) mesh = f.sharedMesh; }
                if (mesh == null) continue;
                Material[] m = r.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount && sub < m.Length; sub++)
                {
                    parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = toRoot * r.transform.localToWorldMatrix });
                    mats.Add(m[sub]);
                }
            }
            if (parts.Count == 0) { Plugin.Log.LogWarning("Jumping Spider gift: no mesh found for the " + kind + " body."); return default(KeyValuePair<Mesh, Material[]>); }

            var whole = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            whole.CombineMeshes(parts.ToArray(), false, true);
            Quaternion turn = kind == "Tulip Snake" ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
            Vector3[] v = whole.vertices, n = whole.normals;
            for (int i = 0; i < v.Length; i++) v[i] = turn * v[i];
            for (int i = 0; i < n.Length; i++) n[i] = turn * n[i];
            whole.vertices = v; whole.normals = n; whole.RecalculateBounds();

            Bounds b = whole.bounds;
            float scale = LengthOf(kind) / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));
            Vector3 foot = new Vector3(b.center.x, b.min.y, b.center.z);
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - foot) * scale;
            whole.vertices = v; whole.RecalculateBounds(); whole.RecalculateTangents();
            return new KeyValuePair<Mesh, Material[]>(whole, mats.ToArray());
        }
    }

    // every game runs KillEnemy; only the host leaves the body
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.KillEnemy))]
    internal static class SpiderGiftKillPatch
    {
        private static void Postfix(EnemyAI __instance)
        {
            try { SpiderGift.Killed(__instance); }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: " + x.Message); }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class SpiderGiftFillPatch
    {
        private static void Postfix(StartOfRound __instance)
        {
            try { SpiderGift.FillFromGame(__instance); }
            catch (Exception x) { Plugin.Log.LogWarning("Jumping Spider gift: " + x.Message); }
        }
    }

    // ---- the stowaway's meal ----
    internal static partial class Stowaway
    {
        private const byte RoamFeast = 8;                  // (roamKind: 0-5 are taken in JumpingSpiderStowaway/Upstairs.cs, 6 and 7 are RoamHammock and RoamSpin in JumpingSpiderHammock.cs; all share the one roamKind)
        internal static float WrapSeconds = 2.5f, FeastSeconds = 6f, JoySeconds = 3f, JoyFavouriteSeconds = 5.5f;
        internal static float LiftSeconds = 0.9f, FoodFloorAhead = 0.5f;     // picking it up: how long, and how far ahead of it the food lies
        private static GrabbableObject meal;               // host: what it is eating, who gave it
        private static PlayerControllerB mealFrom;
        private static bool mealFromFavourite, mealStored;
        private static Vector3 mealStore;             // where this one goes

        // every game: showing itself in the ship, and not already at a meal
        internal static bool CanEat
        {
            get { return prop != null && !hidden && (state == State.Aboard || (state == State.Roam && roamKind != RoamFeast)); }
        }

        // every game: the standing legs of a meal's way are numbered: 0 eating (or wrapping it up), 1 the happy bobbing; -1 a walk or a hop
        private static int Stand(int leg)
        {
            if (state != State.Roam || roamKind != RoamFeast || leg < 0 || arcs[leg] >= 0f || AtDenMouth(pts[leg])) return -1;
            int n = 0; for (int k = 0; k < leg; k++) if (arcs[k] < 0f) n++;
            return n;
        }
        private static bool Chewing(int leg) { return Stand(leg) == 0; }
        private static bool Joyful(int leg) { return Stand(leg) == 1; }

        // the places it puts food by (world): out from under the desk, fanned round toward the room (the same on every game)
        internal static float StoreReach = 0.35f, BundleRoom = 0.7f;
        private static readonly Vector2[] StoreSpots =        // (degrees round from the line to the ship's middle, metres out)
        {
            new Vector2(55f, 1.6f), new Vector2(25f, 1.6f), new Vector2(85f, 1.6f), new Vector2(-5f, 1.6f),
            new Vector2(40f, 2.35f), new Vector2(65f, 2.35f), new Vector2(15f, 2.35f)
        };
        private static Vector3 StorePoint(int k)
        {
            Vector3 home = Ship.TransformPoint(Corner()), d = StartOfRound.Instance.middleOfShipNode.position - home; d.y = 0f;
            d = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.left;
            return home + Quaternion.Euler(0f, StoreSpots[k].x, 0f) * d * StoreSpots[k].y;
        }

        private static Vector3 FreeStorePoint()
        {
            Vector3 at;
            if (!TryStorePoint(out at)) Plugin.Dbg("Jumping Spider gift: no free store place, it uses the first.");
            return at;
        }

        internal static bool StoreRoom() { Vector3 at; return Ship != null && TryStorePoint(out at); }

        // host: what it carries goes down: its own catch into the store, anything else at 'at'
        private static void PutCarried(Vector3 at)
        {
            GrabbableObject g = SpiderFetch.Item;
            if (!SpiderGift.OwnBody(g)) { SpiderFetch.DropHere(at); return; }
            Vector3 store;
            TryStorePoint(out store);
            SpiderFetch.SetDown(store);
            Plugin.Dbg("[HTD-CATCH] the catch is put by.");
        }

        // host: the first place with room for a bundle: nothing stored there, nothing standing in it, no wall between it and the room
        // (false: none, and 'free' is the first place)
        private static bool TryStorePoint(out Vector3 free)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            Vector3 mid = StartOfRound.Instance.middleOfShipNode.position;
            var taken = new List<Vector3>();
            foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
                if (SpiderGift.PreyOf(g) != null && Stored(g)) taken.Add(g.transform.position);
            for (int k = 0; k < StoreSpots.Length; k++)
            {
                Vector3 at = FloorAt(StorePoint(k));
                bool full = false;
                foreach (Vector3 t in taken) if (new Vector2(t.x - at.x, t.z - at.z).magnitude < BundleRoom) full = true;
                if (full || Physics.CheckSphere(at + Vector3.up * 0.4f, 0.34f, mask, QueryTriggerInteraction.Ignore)
                    || Physics.Linecast(new Vector3(mid.x, at.y + 0.4f, mid.z), at + Vector3.up * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                free = at;
                return true;
            }
            free = FloorAt(StorePoint(0));
            return false;
        }

        // every game: it has this one and is about to store it (such a meal's first stand is the shorter, wrapping one;
        // its legs cannot be counted, as a walk may be given more points to get round things)
        internal static bool Wrapping(GrabbableObject g)
        {
            if (g == null || SpiderFetch.Item != g || state != State.Roam || roamKind != RoamFeast) return false;
            foreach (float arc in arcs) if (arc < 0f) return Mathf.Approximately(-arc, WrapSeconds);
            return false;
        }

        // every game: lying in its store
        internal static bool Stored(GrabbableObject g)
        {
            if (g == null || g.isHeld || g.isPocketed || g.isHeldByEnemy || Ship == null || StartOfRound.Instance == null || (state == State.None && !SpiderPet.Named)) return false;   // (no spider, no store)
            for (int k = 0; k < StoreSpots.Length; k++)
            {
                Vector3 d = g.transform.position - StorePoint(k);
                if (Mathf.Abs(d.y) < 1f && new Vector2(d.x, d.z).magnitude < StoreReach) return true;
            }
            return false;
        }

        // every game, while eating: where the food is, from the floor in front of it up to its mouth
        internal static bool FoodAt(out Vector3 at)
        {
            at = Vector3.zero;
            Transform body = PropBody();
            if (prop == null || body == null || !SpiderFetch.OnProp || state != State.Roam || roamKind != RoamFeast) return false;
            float into; int leg = LegAt(Time.time - since, out into);
            if (!Chewing(leg)) return false;
            float lift = Mathf.SmoothStep(0f, 1f, into * -arcs[leg] / Mathf.Max(0.1f, LiftSeconds));
            Vector3 floor = prop.transform.position + prop.transform.forward * FoodFloorAhead + prop.transform.up * 0.06f;
            at = Vector3.Lerp(floor, body.TransformPoint(new Vector3(0f, -JumpingSpiderAI.GripDown, JumpingSpiderAI.GripAhead)), lift);
            return true;
        }

        // host: a pounce on to it and picking it up; hungry, it eats it there, full, it carries it to its store. Then a happy bob and home.
        internal static void Eat(GrabbableObject food, PlayerControllerB by)
        {
            if (!Net.IsHost || !CanEat || meal != null || Ship == null) return;
            Transform under = food.transform.parent;
            Vector3 at = under != null ? under.TransformPoint(food.targetFloorPosition) : food.targetFloorPosition;
            if (Vector3.Distance(at, prop.transform.position) > 8f) return;       // too far off to be a gift to it
            Vector3 corner = Ship.TransformPoint(Corner()), from = state == State.Roam ? prop.transform.position : corner;
            Vector3 toward = at - from; toward.y = 0f; toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Ship.forward;
            Vector3 spot = FloorAt(at - toward * 0.35f), facing = spot + toward * 0.01f;

            mealStored = by != null && SpiderGift.Full;
            mealFromFavourite = by != null && SpiderFavourite.Has && SpiderFavourite.KeyOf(by) == SpiderFavourite.Key;
            float joy = mealFromFavourite ? JoyFavouriteSeconds : JoySeconds;
            // (standing legs are a centimetre long and point at the food or the store, so it keeps facing it)
            Vector3[] way; float[] legArcs;
            if (mealStored)
            {
                Vector3 store = mealStore = FreeStorePoint(), to = store - spot; to.y = 0f;
                to = to.sqrMagnitude > 0.01f ? to.normalized : toward;
                Vector3 beside = FloorAt(store - to * 0.35f);
                way = new[] { from, spot, facing, beside, beside + to * 0.01f, corner };
                legArcs = new[] { 0.35f, -WrapSeconds, 0f, -joy, 0f };
            }
            else
            {
                way = new[] { from, spot, facing, facing + toward * 0.01f, corner };
                legArcs = new[] { 0.35f, -FeastSeconds, -joy, 0f };
            }

            meal = food; mealFrom = by;
            roamKind = RoamFeast; roamWho = NoRider; greet = false; dance = SpiderDancing.None;
            SetPath(State.Roam, way, legArcs);
            Plugin.Dbg("Jumping Spider gift: " + (by != null ? by.playerUsername + " gives it a " : "it goes for its stored ") + SpiderGift.PreyOf(food)
                + (mealFromFavourite ? " (its favourite)" : "") + (mealStored ? ", full: it puts it by." : "."));
        }

        private static GrabbableObject toStore;       // (every game) the one it is taking to its store

        // every frame
        private static void MealTick()
        {
            float leg;
            if (state != State.Roam || roamKind != RoamFeast) toStore = null;       // (broken off on the way: it was never put away)
            else if (Wrapping(SpiderFetch.Item)) toStore = SpiderFetch.Item;
            else if (toStore != null && Joyful(LegAt(Time.time - since, out leg))) { SpiderGift.PutBy(toStore); toStore = null; }

            if (!Net.IsHost) return;
            SpiderGift.AppetiteTick();
            if (meal == null) { StoreTick(); return; }
            bool eating = state == State.Roam && roamKind == RoamFeast;
            bool mine = SpiderFetch.Item == meal;                  // it has picked it up
            if (!eating || meal.isHeld || (meal.isHeldByEnemy && !mine))
            {
                Plugin.Dbg("Jumping Spider gift: the meal is broken off" + (eating ? " (somebody took it)." : "."));
                if (mine) SpiderFetch.SetDown(meal.transform.position);
                meal = null;
                if (eating && prop != null)
                {
                    roamKind = RoamLook;
                    SetPath(State.Roam, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
                }
                return;
            }
            float into; int stand = Stand(LegAt(Time.time - since, out into));
            if (stand == 0 && !mine) SpiderFetch.PickUp(meal);     // landed: up it comes in its front legs
            if (stand != 1) return;
            GrabbableObject food = meal; meal = null;
            string prey = SpiderGift.PreyOf(food);
            if (mealStored) SpiderFetch.SetDown(mealStore);
            else SpiderGift.Ate(food);
            SpiderGift.Thank(prey, mealFrom, mealFromFavourite, mealStored);
            if (mealFrom != null && SpiderPet.Named) SpiderFetch.Treated();     // (nobody: one it had put by)
        }

        // host: hungry again and at home: it goes for what it put by
        private static float nextStoreLook;
        private static void StoreTick()
        {
            if (Time.time < nextStoreLook) return;
            nextStoreLook = Time.time + 5f;
            if (!CanEat || SpiderGift.Full) return;
            foreach (GrabbableObject g in UnityEngine.Object.FindObjectsOfType<GrabbableObject>())
                if (Stored(g) && SpiderGift.PreyOf(g) != null) { Eat(g, null); return; }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal float Appetite { get { return hunger; } set { hunger = value; } }
    }
}
