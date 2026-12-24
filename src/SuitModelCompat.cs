// Model Replacement API (BunyaPineTree, plugin id meow.ModelReplacementAPI) compatibility: suits that swap the whole player model.
// The mod draws its own model as a separate object beside the player (and its own arms for the first-person view), and when the
// player gets a dead body it draws its own ragdoll on top of it and switches the body's own mesh off. Hiding the player's own
// renderers therefore does nothing for those suits: the custom model stood where the player was caught, and the spider hung the
// custom body with no cocoon (seen in game 12 Dec with ThiccCompany). Three rules, checked every frame:
//   a wrapped, living player's replacement model, shadow and arms are switched off (and back on when they are freed);
//   a body the spider has wrapped shows the cocoon, not the replacement ragdoll;
//   when the body a player has is exchanged for another in one go (the hanging stand-in for the real corpse), the replacement
//   ragdoll is thrown away so the mod makes one for the new body.
// The mod's types are looked up by name (no reference to its DLL); without it nothing here does anything.
using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SuitModelCompat
    {
        internal const string Guid = "meow.ModelReplacementAPI";
        private static bool tried;
        private static Type bodyType;
        private static FieldInfo modelField, shadowField, armsField, ragdollField, ragdollOnField;

        private static readonly HashSet<Renderer> Hidden = new HashSet<Renderer>(); // switched off by us, to switch back on
        private static readonly HashSet<Renderer> Wanted = new HashSet<Renderer>(); // to be off this frame
        private static readonly List<Renderer> Found = new List<Renderer>();
        private static readonly List<Renderer> Back = new List<Renderer>();

        // Looked up the first time the ship scene has players: every plugin has loaded by then.
        private static void Resolve()
        {
            tried = true;
            BepInEx.PluginInfo pi;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out pi) || pi == null || pi.Instance == null) return;
            Type t = pi.Instance.GetType().Assembly.GetType("ModelReplacement.BodyReplacementBase", false);
            if (t != null)
            {
                modelField = t.GetField("replacementModel");
                shadowField = t.GetField("replacementModelShadow");
                armsField = t.GetField("replacementViewModel");
                ragdollField = t.GetField("replacementDeadBody");
                ragdollOnField = t.GetField("deadBody");
            }
            if (modelField == null || shadowField == null || armsField == null || ragdollField == null || ragdollOnField == null)
            {
                Plugin.Log.LogWarning("Model Replacement API found, but not its model fields: a custom-model suit may stay visible on a wrapped player.");
                return;
            }
            bodyType = t;
            Plugin.Log.LogInfo("Model Replacement API found: custom-model suits are hidden while their wearer is wrapped.");
        }

        internal static void Tick()
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.allPlayerScripts == null) return;
            if (!tried) Resolve();
            if (bodyType == null) return;

            Wanted.Clear();
            foreach (PlayerControllerB p in sor.allPlayerScripts)
            {
                if (p == null) continue;
                Component suit = p.GetComponent(bodyType);
                if (suit == null) continue;

                if (!p.isPlayerDead && Cocoon.IsCocooned(p))
                {
                    Want(modelField.GetValue(suit) as GameObject);
                    Want(shadowField.GetValue(suit) as GameObject);
                    Want(armsField.GetValue(suit) as GameObject);
                }

                GameObject ragdoll = ragdollField.GetValue(suit) as GameObject;
                if (ragdoll == null) continue;
                GameObject on = ragdollOnField.GetValue(suit) as GameObject;
                GameObject now = p.deadBody != null ? p.deadBody.gameObject : null;
                if (now != null && on != now)
                {
                    UnityEngine.Object.Destroy(ragdoll);
                    ragdollField.SetValue(suit, null);
                    continue;
                }
                if (on == null) continue;
                SkinnedMeshRenderer own = on.GetComponentInChildren<SkinnedMeshRenderer>();
                if (own == null) continue;
                bool wrapped = Webbing.IsWrapped(on.GetComponent<DeadBodyInfo>());
                own.enabled = wrapped; // a wrapped body shows the cocoon; otherwise the suit mod's ragdoll is what's seen
                if (wrapped) Want(ragdoll);
            }

            // switch back on what no longer has to be off (freed, or the object is gone)
            Back.Clear();
            foreach (Renderer r in Hidden)
                if (r == null || !Wanted.Contains(r)) Back.Add(r);
            foreach (Renderer r in Back)
            {
                if (r != null) r.enabled = true;
                Hidden.Remove(r);
            }
        }

        // Does this player wear a custom model right now?
        internal static bool Has(PlayerControllerB p)
        {
            if (!tried) Resolve();
            if (bodyType == null || p == null) return false;
            Component suit = p.GetComponent(bodyType);
            return suit != null && modelField.GetValue(suit) as GameObject != null;
        }

        // The custom-model renderers of a player (their dead body's ragdoll when asked for that).
        internal static void Renderers(PlayerControllerB p, bool ofBody, List<Renderer> into)
        {
            if (bodyType == null) return;
            Component suit = p.GetComponent(bodyType);
            if (suit == null) return;
            FieldInfo[] fields = ofBody ? new[] { ragdollField } : new[] { modelField, shadowField, armsField };
            foreach (FieldInfo f in fields)
            {
                GameObject model = f.GetValue(suit) as GameObject;
                if (model != null) into.AddRange(model.GetComponentsInChildren<Renderer>(true));
            }
        }

        private static void Want(GameObject model)
        {
            if (model == null) return;
            model.GetComponentsInChildren(true, Found);
            foreach (Renderer r in Found)
            {
                if (r.enabled) { r.enabled = false; Hidden.Add(r); }
                if (Hidden.Contains(r)) Wanted.Add(r);
            }
        }
    }
}
