using System;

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

        /// <summary>The remnant's tone (l, m, n): n = 0 the fundamental, 1 its first overtone. Fits for l = m = 2, 3, 4.</summary>
        public GwTone Tone(int l, int m, int n)
        {
            double f1, f2, f3, q1, q2, q3;
            if (l == 2 && n == 0) { f1 = 1.5251; f2 = -1.1568; f3 = 0.1292; q1 = 0.7000; q2 = 1.4187; q3 = -0.4990; }
            else if (l == 2) { f1 = 1.3673; f2 = -1.0260; f3 = 0.1628; q1 = 0.1000; q2 = 0.5436; q3 = -0.4731; }
            else if (l == 3) { f1 = 1.8956; f2 = -1.3043; f3 = 0.1818; q1 = 0.9000; q2 = 2.3430; q3 = -0.4810; }
            else { f1 = 2.3000; f2 = -1.5056; f3 = 0.2244; q1 = 1.1929; q2 = 3.1191; q3 = -0.4825; }
            double spin = 1.0 - Math.Min(FinalSpin, 0.999);
            double f = (f1 + f2 * Math.Pow(spin, f3)) / (2.0 * Math.PI * FinalMass * SunSeconds);
            double q = q1 + q2 * Math.Pow(spin, q3);
            return new GwTone(l, m, n, f, q / (Math.PI * f));
        }
    }
}
