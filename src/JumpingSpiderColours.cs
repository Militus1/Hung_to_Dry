// Random colours for the jumping spider (Trello "Random colour variety for the jumping spider").
// Every wild jumper wears one of a few real jumping spiders' colourings, picked from its network id, so every game picks the same
// without a message. The crew's stowaway (Bob) keeps the colouring it had when it boarded: it is kept with the save (SpiderPetStore)
// and told to the other games in the stowaway's message. JumperColours switches it off on your own screen (everyone looks regal again).
//
// How a colouring is made: the regal jumper's painted skin is re-coloured pixel by pixel through a three-stop gradient (dark, mid,
// light) picked by each pixel's brightness, so the black velvet turns the "dark" colour and the white wisps the "light" one. Pixels that
// are strongly coloured already (the chelicerae's blue) are left alone. The copy is half the size of the skin (2048 x 2048) and made the
// first time that colouring is needed. The hair strips and the fur layers take the same colours.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderLook
    {
        internal struct Colouring
        {
            public string Name; public int Weight; public Color Dark, Mid, Light;
        }

        // 0 is the model as it is (the regal jumper). Colours are sRGB.
        internal static readonly Colouring[] All =
        {
            new Colouring { Name = "Regal jumper", Weight = 4 },
            new Colouring { Name = "Tan jumper", Weight = 1, Dark = new Color(0.17f, 0.11f, 0.07f), Mid = new Color(0.46f, 0.34f, 0.22f), Light = new Color(0.90f, 0.80f, 0.64f) },
            new Colouring { Name = "Red jumper", Weight = 1, Dark = new Color(0.07f, 0.02f, 0.02f), Mid = new Color(0.55f, 0.12f, 0.06f), Light = new Color(0.96f, 0.56f, 0.32f) },
            new Colouring { Name = "Zebra jumper", Weight = 1, Dark = new Color(0.10f, 0.10f, 0.11f), Mid = new Color(0.50f, 0.50f, 0.52f), Light = new Color(0.94f, 0.94f, 0.96f) },
            new Colouring { Name = "Orange-spotted jumper", Weight = 1, Dark = new Color(0.03f, 0.03f, 0.04f), Mid = new Color(0.55f, 0.25f, 0.05f), Light = new Color(0.98f, 0.62f, 0.14f) },
            new Colouring { Name = "Green jumper", Weight = 1, Dark = new Color(0.10f, 0.20f, 0.08f), Mid = new Color(0.34f, 0.55f, 0.20f), Light = new Color(0.86f, 0.96f, 0.62f) },
            new Colouring { Name = "Golden jumper", Weight = 1, Dark = new Color(0.12f, 0.07f, 0.02f), Mid = new Color(0.55f, 0.36f, 0.06f), Light = new Color(0.98f, 0.88f, 0.40f) },
        };
        internal static int Count { get { return All.Length; } }

        internal static int Crew;          // every game: the colouring of the crew's stowaway (aboard, and as the named pet out on a moon)
        internal static int Force = -1;    // testing: >= 0 = every jumper wears that colouring; -2 = by network id in turn (all of them show up)

        internal static int Clamp(int look) { return Mathf.Clamp(look, 0, Count - 1); }

        // The same number for the same network id in every game.
        internal static int Roll(ulong id)
        {
            ulong x = id * 0x9E3779B97F4A7C15UL;
            x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32;
            int total = 0;
            foreach (Colouring c in All) total += c.Weight;
            int pick = (int)(x % (ulong)total);
            for (int i = 0; i < All.Length; i++)
            {
                pick -= All[i].Weight;
                if (pick < 0) return i;
            }
            return 0;
        }

        // what this creature wears for every player (before the player's own switch)
        internal static int Rolled(JumpingSpiderAI s)
        {
            if (Force >= 0) return Clamp(Force);
            if (Force == -2) return (int)(s.NetworkObjectId % (ulong)Count);
            if (SpiderPet.Is(s)) return Clamp(Crew);
            return Roll(s.NetworkObjectId);
        }

        // what this game draws on it
        internal static int Of(JumpingSpiderAI s)
        {
            return s == null || !Plugin.JumperColours.Value ? 0 : Rolled(s);
        }

        // the crew's stowaway: what the stowaway aboard wears (0 when the setting is off)
        internal static int CrewLook { get { return Plugin.JumperColours.Value ? Clamp(Crew) : 0; } }

        // host: this creature is going aboard, so what it wears is what the stowaway wears from now on
        internal static void Boarding(JumpingSpiderAI s)
        {
            if (s == null) return;
            int was = Crew;
            Crew = Rolled(s);
            if (Crew != was) Stowaway.SendSoon();
        }

        // the stowaway's message (every other game) or the save
        internal static void Heard(int look)
        {
            look = Clamp(look);
            if (look == Crew) return;
            Crew = look;
            if (Stowaway.Skin != null) JumperModel.Dress(Stowaway.Skin, CrewLook);
        }

        internal static void Reset() { Crew = 0; }
    }

    public partial class JumpingSpiderAI
    {
        private SkinnedMeshRenderer lookSkin;
        private float lookCheckAt;
        private int lookNow = -1;

        // every few frames (called from Update): wear the colouring this creature should have. It can change: the named pet is known
        // to the other games only a moment after it appears.
        private void LookTick()
        {
            if (Time.time < lookCheckAt) return;
            lookCheckAt = Time.time + 0.25f;
            if (model == null) return;
            if (lookSkin == null) lookSkin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (lookSkin == null) return;
            int v = SpiderLook.Of(this);
            if (v == lookNow) return;
            lookNow = v;
            JumperModel.Dress(lookSkin, v);
        }
    }

    internal static partial class JumperModel
    {
        private static readonly Dictionary<SkinnedMeshRenderer, int> dressed = new Dictionary<SkinnedMeshRenderer, int>();
        private static readonly Material[][] lookMats = new Material[SpiderLook.All.Length][];
        private static readonly Texture2D[] lookSkins = new Texture2D[SpiderLook.All.Length];
        private static readonly Material[][] lookDissolve = new Material[SpiderLook.All.Length][];
        private static readonly Dictionary<SkinnedMeshRenderer, int> ownLook = new Dictionary<SkinnedMeshRenderer, int>();

        internal static int LookOf(SkinnedMeshRenderer r)
        {
            int v; return r != null && dressed.TryGetValue(r, out v) ? v : 0;
        }

        // put the colouring on this jumper's renderer (its mesh stays; only the materials change)
        internal static void Dress(SkinnedMeshRenderer r, int v)
        {
            if (r == null) return;
            v = SpiderLook.Clamp(v);
            var gone = new List<SkinnedMeshRenderer>();
            foreach (var kv in dressed) if (kv.Key == null) gone.Add(kv.Key);
            foreach (var k in gone) dressed.Remove(k);
            int was = LookOf(r);
            dressed[r] = v;
            if (was == v) return;
            if (r.sharedMesh != merged || merged == null) return;      // mid-dissolve (or not ours): SetDissolve puts the right ones on
            Material[] m = MatsFor(v);
            if (m != null) r.sharedMaterials = m;
            Plugin.Dbg("Jumping spider model: [JUMPERLOOK] " + SpiderLook.All[v].Name + " (" + v + ").");
        }

        // the materials of a colouring (index 0 = the model's own)
        private static Material[] MatsFor(int v)
        {
            if (v <= 0 || !painted || mergedMats == null || skinTex == null) return mergedMats;
            Material[] have = lookMats[v];
            if (have != null && have.Length > 0 && have[0] != null) return have;
            try
            {
                Texture2D skinV = SkinFor(v);
                if (skinV == null) return mergedMats;
                var made = new Material[mergedMats.Length];
                for (int i = 0; i < made.Length; i++) made[i] = RecolouredMat(mergedMats[i], v, skinV);
                lookMats[v] = made;
                Plugin.Log.LogInfo("Jumping spider model: [JUMPERLOOK] made the " + SpiderLook.All[v].Name + " colouring (" + skinV.width + " x " + skinV.height + ").");
                return made;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Jumping spider model: [JUMPERLOOK] could not make colouring " + v + " (" + e.Message + "); it keeps the regal one.");
                lookMats[v] = mergedMats;                       // (not tried again)
                return mergedMats;
            }
        }

        // one of the model's materials in a colouring: a copy for the skin and the hair strips, the same one for anything else
        private static Material RecolouredMat(Material src, int v, Texture2D skinV)
        {
            if (src == null) return null;
            Texture picture = src.HasProperty("_BaseColorMap") ? src.GetTexture("_BaseColorMap") : null;
            bool onSkin = picture != null && picture == skinTex, onCards = picture != null && picture == cardTex;
            if (!onSkin && !onCards) return src;                // the eyes, the fangs, the highlights: the same as ever
            Material copy = new Material(src) { name = src.name + " #" + v };
            if (onSkin)
            {
                if (copy.HasProperty("_BaseColorMap")) copy.SetTexture("_BaseColorMap", skinV);
                if (copy.HasProperty("_MainTex")) copy.SetTexture("_MainTex", skinV);
            }
            else if (copy.HasProperty("_BaseColor"))
            {
                Color o = Recolour(SpiderLook.All[v], copy.GetColor("_BaseColor"));   // the strip's colour times the near-white picture
                copy.SetColor("_BaseColor", new Color(o.r, o.g, o.b, 1f));
            }
            return copy;
        }

        // brightness (0..1, by the same weights as the picture's own) to a colour of the gradient
        private static Color Ramp(SpiderLook.Colouring c, float lum)
        {
            lum = Mathf.Clamp01(lum);
            return lum < 0.5f ? Color.Lerp(c.Dark, c.Mid, lum * 2f) : Color.Lerp(c.Mid, c.Light, (lum - 0.5f) * 2f);
        }

        // a colour of the regal model through the gradient (the hair strips' own colours)
        private static Color Recolour(SpiderLook.Colouring c, Color from)
        {
            float lum = 0.299f * from.r + 0.587f * from.g + 0.114f * from.b;
            return Ramp(c, lum);
        }

        // The skin's copy in a colouring: half the size, alpha (the fur) kept, strongly coloured pixels left as they are.
        private static Texture2D SkinFor(int v)
        {
            if (lookSkins[v] != null) return lookSkins[v];
            int mip = skinTex.width > 2048 && skinTex.mipmapCount > 1 ? 1 : 0;
            Color32[] px = skinTex.GetPixels32(mip);
            SpiderLook.Colouring cl = SpiderLook.All[v];
            var lut = new Color32[256];
            for (int i = 0; i < 256; i++) lut[i] = Ramp(cl, i / 255f);
            const int KeepAbove = 60;                      // spread (max - min of r, g, b) from which a pixel counts as already coloured
            for (int i = 0; i < px.Length; i++)
            {
                Color32 p = px[i];
                int hi = p.r > p.g ? (p.r > p.b ? p.r : p.b) : (p.g > p.b ? p.g : p.b);
                int lo = p.r < p.g ? (p.r < p.b ? p.r : p.b) : (p.g < p.b ? p.g : p.b);
                if (hi - lo >= KeepAbove) continue;
                int lum = (p.r * 77 + p.g * 150 + p.b * 29) >> 8;
                Color32 o = lut[lum];
                px[i] = new Color32(o.r, o.g, o.b, p.a);
            }
            var tex = new Texture2D(skinTex.width >> mip, skinTex.height >> mip, TextureFormat.RGBA32, true)
            {
                name = "HungToDry_jumper_skin_" + v, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 8, mipMapBias = skinTex.mipMapBias
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);                         // keeps it readable (the dissolve reads it)
            lookSkins[v] = tex;
            return tex;
        }

        // the dissolve's three materials in a colouring
        private static Material[] DissolveMatsFor(int v)
        {
            if (v <= 0 || !MakeDissolve()) return dissolveMats;
            Material[] have = lookDissolve[v];
            if (have != null && have.Length == 3 && have[0] != null) return have;
            try
            {
                Material donor = SpiderFadePatch.FindDissolveDonor();
                Texture2D skinV = SkinFor(v);
                if (donor == null || skinV == null) return dissolveMats;
                int mip = 0;
                while ((skinV.width >> mip) > 1024 && mip < skinV.mipmapCount - 1) mip++;
                Color32[] sp = skinV.GetPixels32(mip);
                System.Random rnd = new System.Random(12345);   // the same pattern as the regal one
                for (int i = 0; i < sp.Length; i++) sp[i].a = (byte)rnd.Next(0, 256);
                Texture2D speck = new Texture2D(skinV.width >> mip, skinV.height >> mip, TextureFormat.RGBA32, false)
                {
                    name = "HungToDry_jumper_speckle_" + v, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point
                };
                speck.SetPixels32(sp);
                speck.Apply(false, false);
                Texture2D flat = SpiderFadePatch.FlatMask("HungToDry_jumper_flatmask_" + v);
                var made = new Material[3];
                for (int i = 0; i < made.Length; i++)
                {
                    Material src = mergedMats[i];
                    float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.5f;
                    made[i] = SpiderFadePatch.DissolveFrom(donor, src.name + " #" + v + " (dissolve)", speck, flat, smooth);
                }
                lookDissolve[v] = made;
                return made;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Jumping spider model: [JUMPERLOOK] no dissolve in colouring " + v + " (" + e.Message + ").");
                return dissolveMats;
            }
        }
    }
}
