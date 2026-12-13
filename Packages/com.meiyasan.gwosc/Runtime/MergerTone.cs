using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// A tone made as it is heard: a sine at <see cref="Frequency"/> hertz, as loud as <see cref="Loudness"/> says,
    /// both followed smoothly so that a change makes no click. The merger's director sets them every frame from the
    /// wave where its clock is, so the chirp is heard rising while the picture runs in slow motion.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MergerTone : MonoBehaviour
    {
        [NonSerialized] public volatile float Frequency = 100f;
        /// <summary>0 to 1: a share of <see cref="Loudest"/> (1, the loudest the tone is ever made).</summary>
        [NonSerialized] public volatile float Loudness;
        /// <summary>Where it is heard, -1 left to 1 right (0: both sides alike): several tones at once are told apart.</summary>
        [NonSerialized] public volatile float Pan;
        /// <summary>How many blocks of sound have been filled (0: the sound is not running).</summary>
        public int Blocks { get; private set; }

        /// <summary>The loudest the tone is ever made, of full scale, whatever is asked: -18 dB. A pure tone held near
        /// its peak, in the slow motion about the merger, is far louder to the ear than music at the same level, and
        /// hurts on headphones. (It was 0.3, -10.5 dB, and the merger hurt the ears.)</summary>
        public const float Loudest = 0.12f;
        /// <summary>Over <see cref="SoftAbove"/> hertz the tone's pitch rises more slowly than the wave's (as its square
        /// root), and it is never made higher than <see cref="Highest"/>. (It was 700 and 1.5 kHz: held in the slow
        /// motion about the merger, a black hole's peak near 700 Hz and two neutron stars' 1.2 to 1.5 kHz were shrill.)</summary>
        public const float SoftAbove = 500f, Highest = 800f;
        /// <summary>Over this many hertz the tone is made quieter as it rises (by the same share), where the ear grows
        /// keener and a pure tone more piercing. (It was <see cref="SoftAbove"/>: the merger, near 500 Hz, still hurt.)</summary>
        public const float QuietAbove = 300f;

        /// <summary>The pitch a wave's frequency is heard at: as it is up to <see cref="SoftAbove"/>, then rising as
        /// its square root (two neutron stars end near 2 kHz, heard at 1 kHz), never over <see cref="Highest"/>.</summary>
        public static float Heard(float hertz) => hertz <= SoftAbove ? hertz : Mathf.Min(Highest, SoftAbove * Mathf.Sqrt(hertz / SoftAbove));

        /// <summary>How loud a tone asked for at a loudness (0 to 1) and a pitch is made, of full scale: that share of
        /// <see cref="Loudest"/>, less as the pitch climbs past <see cref="QuietAbove"/>.</summary>
        public static float Safe(float loudness, float hertz) =>
            Mathf.Clamp01(loudness) * Loudest * (hertz > QuietAbove ? QuietAbove / hertz : 1f);

        double phase;
        float loud, pitch;
        int rate = 48000;

        void OnEnable()
        {
            AudioSettings.OnAudioConfigurationChanged += Changed;
            Begin();
        }

        void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Changed;

        // (Another output - headphones put in, a projector - stops every source and may change the rate: started again.)
        void Changed(bool deviceWasChanged) { if (this != null && isActiveAndEnabled) Begin(); }

        void Begin()
        {
            rate = AudioSettings.outputSampleRate;
            // (A source plays something for its filter to be asked: a second of silence, round and round.)
            var source = GetComponent<AudioSource>();
            var old = source.clip;
            if (old == null || old.name != "Silence" || old.frequency != rate)
            {
                source.Stop();
                source.clip = AudioClip.Create("Silence", rate, 1, rate, false);
                if (old != null && old.name == "Silence") Destroy(old);
            }
            source.loop = true; source.spatialBlend = 0f; source.playOnAwake = false;
            source.Play();
        }

        void OnAudioFilterRead(float[] data, int channels) { Fill(data, channels, rate); Blocks++; }

        /// <summary>The tone added to a block of samples (called by the sound's own thread).</summary>
        public void Fill(float[] data, int channels, int sampleRate)
        {
            float wantPitch = Mathf.Clamp(Heard(Frequency), 20f, Highest), wantLoud = Safe(Loudness, wantPitch);
            if (pitch <= 0f) pitch = wantPitch;
            // (Left and right: a linear pan, both sides whole in the middle as a single tone was.)
            float pan = Mathf.Clamp(Pan, -1f, 1f), left = Mathf.Min(1f, 1f - pan), right = Mathf.Min(1f, 1f + pan);
            // (The loudness followed over 60 ms, no sudden swell; the pitch over 10, so the chirp keeps its shape.)
            float follow = 1f / (0.06f * sampleRate), glide = 1f / (0.01f * sampleRate);
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                loud += (wantLoud - loud) * follow; pitch += (wantPitch - pitch) * glide;
                phase += 2.0 * Math.PI * pitch / sampleRate;
                if (phase > 2.0 * Math.PI) phase -= 2.0 * Math.PI;
                // (Held under the limit sample by sample too: the loudness follows its pitch a moment late.)
                float s = Mathf.Min(loud, Safe(1f, pitch)) * (float)Math.Sin(phase);
                if (channels == 2) { data[i] += s * left; data[i + 1] += s * right; }
                else for (int c = 0; c < channels; c++) data[i + c] += s;
            }
        }
    }
}
