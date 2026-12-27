// Start-up that survives a game update (14 Dec 2026). Harmony's PatchAll is a bare loop: the first patch class it cannot apply
// (a game method or private field renamed by an update) throws, and every patch after it, plus the rest of Awake, was skipped.
// Here each patch class and each start-up step runs on its own, so a failure costs only that part, and one [SELFCHECK] line in
// the log says what did not start.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SpiderCocoon
{
    internal static class SafeStart
    {
        // the game version (GameNetworkManager.gameVersionNum) this build was tested on: raise it after testing on a newer one
        internal const int TestedGameVersion = 81;

        private static readonly List<string> failed = new List<string>();
        internal static IEnumerable<string> FailedParts { get { return failed; } }
        private static int patchClasses;
        private static bool versionLogged;

        internal static void Step(string part, Action step)
        {
            try { step(); }
            catch (Exception e) { Fail(part, "[SELFCHECK] " + part + " failed: " + e); }
        }

        // A group of patches that only work together (PatchGroup.cs): all of it is on, or it says so and stays off.
        internal static bool Group(string part, ref bool on, Action apply)
        {
            Exception e = PatchGroup.Try(ref on, apply);
            if (e != null) Fail(part, "[SELFCHECK] " + part + " is OFF, none of it is used: " + e);
            return e == null;
        }

        // PatchAll, one class at a time. A patch that asks for a field or parameter the game no longer has must be caught BEFORE
        // Harmony sees it: Harmony keeps the failed patch on the method's list, and then every patch on that method fails with it,
        // the ones already applied too (seen in a test, 14 Dec). A missing target method is harmless: nothing gets listed.
        internal static void PatchClasses(Harmony harmony, Assembly assembly)
        {
            foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            {
                try
                {
                    string gone = WhatIsGone(type);
                    if (gone != null) { Warn(type.Name, "[SELFCHECK] patch " + type.Name + " left out: the game has no " + gone + " any more."); continue; }
                    if (harmony.CreateClassProcessor(type).Patch() != null) patchClasses++;   // null = not a patch class
                }
                catch (Exception e) { Fail(type.Name, "[SELFCHECK] patch " + type.Name + " failed: " + e); }
            }
        }

        // the first field or parameter a patch class asks for that its target no longer has, or null
        private static string WhatIsGone(Type type)
        {
            List<HarmonyMethod> onClass = HarmonyMethodExtensions.GetFromType(type);
            if (onClass == null || onClass.Count == 0) return null;
            foreach (MethodInfo patch in AccessTools.GetDeclaredMethods(type))
            {
                bool prefix = IsPatch(patch, "Prefix", typeof(HarmonyPrefix));
                if (!prefix && !IsPatch(patch, "Postfix", typeof(HarmonyPostfix)) && !IsPatch(patch, "Finalizer", typeof(HarmonyFinalizer))) continue;
                List<HarmonyMethod> all = new List<HarmonyMethod>(onClass);
                all.AddRange(HarmonyMethodExtensions.GetFromMethod(patch));
                HarmonyMethod target = HarmonyMethod.Merge(all);
                if (target.declaringType == null || target.methodName == null) continue;
                MethodInfo original = AccessTools.Method(target.declaringType, target.methodName, target.argumentTypes);
                if (original == null) continue;   // Harmony says so itself
                foreach (ParameterInfo p in patch.GetParameters())
                {
                    // a postfix that returns what it takes first is handed the method's result under any name (the wrap routine's)
                    if (!prefix && p.Position == 0 && p.ParameterType == patch.ReturnType) continue;
                    Type have = null;
                    string what;
                    if (p.Name.StartsWith("___"))
                    {
                        string field = p.Name.Substring(3);
                        what = "field " + target.declaringType.Name + "." + field;
                        FieldInfo f = AccessTools.Field(target.declaringType, field);   // only asked whether it is there
                        if (f != null) have = f.FieldType;
                    }
                    else if (p.Name.StartsWith("__")) continue;   // Harmony's own: __instance, __result, __state
                    else
                    {
                        what = "parameter " + p.Name + " on " + target.declaringType.Name + "." + target.methodName;
                        foreach (ParameterInfo o in original.GetParameters())
                            if (o.Name == p.Name) have = o.ParameterType;
                    }
                    if (have == null || !Plain(p.ParameterType).IsAssignableFrom(Plain(have))) return what + " of that type";
                }
            }
            return null;
        }

        // a Harmony patch method, by its name or its attribute
        private static bool IsPatch(MethodInfo method, string name, Type attribute)
        {
            return method.Name == name || method.IsDefined(attribute, false);
        }

        private static Type Plain(Type t) { return t.IsByRef ? t.GetElementType() : t; }

        // a part that did not fail with an exception but could not do its job (a method not found, a rewrite that no longer matches)
        internal static void Warn(string part, string message)
        {
            Note(part);
            Plugin.Log.LogWarning(message);
        }

        // a part that threw
        private static void Fail(string part, string message)
        {
            Note(part);
            Plugin.Log.LogError("[HTD-E078] " + message);
        }

        private static void Note(string part)
        {
            if (failed.Contains(part)) return;   // a rewrite runs again each time another mod patches the same method
            failed.Add(part);
            // the step sound log is only a log; a class name means nothing to a player without a few words around it
            if (part != "spider step sound log") Problems.Report(part.IndexOf(' ') < 0 ? "a game hook (" + part + ")" : part);
        }

        // end of Awake
        internal static void Report()
        {
            if (failed.Count == 0)
                Plugin.Log.LogInfo("[SELFCHECK] Hung to Dry " + Plugin.Version + ": all " + patchClasses + " patch classes and start-up steps are in place.");
            else
                Plugin.Log.LogError("[HTD-E079] [SELFCHECK] Hung to Dry " + Plugin.Version + ": " + failed.Count + " part(s) did not start: " + string.Join(", ", failed)
                    + ". The rest of the mod is running. If the game has just updated, that is the likely cause.");
        }

        // the game's version is only known once the game has started
        internal static void LogGameVersion()
        {
            if (versionLogged || GameNetworkManager.Instance == null) return;
            versionLogged = true;
            int v = GameNetworkManager.Instance.gameVersionNum;
            if (v == TestedGameVersion) Plugin.Log.LogInfo("[SELFCHECK] game version " + v + ", the one this build was tested on.");
            else Plugin.Log.LogWarning("[SELFCHECK] game version " + v + ", but this build was tested on " + TestedGameVersion + " (some mods also change this number).");
        }
    }
}
