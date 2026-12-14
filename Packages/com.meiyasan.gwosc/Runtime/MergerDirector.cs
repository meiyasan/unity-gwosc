using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Gwosc
{
    public enum MergerEvent { GW150914, GW170817 }

    /// <summary>Drawn in the Inspector as a list of the event's observatories, by name, in place of a number.</summary>
    public sealed class ObservatoryAttribute : PropertyAttribute { }

    /// <summary>The story's four views: the pair merging, the wave crossing the Earth, an interferometer feeling it, the remnant's tones.</summary>
    public enum MergerStage { Source, Earth, Detector, Tones }

    /// <summary>How the Tones view lays out the remnant's tones after the merger: each on a sheet of its own, in a row
    /// read as a sum (the full wave = a tone + another + ..., each sheet with the remnant at its middle); all added
    /// on the one sheet, each tone's crests a line in its colour; or each on a grid of its own, the grids laid over one
    /// another in the same place, not added (lifted apart by <see cref="MergerDirector.toneOffset"/>).</summary>
    public enum MergerToneLayout { Sheet, Row, Overlay }

    /// <summary>An event from GWOSC's catalogue: masses at the source (suns), redshift, distance (Mpc), the observatories with data.</summary>
    [System.Serializable]
    public class MergerEstimate
    {
        public string name, pipeline, waveform; public bool preferred;
        public double m1, m2, z, mpc, snr;
        /// <summary>What the panel calls it: the waveform family, the kind of pipeline (pe: parameter estimation; search), and whether GWOSC prefers it.</summary>
        public string Label => (string.IsNullOrEmpty(waveform) ? name : waveform) + (string.IsNullOrEmpty(pipeline) ? "" : $" ({pipeline})") + (preferred ? ", preferred" : "");
    }

    /// <summary>
    /// A tone of the remnant shown in the Tones view: its name (l, m, n), how loud it starts at the wave's peak (of
    /// the peak's height) and its phase then. Its frequency and decay time come from the remnant's mass and spin
    /// (<see cref="GwBinary.Tone"/>); how loud each starts is not measured tone by tone, so it is set here to show it.
    /// There are fits for l from 2 to 4, m from 0 to l, n from 0 to 2: a tone outside them is left out.
    /// </summary>
    [System.Serializable]
    public class MergerToneMode
    {
        [Tooltip("l: 2 to 4. With m, the tone's shape round the hole.")] [Range(2, 4)] public int l = 2;
        [Tooltip("m: 0 to l. The number of arms of its spiral (2: two arms, as the merger's own wave).")] [Range(0, 4)] public int m = 2;
        [Tooltip("n: 0 the fundamental of its (l, m), 1 and 2 its overtones, which die away faster.")] [Range(0, 2)] public int n;
        [Tooltip("How loud it starts at the wave's peak, of the peak's height (set to show it).")] public float loudness = 0.3f;
        [Tooltip("Its phase at the peak, in radians.")] public float phase;
        [Tooltip("Shown in the Tones view, and added into the full wave.")] public bool shown = true;
        public string Name => $"({l},{m},{n})";
        public bool Valid => GwBinary.HasTone(l, m, n);
    }

    /// <summary>An event from GWOSC's catalogue: masses at the source (suns), redshift, distance (Mpc), the observatories with data.</summary>
    [System.Serializable]
    public class MergerCustom
    {
        [Tooltip("The event's parameter estimates from GWOSC, the preferred one first (none: the values below).")] public List<MergerEstimate> estimates = new();
        [Tooltip("Which of them is in use.")] public int estimate;
        public string name; public double m1, m2, z, mpc, snr;
        [Tooltip("When the wave reached the Earth: GPS seconds (0: not known).")] public double gps;
        [Tooltip("How fast each body spins, of the most it can (0: still). GWOSC gives one number for the pair (chi_eff): both take its size.")] [Range(0f, 1f)] public float spin1, spin2;
        [Tooltip("Each body's electric charge, of the most it can (0: none; no measurement gives one: for showing the charged kinds of hole).")] [Range(0f, 1f)] public float charge1, charge2;
        [Tooltip("It has a button of its own in the panel (one fetched by its name gets one).")] public bool shown;
        [Tooltip("The observatories with data (H1, L1, V1); in the order the wave reached them when delays are given.")] public string[] detectors;
        [Tooltip("When each was reached after the first, in seconds (none: where it came from is not known, drawn from overhead).")] public double[] delays;
    }

    /// <summary>One curve of a plot: drawn up to the director's <see cref="MergerDirector.DrawnTo"/>.</summary>
    public class PlotCurve { public string name; public Color colour; public float width = 2f; public float[] x, y; }

    /// <summary>One strip of the plot panel.</summary>
    public class PlotRow
    {
        public string title; public float xMin, xMax, yMax = 1f; public readonly List<PlotCurve> curves = new();
        /// <summary>The recording's short name, as LIGO names its strain channels by detector: "H1 strain".</summary>
        public string name;
        /// <summary>When the wave peaks in this row's time (the merger as this row sees it); NaN: not marked.</summary>
        public float merger = float.NaN;
        /// <summary>The row's signal against time, for its Q-transform (null: none).</summary>
        public System.Func<double, double> signal;
        /// <summary>Its short name on the strip ("H1"), and what it shows in a few words, for the strip's side.</summary>
        public string code, about;
        /// <summary>The observatory it is of (its index in the event's), -1 for none.</summary>
        public int detector = -1;
        /// <summary>Recorded data rather than a model (GWOSC's strain); and its samples a second (0: drawn from a formula).</summary>
        public bool recorded; public int rate;
    }

    /// <summary>
    /// A merger of two black holes or two neutron stars told in four views, on a clock that slows where milliseconds
    /// matter (<see cref="SimTimeWarp"/>): the pair spiralling in on a sheet of space and its wave running out
    /// (<see cref="GwBinary"/>); the wave's crests crossing the Earth at the speed of light and reaching each
    /// observatory in turn (<see cref="GwDetectors"/>), while the strain each recorded is drawn (GW150914: the data and
    /// template of the discovery paper's first figure, from GWOSC); an interferometer whose arms the wave stretches and
    /// squeezes, with the light at its dark port; and the remnant's ringing taken apart into its tones. The panel and
    /// the camera are <see cref="MergerHud"/>'s; everything drawn here is made by the component and not saved.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public class MergerDirector : MonoBehaviour, ISimTransport, IHudClock
    {
        // The game's bar (SimHudBar): pause on the event's own clock, and its back and on buttons go from view to view
        // (the merger, the Earth, the interferometer, the tones, round and round); the strip's own player keeps the
        // steps of the clock: back to the start of the view, repeat, full speed. (Both stepped the clock once: two
        // sets of buttons doing the same thing, and no button for the next view.)
        bool IHudTransport.Playing { get => playing; set => playing = value; }
        bool IHudTransport.CanStepBack => true;
        void IHudTransport.Step(int direction) { if (direction < 0) Previous(); else if (direction > 0) Next(); }
        // (A view over waits for the next to be asked for: the bar's step on is lit in yellow meanwhile.)
        bool IHudTransport.Beckons => Waiting;
        string IHudTransport.StepTip(int direction) => $"{(direction < 0 ? "The view before" : "The next view")}: {ViewName(direction < 0 ? (stage == MergerStage.Source ? MergerStage.Tones : stage - 1) : (stage == MergerStage.Tones ? MergerStage.Source : stage + 1))}";

        /// <summary>A view's name as the side menu writes it.</summary>
        public static string ViewName(MergerStage s) => s switch { MergerStage.Source => "Merger", MergerStage.Earth => "Earth", MergerStage.Detector => "Interferometer", _ => "Tones" };


        // ---- The Learn tour's clock: the view as the viewer sees it go by ----------------------------------------------

        // The tour goes with the views (IHudClock): the one shown, by its stage's name; how far through it the viewer
        // is (the clock's seconds as they pass on the screen, so the slow merger takes its share); its moments by name;
        // the clock put at a part of it. Over: at its end and waiting (neither Repeat nor Auto Advance on), for the
        // tour to play it again or go on.
        string IHudClock.View => stage.ToString();
        float IHudClock.Part => Binary == null ? 0f : ViewedPart(System.Math.Min(T, To));
        bool IHudClock.Over => Binary != null && Finished && !loop && !autoAdvance;
        bool IHudClock.Moment(string name, out float part)
        {
            part = 0f;
            if (!MomentAt(name, out double t)) return false;
            part = ViewedPart(t);
            return true;
        }
        void IHudClock.Seek(float part) { if (Binary != null) Seek(TimeAtPart(part)); }

        /// <summary>
        /// A moment of the view shown, by its name, in its clock's seconds: "merger" (the wave's peak: at the source,
        /// at the Earth's centre, at the observatory looked through), "coalescence" and "ringing" (where the strip
        /// turns blue, then green), "touch" and "one" (the two bodies touching, then sunk into one), "first" and
        /// "last" (the peak at the first and at the last observatory to hear it), or an observatory's code ("L1":
        /// the peak there). False for any other name.
        /// </summary>
        public bool MomentAt(string name, out double t)
        {
            t = 0.0;
            if (Binary == null || string.IsNullOrEmpty(name)) return false;
            // (The Interferometer view's clock is the Earth's centre's: the peak reaches its observatory later.)
            double late = stage == MergerStage.Detector && Arrival != null && detector < Arrival.Length ? Arrival[detector] : 0.0;
            switch (name)
            {
                case "merger": t = late; return true;
                case "coalescence": t = late + CoalescenceFrom; return true;
                case "ringing": t = late + RingingFrom; return true;
                case "touch": t = late + TouchTime; return true;
                case "one": t = late + FusedTime; return true;
                case "first": case "last":
                    if (Arrival == null || Arrival.Length == 0) return false;
                    t = Arrival[0];
                    foreach (double a in Arrival) t = name == "first" ? System.Math.Min(t, a) : System.Math.Max(t, a);
                    return true;
            }
            for (int i = 0; i < detectors.Count && Arrival != null && i < Arrival.Length; i++) if (detectors[i].Code == name) { t = Arrival[i]; return true; }
            return false;
        }

        /// <summary>The code of the first (or last) observatory the wave reaches (null: none).</summary>
        public string ArrivalCode(bool first)
        {
            if (Arrival == null || Arrival.Length == 0 || detectors.Count == 0) return null;
            int k = 0;
            for (int i = 1; i < Arrival.Length && i < detectors.Count; i++) if (first ? Arrival[i] < Arrival[k] : Arrival[i] > Arrival[k]) k = i;
            return detectors[k].Code;
        }

        /// <summary>How far through the view a time of its clock is, 0 at <see cref="From"/>, 1 at <see cref="To"/>, in
        /// the time the viewer sees pass: the clock's seconds over its speed (its curve, or Even speed).</summary>
        public float ViewedPart(double t)
        {
            Viewed();
            if (viewedTotal <= 0.0) return 0f;
            return (float)System.Math.Clamp(ViewedTo(t) / viewedTotal, 0.0, 1.0);
        }

        /// <summary>The time of the clock at a part of the view as the viewer sees it go by (<see cref="ViewedPart"/> undone).</summary>
        public double TimeAtPart(float part)
        {
            Viewed();
            double want = System.Math.Clamp(part, 0f, 1f) * viewedTotal;
            if (evenPace || viewedAt.Count < 2) return From + System.Math.Clamp(part, 0f, 1f) * (To - From);
            int lo = 0, hi = viewedAt.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (viewedAt[mid].seen < want) lo = mid; else hi = mid; }
            var (t0, w0) = viewedAt[lo]; var (t1, w1) = viewedAt[hi];
            return w1 > w0 ? t0 + (t1 - t0) * (want - w0) / (w1 - w0) : t0;
        }

        // The seen seconds (at a pace of 1) from From to each of many times of the view: the integral of 1 / speed over
        // the clock's curve, in small steps between its keys (the slow stretches are narrow: steps through the whole
        // view at once missed them). Made again when the view, its curve or Even speed changes.
        readonly List<(double t, double seen)> viewedAt = new();
        double viewedTotal, viewedFrom = double.NaN, viewedTo = double.NaN, viewedSum;
        AnimationCurve viewedCurve; bool viewedEven; float viewedSpeed;

        double ViewedTo(double t)
        {
            if (evenPace) return (System.Math.Clamp(t, From, To) - From) / viewedSpeed;
            if (viewedAt.Count < 2) return 0.0;
            if (t <= viewedAt[0].t) return 0.0;
            if (t >= viewedAt[^1].t) return viewedTotal;
            int lo = 0, hi = viewedAt.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (viewedAt[mid].t < t) lo = mid; else hi = mid; }
            var (t0, w0) = viewedAt[lo]; var (t1, w1) = viewedAt[hi];
            return t1 > t0 ? w0 + (w1 - w0) * (t - t0) / (t1 - t0) : w0;
        }

        void Viewed()
        {
            var curve = warp.speed;
            float even = evenPace ? EvenSpeed : 0f;
            double sum = 0.0;
            if (curve != null) for (int i = 0; i < curve.length; i++) { var k = curve[i]; sum += k.time * 7.0 + k.value * 13.0 + k.inTangent + k.outTangent; }
            if (viewedFrom == From && viewedTo == To && viewedCurve == curve && viewedEven == evenPace && viewedSpeed == even && viewedSum == sum) return;
            viewedFrom = From; viewedTo = To; viewedCurve = curve; viewedEven = evenPace; viewedSpeed = even; viewedSum = sum;
            viewedAt.Clear(); viewedTotal = 0.0;
            if (To <= From) return;
            if (evenPace) { viewedTotal = (To - From) / Mathf.Max(1e-7f, even); return; }
            var cuts = new List<double> { From };
            if (curve != null) for (int i = 0; i < curve.length; i++) { double k = curve[i].time; if (k > From && k < To) cuts.Add(k); }
            cuts.Add(To);
            cuts.Sort();
            double Slow(double at) => 1.0 / System.Math.Max(1e-7, curve != null ? curve.Evaluate((float)at) : 1f);
            double seen = 0.0;
            viewedAt.Add((From, 0.0));
            const int steps = 32;
            for (int c = 1; c < cuts.Count; c++)
            {
                double a = cuts[c - 1], b = cuts[c];
                if (b <= a) continue;
                double before = Slow(a);
                for (int s = 1; s <= steps; s++)
                {
                    double t = a + (b - a) * s / steps, now = Slow(t);
                    seen += 0.5 * (before + now) * (b - a) / steps;
                    before = now;
                    viewedAt.Add((t, seen));
                }
            }
            viewedTotal = seen;
        }

        /// <summary>How long the view lasts on the screen, in seconds, at the pace set (the Earth view's opening card aside).</summary>
        public float ViewSeconds { get { Viewed(); return (float)(viewedTotal / Mathf.Max(0.05f, pace)); } }

        public MergerEvent merger = MergerEvent.GW150914;
        public MergerStage stage = MergerStage.Source;
        public bool playing = true;
        [Tooltip("The views go round: each view, once over and held Attract Hold seconds, goes on to the next, and after the tones the merger starts again (the strip's loop button). Off: a view that is over stays, the bar's step on lit in yellow, until the next is asked for (the step on, the Right Arrow key or a view chosen in the side menu).")] public bool autoAdvance = true;
        [Tooltip("A view that is over starts again by itself, round and round (the views going round is Auto Advance).")] public bool loop;
        [Tooltip("With the views going round, a view that is over is held this many seconds before the next one, so its end is seen.")] [Range(0f, 30f)] public float attractHold = 3f;
        [Tooltip("The interferometer shown in the Interferometer view: one of the event's observatories, in their order of arrival.")] [Observatory] public int detector;
        [Tooltip("More events, from GWOSC's catalogue; one fetched by its name is added to them.")] public List<MergerCustom> events = Catalogue();
        [Tooltip("Which of those is in use, when one is.")] public int chosen;
        [Tooltip("One of those is in use, not GW150914 or GW170817.")] public bool useFetched;
        [Tooltip("The colour of the sheet of space in the Merger and Tones views: its crests are lighter, its troughs darker.")] public Color sheetColour = new(0.2f, 0.8f, 0.95f);
        [Header("Sound")]
        [Tooltip("A tone follows the picture: the wave's own frequency where the clock is, louder as the wave grows.")] public bool soundAsItPlays = true;
        [Tooltip("The sound's frequency is the wave's times this, so the chirp keeps its shape. 0: chosen for the event, the octaves up that bring its peak between 350 and 700 Hz, where laptop speakers and the ear hear it (GW150914 x 4, GW190521 x 16, two neutron stars x 1). 1: as it is (heavy black holes are then near the bottom of hearing, and laptop speakers hardly play them).")] [Range(0, 16)] public int pitch = 0;
        [Tooltip("How loud the sound is: 1, the loudest event at MergerTone.Loudest of full scale and the others a little less by their signal to noise; less, quieter. The two Hear buttons follow it too.")] [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("The first ripple's length on the sheet, in its units: the wave is drawn slower than light so that several fit.")] [Range(3f, 14f)] public float rippleLength = 7f;
        [Tooltip("The whole story faster or slower: the clock's speed times this (0.5: half as fast as each view's own curve).")] [Range(0.05f, 4f)] public float pace = 0.5f;
        [Tooltip("The clock: its speed against the event's time. Made again for each view unless Own curve is on.")] public SimTimeWarp warp = new();
        [Tooltip("Keep the curve as edited here instead of the view's own.")] public bool ownCurve;
        [Tooltip("The remnant's tones in the last view: any (l, m, n) with l from 2 to 4, m from 0 to l, n from 0 to 2. The first is the fundamental (2,2,0), what the others' loudness is told against.")] public List<MergerToneMode> toneModes = DefaultTones();
        [Tooltip("How the Tones view lays out the tones shown after the merger (choose them in the side menu). Row: each on a sheet of its own with the remnant at its middle, in a row read as a sum, the full wave = a tone + another + ..., all running out at one speed so the sum holds at every point. Sheet: added on the one sheet, each tone's crests a line in its colour. Overlay: each on a grid of its own in its colour, at its own height of the peak's, the grids in the same place one over another, not added (Tone Offset lifts them apart).")] public MergerToneLayout toneLayout = MergerToneLayout.Row;
        [Tooltip("Overlay: how far each tone's grid is lifted over the one before, in the sheet's squares; 0, all in the same place.")] [Range(0f, 20f)] public float toneOffset;
        /// <summary>The tones added on the one sheet: <see cref="toneLayout"/> is Sheet (set false: Row).</summary>
        public bool tonesOverlaid { get => toneLayout == MergerToneLayout.Sheet; set => toneLayout = value ? MergerToneLayout.Sheet : MergerToneLayout.Row; }
        [Tooltip("In the Earth and Interferometer views, each observatory's own recording from GWOSC (its 32 s around the event, whitened and band-passed, the model fitted to it), downloaded once and kept in the cache; off, or where GWOSC has none, the model in simulated noise.")] public bool recordedStrain = true;
        [Header("GW150914, from GWOSC: recorded strain and template, Hanford then Livingston")]
        public TextAsset[] recorded = new TextAsset[2];
        public TextAsset[] template = new TextAsset[2];
        [Header("Shaders (found by name when empty)")]
        public Shader spacetime;
        public Shader glowBody, globe, fringe;
        [Tooltip("The Earth view's land: white land on black, longitude -180 at the left (none: a plain globe).")] public Texture2D earthMap;

        public GwBinary Binary { get; private set; }
        public IReadOnlyList<GwDetector> Detectors => detectors;
        /// <summary>The view's clock runs from here to there (seconds; 0: the wave's peak, at the source or at the Earth's centre).</summary>
        public double From { get; private set; }
        public double To { get; private set; }
        public double T => warp.Time;
        [Tooltip("The clock keeps the speed it starts a view with: no slowing down where the wave is strongest (the merger passes in a blink).")] public bool evenPace;
        /// <summary>The speed the clock has with <see cref="evenPace"/>: the curve's at the view's start, and never
        /// slower than at the merger (a heavy pair's view starts late, in a stretch slower than the merger's: Even
        /// speed was then slower than Slow at the merger, 1,450 times slower than real time for GW190521).</summary>
        public float EvenSpeed
        {
            get
            {
                float speed = warp.speed.Evaluate((float)From);
                if (From < 0.0 && To > 0.0) speed = Mathf.Max(speed, warp.speed.Evaluate(0f));
                return Mathf.Max(1e-5f, speed);
            }
        }

        /// <summary>The clock put at a time of the event, in seconds from the peak (within the view's span); what is shown follows at once.</summary>
        public void Seek(double seconds)
        {
            Rebuild();
            warp.Seek(System.Math.Clamp(seconds, From, To));
            Intro = 0f;
            Show();
        }
        public bool Finished => warp.Time >= To;
        public float Intro { get; private set; }
        public string Caption { get; private set; } = "";
        /// <summary>The card over the picture while the Earth view opens (<see cref="Intro"/>): how long the wave took
        /// to come, and how far.</summary>
        public string IntroCard => string.IsNullOrEmpty(preset.far) ? Caption : $"{preset.far} later\n<size=50%>the wave has crossed {preset.far.Replace(" years", " light-years")} and reaches the Earth</size>";
        public readonly List<PlotRow> Rows = new();
        public int RowsVersion { get; private set; }
        /// <summary>In the Interferometer view, every detector's strain drawn in one strip, one over another (the
        /// Q-transform stays the one detector looked at).</summary>
        public bool Overlay { get; private set; }
        public void SetOverlay(bool on) { Overlay = on; MakeRows(); }
        /// <summary>The Q-transform of the first row's signal over its span of time (null: none), and its frequencies, bottom to top, in hertz.</summary>
        public Texture2D Spectrogram { get; private set; }
        public float SpectrogramLow { get; private set; } = 16f;
        public float SpectrogramHigh { get; private set; } = 1024f;
        /// <summary>The Q of the spectrogram: so many cycles in each window. Not fixed: the best of 4 to 64 for the
        /// signal shown (<see cref="QTransform.BestQ"/>), as gwpy and the Omega scans choose it.</summary>
        public float SpectrogramQ { get; private set; } = 8f;
        public float DrawnTo { get; private set; }
        public readonly List<(Vector3 at, string text, Color colour)> Labels = new();
        /// <summary>The Tones view's sum, in its row: its signs between the sheets (=, +, the height each tone starts
        /// at, of the peak's), where they go in the world, and how far shown (they come in as the tones start). Shown
        /// whatever the names.</summary>
        public readonly List<(Vector3 at, string text, float shown)> Signs = new();
        public Vector3 ViewTarget { get; private set; }
        public float ViewDistance { get; private set; } = 30f;
        public float ViewYaw { get; private set; }
        public float ViewPitch { get; private set; } = 30f;
        public double[] Arrival { get; private set; } = new double[0];
        public Vector3 Travel { get; private set; } = Vector3.forward;

        // The events: masses at the source (suns), redshift, distance (Mpc), the detectors in order of arrival and
        // their delays after the first (s), the gamma rays' delay (0: none).
        struct Preset { public string name; public double m1, m2, z, mpc, snr, gps; public bool neutron; public GwDetector[] detectors; public double[] delays; public double gamma; public string far; }

        // An event from GWOSC's catalogue: its masses, redshift and distance, and the observatories with data. The
        // catalogue entry does not say where in the sky it was, so no delays: the wave is drawn from overhead.
        static Preset OfCatalogue(MergerCustom c)
        {
            var all = GwDetectors.All;
            var found = new List<GwDetector>();
            // (With delays the observatories are taken in the order given, the order of arrival.)
            bool timed = c.delays != null && c.detectors != null && c.delays.Length >= 2 && c.delays.Length == c.detectors.Length;
            if (timed)
                foreach (string code in c.detectors) { int k = System.Array.FindIndex(all, d => d.Code == code); if (k < 0) { timed = false; found.Clear(); break; } found.Add(all[k]); }
            if (!timed)
                foreach (var d in all)
                    if (c.detectors != null && System.Array.IndexOf(c.detectors, d.Code) >= 0) found.Add(d);
            if (found.Count == 0) { found.Add(GwDetectors.Livingston); found.Add(GwDetectors.Hanford); }
            // (The estimate chosen, when the entry has several; what it lacks is taken from the event's own values.)
            if (c.estimates != null && c.estimate >= 0 && c.estimate < c.estimates.Count)
            {
                var e = c.estimates[c.estimate];
                c = new MergerCustom { name = c.name, m1 = e.m1, m2 = e.m2, z = e.z > 0 ? e.z : c.z, mpc = e.mpc > 0 ? e.mpc : c.mpc, snr = e.snr, gps = c.gps, detectors = c.detectors, delays = c.delays };
            }
            double years = c.mpc * 3.2616e6;
            return new Preset
            {
                name = c.name, m1 = c.m1, m2 = c.m2, z = c.z, mpc = c.mpc, snr = c.snr, gps = c.gps, neutron = c.m1 < 3.0 && c.m2 < 3.0, detectors = found.ToArray(), delays = timed ? c.delays : null,
                far = years >= 1e9 ? $"{years / 1e9:0.0} billion years" : $"{years / 1e6:0} million years",
            };
        }

        /// <summary>
        /// Events to switch between besides the two told in full: masses at the source (suns), redshift, distance
        /// (Mpc) and signal to noise from GWOSC's catalogue (gwosc.org, read 2026-11-17); the order of arrival and the
        /// delays, where given, from each event's discovery paper.
        /// </summary>
        public static List<MergerCustom> Catalogue() => new()
        {
            new MergerCustom { name = "GW151226", gps = 1135136350.6, m1 = 14.2, m2 = 7.5, z = 0.1, mpc = 460, snr = 12.7, detectors = new[] { "L1", "H1" }, delays = new[] { 0.0, 0.0011 } },
            new MergerCustom { name = "GW170104", gps = 1167559936.6, m1 = 28.7, m2 = 20.8, z = 0.22, mpc = 1110, snr = 13.8, detectors = new[] { "H1", "L1" }, delays = new[] { 0.0, 0.003 } },
            new MergerCustom { name = "GW170814", gps = 1186741861.5, m1 = 30.9, m2 = 24.9, z = 0.13, mpc = 610, snr = 17.7, detectors = new[] { "L1", "H1", "V1" }, delays = new[] { 0.0, 0.008, 0.014 } },
            new MergerCustom { name = "GW190412", gps = 1239082262.2, m1 = 31.0, m2 = 8.0, z = 0.15, mpc = 700, snr = 17.9, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW190521", gps = 1242442967.4, m1 = 98.4, m2 = 57.2, z = 0.56, mpc = 3310, snr = 14.3, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW190814", gps = 1249852257.0, m1 = 23.3, m2 = 2.6, z = 0.05, mpc = 230, snr = 25.3, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW200105_162426", gps = 1262276684.0, m1 = 9.1, m2 = 1.91, z = 0.06, mpc = 270, snr = 13.7, detectors = new[] { "L1", "V1" } },
            new MergerCustom { name = "GW230529_181500", gps = 1369419318.7, m1 = 3.66, m2 = 1.42, z = 0.04, mpc = 203, snr = 11.8, detectors = new[] { "L1" } },
            new MergerCustom { name = "GW250114_082203", gps = 1420878141.0, m1 = 33.76, m2 = 32.26, z = 0.09, mpc = 405, snr = 78.6, detectors = new[] { "H1", "L1" } },
        };

        static readonly Preset[] presets =
        {
            new Preset { name = "GW150914", gps = 1126259462.4, m1 = 36.2, m2 = 29.1, z = 0.09, mpc = 410, snr = 24.4, detectors = new[] { GwDetectors.Livingston, GwDetectors.Hanford }, delays = new[] { 0.0, 0.0069 }, far = "1.3 billion years" },
            new Preset { name = "GW170817", gps = 1187008882.4, m1 = 1.46, m2 = 1.27, z = 0.0098, mpc = 40, snr = 32.4, neutron = true, detectors = new[] { GwDetectors.Virgo, GwDetectors.Livingston, GwDetectors.Hanford }, delays = new[] { 0.0, 0.022, 0.025 }, gamma = 1.74, far = "130 million years" },
        };
        public static readonly Color InspiralColour = new(1f, 0.38f, 0.32f), CoalescenceColour = new(0.3f, 0.9f, 1f), RingingColour = new(0.6f, 0.92f, 0.4f);
        /// <summary>When the coalescence starts (the wave at half its peak frequency) and when the ringing does (half a decay time after the peak), in seconds from the peak.</summary>
        public float CoalescenceFrom => Binary == null ? 0f : -(float)Binary.TimeBefore(0.5 * Binary.PeakFrequency);
        public float RingingFrom => Binary == null ? 0f : (float)(0.5 * Binary.RingTime);
        /// <summary>The part of the signal at a time from the peak: Inspiral, Coalescence or Ringing.</summary>
        public string PhaseAt(double t) => t < CoalescenceFrom ? "Inspiral" : t < RingingFrom ? "Coalescence" : "Ringing";

        // (Each observatory its own colour in every event: Hanford red, Livingston blue, Virgo violet.)
        public static Color ColourOf(GwDetector d) => d.Code == "H1" ? new Color(1f, 0.24f, 0.2f) : d.Code == "L1" ? new Color(0.3f, 0.7f, 1f) : d.Code == "K1" ? new Color(0.45f, 0.9f, 0.5f) : d.Code == "G1" ? new Color(1f, 0.85f, 0.3f) : new Color(0.78f, 0.55f, 1f);
        /// <summary>The tones shown at first: the fundamental, its first overtone and the (4,4,0), how loud each
        /// starts against the wave's peak and its phase then (set to show them: the overtone against the fundamental
        /// as fits to numerical relativity find it).</summary>
        public static List<MergerToneMode> DefaultTones() => new()
        {
            new MergerToneMode { l = 2, m = 2, n = 0, loudness = 1.5f },
            new MergerToneMode { l = 2, m = 2, n = 1, loudness = 0.62f, phase = Mathf.PI },
            new MergerToneMode { l = 4, m = 4, n = 0, loudness = 0.12f, phase = 0.5f },
        };
        /// <summary>The Tones view as a sum read across: the full wave's sheet, then each tone's, so far apart (in the
        /// sheet's own units: apart, with room for the sign between them), along the screen's width as the view's yaw
        /// has it; the whole row drawn at this scale.</summary>
        public const float ToneSpacing = 86f, ToneYaw = 20f, ToneRowScale = 0.45f;
        static Vector3 RowStep => Quaternion.Euler(0f, ToneYaw, 0f) * Vector3.right * ToneSpacing;
        // (A sheet and its material for each tone of the list there is a fit for, in the list's order.)
        readonly List<Transform> tonePlanes = new();
        // (The remnant at each tone's sheet's middle, as at the full wave's: it is the hole that rings so.)
        readonly List<Transform> toneHoles = new();
        readonly List<MergerToneMode> planeModes = new();
        // (A sheet's edge nearest the camera of the Tones view, from its middle: where its name goes.)
        static Vector3 NearEdge => Quaternion.Euler(0f, ToneYaw, 0f) * Vector3.back * 24f;
        readonly List<Material> toneMats = new();
        /// <summary>The most tones the one sheet adds up (the first so many of the list).</summary>
        public const int MaxSheetTones = 8;
        Texture2D tonesTexture;
        readonly float[] sheetToneM = new float[MaxSheetTones], sheetToneGain = new float[MaxSheetTones];
        readonly Vector4[] sheetToneColour = new Vector4[MaxSheetTones];
        static readonly Color[] toneColours = { new(1f, 0.62f, 0.25f), new(0.35f, 0.85f, 1f), new(0.8f, 0.55f, 1f), new(0.55f, 0.95f, 0.45f), new(1f, 0.45f, 0.62f), new(1f, 0.9f, 0.35f), new(0.45f, 0.6f, 1f), new(0.6f, 1f, 0.85f) };
        /// <summary>The colour of tone number i of the list (round a palette of eight).</summary>
        public static Color ToneColour(int i) => toneColours[((i % toneColours.Length) + toneColours.Length) % toneColours.Length];
        /// <summary>The tones of the list there is a fit for (the others are left out), in its order.</summary>
        public List<MergerToneMode> ValidTones { get { var v = new List<MergerToneMode>(); if (toneModes != null) foreach (var t in toneModes) if (t != null && t.Valid) v.Add(t); return v; } }
        // (Which tones are shown: one shown or hidden draws the strip's curves again, not the sheets.)
        int ShownHash() { int h = 0, bit = 1; if (toneModes != null) foreach (var t in toneModes) { if (t != null && t.shown) h ^= bit; bit = bit * 31 + 7; } return h; }
        int rowsShownHash;
        // (What the sheets are made from: a tone added, taken out or changed makes them again; one shown or hidden does not.)
        int ToneHash() { unchecked { int h = 17; if (toneModes != null) foreach (var t in toneModes) if (t != null) h = h * 31 + (t.l * 100 + t.m * 10 + t.n) * 7919 + t.loudness.GetHashCode() * 13 + t.phase.GetHashCode(); return h; } }

        Preset preset;
        readonly List<GwDetector> detectors = new();
        (MergerEvent, MergerStage, int, int, int) built = ((MergerEvent)(-1), 0, 0, 0, 0);
        int fetchedVersion;
        (MergerEvent, MergerStage, int, int, int) Key => (merger, stage, useFetched ? fetchedVersion + 1 : 0, stage == MergerStage.Detector ? detector : 0, stage == MergerStage.Tones ? ToneHash() : 0);
        void Stale() => built = ((MergerEvent)(-1), 0, 0, 0, 0);
        readonly List<Object> made = new();
        GameObject sourceRoot, earthRoot, benchRoot;
        Material sheetMaterial, fringeMaterial;
        Transform darkPort;
        // (Beside the photodetector, which is at (0, 0, -3) on the bench, toward the screen's right as the view's yaw
        // of 45 degrees has it: over it, the screen covered the Y arm's input mirror.)
        static readonly Vector3 DarkPortAt = new(1.4f, 0.55f, -4.4f);
        Transform bodyA, bodyB, remnant, etmX, etmY, gammaPlane;
        Material bodyAMat, bodyBMat, remnantMat;
        readonly List<Transform> marks = new();
        readonly List<GwDetector> idle = new();
        /// <summary>The observatories drawn in grey: no data for the event in use.</summary>
        public IReadOnlyList<GwDetector> Idle => idle;
        readonly List<LineRenderer> planes = new();   // (the Earth view's white rings: the wave on its way)
        readonly List<LineRenderer> rings = new(), idleRings = new();   // (a ring on the ground at each observatory: in its colour, grey for those with no data)
        static readonly Vector3[] ringPoints = new Vector3[72];
        /// <summary>The radius of the ring of free masses on the ground round each observatory, in units of the scene.</summary>
        public const float RingRadius = 0.7f;
        /// <summary>The colour of the ring of an observatory with no data for the event, or put off.</summary>
        public static readonly Color IdleRing = new(0.6f, 0.62f, 0.66f, 0.7f);
        // The surface through the rings: so many slices along the wave's path, so many points round each.
        const int TubeAlong = 320, TubeRound = 48;
        Mesh tubeMesh; Vector3[] tubeVerts; Color32[] tubeColours;
        LineRenderer beamX, beamY, beamOut;
        // A mass hung from its bar by two wires, either side of it: it swings along its arm as the wave moves it,
        // its wires and itself turning about the bar.
        sealed class Hanging
        {
            public Transform mass; public Vector3 at, along, across; public Quaternion turn;
            public readonly LineRenderer[] wires = new LineRenderer[2];
            /// <summary>Moves the mass by so much along its arm (away from the beam splitter), on the arc of its wires.</summary>
            public void Swing(float by)
            {
                float angle = Mathf.Asin(Mathf.Clamp(by / WireLength, -0.9f, 0.9f));
                Vector3 bar = at + Vector3.up * WireLength, down = along * Mathf.Sin(angle) - Vector3.up * Mathf.Cos(angle);
                Quaternion tilt = Quaternion.FromToRotation(Vector3.down, down);
                mass.localPosition = bar + down * WireLength; mass.localRotation = tilt * turn;
                for (int side = 0; side < 2; side++)
                    wires[side].SetPosition(1, bar + across * (side == 0 ? -MirrorRadius : MirrorRadius) + down * WireLength);
            }
        }
        readonly List<Hanging> hangingX = new(), hangingY = new();
        /// <summary>How high the bar each mass hangs from is over the masses' middles, in units of the scene (the wires' length).</summary>
        public const float WireLength = 2.05f;
        const float MirrorRadius = 0.45f;
        /// <summary>How far an end mirror swings along its arm at the wave's peak, for an arm that lies along the
        /// stretch, in units of the scene (an input mirror by its share of it); the input mirrors hang so far from the
        /// beam splitter.</summary>
        public const float MirrorSwing = 1f, InnerAt = 1.4f;
        Texture2D waveTexture;
        MaterialPropertyBlock block;
        AudioSource speaker;
        readonly List<MergerTone> voices = new();
        float hushUntil;
        bool skipIntro;
        float sourceKmPerUnit = 150f, waveUnitsPerSecond = 200f, sourceFrom, ringEnd;
        const float SheetHalf = 30f, GlobeRadius = 3f, Arm = 8f;
        // (How high the full wave's sheet rises at its peak, in squares; the overlaid tones' grids rise as high at theirs.)
        const float SheetRipple = 1.1f;

        // (From the list, not the event in use: the panel asks before this component has woken.)
        Preset Chosen => Fetched != null ? OfCatalogue(Fetched) : presets[Mathf.Clamp((int)merger, 0, presets.Length - 1)];
        /// <summary>The event of the list in use (null: GW150914 or GW170817).</summary>
        public MergerCustom Fetched => useFetched && events != null && chosen >= 0 && chosen < events.Count && !string.IsNullOrEmpty(events[chosen].name) ? events[chosen] : null;
        /// <summary>Every event there is to switch between: the two told in full, then the list.</summary>
        public int EventCount => presets.Length + (events?.Count ?? 0);
        public int EventIndex => Fetched != null ? presets.Length + chosen : Mathf.Clamp((int)merger, 0, presets.Length - 1);
        /// <summary>Whether event number i has a button: the two told in full, and those fetched by name.</summary>
        public bool ShownAt(int i) => i < presets.Length || events[i - presets.Length].shown;
        public string NameAt(int i) => i < presets.Length ? presets[i].name : events[i - presets.Length].name;

        /// <summary>Event number i (round and round), from its first view.</summary>
        public void PickAt(int i)
        {
            int n = EventCount; i = ((i % n) + n) % n;
            if (i < presets.Length) { Set((MergerEvent)i, MergerStage.Source); return; }
            chosen = i - presets.Length; useFetched = true; fetchedVersion++;
            View(MergerStage.Source);
        }

        /// <summary>The direction the wave comes from is not known for this event: drawn from overhead.</summary>
        public bool DirectionAssumed => preset.delays == null;
        public string EventName => Chosen.name;
        /// <summary>The network's signal to noise for the event in use (0: not known).</summary>
        public double Snr => preset.snr;
        /// <summary>The event and when it reached the Earth: "GW170814   2017-08-14 10:30:43 UTC".</summary>
        public string Headline => preset.name + (preset.gps > 0.0 ? $"   {GwoscCatalog.Utc(preset.gps):yyyy-MM-dd HH:mm:ss} UTC" : "");
        /// <summary>The parameter estimate in use, on one line: the masses at the source, the distance and redshift,
        /// the network's signal to noise, the remnant's mass and spin (from the model), and whose estimate it is.</summary>
        public string Parameters
        {
            get
            {
                if (Binary == null) return "";
                var f = Fetched;
                string by = f != null && f.estimates != null && f.estimate >= 0 && f.estimate < f.estimates.Count ? $"   Estimate: {f.estimates[f.estimate].Label}" : f == null ? "   Estimate: discovery paper" : "   Estimate: GWOSC catalogue";
                string snr = preset.snr > 0.0 ? $"   Network SNR {preset.snr:0.#}" : "";
                return $"{preset.m1:0.#} + {preset.m2:0.#} solar masses   {preset.mpc:0} Mpc (z = {preset.z:0.###}){snr}   Remnant {Binary.FinalMass / (1.0 + preset.z):0.#} solar masses, spin {Binary.FinalSpin:0.00}{by}";
            }
        }
        /// <summary>The parameter estimate in use as labelled cells, for the banner: masses, distance, redshift,
        /// network SNR, remnant, and whose estimate it is.</summary>
        public List<(string label, string value)> ParameterCells
        {
            get
            {
                var cells = new List<(string, string)>();
                if (Binary == null) return cells;
                cells.Add(("Masses", $"{preset.m1:0.#} + {preset.m2:0.#} solar masses"));
                cells.Add(("Distance", $"{preset.mpc:0} Mpc"));
                cells.Add(("Redshift", $"{preset.z:0.###}"));
                if (preset.snr > 0.0) cells.Add(("Network SNR", $"{preset.snr:0.#}"));
                cells.Add(("Remnant", $"{Binary.FinalMass / (1.0 + preset.z):0.#} solar masses, spin {Binary.FinalSpin:0.00}"));
                var f = Fetched;
                cells.Add(("Estimate", f != null && f.estimates != null && f.estimate >= 0 && f.estimate < f.estimates.Count ? f.estimates[f.estimate].Label : f == null ? "Discovery paper" : "GWOSC catalogue"));
                return cells;
            }
        }
        /// <summary>The event's time in UTC alone ("" when not known).</summary>
        public string WhenUtc => preset.gps > 0.0 ? $"{GwoscCatalog.Utc(preset.gps):yyyy-MM-dd HH:mm:ss} UTC" : "";
        /// <summary>The event, when it reached the Earth and its signal to noise, on one line.</summary>
        public string Who => preset.name + (preset.gps > 0.0 ? $", {GwoscCatalog.Utc(preset.gps):yyyy-MM-dd HH:mm:ss} UTC" : "") + (preset.snr > 0.0 ? $" (network SNR {preset.snr:0.#})" : "");
        public string About
        {
            get
            {
                var c = Chosen;
                // (Under two and a half suns: a neutron star.)
                string kind = c.neutron ? "Two neutron stars" : c.m2 < StarLimit ? "A black hole and a neutron star" : "Two black holes";
                var f = Fetched;
                string by = f != null && f.estimates != null && f.estimate >= 0 && f.estimate < f.estimates.Count ? $" Estimate: {f.estimates[f.estimate].Label}." : "";
                return $"{kind}. Masses: {c.m1:0.##} and {c.m2:0.##} solar masses. Distance: {c.far.Replace(" years", "")} light-years.{by}";
            }
        }
        public bool HasData => !useFetched && merger == MergerEvent.GW150914 && recorded.Length >= 2 && recorded[0] != null && recorded[1] != null && template.Length >= 2 && template[1] != null;

        void OnEnable() { Stale(); Rebuild(); }
        void OnDisable() { Clear(); }

        void Clear()
        {
            foreach (var o in made) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            made.Clear(); marks.Clear(); rings.Clear(); idleRings.Clear(); planes.Clear();
            sourceRoot = earthRoot = benchRoot = null; waveTexture = null;
        }

        /// <summary>A view of an event begun again from its start.</summary>
        public void Set(MergerEvent which, MergerStage view) { merger = which; useFetched = false; stage = view; Stale(); Rebuild(); playing = true; }

        /// <summary>Another view of the event in use, from its start.</summary>
        public void View(MergerStage view) { stage = view; Stale(); Rebuild(); playing = true; }

        /// <summary>The next view (after the last, the first again).</summary>
        public void Next() => View(stage == MergerStage.Tones ? MergerStage.Source : stage + 1);
        /// <summary>The view before this one (from the first, the last).</summary>
        public void Previous() => View(stage == MergerStage.Source ? MergerStage.Tones : stage - 1);

        /// <summary>An event brought from GWOSC, from its first view.</summary>
        public void Use(MergerCustom custom)
        {
            // (One already there by that name is kept: it may carry the delays the catalogue lacks.)
            for (int i = 0; i < EventCount; i++)
                if (NameAt(i) == custom.name)
                {
                    // (The one there keeps its delays; it takes the estimates just fetched.)
                    if (i >= presets.Length) { var kept = events[i - presets.Length]; kept.shown = true; if (custom.estimates != null && custom.estimates.Count > 0) { kept.estimates = custom.estimates; kept.estimate = 0; } }
                    PickAt(i); return;
                }
            custom.shown = true;
            events.Add(custom);
            PickAt(EventCount - 1);
        }

        /// <summary>Another of the event's parameter estimates, the view begun again with it.</summary>
        public void Estimate(int i)
        {
            var f = Fetched;
            if (f == null || f.estimates == null || i < 0 || i >= f.estimates.Count) return;
            f.estimate = i; fetchedVersion++;
            View(stage);
        }

        /// <summary>The Interferometer view on another of the event's observatories.</summary>
        public void Watch(int which) { detector = which; if (stage == MergerStage.Detector) View(MergerStage.Detector); }

        public void Restart() { Stale(); Rebuild(); playing = true; }

        void Rebuild()
        {
            if (built == Key && sourceRoot != null) return;
            Clear();
            preset = Chosen;
            double redshift = 1.0 + preset.z;
            Binary = new GwBinary(preset.m1 * redshift, preset.m2 * redshift, preset.mpc, preset.neutron);
            detectors.Clear(); detectors.AddRange(preset.detectors);
            if (preset.delays != null) Travel = GwDetectors.Travel(detectors, preset.delays);
            else { Vector3 over = Vector3.zero; foreach (var d in detectors) over += d.Up; Travel = -over.normalized; }
            detector = Mathf.Clamp(detector, 0, detectors.Count - 1);
            Arrival = new double[detectors.Count];
            for (int i = 0; i < detectors.Count; i++) Arrival[i] = GwDetectors.Arrival(detectors[i], Travel);
            Ranges();
            MakeSource(); MakeEarth(); MakeBench();
            sourceRoot.SetActive(stage == MergerStage.Source || stage == MergerStage.Tones);
            earthRoot.SetActive(stage == MergerStage.Earth);
            benchRoot.SetActive(stage == MergerStage.Detector);
            MakeRows();
            warp.Reset(From);
            // (The card that opens the Earth view is not shown again each time round a loop.)
            Intro = stage == MergerStage.Earth && Application.isPlaying && !skipIntro ? 4.5f : 0f;
            skipIntro = false;
            built = Key;
            RequestStrain();
            Show();
        }

        /// <summary>Under this many suns a body is a neutron star, over it a black hole.</summary>
        public const double StarLimit = 2.5;
        /// <summary>The clock's speed while the two bodies become one, of its speed through the last orbits.</summary>
        public const float FusionPace = 0.3f;
        /// <summary>The Merger view's scale, the same for every event: kilometres to a unit of the scene.</summary>
        public const float SourceKmPerUnit = 75f;
        /// <summary>How far the Merger view's camera stands, in units of the scene, for every event.</summary>
        public const float SourceViewDistance = 34f;
        /// <summary>The furthest apart a pair of black holes is at the start of the Merger view, in units of the scene.</summary>
        public const float StartUnits = 14f;
        /// <summary>A body's dent in the sheet, from its radius in units of the scene: as deep and as wide as 1.3 times
        /// the radius, so it rests in it with the sheet bent under it (a smallest dent for a neutron star).</summary>
        public static Vector2 Dent(float radius) => new(Mathf.Max(1.3f * radius, 0.3f), Mathf.Max(1.3f * radius, 0.6f));
        /// <summary>How far down the sheet is at a place, for two dents (x, z: where; z of the dent vector: depth, w: width), as the Spacetime shader has it.</summary>
        public static float SheetDrop(Vector3 at, Vector4 a, Vector4 b)
        {
            float Drop(Vector4 d) { float dx = at.x - d.x, dz = at.z - d.y; return d.z / Mathf.Sqrt(1f + (dx * dx + dz * dz) / Mathf.Max(d.w * d.w, 1e-4f)); }
            return Drop(a) + Drop(b);
        }
        /// <summary>How far the Merger view's camera stands for this event, of its distance for a pair that starts
        /// 1,050 km apart: under 1 for a small pair (two neutron stars), over 1 for a heavy one.</summary>
        public float SourceFit { get; private set; } = 1f;
        /// <summary>The bodies' names are put away when the pair turns more than this many times a second on the
        /// screen, and come back under the second number.</summary>
        public const float HideLabelsOver = 0.6f, ShowLabelsUnder = 0.4f;
        /// <summary>How many turns a second the pair makes on the screen now.</summary>
        public float TurnsShown { get; private set; }
        /// <summary>The two names are the pair's bodies', given at the bodies' middles (their radii in
        /// <see cref="PairRadii"/>, in the scene's units): the panel sets each on its body's side away from the other.</summary>
        public bool LabelsArePair { get; private set; }
        public Vector2 PairRadii { get; private set; }
        bool labelsAway; float labelShown = 1f;
        /// <summary>The two bodies take at least this long to become one, in seconds of the clock at a pace of 1 (twice that at the scene's 0.5).</summary>
        public const float FusionSeconds = 2f;

        /// <summary>Whether each body is a neutron star (else a black hole).</summary>
        public bool StarA => preset.neutron || preset.m1 < StarLimit;
        public bool StarB => preset.neutron || preset.m2 < StarLimit;
        /// <summary>Each body's radius, in km: a black hole's horizon for its mass, a neutron star's 12 km.</summary>
        public double RadiusAKm => StarA ? Binary.StarRadiusKm : MergerBody.HorizonKm(Binary.M1, SpinA, ChargeA);
        public double RadiusBKm => StarB ? Binary.StarRadiusKm : MergerBody.HorizonKm(Binary.M2, SpinB, ChargeB);
        /// <summary>Each body's spin and charge, of the most there can be (0 for the built-in events).</summary>
        public float SpinA => Fetched?.spin1 ?? 0f;
        public float SpinB => Fetched?.spin2 ?? 0f;
        public float ChargeA => Mathf.Min(Fetched?.charge1 ?? 0f, Mathf.Sqrt(Mathf.Max(0f, 1f - SpinA * SpinA)));
        public float ChargeB => Mathf.Min(Fetched?.charge2 ?? 0f, Mathf.Sqrt(Mathf.Max(0f, 1f - SpinB * SpinB)));
        /// <summary>What each body is: a neutron star, or one of the four kinds of black hole by its spin and charge.</summary>
        public BodyKind KindA => StarA ? BodyKind.NeutronStar : MergerBody.HoleKind(SpinA, ChargeA);
        public BodyKind KindB => StarB ? BodyKind.NeutronStar : MergerBody.HoleKind(SpinB, ChargeB);
        /// <summary>When the two bodies touch, and when they have sunk into one (a fifth of that distance apart), in seconds from the wave's peak.</summary>
        public double TouchTime { get; private set; }
        public double FusedTime { get; private set; }

        // The first time, from a little before the peak, at which the bodies are no further apart than `km`.
        double Within(double km)
        {
            double from = -0.05, to = 12.0 * Binary.RingTime;
            for (double t = from; t < to; t += Binary.RingTime * 0.01) if (Binary.Separation(t) <= km) return t;
            return to;
        }

        // Each view's span of time and the clock's speed over it: slow where the milliseconds are.
        void Ranges()
        {
            TouchTime = Within(RadiusAKm + RadiusBKm); FusedTime = Within(0.2 * (RadiusAKm + RadiusBKm));
            bool ns = preset.neutron;
            double ring = Binary.RingTime;
            sourceFrom = ns ? -1.5f : -0.35f;
            // (A heavy pair starts later, so it starts on the sheet: no further apart than StartUnits, or than half as
            // far again as where the two touch and 1.4 times as far as at the peak, when those are further.)
            if (!ns)
            {
                double widest = System.Math.Max(StartUnits * SourceKmPerUnit, System.Math.Max(1.5 * (RadiusAKm + RadiusBKm), 1.4 * Binary.PeakSeparationKm));
                if (Binary.Separation(sourceFrom) > widest)
                {
                    double lo = sourceFrom, hi = -1e-4;
                    for (int i = 0; i < 40; i++) { double mid = 0.5 * (lo + hi); if (Binary.Separation(mid) > widest) lo = mid; else hi = mid; }
                    sourceFrom = (float)hi;
                }
            }
            // (The slow stretch before the peak: shorter for a pair that starts late, so it begins after the start.)
            float slow = ns ? 0.006f : Mathf.Min(0.03f, -sourceFrom / 1.5f);
            ringEnd = Mathf.Max((float)(8.0 * ring), 0.4f * slow);
            // One scale for every event: a unit of the scene is always SourceKmPerUnit km, so two black holes, two
            // neutron stars and a pair of each are seen at their true sizes against one another. What changes from
            // one event to the next is how far the camera stands (SourceFit: 1 for a pair that starts 1,050 km apart).
            sourceKmPerUnit = SourceKmPerUnit;
            SourceFit = Mathf.Max(0.05f, (float)Binary.Separation(sourceFrom) / (7f * SourceKmPerUnit));
            waveUnitsPerSecond = rippleLength * (float)Binary.Frequency(sourceFrom);
            float cross = SheetHalf / waveUnitsPerSecond;
            AnimationCurve curve;
            switch (stage)
            {
                case MergerStage.Source:
                    From = sourceFrom; To = ringEnd + cross;
                    float s1 = (-sourceFrom - slow) / 9f, s2 = (0.6f * slow + ringEnd) / 22f, s3 = cross / 3f;
                    // (The inspiral never slower than the merger: a heavy pair starts a few hundredths of a second
                    // before its peak, and its short inspiral took a fortieth of that a second, slower than all after.)
                    s1 = Mathf.Max(s1, s2);
                    // The two becoming one takes a millisecond or two: slower again from just before they touch
                    // until just after they are one, so it is seen and not a blink.
                    // Two neutron stars run together in a few hundredths of a millisecond, where two black holes
                    // take one or two: the speed is also held to what shows the sinking for FusionSeconds, and
                    // the slow stretch is no wider than the sinking itself on each side, so the wait is not long.
                    float sink = Mathf.Max(1e-7f, (float)(FusedTime - TouchTime)), pad = Mathf.Min(0.08f * slow, 0.5f * sink), edge = 0.5f * pad;
                    float fuseFrom = Mathf.Max(-0.5f * slow, (float)TouchTime - pad), fuseTo = Mathf.Min(0.8f * ringEnd, (float)FusedTime + pad);
                    float fuse = Mathf.Min(s2 * FusionPace, sink / FusionSeconds);
                    curve = fuseTo - fuseFrom > 3f * edge
                        ? SimTimeWarp.Curve((sourceFrom, s1), (-slow, s1), (-0.6f * slow, s2), (fuseFrom - edge, s2), (fuseFrom, fuse), (fuseTo, fuse), (fuseTo + edge, s2), (ringEnd, s2), (ringEnd + 0.2f * cross, s3), ((float)To, s3))
                        : SimTimeWarp.Curve((sourceFrom, s1), (-slow, s1), (-0.6f * slow, s2), (ringEnd, s2), (ringEnd + 0.2f * cross, s3), ((float)To, s3));
                    // (The same view for every event: a heavy pair fills it, a light one is small in it and is gone
                    // nearer to. The camera stood nearer or further by the event, and every pair looked the same size.)
                    ViewTarget = Vector3.zero; ViewDistance = SourceViewDistance; ViewYaw = 20f; ViewPitch = 34f;
                    break;
                case MergerStage.Earth:
                    if (ns)
                    {
                        From = -0.045; To = 1.9;
                        curve = SimTimeWarp.Curve((-0.045f, 0.0045f), (0.03f, 0.0045f), (0.09f, 0.5f), (1.69f, 0.5f), (1.715f, 0.005f), (1.775f, 0.005f), (1.8f, 0.3f), (1.9f, 0.3f));
                    }
                    else
                    {
                        From = -0.17; To = 0.045;
                        curve = SimTimeWarp.Curve((-0.17f, 0.027f), (-0.035f, 0.027f), (-0.025f, 0.004f), (0.02f, 0.004f), (0.03f, 0.02f), (0.045f, 0.02f));
                    }
                    Vector3 mean = Vector3.zero; foreach (var d in detectors) mean += d.Up;
                    Vector3 toCamera = (mean.normalized - 0.5f * Vector3.Dot(mean.normalized, Travel) * Travel + 0.25f * Vector3.up).normalized;
                    ViewTarget = Vector3.zero; ViewDistance = 17f;
                    ViewYaw = Mathf.Atan2(-toCamera.x, -toCamera.z) * Mathf.Rad2Deg; ViewPitch = Mathf.Asin(toCamera.y) * Mathf.Rad2Deg;
                    break;
                case MergerStage.Detector:
                    if (ns) { From = -0.036; To = 0.027; curve = SimTimeWarp.Curve((-0.036f, 0.0045f), (0.027f, 0.0045f)); }
                    else { From = -0.17; To = 0.045; curve = SimTimeWarp.Curve((-0.17f, 0.03f), (-0.03f, 0.03f), (-0.02f, 0.006f), (0.03f, 0.006f), (0.045f, 0.02f)); }
                    ViewTarget = new Vector3(2.6f, -1.6f, 2.6f); ViewDistance = 30f; ViewYaw = 45f; ViewPitch = 36f;   // (aimed under the bench, so it stands above the strips)
                    break;
                default:
                    // From the last orbits, so the tones are seen to begin at the merger: there are none before it.
                    // (Not from far back: the ringing is a few milliseconds and must keep its share of the strip.)
                    From = -1.4 * slow; To = 6.0 * ring;
                    float before = (float)(-From) - slow, t1 = before / 3f, t2 = (float)(0.6f * slow + 6.0 * ring) / 14f;
                    curve = SimTimeWarp.Curve(((float)From, t1), (-slow, t1), (-0.6f * slow, t2), ((float)To, t2));
                    // (The row of sheets, its middle in the middle of the view.)
                    ToneView();
                    break;
            }
            if (!ownCurve) warp.speed = curve;
        }

        // ---- What is drawn -------------------------------------------------------------------------------------------
        GameObject Make(string name, Transform parent, PrimitiveType? shape = null)
        {
            var go = shape.HasValue ? GameObject.CreatePrimitive(shape.Value) : new GameObject(name);
            go.name = name;
            go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            if (go.TryGetComponent<Collider>(out var c)) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); }
            go.transform.SetParent(parent != null ? parent : transform, false);
            if (parent == null) made.Add(go);
            return go;
        }

        Material Mat(Shader shader, string find)
        {
            var s = shader != null ? shader : Shader.Find(find);
            var m = new Material(s != null ? s : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            made.Add(m);
            return m;
        }

        Material Glow(Color core, Color rim, float power = 3f)
        {
            var m = Mat(glowBody, "GWOSC/GlowBody");
            m.SetColor("_Core", core); m.SetColor("_Rim", rim); m.SetFloat("_Power", power);
            return m;
        }

        Transform Part(string name, Transform parent, PrimitiveType shape, Vector3 at, Vector3 size, Material material, Quaternion? turn = null)
        {
            var t = Make(name, parent, shape).transform;
            t.localPosition = at; t.localScale = size; if (turn.HasValue) t.localRotation = turn.Value;
            t.GetComponent<Renderer>().sharedMaterial = material;
            return t;
        }

        void MakeSource()
        {
            sourceRoot = Make("Source", null);
            var sheet = Make("Spacetime and the wave", sourceRoot.transform);
            const int n = 200;
            var verts = new Vector3[(n + 1) * (n + 1)]; var tris = new int[n * n * 6];
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++) verts[z * (n + 1) + x] = new Vector3((x / (float)n * 2f - 1f) * SheetHalf, 0f, (z / (float)n * 2f - 1f) * SheetHalf);
            for (int z = 0, t = 0; z < n; z++)
                for (int x = 0; x < n; x++, t += 6)
                {
                    int v = z * (n + 1) + x;
                    tris[t] = v; tris[t + 1] = v + n + 1; tris[t + 2] = v + 1; tris[t + 3] = v + 1; tris[t + 4] = v + n + 1; tris[t + 5] = v + n + 2;
                }
            var mesh = new Mesh { name = "Sheet", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = verts, triangles = tris };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * SheetHalf, 12f, 2f * SheetHalf));
            made.Add(mesh);
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
            sheetMaterial = Mat(spacetime, "GWOSC/Spacetime");
            sheet.AddComponent<MeshRenderer>().sharedMaterial = sheetMaterial;

            // The wave over the whole story, for the sheet: its size (of the peak's) and its phase at each time.
            const int samples = 4096;
            float end = ringEnd + SheetHalf / waveUnitsPerSecond;
            waveTexture = new Texture2D(samples, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            made.Add(waveTexture);
            var pixels = new Color[samples];
            for (int i = 0; i < samples; i++)
            {
                double t = sourceFrom + (end - sourceFrom) * (i + 0.5) / samples;
                pixels[i] = new Color((float)(Binary.Amplitude(t) / Binary.PeakAmplitude), (float)Binary.Phase(t), 0f, 1f);
            }
            waveTexture.SetPixels(pixels); waveTexture.Apply(false);
            sheetMaterial.SetTexture("_Wave", waveTexture);
            sheetMaterial.SetFloat("_Start", sourceFrom); sheetMaterial.SetFloat("_End", end);
            sheetMaterial.SetFloat("_Speed", waveUnitsPerSecond); sheetMaterial.SetFloat("_Half", SheetHalf);
            sheetMaterial.SetFloat("_Cell", 1f); sheetMaterial.SetFloat("_Ripple", SheetRipple);

            bool ns = preset.neutron;
            // A black hole is black, with a thin pale rim (the light that grazes it); a neutron star shines blue-white,
            // as a body at a million degrees does. Each body by its own mass: one may be either.
            // (Each body in its kind's colours: a hole black, told from the other kinds of hole by its rim.)
            Material Body(BodyKind kind) { var (core, rim) = MergerBody.Colours(kind); return MergerBody.IsBlackHole(kind) ? Glow(core, rim) : Glow(core, rim, 1.6f); }
            bodyAMat = Body(KindA);
            bodyBMat = Body(KindB); // (A hole that is left is drawn as the two were, black with the same rim: it was paler, a grey ball in their place.)
            remnantMat = ns ? Glow(new Color(1f, 0.92f, 0.8f), Color.white, 2.2f) : Glow(Color.black, new Color(0.55f, 0.75f, 1f));
            bodyA = Part("Body 1", sourceRoot.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, bodyAMat);
            bodyB = Part("Body 2", sourceRoot.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, bodyBMat);
            remnant = Part("Remnant", sourceRoot.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, remnantMat);

            // The Tones view: beside the main sheet (the full wave), a sheet for each tone of the remnant in its colour,
            // its own ringing alone (the (4,4,0) with four arms), read across as a sum: full = (2,2,0) + (2,2,1) + ...;
            // or, overlaid, each laid over the full wave's sheet (ShowSource).
            // (Under the main sheet they were hidden by it.)
            tonePlanes.Clear(); toneMats.Clear(); planeModes.Clear(); toneHoles.Clear();
            var modes = ValidTones;
            for (int i = 0; i < modes.Count; i++)
            {
                var mode = modes[i]; int l = mode.l, m = mode.m, k = mode.n;
                var tone = Binary.Tone(l, m, k);
                var plane = Make($"Tone {mode.Name}", sourceRoot.transform);
                plane.transform.localPosition = RowStep * (i + 1);
                plane.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = Mat(spacetime, "GWOSC/Spacetime");
                plane.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var tex = new Texture2D(samples, 1, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                made.Add(tex);
                var px = new Color[samples];
                for (int j = 0; j < samples; j++)
                {
                    double t = sourceFrom + (end - sourceFrom) * (j + 0.5) / samples;
                    // (Each at its own full height, so a faint tone is seen too: its share is in its sign. It starts over
                    // the half millisecond each side of the peak, as the full wave's sheet hands over to the tones: it
                    // started at once, a step that ran out over its sheet.)
                    double ramp = System.Math.Clamp((t + 0.0005) / 0.001, 0.0, 1.0); ramp = ramp * ramp * (3.0 - 2.0 * ramp);
                    px[j] = new Color((float)(ramp * System.Math.Exp(-System.Math.Max(t, 0.0) / tone.DecayTime)), (float)(2.0 * System.Math.PI * tone.Frequency * t + mode.phase), 0f, 1f);
                }
                tex.SetPixels(px); tex.Apply(false);
                mat.SetTexture("_Wave", tex);
                mat.SetFloat("_Start", sourceFrom); mat.SetFloat("_End", end);
                // (Each tone's ripples run out one ripple length a cycle of its own, as the main sheet's do of the wave
                // where the view starts: at that sheet's speed a tone spread 1.3 units in 6 ms and was gone.)
                mat.SetFloat("_Speed", rippleLength * (float)tone.Frequency); mat.SetFloat("_Half", SheetHalf);
                mat.SetFloat("_Cell", 1f); mat.SetFloat("_Ripple", 1.4f); mat.SetFloat("_M", m); mat.SetFloat("_Near", 1.5f);
                mat.SetVector("_BodyA", new Vector4(0f, 0f, 0f, 1f)); mat.SetVector("_BodyB", new Vector4(0f, 0f, 0f, 1f));
                Color c = ToneColour(toneModes.IndexOf(mode));
                mat.SetColor("_Color", new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.7f));
                mat.SetColor("_Line", Color.Lerp(c, Color.white, 0.5f));
                mat.SetColor("_Crest", Color.Lerp(c, Color.white, 0.25f));
                mat.SetColor("_Trough", c * 0.25f);
                tonePlanes.Add(plane.transform); toneMats.Add(mat); planeModes.Add(mode);
                toneHoles.Add(Part($"Remnant {mode.Name}", plane.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, remnantMat));
                plane.SetActive(false);
            }
            // The same tones for the one sheet: a row each of the texture (size and phase over the sheet's seconds).
            tonesTexture = new Texture2D(samples, MaxSheetTones, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            made.Add(tonesTexture);
            var rows = new Color[samples * MaxSheetTones];
            for (int i = 0; i < modes.Count && i < MaxSheetTones; i++)
            {
                var tone = Binary.Tone(modes[i].l, modes[i].m, modes[i].n);
                for (int j = 0; j < samples; j++)
                {
                    double t = sourceFrom + (end - sourceFrom) * (j + 0.5) / samples;
                    // (Before the peak at its starting size and phase carried back: the shader hands the sheet over from
                    // the orbits' wave to the tones about the peak, and needs them there.)
                    rows[i * samples + j] = new Color((float)System.Math.Exp(-System.Math.Max(0.0, t) / tone.DecayTime), (float)(2.0 * System.Math.PI * tone.Frequency * t + modes[i].phase), 0f, 1f);
                }
            }
            tonesTexture.SetPixels(rows); tonesTexture.Apply(false);
            sheetMaterial.SetTexture("_Tones", tonesTexture);
            sheetMaterial.SetFloat("_ToneCount", 0f);
            sourceRoot.transform.localScale = Vector3.one * (stage == MergerStage.Tones ? ToneScale : 1f);
            laidOut = toneLayout;
        }

        void MakeEarth()
        {
            earthRoot = Make("Earth", null);
            var globeMat = Mat(globe, "GWOSC/Globe");
            if (earthMap != null) { globeMat.SetTexture("_Map", earthMap); globeMat.SetFloat("_HasMap", 1f); }
            Part("Globe", earthRoot.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * (2f * GlobeRadius), globeMat);
            Transform Mark(GwDetector d, Material m, float size)
            {
                Vector3 up = d.Up;
                var mark = Make(d.Code, earthRoot.transform).transform;
                mark.localPosition = up * (GlobeRadius * 1.012f);
                // (Its own x arm is the mark's forward: each observatory's L lies as the real one does.)
                mark.localRotation = Quaternion.LookRotation(d.ArmX, up);
                mark.localScale = Vector3.one * size;
                // (An L of two arms: drawn 400 km long, a hundred times an observatory's 4 km.)
                Vector3 y = Quaternion.Inverse(mark.localRotation) * d.ArmY;
                Part("Arm", mark, PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), new Vector3(0.035f, 0.035f, 0.2f), m);
                Part("Arm", mark, PrimitiveType.Cube, y * 0.1f, new Vector3(0.035f, 0.035f, 0.2f), m, Quaternion.LookRotation(y, Vector3.up));
                Part("Corner", mark, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.07f, m);
                return mark;
            }
            for (int i = 0; i < detectors.Count; i++) marks.Add(Mark(detectors[i], Glow(ColourOf(detectors[i]), Color.white, 2f), 1f));
            // The observatories with no data for this event: there, in grey, a little smaller.
            idle.Clear();
            var grey = Glow(new Color(0.42f, 0.44f, 0.48f), new Color(0.7f, 0.72f, 0.76f), 2f);
            foreach (var d in GwDetectors.All)
                if (!detectors.Exists(used => used.Code == d.Code)) { Mark(d, grey, 0.8f); idle.Add(d); }
            var planeMat = Mat(null, "Sprites/Default");
            Quaternion facing = Quaternion.LookRotation(Travel);
            LineRenderer Ring(string name, float width)
            {
                var ring = Make(name, earthRoot.transform).AddComponent<LineRenderer>();
                ring.sharedMaterial = planeMat; ring.useWorldSpace = false; ring.loop = true; ring.positionCount = ringPoints.Length;
                ring.widthMultiplier = width; ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return ring;
            }
            // The wave on its way: white rings across its line of travel, at its crests and troughs.
            for (int i = 0; i < 64; i++) planes.Add(Ring("Wave ring", 0.05f));
            // At each observatory a ring of free masses lying on the ground round its L, in the observatory's colour
            // (Hanford red, Livingston blue), grey for one with no data: the wave there squeezes it one way and
            // stretches it the other, as it does the arms.
            foreach (var d in detectors) rings.Add(Ring($"Ring {d.Code}", 0.05f));
            foreach (var d in idle) idleRings.Add(Ring($"Ring {d.Code} (no data)", 0.04f));
            // The surface the rings lie on: a tube along the wave's path whose section is the circle as the wave has
            // it at each place, so it swells one way and the other between the rings without a break (the strain is
            // smooth: nothing is fitted through the rings).
            var tube = Make("Wave surface", earthRoot.transform);
            tubeMesh = new Mesh { name = "Wave surface", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            tubeMesh.MarkDynamic(); made.Add(tubeMesh);
            tubeVerts = new Vector3[(TubeAlong + 1) * TubeRound]; tubeColours = new Color32[tubeVerts.Length];
            var tubeTris = new int[TubeAlong * TubeRound * 6];
            for (int i = 0, n = 0; i < TubeAlong; i++)
                for (int j = 0; j < TubeRound; j++, n += 6)
                {
                    int a = i * TubeRound + j, b = i * TubeRound + (j + 1) % TubeRound, c = a + TubeRound, e = b + TubeRound;
                    tubeTris[n] = a; tubeTris[n + 1] = c; tubeTris[n + 2] = b; tubeTris[n + 3] = b; tubeTris[n + 4] = c; tubeTris[n + 5] = e;
                }
            tubeMesh.vertices = tubeVerts; tubeMesh.colors32 = tubeColours; tubeMesh.triangles = tubeTris;
            tubeMesh.bounds = new Bounds(Vector3.zero, Vector3.one * (GlobeRadius * 12f));
            tube.AddComponent<MeshFilter>().sharedMesh = tubeMesh;
            var tubeRenderer = tube.AddComponent<MeshRenderer>();
            tubeRenderer.sharedMaterial = planeMat; tubeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gammaPlane = Part("Gamma rays", earthRoot.transform, PrimitiveType.Quad, Vector3.zero, Vector3.one * (GlobeRadius * 3.2f), planeMat, facing);
            gammaPlane.gameObject.SetActive(false);
            block ??= new MaterialPropertyBlock();
        }

        void MakeBench()
        {
            // A tree, as the parts belong together: the laser with its beam, each arm with its two hanging masses
            // (each mass with its bar and wires) and its beam, the photodetector with the beam into it and the
            // screen of what it sees. Every group sits at the bench's origin unturned, so all positions here are
            // the bench's own.
            benchRoot = Make("Interferometer", null);
            var b = benchRoot.transform;
            var metal = Glow(new Color(0.16f, 0.18f, 0.22f), new Color(0.5f, 0.55f, 0.65f), 2f);
            var glass = Glow(new Color(0.35f, 0.55f, 0.7f), new Color(0.85f, 0.95f, 1f), 1.5f);
            var wireMat = Mat(null, "Sprites/Default");
            var light = Mat(null, "Sprites/Default");
            Quaternion alongX = Quaternion.Euler(0f, 0f, 90f), alongZ = Quaternion.Euler(90f, 0f, 0f);
            Vector3 mirror = new(0.9f, 0.07f, 0.9f);
            Transform Group(string name, Transform parent) => Make(name, parent).transform;
            LineRenderer Beam(string name, Transform parent, float width)
            {
                var line = Make(name, parent).AddComponent<LineRenderer>();
                line.sharedMaterial = light; line.useWorldSpace = false; line.widthMultiplier = width; line.positionCount = 2; line.numCapVertices = 4;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return line;
            }
            LineRenderer Wire(string name, Transform parent)
            {
                var w = Make(name, parent).AddComponent<LineRenderer>();
                w.sharedMaterial = wireMat; w.useWorldSpace = false; w.widthMultiplier = 0.025f; w.positionCount = 2;
                w.startColor = w.endColor = new Color(0.62f, 0.66f, 0.74f); w.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return w;
            }
            // Each mass hangs from two wires, from the ends of a bar over it down to its two sides: so it is free
            // along the beam (the ground's shaking does not reach it, the wave does), and the four swing as the wave
            // stretches and squeezes each arm in its own way. (What is measured is the length between an arm's two
            // mirrors: seen from the beam splitter, as drawn here, the end mirror moves and the input one a little.)
            Transform Hung(string name, Transform arm, Vector3 at, Vector3 along, Vector3 across, Quaternion turn, List<Hanging> into)
            {
                var suspension = Group(name, arm);
                var mass = Part("Mirror", suspension, PrimitiveType.Cylinder, at, mirror, glass, turn);
                Part("Bar", suspension, PrimitiveType.Cube, at + Vector3.up * WireLength, Vector3.one * 0.08f + across * (2f * MirrorRadius + 0.2f), metal);
                var hanging = new Hanging { mass = mass, at = at, along = along, across = across, turn = turn };
                for (int side = 0; side < 2; side++)
                {
                    var w = Wire(side == 0 ? "Wire (left)" : "Wire (right)", suspension);
                    Vector3 edge = at + across * (side == 0 ? -MirrorRadius : MirrorRadius);
                    w.SetPosition(0, edge + Vector3.up * WireLength); w.SetPosition(1, edge);
                    hanging.wires[side] = w;
                }
                into.Add(hanging);
                return mass;
            }

            var laser = Group("Laser", b);
            Part("Body", laser, PrimitiveType.Cube, new Vector3(-3.2f, 0f, 0f), new Vector3(1.4f, 0.5f, 0.5f), metal);
            var feed = Beam("Beam", laser, 0.07f); feed.SetPosition(0, new Vector3(-2.5f, 0f, 0f)); feed.SetPosition(1, Vector3.zero);
            feed.startColor = feed.endColor = new Color(1f, 0.2f, 0.15f, 0.9f);

            Part("Beam splitter", b, PrimitiveType.Cube, Vector3.zero, new Vector3(0.9f, 0.6f, 0.05f), glass, Quaternion.Euler(0f, 45f, 0f));

            hangingX.Clear(); hangingY.Clear();
            var armX = Group("Arm X", b);
            Hung("Inner mass X", armX, new Vector3(InnerAt, 0f, 0f), Vector3.right, Vector3.forward, alongX, hangingX);
            etmX = Hung("Test mass X", armX, new Vector3(Arm, 0f, 0f), Vector3.right, Vector3.forward, alongX, hangingX);
            beamX = Beam("Beam", armX, 0.1f);
            var armY = Group("Arm Y", b);
            Hung("Inner mass Y", armY, new Vector3(0f, 0f, InnerAt), Vector3.forward, Vector3.right, alongZ, hangingY);
            etmY = Hung("Test mass Y", armY, new Vector3(0f, 0f, Arm), Vector3.forward, Vector3.right, alongZ, hangingY);
            beamY = Beam("Beam", armY, 0.1f);
            beamX.startColor = beamX.endColor = beamY.startColor = beamY.endColor = new Color(1f, 0.25f, 0.18f, 0.95f);

            var detectorGroup = Group("Photodetector", b);
            Part("Body", detectorGroup, PrimitiveType.Cube, new Vector3(0f, 0f, -3f), new Vector3(0.6f, 0.6f, 0.4f), metal);
            beamOut = Beam("Beam in", detectorGroup, 0.07f);
            beamOut.SetPosition(0, Vector3.zero); beamOut.SetPosition(1, new Vector3(0f, 0f, -2.8f));
            fringeMaterial = Mat(fringe, "GWOSC/Fringe");
            // What the photodetector sees, on a small screen beside it, turned to the camera each frame.
            darkPort = Part("What it sees", detectorGroup, PrimitiveType.Quad, DarkPortAt, Vector3.one * 1.3f, fringeMaterial);
        }

        // ---- The plots ------------------------------------------------------------------------------------------------
        static void Read(TextAsset file, out float[] x, out float[] y)
        {
            var xs = new List<float>(); var ys = new List<float>();
            foreach (var line in file.text.Split('\n'))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                xs.Add(float.Parse(parts[0], CultureInfo.InvariantCulture)); ys.Add(float.Parse(parts[1], CultureInfo.InvariantCulture));
            }
            x = xs.ToArray(); y = ys.ToArray();
        }

        PlotCurve Model(string name, Color colour, float from, float to, System.Func<double, double> value, float width = 2f)
        {
            const int n = 2400;
            var c = new PlotCurve { name = name, colour = colour, width = width, x = new float[n], y = new float[n] };
            for (int i = 0; i < n; i++) { double t = from + (to - from) * i / (n - 1.0); c.x[i] = (float)t; c.y[i] = (float)value(t); }
            return c;
        }

        void MakeRows()
        {
            Rows.Clear();
            bool ns = preset.neutron;
            double peak = Binary.PeakAmplitude;
            float from = ns ? -0.03f : -0.17f, to = ns ? 0.006f : 0.045f;
            if (stage == MergerStage.Source)
            {
                var row = new PlotRow { name = "Strain at the source", code = "Source", about = "The model at the source: inspiral, coalescence, ringing. The peak is 1.", title = "Strain at the source: model. The peak is 1.", xMin = ns ? -0.03f : sourceFrom, xMax = ringEnd * 1.5f, yMax = 1.15f };
                // The three parts of the signal, each in its colour: the inspiral, the coalescence, the ringing.
                float c1 = Mathf.Max(row.xMin, CoalescenceFrom), c2 = Mathf.Min(row.xMax, RingingFrom);
                row.curves.Add(Model("Inspiral", InspiralColour, row.xMin, c1, t => Binary.Strain(t) / peak));
                row.curves.Add(Model("Coalescence", CoalescenceColour, c1, c2, t => Binary.Strain(t) / peak));
                row.curves.Add(Model("Ringing", RingingColour, c2, row.xMax, t => Binary.Strain(t) / peak));
                row.merger = 0f; row.signal = t => Binary.Strain(t) / peak;
                Rows.Add(row);
            }
            else if (stage == MergerStage.Tones)
            {
                // (How loud each tone starts is not given by the remnant alone: set in the list to show them, the
                // overtone against the fundamental as fits to numerical relativity find it.)
                rowsShownHash = ShownHash();
                var modes = ValidTones.FindAll(x => x.shown);
                var list = modes.ConvertAll(x => Binary.Tone(x.l, x.m, x.n));
                var row = new PlotRow { name = "Ringdown", code = "Ringdown", about = "White: the full wave (model). Colours: each tone of the new black hole.", title = "Ringdown: white, the full wave (model); colours, each tone of the black hole after the merger.", xMin = (float)From, xMax = (float)To, yMax = 1.6f };
                System.Func<int, double, double> one = (i, t) => t < 0 ? 0 : modes[i].loudness * System.Math.Exp(-t / list[i].DecayTime) * System.Math.Cos(2.0 * System.Math.PI * list[i].Frequency * t + modes[i].phase);
                // (Before the peak the wave is the orbit's; after it, the tones shown, added.)
                System.Func<double, double> whole = t => { if (t < 0) return Binary.Strain(t) / peak; double s = 0; for (int i = 0; i < modes.Count; i++) s += one(i, t); return s; };
                row.curves.Add(Model("the wave", Color.white, row.xMin, row.xMax, whole, 2.5f));
                row.merger = 0f; row.signal = whole;
                for (int i = 0; i < modes.Count; i++)
                {
                    int k = i;
                    row.curves.Add(Model($"{modes[i].Name}: {list[i].Frequency:0} Hz, decay time {list[i].DecayTime * 1000.0:0.0} ms", ToneColour(toneModes.IndexOf(modes[i])), 0f, row.xMax, t => one(k, t), 1.6f));
                }
                Rows.Add(row);
            }
            else if (HasData)
            {
                // GW150914: Livingston first, then Hanford. The files' clock starts at 09:50:45 UTC; here time 0 is the
                // peak passing the Earth's centre, so Livingston's template peaks at its own arrival.
                Read(template[1], out var lx, out var ly);
                int at = 0; for (int i = 1; i < ly.Length; i++) if (Mathf.Abs(ly[i]) > Mathf.Abs(ly[at])) at = i;
                float zero = lx[at] - (float)Arrival[0];
                for (int d = 0; d < 2; d++)
                {
                    if (stage == MergerStage.Detector && d != detector && !Overlay) continue;
                    if (stage == MergerStage.Earth && !IfoOn(d)) continue;
                    int file = d == 0 ? 1 : 0;   // (the fields hold Hanford then Livingston)
                    string code = detectors[d].Code;
                    var row = new PlotRow { name = $"{code} strain", code = code, detector = d, recorded = true, title = $"{code} strain: recorded by {detectors[d].Name} (GWOSC, filtered), x 1e21. White: the template.", about = "Recorded (GWOSC, the discovery paper's figure 1), filtered, x 1e21. White: the template.", xMin = from, xMax = to, yMax = 1.35f };
                    Read(recorded[file], out var x, out var y); for (int i = 0; i < x.Length; i++) x[i] -= zero;
                    row.curves.Add(new PlotCurve { name = $"{code} recorded", colour = ColourOf(detectors[d]), width = 2.4f, x = x, y = y });
                    row.merger = (float)Arrival[d]; row.signal = Sampled(x, y);
                    if (template.Length > file && template[file] != null)
                    {
                        Read(template[file], out var tx, out var ty); for (int i = 0; i < tx.Length; i++) tx[i] -= zero;
                        row.curves.Add(new PlotCurve { name = $"{code} template", colour = new Color(1f, 1f, 1f, 0.9f), width = 1.3f, x = tx, y = ty });
                    }
                    Rows.Add(row);
                }
            }
            else
            {
                // (The strips run from before the first observatory's peak to after the last one's.)
                double first = Arrival[0], last = Arrival[0];
                foreach (double a in Arrival) { first = System.Math.Min(first, a); last = System.Math.Max(last, a); }
                from += (float)first; to += (float)last;
                for (int d = 0; d < detectors.Count; d++)
                {
                    if (stage == MergerStage.Detector && d != detector && !Overlay) continue;
                    if (stage == MergerStage.Earth && !IfoOn(d)) continue;
                    double late = Arrival[d];
                    string code = detectors[d].Code;
                    if (cleaned.TryGetValue(code, out var real))
                    {
                        // Its own recording, whitened and band-passed; white, the model fitted to it through the same filter.
                        var rec = new PlotRow { name = $"{code} strain", code = code, detector = d, recorded = true, rate = real.rate, title = $"{code} strain: recorded by {detectors[d].Name} (GWOSC), whitened, {real.low:0} to {real.high:0} Hz. White: the model, fitted.", about = real.Clear ? $"Recorded (GWOSC), whitened, {real.low:0}-{real.high:0} Hz. White: the model, fitted." : $"Recorded (GWOSC), whitened, {real.low:0}-{real.high:0} Hz. The chirp is under the noise here: see the Q-transform.", xMin = from, xMax = to, yMax = 1.6f };
                        rec.curves.Add(new PlotCurve { name = $"{code} recorded", colour = ColourOf(detectors[d]), width = 1.6f, x = real.x, y = real.y });
                        rec.curves.Add(new PlotCurve { name = $"{code} model", colour = new Color(1f, 1f, 1f, 0.9f), width = 1.3f, x = real.x, y = real.model });
                        rec.merger = (float)late; rec.signal = Sampled(real.x, real.y);
                        Rows.Add(rec);
                        continue;
                    }
                    // (At the Earth each detector's strip is the wave times its answer to it: what it would measure.)
                    double answer = stage == MergerStage.Earth ? Response(d) : 1.0;
                    var row = new PlotRow { name = $"{code} strain", code = code, detector = d, title = stage == MergerStage.Earth ? $"{code} strain: model + simulated noise, as {detectors[d].Name} measures it (response {answer:+0.00;-0.00}). White: the model." : $"{code} strain: model + simulated noise at {detectors[d].Name}. White: the model, its peak 1.", about = stage == MergerStage.Earth ? $"Model + simulated noise, as it measures it (response {answer:+0.00;-0.00}). White: the model." : "Model + simulated noise. White: the model.", xMin = from, xMax = to, yMax = 1.6f };
                    System.Func<double, double> model = t => answer * Binary.Strain(t - late) / peak;
                    var noise = Noise(detectors[d], from, to, d);
                    System.Func<double, double> data = t => model(t) + noise(t);
                    row.curves.Add(Model($"{code} model + noise", ColourOf(detectors[d]), from, to, data, 1.6f));
                    row.curves.Add(Model($"{code} model", new Color(1f, 1f, 1f, 0.9f), from, to, model, 1.3f));
                    row.merger = (float)late; row.signal = data;
                    Rows.Add(row);
                }
            }
            // All the detectors in one strip, one over another: each in its colour, its model (or template) in a
            // lighter shade of it; the merger line and the Q-transform the detector looked at.
            if (stage == MergerStage.Detector && Overlay && Rows.Count > 1)
            {
                int mine = Mathf.Clamp(detector, 0, Rows.Count - 1);
                var codes = new List<string>(); foreach (var r in Rows) codes.Add(r.name.Split(' ')[0]);
                var all = new PlotRow { name = Rows[mine].name, code = "All", detector = Rows[mine].detector, recorded = Rows[mine].recorded, rate = Rows[mine].rate, about = (Rows[mine].recorded ? "Recorded" : "Model + simulated noise") + ", every observatory over another; models lighter.", title = $"{string.Join(", ", codes)} strain: {(HasData ? "recorded" : "model + simulated noise")}; {(HasData ? "template" : "model")} lighter.", xMin = Rows[0].xMin, xMax = Rows[0].xMax, merger = Rows[mine].merger, signal = Rows[mine].signal };
                for (int i = 0; i < Rows.Count; i++)
                {
                    all.yMax = Mathf.Max(all.yMax, Rows[i].yMax);
                    Color own = Rows[i].curves[0].colour;
                    for (int k = 0; k < Rows[i].curves.Count; k++)
                    {
                        var c = Rows[i].curves[k];
                        // (The data a little thinner and see-through, so the three show through each other.)
                        // (Named once a detector in the legend: its code on the data, nothing on its model.)
                        if (k == 0) { c.width = 1.3f; c.colour = new Color(own.r, own.g, own.b, 0.75f); c.name = codes[i]; }
                        else { c.width = 1.8f; c.colour = Color.Lerp(own, Color.white, 0.55f); c.name = ""; }
                        all.curves.Add(c);
                    }
                }
                Rows.Clear(); Rows.Add(all);
            }
            MakeSpectrogram();
            RowsVersion++;
        }

        /// <summary>The noise in a detector, of the model's peak (1): band-limited to the wave's band and as strong as
        /// gives the event its signal to noise in this detector (the network's shared evenly; 12 when not known).</summary>
        public const float NoiseBand = 512f;
        // Simulated noise for detector `d` over a strip: white noise drawn at twice NoiseBand (so it holds no higher
        // frequencies than the wave's), between its samples by a straight line. The same each time for an event and
        // a detector (its seed is from their names). Its size: SNR^2 = the sum over its samples of the model^2 / sigma^2.
        System.Func<double, double> Noise(GwDetector detector, float from, float to, int d)
        {
            double rate = 2.0 * NoiseBand, peak = Binary.PeakAmplitude, late = Arrival[d];
            int n = Mathf.Max(2, (int)((to - from) * rate) + 2);
            double power = 0.0;
            for (int i = 0; i < n; i++) { double m = Binary.Strain(from + i / rate - late) / peak; power += m * m; }
            double snr = preset.snr > 0.0 ? preset.snr : 12.0, mine = snr / System.Math.Sqrt(System.Math.Max(1, detectors.Count));
            double sigma = System.Math.Sqrt(power) / mine;
            uint seed = 2166136261u; foreach (char ch in preset.name + detector.Code) seed = (seed ^ ch) * 16777619u;
            var random = new System.Random((int)(seed & 0x7fffffff));
            var v = new double[n];
            for (int i = 0; i < n; i += 2)
            {
                // (Box-Muller: two Gaussian numbers from two uniform ones.)
                double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble(), r = System.Math.Sqrt(-2.0 * System.Math.Log(u1));
                v[i] = sigma * r * System.Math.Cos(2.0 * System.Math.PI * u2);
                if (i + 1 < n) v[i + 1] = sigma * r * System.Math.Sin(2.0 * System.Math.PI * u2);
            }
            return t =>
            {
                double at = (t - from) * rate;
                if (at < 0.0 || at >= n - 1) return 0.0;
                int i = (int)at;
                return v[i] + (v[i + 1] - v[i]) * (at - i);
            };
        }

        // A recorded strip as a signal against time: between its samples by a straight line, 0 outside them.
        static System.Func<double, double> Sampled(float[] x, float[] y) => t =>
        {
            if (x.Length < 2 || t < x[0] || t > x[x.Length - 1]) return 0.0;
            double step = (x[x.Length - 1] - x[0]) / (x.Length - 1.0), at = (t - x[0]) / step;
            int i = System.Math.Min((int)at, x.Length - 2);
            return y[i] + (y[i + 1] - y[i]) * (at - i);
        };

        // The first row's Q-transform: from where a window of Q cycles still fits in the strip (16 Hz at the least)
        // to 1 kHz (2 kHz for neutron stars, whose wave climbs higher), and under half the data's own rate.
        // In Play it is worked out off the main thread and its picture made when it is done (SpectrogramLanding): it
        // took some 280 ms on a fast Mac (the best Q of nine, then the picture), made again for every recording
        // GWOSC sent, three for GW170817, and the scene stood still that long, seconds on a slower computer. Only
        // the last asked for is shown (spectrogramAsked); out of Play (the tests) it is made at once.
        int spectrogramAsked;
        void MakeSpectrogram()
        {
            spectrogramAsked++;
            if (Spectrogram != null) { if (Application.isPlaying) Destroy(Spectrogram); else DestroyImmediate(Spectrogram); Spectrogram = null; }
            if (Rows.Count == 0 || Rows[0].signal == null) return;
            var row = Rows[0];
            double span = row.xMax - row.xMin;
            // (Where a window of q cycles still fits in the strip: 16 Hz at the least.)
            double LowFor(double q) => System.Math.Max(16.0, 2.0 * q / (2.0 * System.Math.PI * span));
            float high = preset.neutron ? 2048f : 1024f;
            if (row.rate > 0) high = Mathf.Min(high, 0.45f * row.rate);
            else if (stage != MergerStage.Source && stage != MergerStage.Tones && HasData)
            {
                var c = row.curves[0];
                high = Mathf.Min(high, 0.45f * (c.x.Length - 1) / Mathf.Max(1e-6f, c.x[c.x.Length - 1] - c.x[0]));
            }
            var signal = row.signal;
            double from = row.xMin, to = row.xMax;
            SpectrogramWork Work()
            {
                double q = QTransform.BestQ(signal, from, to, high, LowFor);
                float low = (float)LowFor(q);
                return new SpectrogramWork { q = (float)q, low = low, high = high, amplitude = high <= low * 2f ? null : QTransform.Amplitude(signal, from, to, 320, low, high, 80, q) };
            }
            if (!Application.isPlaying || !isActiveAndEnabled) { Land(Work()); return; }
            StartCoroutine(SpectrogramLanding(System.Threading.Tasks.Task.Run(Work), spectrogramAsked));
        }

        sealed class SpectrogramWork { public float q, low, high; public float[,] amplitude; }

        System.Collections.IEnumerator SpectrogramLanding(System.Threading.Tasks.Task<SpectrogramWork> work, int asked)
        {
            while (!work.IsCompleted) yield return null;
            if (asked == spectrogramAsked && !work.IsFaulted && !work.IsCanceled) Land(work.Result);
        }

        void Land(SpectrogramWork done)
        {
            SpectrogramQ = done.q;
            if (done.amplitude == null) return;
            SpectrogramLow = done.low; SpectrogramHigh = done.high;
            Spectrogram = QTransform.Picture(done.amplitude);
        }

        /// <summary>A tone of the last view shown or hidden.</summary>
        public void Tone(int i, bool on)
        {
            if (toneModes == null || i < 0 || i >= toneModes.Count) return;
            toneModes[i].shown = on;
            if (stage == MergerStage.Tones) { MakeRows(); ToneView(); }
        }

        /// <summary>A tone added to the list (shown), if there is a fit for it and it is not there yet: the sheets
        /// are made again. Its loudness, set to show it: a third of the fundamental's, less for each overtone.</summary>
        public bool AddTone(int l, int m, int n)
        {
            if (!GwBinary.HasTone(l, m, n)) return false;
            toneModes ??= new List<MergerToneMode>();
            if (toneModes.Exists(x => x != null && x.l == l && x.m == m && x.n == n)) return false;
            float fundamental = toneModes.Count > 0 && toneModes[0] != null ? toneModes[0].loudness : 1.5f;
            toneModes.Add(new MergerToneMode { l = l, m = m, n = n, loudness = fundamental / (3f * (n + 1)), phase = n * Mathf.PI });
            return true;
        }

        /// <summary>Tone number i taken out of the list: the sheets are made again.</summary>
        public void RemoveTone(int i) { if (toneModes != null && i >= 0 && i < toneModes.Count) toneModes.RemoveAt(i); }

        /// <summary>The Tones view as a row read as a sum (false) or each tone laid over the full wave (true).</summary>
        public void OverlayTones(bool on) => LayOutTones(on ? MergerToneLayout.Sheet : MergerToneLayout.Row);

        /// <summary>The Tones view's tones on one sheet, in a row or each on its grid laid over the others.</summary>
        public void LayOutTones(MergerToneLayout layout) { toneLayout = layout; LayTones(); }

        /// <summary>The overlaid grids lifted apart by so many squares each (0: all in the same place).</summary>
        public void OffsetTones(float offset) { toneOffset = Mathf.Clamp(offset, 0f, 20f); LayTones(); }

        // (The whole drawn smaller for the row, as it is long.)
        float ToneScale => toneLayout == MergerToneLayout.Row ? ToneRowScale : 1f;

        // The sheets laid out as Tones Overlaid says, and the view on them; done again when it changes, however it
        // is set (the panel, the Inspector, a tour step and the tour putting it back).
        MergerToneLayout laidOut;
        float laidOffset;
        void LayTones()
        {
            laidOut = toneLayout; laidOffset = toneOffset;
            if (stage != MergerStage.Tones) return;
            if (sourceRoot != null) sourceRoot.transform.localScale = Vector3.one * ToneScale;
            ToneView();
        }

        // Where the Tones view looks: along the row of the sheets shown, its middle in the middle of the view, from
        // far enough for all of them; overlaid, at the one sheet, as near as the merger's own view.
        void ToneView()
        {
            int shown = 0;
            foreach (var t in ValidTones) if (t.shown) shown++;
            ViewYaw = ToneYaw; ViewPitch = 32f;
            if (toneLayout == MergerToneLayout.Sheet) { ViewTarget = Vector3.zero; ViewDistance = SourceViewDistance * 1.25f; return; }
            // (Overlaid: at the grids as at the one sheet; lifted apart, at the middle of the pile and further back as
            // it is higher.)
            if (toneLayout == MergerToneLayout.Overlay)
            {
                float high = shown * toneOffset;
                ViewTarget = Vector3.up * (0.5f * high); ViewDistance = SourceViewDistance * 1.25f + 2.4f * high;
                return;
            }
            // (In a row: the whole row and its signs in view at the camera's 40 degrees, a little over it.)
            float wide = (shown * ToneSpacing + 2f * SheetHalf) * ToneRowScale;
            ViewTarget = RowStep * (0.5f * shown * ToneRowScale);
            ViewPitch = 34f;
            ViewDistance = 0.9f * wide + 10f;
        }

        /// <summary>The pitch the sound is heard at: <see cref="pitch"/>, or the event's own (<see cref="AutoPitch"/>)
        /// when it is 0.</summary>
        public int HeardPitch => pitch > 0 ? pitch : Binary == null ? 1 : AutoPitch(Binary.PeakFrequency);

        /// <summary>The top of the band a wave's peak is brought into by <see cref="AutoPitch"/>, hertz: its peak between
        /// half this and this.</summary>
        public const float PeakBand = 700f;

        /// <summary>The octaves up (1 to 16 times) that bring a wave's peak between half <see cref="PeakBand"/> and it,
        /// where laptop speakers and the ear hear a pure tone: 1 when it is already over half.</summary>
        public static int AutoPitch(double peakHertz)
        {
            int k = 1;
            while (k < 16 && peakHertz * k * 2.0 <= PeakBand) k *= 2;
            return k;
        }

        /// <summary>A tone held: how quiet it is made, of what it would be, once its pitch hardly moves (the slow motion
        /// about the merger, the ringing played slowly): -9 dB. A note held at the peak for seconds tires the ear where
        /// the same note swept by in a fifth of a second does not.</summary>
        public const float HeldShare = 0.35f;
        /// <summary>The sweep, octaves a real second, from which a tone is heard as moving and is not made quieter.</summary>
        public const float SweepHeard = 0.5f;
        /// <summary>How fast the held share follows: down over about a second, back in a fifth of one.</summary>
        public const float HeldDown = 1f, HeldUp = 5f;

        /// <summary>The share the tone is given at a sweep of so many octaves a real second (<see cref="HeldShare"/> to 1).</summary>
        public static float HeldTarget(float octavesASecond) => Mathf.Lerp(HeldShare, 1f, Mathf.Clamp01(octavesASecond / SweepHeard));

        /// <summary>The share the tone has now, of its loudness (1 while it sweeps; down to <see cref="HeldShare"/> held).</summary>
        public float Held => held;
        float held = 1f;

        /// <summary>How fast the heard pitch moves at a time, octaves a real second, at a speed of the clock (its seconds a real second).</summary>
        public float Sweep(double t, float clockSpeed)
        {
            const double dt = 1e-4;
            double f0 = Binary.Frequency(t - dt), f1 = Binary.Frequency(t + dt);
            if (f0 <= 0.0 || f1 <= 0.0) return 0f;
            float a = MergerTone.Heard(HeardPitch * (float)f0), b = MergerTone.Heard(HeardPitch * (float)f1);
            if (a <= 0f || b <= 0f) return 0f;
            return Mathf.Abs(Mathf.Log(b / a, 2f)) / (float)(2.0 * dt) * Mathf.Max(0f, clockSpeed);
        }

        /// <summary>How the loudness follows the strain: its share of the peak's to this power. (Followed as it is, the
        /// start of a view was 10 dB under the peak, on the lowest notes, where the ear and the speakers hear least; at
        /// 0.5 the merger still burst out of the rest, and hurt.)</summary>
        public const float Follows = 0.35f;

        /// <summary>The sound's loudness at a time, against its peak's (0 to 1): the strain's share, to <see cref="Follows"/>.</summary>
        public float Envelope(double t) => Mathf.Pow(Mathf.Clamp01((float)(Binary.Amplitude(t) / Binary.PeakAmplitude)), Follows);

        /// <summary>The tone asked for at a time: its frequency (times <see cref="HeardPitch"/>) and its loudness, a
        /// share of <see cref="MergerTone.Loudest"/> (the volume, the event's signal to noise, the wave's size there).</summary>
        public (float hertz, float loudness) SoundAt(double t) => (HeardPitch * (float)Binary.Frequency(t), volume * SnrLoudness * Envelope(t));

        /// <summary>
        /// The whole wave as sound, at its real length: from 25 Hz (six seconds before the peak at most) to the end of
        /// the ringing, its frequency times <see cref="HeardPitch"/>. Samples of -1 to 1 at so many a second.
        /// </summary>
        public float[] Sound(int rate)
        {
            double from = -System.Math.Max(0.05, System.Math.Min(Binary.TimeBefore(25.0), 6.0)), to = 12.0 * Binary.RingTime;
            int n = (int)((to - from) * rate), fade = rate / 20, times = HeardPitch;
            var data = new float[n + rate / 10];
            // (Its phase summed from the pitch it is heard at, which a high wave is not at: see MergerTone.Heard.)
            double phase = times * Binary.Phase(from);
            for (int i = 0; i < n; i++)
            {
                double t = from + i / (double)rate;
                float heard = MergerTone.Heard(times * (float)Binary.Frequency(t));
                float s = 0.9f * Envelope(t) * (float)System.Math.Cos(phase) * (heard > MergerTone.QuietAbove ? MergerTone.QuietAbove / heard : 1f);
                phase += 2.0 * System.Math.PI * heard / rate;
                data[i] = i < fade ? s * i / fade : s;   // (eased in: no click at the start)
            }
            return data;
        }

        /// <summary>The loudest a sound played whole is ever made, of full scale (at volume 1, for the loudest event):
        /// more than the tone's, as its loudest moment lasts a few milliseconds.</summary>
        public const float LoudestClip = 0.2f;
        /// <summary>The signal to noise of the loudest event heard so far (GW250114, 78.6 in 2025): heard at the volume
        /// asked. Others are quieter by their signal to noise over it to <see cref="SnrPower"/> (6 dB from 8, the
        /// threshold of a detection, to 80), never under <see cref="QuietestShare"/>. (In proportion, as it was, GW150914
        /// played at 0.3 of the volume and most events at 0.15 to 0.2.)</summary>
        public const float LoudestSnr = 80f, QuietestShare = 0.5f, SnrPower = 0.3f;
        /// <summary>This event's share of the volume, by its signal to noise (that of 12 when it is not known).</summary>
        public float SnrLoudness => Mathf.Clamp(Mathf.Pow((float)(preset.snr > 0.0 ? preset.snr : 12.0) / LoudestSnr, SnrPower), QuietestShare, 1f);

        /// <summary>The volume a sound played whole is given: its loudest sample at the volume times a share (the
        /// event's, by its signal to noise) of <see cref="LoudestClip"/>.</summary>
        public float ClipGain(float[] data, float share)
        {
            float peak = 1e-6f; foreach (float x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
            // (Each held to 0..1 too: a volume set over 1 from a script would carry a clip past LoudestClip.)
            return Mathf.Clamp01(Mathf.Clamp01(volume) * Mathf.Clamp01(share) * LoudestClip / peak);
        }

        void PlayOnce(string name, float[] data, int rate, float share)
        {
            if (!Application.isPlaying || data.Length == 0) return;
            if (speaker == null) { speaker = gameObject.AddComponent<AudioSource>(); speaker.spatialBlend = 0f; speaker.playOnAwake = false; }
            // (Made in two channels alike: a mono sound in the middle may be spread at 0.7 to each side.)
            var both = new float[2 * data.Length];
            for (int i = 0; i < data.Length; i++) both[2 * i] = both[2 * i + 1] = data[i];
            var clip = AudioClip.Create(name, data.Length, 2, rate, false);
            clip.SetData(both, 0);
            // (Its loudest sample comes out at the volume asked, of LoudestClip. It was held under a quarter of full scale
            // whatever the volume, and the signal to noise in proportion: GW150914 peaked at -22 dB.)
            var was = speaker.clip;
            speaker.Stop(); speaker.clip = clip; speaker.volume = ClipGain(data, share); speaker.Play();
            if (was != null && was != clip) Destroy(was);
            // (The tone that follows the picture keeps quiet meanwhile.)
            hushUntil = Time.unscaledTime + data.Length / (float)rate;
        }

        /// <summary>The wave played once at its real speed: the first row heard with a recording (an observatory's, from
        /// GWOSC or GW150914's), else the model's whole chirp.</summary>
        public void HearOnce()
        {
            for (int i = 0; i < Rows.Count; i++)
                if (Rows[i].detector >= 0 && Rows[i].code != "All" && RowHeard(i) && (Rows[i].recorded || cleaned.ContainsKey(Rows[i].code ?? ""))) { HearRow(i); return; }
            Hear();
        }

        /// <summary>The whole wave played once, at its real speed (the model, at the pitch it is heard at).</summary>
        public void Hear() => PlayOnce(preset.name, Sound(44100), 44100, SnrLoudness);

        int hearingRow = -1;
        /// <summary>The strip's row being heard now (<see cref="HearRow"/>), -1 for none.</summary>
        public int HearingRow => speaker != null && speaker.isPlaying ? hearingRow : -1;

        /// <summary>
        /// One row of the strip heard, as what it shows: an observatory's recording from GWOSC (whitened and band-passed,
        /// as it was, at its real speed and pitch: two seconds up to the merger for black holes, ten for neutron stars,
        /// whose chirp is longer), GW150914's recorded strain, or else the model (its whole chirp, at the pitch it is heard at).
        /// </summary>
        public void HearRow(int i)
        {
            if (i < 0 || i >= Rows.Count) return;
            var row = Rows[i];
            string code = row.detector >= 0 && row.detector < detectors.Count ? detectors[row.detector].Code : null;
            hearingRow = i;
            if (code != null && cleaned.TryGetValue(code, out var real))
            {
                double before = preset.neutron ? 10.0 : 2.0, late = Arrival[row.detector];
                var part = new List<float>();
                for (int k = 0; k < real.x.Length; k++) if (real.x[k] >= late - before && real.x[k] <= late + 0.4) part.Add(real.y[k]);
                if (part.Count < 2) return;
                var data = part.ToArray();
                // (Eased in and out over 50 ms: no click at either end.)
                int fade = Mathf.Min(data.Length / 4, real.rate / 20);
                for (int k = 0; k < fade; k++) { float e = k / (float)fade; data[k] *= e; data[data.Length - 1 - k] *= e; }
                PlayOnce($"{preset.name} {code} recorded", data, real.rate, 1f);
                return;
            }
            if (HasData && row.recorded && code != null)
            {
                int file = row.detector == 0 ? 1 : 0;   // (the fields hold Hanford then Livingston)
                Read(recorded[file], out var x, out var y);
                if (y.Length < 2) return;
                float most = 1e-9f; foreach (float v in y) most = Mathf.Max(most, Mathf.Abs(v));
                var data = new float[y.Length];
                for (int k = 0; k < y.Length; k++) data[k] = 0.9f * y[k] / most;
                PlayOnce($"{preset.name} {code} recorded", data, Mathf.RoundToInt((y.Length - 1) / (x[x.Length - 1] - x[0])), 1f);
                return;
            }
            Hear();
        }

        // ---- The recordings from GWOSC ----------------------------------------------------------------------------------

        readonly Dictionary<string, GwoscStrain.Cleaned> cleaned = new();
        string cleanedFor;
        Coroutine strainRoutine;
        /// <summary>What is known of the recordings: being fetched, in use, or why the model is drawn instead.</summary>
        public string StrainNote { get; private set; } = "";
        /// <summary>Whether a detector's recording from GWOSC is in use (its code: "H1").</summary>
        public bool Recorded(string code) => cleaned.ContainsKey(code);

        // An event's recordings asked for once, as it is shown in Play (not GW150914, whose figure's data are here).
        void RequestStrain()
        {
            if (!Application.isPlaying || !recordedStrain || HasData || preset.gps <= 0.0 || detectors.Count == 0) { if (cleanedFor != null && cleanedFor != preset.name) { cleaned.Clear(); cleanedFor = null; StrainNote = ""; } return; }
            if (cleanedFor == preset.name) return;
            if (strainRoutine != null) StopCoroutine(strainRoutine);
            cleaned.Clear(); cleanedFor = preset.name; StrainNote = "";
            strainRoutine = StartCoroutine(FetchStrain(preset.name));
        }

        System.Collections.IEnumerator FetchStrain(string name)
        {
            var codes = detectors.ConvertAll(d => d.Code);
            Dictionary<string, string> urls = null;
            yield return GwoscStrain.Locate(name, codes, say => StrainNote = say, found => urls = found);
            if (cleanedFor != name) yield break;
            if (urls == null) { StrainNote = "GWOSC did not answer: the model is drawn in simulated noise."; yield break; }
            if (urls.Count == 0) { StrainNote = $"GWOSC has no 32 s strain files for {name}: the model is drawn in simulated noise."; yield break; }
            var binary = Binary;
            double gps = preset.gps;
            bool ns = preset.neutron;
            float low = binary.PeakFrequency < 150.0 ? 20f : 30f, high = Mathf.Clamp((float)binary.PeakFrequency * 1.5f, 300f, 1500f);
            double modelFrom = -System.Math.Min(binary.TimeBefore(0.7 * low), 14.0);
            double fitFrom = -System.Math.Min(binary.TimeBefore(System.Math.Max(low, 40.0)), 4.0), fitTo = System.Math.Max(0.01, 4.0 * binary.RingTime);
            foreach (var code in codes)
            {
                if (!urls.TryGetValue(code, out var url)) continue;
                byte[] bytes = null;
                yield return GwoscStrain.Download(url, say => StrainNote = say, found => bytes = found);
                if (cleanedFor != name) yield break;
                if (bytes == null) { StrainNote = $"{code}: GWOSC's file could not be downloaded."; continue; }
                int d = codes.IndexOf(code);
                double arrival = Arrival[d];
                string file = System.IO.Path.GetFileName(new System.Uri(url).AbsolutePath);
                StrainNote = $"Whiten {code}'s recording...";
                var work = System.Threading.Tasks.Task.Run(() =>
                {
                    var raw = GwoscStrain.Read(bytes, file, out double start, out int rate);
                    return GwoscStrain.Clean(code, file, raw, start, rate, gps, arrival,
                        t => binary.Strain(t), t => binary.Amplitude(t) * System.Math.Sin(binary.Phase(t)), modelFrom, low, high,
                        fitFrom, fitTo, 0.06, -14.0, 14.0);
                });
                while (!work.IsCompleted) yield return null;
                if (cleanedFor != name) yield break;
                if (work.IsFaulted || work.Result == null || work.Result.x.Length < 2) { StrainNote = $"{code}: GWOSC's file could not be read."; continue; }
                cleaned[code] = work.Result;
                StrainNote = $"Recorded strain from GWOSC: {string.Join(", ", cleaned.Keys)}.";
                MakeRows();
            }
            strainRoutine = null;
        }

        /// <summary>The recorded strain played once, as it was: GW150914 at Hanford, a fifth of a second, at its own
        /// pitch. (At the volume, with no share by the signal to noise: the recording's noise already tells it.)</summary>
        public void HearData()
        {
            if (!HasData) return;
            Read(recorded[0], out var x, out var y);
            if (y.Length < 2) return;
            float most = 1e-9f; foreach (float v in y) most = Mathf.Max(most, Mathf.Abs(v));
            var data = new float[y.Length];
            for (int i = 0; i < y.Length; i++) data[i] = 0.9f * y[i] / most;
            PlayOnce(preset.name + " recorded", data, Mathf.RoundToInt((y.Length - 1) / (x[x.Length - 1] - x[0])), 1f);
        }

        // The tone that follows the picture: the wave's frequency and size where the clock is (at the observatory
        // shown, in the Interferometer view; at the first reached, in the Earth view), silent while held or over.
        void Sing()
        {
            if (!Application.isPlaying || Binary == null) return;
            Voices();
            while (voices.Count < Mathf.Max(1, wanted.Count))
            {
                var go = new GameObject("Sound " + voices.Count);
                go.transform.SetParent(transform, false);
                voices.Add(go.AddComponent<MergerTone>());
            }
            bool on = soundAsItPlays && playing && !Finished && Intro <= 0f && Time.unscaledTime >= hushUntil;
            double t = System.Math.Min(warp.Time, To);
            // Held in the slow motion, the tones ease down; swept, they are back at once (from the first voice's sweep).
            double first = wanted.Count > 0 ? t - wanted[0].late : t;
            float target = HeldTarget(Sweep(first, warp.Speed * pace)), dt = Time.unscaledDeltaTime;
            held = Mathf.Lerp(held, target, 1f - Mathf.Exp(-(target < held ? HeldDown : HeldUp) * dt));
            // (Several at once share the loudness of one: two observatories in step would have been twice as loud.)
            float sum = 0f; foreach (var w in wanted) sum += w.gain;
            float share = 1f / Mathf.Max(1f, sum);
            for (int k = 0; k < voices.Count; k++)
            {
                var voice = voices[k];
                if (k >= wanted.Count) { voice.Loudness = 0f; continue; }
                var (hertz, loudness) = SoundAt(t - wanted[k].late);
                voice.Frequency = hertz;
                voice.Pan = wanted.Count < 2 ? 0f : Mathf.Lerp(-0.7f, 0.7f, k / (float)(wanted.Count - 1));
                voice.Loudness = on ? loudness * held * wanted[k].gain * share : 0f;
            }
        }

        /// <summary>The tone that follows the picture (the first voice; null before the first frame of Play).</summary>
        public MergerTone Tone_ => voices.Count > 0 ? voices[0] : null;

        // ---- Waiting at the end of a view -------------------------------------------------------------------------------

        float overSince = float.MaxValue;
        /// <summary>The view is over and waits for the next one to be asked for (the bar's step on lit meanwhile):
        /// neither the views going round (<see cref="autoAdvance"/>) nor the view repeated (<see cref="loop"/>).</summary>
        public bool Waiting => Application.isPlaying && Finished && !loop && !autoAdvance && Intro <= 0f;

        // ---- Which observatories are heard ------------------------------------------------------------------------------

        readonly HashSet<string> silenced = new();
        /// <summary>Whether an observatory is heard (its code: "H1"); all are, until one is silenced.</summary>
        public bool Heard(string code) => code != null && !silenced.Contains(code);
        /// <summary>The source's sound, in the Merger and Tones views (an observatory's is its code).</summary>
        public const string SourceSound = "Source";
        /// <summary>Whether a row of the strip is heard: its observatory, the source's sound, or for the row of them all, any.</summary>
        public bool RowHeard(int i)
        {
            if (i < 0 || i >= Rows.Count) return false;
            if (Rows[i].code == "All") { foreach (var d in detectors) if (Heard(d.Code)) return true; return false; }
            return Heard(Rows[i].detector >= 0 ? Rows[i].code : SourceSound);
        }
        /// <summary>The sounds this view offers, each with its colour: every observatory's on the Earth, the one looked
        /// through in the Interferometer view, else the source's (white). The strip's bar has a speaker for each.</summary>
        public List<(string code, Color colour)> SoundChoices()
        {
            var list = new List<(string, Color)>();
            if (stage == MergerStage.Earth) foreach (var d in detectors) list.Add((d.Code, ColourOf(d)));
            else if (stage == MergerStage.Detector && detector >= 0 && detector < detectors.Count) list.Add((detectors[detector].Code, ColourOf(detectors[detector])));
            else list.Add((SourceSound, Color.white));
            return list;
        }
        /// <summary>A sound heard or silenced (an observatory's code, or <see cref="SourceSound"/>).</summary>
        public void ToggleSound(string code) => SetHeard(code, !Heard(code));
        /// <summary>A row of the strip heard or silenced (the row of them all: every observatory at once).</summary>
        public void ToggleRow(int i)
        {
            if (i < 0 || i >= Rows.Count) return;
            bool now = RowHeard(i);
            if (Rows[i].code == "All") { foreach (var d in detectors) SetHeard(d.Code, !now); return; }
            SetHeard(Rows[i].detector >= 0 ? Rows[i].code : SourceSound, !now);
        }
        /// <summary>An observatory heard or silenced (a click on it on the globe, or on its row).</summary>
        public void ToggleDetector(int i) { if (i >= 0 && i < detectors.Count) SetHeard(detectors[i].Code, !Heard(detectors[i].Code)); }
        void SetHeard(string code, bool on) { if (code == null) return; if (on) silenced.Remove(code); else silenced.Add(code); }

        /// <summary>The observatory drawn nearest a point of the screen (pixels), within so many pixels, in the Earth view; -1 for none.</summary>
        public int DetectorAt(Camera cam, Vector2 screen, float pixels)
        {
            if (stage != MergerStage.Earth || earthRoot == null || cam == null) return -1;
            int best = -1; float near = pixels * pixels;
            for (int i = 0; i < detectors.Count; i++)
            {
                if (!Faces(detectors[i].Up)) continue;
                var p = cam.WorldToScreenPoint(earthRoot.transform.TransformPoint(detectors[i].Up * GlobeRadius));
                if (p.z <= 0f) continue;
                float d2 = ((Vector2)p - screen).sqrMagnitude;
                if (d2 < near) { near = d2; best = i; }
            }
            return best;
        }

        // The voices heard now: each observatory heard, at its own time (the wave reaches it then), as loud as it
        // answers the wave, and placed left to right; or the source's one voice.
        readonly List<(double late, float gain, string code)> wanted = new();
        void Voices()
        {
            wanted.Clear();
            if (stage == MergerStage.Earth)
            {
                float most = 1e-3f;
                for (int d = 0; d < detectors.Count; d++) if (IfoOn(d)) most = Mathf.Max(most, Mathf.Abs(Response(d)));
                for (int d = 0; d < detectors.Count; d++)
                    if (IfoOn(d) && Heard(detectors[d].Code)) wanted.Add((Arrival[d], Mathf.Max(0.25f, Mathf.Abs(Response(d)) / most), detectors[d].Code));
            }
            else if (stage == MergerStage.Detector)
            {
                if (detector >= 0 && detector < detectors.Count && Heard(detectors[detector].Code)) wanted.Add((Arrival[detector], 1f, detectors[detector].Code));
            }
            else
            {
                if (Heard(SourceSound)) wanted.Add((0.0, 1f, SourceSound));
            }
        }

        // ---- A frame ----------------------------------------------------------------------------------------------------
        void Update()
        {
            Rebuild();
            bool over = Application.isPlaying && Finished && Intro <= 0f;
            if (!over) overSince = float.MaxValue; else if (overSince == float.MaxValue) overSince = Time.unscaledTime;
            if (stage == MergerStage.Tones && Binary != null && ShownHash() != rowsShownHash) { MakeRows(); ToneView(); }
            if (Application.isPlaying && playing)
            {
                if (Intro > 0f) Intro -= Time.unscaledDeltaTime;
                else if (!Finished) { if (evenPace) warp.AdvanceEvenly(Time.unscaledDeltaTime * pace, EvenSpeed); else warp.Advance(Time.unscaledDeltaTime * pace); }
                else if (loop) { skipIntro = true; Restart(); return; }
                // (After the tones, the merger again: the story round and round. It stopped there.) With the views
                // going round (the strip's loop button), a view over is held a few seconds so its end is seen, then
                // the next; without, it stays (Waiting). (It waited while someone moved the mouse, an attract mode:
                // with a hand on the mouse the next view never came.)
                else if (autoAdvance && Time.unscaledTime - overSince >= attractHold) { Next(); return; }
            }
            Sing();
            Show();
        }

        void Show()
        {
            if (Binary == null || sourceRoot == null) return;
            double t = System.Math.Min(warp.Time, To);
            DrawnTo = (float)t;
            Labels.Clear(); LabelsArePair = false; Signs.Clear();
            switch (stage)
            {
                case MergerStage.Source: ShowSource(t, false); break;
                case MergerStage.Tones: ShowSource(t, true); break;
                case MergerStage.Earth: ShowEarth(t); break;
                default: ShowBench(t); break;
            }
        }

        void ShowSource(double t, bool ringing)
        {
            bool ns = preset.neutron;
            float sep = (float)Binary.Separation(t) / sourceKmPerUnit;
            float angle = (float)(0.5 * Binary.Phase(t));
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float share = (float)(Binary.M2 / Binary.Total);
            Vector3 a = dir * (sep * share), b = -dir * (sep * (1f - share));
            float ra = (float)RadiusAKm / sourceKmPerUnit, rb = (float)RadiusBKm / sourceKmPerUnit;
            float rf = (float)(ns ? 1.25 * Binary.StarRadiusKm : GwBinary.HorizonKm(Binary.FinalMass, Binary.FinalSpin)) / sourceKmPerUnit;
            // The two become one as they sink into each other: `fused` is 0 until they touch and 1 when they are a
            // fifth of that distance apart. In between both are still drawn, and round them the one they are
            // becoming: the hull of the two, drawn in to the ball that is left.
            float touch = ra + rb;
            float fused = Mathf.Clamp01(1f - (sep - 0.2f * touch) / (0.8f * touch));
            bool touching = fused > 0f, merged = fused >= 1f;
            bodyA.gameObject.SetActive(!merged); bodyB.gameObject.SetActive(!merged); remnant.gameObject.SetActive(touching);
            // Each body rests in its own dent: its lowest point a little under the bottom of the dent, so the sheet is
            // seen bent under it and not cut through (it floated at a fixed height, and a large hole went through).
            float one = Mathf.SmoothStep(0f, 1f, fused);
            Vector3 dentA = a * (1f - one), dentB = b * (1f - one);
            // (As the two become one their dents close on the middle and become half the remnant's each.)
            Vector2 holeA = Vector2.Lerp(Dent(ra), new Vector2(0.5f, 1f) * Dent(rf), one), holeB = Vector2.Lerp(Dent(rb), new Vector2(0.5f, 1f) * Dent(rf), one);
            var wellA = new Vector4(dentA.x, dentA.z, holeA.x, holeA.y); var wellB = new Vector4(dentB.x, dentB.z, holeB.x, holeB.y);
            float Rest(Vector3 at, float r) => r * 0.9f - SheetDrop(at, wellA, wellB);
            var turned = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            bodyA.localPosition = a + Vector3.up * Rest(a, ra); bodyB.localPosition = b + Vector3.up * Rest(b, rb);
            // (A neutron star is pulled out of round toward the other as they close: a black hole's horizon is not.)
            float near = Mathf.Clamp01((2.4f * touch - sep) / (1.4f * touch));
            Vector3 Shape(bool star, float r) { float pull = star ? 1f + 0.35f * near : 1f; return new Vector3(2f * r * pull, 2f * r / Mathf.Sqrt(pull), 2f * r / Mathf.Sqrt(pull)); }
            bodyA.localRotation = bodyB.localRotation = turned;
            bodyA.localScale = Shape(StarA, ra); bodyB.localScale = Shape(StarB, rb);
            if (touching)
            {
                // The one that is left grows out of the place where the two touch, from nothing: a neck between
                // them at first, then round both as they sink into it, then the whole of what is left, the two by
                // then well inside it. Nothing appears or goes at once. It settles ringing at its tone, then still.
                float grown = Mathf.SmoothStep(0f, 1f, fused);
                float wobble = 0.35f * grown * (float)System.Math.Exp(-System.Math.Max(t, 0.0) / Binary.RingTime);
                remnant.localRotation = turned;
                // (Long along the pair's line while it holds both, round at the end.)
                float along = Mathf.Lerp(1f + 0.5f * (1f - grown), 1f + wobble, grown);
                remnant.localScale = 2f * rf * grown * new Vector3(along, 1f - 0.3f * wobble, 1f - wobble);
                Vector3 contact = 0.5f * ((a - dir * ra) + (b + dir * rb));
                Vector3 centreAt = Vector3.Lerp(contact, Vector3.zero, grown);
                remnant.localPosition = centreAt + Vector3.up * Rest(centreAt, rf * Mathf.Max(grown, 0.3f));
            }
            // The sheet goes from two dents to one without a step: the two dents close on the middle and even out
            // as the two bodies become one (they were put at the middle, and made equal, in one frame).
            sheetMaterial.SetVector("_BodyA", wellA);
            sheetMaterial.SetVector("_BodyB", wellB);
            sheetMaterial.SetFloat("_T", (float)t);
            // (On the one sheet of the Tones view the wave runs out one ripple length a cycle of the fundamental, as
            // each tone's own sheet does: at the inspiral's speed the ringing spread 3 units in 16 ms, all of it under
            // the black hole, and the sheet showed only the orbits' spiral.)
            // (The same speed for the tones' own sheets in the row: so each point of the full wave's is the sum of the
            // same points of theirs, each at its share.)
            float toneSpeed = rippleLength * (float)Binary.Tone(2, 2, 0).Frequency;
            bool toneSheet = ringing && toneLayout == MergerToneLayout.Sheet;
            sheetMaterial.SetFloat("_Speed", ringing ? toneSpeed : waveUnitsPerSecond);
            // The tones: on the one sheet, added after the merger, each at its own height (of the peak's, as on the
            // strip, so the sheet goes on from the merger's wave as the strip's white curve does), its crests a line in
            // its colour on the sheet; their names side by side along its near edge, in their colours. Or each on its
            // own sheet in a row after the full wave's, read as a sum, a sign between each.
            if (ringing && (laidOut != toneLayout || laidOffset != toneOffset)) LayTones();
            int slot = 0, count = 0;
            foreach (var mode in planeModes) if (mode.shown) count++;
            float fundamental = toneModes != null && toneModes.Count > 0 && toneModes[0] != null ? Mathf.Max(1e-6f, toneModes[0].loudness) : 1f;
            Vector3 across = Quaternion.Euler(0f, ToneYaw, 0f) * Vector3.right;
            // (After the peak the full wave's sheet is the tones shown, added, on the one sheet and in the row: in the
            // row too, so each of its points is the sum of the tones' sheets' at the same place, each at its height;
            // their crests' lines only on the one sheet.)
            // (Overlaid, the tones are not added: the full wave's sheet hands over to nothing inside, the orbits' wave
            // still running out beyond, and the tones go on on their own grids.)
            bool together = ringing, overlaid = toneLayout == MergerToneLayout.Overlay;
            float loudest = 1e-6f;
            for (int i = 0; i < planeModes.Count && i < MaxSheetTones; i++) if (planeModes[i].shown) loudest = Mathf.Max(loudest, Mathf.Abs(planeModes[i].loudness));
            for (int i = 0; i < MaxSheetTones; i++)
            {
                bool on = together && i < planeModes.Count && planeModes[i].shown;
                sheetToneM[i] = i < planeModes.Count ? planeModes[i].m : 0f;
                sheetToneGain[i] = on && !overlaid ? planeModes[i].loudness : 0f;
                Color tc = i < planeModes.Count ? ToneColour(toneModes.IndexOf(planeModes[i])) : Color.white;
                // (Its crests' lines as bright as it is loud against the loudest, a faint one still seen.)
                sheetToneColour[i] = new Vector4(tc.r, tc.g, tc.b, on && toneSheet ? Mathf.Lerp(0.35f, 1f, Mathf.Abs(planeModes[i].loudness) / loudest) : 0f);
            }
            sheetMaterial.SetFloat("_ToneCount", together ? Mathf.Min(planeModes.Count, MaxSheetTones) : 0f);
            // (Overlaid, the full wave's sheet goes where the tones' grids come, as the peak's front runs out.)
            sheetMaterial.SetFloat("_Show", ringing && overlaid ? -1f : 0f);
            sheetMaterial.SetFloatArray("_ToneM", sheetToneM);
            sheetMaterial.SetFloatArray("_ToneGain", sheetToneGain);
            sheetMaterial.SetVectorArray("_ToneColor", sheetToneColour);
            for (int i = 0; i < tonePlanes.Count; i++)
            {
                if (tonePlanes[i] == null) continue;
                var mode = planeModes[i];
                bool shown = ringing && mode.shown;
                tonePlanes[i].gameObject.SetActive(shown && toneLayout != MergerToneLayout.Sheet);
                if (!shown) continue;
                slot++;
                Color colour = ToneColour(toneModes.IndexOf(mode));
                var tone = Binary.Tone(mode.l, mode.m, mode.n);
                if (toneLayout == MergerToneLayout.Sheet)
                {
                    // (Their names side by side along the near edge, each in its colour.)
                    Vector3 at = NearEdge * 1.2f + across * (SheetHalf * 1.6f * ((slot - 0.5f) / count - 0.5f));
                    Labels.Add((sourceRoot.transform.TransformPoint(at), $"{mode.Name}\n{tone.Frequency:0} Hz, {tone.DecayTime * 1000.0:0.0} ms\nx {mode.loudness / fundamental:0.##}", colour));
                    continue;
                }
                // (Overlaid: in the same place, each lifted over the one before by the offset; at its own height of the
                // peak's, as on the full wave's sheet, so the grids are the parts the one sheet adds; paler, so those
                // under it show through, drawn in their order whatever their distance to the eye. In the row: each at
                // its full height, so a faint tone is seen too, its share in its sign.)
                tonePlanes[i].localPosition = overlaid ? Vector3.up * (toneOffset * slot) : RowStep * slot;
                toneMats[i].SetColor("_Color", new Color(colour.r * 0.3f, colour.g * 0.3f, colour.b * 0.3f, overlaid ? 0.35f : 0.7f));
                toneMats[i].SetFloat("_Ripple", overlaid ? SheetRipple * mode.loudness : 1.4f);
                toneMats[i].renderQueue = 3001 + slot;
                toneMats[i].SetFloat("_Show", overlaid ? 1f : 0f);
                toneMats[i].SetFloat("_T", (float)t);
                toneMats[i].SetFloat("_Speed", toneSpeed);
                // (The remnant at its middle, as at the full wave's.)
                if (i < toneHoles.Count && toneHoles[i] != null)
                {
                    toneHoles[i].gameObject.SetActive(remnant.gameObject.activeSelf);
                    toneHoles[i].localPosition = remnant.localPosition; toneHoles[i].localRotation = remnant.localRotation; toneHoles[i].localScale = remnant.localScale;
                }
                if (overlaid)
                {
                    // (Their names side by side along the near edge, as on the one sheet, each at its grid's height.)
                    Vector3 at = NearEdge * 1.2f + across * (SheetHalf * 1.6f * ((slot - 0.5f) / count - 0.5f)) + tonePlanes[i].localPosition;
                    Labels.Add((sourceRoot.transform.TransformPoint(at), $"{mode.Name}\n{tone.Frequency:0} Hz, {tone.DecayTime * 1000.0:0.0} ms\nx {mode.loudness / fundamental:0.##}", colour));
                    continue;
                }
                string about = $"{mode.Name}\n{tone.Frequency:0} Hz, decay {tone.DecayTime * 1000.0:0.0} ms";
                Labels.Add((sourceRoot.transform.TransformPoint(tonePlanes[i].localPosition + NearEdge), about, colour));
                // (The sign before it: = after the full wave, + between tones, with the height the tone starts at, of
                // the peak's: each sheet is drawn at its own full height, so a faint tone is seen too. Shown as the
                // tones start: before the peak the full wave is the orbit's, no sum of tones.)
                float signed = Mathf.SmoothStep(0f, 1f, (float)((t + 0.0005) / 0.002));
                if (signed > 0.01f) Signs.Add((sourceRoot.transform.TransformPoint(RowStep * (slot - 0.5f)), $"{(slot == 1 ? "=" : "+")} {mode.loudness:0.##}×", signed));
            }
            if (ringing)
            {
                string none = "No tone chosen:\nnothing rings after the merger";
                if (toneLayout == MergerToneLayout.Sheet) Labels.Add((sourceRoot.transform.TransformPoint(-NearEdge * 1.1f), count > 0 ? "After the merger: one spacetime, the tones added;\neach tone's crests a line in its colour" : none, Color.white));
                else if (overlaid) Labels.Add((sourceRoot.transform.TransformPoint(-NearEdge * 1.1f), count > 0 ? "After the merger: each tone on its own grid,\nlaid over one another, not added" : none, Color.white));
                else Labels.Add((sourceRoot.transform.TransformPoint(NearEdge), count > 0 ? "The full wave:\nthe sheets after it added" : none, Color.white));
            }
            // (The sheet in its colour: dark where it is flat, lighter on the crests, darker in the troughs, pale lines.
            // In the row after the merger, white as the full wave's curve on the strip, told from the tones' colours.)
            Color c = ringing && toneLayout == MergerToneLayout.Row ? new Color(0.82f, 0.85f, 0.9f) : sheetColour;
            sheetMaterial.SetColor("_Color", new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.85f));
            sheetMaterial.SetColor("_Line", Color.Lerp(c, Color.white, 0.6f));
            sheetMaterial.SetColor("_Crest", Color.Lerp(c, Color.white, 0.3f));
            sheetMaterial.SetColor("_Trough", c * 0.22f);
            // (After the merger the ripples start a little way out: the sheet's cells are too coarse for them nearer.)
            sheetMaterial.SetFloat("_Near", Mathf.Lerp(Mathf.Max(0.6f * sep, 1.5f), 3f, one));   // (in squares: from just inside the orbit; the whole separation hid them once a square was 75 km)   // (as smoothly: it doubled at the instant they were one)
            double f = Binary.Frequency(t);
            if (ringing)
            {
                var tone = Binary.Tone(2, 2, 0);
                const string before = "Before the merger, there are no tones. The wave frequency is two times the orbit frequency.";
                Caption = t < 0 ? before : $"The new black hole has a mass of {Binary.FinalMass / (1.0 + preset.z):0} solar masses and a spin of {Binary.FinalSpin:0.00}. It rings at {tone.Frequency:0} Hz. The decay time is {tone.DecayTime * 1000.0:0.0} ms.";
                if (ns) Caption = t < 0 ? before : "The object that remains rings for less than 1 ms.";
            }
            else if (!touching)
            {
                Caption = $"{PhaseAt(t)}. Distance: {sep * sourceKmPerUnit:0} km. Orbits each second: {f / 2.0:0}. Wave frequency: {f:0} Hz.";
                string Named(BodyKind kind, double suns, double km, float spin) => $"{MergerBody.Name(kind)}\n{suns:0.##} solar masses, radius {km:0} km" + (spin >= MergerBody.None ? $", spin {spin:0.00}" : "");
                // The names go round with the bodies: turning faster than can be read they are put away, and come
                // back when the turning is slow again (or the clock is stopped).
                TurnsShown = playing && !Finished ? (float)(f * 0.5) * warp.Speed * pace : 0f;
                if (TurnsShown > HideLabelsOver) labelsAway = true; else if (TurnsShown < ShowLabelsUnder) labelsAway = false;
                labelShown = Mathf.MoveTowards(labelShown, labelsAway ? 0f : 1f, Time.unscaledDeltaTime * 3f);
                PairRadii = new Vector2(ra, rb);
                if (labelShown > 0.01f)
                {
                    LabelsArePair = true;
                    Color ca = StarA ? new Color(0.8f, 0.9f, 1f) : Color.white, cb = StarB ? new Color(0.8f, 0.9f, 1f) : Color.white;
                    ca.a = cb.a = labelShown;
                    Labels.Add((transform.TransformPoint(bodyA.localPosition), Named(KindA, preset.m1, RadiusAKm, SpinA), ca));
                    Labels.Add((transform.TransformPoint(bodyB.localPosition), Named(KindB, preset.m2, RadiusBKm, SpinB), cb));
                }
            }
            else if (!merged) Caption = "Coalescence. The two touch and become one: " + (ns ? "the stars are pulled out of round and run together." : StarB ? "the star is torn and falls into the black hole." : "one horizon forms round both.");
            else Caption = PhaseAt(t) + ". " + (ns ? "The merger is complete. The gravitational wave moves away from the source." : $"The merger is complete. The system lost {(Binary.Total - Binary.FinalMass) / (1.0 + preset.z):0.0} solar masses as gravitational waves.");
        }

        // An arm of a mark made so many times its length, from the corner outward.
        static void Stretch(Transform arm, float times)
        {
            Vector3 way = arm.localRotation * Vector3.forward;
            arm.localScale = new Vector3(0.035f, 0.035f, 0.2f * times);
            arm.localPosition = way * (0.1f * times);
        }

        /// <summary>The wave at the Earth in grey, lighter at a crest and darker at a trough: the colours on the
        /// globe are the observatories' alone (their L and ring).</summary>
        static Color WaveColour(float crest) => Color.Lerp(new Color(0.4f, 0.42f, 0.46f), new Color(0.85f, 0.86f, 0.88f), Mathf.Clamp01(0.5f + 0.5f * crest));

        /// <summary>The two ways across the wave's line of travel along which it stretches and squeezes (the plus polarisation as drawn).</summary>
        public void Polarisation(out Vector3 across, out Vector3 upward)
        {
            across = Vector3.Cross(Travel, Vector3.up);
            if (across.sqrMagnitude < 1e-4f) across = Vector3.Cross(Travel, Vector3.right);
            across.Normalize();
            upward = Vector3.Cross(across, Travel);
            // The wave is turned about its line of travel to where the detectors that heard it answer it most: they
            // did hear it, so that is nearer the truth than any turn chosen without them (the catalogue gives none).
            // A detector's answer goes as cos(2 angle) of its answer here and sin(2 angle) of its answer an eighth of
            // a turn on; the sum of their squares is greatest at the angle below.
            Vector3 diagonal = (across + upward).normalized, anti = (upward - across).normalized;
            double aa = 0, bb = 0, ab = 0;
            foreach (var d in detectors) { double a = d.Response(across, upward), b = d.Response(diagonal, anti); aa += a * a; bb += b * b; ab += a * b; }
            float turn = 0.25f * Mathf.Atan2((float)(2.0 * ab), (float)(aa - bb));
            Vector3 a0 = across, u0 = upward;
            across = a0 * Mathf.Cos(turn) + u0 * Mathf.Sin(turn);
            upward = u0 * Mathf.Cos(turn) - a0 * Mathf.Sin(turn);
        }

        /// <summary>A detector's answer to this event's wave, -1 to 1 (<see cref="GwDetector.Response"/>).</summary>
        public float Response(int i)
        {
            if (i < 0 || i >= detectors.Count) return 0f;
            Polarisation(out var across, out var upward);
            return detectors[i].Response(across, upward);
        }

        /// <summary>How an observatory's arms answer this event's wave: along each arm, the share of the plus and of the
        /// cross polarisation it feels (an arm along the stretch: plus 1, cross 0; at an eighth of a turn from it: plus
        /// 0, cross 1; one along the wave's line of travel: nothing).</summary>
        public void ArmAnswers(GwDetector d, out float plusX, out float crossX, out float plusY, out float crossY)
        {
            Polarisation(out var across, out var upward);
            Along(d.ArmX, out plusX, out crossX); Along(d.ArmY, out plusY, out crossY);
            void Along(Vector3 arm, out float plus, out float cross)
            {
                float a = Vector3.Dot(arm, across), u = Vector3.Dot(arm, upward);
                plus = a * a - u * u; cross = 2f * a * u;
            }
        }

        readonly HashSet<string> ifoOff = new();
        /// <summary>Whether a detector is taken into account (its plot, its arms' answer): all are, until one is put off.</summary>
        public bool IfoOn(int i) => i >= 0 && i < detectors.Count && !ifoOff.Contains(detectors[i].Code);
        public void SetIfo(int i, bool on)
        {
            if (i < 0 || i >= detectors.Count) return;
            if (on) ifoOff.Remove(detectors[i].Code); else ifoOff.Add(detectors[i].Code);
            MakeRows();
        }

        void ShowEarth(double t)
        {
            float kmPerUnit = GwDetectors.EarthKm / GlobeRadius;
            // The wave near the Earth, as rings across its line of travel, each as far past the centre as light goes
            // since it was there. A ring is what the wave does to a circle of free things: at a crest it is wider one
            // way and narrower the other (the plus polarisation), at a trough the reverse, by more the stronger the
            // wave (drawn about 1e20 times too large to be seen at all).
            double reach = 1.5 * GwDetectors.EarthKm / GwBinary.LightKm;
            int lo = Mathf.CeilToInt((float)(Binary.Phase(t - reach) / (2.0 * System.Math.PI))), hi = Mathf.FloorToInt((float)(Binary.Phase(t + reach) / (2.0 * System.Math.PI)));
            // (Every stride-th crest, the stride a power of two and the crests its multiples: the same crests are drawn
            // from one frame to the next. Counted from the first in reach, they changed every frame, and the rings jumped.)
            int stride = Mathf.NextPowerOfTwo(Mathf.Max(1, Mathf.CeilToInt(2f * (hi - lo + 1) / planes.Count))), used = 0;
            int firstCrest = Mathf.CeilToInt(lo / (float)stride) * stride;
            Polarisation(out Vector3 across, out Vector3 upward);
            const float radius = GlobeRadius * 1.5f;
            // The surface: at each slice the wave as it is there now (it passed the centre that long ago, or will).
            float half_ = 1.5f * GlobeRadius;
            double sliceKm = 2.0 * half_ * kmPerUnit / TubeAlong;
            for (int i = 0; i <= TubeAlong; i++)
            {
                float s = Mathf.Lerp(-half_, half_, i / (float)TubeAlong);
                double when = t - s * kmPerUnit / GwBinary.LightKm;
                float size = (float)(Binary.Amplitude(when) / Binary.PeakAmplitude), strain = (float)(Binary.Strain(when) / Binary.PeakAmplitude);
                // A wave shorter than a few slices cannot be drawn by them: its crests and troughs are let go of (an even
                // grey there), or they came out as a moire that jumped as the wave moved (two neutron stars near the merger,
                // a wavelength of 200 km against slices of 60).
                double hertz = Binary.Frequency(when);
                float slices = hertz > 0.0 ? (float)(GwBinary.LightKm / hertz / sliceKm) : float.MaxValue;
                float drawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 6f, slices));
                strain *= drawn;
                float stretch = 0.3f * strain, end = 1f - Mathf.Abs(s) / half_;
                // In the colour of the signal's part there, as in the plots (inspiral, coalescence, ringing): lighter where
                // the ring is wide across (a crest of the plus polarisation), darker where it is tall (a trough).
                // Clearer the stronger the wave, faded at the ends, and none at all where the wave is too weak to
                // have a ring: no surface is left after the last one.
                Color tint = WaveColour(strain / Mathf.Max(size, 1e-4f));
                tint.a = 0.16f * size * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.07f, size)) * Mathf.Clamp01(end * 4f);
                Color32 colour = tint;
                Vector3 centre = Travel * s;
                for (int j = 0; j < TubeRound; j++)
                {
                    float a = j * 2f * Mathf.PI / TubeRound;
                    int v = i * TubeRound + j;
                    tubeVerts[v] = centre + (across * (Mathf.Cos(a) * (1f + stretch)) + upward * (Mathf.Sin(a) * (1f - stretch))) * radius;
                    tubeColours[v] = colour;
                }
            }
            tubeMesh.vertices = tubeVerts; tubeMesh.colors32 = tubeColours;
            for (int k = firstCrest; k <= hi && used + 1 < planes.Count; k += stride)
            {
                double crest = Binary.Crest(k);
                // (The crest, then the trough half way to the next: wider across at a crest, taller at a trough. When
                // only one crest in `stride` is drawn, its trough is not: a crest and its trough side by side, then a
                // gap of several crests, read as two rings per wavelength at a wavelength that was not the wave's.)
                for (int half = 0; half < (stride == 1 ? 2 : 1); half++)
                {
                    double when = half == 0 ? crest : 0.5 * (crest + Binary.Crest(k + 1));
                    float loud = (float)(Binary.Amplitude(when) / Binary.PeakAmplitude);
                    if (loud < 0.02f) continue;
                    float stretch = (half == 0 ? 0.3f : -0.3f) * loud;
                    Vector3 centre = Travel * (float)(GwBinary.LightKm * (t - when) / kmPerUnit);
                    for (int i = 0; i < ringPoints.Length; i++)
                    {
                        float a = i * 2f * Mathf.PI / ringPoints.Length;
                        ringPoints[i] = centre + (across * (Mathf.Cos(a) * (1f + stretch)) + upward * (Mathf.Sin(a) * (1f - stretch))) * radius;
                    }
                    var ring = planes[used++];
                    ring.gameObject.SetActive(true);
                    ring.SetPositions(ringPoints);
                    var white = Color.white; white.a = 0.15f + 0.65f * loud;
                    ring.startColor = ring.endColor = white;
                }
            }
            for (int i = used; i < planes.Count; i++) planes[i].gameObject.SetActive(false);
            // How far apart the crests are at the Earth (a wavelength, light's speed over the frequency): the rings'
            // spacing, which is the plots' frequency in space. Said beside the rings, with how many crests a ring stands for.
            double hertzHere = Binary.Frequency(t);
            if (hertzHere > 0.0 && Binary.Amplitude(t) / Binary.PeakAmplitude > 0.02)
            {
                double km = GwBinary.LightKm / hertzHere;
                string apart = km >= 1000.0 ? $"{km / 1000.0:0.0} thousand km" : $"{km:0} km";
                string ringsAre = stride == 1 ? "A wide ring at each crest, a tall one at each trough" : $"One ring every {stride} crests (they are too close to draw all)";
                Labels.Add((earthRoot.transform.TransformPoint(upward * (radius * 1.25f)), $"{ringsAre}\nCrests {apart} apart: light's speed / {hertzHere:0} Hz", new Color(0.85f, 0.86f, 0.88f)));
            }
            // The ring on the ground at an observatory: each point moved by the wave there (stretched along `across`,
            // squeezed along `upward`, as much as the arms are) and kept on the ground (what can be measured there).
            void Ground(LineRenderer ring, GwDetector d, Color colour)
            {
                double late = GwDetectors.Arrival(d, Travel);
                float wave = (float)(Binary.Strain(t - late) / Binary.PeakAmplitude), loud = (float)(Binary.Amplitude(t - late) / Binary.PeakAmplitude);
                Vector3 up = d.Up, middle = up * (GlobeRadius * 1.015f);
                for (int j = 0; j < ringPoints.Length; j++)
                {
                    float a = j * 2f * Mathf.PI / ringPoints.Length;
                    Vector3 n = d.North * Mathf.Cos(a) + d.East * Mathf.Sin(a);
                    Vector3 moved = n + 0.5f * wave * (across * Vector3.Dot(across, n) - upward * Vector3.Dot(upward, n));
                    ringPoints[j] = middle + Vector3.ProjectOnPlane(moved, up) * RingRadius;
                }
                ring.SetPositions(ringPoints);
                colour.a *= 0.5f + 0.5f * Mathf.Clamp01(loud);
                ring.startColor = ring.endColor = colour;
            }
            for (int i = 0; i < idle.Count; i++) Ground(idleRings[i], idle[i], IdleRing);

            double first = double.MaxValue; foreach (double a in Arrival) first = System.Math.Min(first, a);
            int reached = 0;
            for (int i = 0; i < detectors.Count; i++)
            {
                bool hit = t >= Arrival[i];
                if (hit) reached++;
                // What this detector measures: the wave there, times its answer to it (its antenna pattern). One arm
                // is drawn longer and the other shorter by it (about 1e20 times too much), in step with its plot.
                bool on = IfoOn(i);
                float measured = on ? Response(i) * (float)(Binary.Strain(t - Arrival[i]) / Binary.PeakAmplitude) : 0f;
                var mark = marks[i];
                if (mark.childCount >= 2)
                {
                    Stretch(mark.GetChild(0), 1f + 0.6f * measured); Stretch(mark.GetChild(1), 1f - 0.6f * measured);
                }
                // Its ring on the ground: in its colour, grey while it is put off.
                Ground(rings[i], detectors[i], on ? ColourOf(detectors[i]) : IdleRing);
                string text = !on ? $"{detectors[i].Name}: off" : hit && !DirectionAssumed ? $"{detectors[i].Name}  +{(Arrival[i] - first) * 1000.0:0.0} ms" : detectors[i].Name;
                if (on && !Heard(detectors[i].Code)) text += "  (silent)";
                if (Faces(detectors[i].Up)) Labels.Add((earthRoot.transform.TransformPoint(detectors[i].Up * (GlobeRadius * 1.1f)), text, on && hit ? ColourOf(detectors[i]) : new Color(0.8f, 0.8f, 0.8f, on ? 1f : 0.6f)));
            }
            foreach (var d in idle)
                if (Faces(d.Up)) Labels.Add((earthRoot.transform.TransformPoint(d.Up * (GlobeRadius * 1.08f)), $"{d.Name}: no data", new Color(0.6f, 0.62f, 0.66f)));
            bool gamma = preset.gamma > 0.0;
            if (gamma)
            {
                float s = (float)(GwBinary.LightKm * (t - preset.gamma) / kmPerUnit);
                gammaPlane.gameObject.SetActive(Mathf.Abs(s) < GlobeRadius * 2f);
                gammaPlane.localPosition = Travel * s;
                block.SetColor("_Color", new Color(1f, 0.9f, 0.35f, 0.55f));
                gammaPlane.GetComponent<Renderer>().SetPropertyBlock(block);
                if (t >= preset.gamma) Labels.Add((earthRoot.transform.TransformPoint(-Travel * (GlobeRadius * 1.25f)), $"Gamma rays (Fermi, INTEGRAL)  +{preset.gamma:0.00} s", new Color(1f, 0.9f, 0.35f)));
            }
            if (Intro > 0f) Caption = $"{preset.far} later, the wave arrives at the Earth.";
            else if (reached == 0) Caption = "The wave moves at the speed of light. It stretches each ring in one direction, then in the other direction";
            else if (reached < detectors.Count) Caption = $"{detectors[System.Array.IndexOf(Arrival, first)].Name} detects the wave first. No delay exceeds {2.0 * GwDetectors.EarthKm / GwBinary.LightKm * 1000.0:0} ms, light across the Earth.";
            else if (gamma && t >= preset.gamma) Caption = $"Gamma rays arrive from the same source {preset.gamma:0.00} s after the peak of the wave.";
            else if (DirectionAssumed) Caption = "The catalogue does not give the direction of the source. The simulation shows the wave from directly above.";
            else
            {
                double last = first; foreach (double a in Arrival) last = System.Math.Max(last, a);
                Caption = detectors.Count > 2 ? "The three arrival times give the direction of the source." : $"Two detectors record the same signal with a delay of {(last - first) * 1000.0:0.0} ms. The signal is not noise.";
            }
        }

        // The colour of the signal's part at a time (as its curve in the plots), lighter at a crest (1) and darker at a trough (-1).
        Color PartColour(double when, float crest)
        {
            Color part = when < CoalescenceFrom ? InspiralColour : when < RingingFrom ? CoalescenceColour : RingingColour;
            return crest >= 0f ? Color.Lerp(part, Color.white, 0.35f * Mathf.Clamp01(crest)) : Color.Lerp(part, new Color(part.r * 0.45f, part.g * 0.45f, part.b * 0.55f), Mathf.Clamp01(-crest));
        }

        // Whether a place of the globe is on the camera's side of it (a name on the far side would show through).
        bool Faces(Vector3 up)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            Vector3 place = earthRoot.transform.TransformPoint(up * GlobeRadius);
            return Vector3.Dot(earthRoot.transform.TransformDirection(up), cam.transform.position - place) > 0f;
        }

        void ShowBench(double t)
        {
            var here = detectors[detector];
            double late = Arrival[detector], first = late; foreach (double a in Arrival) first = System.Math.Min(first, a);
            // Each arm's own stretch: the wave's two polarisations (the pair face on: plus as the cosine of its phase,
            // cross as its sine) read along the arm. The X and Y arms of an observatory lie each its own way across
            // the wave, so each follows it with its own size and its own delay (they were drawn one the other's mirror).
            ArmAnswers(here, out float px, out float cx, out float py, out float cy);
            double ago = t - late, size = Binary.Amplitude(ago) / Binary.PeakAmplitude, turn = Binary.Phase(ago);
            float plus = (float)(size * System.Math.Cos(turn)), cross = (float)(size * System.Math.Sin(turn));
            float ex = px * plus + cx * cross, ey = py * plus + cy * cross;
            // (An arm of 4 km changes by a thousandth of a proton's width; drawn here, at the most an arm can be
            // stretched, its end mirror moves by MirrorSwing. Seen from the beam splitter, each mirror moves in
            // proportion to how far it hangs from it: the end mirror the most, the input one a little.)
            float endX = MirrorSwing * ex, endY = MirrorSwing * ey;
            hangingX[0].Swing(endX * InnerAt / Arm); hangingX[1].Swing(endX);
            hangingY[0].Swing(endY * InnerAt / Arm); hangingY[1].Swing(endY);
            beamX.SetPosition(0, Vector3.zero); beamX.SetPosition(1, new Vector3(Arm + endX, 0f, 0f));
            beamY.SetPosition(0, Vector3.zero); beamY.SetPosition(1, new Vector3(0f, 0f, Arm + endY));

            // (The light out follows the difference of the two arms' lengths: nothing while they change alike.)
            float phase = 1.3f * (ex - ey), lightOut = Mathf.Sin(0.5f * phase); lightOut *= lightOut;
            fringeMaterial.SetFloat("_Phase", phase);
            var viewer = Camera.main;
            if (viewer != null && darkPort != null) darkPort.rotation = Quaternion.LookRotation(darkPort.position - viewer.transform.position, viewer.transform.up);
            beamOut.startColor = beamOut.endColor = new Color(1f, 0.25f, 0.18f, 0.08f + 0.9f * lightOut);
            var b = benchRoot.transform;
            Labels.Add((b.TransformPoint(new Vector3(-3.2f, 0.7f, 0f)), "Laser", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, 0.8f, 0f)), "Beam splitter", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(Arm + endX, 1.1f, 0f)), "Test mass X", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, 1.1f, Arm + endY)), "Test mass Y", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, -0.55f, -3f)), "Photodetector", Color.white));
            // (How much of the light reaches the middle of the spot: none while the arms are equal; the rings round it move as that changes.)
            Labels.Add((b.TransformPoint(DarkPortAt + Vector3.up * 0.85f), lightOut < 0.005f ? "Light at the photodetector: dark in the middle" : $"Light at the photodetector: {lightOut * 100f:0}% in the middle", new Color(1f, 0.55f, 0.45f)));
            // Which observatory this is and where: the Earth view shows them all, this one is inside one of them.
            string place = $"{Mathf.Abs(here.Latitude):0.00} {(here.Latitude >= 0f ? "N" : "S")}, {Mathf.Abs(here.Longitude):0.00} {(here.Longitude >= 0f ? "E" : "W")}";
            Labels.Add((b.TransformPoint(new Vector3(-2.6f, -1.4f, -2.6f)), $"{here.Name} ({here.Code})  {place}" + (DirectionAssumed ? "" : $"  arrival: {(late - first) * 1000.0:0.0} ms after the first detector"), ColourOf(here)));
            // (At the peak the difference of the arms is half the strain times the arm's length times how differently
            // the two arms lie across the wave.)
            double armKm = here.Code == "G1" ? 0.6 : here.Code == "V1" || here.Code == "K1" ? 3.0 : 4.0;
            double apart = System.Math.Sqrt((px - py) * (px - py) + (cx - cy) * (cx - cy));
            Caption = $"In {here.Name}, each arm follows the wave in its own way: the X arm with {Mathf.Sqrt(px * px + cx * cx) * 100f:0}% of the most an arm can be stretched, the Y arm with {Mathf.Sqrt(py * py + cy * cy) * 100f:0}%. The light measures the difference between them. At the peak it is approximately {0.5 * apart * Binary.PeakAmplitude * armKm * 1000.0 * 1e18:0.0} attometres ({armKm:0} km arms).";
        }
    }
}
