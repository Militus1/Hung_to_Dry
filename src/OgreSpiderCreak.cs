// The creak the ogre-faced spider gives as its warning, before the lunge (OgreSpiderAI, the Tell state). Made in code like the
// jumping spider's hiss, so no sound file is shipped. A creak is friction that sticks and slips: a run of small jerks, each one
// ringing the silk, coming a little faster as the line takes the weight. Every game plays it itself, from the spider.
// It is only a sound: no noise is reported to the game, so it draws no monsters.
using System;
using UnityEngine;
using UnityEngine.Audio;

namespace SpiderCocoon
{
    internal static class OgreCreak
    {
        // tuning (any game), live with the kit: 'set SpiderCocoon.OgreCreak.Volume 0.6'
        internal static float Volume = 0.5f;
        internal static float Seconds = 1f;                          // inside OgreSpiderAI.TellSeconds
        internal static float SlipFrom = 28f, SlipTo = 70f;          // jerks a second, at the start and the end
        private const int Rate = 44100;

        private static AudioClip clip;

        // the samples (mono, -1..1); the same every time (fixed seed)
        internal static float[] Samples()
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Seconds * Rate));
            var s = new float[n];
            var rng = new System.Random(2207);
            // two ringing filters (a low woody one, a higher silky one): y = x + 2r cos(w) y1 - r^2 y2
            float r1 = 0.992f, r2 = 0.985f;
            float c1 = 2f * r1 * Mathf.Cos(2f * Mathf.PI * 620f / Rate), c2 = 2f * r2 * Mathf.Cos(2f * Mathf.PI * 1450f / Rate);
            float a1 = 0f, a2 = 0f, b1 = 0f, b2 = 0f, next = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = t / Seconds, x = 0f;
                if (i >= next)
                {
                    x = 0.6f + 0.4f * (float)rng.NextDouble();
                    float slips = Mathf.Lerp(SlipFrom, SlipTo, k * k);
                    next += Rate / slips * (0.85f + 0.3f * (float)rng.NextDouble());   // uneven, as friction is
                }
                float a = x + c1 * a1 - r1 * r1 * a2; a2 = a1; a1 = a;
                float b = x + c2 * b1 - r2 * r2 * b2; b2 = b1; b1 = b;
                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((Seconds - t) / 0.25f);
                s[i] = (a + 0.5f * b) * env;
                peak = Mathf.Max(peak, Mathf.Abs(s[i]));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) s[i] *= 0.9f / peak;
            return s;
        }

        private static AudioClip Clip()
        {
            if (clip != null) return clip;
            float[] s = Samples();
            clip = AudioClip.Create("HungToDryOgreCreak", s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        // every game: creak from this spider
        internal static void Play(AudioSource source)
        {
            if (source == null || Volume <= 0f) return;
            try
            {
                if (source.outputAudioMixerGroup == null) { AudioMixerGroup g = SpiderHiss.Group(); if (g != null) source.outputAudioMixerGroup = g; }
                source.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                source.PlayOneShot(Clip(), Volume);
                Plugin.Dbg(OgreSpiderAI.LogTag + "warning creak played.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Ogre-faced spider: the creak did not play (" + e.Message + ")"); }
        }
    }
}
