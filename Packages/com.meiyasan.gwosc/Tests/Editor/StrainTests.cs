using System;
using NUnit.Framework;

namespace Gwosc.Tests
{
    public class StrainTests
    {
        [Test]
        public void TheFourierTransformGoesThereAndBack()
        {
            var re = new double[64]; var im = new double[64];
            for (int i = 0; i < 64; i++) re[i] = Math.Sin(2 * Math.PI * 5 * i / 64.0) + 0.3 * i % 7;
            var was = (double[])re.Clone();
            GwoscStrain.Fft(re, im, false);
            GwoscStrain.Fft(re, im, true);
            for (int i = 0; i < 64; i++) Assert.AreEqual(was[i], re[i], 1e-9);
            // A sine of 5 cycles is at the fifth frequency.
            var s = new double[64]; var z = new double[64];
            for (int i = 0; i < 64; i++) s[i] = Math.Sin(2 * Math.PI * 5 * i / 64.0);
            GwoscStrain.Fft(s, z, false);
            Assert.AreEqual(32.0, Math.Sqrt(s[5] * s[5] + z[5] * z[5]), 1e-9);
        }

        [Test]
        public void TheShortFilesAreFoundInTheVersionsThatHaveThem()
        {
            const string events = "{\"name\":\"GW150914\",\"versions\":[{\"version\":1,\"catalog\":\"O1_O2-Preliminary\",\"detail_url\":\"https://gwosc.org/api/v2/event-versions/GW150914-v1\"},{\"version\":3,\"catalog\":\"GWTC-1-confident\",\"detail_url\":\"https://gwosc.org/api/v2/event-versions/GW150914-v3\"}]}";
            var versions = GwoscStrain.Versions(events);
            Assert.AreEqual(2, versions.Count);
            Assert.AreEqual("https://gwosc.org/api/v2/event-versions/GW150914-v3/strain-files", versions[1], "the latest last");
            const string page = "{\"next\":null,\"results\":[" +
                "{\"gps_start\":1126259447,\"detector\":\"H1\",\"sample_rate_kHz\":16,\"duration\":32,\"file_format\":\"TXT\",\"download_url\":\"https://x/H-H1_GWOSC_16KHZ_R1-1126259447-32.txt.gz\"}," +
                "{\"gps_start\":1126259447,\"detector\":\"H1\",\"sample_rate_kHz\":4,\"duration\":32,\"file_format\":\"HDF\",\"download_url\":\"https://x/H-H1_GWOSC_4KHZ_R1-1126259447-32.hdf5\"}," +
                "{\"gps_start\":1126259447,\"detector\":\"H1\",\"sample_rate_kHz\":4,\"duration\":32,\"file_format\":\"TXT\",\"download_url\":\"https://x/H-H1_GWOSC_4KHZ_R1-1126259447-32.txt.gz\"}," +
                "{\"gps_start\":1126257415,\"detector\":\"L1\",\"sample_rate_kHz\":4,\"duration\":4096,\"file_format\":\"TXT\",\"download_url\":\"https://x/L-L1_GWOSC_4KHZ_R1-1126257415-4096.txt.gz\"}]}";
            Assert.AreEqual("https://x/H-H1_GWOSC_4KHZ_R1-1126259447-32.txt.gz", GwoscStrain.ShortFile(page, "H1"), "4 kHz, 32 s, text");
            Assert.IsNull(GwoscStrain.ShortFile(page, "L1"), "no 4096 s file");
        }

        [Test]
        public void AModelHiddenInNoiseIsFoundWhitenedAndFitted()
        {
            // 32 s of coloured noise at 4096 Hz (white noise and a low rumble, larger than it but under the band), and in it the model of GW150914,
            // its peak 20 ms later than the scene says and its phase turned: the whitening, the shift and the fit find it.
            const int rate = 4096, n = 32 * rate;
            var binary = new GwBinary(36.2 * 1.09, 29.1 * 1.09, 410, false);
            double gps = 1000000016.0, start = 1000000000.0, arrival = 0.003, late = 0.020;
            var random = new Random(7);
            var raw = new float[n];
            double rumble = 0;
            for (int i = 0; i < n; i++)
            {
                double g = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                rumble = 0.9995 * rumble + 0.02 * g;   // (strong, but under the band, as the ground's is)
                double t = start + i / (double)rate - gps - arrival - late;
                double h = t > -1.5 && t < 0.2 ? 0.9 * binary.Amplitude(t) / binary.PeakAmplitude * Math.Cos(binary.Phase(t) + 1.1) : 0.0;
                raw[i] = (float)(0.25 * g + rumble + h);
            }
            var c = GwoscStrain.Clean("H1", "test", raw, start, rate, gps, arrival,
                t => binary.Strain(t), t => binary.Amplitude(t) * Math.Sin(binary.Phase(t)), -1.5, 30f, 350f, -0.5, 0.02, 0.06, -1.0, 0.5);
            Assert.AreEqual(late, c.shift, 0.002, "moved onto the model");
            Assert.Greater(c.clarity, 3f, "the chirp stands out of the whitened noise");
            int peak = 0; for (int i = 1; i < c.model.Length; i++) if (Math.Abs(c.model[i]) > Math.Abs(c.model[peak])) peak = i;
            Assert.AreEqual(1f, Math.Abs(c.model[peak]), 1e-4f, "the fitted model's peak is 1");
            Assert.AreEqual(arrival, c.x[peak], 0.01, "at the detector's arrival in the scene's time");
        }
    }
}
