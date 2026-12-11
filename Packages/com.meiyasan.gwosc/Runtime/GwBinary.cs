using System;
using System.Collections.Generic;

namespace Gwosc
{
    /// <summary>One tone of a black hole ringing down: a damped sinusoid.</summary>
    public readonly struct GwTone
    {
        public readonly int L, M, N;
        public readonly double Frequency, DecayTime;
        public GwTone(int l, int m, int n, double frequency, double decayTime) { L = l; M = m; N = n; Frequency = frequency; DecayTime = decayTime; }
        public string Name => $"{L}{M}{N}";
    }

    /// <summary>
    /// Two compact bodies spiralling together, and the gravitational wave they send: a model in closed form, time in
    /// seconds with 0 at the wave's peak. Before it, the leading (quadrupole) order of the inspiral: the wave's
    /// frequency rises as (time left)^(-3/8) at a rate set by the chirp mass alone, its strain as frequency^(2/3). At
    /// the peak the bodies merge (black holes at 0.6 of the ringing frequency, neutron stars when they touch); after
    /// it the remnant rings at its fundamental tone and dies away. Final mass and spin from fits to numerical
    /// relativity for bodies without spin; the tones from Berti, Cardoso and Will's fits (2006). Masses are as
    /// measured at the detector (redshifted), in suns. It is a picture of the signal, not a template to search with:
    /// the scene draws the recorded data and the published template beside it.
    /// </summary>
    public sealed class GwBinary
    {
        /// <summary>G Msun / c^3 in seconds, G Msun / c^2 in km, c in km/s, a megaparsec in km.</summary>
        public const double SunSeconds = 4.925491e-6, SunKm = 1.476625, LightKm = 299792.458, MpcKm = 3.0857e19;

        public readonly double M1, M2, DistanceMpc, StarRadiusKm;
        public readonly bool Neutron;
        public readonly double Total, Eta, ChirpMass, FinalMass, FinalSpin;
        /// <summary>The wave's frequency at its peak and of the remnant's fundamental tone (Hz); that tone's decay time (s).</summary>
        public readonly double PeakFrequency, RingFrequency, RingTime;
        /// <summary>The strain at the peak, and the separation there (km).</summary>
        public readonly double PeakAmplitude, PeakSeparationKm;

        readonly double mc, tau0, x0, blend;

        public GwBinary(double m1, double m2, double distanceMpc, bool neutron = false, double starRadiusKm = 12.0)
        {
            M1 = Math.Max(m1, m2); M2 = Math.Min(m1, m2); DistanceMpc = distanceMpc; Neutron = neutron; StarRadiusKm = starRadiusKm;
            Total = M1 + M2; Eta = M1 * M2 / (Total * Total); ChirpMass = Total * Math.Pow(Eta, 0.6);
            FinalMass = Total * (1.0 - (1.0 - Math.Sqrt(8.0 / 9.0)) * Eta - 0.4333 * Eta * Eta - 0.4392 * Eta * Eta * Eta);
            FinalSpin = Math.Sqrt(12.0) * Eta - 3.871 * Eta * Eta + 4.028 * Eta * Eta * Eta;
            var tone = Tone(2, 2, 0);
            RingFrequency = tone.Frequency; RingTime = tone.DecayTime;
            double peak = 0.6 * RingFrequency;
            if (neutron)
            {
                // (Touching: the orbit's frequency at a separation of the two radii, by Kepler; the wave's is twice it.)
                double a = 2.0 * starRadiusKm / LightKm;
                peak = Math.Min(peak, Math.Sqrt(Total * SunSeconds / (a * a * a)) / Math.PI);
            }
            PeakFrequency = peak;
            mc = ChirpMass * SunSeconds;
            tau0 = 5.0 / 256.0 * Math.Pow(Math.PI * peak, -8.0 / 3.0) * Math.Pow(mc, -5.0 / 3.0);
            x0 = Math.Pow(tau0 / (5.0 * mc), 0.625);
            blend = 0.5 * RingTime;
            PeakAmplitude = AmplitudeAt(peak);
            PeakSeparationKm = SeparationAt(peak);
        }

        /// <summary>How long before the peak the wave is at a frequency (s).</summary>
        public double TimeBefore(double frequency)
            => 5.0 / 256.0 * Math.Pow(Math.PI * frequency, -8.0 / 3.0) * Math.Pow(mc, -5.0 / 3.0) - tau0;

        /// <summary>The wave's frequency (Hz): twice the orbit's.</summary>
        public double Frequency(double t)
        {
            if (t <= 0.0) return Math.Pow(5.0 / (256.0 * (tau0 - t)), 0.375) * Math.Pow(mc, -0.625) / Math.PI;
            return RingFrequency - (RingFrequency - PeakFrequency) * Math.Exp(-t / blend);
        }

        /// <summary>The wave's phase (radians, 0 at the peak): twice the orbit's angle.</summary>
        public double Phase(double t)
        {
            if (t <= 0.0) return 2.0 * (x0 - Math.Pow((tau0 - t) / (5.0 * mc), 0.625));
            return 2.0 * Math.PI * (RingFrequency * t + (RingFrequency - PeakFrequency) * blend * (Math.Exp(-t / blend) - 1.0));
        }

        /// <summary>The strain's size at a time (seen face on).</summary>
        public double Amplitude(double t) => t <= 0.0 ? AmplitudeAt(Frequency(t)) : PeakAmplitude * Math.Exp(-t / RingTime);

        /// <summary>The strain (plus polarisation, face on).</summary>
        public double Strain(double t) => Amplitude(t) * Math.Cos(Phase(t));

        /// <summary>The bodies' separation (km); after the peak, what is left of it as they become one.</summary>
        public double Separation(double t)
        {
            if (t <= 0.0) return SeparationAt(Frequency(t));
            // The plunge takes up where the orbits leave off: it starts at the speed the two were closing at, and
            // gathers from there (a Gaussian's fall), reaching a seventh of the distance in the time the old sudden
            // fall did. (It began ten times faster than the orbits ended: a jolt at the peak.)
            const double h = 1e-5;
            double closing = Math.Max(0.0, (SeparationAt(Frequency(-h)) - PeakSeparationKm) / h) / PeakSeparationKm, fall = 0.75 * blend;
            return PeakSeparationKm * Math.Exp(-closing * t - t * t / (fall * fall));
        }

        double AmplitudeAt(double f) => 4.0 * Math.Pow(ChirpMass * SunKm, 5.0 / 3.0) * Math.Pow(Math.PI * f / LightKm, 2.0 / 3.0) / (DistanceMpc * MpcKm);
        double SeparationAt(double f) => LightKm * Math.Pow(Total * SunSeconds / (Math.PI * f * Math.PI * f), 1.0 / 3.0);

        /// <summary>A black hole's horizon radius (km) for a mass in suns and a spin of 0 to 1.</summary>
        public static double HorizonKm(double mass, double spin = 0.0) => SunKm * mass * (1.0 + Math.Sqrt(Math.Max(0.0, 1.0 - spin * spin)));

        /// <summary>The time of the wave's crest number k (phase 2 pi k; 0 is the peak, negative before it).</summary>
        public double Crest(int k)
        {
            double phase = 2.0 * Math.PI * k;
            if (k <= 0) return tau0 - 5.0 * mc * Math.Pow(x0 - 0.5 * phase, 1.6);
            double t = k / RingFrequency;
            for (int i = 0; i < 30; i++) t -= (Phase(t) - phase) / (2.0 * Math.PI * Frequency(t));
            return t;
        }

        // Berti, Cardoso and Will, Phys. Rev. D 73, 064030 (2006), Tables VIII, IX and X: for each tone (l, m, n),
        // with m from 0 to l (turning with the hole) and n = 0, 1, 2, the dimensionless frequency
        // M omega = f1 + f2 (1 - j)^f3 and the quality factor Q = q1 + q2 (1 - j)^q3, for a spin j from 0 to 0.99.
        // (It knew three rows: every overtone took the (2,2,1)'s and every l = 3 tone the (3,3,0)'s.)
        static readonly Dictionary<(int l, int m, int n), double[]> fits = new()
        {
            [(2, 2, 0)] = new[] { 1.5251, -1.1568, 0.1292, 0.7000, 1.4187, -0.4990 },
            [(2, 2, 1)] = new[] { 1.3673, -1.0260, 0.1628, 0.1000, 0.5436, -0.4731 },
            [(2, 2, 2)] = new[] { 1.3223, -1.0257, 0.1860, -0.1000, 0.4206, -0.4256 },
            [(2, 1, 0)] = new[] { 0.6000, -0.2339, 0.4175, -0.3000, 2.3561, -0.2277 },
            [(2, 1, 1)] = new[] { 0.5800, -0.2416, 0.4708, -0.3300, 0.9501, -0.2072 },
            [(2, 1, 2)] = new[] { 0.5660, -0.2740, 0.4960, -0.1000, 0.4173, -0.2774 },
            [(2, 0, 0)] = new[] { 0.4437, -0.0739, 0.3350, 4.0000, -1.9550, 0.1420 },
            [(2, 0, 1)] = new[] { 0.4185, -0.0768, 0.4355, 1.2500, -0.6359, 0.1614 },
            [(2, 0, 2)] = new[] { 0.3734, -0.0794, 0.6306, 0.5600, -0.2589, 0.3034 },
            [(3, 3, 0)] = new[] { 1.8956, -1.3043, 0.1818, 0.9000, 2.3430, -0.4810 },
            [(3, 3, 1)] = new[] { 1.8566, -1.2818, 0.1934, 0.2274, 0.8173, -0.4731 },
            [(3, 3, 2)] = new[] { 1.8004, -1.2558, 0.2133, 0.0400, 0.5445, -0.4539 },
            [(3, 2, 0)] = new[] { 1.1481, -0.5552, 0.3002, 0.8313, 2.3773, -0.3655 },
            [(3, 2, 1)] = new[] { 1.1226, -0.5471, 0.3264, 0.2300, 0.8025, -0.3684 },
            [(3, 2, 2)] = new[] { 1.0989, -0.5550, 0.3569, 0.1000, 0.4804, -0.3784 },
            [(3, 1, 0)] = new[] { 0.8345, -0.2405, 0.4095, 23.8450, -20.7240, 0.03837 },
            [(3, 1, 1)] = new[] { 0.8105, -0.2342, 0.4660, 8.8530, -7.8506, 0.03418 },
            [(3, 1, 2)] = new[] { 0.7684, -0.2252, 0.5805, 2.1800, -1.6273, 0.1136 },
            [(3, 0, 0)] = new[] { 0.6873, -0.09282, 0.3479, 6.7841, -3.6112, 0.09480 },
            [(3, 0, 1)] = new[] { 0.6687, -0.09155, 0.4021, 2.0075, -0.9930, 0.12297 },
            [(3, 0, 2)] = new[] { 0.6343, -0.08915, 0.5117, 0.9000, -0.3409, 0.2679 },
            [(4, 4, 0)] = new[] { 2.3000, -1.5056, 0.2244, 1.1929, 3.1191, -0.4825 },
            [(4, 4, 1)] = new[] { 2.3000, -1.5173, 0.2271, 0.3000, 1.1034, -0.4703 },
            [(4, 4, 2)] = new[] { 2.3000, -1.5397, 0.2321, 0.1100, 0.6997, -0.4607 },
            [(4, 3, 0)] = new[] { 1.6869, -0.8862, 0.2822, 1.4812, 2.8096, -0.4271 },
            [(4, 3, 1)] = new[] { 1.6722, -0.8843, 0.2923, 0.4451, 0.9569, -0.4250 },
            [(4, 3, 2)] = new[] { 1.6526, -0.8888, 0.3081, 0.2200, 0.5904, -0.4236 },
            [(4, 2, 0)] = new[] { 1.2702, -0.4685, 0.3835, -3.6000, 7.7749, -0.1491 },
            [(4, 2, 1)] = new[] { 1.2462, -0.4580, 0.4139, -1.5000, 2.8601, -0.1392 },
            [(4, 2, 2)] = new[] { 1.2025, -0.4401, 0.4769, -1.5000, 2.2784, -0.1124 },
            [(4, 1, 0)] = new[] { 1.0507, -0.2478, 0.4348, 14.0000, -9.8240, 0.09047 },
            [(4, 1, 1)] = new[] { 1.0337, -0.2439, 0.4695, 4.2000, -2.8399, 0.1081 },
            [(4, 1, 2)] = new[] { 1.0019, -0.2374, 0.5397, 2.2000, -1.4195, 0.1372 },
            [(4, 0, 0)] = new[] { 0.9175, -0.1144, 0.3511, 7.0000, -2.7934, 0.1708 },
            [(4, 0, 1)] = new[] { 0.9028, -0.1127, 0.3843, 2.2000, -0.8308, 0.2023 },
            [(4, 0, 2)] = new[] { 0.8751, -0.1096, 0.4516, 1.2000, -0.4159, 0.2687 },
        };

        /// <summary>Every tone there is a fit for: l from 2 to 4, m from l down to 0, n from 0 to 2.</summary>
        public static IEnumerable<(int l, int m, int n)> Tones
        {
            get
            {
                for (int l = 2; l <= 4; l++)
                    for (int m = l; m >= 0; m--)
                        for (int n = 0; n <= 2; n++) yield return (l, m, n);
            }
        }

        /// <summary>Whether there is a fit for the tone (l, m, n).</summary>
        public static bool HasTone(int l, int m, int n) => fits.ContainsKey((l, m, n));

        /// <summary>A tone of a hole of spin j, without its mass: its frequency times the mass (M omega, in units
        /// where G = c = 1) and its quality factor Q = pi f tau. The fits hold from j = 0 to 0.99.</summary>
        public static (double omega, double q) ToneFit(int l, int m, int n, double spin)
        {
            if (!fits.TryGetValue((l, m, n), out var c)) throw new ArgumentOutOfRangeException(nameof(l), $"No fit for the tone ({l},{m},{n}): l from 2 to 4, m from 0 to l, n from 0 to 2.");
            double x = 1.0 - Math.Clamp(spin, 0.0, 0.99);
            return (c[0] + c[1] * Math.Pow(x, c[2]), c[3] + c[4] * Math.Pow(x, c[5]));
        }

        /// <summary>The remnant's tone (l, m, n): n = 0 the fundamental of its (l, m), 1 and 2 its overtones; its
        /// frequency and decay time from the remnant's mass and spin. See <see cref="Tones"/> for those there are.</summary>
        public GwTone Tone(int l, int m, int n)
        {
            var (omega, q) = ToneFit(l, m, n, FinalSpin);
            double f = omega / (2.0 * Math.PI * FinalMass * SunSeconds);
            return new GwTone(l, m, n, f, q / (Math.PI * f));
        }
    }
}
