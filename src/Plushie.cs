// The spider plushie: a rare scrap item, a squeezable plush of the jumping spider ("Bob"). Squeeze it (the use button) for a squeak that
// every player hears and that other monsters can hear too. A jumping spider that sees someone holding one stops and waves at them
// (JumpingSpiderAttack.cs, SocialWatch). Like the festive hats and the fetch toy it is handed to DawnLib; its mesh
// comes from the htd_plush AssetBundle (Bob's own shape, stitched, one palette picture; PlushAssets below), its squeak and icon are drawn in code. It is a big two-handed plush:
// as big as Bob is when he sits under the desk in the ship (the model's world scale times Stowaway.Size).
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    // The plushies' meshes and palette picture, from the htd_plush AssetBundle next to the mod (built in Unity: unity\HtdEyeShader, HtdPlush.Build).
    internal static class PlushAssets
    {
        private static AssetBundle bundle;
        private static bool tried;
        internal static bool Load()
        {
            if (bundle != null) return true;
            if (tried) return false;
            tried = true;
            try
            {
                string modDir = System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string file = System.IO.Path.Combine(modDir, "htd_plush");
                if (!System.IO.File.Exists(file)) { Plugin.Log.LogWarning("Spider plushies: no htd_plush file next to the mod, so there are no plushies."); Problems.Report("the spider plushie"); return false; }
                bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null) { Plugin.Log.LogWarning("Spider plushies: htd_plush did not load, so there are no plushies."); Problems.Report("the spider plushie"); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider plushies: htd_plush could not be read (" + e.Message + ")."); }
            return bundle != null;
        }
        internal static Mesh Mesh(string name) { return bundle != null ? bundle.LoadAsset<Mesh>(name) : null; }
        internal static Texture2D Palette() { return bundle != null ? bundle.LoadAsset<Texture2D>("plush_palette") : null; }
    }

    internal static class Plushie
    {
        internal static string NameOf(bool old) { return old ? "Bob plushie" : "Regal Bob plushie"; }
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> Rarity;
        internal static Item Item, OldItem;     // Item = the regal Bob, OldItem = the old Bob

        internal static void Bind(ConfigFile c)
        {
            Enabled = c.BindDoc("Plushie", "SpiderPlushie", true,
                "A squeezable plush jumping spider that turns up as rare scrap. A jumping spider that sees someone holding one stops to look up at them (your named one waves). Needs DawnLib. Everyone needs the same setting.");
            Rarity = c.BindDoc("Plushie", "SpiderPlushieRarity", 3,
                new ConfigDescription("How often the plushie turns up as scrap (the game's own scrap rarity; most scrap is between 5 and 100, the festive hats are 8). Only the host's setting matters.", new AcceptableValueRange<int>(0, 100)));
        }

        // Plugin.Awake
        internal static void Register()
        {
            if (!Enabled.Value || !BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid)) return;
            if (!PlushAssets.Load()) return;     // no htd_plush file next to the mod: no plushies (logged)
            try
            {
                Item = PlushieMaker.Make(false); PlushieDawn.Define(Item, "spider_plushie");
                OldItem = PlushieMaker.Make(true); PlushieDawn.Define(OldItem, "spider_plushie_old");
                Plugin.Log.LogInfo("Spider plushies: registered with DawnLib (regal and old Bob).");
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E077] Spider plushie: could not register it: " + e); Problems.Report("the spider plushie"); }
        }

        // host: the nearest player within range who is holding a plushie (null = none)
        internal static PlayerControllerB HolderNear(Vector3 at, float range)
        {
            StartOfRound s = StartOfRound.Instance;
            if (Item == null || s == null) return null;
            PlayerControllerB best = null; float bestD = range;
            foreach (PlayerControllerB p in s.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || !(p.currentlyHeldObjectServer is PlushieItem)) continue;
                float d = Vector3.Distance(p.transform.position, at);
                if (d <= bestD) { best = p; bestD = d; }
            }
            return best;
        }
    }

    // only this class touches DawnLib's types (see FestiveHatsDawn)
    internal static class PlushieDawn
    {
        private sealed class Rare : Dawn.IWeighted
        {
            public int GetWeight() { return Plushie.Rarity != null ? Plushie.Rarity.Value : 3; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Define(Item item, string key)
        {
            Dawn.DawnLib.RegisterNetworkPrefab(item.spawnPrefab);
            Dawn.DawnLib.DefineItem(Dawn.NamespacedKey<Dawn.DawnItemInfo>.From("hung_to_dry", key), item,
                b => b.DefineScrap(s => s.SetWeights(w => w.SetGlobalWeight(new Rare()))));
        }
    }

    internal static class PlushieMaker
    {
        // metres per model unit: Bob's world scale times the size he shrinks to under the ship's desk
        internal static float Size { get { return JumperModel.WearScale * Stowaway.Size; } }

        internal static Item Make(bool old)
        {
            GameObject holder = new GameObject("HungToDry_PlushiePrefab");
            holder.SetActive(false);                       // the prefab lives here, never started itself
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.hideFlags = HideFlags.HideAndDontSave;

            string id = old ? "HungToDry_spider_plushie_old" : "HungToDry_spider_plushie";
            Item item = ScriptableObject.CreateInstance<Item>();
            item.name = id;
            item.itemName = Plushie.NameOf(old);
            item.isScrap = true;
            item.minValue = 200; item.maxValue = 400;          // the game takes 40 %: 80 to 160 credits
            item.requiresBattery = false;                      // the game's default is true: it showed a battery meter
            item.weight = 1.10f;                               // 10 lb, like the other big plushies
            item.meshVariants = new Mesh[0]; item.materialVariants = new Material[0];   // the game reads .Length when it sets scrap values
            item.twoHanded = true; item.twoHandedAnimation = true;     // carried in both hands, like the lung apparatus
            item.syncUseFunction = true;                       // the squeak runs on every game
            item.canBeGrabbedBeforeGameStart = true;
            item.itemSpawnsOnGround = true;
            item.allowDroppingAheadOfPlayer = true;
            item.isConductiveMetal = false;
            item.highestSalePercentage = 80;
            item.verticalOffset = 0.02f;
            item.restingRotation = Vector3.zero;
            item.floorYOffset = -90;                                  // the game turns a resting item to floorYRot + floorYOffset + 90: its head is the model's +z, so -90 makes it face along floorYRot
            item.rotationOffset = new Vector3(0f, 90f, 0f);                // turned so its face looks back at the holder (judged by eye in first person, not confirmed from outside)
            item.positionOffset = new Vector3(0f, 0f, 0.5f);          // held out in front, low, both hands on it (tuned by eye in first person)
            item.toolTips = new[] { "Squeeze : [RMB]" };       // (the game shows [RMB] as the player's use button)
            item.spawnPositionTypes = new List<ItemGroup>();
            foreach (string g in new[] { "GeneralItemClass", "SmallItems" })
            {
                ItemGroup ig = ScriptableObject.CreateInstance<ItemGroup>(); ig.name = g; ig.itemSpawnTypeName = g;
                item.spawnPositionTypes.Add(ig);
            }
            item.itemIcon = Icon(old);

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
            float k = Size;
            model.transform.localScale = Vector3.one * k;
            Mesh mesh = PlushAssets.Mesh(old ? "plush_old" : "plush_regal");
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = model.AddComponent<MeshRenderer>();

            if (old)
            {
                // the palps hang on a little spring chain of their own (nothing is synced: every game wobbles its own)
                model.AddComponent<PlushPalps>();       // finds the segments below by name when the plush appears
                foreach (string side in new[] { "L", "R" })
                    for (int q = 0; q < 2; q++)
                    {
                        GameObject sg = new GameObject("palp_" + side + q);
                        sg.transform.SetParent(model.transform, false);
                        sg.layer = p.layer;
                        sg.AddComponent<MeshFilter>().sharedMesh = PlushAssets.Mesh("plush_palp" + q);
                        sg.AddComponent<MeshRenderer>();
                    }
            }

            BoxCollider box = p.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center * k; box.size = Vector3.Max(mesh.bounds.size * k, Vector3.one * 0.12f);
            AudioSource src = p.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 4f; src.maxDistance = 28f;

            PlushieItem prop = p.AddComponent<PlushieItem>();
            prop.itemProperties = item;
            prop.grabbable = true;
            prop.mainObjectRenderer = r;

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

        // a matte copy of the shared palette material (made once)
        private static Material fabric;
        internal static Material Fabric(Material shared)
        {
            if (fabric != null) return fabric;
            fabric = new Material(shared) { name = "HungToDry_plush_fabric" };
            Texture2D pal = PlushAssets.Palette();
            if (pal != null)
                foreach (string tex in new[] { "_BaseColorMap", "_MainTex" })
                    if (fabric.HasProperty(tex)) fabric.SetTexture(tex, pal);
            if (fabric.HasProperty("_Smoothness")) fabric.SetFloat("_Smoothness", 0.04f);
            if (fabric.HasProperty("_Metallic")) fabric.SetFloat("_Metallic", 0f);
            return fabric;
        }

        // the game's own grab, drop and throw sounds, once its items are loaded
        internal static void FillFromGame(StartOfRound s)
        {
            if (s == null || s.allItemsList == null) return;
            Item donor = s.allItemsList.itemsList.Find(i => i != null && i.itemName == "Rubber Ducky");
            if (donor == null) return;
            foreach (Item it in new[] { Plushie.Item, Plushie.OldItem })
                if (it != null) { it.grabSFX = donor.grabSFX; it.dropSFX = donor.dropSFX; it.pocketSFX = donor.pocketSFX; it.throwSFX = donor.throwSFX; }
        }

        // two small squeaks, drawn as sound: a rising "eek" and a short falling one
        private static AudioClip[] squeaks;
        internal static AudioClip[] Squeaks()
        {
            if (squeaks == null) squeaks = new[] { Squeak("HungToDry_squeak_a", 950f, 1900f, 0.17f), Squeak("HungToDry_squeak_b", 1700f, 1100f, 0.12f) };
            return squeaks;
        }

        private static AudioClip Squeak(string name, float from, float to, float seconds)
        {
            const int rate = 44100;
            int n = (int)(seconds * rate);
            float[] d = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = Mathf.Lerp(from, to, t) + 40f * Mathf.Sin(2f * Mathf.PI * 26f * i / rate);      // a little wobble, like a pinched toy
                phase += 2.0 * Math.PI * f / rate;
                float env = Mathf.Min(1f, i / (0.006f * rate)) * Mathf.Pow(1f - t, 1.4f);
                d[i] = env * 0.45f * (float)(Math.Sin(phase) + 0.35 * Math.Sin(2.0 * phase) + 0.12 * Math.Sin(3.0 * phase));
            }
            AudioClip c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        // the inventory picture: a little dark spider with two big eyes
        private static Sprite Icon(bool old)
        {
            const int S = 64;
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "HungToDry_plushie_icon", filterMode = FilterMode.Bilinear };
            Color[] px = new Color[S * S];
            Action<float, float, float, Color> Disc = (cx, cy, r, c) =>
            {
                for (int y = Mathf.Max(0, (int)(cy - r - 1)); y < Mathf.Min(S, (int)(cy + r + 2)); y++)
                    for (int x = Mathf.Max(0, (int)(cx - r - 1)); x < Mathf.Min(S, (int)(cx + r + 2)); x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) px[y * S + x] = c;
            };
            Color leg = old ? new Color(0.45f, 0.25f, 0.13f) : new Color(0.30f, 0.17f, 0.08f);
            Color dark = old ? new Color(0.14f, 0.12f, 0.11f) : new Color(0.07f, 0.07f, 0.09f);
            for (int i = 0; i < 4; i++)                          // eight legs, drawn as chains of dots
                foreach (float side in new[] { -1f, 1f })
                {
                    float y0 = 26f + i * 5f, ky = y0 + side * 9f, ey = y0 + side * 15f;
                    for (int k = 0; k <= 12; k++)
                    {
                        float u = k / 12f;
                        Disc(Mathf.Lerp(30f, 18f + i * 8f, u * u), Mathf.Lerp(y0, u < 0.5f ? ky : ey, u), 2.2f, leg);
                    }
                }
            Disc(24f, 32f, 14f, dark);                           // abdomen
            Disc(42f, 32f, 11f, dark);                           // head
            if (old) Disc(46f, 32f, 8f, new Color(0.9f, 0.26f, 0.07f));      // the red face
            Disc(21f, 32f, 4f, Color.white); Disc(18f, 32f, 2.5f, Color.white);
            Disc(46f, 38f, 4.5f, Color.white); Disc(46f, 26f, 4.5f, Color.white);
            Disc(48f, 38f, 3f, dark); Disc(48f, 26f, 3f, dark);
            t.SetPixels(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Awake))]
    internal static class PlushieFillPatch
    {
        private static void Postfix(StartOfRound __instance) { try { PlushieMaker.FillFromGame(__instance); } catch (Exception e) { Plugin.Log.LogWarning("Spider plushie: " + e.Message); } }
    }

    public class PlushieItem : PhysicsProp
    {
        private float nextSqueak;
        private AudioSource src;

        public override void Start()
        {
            base.Start();
            Material shared = HatModels.Solid();
            if (shared != null)
            {
                Material fabric = PlushieMaker.Fabric(shared);      // cloth, not the hats' shine
                if (mainObjectRenderer != null) mainObjectRenderer.sharedMaterial = fabric;
                foreach (MeshRenderer pr in GetComponentsInChildren<MeshRenderer>(true))
                    if (pr != mainObjectRenderer) pr.sharedMaterial = fabric;      // the palps too
            }
            src = GetComponent<AudioSource>();
        }

        public override void ItemActivate(bool used, bool buttonDown = true)
        {
            base.ItemActivate(used, buttonDown);
            if (buttonDown) Squeak();
        }

        // every game plays the sound (the use button is synced); the one that holds it also makes the noise other monsters hear
        private void Squeak()
        {
            if (Time.time < nextSqueak || src == null) return;
            nextSqueak = Time.time + 0.3f;
            AudioClip[] clips = PlushieMaker.Squeaks();
            src.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
            src.PlayOneShot(clips[UnityEngine.Random.Range(0, clips.Length)], 1f);
            if (IsOwner && RoundManager.Instance != null)
                RoundManager.Instance.PlayAudibleNoise(transform.position, 14f, 0.55f, 0, isInElevator && StartOfRound.Instance != null && StartOfRound.Instance.hangarDoorsClosed, 0);
        }
    }

    // The old Bob plush's palps: two jointed segments each, hung on a chain of two springy points (a verlet chain in world space). The head
    // holds the first joint, a spring pulls each point back to where it would sit at rest, gravity makes them droop a little, and the plush
    // being carried, dropped or squeezed makes them swing. Local to each game (nothing is sent over the network).
    internal class PlushPalps : MonoBehaviour
    {
        private sealed class Chain
        {
            public Transform A, B; public Vector3[] J;      // the two segments and their rest joints (model units)
            public Vector3 pa, pb, va, vb; public bool ready;
        }
        private readonly List<Chain> chains = new List<Chain>();
        internal static float Stiffness = 90f, Gravity = 4f, Damping = 0.04f;     // spring (1/s squared), droop (m/s squared), the share of speed left after a second

        // the segments were made with the prefab (a copy of the prefab has them as children, but not this list)
        private void Awake()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                string n = side < 0f ? "palp_L" : "palp_R";
                Transform a = transform.Find(n + "0"), b = transform.Find(n + "1");
                if (a != null && b != null) chains.Add(new Chain { A = a, B = b, J = HatModels.PlushPalpJoints(side) });
            }
        }

        private void OnEnable() { foreach (Chain c in chains) c.ready = false; }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.033f);
            Transform m = transform;
            float k = m.lossyScale.x, damp = Mathf.Pow(Damping, dt);
            Vector3 up = m.up;
            foreach (Chain c in chains)
            {
                Vector3 j0 = m.TransformPoint(c.J[0]), r1 = m.TransformPoint(c.J[1]), r2 = m.TransformPoint(c.J[2]);
                float l1 = (c.J[1] - c.J[0]).magnitude * k, l2 = (c.J[2] - c.J[1]).magnitude * k;
                if (!c.ready || (c.pb - r2).sqrMagnitude > 1f) { c.pa = r1; c.pb = r2; c.va = c.vb = Vector3.zero; c.ready = true; }   // first frame, or carried off in a jump: start at rest
                // the head moves under them: the chain is simulated where it is in the world, so the plush moving drags them along behind
                c.va = c.va * damp + ((r1 - c.pa) * Stiffness + Vector3.down * Gravity) * dt;
                c.vb = c.vb * damp + ((r2 - c.pb) * Stiffness + Vector3.down * Gravity) * dt;
                c.pa += c.va * dt; c.pb += c.vb * dt;
                Vector3 d = c.pa - j0; c.pa = j0 + d.normalized * l1;
                d = c.pb - c.pa; c.pb = c.pa + d.normalized * l2;
                c.A.SetPositionAndRotation(j0, Quaternion.LookRotation(c.pa - j0, up));
                c.B.SetPositionAndRotation(c.pa, Quaternion.LookRotation(c.pb - c.pa, up));
            }
        }
    }
}
