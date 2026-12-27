// The hiss the jumping spider gives with its threat display (JumpingSpiderThreat.cs). It is made in code, like the model: shaped
// noise (a breathy band of high frequencies with a fast flutter in it, rising quickly and dying away), so no sound file is shipped.
// Every game plays it itself, from the spider, when the spider's mood turns to the display.
// The numbers here (filter frequencies, flutter, envelope) are hand-set by ear; they are not taken from the game.
using System;
using UnityEngine;
using UnityEngine.Audio;

namespace SpiderCocoon
{
    internal static class SpiderHiss
    {
        // tuning (any game), live with the kit: 'set SpiderCocoon.SpiderHiss.Volume 0.6'
        internal static float Volume = 0.85f;
        internal static float Seconds = 1.15f, Attack = 0.05f, Release = 0.45f;
        internal static float LowCut = 2200f, HighCut = 9000f;      // Hz: the band the hiss sits in
        internal static float Flutter = 34f, FlutterDepth = 0.45f;  // Hz and how deep: a rattly, insect-like edge on the breath
        private const int Rate = 44100;

        private static AudioClip clip;
        private static AudioMixerGroup group; private static bool groupSearched;

        // the samples (mono, -1..1); the same every time (fixed seed)
        internal static float[] Samples()
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Seconds * Rate));
            var s = new float[n];
            var rng = new System.Random(5309);
            // two one-pole filters: a high-pass at LowCut and a low-pass at HighCut, run twice each for a steeper band
            float hpA = Mathf.Exp(-2f * Mathf.PI * LowCut / Rate), lpA = Mathf.Exp(-2f * Mathf.PI * HighCut / Rate);
            float lp1 = 0f, lp2 = 0f, hpIn1 = 0f, hpOut1 = 0f, hpIn2 = 0f, hpOut2 = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = (1f - lpA) * x + lpA * lp1; lp2 = (1f - lpA) * lp1 + lpA * lp2;
                float h1 = hpA * (hpOut1 + lp2 - hpIn1); hpIn1 = lp2; hpOut1 = h1;
                float h2 = hpA * (hpOut2 + h1 - hpIn2); hpIn2 = h1; hpOut2 = h2;
                float t = (float)i / Rate;
                float env = 1f;
                if (t < Attack) env = t / Attack;
                else if (t > Seconds - Release) env = Mathf.Clamp01((Seconds - t) / Release);
                env *= env;                                                                 // eased
                float swell = 0.8f + 0.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / Seconds));   // a little louder in the middle
                float flutter = 1f - FlutterDepth * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * Flutter * t));
                s[i] = h2 * env * swell * flutter;
                peak = Mathf.Max(peak, Mathf.Abs(s[i]));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) s[i] *= 0.9f / peak;
            return s;
        }

        private static AudioClip Clip()
        {
            if (clip != null) return clip;
            float[] s = Samples();
            clip = AudioClip.Create("HungToDryJumperHiss", s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        // the game's own mixer group for creature sounds, borrowed from a vanilla enemy, so the game's volume and effects apply as to them
        internal static AudioMixerGroup Group()
        {
            if (groupSearched) return group;
            groupSearched = true;
            try
            {
                foreach (EnemyAI e in Resources.FindObjectsOfTypeAll<EnemyAI>())
                    if (!(e is JumpingSpiderAI) && e.creatureVoice != null && e.creatureVoice.outputAudioMixerGroup != null) { group = e.creatureVoice.outputAudioMixerGroup; break; }
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            Plugin.Dbg("Jumping Spider hiss: mixer group " + (group != null ? group.name : "none found"));
            return group;
        }

        // every game: hiss from this spider's voice
        internal static void Play(AudioSource voice)
        {
            if (voice == null || Volume <= 0f) return;
            try
            {
                if (voice.outputAudioMixerGroup == null) { AudioMixerGroup g = Group(); if (g != null) voice.outputAudioMixerGroup = g; }
                voice.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                voice.PlayOneShot(Clip(), Volume);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the hiss did not play (" + e.Message + ")"); }
        }
    }

    public partial class JumpingSpiderAI
    {
        private bool hissedThisDisplay;

        // every game, from AttackDraw: the display has just begun here
        private void HissDraw()
        {
            bool display = mood == Mood.Threat || mood == Mood.Boo || mood == Mood.Ward || WarnedOf != null || DangerShown
                || (mood == Mood.Latch && stareAt != null && Ward.IsWardTarget(stareAt));   // riding, staring down a web spider
            if (!display) hissedThisDisplay = false;
            else if (!hissedThisDisplay && !isEnemyDead) { hissedThisDisplay = true; SpiderHiss.Play(creatureVoice); }
        }
    }
}
