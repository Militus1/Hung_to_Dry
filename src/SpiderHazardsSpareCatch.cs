// Other mods' bunker spider variants carry damage areas of their own (JLL DamageTriggers). With BehaviouralOverride on they
// venom and wrap like our spiders, but their victim can't move away, so those areas killed the very player they had just caught
// (tested 6 Dec, both within seconds, before the wrap finished):
// - Boom Variants' Wangerd drips "AcidGoo" puddles on a timer (CauseOfDeath.Burning, about 10 HP a second with a few puddles);
// - Wesley's Infected Bunker Spider has mold spikes on its head and abdomen (CauseOfDeath.Stabbing, 4 HP every 0.08 s).
// Militus, 6 Dec: "the spider webbing is resistant to the acid goo so the cocooned player is kept safe from it". So a venomed or
// wrapped player takes no burn or stab damage from such an area next to them: an acid goo puddle, or a damage area that is part of a
// bunker spider. Other fire, burn and stab damage (a Butler's knife, a fire hazard), and these areas on anyone else, are unchanged.
// Nothing of Boom's, Wesley's or JLL's is referenced: the areas are recognised by name and by the spider they belong to, so this
// costs nothing when those mods aren't installed.
using System;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.DamagePlayer))]
    internal static class SpiderHazardsSpareCatchPatch
    {
        private const string GooName = "AcidGoo";            // Boom Variants' network prefab (spawned as "AcidGoo(Clone)")
        private const string AreaTypeName = "DamageTrigger"; // JLL's damage area component
        private const float Reach = 3f;                     // a puddle's trigger is about 2 m across; a little slack for where the body sits
        private static readonly Collider[] Hits = new Collider[64];

        private static bool Prefix(PlayerControllerB __instance, CauseOfDeath causeOfDeath, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            try
            {
                if (causeOfDeath != CauseOfDeath.Burning && causeOfDeath != CauseOfDeath.Stabbing) return true;
                if (__instance == null || (!Cocoon.IsVenomed(__instance) && !Cocoon.IsCocooned(__instance))) return true;
                string what = AreaNear(__instance.transform.position);
                if (what == null) return true;
                Plugin.Verbose("Spider hazard (" + what + ") on venomed/wrapped player " + __instance.playerClientId + ": ignored (the webbing resists it).");
                return false;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); return true; }
        }

        // the name of a spider's own damage area within reach, or null
        private static string AreaNear(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at, Reach, Hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i];
                if (c == null) continue;
                Transform root = c.transform.root;
                if (root.name.StartsWith(GooName, StringComparison.Ordinal)) return root.name;
                if (!HasArea(c)) continue;
                SandSpiderAI s = c.GetComponentInParent<SandSpiderAI>();
                if (s != null) return root.name;
            }
            return null;
        }

        private static bool HasArea(Collider c)
        {
            foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>())
                if (b != null && b.GetType().Name == AreaTypeName) return true;
            return false;
        }
    }
}
