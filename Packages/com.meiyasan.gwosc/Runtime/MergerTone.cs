using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// A tone made as it is heard: a sine at <see cref="Frequency"/> hertz, as loud as <see cref="Loudness"/> (0 to
    /// 1), both followed smoothly so that a change makes no click. The merger's director sets them every frame from
    /// the wave where its clock is, so the chirp is heard rising while the picture runs in slow motion.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MergerTone : MonoBehaviour
    {
        [NonSerialized] public volatile float Frequency = 100f;
        [NonSerialized] public volatile float Loudness;
        /// <summary>How many blocks of sound have been filled (0: the sound is not running).</summary>
        public int Blocks { get; private set; }

        /// <summary>The loudest the tone is ever made, of full scale, whatever is asked: a pure tone at full scale
        /// hurts, on headphones most of all.</summary>
        public const float Loudest = 0.2f;
        /// <summary>Over this many hertz the tone is made quieter as it rises (by the same share), where the ear is
        /// keenest and a pure tone most piercing; and it is never made higher than <see cref="Highest"/>.</summary>
        public const float SoftAbove = 700f, Highest = 1500f;

        /// <summary>The pitch a wave's frequency is heard at: as it is up to <see cref="SoftAbove"/>, then rising as
        /// its square root (two neutron stars end near 2 kHz, heard at about 1.2 kHz), never over <see cref="Highest"/>.</summary>
        public static float Heard(float hertz) => hertz <= SoftAbove ? hertz : Mathf.Min(Highest, SoftAbove * Mathf.Sqrt(hertz / SoftAbove));

        /// <summary>How loud a tone asked for at a loudness and a pitch is made: never over <see cref="Loudest"/>,
        /// less as the pitch climbs past <see cref="SoftAbove"/>.</summary>
        public static float Safe(float loudness, float hertz) =>
            Mathf.Clamp(loudness, 0f, Loudest) * (hertz > SoftAbove ? SoftAbove / hertz : 1f);

        double phase;
        float loud, pitch;
        int rate = 48000;

        void OnEnable()
        {
            rate = AudioSettings.outputSampleRate;
            // (A source plays something for its filter to be asked: a second of silence, round and round.)
            var source = GetComponent<AudioSource>();
            source.clip = AudioClip.Create("Silence", rate, 1, rate, false);
            source.loop = true; source.spatialBlend = 0f; source.playOnAwake = false;
            source.Play();
        }

        void OnAudioFilterRead(float[] data, int channels) { Fill(data, channels, rate); Blocks++; }

        /// <summary>The tone added to a block of samples (called by the sound's own thread).</summary>
        public void Fill(float[] data, int channels, int sampleRate)
        {
            float wantPitch = Mathf.Clamp(Heard(Frequency), 20f, Highest), wantLoud = Safe(Loudness, wantPitch);
            if (pitch <= 0f) pitch = wantPitch;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                // (Followed over about ten milliseconds.)
                loud += (wantLoud - loud) * 0.002f; pitch += (wantPitch - pitch) * 0.002f;
                phase += 2.0 * Math.PI * pitch / sampleRate;
                if (phase > 2.0 * Math.PI) phase -= 2.0 * Math.PI;
                // (Held under the limit sample by sample too: the loudness follows its pitch a moment late.)
                float s = Mathf.Min(loud, Safe(Loudest, pitch)) * (float)Math.Sin(phase);
                for (int c = 0; c < channels; c++) data[i + c] += s;
            }
        }
    }
}
