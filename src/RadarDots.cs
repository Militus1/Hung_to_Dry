// The ship's radar map (9 Dec 2026).
// EnemyDots: the jumping spider is built in code, so it had no map dot. It gets a copy of the bunker spider's own dot (same mesh,
// material and size), lifted to a player dot's height so the map's floor does not cover it. The named pet (Bob) shows a yellow copy of it instead
// of red (green would vanish on the green map), and changes back when it stops being the pet.
// RadarDots: a wrapped player's own dot used to vanish with their hidden body while the stand-in body's dot showed instead. Now,
// while they are wrapped and alive, their own dot stays on and sits under the cocoon, and the stand-in's dot is off, so one dot
// shows. The ship monitor, watching a wrapped player, centres on the cocoon. Once they die the game's own handling applies again.
// Both are drawing only: each game does it by itself from the wrap state it already knows.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class EnemyDots
    {
        internal static Color Friendly = new Color(1f, 0.85f, 0.1f);
        internal static float Lift = 1.4f;   // metres above the feet, as high as a player's dot: lower down the map's floor tiles hid most of it
        private static GameObject source;
        private static Material red, yellow;

        // The bunker spider's map dot, on its prefab among the game's network objects.
        private static GameObject Source()
        {
            if (source != null) return source;
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.NetworkConfig == null || nm.NetworkConfig.Prefabs == null) return null;
            int radar = LayerMask.NameToLayer("MapRadar");
            foreach (NetworkPrefab p in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (p == null || p.Prefab == null || p.Prefab.name != "SandSpider" || p.Prefab.GetComponent<SandSpiderAI>() == null) continue;
                foreach (MeshRenderer r in p.Prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.gameObject.layer == radar && r.name.StartsWith("MapDot")) { source = r.gameObject; red = r.sharedMaterial; break; }
                break;
            }
            if (source == null) Plugin.Log.LogWarning("Radar: the bunker spider's map dot was not found; the jumping spider has no dot.");
            return source;
        }

        internal static Renderer Attach(Transform parent)
        {
            GameObject src = Source();
            if (src == null) return null;
            GameObject dot = UnityEngine.Object.Instantiate(src, parent, false);
            dot.name = "MapDot";
            dot.transform.localPosition = Vector3.up * Lift;
            dot.transform.localRotation = Quaternion.identity;
            Vector3 want = src.transform.lossyScale, has = parent.lossyScale;
            dot.transform.localScale = new Vector3(want.x / has.x, want.y / has.y, want.z / has.z);
            return dot.GetComponent<Renderer>();
        }

        internal static void Tint(Renderer dot, bool friendly)
        {
            if (dot == null || red == null) return;
            if (friendly && yellow == null) yellow = MakeFriendly();
            dot.sharedMaterial = friendly ? yellow : red;
        }

        // A copy of the red dot's material in yellow: every colour it has is swapped, keeping its brightness and alpha.
        private static Material MakeFriendly()
        {
            Material m = new Material(red) { name = "MapDotFriendly" };
            string set = "";
            foreach (string prop in new[] { "_Color", "_BaseColor", "_UnlitColor", "_EmissiveColor", "_EmissionColor" })
            {
                if (!m.HasProperty(prop)) continue;
                Color c = m.GetColor(prop);
                float bright = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                m.SetColor(prop, new Color(Friendly.r * bright, Friendly.g * bright, Friendly.b * bright, c.a));
                set += " " + prop;
            }
            Plugin.Log.LogInfo("Radar: friendly dot made from " + red.name + " (shader " + (red.shader != null ? red.shader.name : "?") + "), colours set:" + (set.Length > 0 ? set : " none"));
            return m;
        }
    }

    internal static class RadarDots
    {
        private sealed class Moved
        {
            public PlayerControllerB P;
            public Transform Dot, Arrow;          // the player's dot, and their direction arrow when it is not part of the dot
            public Vector3 DotLocal, ArrowLocal;  // where they sit on the player, put back afterwards
            public GameObject BodyDot;            // the stand-in body's own dot, switched off meanwhile
            public Vector3 Spot;                  // under the cocoon, this frame
        }
        private static readonly Dictionary<int, Moved> moved = new Dictionary<int, Moved>();
        private static readonly List<int> gone = new List<int>();

        private static Transform DotOf(PlayerControllerB p)
        {
            Transform t = p.mapRadarDotAnimator != null ? p.mapRadarDotAnimator.transform : null;
            return t != p.transform ? t : null;
        }

        // A renderer that draws this player on the radar map: left on when the wrap hides the rest of them.
        internal static bool IsPlayerDot(PlayerControllerB p, Renderer r)
        {
            if (r == p.mapRadarDirectionIndicator || r.gameObject.layer == LayerMask.NameToLayer("MapRadar")) return true;
            Transform dot = DotOf(p);
            return dot != null && r.transform.IsChildOf(dot);
        }

        // The ship monitor's spot for a wrapped, living player (false for anyone else).
        internal static bool SpotOf(PlayerControllerB p, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (p == null) return false;
            Moved m;
            if (!moved.TryGetValue((int)p.playerClientId, out m) || m.P != p) return false;
            spot = m.Spot;
            return true;
        }

        // Every frame, after the wrap has hidden the bodies (CocoonRunner.LateUpdate).
        internal static void Tick()
        {
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                PlayerControllerB p = kv.Value.Player;
                DeadBodyInfo body = kv.Value.StandIn;
                if (p == null || p.isPlayerDead || body == null) continue;
                Moved m;
                if (!moved.TryGetValue(kv.Key, out m))
                {
                    m = new Moved { P = p, Dot = DotOf(p) };
                    if (m.Dot != null) m.DotLocal = m.Dot.localPosition;
                    Transform arrow = p.mapRadarDirectionIndicator != null ? p.mapRadarDirectionIndicator.transform : null;
                    if (arrow != null && arrow != p.transform && (m.Dot == null || !arrow.IsChildOf(m.Dot))) { m.Arrow = arrow; m.ArrowLocal = arrow.localPosition; }
                    moved[kv.Key] = m;
                }
                GameObject bodyDot = body.radarDot != null ? body.radarDot.gameObject : null;
                if (bodyDot != m.BodyDot) { ShowBodyDot(m); m.BodyDot = bodyDot; }
                if (bodyDot != null && bodyDot.activeSelf) bodyDot.SetActive(false);

                m.Spot = Under(body);
                Vector3 shift = m.Spot - p.transform.position;
                if (m.Dot != null) m.Dot.position = p.transform.TransformPoint(m.DotLocal) + shift;
                if (m.Arrow != null) m.Arrow.position = p.transform.TransformPoint(m.ArrowLocal) + shift;
            }

            gone.Clear();
            foreach (KeyValuePair<int, Moved> kv in moved)
            {
                CocoonState s;
                if (!Cocoon.ActiveStates.TryGetValue(kv.Key, out s) || s.Player != kv.Value.P || kv.Value.P == null || kv.Value.P.isPlayerDead || s.StandIn == null)
                    gone.Add(kv.Key);
            }
            foreach (int id in gone) { Restore(moved[id]); moved.Remove(id); }
        }

        // The ground under the cocoon (the cocoon itself when there is none close below, e.g. buried).
        private static Vector3 Under(DeadBodyInfo body)
        {
            Vector3 c = body.bodyParts != null && body.bodyParts.Length > 5 && body.bodyParts[5] != null ? body.bodyParts[5].position : body.transform.position;
            RaycastHit hit;
            if (StartOfRound.Instance != null && Physics.Raycast(c + Vector3.up * 0.1f, Vector3.down, out hit, 10f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.06f;
            return c;
        }

        private static void ShowBodyDot(Moved m)
        {
            if (m.BodyDot != null && !m.BodyDot.activeSelf) m.BodyDot.SetActive(true);   // a body the game has put away hides it again by itself
        }

        private static void Restore(Moved m)
        {
            if (m.Dot != null) m.Dot.localPosition = m.DotLocal;
            if (m.Arrow != null) m.Arrow.localPosition = m.ArrowLocal;
            ShowBodyDot(m);
        }
    }

    // The ship monitor follows a living player's own position: for a wrapped one, the cocoon instead.
    [HarmonyPatch(typeof(ManualCameraRenderer), "MapCameraFocusOnPosition")]
    internal static class RadarFocusPatch
    {
        private static void Prefix(ManualCameraRenderer __instance, ref Vector3 pos)
        {
            try
            {
                PlayerControllerB p = __instance.targetedPlayer;
                Vector3 spot;
                if (p != null && !p.isPlayerDead && RadarDots.SpotOf(p, out spot)) pos = spot;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
        }
    }
}
