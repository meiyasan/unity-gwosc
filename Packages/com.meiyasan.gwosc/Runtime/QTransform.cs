using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// A constant-Q transform of a signal against time, as the spectrograms of LIGO's papers are drawn: at each of
    /// so many frequencies, spaced evenly on a log scale, the signal is taken through a Gaussian window whose width
    /// is <c>q / (2 pi f)</c> (so many cycles at every frequency) and its amplitude there read. A chirp is seen as a
    /// track climbing in frequency up to the merger.
    /// </summary>
    public static class QTransform
    {
        /// <summary>
        /// The amplitude of <paramref name="signal"/> at <paramref name="times"/> evenly spaced times over
        /// <paramref name="from"/> to <paramref name="to"/> (seconds) and <paramref name="frequencies"/> frequencies
        /// from <paramref name="low"/> to <paramref name="high"/> hertz (log spaced): [time, frequency]. A sinusoid of
        /// amplitude A reads A at its own frequency. The signal is sampled at four times the highest frequency, a
        /// little past both ends (a signal not known there should be 0 there).
        /// </summary>
        public static float[,] Amplitude(Func<double, double> signal, double from, double to, int times, double low, double high, int frequencies, double q = 8.0)
        {
            var result = new float[times, frequencies];
            if (times < 2 || frequencies < 2 || to <= from || high <= low || low <= 0.0) return result;
            double rate = 4.0 * high, dt = 1.0 / rate, widest = 3.0 * q / (2.0 * Math.PI * low);
            double start = from - widest;
            int n = (int)Math.Ceiling((to - from + 2.0 * widest) * rate) + 1;
            var x = new double[n];
            for (int i = 0; i < n; i++) x[i] = signal(start + i * dt);
            for (int fi = 0; fi < frequencies; fi++)
            {
                double f = Frequency(fi, frequencies, low, high), sigma = q / (2.0 * Math.PI * f);
                int half = Math.Max(1, (int)Math.Ceiling(3.0 * sigma * rate));
                // (The window and its sum, once per frequency.)
                var w = new double[2 * half + 1]; double sum = 0.0;
                for (int k = -half; k <= half; k++) { double s = k * dt / sigma; w[k + half] = Math.Exp(-0.5 * s * s); sum += w[k + half]; }
                double omega = 2.0 * Math.PI * f;
                for (int ti = 0; ti < times; ti++)
                {
                    double tau = from + (to - from) * ti / (times - 1.0);
                    int centre = (int)Math.Round((tau - start) * rate);
                    double re = 0.0, im = 0.0;
                    for (int k = -half; k <= half; k++)
                    {
                        int at = centre + k;
                        if (at < 0 || at >= n) continue;
                        double v = x[at] * w[k + half], phase = omega * k * dt;
                        re += v * Math.Cos(phase); im -= v * Math.Sin(phase);
                    }
                    result[ti, fi] = (float)(2.0 * Math.Sqrt(re * re + im * im) / sum);
                }
            }
            return result;
        }

        /// <summary>The Qs tried by <see cref="BestQ"/>: 4 to 64, each the last times the square root of 2.</summary>
        public static readonly double[] Qs = { 4.0, 5.66, 8.0, 11.3, 16.0, 22.6, 32.0, 45.3, 64.0 };

        /// <summary>
        /// The Q that shows the signal best, chosen as gwpy's q_transform and the Omega scans choose it: the
        /// transform is made at each Q of <see cref="Qs"/> (each from its own lowest frequency,
        /// <paramref name="lowFor"/>, where a window of that many cycles still fits) and the Q kept is the one whose
        /// loudest tile has the most energy, the tiles' windows being of unit energy: that window matches the
        /// signal best, as a matched filter does. (White noise has the same energy in a tile whatever its Q, so
        /// recorded data are judged alike.) Short windows suit a fast chirp near its merger, long ones a slow one or
        /// a ringing tone. Coarse grids for the choice; the picture is then made at the Q chosen.
        /// (Not over the median of each frequency, as gwpy on long stretches of whitened noise: over a strip a
        /// few windows long, a long burst raised its own median and a Q of 45 was read as 11.)
        /// </summary>
        public static double BestQ(Func<double, double> signal, double from, double to, double high, Func<double, double> lowFor)
        {
            const int times = 96, frequencies = 36;
            double best = Qs[2], most = -1.0;
            foreach (double q in Qs)
            {
                double low = lowFor(q);
                if (high <= low * 2.0) continue;
                var a = Amplitude(signal, from, to, times, low, high, frequencies, q);
                // (A tile's energy with its window of unit energy: the amplitude read here, squared, times the
                // window's length, q / f. The amplitude alone would always favour the shortest window.)
                double loudest = 0.0;
                for (int fi = 0; fi < frequencies; fi++)
                {
                    double length = q / Frequency(fi, frequencies, low, high);
                    for (int ti = 0; ti < times; ti++) loudest = Math.Max(loudest, (double)a[ti, fi] * a[ti, fi] * length);
                }
                if (loudest > most) { most = loudest; best = q; }
            }
            return best;
        }

        /// <summary>The frequency of row <paramref name="i"/> of <paramref name="count"/>, log spaced from <paramref name="low"/> to <paramref name="high"/>.</summary>
        public static double Frequency(int i, int count, double low, double high) => low * Math.Pow(high / low, i / (count - 1.0));

        /// <summary>Where a frequency lies from the bottom (0) to the top (1) of a spectrogram from <paramref name="low"/> to <paramref name="high"/>.</summary>
        public static float Height(double f, double low, double high) => (float)(Math.Log(f / low) / Math.Log(high / low));

        // (Viridis, in five stops: dark blue for nothing, through green, to yellow at the loudest.)
        static readonly Color[] map = { new(0.267f, 0.005f, 0.329f), new(0.229f, 0.322f, 0.546f), new(0.128f, 0.567f, 0.551f), new(0.369f, 0.789f, 0.383f), new(0.993f, 0.906f, 0.144f) };

        /// <summary>A colour for a value from 0 to 1.</summary>
        public static Color Colour(float v)
        {
            v = Mathf.Clamp01(v) * (map.Length - 1);
            int i = Mathf.Min((int)v, map.Length - 2);
            return Color.Lerp(map[i], map[i + 1], v - i);
        }

        /// <summary>The amplitudes as a picture, time across and frequency up, each of the loudest's share in colour
        /// (its square root: the faint early chirp is seen beside the merger).</summary>
        public static Texture2D Picture(float[,] amplitude)
        {
            int nt = amplitude.GetLength(0), nf = amplitude.GetLength(1);
            float most = 1e-12f; foreach (float a in amplitude) most = Mathf.Max(most, a);
            var tex = new Texture2D(nt, nf, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Q-transform" };
            var pixels = new Color32[nt * nf];
            for (int fi = 0; fi < nf; fi++)
                for (int ti = 0; ti < nt; ti++) pixels[fi * nt + ti] = Colour(Mathf.Sqrt(amplitude[ti, fi] / most));
            tex.SetPixels32(pixels); tex.Apply(false);
            return tex;
        }
    }
}
