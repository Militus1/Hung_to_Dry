// The meshes and pictures the mod used to make in code (hats, fetch toy fly, locust, the funnel web's rocks and silk, cobweb fibres, web tufts,
// the orb web), from the htd_props AssetBundle next to the DLL (built in Unity: unity\HtdEyeShader, HtdProps.Build).
using System;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class PropAssets
    {
        private static AssetBundle bundle; private static bool tried;
        internal static bool Load()
        {
            if (bundle != null) return true;
            if (tried) return false;
            tried = true;
            try
            {
                string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "htd_props");
                if (!System.IO.File.Exists(file)) { Plugin.Log.LogWarning("No htd_props file next to the mod: the festive hats, fetch toy, locust and the funnel web's rocks and silk are left out."); Problems.Report("hats, fetch toy and other props"); return false; }
                bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null) { Plugin.Log.LogWarning("htd_props did not load: the festive hats, fetch toy, locust and the funnel web's rocks and silk are left out."); Problems.Report("hats, fetch toy and other props"); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("htd_props could not be read (" + e.Message + ")."); }
            return bundle != null;
        }
        internal static Mesh Mesh(string name) { return Load() ? bundle.LoadAsset<Mesh>(name) : null; }
        internal static Texture2D Texture(string name) { return Load() ? bundle.LoadAsset<Texture2D>(name) : null; }
    }
}
