using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// The merger's panel, plots and view: the event and the view chosen, the clock's speed and time read out (so the
    /// slow motion is seen to be meant), the strain drawn as the clock passes it, names on what is shown, and the
    /// camera: a drag turns it round what is shown, the Earth, the pair or the detector, wherever it was slid to on the
    /// screen (caught by the straight views of <see cref="snap"/>), the wheel brings it nearer to what is under the
    /// mouse, Move slides it. Tab hides the panels.
    /// </summary>
    [RequireComponent(typeof(UIDocument)), ExecuteAlways]
    public class MergerHud : MonoBehaviour, ISimHud, ISimView
    {
        [SerializeField] MergerDirector director;
        [SerializeField] StyleSheet styleSheet;
        [Tooltip("The straight views the turning view locks onto.")] public SimViewSnap snap = new();
        [Header("Shown")]
        [Tooltip("The event's card at the top left (its name, time and parameters), beside the side menu or on its own when the menu is put away.")] public bool eventCard = true;
        [Tooltip("The names on the scene: the black holes, the detectors, the interferometer's parts.")] public bool sceneNames = true;

        SimViewTools tools;
        Camera cam;
        VisualElement screen, panel, plots, canvas;
        Label speed, time, caption, card, fetchNote, strainNote;
        VisualElement legend;
        // (The strip's side: what is shown, the story's caption over one line per row, a click on a line to hear that row.)
        VisualElement aside, asideRows, headTitle; string hearingShown = null;
        VisualElement bar; Button pause, loop, names, paceButton, slowButton, evenButton; readonly List<(Button button, string code)> speakers = new();
        Toggle namesToggle;
        // (The detectors to look through, on the strip's head in the Interferometer view; the Q-transform over the strip.)
        VisualElement ifoBar, spectro; Texture2D spectroShown;
        VisualElement banner, bannerCells; Label bannerName, bannerWhen; string bannerShown = "";
        // (The strip shows the strain or its Q-transform, one at a time, by the switch on its head.)
        bool showQ; Button strainButton, qButton;
        // (The side menu's width and the strip's height, dragged by their handles; kept for the next time.)
        // (And the strip's left edge while the menu is put away: its own handle there.)
        float panelWidth = 430f, plotsHeight = 330f, plotsLeft = 520f;
        HudHandle sideHandle, plotsHandle, stripHandle;
        bool sideShown = true;
        // (Under 380 the menu's rows were cut on the right: its buttons and lists do not wrap.)
        const float Margin = 18f, Gap = 72f, MinPanelWidth = 380f;
        // (Beside the view tools down the left edge: the banner's least left.)
        const float BesideTools = 76f;
        const string WidthKey = "Gwosc.Hud.PanelWidth", HeightKey = "Gwosc.Hud.PlotsHeight", LeftKey = "Gwosc.Hud.PlotsLeft", QKey = "Gwosc.Hud.ShowQ", NamesKey = "Gwosc.Hud.SceneNames";
        readonly List<Label> spectroLabels = new();
        Slider seek; Label seekValue;
        string barShown = "";
        string status = "", shown = "";
        // (Not kept over a reload of the scripts in Play: kept, the lists came back empty and not null, the catalogues
        // were never asked for again and both lists stayed shut.)
        [System.NonSerialized] string catalogue;
        [System.NonSerialized] List<string> catalogues, eventNames;
        [System.NonSerialized] bool asked;
        readonly List<Label> tags = new(), rowTitles = new(), signs = new();
        int rowsShown = -1;
        float yaw, pitch, zoom = 1f;
        // (The view slid, in the camera's own frame (right, up): the drag turns the camera round what is shown, the
        // Earth, the pair, the detector, and it keeps where it was slid to on the screen. Kept in the world, it moved
        // the centre the drag turns round off what is shown, and the Earth swung across the screen and out of it.)
        Vector2 slide;
        Vector3 lastPointer;

        /// <summary>A catalogue's name as read: "GWTC-3-confident" is "GWTC-3 (confident)", "O4_Discovery_Papers" is "O4 Discovery Papers".</summary>
        public static string Readable(string catalogue)
        {
            if (string.IsNullOrEmpty(catalogue)) return "";
            foreach (string kind in new[] { "confident", "marginal", "auxiliary" })
                if (catalogue.EndsWith("-" + kind, StringComparison.OrdinalIgnoreCase)) return catalogue.Substring(0, catalogue.Length - kind.Length - 1).Replace('_', ' ') + " (" + kind + ")";
            return catalogue.Replace('_', ' ');
        }

        // A list with its name before it, on one row.
        static VisualElement Picker(string name, DropdownField list)
        {
            var row = El("pick-row");
            var label = Lbl(name, "pick-name");
            row.Add(label); row.Add(list);
            return row;
        }

        public void Wire(MergerDirector d, StyleSheet sheet) { director = d; styleSheet = sheet; }

        // ---- The HUD's parts in the Hierarchy, to be selected and saved as SVG --------------------------------------
        static readonly (string part, string name)[] parts =
        {
            ("screen", "HUD: the whole screen"),
            ("plots", "HUD: strip (strain, Q-transform)"),
            ("side", "HUD: side menu"),
            ("banner", "HUD: event banner"),
        };

        /// <summary>A part of the HUD by its name ("screen", "plots", "side", "banner"); null when there is none now.</summary>
        public VisualElement Part(string part) => part switch
        {
            "screen" => screen,
            "plots" => plots,
            "side" => panel,
            "banner" => banner,
            _ => null,
        };

        // One object under the HUD's for each part: made once, kept over a reload of the scripts, not saved.
        void Parts()
        {
            var have = new Dictionary<string, HudPart>();
            foreach (var p in GetComponentsInChildren<HudPart>(true)) if (p.hud == this && !have.ContainsKey(p.part)) have[p.part] = p; else if (p.transform.parent == transform) DestroySoon(p.gameObject);
            foreach (var (part, name) in parts)
            {
                if (have.ContainsKey(part)) continue;
                var go = new GameObject(name) { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                var p = go.AddComponent<HudPart>(); p.hud = this; p.part = part;
            }
        }

        static void DestroySoon(GameObject go) { if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || director == null) return;
            root.Clear(); tags.Clear(); rowTitles.Clear(); signs.Clear(); rowsShown = -1;
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            screen = new VisualElement { pickingMode = PickingMode.Ignore };
            screen.AddToClassList("hud");
            screen.style.position = Position.Absolute; screen.style.left = 0; screen.style.top = 0; screen.style.right = 0; screen.style.bottom = 0;
            tools ??= new SimViewTools(true, SimViewTool.Rotate, "Select: drag to turn the view");
            screen.Add(tools.Strip);
            // (Never hidden: the wave against time is what the merger is read by.)
            plots = El("panel", "plots", SimHudBar.KeepClass);
            var head = El("plot-head");
            // (Over the plot only, the side beside it from the top: the first row's name on the line of the switches,
            // what the strip shows said on the side, so the strips keep their height.)
            headTitle = El("plot-head-title"); head.Add(headTitle);
            head.Add(El("plot-head-space"));
            ifoBar = El("seg"); head.Add(ifoBar);
            var which = El("seg"); head.Add(which);
            strainButton = Btn("Strain", false, () => ShowQ(false)); strainButton.tooltip = "Show the strain against time";
            qButton = Btn("Q-transform", false, () => ShowQ(true)); qButton.tooltip = "Show the Q-transform: frequency against time";
            which.Add(strainButton); which.Add(qButton);
            try { panelWidth = Mathf.Max(MinPanelWidth, PlayerPrefs.GetFloat(WidthKey, panelWidth)); plotsHeight = PlayerPrefs.GetFloat(HeightKey, plotsHeight); plotsLeft = PlayerPrefs.GetFloat(LeftKey, plotsLeft); showQ = PlayerPrefs.GetInt(QKey, 0) == 1; if (Application.isPlaying) sceneNames = PlayerPrefs.GetInt(NamesKey, sceneNames ? 1 : 0) == 1; } catch { }
            bar = El("seg"); head.Add(bar);
            // The Q-transform of the first strip, over the same span of time: the chirp climbing to the merger.
            spectro = El("spectro");
            PanelSvg.Paint(spectro, DrawSpectro);
            spectro.tooltip = "Q-transform of the strip below (frequency up, on a log scale). Click or drag: go to that moment and pause; double click: play on from there (Space: pause or play)";
            Scrubbable(spectro);
            Transport();
            canvas = El("canvas");
            PanelSvg.Paint(canvas, Draw);
            // A click or a drag on the strip puts the clock there: back to any moment, or on.
            canvas.tooltip = "Click or drag: go to that moment and pause; double click: play on from there (Space: pause or play)";
            Scrubbable(canvas);
            legend = El("legend-line"); legend.pickingMode = PickingMode.Ignore; legend.style.top = 0; canvas.Add(legend);
            // The side: the caption, what the recordings are, and a line for each row (a click: hear that row).
            var body = El("plot-body");
            aside = El("plot-aside");
            caption = Lbl("", "caption"); caption.AddToClassList("aside-caption"); aside.Add(caption);
            asideRows = El("aside-rows"); aside.Add(asideRows);
            strainNote = Lbl("", "aside-note"); aside.Add(strainNote);
            var main = El("plot-main");
            main.Add(head); main.Add(spectro); main.Add(canvas);
            body.Add(aside); body.Add(main);
            plots.Add(body);
            screen.Add(plots);
            // (Kept: the bar puts the HUD's parts away with its panels, and the card that opens the Earth view went with
            // them, never seen.)
            card = Lbl("", "card"); card.AddToClassList(SimHudBar.KeepClass); card.pickingMode = PickingMode.Ignore; screen.Add(card);
            // (A panel of the bar's, with its Keep box, ticked at first: kept, it is shown when the bar has put the menu away.)
            banner = El("banner", SimHudBar.KeepClass, SimHudBar.PanelClass); banner.pickingMode = PickingMode.Ignore;
            var top = El("banner-top");
            bannerName = Lbl("", "banner-name"); bannerWhen = Lbl("", "banner-when");
            top.Add(bannerName); top.Add(bannerWhen); banner.Add(top);
            bannerCells = El("banner-cells"); banner.Add(bannerCells);
            screen.Add(banner);
            // The handles: between the side menu and the strip (the menu's width), and over the strip (its height).
            sideHandle = new HudHandle(true, at => { panelWidth = Mathf.Clamp(at.x - Margin - 0.5f * Gap, MinPanelWidth, Mathf.Max(MinPanelWidth + 40f, 0.55f * screen.layout.width)); Lay(); }, Keep);
            plotsHandle = new HudHandle(false, at => { plotsHeight = Mathf.Clamp(screen.layout.height - Margin - at.y, 160f, Mathf.Max(200f, screen.layout.height - 90f)); Lay(); }, Keep);
            stripHandle = new HudHandle(true, at => { plotsLeft = Mathf.Clamp(at.x + 4f, Margin, Mathf.Max(Margin, screen.layout.width - 420f)); Lay(); }, Keep);
            screen.Add(sideHandle); screen.Add(plotsHandle); screen.Add(stripHandle);
            root.Add(screen);
            Parts();
            cam = Camera.main;
            Build();
            // (The merger told step by step behind the bar's Learn button: given to the scene if it has no tour.)
            MergerTour.Ensure(GetComponent<UIDocument>());
        }

        // The left panel, made again when the event, the view, the observatory or the pause changes.
        void Build()
        {
            // It scrolls when it is taller than the view (an event fetched adds its lines), and keeps its place
            // when made again.
            Vector2 scrolled = (panel as ScrollView)?.scrollOffset ?? Vector2.zero;
            panel?.RemoveFromHierarchy();
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            foreach (var c in new[] { "panel", "side", "left" }) scroll.AddToClassList(c);
            panel = scroll;
            panel.style.top = Margin; panel.style.bottom = Margin;   // (the full height, its foot on the strip's line: it stopped at 96% of the screen, or short of it, and its foot was out of line)
            if (scrolled != Vector2.zero) scroll.schedule.Execute(() => scroll.scrollOffset = scrolled);
            IfoButtons();
            panel.Add(Lbl(director.EventName, "group"));
            panel.Add(Lbl(director.About, "note"));
            var events = El("preset-row", "events"); events.style.flexWrap = Wrap.Wrap;
            // The two events told in full, and any fetched by its name since, a button each (up and down arrows go
            // through them); a long name by its date alone. The others of the list come by typing their name below.
            for (int i = 0; i < director.EventCount; i++)
            {
                if (!director.ShownAt(i)) continue;
                int which = i; string full = director.NameAt(i); int cut = full.IndexOf('_');
                var b = Btn(cut > 0 ? full.Substring(0, cut) : full, director.EventIndex == i, () => director.PickAt(which));
                b.tooltip = full;
                events.Add(b);
            }
            panel.Add(events);
            // Any event of GWOSC's catalogue by its name: its masses, distance and observatories are fetched.
            // GWOSC's catalogues and the events of the one chosen, from its public API: an event chosen is fetched
            // (its masses, distance and detectors) and shown.
            panel.Add(Lbl("OTHER EVENTS FROM GWOSC", "section"));
            // Every event as one picture, to choose from: opened over the view.
            var all = El("preset-row");
            all.Add(Btn("Population: every event on one picture", false, OpenPopulation));
            panel.Add(all);
            // First the catalogue, then one of its events: each a named row, the list's text saying what to do next.
            var shownNames = new List<string>();
            if (catalogues != null) foreach (string c in catalogues) shownNames.Add(Readable(c));
            var cat = new DropdownField(shownNames, -1);
            cat.AddToClassList("dropdown");
            cat.SetValueWithoutNotify(catalogue != null ? Readable(catalogue) : catalogues == null ? (Application.isPlaying ? "Loading the catalogues..." : "Loaded in Play") : $"Choose one of {catalogues.Count} catalogues");
            cat.SetEnabled(catalogues != null && catalogues.Count > 0);
            cat.RegisterValueChangedCallback(e =>
            {
                int i = shownNames.IndexOf(e.newValue);
                if (catalogues == null || i < 0) return;
                catalogue = catalogues[i]; eventNames = null; shown = "";
                StartCoroutine(GwoscCatalog.Events(catalogue, Say, names => { eventNames = names; shown = ""; }));
            });
            panel.Add(Picker("1. Catalogue", cat));
            var pick = new DropdownField(eventNames ?? new List<string>(), -1);
            pick.AddToClassList("dropdown");
            pick.SetValueWithoutNotify(eventNames != null && eventNames.Contains(director.EventName) ? director.EventName : catalogue == null ? "Choose a catalogue first" : eventNames == null ? "Loading its events..." : $"Choose one of {eventNames.Count} events");
            pick.SetEnabled(eventNames != null && eventNames.Count > 0);
            pick.RegisterValueChangedCallback(e =>
            {
                if (eventNames == null || !eventNames.Contains(e.newValue)) return;
                StartCoroutine(GwoscCatalog.Fetch(e.newValue, Say, found => director.Use(found)));
            });
            panel.Add(Picker("2. Event", pick));
            fetchNote = Lbl(status, "note"); panel.Add(fetchNote);
            // The event's parameter estimates, from its entry: the preferred one first; another may be chosen.
            var fetchedNow = director.Fetched;
            if (fetchedNow != null && fetchedNow.estimates != null && fetchedNow.estimates.Count > 0)
            {
                panel.Add(Lbl("Parameter estimate (pipeline):", "note"));
                var labels = new List<string>();
                for (int i = 0; i < fetchedNow.estimates.Count; i++) { string label = fetchedNow.estimates[i].Label; labels.Add(labels.Contains(label) ? $"{label} [{i + 1}]" : label); }
                var estimate = new DropdownField(labels, Mathf.Clamp(fetchedNow.estimate, 0, labels.Count - 1));
                estimate.AddToClassList("dropdown");
                estimate.RegisterValueChangedCallback(e => { int i = labels.IndexOf(e.newValue); if (i >= 0) director.Estimate(i); });
                panel.Add(estimate);
            }
            if (Application.isPlaying && catalogues == null && !asked) { asked = true; StartCoroutine(GwoscCatalog.Catalogues(Say, names => { catalogues = names; if (names == null) asked = false; /* (asked again when the panel is next made) */ shown = ""; })); }
            panel.Add(Lbl("VIEW", "section"));
            var views = El("preset-row", "seg"); views.style.flexWrap = Wrap.Wrap;
            string[] names = { "Merger", "Earth", "Interferometer", "Tones" };
            foreach (MergerStage s in Enum.GetValues(typeof(MergerStage))) { var view = s; views.Add(Btn(names[(int)s], director.stage == s, () => director.View(view))); }
            panel.Add(views);
            // (For a clean picture: the card at the top left and the names on the scene can be put away.)
            var cardToggle = new Toggle("Show the event's card") { value = eventCard };
            cardToggle.AddToClassList("toggle");
            cardToggle.RegisterValueChangedCallback(e => eventCard = e.newValue);
            panel.Add(cardToggle);
            namesToggle = new Toggle("Show the names on the scene") { value = sceneNames };
            namesToggle.AddToClassList("toggle");
            namesToggle.RegisterValueChangedCallback(e => ShowNames(e.newValue));
            panel.Add(namesToggle);
            panel.Add(Lbl("SOUND", "section"));
            var live = new Toggle("Play the sound of the wave") { value = director.soundAsItPlays };
            live.AddToClassList("toggle");
            live.RegisterValueChangedCallback(e => director.soundAsItPlays = e.newValue);
            panel.Add(live);
            // The pitch: for the ear (the octaves up that this event needs, 1 for two neutron stars), as it is, or doubled.
            var pitches = El("preset-row", "seg"); pitches.style.flexWrap = Wrap.Wrap;
            int forEar = MergerDirector.AutoPitch(director.Binary?.PeakFrequency ?? MergerDirector.PeakBand);
            foreach (int p in new[] { 0, 1, 2, 4 })
            {
                int k = p;
                string name = p == 0 ? (forEar > 1 ? $"For the ear (x {forEar})" : "For the ear") : p == 1 ? "Real pitch" : $"x {p}";
                pitches.Add(Btn(name, director.pitch == p, () => director.pitch = k));
            }
            panel.Add(pitches);
            // The volume, 0 to 100 %: of the loudest the sound is ever made (the loudest event there).
            var volumeRow = El("slider-row");
            volumeRow.Add(Lbl("Volume", "slider-name"));
            var volume = new Slider(0f, 1f) { value = Mathf.Clamp01(director.volume) };
            volume.AddToClassList("slider");
            var volumeValue = Lbl($"{Mathf.Clamp01(director.volume) * 100f:0} %", "slider-value");
            volume.RegisterValueChangedCallback(e => { director.volume = e.newValue; volumeValue.text = $"{e.newValue * 100f:0} %"; });
            volumeRow.Add(volume); volumeRow.Add(volumeValue);
            panel.Add(volumeRow);
            // (The sheet's colour is set in the Inspector, on the director: not a thing to choose while watching.)
            panel.Add(Lbl("TIME", "section"));
            speed = Lbl("", "readout"); panel.Add(speed);
            // The pace, a cursor from twenty times slower to four times faster (by powers: the middle is about a half).
            var paceRow = El("slider-row");
            paceRow.Add(Lbl("Speed", "slider-name"));
            var pace = new Slider(Mathf.Log10(0.05f), Mathf.Log10(4f)) { value = Mathf.Log10(Mathf.Clamp(director.pace, 0.05f, 4f)) };
            pace.AddToClassList("slider");
            Func<float, string> said = v => v >= 0.995f ? $"x {v:0.#}" : $"1/{1f / v:0.#}";
            var paceValue = Lbl(said(director.pace), "slider-value");
            // Marks on it at the round speeds, which catch the cursor when it comes near one.
            float[] stops = { 0.05f, 0.1f, 0.25f, 0.5f, 1f, 2f, 4f };
            pace.RegisterValueChangedCallback(e =>
            {
                float v = e.newValue;
                foreach (float stop in stops) if (Mathf.Abs(v - Mathf.Log10(stop)) < 0.045f) v = Mathf.Log10(stop);
                if (v != e.newValue) pace.SetValueWithoutNotify(v);
                director.pace = Mathf.Pow(10f, v); paceValue.text = said(director.pace);
            });
            var marks = new VisualElement { pickingMode = PickingMode.Ignore };
            marks.style.position = Position.Absolute; marks.style.left = 0; marks.style.right = 0; marks.style.top = 0; marks.style.bottom = 0;
            PanelSvg.Paint(marks, (painter, r) =>
            {
                var knob = pace.Q(className: "unity-base-slider__dragger");
                float w = knob != null && knob.resolvedStyle.width > 0f ? knob.resolvedStyle.width : 10f;
                painter.lineWidth = 1.5f;
                foreach (float stop in stops)
                {
                    // (Where the cursor's middle is at that speed; the real speed's mark taller and brighter.)
                    float x = w * 0.5f + Mathf.InverseLerp(pace.lowValue, pace.highValue, Mathf.Log10(stop)) * (r.width - w);
                    bool one = stop == 1f;
                    painter.strokeColor = new Color(1f, 1f, 1f, one ? 0.9f : 0.45f);
                    float half = one ? 9f : 6f;
                    painter.BeginPath(); painter.MoveTo(new Vector2(x, r.center.y - half)); painter.LineTo(new Vector2(x, r.center.y + half)); painter.Stroke();
                }
            });
            var track = pace.Q(className: "unity-base-slider__drag-container") ?? pace;
            track.Insert(0, marks);
            paceRow.Add(pace); paceRow.Add(paceValue);
            panel.Add(paceRow);
            // No slowing down: the clock keeps the speed the view starts with.
            var paces = El("preset-row");
            paces.Add(slowButton = Btn("Slow at the merger", !director.evenPace, () => director.evenPace = false));
            paces.Add(evenButton = Btn("Even speed", director.evenPace, () => director.evenPace = true));
            panel.Add(paces);
            // A time chosen by hand: a cursor over the view's span (zero is the peak).
            var seekRow = El("slider-row");
            seekRow.Add(Lbl("Time", "slider-name"));
            seek = new Slider((float)director.From, (float)director.To) { value = (float)Math.Min(director.T, director.To) };
            seek.AddToClassList("slider");
            seekValue = Lbl("", "slider-value");
            seek.RegisterValueChangedCallback(e => director.Seek(e.newValue));
            seekRow.Add(seek); seekRow.Add(seekValue);
            panel.Add(seekRow);
            time = Lbl("", "readout"); time.AddToClassList("small"); panel.Add(time);
            zeroNote = Lbl("", "note"); panel.Add(zeroNote);
            if (director.stage == MergerStage.Source)
                panel.Add(Lbl($"The grid is the same for every event: one square is {MergerDirector.SourceKmPerUnit:0} km. Bodies and the dents under them are to that scale, so a heavy pair is large and two neutron stars are small.", "note"));
            if (director.stage == MergerStage.Earth)
            {
                // Which observatories are taken into account, each with its answer to this wave.
                panel.Add(Lbl("DETECTORS", "section"));
                for (int i = 0; i < director.Detectors.Count; i++)
                {
                    int k = i; float answer = director.Response(i);
                    var box = new Toggle($"{director.Detectors[i].Name}   response {answer:+0.00;-0.00}") { value = director.IfoOn(i) };
                    box.AddToClassList("toggle");
                    box.RegisterValueChangedCallback(e => director.SetIfo(k, e.newValue));
                    panel.Add(box);
                }
                panel.Add(Lbl("Each detector is an L of two arms, drawn as it lies on the ground. The wave makes one arm longer and the other shorter. The response says how much of the wave a detector measures, from its arms' directions: 1 is all of it, 0 none, and a minus sign means its arms move the other way. White rings: the wave on its way, wider across at a crest and taller at a trough. On the ground round each detector, a ring of free masses in its colour (Hanford red, Livingston blue; grey when it has no data or is off): the wave squeezes it one way and stretches it the other when it reaches that detector. The grey surface: the wave on its way, lighter at a crest, darker at a trough.", "note"));
            }
            if (director.stage == MergerStage.Detector)
            {
                // The Earth view shows every observatory; this one is inside one of them: which.
                panel.Add(Lbl("DETECTOR", "section"));
                var row = El("preset-row", "seg");
                for (int i = 0; i < director.Detectors.Count; i++) { int k = i; row.Add(Btn(director.Detectors[i].Code, director.detector == i, () => director.Watch(k))); }
                panel.Add(row);
                panel.Add(Lbl("The Earth view shows the wave and the sequence of the detectors. This view shows one detector. The wave changes the length of the two arms. Then light goes to the photodetector.", "note"));
                panel.Add(Lbl("The mirrors hang so that they are free along the beam. The wave stretches and squeezes space across its way: each arm lies its own way across it, so each follows it with its own size and its own delay, and an arm along the wave's way does not change at all. Seen from the beam splitter, as drawn, each mirror moves in proportion to its distance from it: the end mirror the most, the input one a little. What is measured is the difference between the two arms. It is about a thousandth of a proton's width, drawn here a billion billion times larger.", "note"));
            }
            else if (director.stage == MergerStage.Tones)
            {
                panel.Add(Lbl("TONES", "section"));
                // How they are laid out: a row read as a sum (the full wave = a tone + another + ...), all added on one
                // sheet, or each on its own grid laid over the others in the same place, not added.
                var layout = El("preset-row", "seg");
                layout.Add(Btn("As a sum", director.toneLayout == MergerToneLayout.Row, () => { director.LayOutTones(MergerToneLayout.Row); Build(); }));
                layout.Add(Btn("One sheet", director.toneLayout == MergerToneLayout.Sheet, () => { director.LayOutTones(MergerToneLayout.Sheet); Build(); }));
                layout.Add(Btn("Overlaid", director.toneLayout == MergerToneLayout.Overlay, () => { director.LayOutTones(MergerToneLayout.Overlay); Build(); }));
                panel.Add(layout);
                // Overlaid, how far each grid is lifted over the one before: 0, all in the same place.
                if (director.toneLayout == MergerToneLayout.Overlay)
                {
                    var offsetRow = El("slider-row");
                    offsetRow.Add(Lbl("Apart", "slider-name"));
                    var offset = new Slider(0f, 20f) { value = director.toneOffset };
                    offset.AddToClassList("slider");
                    offset.tooltip = "How far each tone's grid is lifted over the one before, in the sheet's squares; 0, all in the same place";
                    var offsetValue = Lbl($"{director.toneOffset:0}", "slider-value");
                    offset.RegisterValueChangedCallback(e => { director.OffsetTones(Mathf.Round(e.newValue)); offsetValue.text = $"{director.toneOffset:0}"; });
                    offsetRow.Add(offset); offsetRow.Add(offsetValue);
                    panel.Add(offsetRow);
                }
                // Each tone of the list: shown or hidden, in its colour, and taken out with the cross.
                var modes = director.toneModes ?? new List<MergerToneMode>();
                for (int i = 0; i < modes.Count; i++)
                {
                    int k = i; var mode = modes[i];
                    if (mode == null) continue;
                    var row = El("preset-row");
                    var show = Btn(mode.Valid ? $"{mode.Name} {ToneRole(mode)}" : $"{mode.Name}: no fit", mode.shown && mode.Valid, () => { director.Tone(k, !director.toneModes[k].shown); Build(); });
                    show.style.flexGrow = 1f;
                    show.style.borderLeftColor = MergerDirector.ToneColour(i); show.style.borderLeftWidth = 4f;
                    show.SetEnabled(mode.Valid);
                    row.Add(show);
                    var drop = Btn("x", false, () => { director.RemoveTone(k); Build(); });
                    drop.tooltip = $"Take {mode.Name} out of the list";
                    row.Add(drop);
                    panel.Add(row);
                }
                // Any other tone there is a fit for: chosen, it is added to the list and shown.
                var others = new List<(int l, int m, int n)>(); var choices = new List<string>();
                foreach (var t in GwBinary.Tones)
                {
                    if (modes.Exists(x => x != null && x.l == t.l && x.m == t.m && x.n == t.n)) continue;
                    others.Add(t);
                    if (director.Binary == null) { choices.Add($"({t.l},{t.m},{t.n})"); continue; }
                    var tone = director.Binary.Tone(t.l, t.m, t.n);
                    choices.Add($"({t.l},{t.m},{t.n})  {tone.Frequency:0} Hz, {tone.DecayTime * 1000.0:0.0} ms");
                }
                var add = new DropdownField(choices, -1);
                add.AddToClassList("dropdown");
                add.SetValueWithoutNotify(others.Count > 0 ? $"Add one of {others.Count} tones" : "Every tone is in the list");
                add.SetEnabled(others.Count > 0);
                add.RegisterValueChangedCallback(e => { int i = choices.IndexOf(e.newValue); if (i < 0) return; director.AddTone(others[i].l, others[i].m, others[i].n); Build(); });
                panel.Add(Picker("Add a tone", add));
                panel.Add(Lbl("The three numbers are the name of a tone. They are not frequencies. The first two numbers (l, m) give the shape of the tone: m is the number of arms of its spiral. The third number (n) is the overtone number: an overtone dies away faster. The frequency and the decay time of each tone depend only on the mass and the spin of the black hole (fits by Berti, Cardoso and Will, 2006, for l from 2 to 4, m from 0 to l and n from 0 to 2). How loud each one starts is chosen to show it.", "note"));
            }
            else panel.Add(Lbl(director.HasData && director.stage != MergerStage.Source
                ? "The recorded data and the template are from GWOSC (gwosc.org). They are from figure 1 of the GW150914 discovery paper."
                : director.stage == MergerStage.Earth || director.stage == MergerStage.Detector ? (director.recordedStrain ? "Each observatory's strain is its own recording from GWOSC (gwosc.org): the 32 s around the event, whitened and band-passed as GWOSC's tutorials do it, the model fitted to it through the same filter. Where GWOSC has no such file, or before it is downloaded, the model is drawn in simulated noise as strong as gives the event its signal to noise. The speakers on the strip's bar choose which observatories are heard." : "This wave is a model, drawn in simulated noise as strong as gives the event its signal to noise. It is not recorded data.") : "This wave is a model. It is not recorded data.", "note"));
            SimSections.Fold(panel, "Merger.left");
            screen.Add(panel);
            Lay();
            Transport();
            shown = Key();
        }

        [System.NonSerialized] MergerPopulation population;

        // The population's picture over the whole view; a disc clicked is fetched and shown, and the picture put away.
        void OpenPopulation()
        {
            if (!Application.isPlaying) { Say("The population is fetched in Play."); return; }
            if (population != null) return;
            StartCoroutine(GwoscCatalog.Population(Say, events =>
            {
                if (population != null) return;
                var root = GetComponent<UIDocument>().rootVisualElement;
                population = new MergerPopulation(events, chosen =>
                {
                    ClosePopulation();
                    // The side panel follows: its catalogue and event lists set to the event chosen, and its entry fetched.
                    if (catalogues != null && catalogues.Contains(chosen.catalogue) && chosen.catalogue != catalogue)
                    {
                        catalogue = chosen.catalogue; eventNames = null;
                        StartCoroutine(GwoscCatalog.Events(catalogue, _ => { }, names => { eventNames = names; shown = ""; }));
                    }
                    shown = "";
                    StartCoroutine(GwoscCatalog.Fetch(chosen.name, Say, found => director.Use(found)));
                }, ClosePopulation);
                root.Add(population);
            }));
        }

        void ClosePopulation() { population?.RemoveFromHierarchy(); population = null; }

        void Say(string text) { status = text; if (fetchNote != null) fetchNote.text = text; }

        // What a tone is to the others: the fundamental (2,2,0), an overtone of its (l, m), or another harmonic.
        static string ToneRole(MergerToneMode t) => t.n > 0 ? $"overtone {t.n}" : t.l == 2 && t.m == 2 ? "fundamental" : "harmonic";


        // (The tones' list and layout, so that a change in the Inspector shows in the panel.)
        string ToneKey()
        {
            if (director.stage != MergerStage.Tones || director.toneModes == null) return "";
            var key = new System.Text.StringBuilder(director.toneLayout.ToString());
            foreach (var t in director.toneModes) if (t != null) key.Append(t.Name).Append(t.shown ? '+' : '-');
            return key.ToString();
        }

        string Key()
        {
            int buttons = 0; for (int i = 0; i < director.EventCount; i++) if (director.ShownAt(i)) buttons++;
            return $"{director.EventName}/{director.stage}/{director.detector}/{buttons}/{director.pitch}/{director.sheetColour}/{director.Fetched?.estimate}/{director.From:0.####}/{director.To:0.####}/{ToneKey()}";
        }

        // The bar over the plots, in icons: pause or play, the view again, round and round, the sound. (The next view
        // had a button here too, drawn as the game's bar's step on, top right, and taken for it: it is the Right
        // Arrow key, the side menu's views, or Go to the next view automatically.)
        // (Space, left arrow, right arrow.)
        void Transport()
        {
            bar.Clear();
            // The pace, the side menu's choice at hand: a turtle while the clock slows down about the merger, a
            // lightning bolt at one speed through the view; a press, the other. (Two buttons named as the side menu's
            // took the strip's width; before them an hourglass or two arrows read as a fast forward.)
            paceButton = Icon(PaceTip, () => director.evenPace = !director.evenPace, (p, c, u) => { if (director.evenPace) Lightning(p, c, u); else Turtle(p, c, u); });
            bar.Add(paceButton);
            pause = Icon("Pause or play (Space key)", () => { if (director.Finished) director.Restart(); else director.playing = !director.playing; }, (p, c, u) =>
            {
                if (director.playing && !director.Finished) { Fill(p, c + new Vector2(-0.75f, -1f) * u, c + new Vector2(-0.2f, -1f) * u, c + new Vector2(-0.2f, 1f) * u, c + new Vector2(-0.75f, 1f) * u); Fill(p, c + new Vector2(0.2f, -1f) * u, c + new Vector2(0.75f, -1f) * u, c + new Vector2(0.75f, 1f) * u, c + new Vector2(0.2f, 1f) * u); }
                else Fill(p, c + new Vector2(-0.7f, -1f) * u, c + new Vector2(1f, 0f) * u, c + new Vector2(-0.7f, 1f) * u);
            });
            bar.Add(pause);
            bar.Add(Icon("Back to the start of this view; again at once: the view before (Left Arrow key)", Back, (p, c, u) => ToStart(p, c, u)));
            // The views round and round: each goes on to the next as it ends (lit), or stays at its end, the bar's step
            // on lit in yellow (put out). (It repeated the view shown; Play at a view's end does that. The side menu's
            // switch for the views in turn is this button now.)
            loop = Icon("The views in turn, round and round: each goes on to the next as it ends (off: a view stays at its end)", () => director.autoAdvance = !director.autoAdvance, (p, c, u) => Repeat(p, c, u));
            bar.Add(loop);
            // The names on the scene, shown or put away (the side menu's switch, at hand on the strip: lit while
            // shown; the strip stays while Learn is open, the side menu does not).
            names = Icon("Names on the scene: show or hide them", () => ShowNames(!sceneNames), (p, c, u) => Tag(p, c, u));
            bar.Add(names);
            // The sounds: a speaker for each this view offers, white for the source, in its colour for each observatory
            // (the Earth view's play together, each at its own time and on its own side). Lit and sounding while heard,
            // grey and struck through while not. (They were on the lines at the left too, and here two speakers played
            // a sound once beside the tone that went on.)
            speakers.Clear();
            foreach (var (code, colour) in director.SoundChoices())
            {
                string key = code;
                var b = Icon(code == MergerDirector.SourceSound ? "Sound of the wave: on or off" : $"Sound of {code}: on or off", () => { director.ToggleSound(key); hearingShown = null; }, (p, c, u) =>
                {
                    bool heard = director.Heard(key) && director.soundAsItPlays;
                    var ink = heard ? colour : new Color(0.55f, 0.57f, 0.62f);
                    p.fillColor = p.strokeColor = ink;
                    Speaker(p, c, u);
                    if (heard)
                    {
                        p.BeginPath(); p.Arc(c + new Vector2(0.05f, 0f) * u, 0.55f * u, -45f, 45f); p.Stroke();
                        p.BeginPath(); p.Arc(c + new Vector2(0.05f, 0f) * u, 1f * u, -45f, 45f); p.Stroke();
                    }
                    else { p.BeginPath(); p.MoveTo(c + new Vector2(0.35f, -0.55f) * u); p.LineTo(c + new Vector2(1.1f, 0.55f) * u); p.MoveTo(c + new Vector2(1.1f, -0.55f) * u); p.LineTo(c + new Vector2(0.35f, 0.55f) * u); p.Stroke(); }
                });
                speakers.Add((b, key));
                bar.Add(b);
            }
            hearingShown = null;
            barShown = "";
        }

        /// <summary>The names on the scene shown or put away (kept for the next time).</summary>
        public void ShowNames(bool on)
        {
            sceneNames = on;
            namesToggle?.SetValueWithoutNotify(on);
            names?.EnableInClassList("on", on);
            if (Application.isPlaying) try { PlayerPrefs.SetInt(NamesKey, on ? 1 : 0); } catch { }
        }

        // A name tag: a card with its corner cut to a point, the hole of its string there, and a line written on it.
        static void Tag(HudPen p, Vector2 c, float u)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(-1f, -0.62f) * u); p.LineTo(c + new Vector2(0.45f, -0.62f) * u); p.LineTo(c + new Vector2(1.05f, 0f) * u);
            p.LineTo(c + new Vector2(0.45f, 0.62f) * u); p.LineTo(c + new Vector2(-1f, 0.62f) * u); p.ClosePath(); p.Stroke();
            p.BeginPath(); p.Arc(c + new Vector2(0.5f, 0f) * u, 0.14f * u, 0f, 360f); p.Fill();
            p.BeginPath(); p.MoveTo(c + new Vector2(-0.68f, 0f) * u); p.LineTo(c + new Vector2(0.12f, 0f) * u); p.Stroke();
        }

        // A button drawn, not written: its picture in the button's ink (dark on the lit Next), in a square about its middle.
        Button Icon(string tip, Action click, Action<HudPen, Vector2, float> draw)
        {
            var b = new Button(click) { focusable = false, tooltip = tip };
            b.AddToClassList("btn"); b.AddToClassList("small"); b.AddToClassList("icon-btn");
            PanelSvg.Paint(b, (p, r) =>
            {
                var ink = b.ClassListContains("primary") ? new Color(0.1f, 0.08f, 0.03f) : new Color(0.94f, 0.94f, 0.92f);
                p.fillColor = ink; p.strokeColor = ink; p.lineWidth = 2.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                draw(p, r.center, Mathf.Min(r.width, r.height) * 0.3f);
            });
            return b;
        }

        static void Fill(HudPen p, params Vector2[] corners)
        {
            p.BeginPath(); p.MoveTo(corners[0]);
            for (int i = 1; i < corners.Length; i++) p.LineTo(corners[i]);
            p.ClosePath(); p.Fill();
        }

        // An arrow going round: an arc from one angle to another (degrees, clockwise on screen) with a head at its end.
        // Back, as a player's: to the start of this view; pressed again within BackAgain seconds (or while the view is
        // still at its start), to the view before.
        const float BackAgain = 1.5f;
        float backAt = -10f;
        void Back()
        {
            double span = Math.Max(1e-9, director.To - director.From);
            bool atStart = (Math.Min(director.T, director.To) - director.From) / span < 0.02;
            if (Time.unscaledTime - backAt < BackAgain || atStart) director.Previous(); else director.Restart();
            backAt = Time.unscaledTime;
        }

        // Back to the start: a bar and two triangles pointing to it, as a player's.
        static void ToStart(HudPen p, Vector2 c, float u)
        {
            Fill(p, c + new Vector2(-1f, -0.8f) * u, c + new Vector2(-0.72f, -0.8f) * u, c + new Vector2(-0.72f, 0.8f) * u, c + new Vector2(-1f, 0.8f) * u);
            Fill(p, c + new Vector2(-0.68f, 0f) * u, c + new Vector2(0.16f, -0.8f) * u, c + new Vector2(0.16f, 0.8f) * u);
            Fill(p, c + new Vector2(0.16f, 0f) * u, c + new Vector2(1f, -0.8f) * u, c + new Vector2(1f, 0.8f) * u);
        }

        // Repeat: a squared loop, an arrow along its top to the right and one along its foot to the left.
        static void Repeat(HudPen p, Vector2 c, float u)
        {
            float w = p.lineWidth; p.lineWidth = Mathf.Max(2f, 0.24f * u); p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(c + new Vector2(-0.95f, 0.2f) * u); p.LineTo(c + new Vector2(-0.95f, -0.5f) * u); p.LineTo(c + new Vector2(0.45f, -0.5f) * u); p.Stroke();
            Fill(p, c + new Vector2(1.05f, -0.5f) * u, c + new Vector2(0.4f, -0.95f) * u, c + new Vector2(0.4f, -0.05f) * u);
            p.BeginPath(); p.MoveTo(c + new Vector2(0.95f, -0.2f) * u); p.LineTo(c + new Vector2(0.95f, 0.5f) * u); p.LineTo(c + new Vector2(-0.45f, 0.5f) * u); p.Stroke();
            Fill(p, c + new Vector2(-1.05f, 0.5f) * u, c + new Vector2(-0.4f, 0.05f) * u, c + new Vector2(-0.4f, 0.95f) * u);
            p.lineWidth = w;
        }

        static void Turn(HudPen p, Vector2 c, float radius, float from, float to)
        {
            p.BeginPath(); p.Arc(c, radius, from, to); p.Stroke();
            float a = to * Mathf.Deg2Rad;
            Vector2 radial = new(Mathf.Cos(a), Mathf.Sin(a)), along = new(-radial.y, radial.x), end = c + radial * radius;
            Fill(p, end + along * (radius * 0.75f), end + radial * (radius * 0.5f) - along * (radius * 0.1f), end - radial * (radius * 0.5f) - along * (radius * 0.1f));
        }

        string PaceTip => director.evenPace
            ? "Even speed: one speed through the whole view, the merger passes in a blink. Press: slow down at the merger"
            : "Slow at merger: the clock slows down about the merger, so it is seen. Press: one even speed";

        // A turtle walking right: its shell a dome, its head, two legs and a tail; the shell's plates a dark arch. (As
        // tall as the bar's other pictures: drawn round its own middle, a third larger.)
        static void Turtle(HudPen p, Vector2 c, float u)
        {
            Vector2 At(float x, float y) => c + new Vector2(x + 0.05f, y - 0.07f) * (1.3f * u);
            p.BeginPath(); p.Arc(At(-0.2f, 0.25f), 0.78f * 1.3f * u, 180f, 360f); p.ClosePath(); p.Fill();
            Fill(p, At(0.45f, 0f), At(0.8f, -0.12f), At(0.8f, 0.22f), At(0.45f, 0.25f));
            p.BeginPath(); p.Arc(At(0.88f, 0.02f), 0.27f * 1.3f * u, 0f, 360f); p.Fill();
            Fill(p, At(-0.78f, 0.25f), At(-0.46f, 0.25f), At(-0.46f, 0.66f), At(-0.78f, 0.66f));
            Fill(p, At(0.06f, 0.25f), At(0.38f, 0.25f), At(0.38f, 0.66f), At(0.06f, 0.66f));
            Fill(p, At(-0.9f, 0.05f), At(-1.25f, 0.3f), At(-0.9f, 0.25f));
            var ink = p.strokeColor; float w = p.lineWidth;
            p.strokeColor = new Color(0.12f, 0.13f, 0.16f, 0.9f); p.lineWidth = Mathf.Max(1.6f, 0.13f * u);
            p.BeginPath(); p.Arc(At(-0.2f, 0.25f), 0.42f * 1.3f * u, 200f, 340f); p.Stroke();
            p.strokeColor = ink; p.lineWidth = w;
        }

        // A lightning bolt: a zigzag down from the top right.
        static void Lightning(HudPen p, Vector2 c, float u)
            => Fill(p, c + new Vector2(0.32f, -1.15f) * u, c + new Vector2(-0.62f, 0.18f) * u, c + new Vector2(-0.04f, 0.18f) * u, c + new Vector2(-0.32f, 1.15f) * u, c + new Vector2(0.66f, -0.22f) * u, c + new Vector2(0.08f, -0.22f) * u);

        static void Speaker(HudPen p, Vector2 c, float u)
            => Fill(p, c + new Vector2(-1.2f, -0.4f) * u, c + new Vector2(-0.75f, -0.4f) * u, c + new Vector2(-0.2f, -0.95f) * u, c + new Vector2(-0.2f, 0.95f) * u, c + new Vector2(-0.75f, 0.4f) * u, c + new Vector2(-1.2f, 0.4f) * u);

        Button Btn(string text, bool on, Action click)
        {
            var b = new Button(click) { text = text, focusable = false };
            b.AddToClassList("btn"); b.AddToClassList("small");
            if (on) b.AddToClassList("on");
            return b;
        }

        static VisualElement El(params string[] classes) { var e = new VisualElement(); foreach (var c in classes) e.AddToClassList(c); return e; }
        static Label Lbl(string text, string cls) { var l = new Label(text); l.AddToClassList(cls); l.pickingMode = PickingMode.Ignore; return l; }

        bool scrubbing;

        /// <summary>The middle of a name of a width and height set beside a body at <paramref name="body"/> (of a
        /// radius on the screen), on the side away from <paramref name="other"/>, 10 clear of the body's edge.</summary>
        public static Vector2 Beside(Vector2 body, Vector2 other, float radius, float width, float height)
        {
            Vector2 away = body - other;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.down;
            // (How far the name reaches toward the body: as an oval of its width and height, so it stays near the
            // body on a slant, where its corner alone would hold it far off.)
            float half = 1f / Mathf.Sqrt(away.x * away.x / (width * width * 0.25f) + away.y * away.y / (height * height * 0.25f));
            return body + away * (radius + 10f + half);
        }
        Label zeroNote;
        readonly List<Rect> placed = new(), covers = new();

        /// <summary>Where a name of a width and height, hung by the middle of its foot at <paramref name="at"/>,
        /// covers none of those already placed: moved up over each it would cover, 4 apart.</summary>
        public static Vector2 Clear(Vector2 at, float width, float height, List<Rect> placed)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                var mine = new Rect(at.x - width * 0.5f, at.y - height, width, height);
                int hit = placed.FindIndex(r => r.Overlaps(mine));
                if (hit < 0) return at;
                at.y = placed[hit].yMin - 4f;
            }
            return at;
        }

        /// <summary>The view put back where each stage is best seen from (the bar's camera button).</summary>
        public void BestView() { yaw = pitch = 0f; zoom = 1f; slide = Vector2.zero; }

        /// <summary>The time of the event a place across the strip stands for, in seconds from the peak (the first
        /// row's own span of time, the clock's time where the pen is).</summary>
        public static double TimeAt(float x, float width, float xMin, float xMax, float pen, double clock) =>
            clock + (xMin + Mathf.Clamp01(x / Mathf.Max(1f, width)) * (xMax - xMin) - pen);

        // (x and width: on the element clicked, the strip or the Q-transform; the strip has no width while the
        // Q-transform is shown in its place, and the Q-transform's clicks were measured on it.)
        const float SnapToMerger = 8f;
        void Scrub(float x, float width)
        {
            if (director == null || director.Rows.Count == 0) return;
            var row = director.Rows[0];
            // (The clock as the strip shows it: it may have run a frame past the view's end.)
            double clock = System.Math.Min(director.T, director.To);
            // A click on the merger's dashed line (within a few points of it) puts the clock on the merger itself.
            if (!float.IsNaN(row.merger) && row.merger > row.xMin && row.merger < row.xMax)
            {
                float line = (row.merger - row.xMin) / (row.xMax - row.xMin) * width;
                if (Mathf.Abs(x - line) <= SnapToMerger) { director.Seek(clock + (row.merger - director.DrawnTo)); return; }
            }
            director.Seek(TimeAt(x, width, row.xMin, row.xMax, director.DrawnTo, clock));
        }

        // The strain or its Q-transform in the strip.
        void ShowQ(bool on) { showQ = on; try { PlayerPrefs.SetInt(QKey, on ? 1 : 0); } catch { } }

        // The side menu, the strip and the card laid out by the sizes the handles give.
        void Lay()
        {
            if (panel != null) panel.style.width = panelWidth;
            bool side = panel != null && panel.resolvedStyle.display != DisplayStyle.None;
            float left = side ? Margin + panelWidth + Gap : plotsLeft;
            plots.style.left = left; card.style.left = left;
            plots.style.height = plotsHeight;
        }

        void Keep() { try { PlayerPrefs.SetFloat(WidthKey, panelWidth); PlayerPrefs.SetFloat(HeightKey, plotsHeight); PlayerPrefs.SetFloat(LeftKey, plotsLeft); PlayerPrefs.Save(); } catch { } }

        // Each frame: the handles over their gaps (the menu's may be put away with Tab), the switch lit.
        void Handles()
        {
            bool side = panel != null && panel.resolvedStyle.display != DisplayStyle.None;
            // (The menu put away or brought back, by Tab or the bar's button: the strip takes its room or gives it back.)
            if (side != sideShown) { sideShown = side; Lay(); rowsShown = -1; spectroShown = null; }
            Rect pr = plots.layout;
            if (side) { Rect sr = panel.layout; sideHandle.Place(new Rect(sr.xMax, sr.y, Mathf.Max(6f, pr.x - sr.xMax), sr.height)); }
            else sideHandle.Place(default, false);
            plotsHandle.Place(new Rect(pr.x, pr.y - 8f, pr.width, 8f));
            // The banner begins where the strip under it does, as it is drawn: the bar brings the strip to the middle
            // as the menu goes. One left edge for the two, never over the view tools (beside the menu while it is out).
            if (banner.resolvedStyle.display != DisplayStyle.None && !HudMovable.Placed(banner) && !float.IsNaN(plots.worldBound.x))
            {
                float edge = Mathf.Max(BesideTools, Mathf.Round(plots.worldBound.xMin - screen.worldBound.xMin));
                var strip = tools?.Strip;
                if (side && strip != null && strip.resolvedStyle.display != DisplayStyle.None && !float.IsNaN(strip.worldBound.xMax) && strip.worldBound.yMin < banner.worldBound.yMax)
                    edge = Mathf.Max(edge, Mathf.Round(strip.worldBound.xMax - screen.worldBound.xMin + 12f));
                if (Mathf.Abs(banner.resolvedStyle.left - edge) > 0.5f) banner.style.left = edge;
            }
            // (With the menu away, the strip's left edge has a handle of its own: wider or narrower.)
            if (side) stripHandle.Place(default, false); else stripHandle.Place(new Rect(pr.x - 10f, pr.y, 10f, pr.height));
            bool hasQ = director.Spectrogram != null;
            strainButton.EnableInClassList("on", !showQ || !hasQ); qButton.EnableInClassList("on", showQ && hasQ);
            qButton.SetEnabled(hasQ);
            canvas.style.display = showQ && hasQ ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // A click or a drag on it puts the clock there and pauses it, to look at that moment (the strip and the
        // Q-transform above it alike); Play (or Space) goes on from there.
        // (Where the last press on a strip was, to tell a double click there.)
        float pressedAt = float.NaN;

        void Scrubbable(VisualElement e)
        {
            e.RegisterCallback<PointerDownEvent>(ev =>
            {
                if (ev.button != 0) return;
                float x = e.WorldToLocal(ev.position).x - e.contentRect.x;
                // A double click where the first was: from there, playing again (the first put the clock there and
                // paused it). Space pauses and plays too.
                if (ev.clickCount >= 2 && Mathf.Abs(x - pressedAt) < 8f) { Scrub(x, e.contentRect.width); director.playing = true; pressedAt = float.NaN; ev.StopPropagation(); return; }
                pressedAt = x;
                scrubbing = true; director.playing = false; e.CapturePointer(ev.pointerId); Scrub(x, e.contentRect.width); ev.StopPropagation();
            });
            // (Measured on the element itself: a press on one of its labels has the label's own position.)
            e.RegisterCallback<PointerMoveEvent>(ev => { if (scrubbing) Scrub(e.WorldToLocal(ev.position).x - e.contentRect.x, e.contentRect.width); });
            e.RegisterCallback<PointerUpEvent>(ev => { if (!scrubbing) return; scrubbing = false; e.ReleasePointer(ev.pointerId); });
            e.RegisterCallback<PointerCaptureOutEvent>(_ => scrubbing = false);
        }

        // The Q-transform's picture, its frequencies named on the left, made again when the strips are.
        void Spectro()
        {
            var tex = director.Spectrogram;
            spectro.style.display = tex != null && showQ ? DisplayStyle.Flex : DisplayStyle.None;
            if (tex == spectroShown) return;
            spectroShown = tex;
            spectro.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            foreach (var l in spectroLabels) l.RemoveFromHierarchy();
            spectroLabels.Clear();
            if (tex == null) return;
            float low = director.SpectrogramLow, high = director.SpectrogramHigh;
            foreach (float f in new[] { 32f, 64f, 128f, 256f, 512f, 1024f, 2048f })
            {
                if (f < low * 1.1f || f > high * 0.95f) continue;
                var l = Lbl($"{f:0} Hz", "spectro-tick");
                l.style.bottom = Length.Percent(100f * QTransform.Height(f, low, high));
                spectro.Add(l); spectroLabels.Add(l);
            }
            string whose = Headed(director.Rows.Count > 0 ? director.Rows[0].name ?? "" : "");
            var title = Lbl($"Q-transform (Q = {director.SpectrogramQ:0.#}, the best of 4 to 64): {whose}", "spectro-title");
            spectro.Add(title); spectroLabels.Add(title);
            var merger = Lbl("merger", "spectro-merger");
            spectro.Add(merger); spectroLabels.Add(merger);
        }

        // Over the picture: what the clock has not reached yet darkened, and the merger's line.
        void DrawSpectro(HudPen p, Rect r)
        {
            if (director == null || director.Rows.Count == 0 || director.Spectrogram == null) return;
            var row = director.Rows[0];
            float span = row.xMax - row.xMin, pen = Mathf.Clamp01((director.DrawnTo - row.xMin) / span) * r.width;
            p.fillColor = new Color(0.02f, 0.03f, 0.06f, 0.78f);
            p.BeginPath(); p.MoveTo(new Vector2(pen, 0f)); p.LineTo(new Vector2(r.width, 0f)); p.LineTo(new Vector2(r.width, r.height)); p.LineTo(new Vector2(pen, r.height)); p.ClosePath(); p.Fill();
            if (!float.IsNaN(row.merger) && row.merger > row.xMin && row.merger < row.xMax)
            {
                float x = (row.merger - row.xMin) / span * r.width;
                p.strokeColor = new Color(1f, 1f, 1f, 0.85f); p.lineWidth = 1.5f;
                for (float y = 0f; y < r.height; y += 8f) { p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x, Mathf.Min(y + 4f, r.height))); p.Stroke(); }
                var label = spectroLabels.Find(l => l.ClassListContains("spectro-merger"));
                if (label != null) label.style.left = x + 4f;
            }
        }

        // The buttons on the strip's head that put the Interferometer view inside each detector of the event.
        void IfoButtons()
        {
            ifoBar.Clear();
            if (director.stage != MergerStage.Detector || director.Detectors.Count < 2) return;
            for (int i = 0; i < director.Detectors.Count; i++)
            {
                int k = i; var d = director.Detectors[i];
                var b = Btn(d.Code, director.detector == i, () => director.Watch(k));
                b.tooltip = $"Look inside {d.Name}";
                b.style.color = MergerDirector.ColourOf(d);
                ifoBar.Add(b);
            }
            // Every detector's strain in the one strip, one over another (the strain only: the Q-transform stays one).
            var all = Btn("All", director.Overlay, () => { director.SetOverlay(!director.Overlay); IfoButtons(); });
            all.tooltip = "Draw every detector's strain one over another (strain only)";
            ifoBar.Add(all);
        }

        // The strips: each row's curves up to where the clock is, a dashed line at the merger, a dot at the pen.
        void Draw(HudPen p, Rect r)
        {
            if (director == null || director.Rows.Count == 0) return;
            int n = director.Rows.Count;
            const float gap = 10f;
            float h = (r.height - gap * (n - 1)) / n, to = director.DrawnTo;
            p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            for (int i = 0; i < n; i++)
            {
                var row = director.Rows[i];
                float top = i * (h + gap), mid = top + h * 0.5f, span = row.xMax - row.xMin;
                p.strokeColor = new Color(1f, 1f, 1f, 0.12f); p.lineWidth = 1f;
                p.BeginPath(); p.MoveTo(new Vector2(0f, mid)); p.LineTo(new Vector2(r.width, mid)); p.Stroke();
                // (The merger as this row sees it: the peak at this detector, not at the Earth's centre.)
                if (!float.IsNaN(row.merger) && row.merger > row.xMin && row.merger < row.xMax)
                {
                    float x = (row.merger - row.xMin) / span * r.width;
                    p.strokeColor = new Color(1f, 1f, 1f, 0.45f); p.lineWidth = 1.5f;
                    for (float y = top; y < top + h; y += 8f) { p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x, Mathf.Min(y + 4f, top + h))); p.Stroke(); }
                }
                foreach (var c in row.curves)
                {
                    p.strokeColor = c.colour; p.lineWidth = c.width;
                    bool open = false; Vector2 last = default;
                    for (int k = 0; k < c.x.Length; k++)
                    {
                        float x = c.x[k];
                        if (x < row.xMin) continue;
                        if (x > to || x > row.xMax) break;
                        last = new Vector2((x - row.xMin) / span * r.width, mid - Mathf.Clamp(c.y[k] / row.yMax, -1f, 1f) * (h * 0.5f - 3f));
                        if (!open) { p.BeginPath(); p.MoveTo(last); open = true; } else p.LineTo(last);
                    }
                    if (!open) continue;
                    p.Stroke();
                    p.fillColor = c.colour; p.BeginPath(); p.Arc(last, 3.5f, 0f, 360f); p.Fill();
                }
            }
        }

        /// <summary>The strip's span between two times of its top row's clock (its own ends past them: infinities
        /// for its start and its end), on the screen in the panel's coordinates; null while the strip is not shown.
        /// A span too narrow to see is widened to 6 points about its middle.</summary>
        public Rect? StripSpan(double from, double until)
        {
            if (canvas?.panel == null || director == null || director.Rows.Count == 0 || plots.resolvedStyle.display == DisplayStyle.None) return null;
            var r = canvas.worldBound;
            var row = director.Rows[0];
            float span = row.xMax - row.xMin;
            if (float.IsNaN(r.width) || r.width <= 0f || span <= 0f) return null;
            // (As Draw lays the rows out: one under another, 10 apart.)
            int n = director.Rows.Count;
            float h = (r.height - 10f * (n - 1)) / n;
            float X(double t) => (float)((Math.Clamp(t, row.xMin, row.xMax) - row.xMin) / span) * r.width;
            float x0 = X(from), x1 = X(until);
            if (x1 < x0) (x0, x1) = (x1, x0);
            if (x1 - x0 < 6f) { float c = 0.5f * (x0 + x1); x0 = c - 3f; x1 = c + 3f; }
            return new Rect(r.x + x0, r.y, x1 - x0, h);
        }

        // (The strips are titled by their recording alone: the event is named by the banner, or by the side menu.)
        static string Headed(string title) => title;

        // The banner at the top left: the event and its time in UTC, large, and under it the parameter estimate in
        // use. Shown with the side menu too, beside it: it was only while the menu was away, so once its Keep box was
        // cleared the bar hid it with the menu and nothing showed it again to tick the box back.
        void Banner()
        {
            // (Not while Learn is open: the tour's step is where the banner would be.)
            bool show = eventCard && !HudLearn.Active;
            banner.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            // (Made again only when what it says changes.)
            var cells = director.ParameterCells;
            var key = new System.Text.StringBuilder(director.EventName).Append(director.WhenUtc);
            foreach (var (l, v) in cells) key.Append('|').Append(l).Append(v);
            if (key.ToString() == bannerShown) return;
            bannerShown = key.ToString();
            bannerName.text = director.EventName; bannerWhen.text = director.WhenUtc;
            bannerCells.Clear();
            foreach (var (l, v) in cells)
            {
                var cell = El("banner-cell");
                cell.Add(Lbl(l.ToUpperInvariant(), "banner-label")); cell.Add(Lbl(v, "banner-value"));
                bannerCells.Add(cell);
            }
        }

        void Titles()
        {
            foreach (var l in rowTitles) l.RemoveFromHierarchy();
            rowTitles.Clear();
            asideRows.Clear();
            int n = director.Rows.Count;
            legend.Clear();
            for (int i = 0; i < n; i++)
            {
                var row = director.Rows[i];
                int k = i;
                Color colour = row.detector >= 0 && row.detector < director.Detectors.Count ? MergerDirector.ColourOf(director.Detectors[row.detector]) : Color.white;
                // On the row: its short name alone, in its colour (a click: hear it or not); the first row's on the
                // head's line, beside the switches, where it was under them on the plot.
                var tag = Lbl(row.code ?? Headed(row.title), i == 0 ? "head-row-title" : "row-title");
                if (i > 0) tag.style.top = Length.Percent(i * 100f / n);
                tag.style.color = colour;
                tag.pickingMode = PickingMode.Position;
                tag.tooltip = $"Sound of {row.code ?? "this row"}: on or off";
                tag.RegisterCallback<PointerDownEvent>(ev => { if (ev.button != 0) return; director.ToggleRow(k); ev.StopPropagation(); });
                (i == 0 ? headTitle : canvas).Add(tag); rowTitles.Add(tag);
                if (i > 0) continue;
                if (row.code == "Ringdown") { ToneLegend(row); continue; }
                foreach (var c in row.curves) if (!string.IsNullOrEmpty(c.name)) legend.Add(LegendItem(c.name, c.colour));
            }
            // On the side, under the caption: what the rows show, as plain text (their names are on the rows
            // themselves; the sounds are the bar's speakers). Once when every row says the same, else a line for each,
            // led by its name in its colour. (Each was a grey box, with a speaker in it and its name again.)
            var abouts = new List<(string code, Color colour, string about)>();
            for (int i = 0; i < n; i++)
            {
                var row = director.Rows[i];
                string about = row.about ?? "";
                if (about.Length == 0 || row.code == "All") continue;
                Color colour = row.detector >= 0 && row.detector < director.Detectors.Count ? MergerDirector.ColourOf(director.Detectors[row.detector]) : Color.white;
                abouts.Add((row.code ?? "", colour, about));
            }
            bool same = abouts.TrueForAll(a => a.about == abouts[0].about);
            if (abouts.Count > 0 && (same || abouts.Count == 1)) asideRows.Add(Lbl(abouts[0].about, "aside-about"));
            else foreach (var (code, colour, about) in abouts) asideRows.Add(Lbl($"<b><color=#{ColorUtility.ToHtmlStringRGB(colour)}>{code}</color></b>  {about}", "aside-about"));
            rowsShown = director.RowsVersion;
            hearingShown = null;
        }

        Label LegendItem(string text, Color colour)
        {
            var l = Lbl(text, "strip-legend-item");
            l.style.color = colour;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        // The Tones view's legend: the full wave, then every tone of the list, a hidden one dimmed (it is off the strip,
        // so its name stays here to bring it back). A click on a tone shows or hides it on the strip, on the sheet and
        // in the full wave, as its button in the side menu does, without the menu.
        void ToneLegend(PlotRow row)
        {
            if (row.curves.Count > 0) legend.Add(LegendItem(row.curves[0].name, row.curves[0].colour));
            var modes = director.toneModes;
            if (modes == null || director.Binary == null) return;
            for (int t = 0; t < modes.Count; t++)
            {
                var mode = modes[t];
                if (mode == null || !mode.Valid) continue;
                int k = t;
                var tone = director.Binary.Tone(mode.l, mode.m, mode.n);
                var item = LegendItem($"{mode.Name}: {tone.Frequency:0} Hz, decay time {tone.DecayTime * 1000.0:0.0} ms", MergerDirector.ToneColour(t));
                item.AddToClassList("legend-click");
                item.pickingMode = PickingMode.Position;
                if (!mode.shown) item.style.opacity = 0.4f;
                item.tooltip = mode.shown ? $"Hide {mode.Name}: off the strip, the sheet and the full wave" : $"Show {mode.Name} again";
                item.RegisterCallback<PointerDownEvent>(ev => { if (ev.button != 0) return; director.Tone(k, !director.toneModes[k].shown); ev.StopPropagation(); });
                legend.Add(item);
            }
        }

        // The bar's speakers shown as heard or silent, and the rows' names on the strip dimmed while silent.
        void Hearing()
        {
            var key = new System.Text.StringBuilder(director.soundAsItPlays ? "1/" : "0/");
            foreach (var (_, code) in speakers) key.Append(director.Heard(code) ? '1' : '0');
            key.Append('/');
            for (int i = 0; i < director.Rows.Count; i++) key.Append(director.RowHeard(i) ? '1' : '0');
            string now = key.ToString();
            if (now == hearingShown) return;
            hearingShown = now;
            foreach (var (button, code) in speakers)
            {
                button.EnableInClassList("on", director.soundAsItPlays && director.Heard(code));
                button.MarkDirtyRepaint();
                foreach (var c in button.Children()) c.MarkDirtyRepaint();
            }
            for (int i = 0; i < rowTitles.Count && i < director.Rows.Count; i++) rowTitles[i].style.opacity = director.RowHeard(i) ? 1f : 0.45f;
        }

        bool OverUi(Vector2 at)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root?.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, Screen.height - at.y));
            var picked = root.panel.Pick(p);
            return picked != null && picked.pickingMode == PickingMode.Position;
        }

        void Update()
        {
            if (director == null || screen == null) return;
            if (shown != Key()) { yaw = pitch = 0f; zoom = 1f; slide = Vector2.zero; Build(); }
            string barNow = $"{director.playing}/{director.Finished}/{director.autoAdvance}/{director.evenPace}/{sceneNames}";
            if (barNow != barShown)
            {
                barShown = barNow;
                loop.EnableInClassList("on", director.autoAdvance);
                // (The pace changed in place, here and in the side menu: the whole HUD built again for it flickered.)
                paceButton.tooltip = PaceTip; paceButton.MarkDirtyRepaint();
                slowButton?.EnableInClassList("on", !director.evenPace); evenButton?.EnableInClassList("on", director.evenPace);
                names?.EnableInClassList("on", sceneNames);
                pause.MarkDirtyRepaint(); loop.MarkDirtyRepaint();
            }
            if (Application.isPlaying)
            {
                if (Input.GetKeyDown(KeyCode.Space)) { if (director.Finished) director.Restart(); else director.playing = !director.playing; }
                // (While Learn is open the arrows go through the tour's steps, each of which picks its own view.)
                if (!HudLearn.Active && Input.GetKeyDown(KeyCode.RightArrow)) director.Next();
                if (!HudLearn.Active && Input.GetKeyDown(KeyCode.LeftArrow)) Back();
                int step = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
                if (step != 0)
                {
                    // (To the next event that has a button.)
                    int n = director.EventCount, at = director.EventIndex;
                    for (int k = 0; k < n; k++) { at = ((at + step) % n + n) % n; if (director.ShownAt(at)) break; }
                    director.PickAt(at);
                }
            }
            if (rowsShown != director.RowsVersion) Titles();
            // The readouts: the slow motion said in so many words, and the event's own time.
            float s = director.warp.Speed * director.pace;
            double t = Math.Min(director.T, director.To);
            string pace = director.Finished ? "End of the view" : director.Intro > 0f || !director.playing ? "Paused" : s >= 0.95f ? "Real speed" : $"{1f / Mathf.Max(s, 1e-6f):0} times slower";
            if (speed.text != pace) speed.text = pace;
            if (seek != null)
            {
                // (The cursor follows the clock, unless it is the cursor that is being dragged.)
                if (Mathf.Abs(seek.value - (float)t) > 1e-6f) seek.SetValueWithoutNotify((float)t);
                seekValue.text = Math.Abs(t) < 1.0 ? $"{t * 1000.0:+0;-0;0} ms" : $"{t:+0.00;-0.00} s";
            }
            time.text = "Time: " + (Math.Abs(t) < 1.0 ? $"{t * 1000.0:+0.0;-0.0;0.0} ms" : $"{t:+0.00;-0.00} s");
            string zero = director.stage == MergerStage.Source || director.stage == MergerStage.Tones ? "From the coalescence time." : "From the coalescence time, as seen at the centre of the Earth.";
            if (zeroNote != null && zeroNote.text != zero) zeroNote.text = zero;
            if (caption.text != director.Caption) caption.text = director.Caption;
            // (What is known of the recordings, only where the strip shows them: at the Earth and in an observatory.
            // In the Source and Tones views the strip is the model, and the note read as if it were recorded.)
            string strain = director.stage == MergerStage.Earth || director.stage == MergerStage.Detector ? director.StrainNote : "";
            if (strainNote.text != strain) { strainNote.text = strain; strainNote.style.display = string.IsNullOrEmpty(strain) ? DisplayStyle.None : DisplayStyle.Flex; }
            Hearing();
            card.text = director.Intro > 0f ? director.IntroCard : "";
            canvas.MarkDirtyRepaint();
            Spectro(); spectro.MarkDirtyRepaint(); Handles(); Banner();
            if (!Application.isPlaying || cam == null) { Tags(false); return; }

            // (Tab puts the side panel away; the strip of the wave stays.)
            if (SimKeys.Tab) { panel.style.display = panel.resolvedStyle.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None; Lay(); }
            Vector3 pointer = Input.mousePosition;
            Vector2 moved = pointer - lastPointer;
            lastPointer = pointer;
            bool over = OverUi(pointer);
            // A click on an observatory of the globe (no drag): its sound on or off.
            if (Input.GetMouseButtonDown(0)) { pressMoved = 0f; pressOver = over; }
            else if (Input.GetMouseButton(0)) pressMoved += moved.magnitude;
            if (Input.GetMouseButtonUp(0) && !over && !pressOver && pressMoved < 6f)
            {
                int d = director.DetectorAt(cam, pointer, 48f * Screen.height / 1080f);
                if (d >= 0) { director.ToggleDetector(d); hearingShown = null; }
            }
            tools.Drag(over, out var slid, out var turn);
            if (tools.Selects && Input.GetMouseButton(0) && !over) turn = moved;
            if (Input.GetMouseButton(1) && !over) turn = moved;
            yaw += turn.x * 0.3f; // (The sheet of space is never seen from under: over it by 4 degrees at the least. The Earth and the
            // observatory may be seen from any side.)
            bool sheet = director.stage == MergerStage.Source || director.stage == MergerStage.Tones;
            pitch = Mathf.Clamp(pitch - turn.y * 0.3f, (sheet ? 4f : -90f) - director.ViewPitch, (sheet ? 89f : 90f) - director.ViewPitch);
            Vector3 target = director.transform.TransformPoint(director.ViewTarget);
            if (slid != Vector2.zero) slide -= slid * SimViewTools.WorldPerPixel(cam, target);
            float wheel = over ? 0f : Input.mouseScrollDelta.y;
            // (Out as far as 120 units for any event: a small pair is seen from close at first, and can be
            // backed away from until the whole sheet is in view, as a large pair's.)
            float zoomWas = zoom;
            Vector3 along = Vector3.zero;
            if (wheel != 0f)
            {
                zoom = Mathf.Clamp(zoom * Mathf.Pow(0.9f, wheel), 0.15f, Mathf.Max(4f, 120f / Mathf.Max(1f, director.ViewDistance)));
                along = cam.transform.InverseTransformDirection(cam.ScreenPointToRay(pointer).direction);
            }
            snap.Apply(director.ViewYaw + yaw, director.ViewPitch + pitch, out float shownYaw, out float shownPitch);
            var rot = Quaternion.Euler(shownPitch, shownYaw, 0f);
            // (The plots cover the bottom and the panel the left: the view's centre is drawn a little up and right of the screen's.)
            float distance = director.ViewDistance * zoom;
            // (Learn's panel open at the left: the view stands aside for it as for the side menu, eased.)
            var tour = MergerTour.Current;
            tourAside = Mathf.MoveTowards(tourAside, tour != null && tour.Learning && tour.panelOpen ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            float aside = Mathf.Max(SimHudBar.Aside, Mathf.SmoothStep(0f, 1f, tourAside));
            // Toward where the mouse points, not the view's middle: the view's centre slides by as much as the camera
            // comes nearer times the pointer's slope off its axis, so what is under the mouse, in the plane of what is
            // looked at, stays there (less the centre's own offset from what is shown, which goes with the distance).
            // (The line from the camera through the mouse was taken from the near plane: each notch, most of all a
            // trackpad's many, carried the centre on past what is shown.)
            if (zoom != zoomWas && along.z > 0.05f)
                slide += (new Vector2(along.x, along.y) / along.z - new Vector2(0.1f * aside, 0.12f)) * (director.ViewDistance * (zoomWas - zoom));
            // (What is shown stays where it was slid to on the screen, whichever way the camera turns round it.)
            Vector3 centre = target + rot * new Vector3(slide.x - distance * 0.1f * aside, slide.y - distance * 0.12f, 0f);
            Vector3 eye = centre - rot * Vector3.forward * distance;
            cam.transform.SetPositionAndRotation(eye, rot);
            placeTags = true;
        }

        float tourAside, pressMoved; bool pressOver;

        // The names are placed after every Update of the frame: placed in this one's, they were where the bodies were
        // a frame before whenever the director moved them after it, and bounced about a turning pair.
        bool placeTags;
        void LateUpdate()
        {
            if (!placeTags) return;
            placeTags = false;
            if (director != null && screen != null && cam != null) Tags(true);
        }

        // Names on what is shown: each at its place on the screen.
        void Tags(bool place)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            int used = 0;
            placed.Clear();
            // (Learn's panel and timeline: a name they would cover in part is not shown, rather than cut by their edge.)
            covers.Clear();
            var tour = MergerTour.Current;
            if (tour != null && tour.Learning)
                foreach (var part in new[] { tour.Panel, tour.Timeline })
                    if (part?.panel == root?.panel && part != null && !float.IsNaN(part.worldBound.width)) covers.Add(part.worldBound);
            if (place && sceneNames && root?.panel != null)
            {
                // The pair's two names: each beside its own body, on the side away from the other, so they go
                // round with the bodies and are never over each other nor change places.
                bool pair = director.LabelsArePair && director.Labels.Count == 2;
                Vector2 pa = default, pb = default;
                if (pair)
                {
                    pa = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, director.Labels[0].at, cam);
                    pb = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, director.Labels[1].at, cam);
                }
                int n = 0;
                foreach (var (at, text, colour) in director.Labels)
                {
                    int index = n++;
                    if (cam.WorldToViewportPoint(at).z <= 0f) continue;
                    if (used == tags.Count) { var l = Lbl("", "tag"); screen.Add(l); tags.Add(l); }
                    var tag = tags[used++];
                    Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, at, cam);
                    float w = Mathf.Max(40f, tag.resolvedStyle.width), h = Mathf.Max(16f, tag.resolvedStyle.height);
                    if (pair)
                    {
                        float radius = index == 0 ? director.PairRadii.x : director.PairRadii.y;
                        float onScreen = (RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, at + cam.transform.up * radius, cam) - p).magnitude;
                        p = Beside(p, index == 0 ? pb : pa, onScreen, w, h);
                        tag.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                    }
                    else
                    {
                        // (A name that would cover one already placed is set above it.)
                        p = Clear(p, w, h, placed);
                        placed.Add(new Rect(p.x - w * 0.5f, p.y - h, w, h));
                        tag.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-100f));
                    }
                    tag.style.left = p.x; tag.style.top = p.y;
                    var box = pair ? new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h) : new Rect(p.x - w * 0.5f, p.y - h, w, h);
                    if (covers.Exists(c => c.Overlaps(box))) { used--; continue; }
                    tag.style.display = DisplayStyle.Flex;
                    if (tag.text != text) tag.text = text;
                    tag.style.color = colour; tag.style.opacity = colour.a;
                }
            }
            for (int i = used; i < tags.Count; i++) tags[i].style.display = DisplayStyle.None;
            // The Tones view's sum: its signs between the sheets, large, whatever the names (the sum is the view).
            int signed = 0;
            if (place && root?.panel != null)
                foreach (var (at, text, shown) in director.Signs)
                {
                    if (cam.WorldToViewportPoint(at).z <= 0f) continue;
                    Vector2 where = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, at, cam);
                    if (covers.Exists(c => c.Contains(where))) continue;
                    if (signed == signs.Count) signs.Add(Sign());
                    var sign = signs[signed++];
                    sign.style.left = where.x; sign.style.top = where.y;
                    if (sign.text != text) sign.text = text;
                    sign.style.opacity = shown;
                    sign.style.display = DisplayStyle.Flex;
                }
            for (int i = signed; i < signs.Count; i++) signs[i].style.display = DisplayStyle.None;
        }

        // A sign of the sum, large and white, centred where it goes; kept, so the bar does not put it away with the panels.
        Label Sign()
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList(SimHudBar.KeepClass);
            l.style.position = Position.Absolute; l.style.fontSize = 46; l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = Color.white; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            l.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 6f, color = new Color(0f, 0f, 0f, 0.9f) };
            screen.Add(l);
            return l;
        }
    }
}
