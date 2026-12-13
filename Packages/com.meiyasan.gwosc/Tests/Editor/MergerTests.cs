using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gwosc.Tests
{
    /// <summary>The merger's model against known numbers: GW150914's chirp, peak and ringing; the detectors' delays; the clock.</summary>
    public class MergerTests
    {
        // GW150914 as measured at the detector: 36.2 and 29.1 suns at redshift 0.09, 410 Mpc.
        static GwBinary Gw150914() => new(36.2 * 1.09, 29.1 * 1.09, 410);

        [Test]
        public void TheChirpIsSetByTheChirpMass()
        {
            var b = Gw150914();
            Assert.AreEqual(30.6, b.ChirpMass, 0.4, "chirp mass at the detector (the paper: about 30 suns)");
            // The frequency rises, ever faster, and the phase's slope is the frequency.
            double last = 0;
            for (double t = -0.3; t < -0.001; t += 0.01) { double f = b.Frequency(t); Assert.Greater(f, last); last = f; }
            foreach (double t in new[] { -0.2, -0.05, -0.005, 0.002, 0.01 })
            {
                double slope = (b.Phase(t + 1e-6) - b.Phase(t - 1e-6)) / 2e-6 / (2.0 * Math.PI);
                Assert.AreEqual(b.Frequency(t), slope, 0.02 * b.Frequency(t), $"at {t}");
            }
            // 35 Hz about a fifth of a second before the peak, as recorded.
            Assert.AreEqual(-0.2, b.TimeBefore(35.0) * -1.0, 0.12);
            Assert.AreEqual(35.0, b.Frequency(-b.TimeBefore(35.0)), 0.01);
        }

        [Test]
        public void ThePeakAndTheRingingAreGw150914s()
        {
            var b = Gw150914();
            Assert.AreEqual(62.0 * 1.09, b.FinalMass, 2.0, "three suns radiated");
            Assert.AreEqual(0.67, b.FinalSpin, 0.03);
            Assert.AreEqual(250.0, b.RingFrequency, 15.0, "the remnant rings near 250 Hz");
            Assert.AreEqual(0.004, b.RingTime, 0.001, "and is gone in 4 ms");
            Assert.That(b.PeakAmplitude, Is.InRange(0.5e-21, 3e-21), "a strain of about 1e-21");
            Assert.That(b.PeakSeparationKm, Is.InRange(250.0, 450.0), "merging about 350 km apart");
            // The overtone is lower and dies sooner; the higher harmonic is higher.
            var fundamental = b.Tone(2, 2, 0); var overtone = b.Tone(2, 2, 1); var high = b.Tone(4, 4, 0);
            Assert.Less(overtone.Frequency, fundamental.Frequency); Assert.Less(overtone.DecayTime, 0.5 * fundamental.DecayTime);
            Assert.Greater(high.Frequency, 1.8 * fundamental.Frequency);
            // Each overtone its own fit: the second is lower and shorter again than the first.
            var second = b.Tone(2, 2, 2);
            Assert.Less(second.Frequency, overtone.Frequency); Assert.Less(second.DecayTime, overtone.DecayTime);
        }

        [Test]
        public void EveryToneOfTheFitsIsThere()
        {
            // l from 2 to 4, m from 0 to l, n from 0 to 2: 3 * (3 + 4 + 5) = 36 tones, each with its own fit.
            int count = 0;
            foreach (var (l, m, n) in GwBinary.Tones) { count++; Assert.IsTrue(GwBinary.HasTone(l, m, n), $"({l},{m},{n})"); }
            Assert.AreEqual(36, count);
            Assert.IsFalse(GwBinary.HasTone(5, 5, 0)); Assert.IsFalse(GwBinary.HasTone(2, 3, 0)); Assert.IsFalse(GwBinary.HasTone(2, 2, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => GwBinary.ToneFit(5, 5, 0, 0.5));
            // A hole that does not turn: the exact tones (Leaver 1985), M omega and Q = Re / (2 Im), within 3 %.
            foreach (var (l, m, n, re, im) in new[] { (2, 2, 0, 0.37367, 0.08896), (2, 2, 1, 0.34671, 0.27391), (3, 3, 0, 0.59944, 0.09270), (4, 4, 0, 0.80918, 0.09416), (2, 0, 0, 0.37367, 0.08896) })
            {
                var (omega, q) = GwBinary.ToneFit(l, m, n, 0.0);
                Assert.AreEqual(re, omega, 0.03 * re, $"({l},{m},{n}) frequency");
                Assert.AreEqual(re / (2.0 * im), q, 0.03 * re / (2.0 * im), $"({l},{m},{n}) Q");
            }
        }

        [Test]
        public void CrestsAreWherThePhaseIsWhole()
        {
            var b = Gw150914();
            foreach (int k in new[] { -8, -3, -1, 0, 1, 3 })
            {
                double t = b.Crest(k);
                Assert.AreEqual(2.0 * Math.PI * k, b.Phase(t), 1e-6, $"crest {k}");
            }
            Assert.Less(b.Crest(-3), b.Crest(-2));
        }

        [Test]
        public void NeutronStarsMergeWhenTheyTouch()
        {
            var b = new GwBinary(1.46 * 1.0098, 1.27 * 1.0098, 40, true);
            Assert.AreEqual(1.188 * 1.0098, b.ChirpMass, 0.01, "GW170817's chirp mass");
            Assert.That(b.PeakFrequency, Is.InRange(1200.0, 2000.0), "touching at well over a kilohertz");
            Assert.AreEqual(24.0, b.PeakSeparationKm, 0.5, "two radii of 12 km");
            Assert.That(b.TimeBefore(30.0), Is.InRange(40.0, 70.0), "about a minute in band from 30 Hz");
        }

        [Test]
        public void ADirectionGivesTheDelaysBack()
        {
            var two = new[] { GwDetectors.Livingston, GwDetectors.Hanford };
            var n = GwDetectors.Travel(two, new[] { 0.0, 0.0069 });
            Assert.AreEqual(1f, n.magnitude, 1e-4f);
            Assert.AreEqual(0.0069, GwDetectors.Arrival(two[1], n) - GwDetectors.Arrival(two[0], n), 2e-5);
            var three = new[] { GwDetectors.Virgo, GwDetectors.Livingston, GwDetectors.Hanford };
            n = GwDetectors.Travel(three, new[] { 0.0, 0.022, 0.025 });
            Assert.AreEqual(1f, n.magnitude, 1e-3f);
            Assert.AreEqual(0.022, GwDetectors.Arrival(three[1], n) - GwDetectors.Arrival(three[0], n), 1e-4);
            Assert.AreEqual(0.025, GwDetectors.Arrival(three[2], n) - GwDetectors.Arrival(three[0], n), 1e-4);
            // Hanford and Livingston: 3,002 km apart, 10 ms of light.
            Assert.AreEqual(3002f, (two[0].Up - two[1].Up).magnitude * GwDetectors.EarthKm, 30f);
        }

        [Test]
        public void TheClockRunsAtItsCurvesSpeed()
        {
            var warp = new SimTimeWarp { speed = SimTimeWarp.Curve((0f, 0.5f), (1f, 0.5f), (1.01f, 0.01f), (2f, 0.01f)), ease = 0f };
            warp.Reset(0.0);
            for (int i = 0; i < 200; i++) warp.Advance(0.01f);   // two real seconds at half speed
            Assert.AreEqual(1.0, warp.Time, 0.02);
            for (int i = 0; i < 300; i++) warp.Advance(0.01f);   // three more at a hundredth
            Assert.AreEqual(1.03, warp.Time, 0.02);
            Assert.AreEqual(0.01f, warp.Speed, 1e-3f);
        }

        [Test]
        public void AnEventFromTheCatalogueIsRead()
        {
            const string json = "{\"events\": {\"GW190521_030229-v4\": {\"commonName\": \"GW190521_030229\", \"mass_1_source\": 98.4, \"mass_1_source_lower\": -21.7, \"mass_2_source\": 57.2, \"luminosity_distance\": 3310.0, \"redshift\": 0.56, \"network_matched_filter_snr\": 14.3, \"strain\": [{\"detector\": \"H1\"}, {\"detector\": \"L1\"}, {\"detector\": \"V1\"}, {\"detector\": \"H1\"}]}}}";
            var e = GwoscCatalog.Parse(json, out _);
            Assert.AreEqual("GW190521_030229", e.name);
            Assert.AreEqual(98.4, e.m1, 1e-9); Assert.AreEqual(57.2, e.m2, 1e-9); Assert.AreEqual(3310.0, e.mpc, 1e-9); Assert.AreEqual(0.56, e.z, 1e-9);
            Assert.AreEqual(new[] { "H1", "L1", "V1" }, e.detectors);
            Assert.IsNull(GwoscCatalog.Parse("{\"events\": {}}", out string why)); Assert.IsNotEmpty(why);
            // The list of catalogues, and a catalogue's events by name.
            Assert.AreEqual(new[] { "GWTC-1-confident", "GWTC-3-confident" }, GwoscCatalog.CatalogueNames("{ \"GWTC-1-confident\": { \"description\": \"a\", \"url\": \"u\" }, \"GWTC-3-confident\": {\"description\": \"b\"} }"));
            Assert.AreEqual(new[] { "GW150914", "GW170817" }, GwoscCatalog.EventNames("{\"events\": {\"GW170817-v3\": {\"commonName\": \"GW170817\"}, \"GW150914-v3\": {\"commonName\": \"GW150914\"}, \"GW150914-v2\": {\"commonName\": \"GW150914\"}}}"));
            // The entry's parameter estimates: the preferred one first, the searches last; one without masses left out.
            const string sets = "{\"events\": {\"X-v1\": {\"commonName\": \"X\", \"mass_1_source\": 30.0, \"mass_2_source\": 20.0, \"luminosity_distance\": 500.0, \"redshift\": 0.1, \"parameters\": {"
                + "\"s_gstlal\": {\"pipeline_type\": \"search\", \"waveform_family\": \"gstlal\", \"is_preferred\": false, \"mass_1_source\": 33.0, \"mass_2_source\": 18.0, \"links\": {\"a\": \"{b}\"}},"
                + "\"pe_b\": {\"pipeline_type\": \"pe\", \"waveform_family\": \"SEOBNRv4PHM\", \"is_preferred\": false, \"mass_1_source\": 31.0, \"mass_2_source\": 19.5, \"luminosity_distance\": 520.0},"
                + "\"s_none\": {\"pipeline_type\": \"search\", \"waveform_family\": \"cwb\", \"is_preferred\": false, \"mass_1_source\": null},"
                + "\"pe_a\": {\"pipeline_type\": \"pe\", \"waveform_family\": \"IMRPhenomXPHM\", \"is_preferred\": true, \"mass_1_source\": 30.0, \"mass_2_source\": 20.0, \"luminosity_distance\": 500.0, \"redshift\": 0.1}"
                + "}, \"strain\": [{\"detector\": \"H1\"}, {\"detector\": \"L1\"}]}}}";
            var x = GwoscCatalog.Parse(sets, out _);
            Assert.AreEqual(3, x.estimates.Count);
            Assert.AreEqual("IMRPhenomXPHM (pe), preferred", x.estimates[0].Label); Assert.AreEqual("SEOBNRv4PHM (pe)", x.estimates[1].Label); Assert.AreEqual("gstlal (search)", x.estimates[2].Label);
            Assert.AreEqual(new[] { "H1", "L1" }, x.detectors);
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Use(x);
                StringAssert.Contains("30 and 20 solar masses", d.About); StringAssert.Contains("IMRPhenomXPHM (pe), preferred", d.About);
                d.Estimate(2);
                StringAssert.Contains("33 and 18 solar masses", d.About); StringAssert.Contains("gstlal (search)", d.About);
                Assert.AreEqual(33.0 * 1.1, d.Binary.M1, 1e-6, "the search's masses, at the event's redshift");
                // The signal's three parts, in order and in their colours.
                d.View(MergerStage.Source);
                Assert.AreEqual(3, d.Rows[0].curves.Count); Assert.AreEqual("Coalescence", d.Rows[0].curves[1].name);
                Assert.Less(d.CoalescenceFrom, 0f); Assert.Greater(d.RingingFrom, 0f);
                Assert.AreEqual("Inspiral", d.PhaseAt(d.From)); Assert.AreEqual("Coalescence", d.PhaseAt(0.0)); Assert.AreEqual("Ringing", d.PhaseAt(d.To));
                d.Use(e);
                Assert.AreEqual("GW190521_030229", d.EventName);
                Assert.AreEqual(3, d.Detectors.Count); Assert.IsTrue(d.DirectionAssumed); Assert.IsFalse(d.HasData);
                foreach (MergerStage s in Enum.GetValues(typeof(MergerStage))) { d.View(s); Assert.Greater(d.Rows.Count, 0, s.ToString()); }
                d.View(MergerStage.Detector); d.Watch(2);
                Assert.AreEqual(1, d.Rows.Count, "one observatory's strip inside it");
                d.Set(MergerEvent.GW150914, MergerStage.Tones);
                Assert.IsFalse(d.useFetched);
                Assert.Less(d.From, -0.03, "the tones' view starts in the inspiral");
                // The tones' list: as long as wanted, each tone shown a curve and a sheet of its own.
                Assert.AreEqual(1 + 3, d.Rows[0].curves.Count, "the wave and its three tones at first");
                Assert.IsTrue(d.AddTone(3, 3, 0)); Assert.IsTrue(d.AddTone(2, 2, 2));
                Assert.IsFalse(d.AddTone(3, 3, 0), "once"); Assert.IsFalse(d.AddTone(5, 5, 0), "no fit");
                d.View(MergerStage.Tones);
                Assert.AreEqual(1 + 5, d.Rows[0].curves.Count);
                int sheets = 0; foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Tone (")) sheets++;
                Assert.AreEqual(5, sheets, "a sheet for each tone");
                // (One sheet is the default now: the row of sheets first, to be seen from further.)
                d.OverlayTones(false);
                float far = d.ViewDistance;
                d.Tone(1, false);
                Assert.AreEqual(1 + 4, d.Rows[0].curves.Count, "a tone hidden is not added into the wave");
                d.OverlayTones(true);
                Assert.Less(d.ViewDistance, far, "laid over the one sheet, the view is near");
                d.RemoveTone(4); d.View(MergerStage.Tones);
                Assert.AreEqual(1 + 3, d.Rows[0].curves.Count);
                d.toneModes = MergerDirector.DefaultTones(); d.OverlayTones(false); d.View(MergerStage.Tones);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void EveryEventOfTheListIsTold()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                Assert.AreEqual(11, d.EventCount);
                for (int i = 0; i < d.EventCount; i++)
                {
                    d.PickAt(i);
                    Assert.AreEqual(i, d.EventIndex); Assert.AreEqual(d.NameAt(i), d.EventName);
                    foreach (MergerStage s in Enum.GetValues(typeof(MergerStage)))
                    {
                        d.View(s);
                        Assert.Less(d.From, d.To, $"{d.EventName} {s}"); Assert.Greater(d.Rows.Count, 0, $"{d.EventName} {s}");
                    }
                    Assert.IsFalse(float.IsNaN(d.Travel.x), d.EventName);
                }
                d.PickAt(-1); Assert.AreEqual(d.EventCount - 1, d.EventIndex, "round and round");
                // Only the two told in full have a button until another is fetched by its name.
                int buttons = 0; for (int i = 0; i < d.EventCount; i++) if (d.ShownAt(i)) buttons++;
                Assert.AreEqual(2, buttons);
                d.Use(new MergerCustom { name = "GW190521", m1 = 1, m2 = 1, mpc = 1 }); Assert.IsTrue(d.ShownAt(6)); Assert.AreEqual(98.4, d.Fetched.m1, 1e-9, "the list's own entry is kept");
                d.Use(new MergerCustom { name = "GW170814", m1 = 1, m2 = 1, mpc = 1, estimates = new System.Collections.Generic.List<MergerEstimate> { new MergerEstimate { name = "a", waveform = "W", pipeline = "pe", preferred = true, m1 = 31, m2 = 25, z = 0.12, mpc = 600 } } });
                Assert.AreEqual(1, d.Fetched.estimates.Count, "the entry there takes the estimates fetched"); Assert.IsFalse(d.DirectionAssumed, "and keeps its delays"); StringAssert.Contains("31 and 25", d.About);
                // GW150914 had the two LIGOs: Virgo, KAGRA and GEO600 stand in grey.
                d.PickAt(0); Assert.AreEqual(3, d.Idle.Count); Assert.AreEqual("V1", d.Idle[0].Code); Assert.AreEqual("K1", d.Idle[1].Code); Assert.AreEqual("G1", d.Idle[2].Code);
                d.PickAt(1); Assert.AreEqual(2, d.Idle.Count, "GW170817 had Virgo");
                // GW170814: Livingston, Hanford 8 ms later, Virgo 14 ms.
                d.PickAt(4); Assert.AreEqual("GW170814", d.EventName); Assert.IsFalse(d.DirectionAssumed);
                Assert.AreEqual(0.008, d.Arrival[1] - d.Arrival[0], 2e-4); Assert.AreEqual(0.014, d.Arrival[2] - d.Arrival[0], 2e-4);
                d.PickAt(8); StringAssert.StartsWith("A black hole and a neutron star", d.About);
                // KAGRA and GEO600 are shown for an event whose entry lists them, and only then.
                d.Use(new MergerCustom { name = "GW-with-five", m1 = 30, m2 = 25, z = 0.1, mpc = 500, detectors = new[] { "H1", "L1", "V1", "K1", "G1" } });
                Assert.AreEqual(5, d.Detectors.Count); Assert.AreEqual("KAGRA", d.Detectors[3].Name); Assert.AreEqual("GEO600", d.Detectors[4].Name);
                d.View(MergerStage.Earth); Assert.AreEqual(5, d.Rows.Count); Assert.AreEqual(0, d.Idle.Count, "all five in use: none in grey");
                Assert.Greater(GwDetectors.Kagra.Up.z, 0.5f, "Japan: east of Greenwich"); Assert.Less(GwDetectors.Hanford.Up.z, -0.5f, "Hanford: west");
                d.events.RemoveAt(d.events.Count - 1); d.PickAt(8);
                // One fetched under a name already there selects that one; a new one is added.
                d.Use(new MergerCustom { name = "GW170814", m1 = 1, m2 = 1, mpc = 1 }); Assert.AreEqual(11, d.EventCount); Assert.IsFalse(d.DirectionAssumed);
                d.Use(new MergerCustom { name = "GW999999", m1 = 20, m2 = 10, z = 0.1, mpc = 500, detectors = new[] { "H1" } }); Assert.AreEqual(12, d.EventCount); Assert.AreEqual("GW999999", d.EventName);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static int Crossings(float[] data, int from, int to, int step = 1)
        {
            int n = 0;
            for (int i = from + step; i < to; i += step) if (data[i] > 0f != data[i - step] > 0f) n++;
            return n;
        }

        [Test]
        public void GpsTimesReadAsUtc()
        {
            // GW150914 (17 leap seconds then) and GW170817 (18), as GWOSC gives them; GW250114 by its name.
            Assert.AreEqual(new System.DateTime(2015, 9, 14, 9, 50, 45, 400, System.DateTimeKind.Utc), GwoscCatalog.Utc(1126259462.4));
            Assert.AreEqual(new System.DateTime(2017, 8, 17, 12, 41, 4, 400, System.DateTimeKind.Utc), GwoscCatalog.Utc(1187008882.4));
            Assert.AreEqual("2025-01-14 08:22:03", GwoscCatalog.Utc(1420878141.0).ToString("yyyy-MM-dd HH:mm:ss"));
        }

        [Test]
        public void TheWaveIsHeardAtItsOwnPitch()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                d.pitch = 1;   // (as it is: the default, 0, has it heard two octaves up)
                const int rate = 44100;
                var sound = d.Sound(rate);
                Assert.That(sound.Length / (float)rate, Is.InRange(0.2f, 1.5f), "GW150914 from 25 Hz: a fraction of a second");
                float most = 0f; foreach (float v in sound) most = Mathf.Max(most, Mathf.Abs(v));
                Assert.That(most, Is.InRange(0.6f, 0.95f));
                // It chirps: the first tenth of a second holds fewer swings than the last before the peak.
                int peak = sound.Length - rate / 10 - (int)(12.0 * d.Binary.RingTime * rate);
                int early = Crossings(sound, 0, rate / 10), late = Crossings(sound, peak - rate / 10, peak);
                Assert.Greater(late, early + 2, $"{early} then {late}");
                Assert.That(early, Is.InRange(4, 9), "25 to 35 Hz: 5 to 7 crossings in a tenth of a second");
                d.pitch = 2;
                Assert.AreEqual(2 * late, Crossings(d.Sound(rate), peak - rate / 10, peak), 2, "an octave up");
                // The tone that follows the picture: 440 Hz fills a second with 880 crossings, and silence stays silent.
                var tone = go.AddComponent<MergerTone>();
                tone.Frequency = 440f; tone.Loudness = 0.5f;
                var block = new float[2 * 48000];
                tone.Fill(block, 2, 48000);
                Assert.AreEqual(880, Crossings(block, 0, block.Length, 2), 3);
                Assert.AreEqual(block[1000], block[1001], "both channels alike");
                // The loudness a share of the limit: half asked, half of it.
                float loudest = 0f; foreach (float x in block) loudest = Mathf.Max(loudest, Mathf.Abs(x));
                Assert.AreEqual(MergerTone.Safe(0.5f, 440f), loudest, 0.005f, "0.5 was asked for (and 440 Hz made a little quieter)");
                // Never loud enough to hurt: whatever is asked, no sample over the limit, and less as the pitch climbs.
                Assert.LessOrEqual(MergerTone.Loudest, 0.15f, "a pure tone held near the merger hurts well under full scale");
                tone.Loudness = 5f;
                var full = new float[2 * 48000]; tone.Fill(full, 2, 48000);
                loudest = 0f; for (int i = full.Length / 2; i < full.Length; i++) loudest = Mathf.Max(loudest, Mathf.Abs(full[i]));
                Assert.LessOrEqual(loudest, MergerTone.Loudest + 1e-4f, "5 was asked for");
                Assert.GreaterOrEqual(loudest, 0.98f * MergerTone.Safe(1f, 440f), "the whole volume reaches the limit (at 440 Hz)");
                tone.Frequency = 9000f; tone.Loudness = 5f;
                var shrill = new float[2 * 48000]; tone.Fill(shrill, 2, 48000);
                loudest = 0f; for (int i = shrill.Length / 2; i < shrill.Length; i++) loudest = Mathf.Max(loudest, Mathf.Abs(shrill[i]));
                Assert.LessOrEqual(loudest, MergerTone.Loudest * MergerTone.QuietAbove / MergerTone.Highest + 1e-3f, "held to the highest and made quiet there");
                Assert.AreEqual(2 * (int)MergerTone.Highest / 2, Crossings(shrill, shrill.Length / 2, shrill.Length, 2), 60, "no higher than the highest");
                tone.Loudness = 0f; var quiet = new float[2 * 48000]; tone.Fill(quiet, 2, 48000);
                Assert.Less(Mathf.Abs(quiet[quiet.Length - 2]), 1e-4f);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void EachEventIsHeardWhereSpeakersPlayIt()
        {
            // Whole octaves up, so that the peak is between 350 and 700 Hz; none for a wave already there or over it.
            Assert.AreEqual(4, MergerDirector.AutoPitch(150.6));
            Assert.AreEqual(16, MergerDirector.AutoPitch(42.8));
            Assert.AreEqual(1, MergerDirector.AutoPitch(1637.5));
            Assert.AreEqual(1, MergerDirector.AutoPitch(430.0));
            Assert.AreEqual(16, MergerDirector.AutoPitch(5.0), "never more than 16 times");
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                Assert.AreEqual(0, d.pitch, "chosen for the event unless asked");
                for (int i = 0; i < d.EventCount; i++)
                {
                    d.PickAt(i);
                    double peak = d.Binary.PeakFrequency, heard = d.HeardPitch * peak;
                    Assert.IsTrue(peak >= 350.0 || (heard >= 350.0 && heard <= 700.0), $"{d.EventName}: {peak:0} Hz heard at {heard:0} Hz");
                    Assert.AreEqual(d.HeardPitch * (float)d.Binary.Frequency(-0.01), d.SoundAt(-0.01).hertz, 1e-3f, d.EventName);
                }
                d.pitch = 1; d.PickAt(0);
                Assert.AreEqual(1, d.HeardPitch, "as it is when asked");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void ANoteHeldInTheSlowMotionIsMadeQuieterAndOneSweptIsNot()
        {
            Assert.AreEqual(MergerDirector.HeldShare, MergerDirector.HeldTarget(0f), 1e-6f, "held still");
            Assert.AreEqual(1f, MergerDirector.HeldTarget(MergerDirector.SweepHeard), 1e-6f, "swept");
            Assert.AreEqual(1f, MergerDirector.HeldTarget(10f), 1e-6f);
            Assert.Less(MergerTone.Highest, 1200f, "two neutron stars are not heard as shrill as 1.5 kHz");
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                foreach (var e in new[] { MergerEvent.GW150914, MergerEvent.GW170817 })
                {
                    d.Set(e, MergerStage.Source);
                    double before = -0.01;
                    // At its own speed the chirp sweeps by; in a slow motion of a thousandth it is held.
                    Assert.Greater(d.Sweep(before, 1f), MergerDirector.SweepHeard, $"{e} at its own speed");
                    Assert.Less(d.Sweep(before, 0.001f), 0.5f * MergerDirector.SweepHeard, $"{e} slowed a thousand times");
                    Assert.Less(MergerDirector.HeldTarget(d.Sweep(before, 0.001f)), 0.75f, $"{e}: made quieter");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheDefaultSoundIsClearlyAudible()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                // From the start of the view: above 100 Hz (it was 29 Hz, under what laptop speakers play) and at least
                // a third of the loudest (it was a tenth of that).
                var (hertz, loudness) = d.SoundAt(d.From);
                float heard = MergerTone.Heard(hertz);
                Assert.GreaterOrEqual(heard, 100f, $"the start of the view, {d.From:0.000} s");
                Assert.GreaterOrEqual(MergerTone.Safe(loudness, heard), 0.33f * MergerTone.Loudest, $"the start of the view, {d.From:0.000} s at {heard:0} Hz");
                (hertz, loudness) = d.SoundAt(0.0);
                float atPeak = MergerTone.Safe(loudness, MergerTone.Heard(hertz));
                Assert.That(atPeak, Is.InRange(0.3f * MergerTone.Loudest, MergerTone.Loudest), "the peak (no louder than the start: it burst out and hurt)");
                // Every event's peak at least a fifth of the loudest (the quietest, a neutron star and a black hole whose peak
                // is heard high, where it is made quieter).
                for (int i = 0; i < d.EventCount; i++)
                {
                    d.PickAt(i);
                    (hertz, loudness) = d.SoundAt(0.0);
                    Assert.GreaterOrEqual(MergerTone.Safe(loudness, MergerTone.Heard(hertz)), 0.2f * MergerTone.Loudest, d.EventName);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void LouderSignalsSoundLouderWithoutBuryingTheRest()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                var heard = new List<(double snr, float share, string name)>();
                for (int i = 0; i < d.EventCount; i++) { d.PickAt(i); heard.Add((d.Snr, d.SnrLoudness, d.EventName)); }
                heard.Sort((a, b) => a.snr.CompareTo(b.snr));
                for (int i = 1; i < heard.Count; i++)
                    Assert.GreaterOrEqual(heard[i].share, heard[i - 1].share, $"{heard[i].name} after {heard[i - 1].name}");
                float least = heard[0].share, most = heard[heard.Count - 1].share;
                Assert.GreaterOrEqual(least, MergerDirector.QuietestShare);
                Assert.LessOrEqual(most / least, 2f, "6 dB from the faintest to the loudest, no more");
                Assert.GreaterOrEqual(heard.Find(h => h.name.StartsWith("GW250114")).share, 0.99f, "the loudest event at the volume asked");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheVolumeIsHeardAllTheWay()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                Assert.AreEqual(1f, d.volume, "the whole volume unless asked");
                float all = d.SoundAt(0.0).loudness;
                d.volume = 0.5f;
                Assert.AreEqual(0.5f * all, d.SoundAt(0.0).loudness, 1e-5f, "the tone");
                // The wave played whole: its loudest sample at the volume times the share of LoudestClip, all the way
                // up (it was held at a quarter whatever the volume).
                var sound = d.Sound(44100);
                float peak = 0f; foreach (float x in sound) peak = Mathf.Max(peak, Mathf.Abs(x));
                float share = d.SnrLoudness;
                d.volume = 0.3f; float low = d.ClipGain(sound, share);
                d.volume = 1f; float high = d.ClipGain(sound, share);
                Assert.AreEqual(0.3f, low / high, 1e-4f, "the clip");
                Assert.AreEqual(share * MergerDirector.LoudestClip, peak * high, 1e-4f);
                // The recording: at the volume, with no share by the signal to noise.
                Assert.AreEqual(MergerDirector.LoudestClip, peak * d.ClipGain(sound, 1f), 1e-4f);
                // A volume set over 1 (from a script, not the slider) is still held at the limit.
                d.volume = 5f;
                Assert.LessOrEqual(peak * d.ClipGain(sound, 1f), MergerDirector.LoudestClip + 1e-4f);
                Assert.LessOrEqual(MergerTone.Safe(d.SoundAt(0.0).loudness, 600f), MergerTone.Loudest + 1e-6f);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheStoryBuildsItsViews()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                foreach (MergerEvent e in Enum.GetValues(typeof(MergerEvent)))
                    foreach (MergerStage s in Enum.GetValues(typeof(MergerStage)))
                    {
                        d.Set(e, s);
                        Assert.Less(d.From, d.To, $"{e} {s}");
                        Assert.Greater(d.Rows.Count, 0, $"{e} {s}");
                        Assert.AreEqual(d.From, d.T, 1e-9);
                        foreach (var row in d.Rows) foreach (var c in row.curves) Assert.AreEqual(c.x.Length, c.y.Length);
                    }
                d.Set(MergerEvent.GW170817, MergerStage.Earth);
                Assert.AreEqual(3, d.Detectors.Count);
                Assert.AreEqual(0.025, d.Arrival[2] - d.Arrival[0], 1e-4);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void ACataloguesNameIsReadable()
        {
            Assert.AreEqual("GWTC-3 (confident)", MergerHud.Readable("GWTC-3-confident"));
            Assert.AreEqual("GWTC-1 (marginal)", MergerHud.Readable("GWTC-1-marginal"));
            Assert.AreEqual("O4 Discovery Papers", MergerHud.Readable("O4_Discovery_Papers"));
        }

        [Test]
        public void EachBodyIsDrawnAsWhatItIsAndTheMergerTakesItsTime()
        {
            var go = new GameObject("Merger test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                Assert.IsFalse(d.StarA); Assert.IsFalse(d.StarB);
                Assert.AreEqual(GwBinary.HorizonKm(d.Binary.M1), d.RadiusAKm, 1e-6, "a black hole: its horizon, by its mass");
                Assert.Greater(d.RadiusAKm, d.RadiusBKm, "the heavier one is the larger");
                Assert.Less(d.TouchTime, d.FusedTime, "they touch, then become one");
                // The clock between the two is slower than through the last orbits before them.
                float during = d.warp.speed.Evaluate((float)(0.5 * (d.TouchTime + d.FusedTime))), before = d.warp.speed.Evaluate((float)d.TouchTime - 0.012f);
                // (At FusionPace of it, or slower still where the sinking is short: never faster.)
                Assert.That(during / before, Is.InRange(0.1f, MergerDirector.FusionPace + 0.02f));
                d.Set(MergerEvent.GW170817, MergerStage.Source);
                Assert.IsTrue(d.StarA); Assert.IsTrue(d.StarB);
                Assert.AreEqual(12.0, d.RadiusAKm, 1e-6, "a neutron star: 12 km");
                // Two stars run together in hundredths of a millisecond: the clock still gives them their seconds.
                // Stepped as in Play at 30 frames a second, from the last orbits, where the clock runs far faster.
                d.Seek(-0.003);
                double shown = 0; const float frame = 1f / 30f;
                for (int i = 0; i < 30 * 600 && d.T < d.FusedTime; i++)
                {
                    if (d.T >= d.TouchTime) shown += frame;
                    d.warp.Advance(frame);
                }
                Assert.GreaterOrEqual(shown, 0.9 * MergerDirector.FusionSeconds, "two neutron stars are seen to become one");
                Assert.Less(shown, 3.0 * MergerDirector.FusionSeconds);
                // A black hole and a neutron star: GW200105.
                d.Use(new MergerCustom { name = "GW200105_162426", m1 = 9.1, m2 = 1.91, z = 0.06, mpc = 270, detectors = new[] { "L1", "V1" } });
                Assert.IsFalse(d.StarA); Assert.IsTrue(d.StarB);
                Assert.AreEqual(12.0, d.RadiusBKm, 1e-6);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThePopulationIsReadOnceEachAndLaidRoundTheCircleByRun()
        {
            // Two entries of one event (the later catalogue wins), a marginal one left out, one without masses left out.
            string json = "{\"events\": {" +
                "\"A-v1\": {\"commonName\": \"GW150914\", \"version\": 1, \"catalog.shortName\": \"GWTC-1-confident\", \"GPS\": 1126259462.4, \"mass_1_source\": 35.6, \"mass_2_source\": 30.6, \"network_matched_filter_snr\": 24.4, \"luminosity_distance\": 440.0, \"chi_eff\": -0.01}," +
                "\"A-v3\": {\"commonName\": \"GW150914\", \"version\": 3, \"catalog.shortName\": \"GWTC-2.1-confident\", \"GPS\": 1126259462.4, \"mass_1_source\": 34.6, \"mass_2_source\": 30.0, \"network_matched_filter_snr\": 26.0, \"luminosity_distance\": 470.0, \"chi_eff\": null}," +
                "\"B-v1\": {\"commonName\": \"GW170817\", \"version\": 3, \"catalog.shortName\": \"GWTC-1-confident\", \"GPS\": 1187008882.4, \"mass_1_source\": 1.46, \"mass_2_source\": 1.27, \"network_matched_filter_snr\": 33.0, \"luminosity_distance\": 40.0}," +
                "\"C-v1\": {\"commonName\": \"GW190521\", \"version\": 4, \"catalog.shortName\": \"GWTC-2.1-confident\", \"GPS\": 1242442967.4, \"mass_1_source\": 98.4, \"mass_2_source\": 57.2, \"network_matched_filter_snr\": 14.3, \"luminosity_distance\": 3310.0}," +
                "\"D-v1\": {\"commonName\": \"GW151012\", \"version\": 1, \"catalog.shortName\": \"GWTC-1-marginal\", \"GPS\": 1128678900.4, \"mass_1_source\": 23.0, \"mass_2_source\": 13.0, \"luminosity_distance\": 1000.0}," +
                "\"E-v1\": {\"commonName\": \"GW190403\", \"version\": 1, \"catalog.shortName\": \"GWTC-2.1-confident\", \"GPS\": 1238303737.2, \"mass_1_source\": null, \"mass_2_source\": null, \"luminosity_distance\": 8000.0}}}";
            var events = GwoscCatalog.PopulationOf(json);
            Assert.AreEqual(3, events.Count);
            Assert.AreEqual("GW150914", events[0].name); Assert.AreEqual(470.0, events[0].mpc, "the later catalogue's entry");
            Assert.AreEqual(0, GwoscCatalog.RunOf(events[0].gps)); Assert.AreEqual(1, GwoscCatalog.RunOf(events[1].gps)); Assert.AreEqual(2, GwoscCatalog.RunOf(events[2].gps));
            Assert.AreEqual(-1, GwoscCatalog.RunOf(1150000000));
            // All runs: three sections making the whole circle, none thinner than a twelfth of it; each disc in its own.
            var sections = new System.Collections.Generic.List<MergerPopulation.Section>();
            var dots = MergerPopulation.Place(events, -1, sections);
            Assert.AreEqual(3, sections.Count); Assert.AreEqual(0f, sections[0].from); Assert.AreEqual(360f, sections[2].to, 1e-3f);
            foreach (var s in sections) Assert.GreaterOrEqual(s.to - s.from, 29.9f);
            foreach (var d in dots)
            {
                float angle = Mathf.Atan2(d.at.x, d.at.y) * Mathf.Rad2Deg; if (angle < 0f) angle += 360f;
                var sec = sections.Find(x => x.run == d.run);
                Assert.That(angle, Is.InRange(sec.from, sec.to), d.of.name);
                Assert.LessOrEqual(d.at.magnitude, 0.95f);
            }
            Assert.AreEqual("GW190521", dots[0].of.name, "the heaviest is the largest, and first");
            Assert.Greater(dots.Find(d => d.of.name == "GW190521").at.magnitude, dots.Find(d => d.of.name == "GW170817").at.magnitude, "further out when further away");
            Assert.Greater(dots.Find(d => d.of.name == "GW170817").strength, dots.Find(d => d.of.name == "GW190521").strength, "stronger when heard more clearly");
            // One run alone: the whole circle is its own, and its farthest event is at the rim.
            dots = MergerPopulation.Place(events, 2, sections);
            Assert.AreEqual(1, sections.Count); Assert.AreEqual(360f, sections[0].to);
            Assert.AreEqual(1, dots.Count); Assert.AreEqual(0.94f, dots[0].at.magnitude, 1e-3f);
        }

        [Test]
        public void ABodyIsToldFromItsNumbers()
        {
            // Heard by its waves (no radius): compact, a star under 2.5 suns and a hole over; the hole's kind by spin and charge.
            Assert.AreEqual(BodyKind.NeutronStar, MergerBody.Deduce(1.4));
            Assert.AreEqual(BodyKind.Schwarzschild, MergerBody.Deduce(30));
            Assert.AreEqual(BodyKind.Kerr, MergerBody.Deduce(30, 0, 0.7));
            Assert.AreEqual(BodyKind.ReissnerNordstrom, MergerBody.Deduce(30, 0, 0, 0.5));
            Assert.AreEqual(BodyKind.KerrNewman, MergerBody.Deduce(30, 0, 0.6, 0.5));
            // With its radius: by how compact it is, then by its mass.
            Assert.AreEqual(BodyKind.NeutronStar, MergerBody.Deduce(1.4, 12));
            Assert.AreEqual(BodyKind.WhiteDwarf, MergerBody.Deduce(0.6, 8900));      // (Sirius B's like)
            Assert.AreEqual(BodyKind.RedDwarf, MergerBody.Deduce(0.12, 107000));      // (Proxima's like)
            Assert.AreEqual(BodyKind.SunLike, MergerBody.Deduce(1.0, 695700));
            Assert.AreEqual(BodyKind.BlueStar, MergerBody.Deduce(15, 5.2e6));
            Assert.AreEqual(BodyKind.Schwarzschild, MergerBody.Deduce(10, 29.5));
            // Each kind's own radius gives the kind back, and a hole that spins or is charged has the smaller horizon.
            foreach (var (kind, suns) in new[] { (BodyKind.NeutronStar, 1.4), (BodyKind.WhiteDwarf, 0.8), (BodyKind.RedDwarf, 0.3), (BodyKind.SunLike, 1.1), (BodyKind.BlueStar, 8.0) })
                Assert.AreEqual(kind, MergerBody.Deduce(suns, MergerBody.RadiusKm(kind, suns)), kind.ToString());
            Assert.AreEqual(2 * 1.476625 * 10, MergerBody.HorizonKm(10), 1e-6);
            Assert.Less(MergerBody.HorizonKm(10, 0.9), MergerBody.HorizonKm(10));
            Assert.AreEqual(1.476625 * 10, MergerBody.HorizonKm(10, 0.8, 0.6), 1e-6, "spin and charge together at the most: half the still hole's");
        }

        [Test]
        public void AClickOnTheStripIsAMomentOfTheEvent()
        {
            // A strip from -0.35 s to +0.05 s, 800 wide, the pen at -0.1 s where the clock is at -0.1 s.
            Assert.AreEqual(-0.35, MergerHud.TimeAt(0f, 800f, -0.35f, 0.05f, -0.1f, -0.1), 1e-6, "its left end");
            Assert.AreEqual(0.05, MergerHud.TimeAt(800f, 800f, -0.35f, 0.05f, -0.1f, -0.1), 1e-6, "its right end");
            Assert.AreEqual(-0.15, MergerHud.TimeAt(400f, 800f, -0.35f, 0.05f, -0.1f, -0.1), 1e-6, "its middle");
            Assert.AreEqual(0.05, MergerHud.TimeAt(5000f, 800f, -0.35f, 0.05f, -0.1f, -0.1), 1e-6, "never past its end");
            // A row whose time is the detector's (the pen ahead of the clock by the wave's travel): the same step back.
            Assert.AreEqual(-0.15, MergerHud.TimeAt(400f, 800f, -0.33f, 0.07f, -0.08f, -0.1), 1e-5, "the middle is 0.05 s before the pen");
        }

        [Test]
        public void NamesCloseTogetherAreSetOneOverTheOther()
        {
            var placed = new System.Collections.Generic.List<Rect>();
            Vector2 a = MergerHud.Clear(new Vector2(500f, 300f), 200f, 40f, placed);
            placed.Add(new Rect(a.x - 100f, a.y - 40f, 200f, 40f));
            Vector2 b = MergerHud.Clear(new Vector2(530f, 310f), 200f, 40f, placed);
            Assert.AreEqual(500f - 0f, a.x); Assert.AreEqual(300f, a.y, "the first stays where it hangs");
            Assert.LessOrEqual(b.y, 300f - 40f - 4f + 1e-3f, "the second goes over the first, 4 apart");
            placed.Add(new Rect(b.x - 100f, b.y - 40f, 200f, 40f));
            Vector2 far = MergerHud.Clear(new Vector2(1200f, 300f), 200f, 40f, placed);
            Assert.AreEqual(300f, far.y, "one far away stays where it hangs");
        }

        [Test]
        public void ThePairsNamesStandOnOppositeSidesAllTheWayRound()
        {
            // Two bodies opposite each other round a middle, seen at a slant (an ellipse on the screen): at every
            // angle the two names are clear of both bodies and of each other, and move no more than the bodies do.
            Vector2 middle = new(960f, 540f); const float w = 240f, h = 44f, ra = 30f, rb = 24f;
            Vector2 lastA = default;
            for (int deg = 0; deg <= 360; deg += 3)
            {
                float t = deg * Mathf.Deg2Rad;
                Vector2 dir = new(Mathf.Cos(t) * 90f, Mathf.Sin(t) * 50f), a = middle + dir * 0.45f, b = middle - dir * 0.55f;
                Vector2 la = MergerHud.Beside(a, b, ra, w, h), lb = MergerHud.Beside(b, a, rb, w, h);
                var ra_ = new Rect(la.x - w * 0.5f, la.y - h * 0.5f, w, h); var rb_ = new Rect(lb.x - w * 0.5f, lb.y - h * 0.5f, w, h);
                Assert.IsFalse(ra_.Overlaps(rb_), $"at {deg} degrees the two names overlap");
                Assert.GreaterOrEqual(Vector2.Distance(la, a), ra + 10f); Assert.GreaterOrEqual(Vector2.Distance(lb, b), rb + 10f);
                if (deg > 0) Assert.Less(Vector2.Distance(la, lastA), 25f, $"at {deg} degrees the name jumps");
                lastA = la;
            }
        }

        [Test]
        public void TheTwoCloseInWithoutAJoltAtThePeak()
        {
            foreach (var b in new[] { new GwBinary(36.2, 29.1, 410), new GwBinary(1.46, 1.27, 40, true) })
            {
                // The speed of closing just after the peak is the speed just before it, and the fall goes on down to nothing.
                double h = b.RingTime * 5e-4;   // (a step small against the fall, which for two stars is 0.06 ms)
                double before = (b.Separation(-h) - b.Separation(0)) / h, after = (b.Separation(0) - b.Separation(h)) / h;
                Assert.AreEqual(before, after, 0.2 * before + 1.0, "no jolt at the peak");
                double last = b.Separation(0);
                for (double t = b.RingTime * 0.05; t < 6 * b.RingTime; t += b.RingTime * 0.05) { double s = b.Separation(t); Assert.LessOrEqual(s, last + 1e-9); last = s; }
                Assert.Less(last, 0.02 * b.PeakSeparationKm);
            }
        }

        [Test]
        public void EachObservatoryLiesAsItDoesAndAnswersTheWaveByItsArms()
        {
            foreach (var d in GwDetectors.All)
            {
                // Its arms are along the ground and at right angles to each other (GEO600's are at 94 degrees).
                Assert.AreEqual(0f, Vector3.Dot(d.ArmX, d.Up), 1e-4f, d.Code); Assert.AreEqual(0f, Vector3.Dot(d.ArmY, d.Up), 1e-4f, d.Code);
                Assert.AreEqual(0f, Vector3.Dot(d.ArmX, d.ArmY), d.Code == "G1" ? 0.1f : 1e-3f, d.Code);
                // A wave from overhead, stretching along its x arm: all of it; turned an eighth of a turn: none; a quarter: all, the other way.
                Vector3 x = d.ArmX, y = Vector3.Cross(d.Up, x);
                Assert.AreEqual(1f, d.Response(x, y), d.Code == "G1" ? 0.02f : 1e-3f, d.Code);
                Assert.AreEqual(0f, d.Response((x + y).normalized, (y - x).normalized), d.Code == "G1" ? 0.08f : 1e-3f, d.Code);
                Assert.AreEqual(-1f, d.Response(y, -x), d.Code == "G1" ? 0.02f : 1e-3f, d.Code);
            }
            // North is toward the pole and east is the way the Earth turns.
            Assert.Greater(GwDetectors.Hanford.North.y, 0f);
            Assert.AreEqual(0f, Vector3.Dot(GwDetectors.Hanford.North, GwDetectors.Hanford.East), 1e-5f);
            // Hanford's and Livingston's arms are nearly along each other's (built so, to see the same wave): the
            // two answer a wave from overhead almost alike in size, with opposite signs.
            float h = Vector3.Dot(GwDetectors.Hanford.ArmX, GwDetectors.Livingston.ArmY);
            Assert.Greater(Mathf.Abs(h), 0.85f, "Hanford's x arm along Livingston's y arm");
        }

        [Test]
        public void TheQTransformTakesTheQThatFitsTheSignal()
        {
            // A burst of so many cycles (a sine-Gaussian of that Q) is best seen at about that Q: within a step.
            foreach (double q0 in new[] { 5.66, 45.3 })
            {
                double f0 = 200.0, s0 = q0 / (2.0 * Math.PI * f0);
                Func<double, double> burst = t => Math.Exp(-0.5 * (t / s0) * (t / s0)) * Math.Cos(2.0 * Math.PI * f0 * t);
                double q = QTransform.BestQ(burst, -0.2, 0.2, 1024.0, k => Math.Max(16.0, 2.0 * k / (2.0 * Math.PI * 0.4)));
                Assert.AreEqual(q0, q, q0 * 0.45, $"a burst of Q {q0}");
            }
        }
    }
}
