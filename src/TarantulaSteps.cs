// The tarantula's footsteps: one sound as a foot comes down (Militus, 14 Dec 2026: "it is eerily quiet when it moves").
// The bunker spider's own step clips, played deeper (TarantulaFootstepPitch, approved 7 Dec for the earlier tarantula).
// Every game walks the legs itself, so every game hears its own steps: nothing is sent over the network.
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static float StepSoundGap = 0.12f;      // seconds between two step sounds at the least: eight feet would rattle
        internal static float StepSoundVolume = 1f;

        private static SandSpiderAI stepLike;            // the bunker spider whose clips and speaker settings are used
        private AudioSource stepAudio;
        private float nextStepSound, stepLogAt;
        private int stepsHeard;

        private void Footstep()
        {
            if (isEnemyDead || Time.time < nextStepSound) return;
            if (stepLike == null)
                foreach (SandSpiderAI s in Resources.FindObjectsOfTypeAll<SandSpiderAI>())
                    if (s != null && s.footstepAudio != null && s.footstepSFX != null && s.footstepSFX.Length > 0) { stepLike = s; break; }
            if (stepLike == null) return;
            if (stepAudio == null)
            {
                GameObject speaker = new GameObject("Steps"); speaker.transform.SetParent(transform, false);
                stepAudio = speaker.AddComponent<AudioSource>(); stepAudio.playOnAwake = false; stepAudio.spatialBlend = 1f;
                AudioSource from = stepLike.footstepAudio;
                stepAudio.outputAudioMixerGroup = from.outputAudioMixerGroup;     // the game's own mix (volume settings, muffling)
                stepAudio.volume = from.volume; stepAudio.spread = from.spread; stepAudio.dopplerLevel = from.dopplerLevel;
                stepAudio.minDistance = from.minDistance; stepAudio.maxDistance = from.maxDistance; stepAudio.rolloffMode = from.rolloffMode;
                if (from.rolloffMode == AudioRolloffMode.Custom) stepAudio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, from.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }
            nextStepSound = Time.time + StepSoundGap;
            AudioClip clip = stepLike.footstepSFX[UnityEngine.Random.Range(0, stepLike.footstepSFX.Length)];
            stepAudio.pitch = UnityEngine.Random.Range(0.6f, 1.2f) * Mathf.Clamp(Plugin.TarantulaFootstepPitch.Value, 0.3f, 1f);
            float volume = StepSoundVolume * Mathf.Lerp(1f, StalkStepVolume, stalkW);   // creeping low: much quieter
            stepAudio.PlayOneShot(clip, volume);
            WalkieTalkie.TransmitOneShotAudio(stepAudio, clip, volume);

            stepsHeard++;
            if (LegLog && Time.time >= stepLogAt)
            {
                stepLogAt = Time.time + 2f;
                Plugin.Log.LogInfo("[TAISTEP] " + stepsHeard + " step sounds so far; clip " + clip.name + " pitch " + stepAudio.pitch.ToString("0.00") + " volume " + stepAudio.volume.ToString("0.00") + " heard to " + stepAudio.maxDistance.ToString("0") + " m owner=" + IsOwner);
            }
        }
    }
}
