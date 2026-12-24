// Spiders bleed plain blue (BlueColour). Players and other monsters stay red.
//   The knife: the game plays KnifeItem.bloodParticle in the swinger's own game only (HitKnife runs for the owner), so a blue
//   copy is put in its place for the length of a swing that lands on a spider.
//   Injury Overhaul (optional): its drips, hit spray and floor splats. Each game draws its own. Its particle pool and its decals
//   are shared with player blood, so spiders get a blue pool of their own, and a reused decal gets its red material back.
// The blue textures carry their own colour under a white tint: matched to the red's darkness it read as black. The red textures only
// lend their shapes, shading and see-through parts. Tinting red blue would go black, so they are repainted once.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace SpiderCocoon
{
    internal static class BlueBlood
    {
        // The average colour of blue blood in the material, before daylight falls on it: pools, spray and drips; picked by eye in daylight.
        private static readonly Color32 BlueColour = new Color32(28, 53, 84, 255);
        private static readonly string[] NotColourMaps = { "Normal", "Mask", "Height", "Emissive", "Detail", "Bent", "Tangent", "Coat", "Distortion", "unity_" };

        private static readonly Dictionary<Material, Material> blues = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> reds = new Dictionary<Material, Material>();   // blue -> the one it was painted from
        private static readonly Dictionary<(Texture, Color), Texture2D> painted = new Dictionary<(Texture, Color), Texture2D>();   // by texture and the red's tint

        // Injury Overhaul's pools
        private static List<ParticleSystem> sprays;
        private static List<GameObject> splats;
        private static FieldInfo nextSplat;
        private static readonly List<ParticleSystem> blueSprays = new List<ParticleSystem>(), redSprays = new List<ParticleSystem>(),
                                                     copiedFrom = new List<ParticleSystem>();   // the red ones the blue copies were made of
        private static bool spiderBleeding;

        internal static bool IsSpider(EnemyAI e)
        {
            return e is SandSpiderAI || e is JumpingSpiderAI || e is TarantulaAI || e is TrapdoorSpiderAI || e is OgreSpiderAI || e is OrbWeaverAI;
        }

        // ---- Injury Overhaul ----

        internal static void Register(Harmony harmony)
        {
            const string name = "blue spider blood with Injury Overhaul", without = "spiders will bleed red from Injury Overhaul's wounds.";
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(InjuryOverhaulCompat.Guid, out PluginInfo pi) || pi == null || pi.Instance == null) return;   // not installed
                Assembly io = pi.Instance.GetType().Assembly;
                Type beasts = io.GetType("InjuryOverhaul.Beasts"), wounds = io.GetType("InjuryOverhaul.BeastWounds"), gore = io.GetType("InjuryOverhaul.Gore");
                if (beasts == null || wounds == null) return;   // before 1.4.0 monsters don't bleed

                MethodInfo burst = AccessTools.DeclaredMethod(beasts, "Burst"), splat = AccessTools.DeclaredMethod(beasts, "Splat"),
                           update = AccessTools.DeclaredMethod(wounds, "Update");
                sprays = gore != null ? AccessTools.Field(gore, "sprays")?.GetValue(null) as List<ParticleSystem> : null;
                splats = AccessTools.Field(beasts, "splats")?.GetValue(null) as List<GameObject>;
                nextSplat = AccessTools.Field(beasts, "nextSplat");
                // the types too: a patch Harmony can't apply stays listed on the method and breaks the other patches on it (SafeStart.cs)
                FieldInfo ai = AccessTools.Field(wounds, "ai");
                if (burst == null || !Array.Exists(burst.GetParameters(), p => p.Name == "e" && p.ParameterType == typeof(EnemyAI)) || splat == null || update == null
                    || sprays == null || splats == null || nextSplat == null || nextSplat.FieldType != typeof(int) || ai == null || ai.FieldType != typeof(EnemyAI))
                { SafeStart.Warn(name, "Injury Overhaul's blood is not as expected; " + without); return; }

                // the splat hook first: without it a blue decal would stay blue when player blood reuses it
                harmony.Patch(splat, prefix: Hook(nameof(SplatPrefix)), postfix: Hook(nameof(SplatPostfix)));
                harmony.Patch(burst, prefix: Hook(nameof(BurstPrefix)), finalizer: Hook(nameof(BleedFinalizer)));
                harmony.Patch(update, prefix: Hook(nameof(WoundsPrefix)), finalizer: Hook(nameof(BleedFinalizer)));
                Plugin.Dbg("[HTD-BLUE] patched Injury Overhaul's monster blood.");
            }
            catch (Exception e) { SafeStart.Warn(name, "Could not patch Injury Overhaul (" + e.Message + "); " + without); }
        }

        private static HarmonyMethod Hook(string method) { return new HarmonyMethod(typeof(BlueBlood), method); }

        // the hit burst; "e" is Injury Overhaul's own parameter name
        private static void BurstPrefix(EnemyAI e, out bool __state) { __state = Begin(e); }

        // drips, spurts and the pool under a dead one; "ai" is BeastWounds' own field
        private static void WoundsPrefix(EnemyAI ___ai, out bool __state) { __state = Begin(___ai); }

        private static bool Begin(EnemyAI e)
        {
            try
            {
                if (spiderBleeding || !IsSpider(e)) return false;
                spiderBleeding = true;
                if (!MakeBlueSprays()) return true;
                redSprays.Clear(); redSprays.AddRange(sprays);
                sprays.Clear(); sprays.AddRange(blueSprays);
                return true;
            }
            catch (Exception ex) { Plugin.Dbg("[HTD-BLUE] could not start blue blood: " + ex); return spiderBleeding; }
        }

        private static void BleedFinalizer(bool __state)
        {
            if (!__state) return;
            spiderBleeding = false;
            if (redSprays.Count == 0) return;
            sprays.Clear(); sprays.AddRange(redSprays);
            redSprays.Clear();
        }

        private static bool MakeBlueSprays()
        {
            if (SameList(copiedFrom, sprays) && !blueSprays.Exists(p => p == null)) return blueSprays.Count > 0;
            foreach (ParticleSystem old in blueSprays) if (old != null) Object.Destroy(old.gameObject);
            blueSprays.Clear();
            var made = new List<ParticleSystem>();
            foreach (ParticleSystem red in sprays) made.Add(BlueCopy(red));
            blueSprays.AddRange(made);
            copiedFrom.Clear(); copiedFrom.AddRange(sprays);
            return blueSprays.Count > 0;
        }

        // the very same particle systems in the same order (a swapped pool of the same size is a different one)
        private static bool SameList(List<ParticleSystem> a, List<ParticleSystem> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!ReferenceEquals(a[i], b[i])) return false;
            return true;
        }

        private static void SplatPrefix(out long __state)
        {
            __state = -1;   // not read: paint nothing
            try { __state = ((long)splats.Count << 32) | (uint)(int)nextSplat.GetValue(null); }
            catch (Exception e) { Plugin.Dbg("[HTD-BLUE] could not read the splats: " + e.Message); }
        }

        // finds the decal this call placed, if any: a new one at the end, or the next old one reused
        private static void SplatPostfix(long __state)
        {
            if (__state < 0) return;
            try
            {
                int count = (int)(__state >> 32), next = (int)__state, now = (int)nextSplat.GetValue(null);
                GameObject placed = null;
                if (splats.Count > count) placed = splats[splats.Count - 1];
                else if (splats.Count == count && now != next && now < count) placed = splats[now];
                if (placed != null) Paint(placed, spiderBleeding);
            }
            catch (Exception e) { Plugin.Dbg("[HTD-BLUE] could not paint a splat: " + e.Message); }
        }

        private static void Paint(GameObject decal, bool blue)
        {
            foreach (DecalProjector d in decal.GetComponentsInChildren<DecalProjector>(true))
            {
                Material m = Swap(d.material, blue);
                if (m != d.material) d.material = m;
            }
            foreach (Renderer r in decal.GetComponentsInChildren<Renderer>(true))
            {
                Material m = Swap(r.sharedMaterial, blue);
                if (m != r.sharedMaterial) r.sharedMaterial = m;
            }
        }

        private static Material Swap(Material m, bool blue)
        {
            if (m == null) return m;
            if (blue) return Blue(m);
            return reds.TryGetValue(m, out Material red) ? red : m;
        }

        // ---- repainting ----

        internal static ParticleSystem BlueCopy(ParticleSystem red)
        {
            GameObject go = Object.Instantiate(red.gameObject, red.transform.parent, false);
            go.name = red.gameObject.name + "_HtdBlue";
            foreach (ParticleSystem p in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                // any red in the particles' own colours would turn the blue black: grey of the same strength instead
                ParticleSystem.MainModule main = p.main;
                Plugin.Dbg("[HTD-BLUE] particles " + p.name + " start colour " + main.startColor.mode + " " + main.startColor.colorMax);
                main.startColor = Grey(main.startColor);
                ParticleSystem.ColorOverLifetimeModule fade = p.colorOverLifetime;
                if (fade.enabled) fade.color = Grey(fade.color);
            }
            foreach (ParticleSystemRenderer r in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r.sharedMaterial != null) r.sharedMaterial = Blue(r.sharedMaterial);
                if (r.trailMaterial != null) r.trailMaterial = Blue(r.trailMaterial);
            }
            return go.GetComponent<ParticleSystem>();
        }

        private static Color Grey(Color c)
        {
            float v = c.maxColorComponent;
            return new Color(v, v, v, c.a);
        }

        private static Gradient Grey(Gradient g)
        {
            if (g == null) return null;
            GradientColorKey[] keys = g.colorKeys;
            for (int i = 0; i < keys.Length; i++) keys[i].color = Grey(keys[i].color);
            Gradient grey = new Gradient { mode = g.mode };
            grey.SetKeys(keys, g.alphaKeys);
            return grey;
        }

        private static ParticleSystem.MinMaxGradient Grey(ParticleSystem.MinMaxGradient m)
        {
            switch (m.mode)
            {
                case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(Grey(m.color));
                case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Grey(m.colorMin), Grey(m.colorMax));
                case ParticleSystemGradientMode.TwoGradients: return new ParticleSystem.MinMaxGradient(Grey(m.gradientMin), Grey(m.gradientMax));
                default: return new ParticleSystem.MinMaxGradient(Grey(m.gradient)) { mode = m.mode };
            }
        }

        // how bright a colour looks (linear light)
        private static float Light(Color linear) { return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b; }

        private static Material Blue(Material red)
        {
            if (reds.ContainsKey(red)) return red;   // already one of ours
            if (blues.TryGetValue(red, out Material blue) && blue != null) return blue;
            blue = new Material(red) { name = red.name + "_HtdBlue" };
            string[] tints = { "_BaseColor", "_Color", "_UnlitColor", "_TintColor" };
            string main = Array.Find(tints, red.HasProperty);
            Color tint = main != null ? red.GetColor(main) : Color.white;
            bool textured = false;
            foreach (string prop in red.GetTexturePropertyNames())
            {
                if (Array.Exists(NotColourMaps, n => prop.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                if (!(red.GetTexture(prop) is Texture2D tex)) continue;
                blue.SetTexture(prop, Repaint(tex, tint));
                textured = true;
                Plugin.Dbg("[HTD-BLUE] repainted " + red.name + " (" + red.shader.name + ") " + prop + " = " + tex.name);
            }
            foreach (string prop in tints)
            {
                if (!red.HasProperty(prop)) continue;
                Color was = red.GetColor(prop);
                Color now = textured ? Color.white : (Color)BlueColour;
                now.a = was.a;
                blue.SetColor(prop, now);
                Plugin.Dbg("[HTD-BLUE] " + red.name + " " + prop + " was " + was + ", blue one " + now);
            }
            blues[red] = blue;
            reds[blue] = red;
            return blue;
        }

        // Each pixel: BlueColour, lighter or darker as the red one was against the texture's average under its tint. The game's
        // textures can't be read directly: draw into a render texture and read that back.
        private static Texture2D Repaint(Texture2D red, Color tint)
        {
            if (painted.TryGetValue((red, tint), out Texture2D done) && done != null) return done;
            RenderTexture rt = RenderTexture.GetTemporary(red.width, red.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(red, rt);
            RenderTexture.active = rt;
            Texture2D blue = new Texture2D(red.width, red.height, TextureFormat.RGBA32, true, false) { name = red.name + "_HtdBlue", wrapMode = red.wrapMode, filterMode = red.filterMode };
            blue.ReadPixels(new Rect(0, 0, red.width, red.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);

            float[] linear = new float[256];
            for (int v = 0; v < 256; v++) linear[v] = Mathf.GammaToLinearSpace(v / 255f);
            Color tintLight = tint.linear;
            Color32[] px = blue.GetPixels32();
            float[] light = new float[px.Length];   // how bright each pixel of the red one looked under its tint
            Color redSum = Color.clear, blueSum = Color.clear;   // for the log: the average visible pixel, before and after
            int seen = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                Color was = new Color(linear[c.r] * tintLight.r, linear[c.g] * tintLight.g, linear[c.b] * tintLight.b);
                light[i] = Light(was);
                if (c.a <= 25) continue;
                redSum += was;
                seen++;
            }
            float average = seen > 0 ? Light(redSum / seen) : 0f;
            Color colour = ((Color)BlueColour).linear;
            for (int i = 0; i < px.Length; i++)
            {
                Color32 to = (colour * (average > 0f ? light[i] / average : 1f)).gamma;
                to.a = px[i].a;
                px[i] = to;
                if (to.a > 25) blueSum += new Color(linear[to.r], linear[to.g], linear[to.b]);
            }
            blue.SetPixels32(px);
            blue.Apply(true, true);
            painted[(red, tint)] = blue;
            if (seen > 0)
            {
                Color32 a = (redSum / seen).gamma, b = (blueSum / seen).gamma;
                Plugin.Dbg("[HTD-BLUE] " + red.name + " average colour under its tint: red " + a.r + "," + a.g + "," + a.b + " -> blue " + b.r + "," + b.g + "," + b.b);
            }
            return blue;
        }

        // ---- the knife ----

        private static KnifeItem swinging;
        private static ParticleSystem swingRed;
        private static readonly Dictionary<ParticleSystem, ParticleSystem> knifeBlues = new Dictionary<ParticleSystem, ParticleSystem>();

        [HarmonyPatch(typeof(KnifeItem), nameof(KnifeItem.HitKnife))]
        private static class KnifeSwing
        {
            private static void Prefix(KnifeItem __instance) { swinging = __instance; swingRed = null; }

            private static void Finalizer()
            {
                if (swinging != null && swingRed != null) swinging.bloodParticle = swingRed;
                swinging = null; swingRed = null;
            }
        }

        // runs between a blow landing and the knife playing its blood
        [HarmonyPatch(typeof(EnemyAICollisionDetect), "IHittable.Hit")]
        private static class KnifeHitsSpider
        {
            private static void Postfix(EnemyAICollisionDetect __instance, bool __result)
            {
                try
                {
                    if (!__result || swinging == null || swingRed != null || !IsSpider(__instance.mainScript)) return;
                    ParticleSystem red = swinging.bloodParticle;
                    if (red == null) return;
                    if (!knifeBlues.TryGetValue(red, out ParticleSystem blue) || blue == null) knifeBlues[red] = blue = BlueCopy(red);
                    swingRed = red;
                    swinging.bloodParticle = blue;
                    Plugin.Dbg("[HTD-BLUE] blue knife spray on " + __instance.mainScript.enemyType.enemyName + ".");
                }
                catch (Exception e) { Plugin.Dbg("[HTD-BLUE] knife spray stayed red: " + e); }
            }
        }
    }
}
