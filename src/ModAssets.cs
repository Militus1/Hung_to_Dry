// Where the spider and burrow model files (the .obj, parts .txt and skin/card .png) are read from: first the AssetBundle of that
// spider (htd_jumper, htd_tarantula, htd_orbweaver, htd_trapdoor, next to the mod's DLL; built in Unity, see
// unity\HtdEyeShader HtdModels.Build), and if the bundle or the file in it is missing, the loose file of the same name next to the
// DLL (how the files were shipped before, and how a model under work is tried out). Each file is a TextAsset in the bundle, named
// like the file; PNGs are the same PNG bytes as before, so the pictures load exactly as they did.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class ModAssets
    {
        private static readonly Dictionary<string, AssetBundle> bundles = new Dictionary<string, AssetBundle>();
        private static string dir;

        private static string BundleOf(string file)
        {
            if (file.StartsWith("jumper_")) return "htd_jumper";
            if (file.StartsWith("tarantula_")) return "htd_tarantula";
            if (file.StartsWith("orbweaver_")) return "htd_orbweaver";
            if (file.StartsWith("ogre_")) return "htd_ogre";
            if (file.StartsWith("trapdoor_spider") || file.StartsWith("trapdoor_parts") || file.StartsWith("trapdoor_skin") || file == "trapdoor_burrow.obj" || file == "trapdoor_hinge.png" || file.StartsWith("trapdoor_lid_top") || file.StartsWith("trapdoor_lid_underside")) return "htd_trapdoor";   // (the v6 burrow: its model and three pictures)
            return null;        // not packed: loose files only
        }

        private static TextAsset Find(string path)
        {
            string file = Path.GetFileName(path), name = BundleOf(file);
            if (name == null) return null;
            AssetBundle b;
            if (!bundles.TryGetValue(name, out b))
            {
                if (dir == null) dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
                string bf = Path.Combine(dir, name);
                try { b = File.Exists(bf) ? AssetBundle.LoadFromFile(bf) : null; }
                catch (Exception e) { Plugin.Log.LogWarning("Model bundle " + name + " could not be read (" + e.Message + "); loose files are used."); b = null; }
                bundles[name] = b;
                if (b == null) Plugin.Log.LogInfo("Model bundle " + name + " not found next to the mod; loose files are used.");
            }
            return b != null ? b.LoadAsset<TextAsset>(file) : null;
        }

        internal static bool Exists(string path) { return Find(path) != null || File.Exists(path); }
        internal static bool InBundle(string path) { return Find(path) != null; }     // (test check)

        internal static byte[] Bytes(string path)
        {
            TextAsset t = Find(path);
            return t != null ? t.bytes : File.ReadAllBytes(path);
        }

        // exactly like File.ReadAllLines (UTF-8, BOM, \n \r\n \r)
        internal static string[] Lines(string path)
        {
            TextAsset t = Find(path);
            if (t == null) return File.ReadAllLines(path);
            var lines = new List<string>();
            using (var r = new StreamReader(new MemoryStream(t.bytes), Encoding.UTF8))
                for (string line; (line = r.ReadLine()) != null;) lines.Add(line);
            return lines.ToArray();
        }
    }
}
