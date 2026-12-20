// The bunker spider's own wrapping motion, read off its "spool" animation clip so another spider can use it: where each of its leg
// targets and its mouth are at any moment of the wrap, in the bunker spider's body space. The clip is sampled on a throw-away copy of
// its animated model (no scripts, never shown), once.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpoolBake
    {
        internal const int Frames = 80;
        private static bool tried;
        internal static float Length { get; private set; } = 4.05f;
        private static readonly float[] turned = new float[Frames];   // how far the mouth has rolled by then, degrees
        private static float stillAt = 2.4f;                          // when it stops rolling
        // "FrontLeft" ... -> positions over the clip; "Mouth" -> the mouth target
        internal static readonly Dictionary<string, Vector3[]> Path = new Dictionary<string, Vector3[]>();
        internal static readonly Quaternion[] Mouth = new Quaternion[Frames];
        internal static string Report = "not baked";

        internal static bool Ready { get { Bake(); return Path.Count > 1; } }

        private static void Bake()
        {
            if (tried) return;
            EnemyType type = BunkerSpiderType.Get();
            if (type == null || type.enemyPrefab == null) return;   // try again later
            tried = true;
            GameObject holder = null;
            try
            {
                SandSpiderAI prefab = type.enemyPrefab.GetComponentInChildren<SandSpiderAI>(true);
                // the prefab's own creatureAnimator field is not set: take the model's Animator
                Animator animator = prefab != null && prefab.creatureAnimator != null ? prefab.creatureAnimator : type.enemyPrefab.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null)
                {
                    Report = "no animator: spider " + (prefab != null) + ", animator " + (animator != null) + ", children " + type.enemyPrefab.GetComponentsInChildren<Animator>(true).Length;
                    return;
                }
                StringBuilder names = new StringBuilder();
                AnimationClip clip = null;
                foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                {
                    names.Append(c.name).Append(" (").Append(c.length.ToString("0.00")).Append(" s); ");
                    if (c.name.IndexOf("spool", StringComparison.OrdinalIgnoreCase) >= 0 || c.name.IndexOf("wrap", StringComparison.OrdinalIgnoreCase) >= 0) clip = c;
                }
                if (clip == null) { Report = "no spool clip among: " + names; return; }
                Length = clip.length;
                holder = new GameObject("HungToDry_SpoolBake");
                holder.SetActive(false);
                GameObject copy = UnityEngine.Object.Instantiate(animator.gameObject, holder.transform);
                Dictionary<string, Transform> targets = new Dictionary<string, Transform>();
                foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.EndsWith("Leg_target")) targets[t.name.Substring(0, t.name.Length - "Leg_target".Length)] = t;
                    else if (t.name == "MouthTarget") targets["Mouth"] = t;
                }
                foreach (string k in targets.Keys) Path[k] = new Vector3[Frames];
                for (int i = 0; i < Frames; i++)
                {
                    clip.SampleAnimation(copy, Length * i / (Frames - 1));
                    foreach (KeyValuePair<string, Transform> kv in targets) Path[kv.Key][i] = copy.transform.InverseTransformPoint(kv.Value.position);
                    Transform m; Mouth[i] = targets.TryGetValue("Mouth", out m) ? Quaternion.Inverse(copy.transform.rotation) * m.rotation : Quaternion.identity;
                }
                StringBuilder sb = new StringBuilder("clip '" + clip.name + "' " + Length.ToString("0.00") + " s; clips: " + names + "moves:");
                foreach (KeyValuePair<string, Vector3[]> kv in Path)
                {
                    Vector3 lo = kv.Value[0], hi = kv.Value[0];
                    foreach (Vector3 p in kv.Value) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                    sb.Append(" ").Append(kv.Key).Append(" from ").Append(lo.ToString("F2")).Append(" to ").Append(hi.ToString("F2")).Append(";");
                }
                float step = Length / (Frames - 1);
                for (int i = 1; i < Frames; i++)
                {
                    float d = Quaternion.Angle(Mouth[i - 1], Mouth[i]);
                    turned[i] = turned[i - 1] + d;
                    if (d / step >= 8f) stillAt = i * step;          // the same "it has stopped" test as WrapSpin
                }
                stillAt = Mathf.Min(stillAt, 2.4f);
                Report = sb.Append(" mouth turns ").Append(turned[Frames - 1].ToString("0")).Append(" deg, still from ").Append(stillAt.ToString("0.00")).Append(" s.").ToString();
            }
            catch (Exception e) { Path.Clear(); Report = "failed: " + e; }
            finally { if (holder != null) UnityEngine.Object.Destroy(holder); Plugin.Log.LogInfo("[SPOOLBAKE] " + Report); }
        }

        private static void At(float u, out int i, out float f)
        {
            float x = Mathf.Clamp01(u / Length) * (Frames - 1);
            i = Mathf.Min((int)x, Frames - 2);
            f = x - i;
        }

        // How far the leg target of this pair ("Front", "Tall", ...) has moved from where the wrap found it, u seconds in (metres, x right, z forward).
        internal static Vector3 Moved(string pair, float side, float u)
        {
            Vector3[] p;
            if (!Ready || !Path.TryGetValue(pair + (side < 0f ? "Left" : "Right"), out p)) return Vector3.zero;
            int i; float f; At(u, out i, out f);
            return Vector3.Lerp(p[i], p[i + 1], f) - p[0];
        }

        // How far the body has been rolled u seconds into the wrap, degrees: the mouth's own turning, then the extra rolls the bunker
        // spider's wrap adds once it stops (WrapSpin).
        internal static float RollAt(float u)
        {
            Bake();
            int i; float f; At(u, out i, out f);
            float e = Mathf.Clamp01((u - stillAt) / Mathf.Max(0.3f, Length - stillAt));
            return Mathf.Lerp(turned[i], turned[i + 1], f) + 360f * Plugin.WrapExtraRolls.Value * e * e * (3f - 2f * e);
        }

        internal static string Describe() { Bake(); return Report; }
    }
}
