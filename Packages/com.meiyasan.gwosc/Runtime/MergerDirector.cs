using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Gwosc
{
    public enum MergerEvent { GW150914, GW170817 }

    /// <summary>The story's four views: the pair merging, the wave crossing the Earth, an interferometer feeling it, the remnant's tones.</summary>
    public enum MergerStage { Source, Earth, Detector, Tones }

    /// <summary>An event from GWOSC's catalogue: masses at the source (suns), redshift, distance (Mpc), the observatories with data.</summary>
    [System.Serializable]
    public class MergerEstimate
    {
        public string name, pipeline, waveform; public bool preferred;
        public double m1, m2, z, mpc, snr;
        /// <summary>What the panel calls it: the waveform family, the kind of pipeline (pe: parameter estimation; search), and whether GWOSC prefers it.</summary>
        public string Label => (string.IsNullOrEmpty(waveform) ? name : waveform) + (string.IsNullOrEmpty(pipeline) ? "" : $" ({pipeline})") + (preferred ? ", preferred" : "");
    }

    /// <summary>An event from GWOSC's catalogue: masses at the source (suns), redshift, distance (Mpc), the observatories with data.</summary>
    [System.Serializable]
    public class MergerCustom
    {
        [Tooltip("The event's parameter estimates from GWOSC, the preferred one first (none: the values below).")] public List<MergerEstimate> estimates = new();
        [Tooltip("Which of them is in use.")] public int estimate;
        public string name; public double m1, m2, z, mpc, snr;
        [Tooltip("How fast each body spins, of the most it can (0: still). GWOSC gives one number for the pair (chi_eff): both take its size.")] [Range(0f, 1f)] public float spin1, spin2;
        [Tooltip("Each body's electric charge, of the most it can (0: none; no measurement gives one: for showing the charged kinds of hole).")] [Range(0f, 1f)] public float charge1, charge2;
        [Tooltip("It has a button of its own in the panel (one fetched by its name gets one).")] public bool shown;
        [Tooltip("The observatories with data (H1, L1, V1); in the order the wave reached them when delays are given.")] public string[] detectors;
        [Tooltip("When each was reached after the first, in seconds (none: where it came from is not known, drawn from overhead).")] public double[] delays;
    }

    /// <summary>One curve of a plot: drawn up to the director's <see cref="MergerDirector.DrawnTo"/>.</summary>
    public class PlotCurve { public string name; public Color colour; public float width = 2f; public float[] x, y; }

    /// <summary>One strip of the plot panel.</summary>
    public class PlotRow { public string title; public float xMin, xMax, yMax = 1f; public readonly List<PlotCurve> curves = new(); }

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
    public class MergerDirector : MonoBehaviour, ISimTransport
    {
        // The game's bar (SimHudBar): pause on the event's own clock, and steps both ways, each what a tenth of a
        // second would show at the clock's speed there, so a step is as fine where the clock is slow.
        bool ISimTransport.Playing { get => playing; set => playing = value; }
        bool ISimTransport.CanStepBack => Binary != null && T > From;
        void ISimTransport.Step(int direction)
        {
            if (Binary == null) return;
            double span = 0.1 * System.Math.Max(1e-7, warp.speed.Evaluate((float)T)) * Mathf.Max(0.05f, pace);
            Seek(T + direction * span);
        }

        public MergerEvent merger = MergerEvent.GW150914;
        public MergerStage stage = MergerStage.Source;
        public bool playing = true;
        [Tooltip("Go on to the next view by itself when one is over (off: it waits for Next, so there is time to talk).")] public bool autoAdvance;
        [Tooltip("A view that is over starts again by itself, round and round.")] public bool loop;
        [Tooltip("The observatory shown in the Interferometer view: its place in the event's order of arrival.")] [Min(0)] public int detector;
        [Tooltip("More events, from GWOSC's catalogue; one fetched by its name is added to them.")] public List<MergerCustom> events = Catalogue();
        [Tooltip("Which of those is in use, when one is.")] public int chosen;
        [Tooltip("One of those is in use, not GW150914 or GW170817.")] public bool useFetched;
        [Tooltip("The colour of the sheet of space in the Merger and Tones views: its crests are lighter, its troughs darker.")] public Color sheetColour = new(0.2f, 0.8f, 0.95f);
        [Header("Sound")]
        [Tooltip("A tone follows the picture: the wave's own frequency where the clock is, louder as the wave grows.")] public bool soundAsItPlays = true;
        [Tooltip("The sound's frequency is the wave's times this (1: as it is; heavy black holes are near the bottom of hearing).")] [Range(1, 4)] public int pitch = 1;
        [Range(0f, 1f)] public float volume = 0.3f;
        [Tooltip("The first ripple's length on the sheet, in its units: the wave is drawn slower than light so that several fit.")] [Range(3f, 14f)] public float rippleLength = 7f;
        [Tooltip("The whole story faster or slower: the clock's speed times this (0.5: half as fast as each view's own curve).")] [Range(0.05f, 4f)] public float pace = 0.5f;
        [Tooltip("The clock: its speed against the event's time. Made again for each view unless Own curve is on.")] public SimTimeWarp warp = new();
        [Tooltip("Keep the curve as edited here instead of the view's own.")] public bool ownCurve;
        [Tooltip("The remnant's tones shown in the last view: 220 (fundamental), 221 (first overtone), 440.")] public bool[] tones = { true, true, true };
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
        /// <summary>The speed the clock has with <see cref="evenPace"/>: the curve's at the view's start.</summary>
        public float EvenSpeed => Mathf.Max(1e-5f, warp.speed.Evaluate((float)From));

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
        public readonly List<PlotRow> Rows = new();
        public int RowsVersion { get; private set; }
        public float DrawnTo { get; private set; }
        public readonly List<(Vector3 at, string text, Color colour)> Labels = new();
        public Vector3 ViewTarget { get; private set; }
        public float ViewDistance { get; private set; } = 30f;
        public float ViewYaw { get; private set; }
        public float ViewPitch { get; private set; } = 30f;
        public double[] Arrival { get; private set; } = new double[0];
        public Vector3 Travel { get; private set; } = Vector3.forward;

        // The events: masses at the source (suns), redshift, distance (Mpc), the detectors in order of arrival and
        // their delays after the first (s), the gamma rays' delay (0: none).
        struct Preset { public string name; public double m1, m2, z, mpc; public bool neutron; public GwDetector[] detectors; public double[] delays; public double gamma; public string far; }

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
                c = new MergerCustom { name = c.name, m1 = e.m1, m2 = e.m2, z = e.z > 0 ? e.z : c.z, mpc = e.mpc > 0 ? e.mpc : c.mpc, snr = e.snr, detectors = c.detectors, delays = c.delays };
            }
            double years = c.mpc * 3.2616e6;
            return new Preset
            {
                name = c.name, m1 = c.m1, m2 = c.m2, z = c.z, mpc = c.mpc, neutron = c.m1 < 3.0 && c.m2 < 3.0, detectors = found.ToArray(), delays = timed ? c.delays : null,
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
            new MergerCustom { name = "GW151226", m1 = 14.2, m2 = 7.5, z = 0.1, mpc = 460, snr = 12.7, detectors = new[] { "L1", "H1" }, delays = new[] { 0.0, 0.0011 } },
            new MergerCustom { name = "GW170104", m1 = 28.7, m2 = 20.8, z = 0.22, mpc = 1110, snr = 13.8, detectors = new[] { "H1", "L1" }, delays = new[] { 0.0, 0.003 } },
            new MergerCustom { name = "GW170814", m1 = 30.9, m2 = 24.9, z = 0.13, mpc = 610, snr = 17.7, detectors = new[] { "L1", "H1", "V1" }, delays = new[] { 0.0, 0.008, 0.014 } },
            new MergerCustom { name = "GW190412", m1 = 31.0, m2 = 8.0, z = 0.15, mpc = 700, snr = 17.9, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW190521", m1 = 98.4, m2 = 57.2, z = 0.56, mpc = 3310, snr = 14.3, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW190814", m1 = 23.3, m2 = 2.6, z = 0.05, mpc = 230, snr = 25.3, detectors = new[] { "H1", "L1", "V1" } },
            new MergerCustom { name = "GW200105_162426", m1 = 9.1, m2 = 1.91, z = 0.06, mpc = 270, snr = 13.7, detectors = new[] { "L1", "V1" } },
            new MergerCustom { name = "GW230529_181500", m1 = 3.66, m2 = 1.42, z = 0.04, mpc = 203, snr = 11.8, detectors = new[] { "L1" } },
            new MergerCustom { name = "GW250114_082203", m1 = 33.76, m2 = 32.26, z = 0.09, mpc = 405, snr = 78.6, detectors = new[] { "H1", "L1" } },
        };

        static readonly Preset[] presets =
        {
            new Preset { name = "GW150914", m1 = 36.2, m2 = 29.1, z = 0.09, mpc = 410, detectors = new[] { GwDetectors.Livingston, GwDetectors.Hanford }, delays = new[] { 0.0, 0.0069 }, far = "1.3 billion years" },
            new Preset { name = "GW170817", m1 = 1.46, m2 = 1.27, z = 0.0098, mpc = 40, neutron = true, detectors = new[] { GwDetectors.Virgo, GwDetectors.Livingston, GwDetectors.Hanford }, delays = new[] { 0.0, 0.022, 0.025 }, gamma = 1.74, far = "130 million years" },
        };
        public static readonly Color InspiralColour = new(1f, 0.38f, 0.32f), CoalescenceColour = new(0.3f, 0.9f, 1f), RingingColour = new(0.6f, 0.92f, 0.4f);
        /// <summary>When the coalescence starts (the wave at half its peak frequency) and when the ringing does (half a decay time after the peak), in seconds from the peak.</summary>
        public float CoalescenceFrom => Binary == null ? 0f : -(float)Binary.TimeBefore(0.5 * Binary.PeakFrequency);
        public float RingingFrom => Binary == null ? 0f : (float)(0.5 * Binary.RingTime);
        /// <summary>The part of the signal at a time from the peak: Inspiral, Coalescence or Ringing.</summary>
        public string PhaseAt(double t) => t < CoalescenceFrom ? "Inspiral" : t < RingingFrom ? "Coalescence" : "Ringing";

        // (Each observatory its own colour in every event: Hanford red, Livingston blue, Virgo violet.)
        static Color ColourOf(GwDetector d) => d.Code == "H1" ? new Color(1f, 0.4f, 0.22f) : d.Code == "L1" ? new Color(0.3f, 0.7f, 1f) : d.Code == "K1" ? new Color(0.45f, 0.9f, 0.5f) : d.Code == "G1" ? new Color(1f, 0.85f, 0.3f) : new Color(0.78f, 0.55f, 1f);
        static readonly Color[] toneColours = { new(1f, 0.62f, 0.25f), new(0.35f, 0.85f, 1f), new(0.8f, 0.55f, 1f) };

        Preset preset;
        readonly List<GwDetector> detectors = new();
        (MergerEvent, MergerStage, int, int) built = ((MergerEvent)(-1), 0, 0, 0);
        int fetchedVersion;
        (MergerEvent, MergerStage, int, int) Key => (merger, stage, useFetched ? fetchedVersion + 1 : 0, stage == MergerStage.Detector ? detector : 0);
        void Stale() => built = ((MergerEvent)(-1), 0, 0, 0);
        readonly List<Object> made = new();
        GameObject sourceRoot, earthRoot, benchRoot;
        Material sheetMaterial, fringeMaterial;
        Transform bodyA, bodyB, remnant, etmX, etmY, gammaPlane;
        Material bodyAMat, bodyBMat, remnantMat;
        readonly List<Transform> marks = new();
        readonly List<GwDetector> idle = new();
        /// <summary>The observatories drawn in grey: no data for the event in use.</summary>
        public IReadOnlyList<GwDetector> Idle => idle;
        readonly List<LineRenderer> planes = new();   // (the rings of the Earth view)
        static readonly Vector3[] ringPoints = new Vector3[72];
        // The surface through the rings: so many slices along the wave's path, so many points round each.
        const int TubeAlong = 320, TubeRound = 48;
        Mesh tubeMesh; Vector3[] tubeVerts; Color32[] tubeColours;
        LineRenderer beamX, beamY, beamOut;
        Texture2D waveTexture;
        MaterialPropertyBlock block;
        AudioSource speaker;
        MergerTone tone;
        float hushUntil;
        bool skipIntro;
        float sourceKmPerUnit = 150f, waveUnitsPerSecond = 200f, sourceFrom, ringEnd;
        const float SheetHalf = 24f, GlobeRadius = 3f, Arm = 8f;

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
            made.Clear(); marks.Clear(); planes.Clear();
            sourceRoot = earthRoot = benchRoot = null; waveTexture = null;
        }

        /// <summary>A view of an event begun again from its start.</summary>
        public void Set(MergerEvent which, MergerStage view) { merger = which; useFetched = false; stage = view; Stale(); Rebuild(); playing = true; }

        /// <summary>Another view of the event in use, from its start.</summary>
        public void View(MergerStage view) { stage = view; Stale(); Rebuild(); playing = true; }

        /// <summary>The next view (after the last, the first again).</summary>
        public void Next() => View(stage == MergerStage.Tones ? MergerStage.Source : stage + 1);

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
            Intro = stage == MergerStage.Earth && Application.isPlaying && !skipIntro ? 3.5f : 0f;
            skipIntro = false;
            built = Key;
            Show();
        }

        /// <summary>Under this many suns a body is a neutron star, over it a black hole.</summary>
        public const double StarLimit = 2.5;
        /// <summary>The clock's speed while the two bodies become one, of its speed through the last orbits.</summary>
        public const float FusionPace = 0.3f;
        /// <summary>The Merger view's scale, the same for every event: kilometres to a unit of the scene.</summary>
        public const float SourceKmPerUnit = 150f;
        /// <summary>How far the Merger view's camera stands, in units of the scene, for every event.</summary>
        public const float SourceViewDistance = 26f;
        /// <summary>How deep a pair's dents in the sheet are, for the two masses together: as GW150914's (65 suns)
        /// times the mass's share of it, so a heavy pair sinks the sheet deep and two neutron stars hardly at all.</summary>
        public static float DentDepth(double suns) => 1.3f * Mathf.Clamp((float)(suns / 65.0), 0.04f, 4f);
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
            float slow = ns ? 0.006f : 0.03f;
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
                    ViewTarget = Vector3.zero; ViewDistance = 13f;
                    ViewYaw = Mathf.Atan2(-toCamera.x, -toCamera.z) * Mathf.Rad2Deg; ViewPitch = Mathf.Asin(toCamera.y) * Mathf.Rad2Deg;
                    break;
                case MergerStage.Detector:
                    if (ns) { From = -0.036; To = 0.027; curve = SimTimeWarp.Curve((-0.036f, 0.0045f), (0.027f, 0.0045f)); }
                    else { From = -0.17; To = 0.045; curve = SimTimeWarp.Curve((-0.17f, 0.03f), (-0.03f, 0.03f), (-0.02f, 0.006f), (0.03f, 0.006f), (0.045f, 0.02f)); }
                    ViewTarget = new Vector3(2.6f, 0.4f, 2.6f); ViewDistance = 21f; ViewYaw = 45f; ViewPitch = 36f;
                    break;
                default:
                    // From the last orbits, so the tones are seen to begin at the merger: there are none before it.
                    // (Not from far back: the ringing is a few milliseconds and must keep its share of the strip.)
                    From = -1.4 * slow; To = 6.0 * ring;
                    float before = (float)(-From) - slow, t1 = before / 3f, t2 = (float)(0.6f * slow + 6.0 * ring) / 14f;
                    curve = SimTimeWarp.Curve(((float)From, t1), (-slow, t1), (-0.6f * slow, t2), ((float)To, t2));
                    ViewTarget = Vector3.zero; ViewDistance = 16f; ViewYaw = 20f; ViewPitch = 30f;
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
            var sheet = Make("Sheet of space", sourceRoot.transform);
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
            sheetMaterial.SetFloat("_Cell", 1f); sheetMaterial.SetFloat("_Ripple", 1.1f); sheetMaterial.SetFloat("_Depth", DentDepth(Binary.Total)); sheetMaterial.SetFloat("_Soft", 0.7f);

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
            for (int i = 0; i < 64; i++)
            {
                var ring = Make("Ring", earthRoot.transform).AddComponent<LineRenderer>();
                ring.sharedMaterial = planeMat; ring.useWorldSpace = false; ring.loop = true; ring.positionCount = ringPoints.Length;
                ring.widthMultiplier = 0.05f; ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                planes.Add(ring);
            }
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
            benchRoot = Make("Interferometer", null);
            var b = benchRoot.transform;
            var metal = Glow(new Color(0.16f, 0.18f, 0.22f), new Color(0.5f, 0.55f, 0.65f), 2f);
            var glass = Glow(new Color(0.35f, 0.55f, 0.7f), new Color(0.85f, 0.95f, 1f), 1.5f);
            Quaternion alongX = Quaternion.Euler(0f, 0f, 90f), alongZ = Quaternion.Euler(90f, 0f, 0f);
            Vector3 mirror = new(0.9f, 0.07f, 0.9f);
            Part("Laser", b, PrimitiveType.Cube, new Vector3(-3.2f, 0f, 0f), new Vector3(1.4f, 0.5f, 0.5f), metal);
            Part("Beam splitter", b, PrimitiveType.Cube, Vector3.zero, new Vector3(0.9f, 0.6f, 0.05f), glass, Quaternion.Euler(0f, 45f, 0f));
            Part("Photodetector", b, PrimitiveType.Cube, new Vector3(0f, 0f, -3f), new Vector3(0.6f, 0.6f, 0.4f), metal);
            Part("Inner mass X", b, PrimitiveType.Cylinder, new Vector3(1.4f, 0f, 0f), mirror, glass, alongX);
            Part("Inner mass Y", b, PrimitiveType.Cylinder, new Vector3(0f, 0f, 1.4f), mirror, glass, alongZ);
            etmX = Part("Test mass X", b, PrimitiveType.Cylinder, new Vector3(Arm, 0f, 0f), mirror, glass, alongX);
            etmY = Part("Test mass Y", b, PrimitiveType.Cylinder, new Vector3(0f, 0f, Arm), mirror, glass, alongZ);
            // (Each end mass hangs: two wires up to a bar.)
            foreach (var at in new[] { new Vector3(Arm, 1.25f, 0f), new Vector3(0f, 1.25f, Arm), new Vector3(1.4f, 1.25f, 0f), new Vector3(0f, 1.25f, 1.4f) })
            {
                Part("Wire", b, PrimitiveType.Cube, at, new Vector3(0.025f, 1.6f, 0.025f), metal);
                Part("Bar", b, PrimitiveType.Cube, at + Vector3.up * 0.8f, new Vector3(0.5f, 0.08f, 0.5f), metal);
            }
            fringeMaterial = Mat(fringe, "GWOSC/Fringe");
            Part("Light at the dark port", b, PrimitiveType.Quad, new Vector3(2.2f, 0.9f, -4.6f), Vector3.one * 1.9f, fringeMaterial, Quaternion.Euler(20f, 45f, 0f));
            var light = Mat(null, "Sprites/Default");
            LineRenderer Beam(string name, float width)
            {
                var line = Make(name, b).AddComponent<LineRenderer>();
                line.sharedMaterial = light; line.useWorldSpace = false; line.widthMultiplier = width; line.positionCount = 2; line.numCapVertices = 4;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return line;
            }
            var feed = Beam("Laser beam", 0.07f); feed.SetPosition(0, new Vector3(-2.5f, 0f, 0f)); feed.SetPosition(1, Vector3.zero);
            feed.startColor = feed.endColor = new Color(1f, 0.2f, 0.15f, 0.9f);
            beamX = Beam("Arm X beam", 0.1f); beamY = Beam("Arm Y beam", 0.1f); beamOut = Beam("To the photodetector", 0.07f);
            beamX.startColor = beamX.endColor = beamY.startColor = beamY.endColor = new Color(1f, 0.25f, 0.18f, 0.95f);
            beamOut.SetPosition(0, Vector3.zero); beamOut.SetPosition(1, new Vector3(0f, 0f, -2.8f));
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
                var row = new PlotRow { title = "Gravitational wave at the source (model). The peak is 1.", xMin = ns ? -0.03f : sourceFrom, xMax = ringEnd * 1.5f, yMax = 1.15f };
                // The three parts of the signal, each in its colour: the inspiral, the coalescence, the ringing.
                float c1 = Mathf.Max(row.xMin, CoalescenceFrom), c2 = Mathf.Min(row.xMax, RingingFrom);
                row.curves.Add(Model("Inspiral", InspiralColour, row.xMin, c1, t => Binary.Strain(t) / peak));
                row.curves.Add(Model("Coalescence", CoalescenceColour, c1, c2, t => Binary.Strain(t) / peak));
                row.curves.Add(Model("Ringing", RingingColour, c2, row.xMax, t => Binary.Strain(t) / peak));
                Rows.Add(row);
            }
            else if (stage == MergerStage.Tones)
            {
                // (How loud each tone starts is not given by the remnant alone: set here to show them, the overtone
                // against the fundamental as fits to numerical relativity find it.)
                var list = new[] { Binary.Tone(2, 2, 0), Binary.Tone(2, 2, 1), Binary.Tone(4, 4, 0) };
                // (The overtone starts against the fundamental, so together they begin at the wave's peak height.)
                double[] loud = { 1.5, 0.62, 0.12 }, turn = { 0.0, Mathf.PI, 0.5 };
                var row = new PlotRow { title = "White: the full wave. Colours: each tone of the black hole after the merger.", xMin = (float)From, xMax = (float)To, yMax = 1.6f };
                System.Func<int, double, double> one = (i, t) => t < 0 ? 0 : loud[i] * System.Math.Exp(-t / list[i].DecayTime) * System.Math.Cos(2.0 * System.Math.PI * list[i].Frequency * t + turn[i]);
                // (Before the peak the wave is the orbit's; after it, the tones switched on, added.)
                row.curves.Add(Model("the wave", Color.white, row.xMin, row.xMax, t => { if (t < 0) return Binary.Strain(t) / peak; double s = 0; for (int i = 0; i < 3; i++) if (tones[i]) s += one(i, t); return s; }, 2.5f));
                for (int i = 0; i < 3; i++)
                {
                    if (!tones[i]) continue;
                    int k = i;
                    row.curves.Add(Model($"({list[i].L},{list[i].M},{list[i].N}): {list[i].Frequency:0} Hz, decay time {list[i].DecayTime * 1000.0:0.0} ms", toneColours[i], 0f, row.xMax, t => one(k, t), 1.6f));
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
                    if (stage == MergerStage.Detector && d != detector) continue;
                    if (stage == MergerStage.Earth && !IfoOn(d)) continue;
                    int file = d == 0 ? 1 : 0;   // (the fields hold Hanford then Livingston)
                    var row = new PlotRow { title = $"{detectors[d].Name}: strain x 1e21. Colour: recorded data. White: template.", xMin = from, xMax = to, yMax = 1.35f };
                    Read(recorded[file], out var x, out var y); for (int i = 0; i < x.Length; i++) x[i] -= zero;
                    row.curves.Add(new PlotCurve { name = "recorded", colour = ColourOf(detectors[d]), width = 2.4f, x = x, y = y });
                    if (template.Length > file && template[file] != null)
                    {
                        Read(template[file], out var tx, out var ty); for (int i = 0; i < tx.Length; i++) tx[i] -= zero;
                        row.curves.Add(new PlotCurve { name = "template", colour = new Color(1f, 1f, 1f, 0.9f), width = 1.3f, x = tx, y = ty });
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
                    if (stage == MergerStage.Detector && d != detector) continue;
                    if (stage == MergerStage.Earth && !IfoOn(d)) continue;
                    double late = Arrival[d];
                    // (At the Earth each detector's strip is the wave times its answer to it: what it would measure.)
                    double answer = stage == MergerStage.Earth ? Response(d) : 1.0;
                    var row = new PlotRow { title = stage == MergerStage.Earth ? $"{detectors[d].Name}: the wave as this detector measures it (model; its response is {answer:+0.00;-0.00})." : $"{detectors[d].Name}: gravitational wave at this detector (model). The peak is 1.", xMin = from, xMax = to, yMax = 1.15f };
                    row.curves.Add(Model("model", ColourOf(detectors[d]), from, to, t => answer * Binary.Strain(t - late) / peak));
                    Rows.Add(row);
                }
            }
            RowsVersion++;
        }

        /// <summary>A tone of the last view shown or hidden.</summary>
        public void Tone(int i, bool on) { tones[i] = on; if (stage == MergerStage.Tones) MakeRows(); }

        /// <summary>
        /// The whole wave as sound, at its real length: from 25 Hz (six seconds before the peak at most) to the end of
        /// the ringing, its frequency times <see cref="pitch"/>. Samples of -1 to 1 at so many a second.
        /// </summary>
        public float[] Sound(int rate)
        {
            double from = -System.Math.Max(0.05, System.Math.Min(Binary.TimeBefore(25.0), 6.0)), to = 12.0 * Binary.RingTime;
            int n = (int)((to - from) * rate), fade = rate / 20;
            var data = new float[n + rate / 10];
            for (int i = 0; i < n; i++)
            {
                double t = from + i / (double)rate;
                float s = 0.9f * (float)(Binary.Amplitude(t) / Binary.PeakAmplitude * System.Math.Cos(pitch * Binary.Phase(t)));
                data[i] = i < fade ? s * i / fade : s;   // (eased in: no click at the start)
            }
            return data;
        }

        /// <summary>The loudest a sound played whole is ever made, of full scale.</summary>
        public const float LoudestClip = 0.25f;

        void PlayOnce(string name, float[] data, int rate)
        {
            if (!Application.isPlaying || data.Length == 0) return;
            if (speaker == null) speaker = gameObject.AddComponent<AudioSource>();
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            // (Its loudest sample comes out at the volume asked, and never over a quarter of full scale: it was 0.9
            // times 2.5 times the volume, two thirds of full scale at the scene's own setting.)
            float peak = 1e-6f; foreach (float x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
            speaker.Stop(); speaker.clip = clip; speaker.volume = Mathf.Clamp01(Mathf.Min(volume, LoudestClip) / peak); speaker.Play();
            // (The tone that follows the picture keeps quiet meanwhile.)
            hushUntil = Time.unscaledTime + data.Length / (float)rate;
        }

        /// <summary>The whole wave played once, at its real speed (the model, at the pitch chosen).</summary>
        public void Hear() => PlayOnce(preset.name, Sound(44100), 44100);

        /// <summary>The recorded strain played once, as it was: GW150914 at Hanford, a fifth of a second.</summary>
        public void HearData()
        {
            if (!HasData) return;
            Read(recorded[0], out var x, out var y);
            if (y.Length < 2) return;
            float most = 1e-9f; foreach (float v in y) most = Mathf.Max(most, Mathf.Abs(v));
            var data = new float[y.Length];
            for (int i = 0; i < y.Length; i++) data[i] = 0.9f * y[i] / most;
            PlayOnce(preset.name + " recorded", data, Mathf.RoundToInt((y.Length - 1) / (x[x.Length - 1] - x[0])));
        }

        // The tone that follows the picture: the wave's frequency and size where the clock is (at the observatory
        // shown, in the Interferometer view; at the first reached, in the Earth view), silent while held or over.
        void Sing()
        {
            if (!Application.isPlaying || Binary == null) return;
            if (tone == null)
            {
                var go = new GameObject("Sound");
                go.transform.SetParent(transform, false);
                tone = go.AddComponent<MergerTone>();
            }
            double at = System.Math.Min(warp.Time, To);
            if (stage == MergerStage.Detector) at -= Arrival[detector];
            else if (stage == MergerStage.Earth) { double first = Arrival[0]; foreach (double a in Arrival) first = System.Math.Min(first, a); at -= first; }
            bool on = soundAsItPlays && playing && !Finished && Intro <= 0f && Time.unscaledTime >= hushUntil;
            tone.Frequency = Mathf.Min(9000f, pitch * (float)Binary.Frequency(at));
            tone.Loudness = on ? volume * (float)(Binary.Amplitude(at) / Binary.PeakAmplitude) : 0f;
        }

        /// <summary>The tone that follows the picture (null before the first frame of Play).</summary>
        public MergerTone Tone_ => tone;

        // ---- A frame ----------------------------------------------------------------------------------------------------
        void Update()
        {
            Rebuild();
            if (Application.isPlaying && playing)
            {
                if (Intro > 0f) Intro -= Time.unscaledDeltaTime;
                else if (!Finished) { if (evenPace) warp.AdvanceEvenly(Time.unscaledDeltaTime * pace, EvenSpeed); else warp.Advance(Time.unscaledDeltaTime * pace); }
                else if (loop) { skipIntro = true; Restart(); return; }
                else if (autoAdvance && stage != MergerStage.Tones) { Next(); return; }
            }
            Sing();
            Show();
        }

        void Show()
        {
            if (Binary == null || sourceRoot == null) return;
            double t = System.Math.Min(warp.Time, To);
            DrawnTo = (float)t;
            Labels.Clear(); LabelsArePair = false;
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
            const float lift = 0.15f;
            var turned = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            bodyA.localPosition = a + Vector3.up * lift; bodyB.localPosition = b + Vector3.up * lift;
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
                remnant.localPosition = Vector3.Lerp(contact, Vector3.zero, grown) + Vector3.up * lift;
            }
            // The sheet goes from two dents to one without a step: the two dents close on the middle and even out
            // as the two bodies become one (they were put at the middle, and made equal, in one frame).
            float one = Mathf.SmoothStep(0f, 1f, fused);
            Vector3 dentA = a * (1f - one), dentB = b * (1f - one);
            sheetMaterial.SetVector("_BodyA", new Vector4(dentA.x, dentA.z, Mathf.Lerp((float)(Binary.M1 / Binary.Total), 0.5f, one), 0f));
            sheetMaterial.SetVector("_BodyB", new Vector4(dentB.x, dentB.z, Mathf.Lerp((float)(Binary.M2 / Binary.Total), 0.5f, one), 0f));
            sheetMaterial.SetFloat("_T", (float)t);
            // (The sheet in its colour: dark where it is flat, lighter on the crests, darker in the troughs, pale lines.)
            Color c = sheetColour;
            sheetMaterial.SetColor("_Color", new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.85f));
            sheetMaterial.SetColor("_Line", Color.Lerp(c, Color.white, 0.6f));
            sheetMaterial.SetColor("_Crest", Color.Lerp(c, Color.white, 0.3f));
            sheetMaterial.SetColor("_Trough", c * 0.22f);
            // (After the merger the ripples start a little way out: the sheet's cells are too coarse for them nearer.)
            sheetMaterial.SetFloat("_Near", Mathf.Lerp(Mathf.Max(sep, 1.5f), 3f, one));   // (as smoothly: it doubled at the instant they were one)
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
                    Labels.Add((transform.TransformPoint(a + Vector3.up * lift), Named(KindA, preset.m1, RadiusAKm, SpinA), ca));
                    Labels.Add((transform.TransformPoint(b + Vector3.up * lift), Named(KindB, preset.m2, RadiusBKm, SpinB), cb));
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

        /// <summary>The wave at the Earth in one tint, lighter at a crest and darker at a trough: the colours on the
        /// globe are the observatories' alone.</summary>
        static Color WaveColour(float crest) => Color.Lerp(new Color(0.3f, 0.45f, 0.7f), new Color(0.88f, 0.94f, 1f), Mathf.Clamp01(0.5f + 0.5f * crest));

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
            int stride = Mathf.Max(1, Mathf.CeilToInt(2f * (hi - lo + 1) / planes.Count)), used = 0;
            Polarisation(out Vector3 across, out Vector3 upward);
            const float radius = GlobeRadius * 1.5f;
            // The surface: at each slice the wave as it is there now (it passed the centre that long ago, or will).
            float half_ = 1.5f * GlobeRadius;
            for (int i = 0; i <= TubeAlong; i++)
            {
                float s = Mathf.Lerp(-half_, half_, i / (float)TubeAlong);
                double when = t - s * kmPerUnit / GwBinary.LightKm;
                float size = (float)(Binary.Amplitude(when) / Binary.PeakAmplitude), strain = (float)(Binary.Strain(when) / Binary.PeakAmplitude);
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
            for (int k = lo; k <= hi && used + 1 < planes.Count; k += stride)
            {
                double crest = Binary.Crest(k);
                for (int half = 0; half < 2; half++)
                {
                    // (The crest, then the trough half way to the next.)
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
                    var colour = WaveColour(half == 0 ? 1f : -1f); colour.a = 0.2f + 0.8f * loud;
                    ring.startColor = ring.endColor = colour;
                }
            }
            for (int i = used; i < planes.Count; i++) planes[i].gameObject.SetActive(false);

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
                string text = !on ? $"{detectors[i].Name}: off" : hit && !DirectionAssumed ? $"{detectors[i].Name}  +{(Arrival[i] - first) * 1000.0:0.0} ms" : detectors[i].Name;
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
            else if (reached < detectors.Count) Caption = $"{detectors[System.Array.IndexOf(Arrival, first)].Name} detects the wave first. Light takes {2.0 * GwDetectors.EarthKm / GwBinary.LightKm * 1000.0:0} ms to go across the Earth.";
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
            float h = (float)(Binary.Strain(t - late) / Binary.PeakAmplitude);
            // (An arm of 4 km changes by a thousandth of a proton's width; drawn here as half a unit of 8.)
            float shift = 0.45f * h;
            etmX.localPosition = new Vector3(Arm + shift, 0f, 0f); etmY.localPosition = new Vector3(0f, 0f, Arm - shift);
            beamX.SetPosition(0, Vector3.zero); beamX.SetPosition(1, new Vector3(Arm + shift, 0f, 0f));
            beamY.SetPosition(0, Vector3.zero); beamY.SetPosition(1, new Vector3(0f, 0f, Arm - shift));
            float phase = 2.6f * h, lightOut = Mathf.Sin(0.5f * phase); lightOut *= lightOut;
            fringeMaterial.SetFloat("_Phase", phase);
            beamOut.startColor = beamOut.endColor = new Color(1f, 0.25f, 0.18f, 0.08f + 0.9f * lightOut);
            var b = benchRoot.transform;
            Labels.Add((b.TransformPoint(new Vector3(-3.2f, 0.7f, 0f)), "Laser", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, 0.8f, 0f)), "Beam splitter", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(Arm + shift, 1.1f, 0f)), "Test mass", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, 1.1f, Arm - shift)), "Test mass", Color.white));
            Labels.Add((b.TransformPoint(new Vector3(0f, 0.8f, -3f)), "Photodetector", Color.white));
            // Which observatory this is and where: the Earth view shows them all, this one is inside one of them.
            string place = $"{Mathf.Abs(here.Latitude):0.00} {(here.Latitude >= 0f ? "N" : "S")}, {Mathf.Abs(here.Longitude):0.00} {(here.Longitude >= 0f ? "E" : "W")}";
            Labels.Add((b.TransformPoint(new Vector3(4.2f, 3.4f, 4.2f)), $"{here.Name} ({here.Code})  {place}" + (DirectionAssumed ? "" : $"  arrival: {(late - first) * 1000.0:0.0} ms after the first detector"), ColourOf(here)));
            // (The model is the pair seen face on from overhead; averaged over how it may lie and where, a detector feels 2/5 of that.)
            double armKm = here.Code == "G1" ? 0.6 : here.Code == "V1" || here.Code == "K1" ? 3.0 : 4.0;
            Caption = $"In {here.Name}, one arm becomes longer and the other arm becomes shorter. At the peak, the difference is approximately {0.4 * Binary.PeakAmplitude * armKm * 1000.0 * 1e18:0.0} attometres ({armKm:0} km arms).";
        }
    }
}
