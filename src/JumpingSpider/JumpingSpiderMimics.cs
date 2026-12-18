// The Mimics mod (x753, plugin id "x753.Mimics"): its mimic doors pass for the facility's fire-exit doors. The crew's named spider hisses
// at one when it gets close, the same hiss as its threat display, so the crew has a warning. Soft link only: the mod's list of doors
// is looked up by name (no reference to its DLL); without the mod nothing here does anything. The host decides; the hiss reaches the
// other games with the guard's hiss counter (every game plays it itself, from the spider).
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class MimicDoors
    {
        internal const string Guid = "x753.Mimics";
        internal static BepInEx.Configuration.ConfigEntry<bool> Hiss;

        private static bool lookedUp;
        private static FieldInfo allMimicsField;   // Mimics.MimicDoor.allMimics, or null

        // finds the mod's door list once (stays null without the mod)
        private static void LookUpDoorList()
        {
            lookedUp = true;
            BepInEx.PluginInfo pi;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
            System.Type doorType = pi.Instance.GetType().Assembly.GetType("Mimics.MimicDoor");
            if (doorType != null) allMimicsField = doorType.GetField("allMimics", BindingFlags.Public | BindingFlags.Static);
            if (allMimicsField != null) Plugin.Log.LogInfo("Mimics found: the crew's spider hisses at mimic doors.");
            else Plugin.Log.LogInfo("Mimics found, but not its door list: the spider will not hiss at mimic doors.");
        }

        // the live mimic doors of this interior (empty without the mod, or when none spawned)
        internal static IEnumerable<Component> All()
        {
            if (!lookedUp) LookUpDoorList();
            if (allMimicsField == null) yield break;
            IList doors = allMimicsField.GetValue(null) as IList;
            if (doors == null) yield break;
            for (int i = 0; i < doors.Count; i++)
            {
                Component c = doors[i] as Component;
                if (c != null && c.gameObject.activeInHierarchy) yield return c;
            }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal static float MimicHissRange = 6f, MimicHissRest = 8f, MimicDoorRest = 45f;   // metres; seconds between any two hisses; seconds before the same door again
        private float nextMimicLook, mimicHissFree;                                              // host
        private readonly Dictionary<Component, float> mimicHissed = new Dictionary<Component, float>();

        // host, from AttackUpdate: the named spider close to a mimic door hisses at it
        private void MimicWatch()
        {
            if (MimicDoors.Hiss == null || !MimicDoors.Hiss.Value || Time.time < nextMimicLook) return;
            nextMimicLook = Time.time + 0.5f;
            if (isEnemyDead || guardFor != null || InFlight || !SpiderPet.Is(this) || Time.time < mimicHissFree) return;
            foreach (Component door in MimicDoors.All())
            {
                Vector3 to = door.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 3f) continue;
                to.y = 0f;
                if (to.magnitude > MimicHissRange) continue;
                float last;
                if (mimicHissed.TryGetValue(door, out last) && Time.time - last < MimicDoorRest) continue;
                mimicHissed[door] = Time.time; mimicHissFree = Time.time + MimicHissRest;
                guardHiss++; SendMood();
                if (!isEnemyDead) SpiderHiss.Play(creatureVoice);       // (the host does not wait for its own message)
                hissHeard = guardHiss;
                Plugin.Dbg("Jumping Spider: hisses at a mimic door " + to.magnitude.ToString("0.0") + " m away. [HTD-MIMIC]");
                return;
            }
        }
    }
}
