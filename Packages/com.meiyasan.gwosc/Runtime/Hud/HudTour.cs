// Generated from Forge Toolkit 0.7.0 (Runtime/Hud/HudTour.cs): do not edit.
// This plugin's own copy, so it needs no toolkit. Change the toolkit's file, then decouple again.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>Where on the screen a HUD part sits: a corner, the middle of an edge, or the middle.</summary>
    public enum ScreenPlace
    {
        [InspectorName("Top left")] TopLeft, [InspectorName("Top")] Top, [InspectorName("Top right")] TopRight,
        [InspectorName("Left")] Left, [InspectorName("Middle")] Middle, [InspectorName("Right")] Right,
        [InspectorName("Bottom left")] BottomLeft, [InspectorName("Bottom")] Bottom, [InspectorName("Bottom right")] BottomRight,
    }

    /// <summary>Puts a HUD part at a <see cref="ScreenPlace"/>.</summary>
    public static class ScreenPlaces
    {
        public static int Column(ScreenPlace p) => (int)p % 3;   // 0 left, 1 middle, 2 right
        public static int Row(ScreenPlace p) => (int)p / 3;      // 0 top, 1 middle, 2 bottom

        /// <summary>
        /// Lays <paramref name="e"/> out absolutely at <paramref name="place"/>, <paramref name="margin"/> points from
        /// the edges it is against; centred on the others (by a translate of half its size).
        /// </summary>
        public static void Apply(VisualElement e, ScreenPlace place, float margin)
        {
            var s = e.style;
            int c = Column(place), r = Row(place);
            s.position = Position.Absolute;
            s.left = c == 0 ? margin : c == 1 ? Length.Percent(50) : StyleKeyword.Auto;
            s.right = c == 2 ? margin : StyleKeyword.Auto;
            s.top = r == 0 ? margin : r == 1 ? Length.Percent(50) : StyleKeyword.Auto;
            s.bottom = r == 2 ? margin : StyleKeyword.Auto;
            s.translate = new Translate(Length.Percent(c == 1 ? -50 : 0), Length.Percent(r == 1 ? -50 : 0));
        }

        /// <summary>
        /// A frame over the whole screen that holds a part at <paramref name="place"/>, <paramref name="margin"/>
        /// points in from the edges, by flex alone: no translate, so nothing that sets a part's translate (a HUD that
        /// slides its panels) moves it off its place. It lets clicks through; add the part to it.
        /// </summary>
        public static VisualElement Frame(ScreenPlace place, float margin)
        {
            var f = new VisualElement { pickingMode = PickingMode.Ignore, name = "screen-place-frame" };
            var s = f.style;
            s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 0; s.bottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = margin;
            s.flexDirection = FlexDirection.Column;
            int r = Row(place);
            s.justifyContent = r == 0 ? Justify.FlexStart : r == 1 ? Justify.Center : Justify.FlexEnd;
            s.alignItems = Across(place);
            return f;
        }

        /// <summary>How children line up across a column placed at <paramref name="place"/>: to its side, or centred.</summary>
        public static Align Across(ScreenPlace place) => Column(place) == 0 ? Align.FlexStart : Column(place) == 1 ? Align.Center : Align.FlexEnd;
    }

    /// <summary>What a tour mark is drawn as.</summary>
    public enum TourMarkShape { Circle, Box, Arrow, Line, Path }

    /// <summary>
    /// A mark a tour draws over the scene for the point being read: a dashed (or solid) circle, box, arrow, line or
    /// path, in the tour's screen space (points: see <see cref="HudTour.ToScreen"/>), with a short label beside it.
    /// </summary>
    public struct TourMark
    {
        public TourMarkShape Shape;
        /// <summary>Circle: its middle. Box: one corner. Arrow and Line: from. Path: unused.</summary>
        public Vector2 A;
        /// <summary>Box: the other corner. Arrow: where it points. Line: to.</summary>
        public Vector2 B;
        public float Radius;
        public Vector2[] Points;
        public bool Dashed;
        public string Label;
    }

    /// <summary>A slider under a step's text: a value of the scene to try, read and set by the tour.</summary>
    public sealed class TourSlider
    {
        public string Name;
        public float Min, Max;
        public Func<float> Get;
        public Action<float> Set;
        /// <summary>The value as written beside the slider (whole numbers by default).</summary>
        public Func<float, string> Show = v => Mathf.RoundToInt(v).ToString();

        public TourSlider(string name, float min, float max, Func<float> get, Action<float> set, Func<float, string> show = null)
        {
            Name = name; Min = min; Max = max; Get = get; Set = set;
            if (show != null) Show = show;
        }
    }

    /// <summary>One step of a <see cref="HudTour"/>: its name, what it says, the code it shows, how long it lasts.</summary>
    public sealed class TourStep
    {
        public string Title, Short;
        public string[] Bullets;
        /// <summary>Code shown under the bullets (none: null).</summary>
        public string Code;
        /// <summary>How long it lasts when the tour plays by itself, in seconds.</summary>
        public float Seconds;
        /// <summary>How long the step lasts: its own <see cref="Seconds"/>, or as long as its text takes to read
        /// (8 s and a third of a second a word, 12 to 35 s).</summary>
        public float Duration
        {
            get
            {
                if (Seconds > 0f) return Seconds;
                int words = (Title ?? "").Split(' ').Length;
                foreach (var b in Bullets ?? Array.Empty<string>()) words += b.Split(' ').Length;
                return Mathf.Clamp(8f + words / 3f, 12f, 35f);
            }
        }
        /// <summary>Sliders under the step's text, to try what it says (none: empty).</summary>
        public TourSlider[] Sliders = Array.Empty<TourSlider>();
        /// <summary>The scene's view this step goes with, by the name its clock gives it (<see cref="IHudClock.View"/>):
        /// with a clock, the step lasts as long as that view plays and its points come with the view's moments.
        /// None: the step keeps its own time.</summary>
        public string View;
        /// <summary>When each point begins to be read, one cue a point (none, or an empty one: spread evenly between
        /// the cued points round it): "40%" of the step's time, or a moment of the scene's view by its name
        /// ("merger"), give or take a part of it ("merger-5%"). See <see cref="HudTour.Cue"/>.</summary>
        public string[] At;

        public TourStep(string title, string shortTitle, string code, params string[] bullets)
        {
            Title = title; Short = shortTitle; Code = code; Bullets = bullets;
        }
    }

    /// <summary>
    /// A scene's step-by-step teaching, shown by the bar's Learn button: a tour (a <see cref="HudTour"/> over the
    /// scene) or a lesson of the scene's own. Registered while enabled (<see cref="HudLearn.Current"/>).
    /// </summary>
    public interface IHudLearn
    {
        /// <summary>Shown now (the scene's own panels hidden meanwhile).</summary>
        bool Learning { get; set; }
        /// <summary>Learn leaves the scene's panels shown (its pictures are in them) and hides only its controls.</summary>
        bool KeepsPanels => false;
        /// <summary>A lesson with a transport, a view and axes of its own: the bar takes them only while it is shown
        /// (a tour over the scene drives the scene's own: no).</summary>
        bool HoldsScene => true;
    }

    /// <summary>
    /// A scene that teaches through its own guide (its pages are its steps, always shown): it needs no tour and
    /// the bar shows no Learn button for it.
    /// </summary>
    public interface IHudGuide { }

    /// <summary>
    /// A scene that plays its views from their start to their end (a merger, then the wave at the Earth, ...), for a
    /// tour to follow (<see cref="HudTour.Clock"/>): a step that names a view (<see cref="TourStep.View"/>) lasts as
    /// long as the view plays, played again if it was over before the step's text could be read; its points are read
    /// as the view comes to the moments they speak of, and its marks show while what they ring is on the screen. A
    /// view the scene goes to by itself (its own back button) brings the tour to that view's step.
    /// </summary>
    public interface IHudClock
    {
        /// <summary>The view shown now, by the name the tour's steps give it.</summary>
        string View { get; }
        /// <summary>How far through the view the scene is: 0 at its start, 1 at its end, in the time the viewer sees
        /// go by (where the scene slows down, so does this).</summary>
        float Part { get; }
        /// <summary>The view is at its end and waits: the scene neither plays it again nor goes on by itself (the
        /// tour then plays it again or goes on to its next step).</summary>
        bool Over { get; }
        /// <summary>A moment of the view shown, by its name ("merger"), as a part of the view (0 to 1); false when
        /// the view has none by that name.</summary>
        bool Moment(string name, out float part);
        /// <summary>The scene put at a part of its view (0 to 1).</summary>
        void Seek(float part);
    }

    /// <summary>The open scene's teaching, if it has one.</summary>
    public static class HudLearn
    {
        public static IHudLearn Current { get; private set; }
        /// <summary>Whether the scene is being taught now (a scene's own controls give way to the lesson).</summary>
        public static bool Active => Current != null && Current.Learning;
        public static void Register(IHudLearn learn) => Current = learn;
        public static void Unregister(IHudLearn learn) { if (Current == learn) Current = null; }
    }

    /// <summary>
    /// A scene told in steps, as a video would, for learners: a panel with the step's name, its points and its code,
    /// and a timeline with every step, the one shown lit; each step sets the scene up (<see cref="Enter"/>) and may
    /// move it every frame (<see cref="Tick"/>, with the seconds since the step began). Back, play and on buttons
    /// lead the timeline (a game that has a bar of its own leaves them out: <see cref="OwnButtons"/>); play goes on
    /// by itself, each step for its own time; a click on a step goes to it, and so do the arrow keys. A tour that
    /// follows a scene's clock (<see cref="Clock"/>) goes with the scene's views instead: each step for as long as its
    /// view plays, its points and marks at the view's moments. Where the panel and the timeline sit is the
    /// Inspector's (<see cref="ScreenPlace"/>); they keep clear of each other and of what the scene's HUD keeps shown
    /// (its <see cref="HudPlayerBar.KeepClass"/> parts, the player bar). Drawn in UI Toolkit with its own styles: no
    /// style sheet needed.
    /// </summary>
    [RequireComponent(typeof(UIDocument)), ExecuteAlways]
    public abstract partial class HudTour : MonoBehaviour, IHudLearn
    {
        [Tooltip("The step shown (from 0).")]
        [SerializeField] int at;
        [Tooltip("The tour goes on by itself, each step for its own time.")]
        [SerializeField] bool playing;
        [Tooltip("Where the step's panel sits.")]
        public ScreenPlace panelPlace = ScreenPlace.Left;
        [Tooltip("Where the timeline sits.")]
        public ScreenPlace timelinePlace = ScreenPlace.Bottom;
        [Tooltip("How wide the step's panel is, in points.")] [Range(280f, 900f)] public float panelWidth = 540f;
        [Tooltip("The step's panel is open (off: folded away, only its \"i\" tab shown; the tab opens and closes it).")]
        public bool panelOpen = true;
        [Tooltip("The HUD's one colour: the step shown, the bullet being read (bouncing), the time cursor, the tab's i, Outreach.")]
        public Color accent = new(0.95f, 0.76f, 0.31f);
        [Tooltip("Outreach (the tour on a screen at a show, a museum, an open day): it plays by itself, round and round; anyone who clicks, drags or presses a key takes it over and plays with it; untouched for Idle Seconds, it plays by itself again. \"Outreach enabled\" is written over the timeline.")]
        public bool outreach;
        [Tooltip("Where the Outreach button sits (it says on, off, or how long a visitor still has the tour).")]
        public ScreenPlace outreachPlace = ScreenPlace.BottomRight;
        [Tooltip("With Outreach: how long untouched before the tour plays by itself again, in seconds.")] [Range(5f, 300f)] public float idleSeconds = 30f;
        [Tooltip("Shown by the player bar's Learn button (and by Outreach), hidden otherwise; the scene's panels give way to it meanwhile. Off: always shown.")]
        public bool behindLearn;
        [Tooltip("With Behind Learn: the tour is shown now (the bar's Learn button).")]
        [SerializeField] bool learning;

        /// <summary>Shown now: always, or, behind Learn, while the bar's Learn button (or Outreach) has it shown.
        /// A step sets the scene up only while the tour is shown.</summary>
        public bool Learning
        {
            get => !behindLearn || learning || outreach;
            set { learning = value; if (!value) outreach = false; ShowTour(); }
        }
        /// <summary>Learn leaves the scene's panels shown (its pictures are in them) and hides only its controls.</summary>
        public virtual bool KeepsPanels => false;
        /// <summary>A tour drives the scene's own transport and view (false); a lesson that is the scene's transport
        /// and view itself says true, and the bar takes them only while it is shown.</summary>
        public virtual bool HoldsScene => false;
        /// <summary>The tour has just been shown (behind Learn): it opens at its step (following a scene's clock, at
        /// the step of the view the scene shows, which goes on where it is). The scene's values it may set can be
        /// noted here, to be put back in <see cref="LearnCloses"/>.</summary>
        protected virtual void LearnOpens()
        {
            var clock = Clock;
            int here = clock != null ? StepOf(clock.View) : -1;
            Go(here >= 0 ? here : at);
        }
        /// <summary>The tour has just been hidden (behind Learn).</summary>
        protected virtual void LearnCloses() { }
        bool wasLearning;

        void ShowTour() { if (root != null) root.style.display = Learning ? DisplayStyle.Flex : DisplayStyle.None; }

        /// <summary>The tour's own steps, as its code (or its file) has them: the pictures a step of the Inspector's
        /// list can show, and what that list is first filled from.</summary>
        public abstract IReadOnlyList<TourStep> Steps { get; }
        /// <summary>Sets the scene up for step <paramref name="step"/> (one of the tour's own: <see cref="Steps"/>).</summary>
        protected abstract void Enter(int step);
        /// <summary>Moves the scene of step <paramref name="step"/>, <paramref name="t"/> seconds after it began.</summary>
        protected virtual void Tick(int step, float t) { }
        /// <summary>The marks for the point being read (<paramref name="bullet"/>, -1 for none) of a step, in the
        /// tour's screen space: drawn over the scene with that point, gone with it (Play only).</summary>
        protected virtual void Marks(int step, int bullet, List<TourMark> into) { }

        /// <summary>The point being read: each from its cue (<see cref="TourStep.At"/>; none: in its share of the
        /// step's time) to the next's (Play only; -1 otherwise). A click on a point takes the step's time to it.</summary>
        public int CurrentBullet => Application.isPlaying && at < Shown.Count && Shown[at].Bullets.Length > 0 ? BulletAt(StepPart) : -1;

        // The point read at a part of the step's time: the last whose start it has reached.
        int BulletAt(float part)
        {
            var s = PointStarts;
            int b = 0;
            for (int i = 1; i < s.Count; i++) if (part >= s[i]) b = i;
            return b;
        }

        // ---- A scene's clock, followed ------------------------------------------------------------------------------

        /// <summary>The scene's clock the tour follows (none: each step keeps its own time). A step that names a view
        /// (<see cref="TourStep.View"/>) goes with it; a step that names none keeps its own time.</summary>
        protected virtual IHudClock Clock => null;
        /// <summary>After its last step the tour starts again from its first, as the scene's story does (no: it stops
        /// there, unless Outreach is on).</summary>
        protected virtual bool GoesRound => false;

        /// <summary>Whether the step shown goes with the scene's view (a clock, and a view named by the step).</summary>
        public bool Follows => Learning && at < Shown.Count && !string.IsNullOrEmpty(Shown[at].View) && Clock != null;

        /// <summary>The step that goes with a view of the scene (-1: none).</summary>
        public int StepOf(string view)
        {
            if (string.IsNullOrEmpty(view)) return -1;
            for (int i = 0; i < Shown.Count; i++) if (Shown[i].View == view) return i;
            return -1;
        }

        /// <summary>
        /// A cue of a step's time as a part of it (0 to 1): "40%"; "start" or "end"; a moment of the scene's view by
        /// its name (<see cref="IHudClock.Moment"/>, with a clock); either given or taken a part of the step
        /// ("merger-5%", "start+10%"). False for an empty cue, or a moment the scene does not have.
        /// </summary>
        public bool Cue(string cue, out float part) => Cue(cue, Clock, out part);

        /// <summary>A cue read against <paramref name="clock"/> (null: percents, start and end only).</summary>
        public static bool Cue(string cue, IHudClock clock, out float part)
        {
            part = 0f;
            if (string.IsNullOrWhiteSpace(cue)) return false;
            cue = cue.Trim();
            float by = 0f;
            // (An offset at the end: a sign, a number, a percent sign; the sign not the cue's first letter.)
            if (cue.EndsWith("%"))
            {
                int sign = Mathf.Max(cue.LastIndexOf('+'), cue.LastIndexOf('-'));
                string number = sign > 0 ? cue.Substring(sign, cue.Length - 1 - sign) : cue.Substring(0, cue.Length - 1);
                if (!float.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float percent)) return false;
                if (sign <= 0) { part = Mathf.Clamp01(percent / 100f); return true; }
                by = percent / 100f;
                cue = cue.Substring(0, sign).Trim();
            }
            if (cue == "start") part = 0f;
            else if (cue == "end") part = 1f;
            else if (clock == null || !clock.Moment(cue, out part)) return false;
            part = Mathf.Clamp01(part + by);
            return true;
        }

        readonly List<float> starts = new();
        int startsFrame = -1, startsStep = -1;

        /// <summary>Where each point of the step shown begins, as a part of the step (0 to 1, never falling): at its
        /// cue, or spread evenly between the cued points round it (none cued: in equal shares). The first begins at
        /// the start unless cued.</summary>
        public IReadOnlyList<float> PointStarts
        {
            get
            {
                // (Worked out once a frame: the scene's moments move with its event and its pace.)
                if (startsFrame == Time.frameCount && startsStep == at && Application.isPlaying) return starts;
                startsFrame = Time.frameCount; startsStep = at;
                starts.Clear();
                var step = at < Shown.Count ? Shown[at] : null;
                int n = step?.Bullets.Length ?? 0;
                for (int i = 0; i < n; i++) starts.Add(step.At != null && i < step.At.Length && Cue(step.At[i], out float p) ? p : float.NaN);
                if (n == 0) return starts;
                if (float.IsNaN(starts[0])) starts[0] = 0f;
                int last = 0;
                for (int i = 1; i <= n; i++)
                {
                    if (i < n && float.IsNaN(starts[i])) continue;
                    float a = starts[last], b = i < n ? starts[i] : 1f;
                    for (int k = last + 1; k < i; k++) starts[k] = Mathf.Lerp(a, b, (k - last) / (float)(i - last));
                    last = i;
                }
                for (int i = 1; i < n; i++) starts[i] = Mathf.Max(starts[i], starts[i - 1]);
                return starts;
            }
        }

        /// <summary>The step's time put at a part of it (0 to 1), the scene's view with it when the step follows it.</summary>
        public void SeekPart(float part)
        {
            if (at >= Shown.Count) return;
            part = Mathf.Clamp(part, 0f, 0.999f);
            InStep = part * Shown[at].Duration;
            if (Follows) Clock.Seek(part);
        }

        // Seconds the step shown has been read (its time not held), whatever the scene's clock did: a view over before
        // that is played again. The furthest point read: those before it stay lit while the view plays again.
        float readFor; int readUpTo = -1;
        string clockView;
        /// <summary>The tour's own seconds, standing still while it is held (a mark shown for a while counts them).</summary>
        protected float TourTime { get; private set; }

        // The step with the scene's view: a view the scene went to by itself brings its step; the step's time is where
        // the view is; at the view's end the step goes on (its text read) or the view plays again.
        void FollowClock()
        {
            var clock = Clock;
            if (clock == null) { clockView = null; return; }
            string view = clock.View;
            if (view != clockView)
            {
                clockView = view;
                if (at < Shown.Count && view != Shown[at].View) { int to = StepOf(view); if (to >= 0) Go(to); }
            }
            if (!Follows) return;
            InStep = Mathf.Clamp(clock.Part, 0f, 0.999f) * Shown[at].Duration;
            if (!playing || !clock.Over) return;
            if (readFor < Shown[at].Duration) { clock.Seek(0f); return; }
            if (Next(1) >= 0) Step(1); else if (outreach || GoesRound) Go(0); else Playing = false;
        }

        /// <summary>A world point where the tour draws, through <paramref name="camera"/> (null: behind it).</summary>
        public Vector2? ToScreen(Camera camera, Vector3 world)
        {
            if (camera == null || markLayer == null || markLayer.panel == null) return null;
            var sp = camera.WorldToScreenPoint(world);
            if (sp.z <= 0f) return null;
            return RuntimePanelUtils.ScreenToPanel(markLayer.panel, new Vector2(sp.x, Screen.height - sp.y)) - markLayer.worldBound.position;
        }

        /// <summary>A point of the screen given in parts of it (0 to 1 from the left and from the top) where the tour draws.</summary>
        public Vector2 ToScreen(Vector2 part) => markLayer == null ? part : new Vector2(part.x * markLayer.layout.width, part.y * markLayer.layout.height);

        VisualElement markLayer;
        readonly List<TourMark> marking = new();
        readonly List<Label> markLabels = new();
        /// <summary>Back, play and on lead the timeline (off: a bar of the game's own drives the tour).</summary>
        protected virtual bool OwnButtons => true;
        /// <summary>Classes put on the panel and the timeline (a game's own: a part its HUD must never hide).</summary>
        protected virtual IEnumerable<string> ExtraClasses => Array.Empty<string>();

        public int At => at;
        /// <summary>Seconds since the step shown began.</summary>
        public float InStep { get; private set; }
        /// <summary>The tour goes on by itself. Paused after it played, its time stands still (the step's own
        /// movement with it) until it is played again or another step is gone to; a tour never played runs each
        /// step's time without going on to the next.</summary>
        public bool Playing { get => playing; set { if (playing && !value) held = true; if (value) held = false; playing = value; Refresh(); } }
        /// <summary>The step's time stands still: paused, or held by the time cursor.</summary>
        public bool Held => held || scrubbing || editing;
        bool held, scrubbing;
        public bool CanStepBack => Next(-1) >= 0;
        /// <summary>Seconds since someone last clicked, dragged, scrolled or pressed a key (Play only).</summary>
        public float Idle => Time.unscaledTime - lastTouch;
        /// <summary>Whether someone is playing with the scene now: touched within <see cref="idleSeconds"/> (a step
        /// that moves by itself hands it over to the pointer then).</summary>
        public bool TakenOver => Application.isPlaying && touchedOnce && Idle < idleSeconds;
        /// <summary>Whether the pointer is over the tour's panel, its timeline or any other picked UI part.</summary>
        public bool OverUi(Vector2 screen)
        {
            // (Every UI document's: the tour's and a game's own, its bar's buttons being theirs to press.)
            if (Time.unscaledTime - documentsAt > 1f || documents == null) { documents = FindObjectsByType<UIDocument>(FindObjectsSortMode.None); documentsAt = Time.unscaledTime; }
            foreach (var d in documents)
            {
                var r = d != null ? d.rootVisualElement : null;
                if (r?.panel == null) continue;
                var p = RuntimePanelUtils.ScreenToPanel(r.panel, new Vector2(screen.x, Screen.height - screen.y));
                var picked = r.panel.Pick(p);
                if (picked != null && picked.pickingMode == PickingMode.Position) return true;
            }
            return false;
        }
        static UIDocument[] documents; static float documentsAt = -10f;
        /// <summary>Back or on a step, by those passed over (none left that way: it stays).</summary>
        public void Step(int direction) { int to = Next(direction); if (to >= 0) Go(to); }

        /// <summary>The panel (for a game that lays its picture out round it).</summary>
        public VisualElement Panel => panel;
        /// <summary>The timeline.</summary>
        public VisualElement Timeline => timeline;

        VisualElement root, panel, bullets, timeline, buttons, markRow, track, trackFill;
        Button outreachButton; bool across; Label outreachLabel; VisualElement outreachBox; bool boxShown;
        readonly List<(VisualElement row, VisualElement dot)> bulletRows = new();
        Label count, title, code;
        Button tab;
        VisualElement holder, controls;
        // (The frames the panel and the timeline sit in: their padding keeps them clear of the scene's HUD.)
        VisualElement panelFrame, timelineFrame;
        bool shownOpen = true;

        // The panel open, or slid off by its edge of the screen with its tab left showing (eased by a transition on
        // the panel and tab together; how far is the panel's own size and the frame's margin).
        void ShowPanel()
        {
            if (panel == null || tab == null || holder == null) return;
            shownOpen = panelOpen;
            tab.tooltip = panelOpen ? "Hide the explanation" : "Show the explanation";
            int column = ScreenPlaces.Column(panelPlace), row = ScreenPlaces.Row(panelPlace);
            float across = panel.resolvedStyle.width, high = panel.resolvedStyle.height;
            if (float.IsNaN(across) || across <= 0f) across = panelWidth;
            if (float.IsNaN(high) || high <= 0f) high = 400f;
            float x = 0f, y = 0f;
            if (!panelOpen)
            {
                if (column == 0) x = -(across + 18f);
                else if (column == 2) x = across + 18f;
                else if (row == 2) y = high + 18f;
                else y = -(high + 18f);
            }
            holder.style.translate = new Translate(x, y);
        }
        Button back, play, on;
        readonly List<Button> marks = new();
        int entered = -1;
        float lastTouch = -1e6f; bool touchedOnce; Vector3 lastMouse;
        ScreenPlace builtOutreach;
        ScreenPlace builtPanel, builtTimeline; float builtWidth;

        static readonly Color Ink = new(0.94f, 0.94f, 0.93f), Muted = new(0.71f, 0.71f, 0.68f);
        // The theme's one colour (the Inspector's Accent): the tab's "i", the step shown, Outreach, the time cursor,
        // the bullets read; the steps done in a dark shade of it.
        Color Accent => accent;
        Color Done => new(accent.r * 0.3f, accent.g * 0.3f, accent.b * 0.3f, 0.85f);
        Color builtAccent;
        static readonly Color Back = new(0.063f, 0.071f, 0.094f, 0.9f), Edge = new(1f, 1f, 1f, 0.1f), Unlit = new(0.19f, 0.21f, 0.26f, 0.75f);
        static readonly Color Dark = new(0.106f, 0.078f, 0.024f);

        /// <summary>Goes to step <paramref name="step"/> (held within the tour).</summary>
        public void Go(int step)
        {
            at = Mathf.Clamp(step, 0, Shown.Count - 1);
            InStep = 0f; held = false; readFor = 0f; readUpTo = -1;
            entered = at;
            // (Behind Learn, the scene is the visitor's while the tour is hidden: set up only when it is shown.)
            if (Learning && Scene >= 0) Enter(Scene);
            Refresh();
        }

        bool hadBackground;

        protected virtual void OnDisable()
        {
            if (Application.isPlaying) Application.runInBackground = hadBackground;
            // (Behind Learn and shown: closed, so what it changed is given back.)
            if (Application.isPlaying && behindLearn && wasLearning) { wasLearning = false; LearnCloses(); }
            HudLearn.Unregister(this);
        }

        protected virtual void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;
            if (outreach && Application.isPlaying) playing = true;
            // A tour on a screen goes on while another window has the focus (Unity stops a game otherwise).
            if (Application.isPlaying) { hadBackground = Application.runInBackground; Application.runInBackground = true; }
            PreparePages();
            Build();
            shownStale = false;
            if (behindLearn) HudLearn.Register(this);
            wasLearning = Learning;
            Go(at);
            ShowTour();
        }

        static void Box(IStyle s, Color fill, float radius)
        {
            s.backgroundColor = fill;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = radius;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 1;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = Edge;
        }

        static void Pad(IStyle s, float v, float h) { s.paddingTop = s.paddingBottom = v; s.paddingLeft = s.paddingRight = h; }

        void Build()
        {
            root.Clear(); marks.Clear();
            builtPanel = panelPlace; builtAccent = accent; builtOutreach = outreachPlace; builtTimeline = timelinePlace; builtWidth = panelWidth;
            var screen = new VisualElement { pickingMode = PickingMode.Ignore };
            // The marks of the point being read, under the panel and the timeline.
            markLayer = new VisualElement { pickingMode = PickingMode.Ignore, name = "tour-marks" };
            markLayer.style.position = Position.Absolute; markLayer.style.left = 0; markLayer.style.right = 0; markLayer.style.top = 0; markLayer.style.bottom = 0;
            markLayer.generateVisualContent += DrawMarks;
            // (A game's own classes too: a HUD that shows and hides its parts by their display leaves it to the tour.)
            foreach (var c in ExtraClasses) markLayer.AddToClassList(c);
            markLabels.Clear();
            screen.style.position = Position.Absolute; screen.style.left = 0; screen.style.right = 0; screen.style.top = 0; screen.style.bottom = 0;
            root.Add(screen);

            // The step's panel: its number, its name, its points, its code.
            panel = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            panel.AddToClassList("hud-tour-panel");
            foreach (var c in ExtraClasses) panel.AddToClassList(c);
            panelFrame = ScreenPlaces.Frame(panelPlace, 18f);
            // (Clear of the timeline when both are along the same edge's side: the panel above or below it.)
            if (ScreenPlaces.Row(timelinePlace) == 2 && ScreenPlaces.Row(panelPlace) != 0) panelFrame.style.paddingBottom = 120f;
            if (ScreenPlaces.Row(timelinePlace) == 0 && ScreenPlaces.Row(panelPlace) != 2) panelFrame.style.paddingTop = 120f;
            var ps = panel.style;
            ps.width = panelWidth; ps.maxHeight = Length.Percent(100f); ps.flexShrink = 1;
            Box(ps, Back, 14f); Pad(ps, 14f, 18f);
            count = new Label(); count.style.fontSize = 14; count.style.letterSpacing = 2; count.style.color = Muted; count.style.unityFontStyleAndWeight = FontStyle.Bold;
            title = new Label(); title.style.fontSize = 30; title.style.unityFontStyleAndWeight = FontStyle.Bold; title.style.whiteSpace = WhiteSpace.Normal; title.style.color = Ink;
            title.style.marginTop = 2; title.style.marginBottom = 14;
            bullets = new VisualElement();
            code = new Label(); var cs = code.style;
            cs.fontSize = 15; cs.whiteSpace = WhiteSpace.Normal; cs.color = new Color(0.81f, 0.89f, 1f); Box(cs, new Color(0f, 0f, 0f, 0.45f), 8f); Pad(cs, 10f, 12f);
            cs.marginTop = 10; cs.marginBottom = 4;
            controls = new VisualElement();
            panel.Add(count); panel.Add(title); panel.Add(bullets); panel.Add(code); panel.Add(controls);
            // The panel with its tab, an "i" on its side toward the middle of the screen (under or over it when the
            // panel is in the middle column): a click folds the panel away, leaving the tab, and opens it again.
            int column = ScreenPlaces.Column(panelPlace), panelRow = ScreenPlaces.Row(panelPlace);
            bool beside = column != 1;
            holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.transitionProperty = new List<StylePropertyName> { new("translate") };
            holder.style.transitionDuration = new List<TimeValue> { new(0.35f, TimeUnit.Second) };
            holder.style.transitionTimingFunction = new List<EasingFunction> { new(EasingMode.EaseInOutCubic) };
            holder.style.flexDirection = beside ? (column == 2 ? FlexDirection.RowReverse : FlexDirection.Row) : (panelRow == 2 ? FlexDirection.ColumnReverse : FlexDirection.Column);
            holder.style.alignItems = beside ? Align.FlexStart : Align.Center;
            holder.style.maxHeight = Length.Percent(100f); holder.style.flexShrink = 1;
            tab = new Button(() => { panelOpen = !panelOpen; ShowPanel(); }) { focusable = false, text = "i" };
            foreach (var c in ExtraClasses) tab.AddToClassList(c);
            var tb = tab.style;
            tb.width = beside ? 30 : 56; tb.height = beside ? 56 : 30; tb.flexShrink = 0;
            tb.marginLeft = tb.marginRight = tb.marginTop = tb.marginBottom = 0; Pad(tb, 0f, 0f);
            tb.marginTop = beside ? 24 : 0;
            // (The panel's own colour and edge, its "i" in the accent: part of the panel, joined to it over its edge.)
            if (beside) { if (column == 0) tb.marginLeft = -1; else tb.marginRight = -1; }
            else { if (panelRow == 2) tb.marginBottom = -1; else tb.marginTop = -1; }
            tb.fontSize = 19; tb.unityFontStyleAndWeight = FontStyle.Bold; tb.unityTextAlign = TextAnchor.MiddleCenter; tb.color = Accent;
            tb.backgroundColor = Back;
            tb.borderLeftWidth = tb.borderRightWidth = tb.borderTopWidth = tb.borderBottomWidth = 1;
            tb.borderLeftColor = tb.borderRightColor = tb.borderTopColor = tb.borderBottomColor = Edge;
            if (beside) { if (column == 0) tb.borderLeftWidth = 0; else tb.borderRightWidth = 0; }
            else { if (panelRow == 2) tb.borderBottomWidth = 0; else tb.borderTopWidth = 0; }
            // (Rounded on its free side only, so it reads as a tab of the panel.)
            float round = 10f;
            tb.borderTopLeftRadius = (beside ? column == 2 : panelRow == 2) ? round : 0f;
            tb.borderBottomLeftRadius = (beside ? column == 2 : panelRow == 0) ? round : 0f;
            tb.borderTopRightRadius = (beside ? column == 0 : panelRow == 2) ? round : 0f;
            tb.borderBottomRightRadius = (beside ? column == 0 : panelRow == 0) ? round : 0f;
            holder.Add(panel); holder.Add(tab);
            // (Its user's to place, with its tab; a double click folds it to its tab.)
            HudMovable.Attach(panel, $"{HudMovable.Key}.{gameObject.scene.name}.{GetType().Name}.panel", holder, () => { panelOpen = false; ShowPanel(); }, true);
            panel.RegisterCallback<GeometryChangedEvent>(_ => { if (!panelOpen) ShowPanel(); });
            panelFrame.Add(holder);
            screen.Add(markLayer);
            screen.Add(panelFrame);
            ShowPanel();

            // The timeline: back, play, on, then a mark a step.
            timeline = new VisualElement();
            timeline.AddToClassList("hud-tour-timeline");
            foreach (var c in ExtraClasses) timeline.AddToClassList(c);
            timelineFrame = ScreenPlaces.Frame(timelinePlace, 18f);
            cleared.Clear();
            across = ScreenPlaces.Row(timelinePlace) != 1 || ScreenPlaces.Column(timelinePlace) == 1;
            var ts = timeline.style;
            ts.flexDirection = across ? FlexDirection.Row : FlexDirection.Column; ts.alignItems = Align.Center;
            ts.maxWidth = Length.Percent(100f); ts.flexShrink = 0;
            // (Easy to find: nearly opaque, an edge in the accent, room round its marks and under them for the cursor.)
            Box(ts, new Color(Back.r, Back.g, Back.b, 0.97f), 18f); Pad(ts, 16f, 18f); ts.paddingBottom = 30f;
            ts.borderLeftWidth = ts.borderRightWidth = ts.borderTopWidth = ts.borderBottomWidth = 2;
            ts.borderLeftColor = ts.borderRightColor = ts.borderTopColor = ts.borderBottomColor = new Color(accent.r, accent.g, accent.b, 0.55f);
            buttons = new VisualElement(); buttons.style.flexDirection = FlexDirection.Row; buttons.style.alignItems = Align.Center;
            back = Small("Back a step", () => Step(-1), (p, r) => { Bar(p, r, -0.3f); Arrow(p, r, 0.08f, -1f); });
            play = Small("Play", () => Playing = !Playing, (p, r) => { if (playing) { Bar(p, r, -0.18f); Bar(p, r, 0.18f); } else Arrow(p, r, 0.04f, 1f); });
            on = Small("On a step", () => Step(1), (p, r) => { Arrow(p, r, -0.08f, 1f); Bar(p, r, 0.3f); });
            buttons.Add(back); buttons.Add(play); buttons.Add(on);
            buttons.style.marginRight = across ? 8 : 0; buttons.style.marginBottom = across ? 0 : 8;
            buttons.style.display = OwnButtons ? DisplayStyle.Flex : DisplayStyle.None;
            // A grip to hold the timeline by (its steps are buttons): dragged, it moves; double clicked, it folds to a tab.
            var grip = new VisualElement { tooltip = "Drag to move the timeline; double click to fold it away" };
            var gs = grip.style; gs.width = across ? 16 : 40; gs.height = across ? 40 : 16; gs.flexShrink = 0; gs.marginRight = across ? 6 : 0; gs.marginBottom = across ? 0 : 6;
            grip.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var r = grip.contentRect; p.fillColor = Muted;
                for (int gx = 0; gx < 2; gx++) for (int gy = 0; gy < 3; gy++)
                {
                    var c = across ? new Vector2(r.center.x - 3f + gx * 6f, r.center.y - 8f + gy * 8f) : new Vector2(r.center.x - 8f + gy * 8f, r.center.y - 3f + gx * 6f);
                    p.BeginPath(); p.Arc(c, 1.8f, 0f, 360f); p.Fill();
                }
            };
            timeline.Add(grip);
            HudMovable.Attach(timeline, $"{HudMovable.Key}.{gameObject.scene.name}.{GetType().Name}.timeline", null, null, true);
            timeline.Add(buttons);
            var row = new VisualElement(); row.style.flexDirection = across ? FlexDirection.Row : FlexDirection.Column; row.style.flexWrap = Wrap.Wrap; row.style.justifyContent = Justify.Center;
            for (int i = 0; i < Shown.Count; i++)
            {
                int to = i;
                var b = new Button(() => Go(to)) { focusable = false, tooltip = Shown[i].Title, text = "" };
                var bs = b.style;
                bs.width = across ? 96 : 150; bs.height = across ? 62 : 40; bs.marginLeft = bs.marginRight = 5; bs.marginTop = bs.marginBottom = across ? 0 : 2;
                Pad(bs, 4f, 4f); bs.paddingBottom = 8;
                bs.borderLeftWidth = bs.borderRightWidth = bs.borderTopWidth = bs.borderBottomWidth = 0;
                bs.borderTopLeftRadius = bs.borderTopRightRadius = bs.borderBottomLeftRadius = bs.borderBottomRightRadius = 10;
                bs.alignItems = Align.Center; bs.justifyContent = Justify.Center; bs.flexDirection = across ? FlexDirection.Column : FlexDirection.Row;
                var n = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                n.style.fontSize = 19; n.style.unityFontStyleAndWeight = FontStyle.Bold; Pad(n.style, 0f, 0f); n.style.marginLeft = n.style.marginRight = across ? 0 : 6;
                var s = new Label(Shown[i].Short) { pickingMode = PickingMode.Ignore };
                s.style.fontSize = 12; s.style.whiteSpace = WhiteSpace.NoWrap; s.style.overflow = Overflow.Hidden; s.style.textOverflow = TextOverflow.Ellipsis; s.style.maxWidth = Length.Percent(100f); s.style.unityTextAlign = TextAnchor.MiddleCenter; Pad(s.style, 0f, 0f);
                b.Add(n); b.Add(s);
                row.Add(b); marks.Add(b);
            }
            timeline.Add(row);
            markRow = row;
            // Outreach on or off, from the game: its name and a box ticked when on, as a toolbar's switch reads (the
            // tour plays by itself and a visitor can take it); while a visitor has it, the seconds left by its name.
            outreachButton = new Button(() => { outreach = !outreach; touchedOnce = false; if (outreach) Playing = true; Refresh(); }) { focusable = false, text = "" };
            foreach (var c in ExtraClasses) outreachButton.AddToClassList(c);
            var ob = outreachButton.style;
            ob.height = 34; Pad(ob, 0f, 10f); ob.marginLeft = ob.marginRight = ob.marginTop = ob.marginBottom = 0;
            ob.flexDirection = FlexDirection.Row; ob.alignItems = Align.Center;
            ob.backgroundColor = Back;
            ob.borderLeftWidth = ob.borderRightWidth = ob.borderTopWidth = ob.borderBottomWidth = 1;
            ob.borderLeftColor = ob.borderRightColor = ob.borderTopColor = ob.borderBottomColor = Edge;
            ob.borderTopLeftRadius = ob.borderTopRightRadius = ob.borderBottomLeftRadius = ob.borderBottomRightRadius = 8;
            outreachLabel = new Label("Outreach") { pickingMode = PickingMode.Ignore };
            var ol = outreachLabel.style; ol.fontSize = 16; ol.color = Ink; ol.marginRight = 10; Pad(ol, 0f, 0f);
            outreachBox = new VisualElement { pickingMode = PickingMode.Ignore };
            var bx = outreachBox.style; bx.width = bx.height = 18; bx.flexShrink = 0;
            bx.borderTopLeftRadius = bx.borderTopRightRadius = bx.borderBottomLeftRadius = bx.borderBottomRightRadius = 3;
            bx.borderLeftWidth = bx.borderRightWidth = bx.borderTopWidth = bx.borderBottomWidth = 1.5f;
            bx.borderLeftColor = bx.borderRightColor = bx.borderTopColor = bx.borderBottomColor = new Color(1f, 1f, 1f, 0.55f);
            outreachBox.generateVisualContent += ctx =>
            {
                if (!outreach) return;
                // (The tick, in the box's own size.)
                var r = outreachBox.contentRect; var p = ctx.painter2D;
                p.strokeColor = Dark; p.lineWidth = 2.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + r.width * 0.22f, r.yMin + r.height * 0.52f));
                p.LineTo(new Vector2(r.xMin + r.width * 0.42f, r.yMin + r.height * 0.72f));
                p.LineTo(new Vector2(r.xMin + r.width * 0.78f, r.yMin + r.height * 0.30f));
                p.Stroke();
            };
            outreachButton.Add(outreachLabel); outreachButton.Add(outreachBox);
            outreachButton.tooltip = "Outreach: the tour plays by itself, round and round; anyone can take it over (it pauses for them), and it goes on by itself again when left alone. Click to switch it on or off";
            // The time cursor: along the marks' foot, through each step's mark as its time runs and on to the next.
            track = new VisualElement { pickingMode = PickingMode.Ignore };
            var ks = track.style;
            ks.position = Position.Absolute; ks.height = 6; ks.bottom = 11; ks.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            ks.borderTopLeftRadius = ks.borderTopRightRadius = ks.borderBottomLeftRadius = ks.borderBottomRightRadius = 3;
            trackFill = new VisualElement { pickingMode = PickingMode.Ignore };
            var fs = trackFill.style;
            fs.position = Position.Absolute; fs.left = 0; fs.top = 0; fs.bottom = 0; fs.backgroundColor = Accent;
            fs.borderTopLeftRadius = fs.borderTopRightRadius = fs.borderBottomLeftRadius = fs.borderBottomRightRadius = 3;
            var knob = new VisualElement { pickingMode = PickingMode.Ignore, name = "knob" };
            var kn = knob.style;
            kn.position = Position.Absolute; kn.width = kn.height = 16; kn.top = -5; kn.right = -8; kn.backgroundColor = Ink;
            kn.borderTopLeftRadius = kn.borderTopRightRadius = kn.borderBottomLeftRadius = kn.borderBottomRightRadius = 8;
            trackFill.Add(knob);
            track.Add(trackFill);
            // The cursor is held and dragged along the steps: back and on through their time (a step's movement
            // follows it: Tick is given the time the cursor says).
            var scrub = new VisualElement { name = "hud-tour-scrub", tooltip = "Drag: back and on through the steps' time" };
            var sc = scrub.style; sc.position = Position.Absolute; sc.left = 0; sc.right = 0; sc.top = -10; sc.bottom = -9;
            scrub.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                scrubbing = true; scrub.CapturePointer(e.pointerId); ScrubTo(e.position.x); e.StopPropagation();
            });
            scrub.RegisterCallback<PointerMoveEvent>(e => { if (scrubbing && scrub.HasPointerCapture(e.pointerId)) { ScrubTo(e.position.x); e.StopPropagation(); } });
            scrub.RegisterCallback<PointerUpEvent>(e => { if (!scrubbing) return; scrubbing = false; if (scrub.HasPointerCapture(e.pointerId)) scrub.ReleasePointer(e.pointerId); e.StopPropagation(); });
            scrub.RegisterCallback<PointerCaptureOutEvent>(_ => scrubbing = false);
            track.Add(scrub);
            timeline.Add(track);

            timelineFrame.Add(timeline);
            screen.Add(timelineFrame);
            // Outreach, a button of its own at its own place (bottom right by default): on, off, or a visitor's.
            var outreachFrame = ScreenPlaces.Frame(outreachPlace, 18f);
            if (ScreenPlaces.Row(outreachPlace) == ScreenPlaces.Row(timelinePlace) && ScreenPlaces.Row(outreachPlace) != 1)
            {
                // (Along the same edge as the timeline, which runs nearly from side to side: over or under it.)
                if (ScreenPlaces.Row(outreachPlace) == 2) outreachFrame.style.paddingBottom = 18f + 100f; else outreachFrame.style.paddingTop = 18f + 100f;
            }
            outreachFrame.Add(outreachButton);
            screen.Add(outreachFrame);
            BuildEdits(screen);
        }

        // The cursor put at a place across the timeline (the panel's x): the step whose mark is there, as far into its
        // time as the place is into the mark.
        void ScrubTo(float x)
        {
            if (marks.Count == 0) return;
            int to = marks.Count - 1;
            for (int i = 0; i < marks.Count; i++) { if (x < marks[i].worldBound.xMax || i == marks.Count - 1) { to = i; break; } }
            var m = marks[to].worldBound;
            float part = m.width > 0f ? Mathf.Clamp01((x - m.xMin) / m.width) : 0f;
            if (to != at)
            {
                at = to; entered = at; readFor = 0f; readUpTo = -1;
                if (Learning && Scene >= 0) Enter(Scene);
                Refresh();
            }
            SeekPart(part * 0.999f);
        }

        /// <summary>The step's time put at <paramref name="seconds"/> (held within the step), as the cursor does; the
        /// scene's view with it when the step follows it.</summary>
        public void Seek(float seconds) => SeekPart(Shown[at].Duration > 0f ? seconds / Shown[at].Duration : 0f);

        Button Small(string tip, Action click, Action<Painter2D, Rect> draw)
        {
            var b = new Button(click) { tooltip = tip, focusable = false, text = "" };
            var s = b.style;
            s.width = 40; s.height = 40; s.marginLeft = s.marginRight = 2; Pad(s, 0f, 0f);
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
            s.backgroundColor = Unlit;
            var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
            glyph.style.flexGrow = 1;
            glyph.generateVisualContent += ctx => { var p = ctx.painter2D; p.fillColor = Ink; draw(p, glyph.contentRect); };
            b.Add(glyph);
            return b;
        }

        static void Arrow(Painter2D p, Rect r, float at, float way)
        {
            float h = r.height, z = 0.24f * h; var c = r.center + new Vector2(at * h, 0f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(-way * z * 0.8f, -z)); p.LineTo(c + new Vector2(way * z, 0f)); p.LineTo(c + new Vector2(-way * z * 0.8f, z));
            p.ClosePath(); p.Fill();
        }

        static void Bar(Painter2D p, Rect r, float at)
        {
            float h = r.height, w = 0.05f * h, z = 0.24f * h; var c = r.center + new Vector2(at * h, 0f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(-w, -z)); p.LineTo(c + new Vector2(w, -z)); p.LineTo(c + new Vector2(w, z)); p.LineTo(c + new Vector2(-w, z));
            p.ClosePath(); p.Fill();
        }

        void Refresh()
        {
            if (root == null || title == null || Shown.Count == 0) return;
            var s = Shown[at];
            count.text = $"STEP {at + 1} OF {Shown.Count}";
            title.text = s.Title;
            bullets.Clear(); bulletRows.Clear();
            foreach (var line in s.Bullets)
            {
                var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.FlexStart; row.style.marginBottom = 10;
                // (The dot in a slot as tall as the text's first line, centred in it: its size changes, not its place.)
                var slot = new VisualElement { pickingMode = PickingMode.Ignore }; var ss = slot.style;
                ss.width = 22; ss.height = 26; ss.flexShrink = 0; ss.alignItems = Align.Center; ss.justifyContent = Justify.Center; ss.marginRight = 4;
                var dot = new VisualElement { pickingMode = PickingMode.Ignore }; var ds = dot.style;
                ds.width = ds.height = 9; ds.borderTopLeftRadius = ds.borderTopRightRadius = ds.borderBottomLeftRadius = ds.borderBottomRightRadius = 4.5f;
                ds.backgroundColor = Accent;
                slot.Add(dot);
                var text = new Label(line) { pickingMode = PickingMode.Ignore }; text.style.fontSize = 19; text.style.whiteSpace = WhiteSpace.Normal; text.style.flexShrink = 1; text.style.flexGrow = 1; text.style.color = Ink;
                text.style.marginTop = 0; text.style.paddingTop = 0;
                row.Add(slot); row.Add(text);
                // A click on a bullet: the step's time back (or on) to where that bullet is read (the scene's view
                // with it, when the step follows it).
                int which = bulletRows.Count;
                row.pickingMode = PickingMode.Position;
                row.RegisterCallback<PointerDownEvent>(e => { var p = PointStarts; if (which < p.Count) SeekPart(p[which] + 0.002f); e.StopPropagation(); });
                bullets.Add(row);
                row.style.transitionProperty = new List<StylePropertyName> { new("opacity") };
                row.style.transitionDuration = new List<TimeValue> { new(0.5f, TimeUnit.Second) };
                bulletRows.Add((row, dot));
            }
            controls.Clear();
            foreach (var t in s.Sliders)
            {
                var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center; row.style.marginTop = 10;
                var name = new Label(t.Name); name.style.fontSize = 16; name.style.color = Ink; name.style.width = 170; name.style.whiteSpace = WhiteSpace.Normal;
                var slider = new Slider(t.Min, t.Max) { value = Mathf.Clamp(t.Get(), t.Min, t.Max), focusable = false };
                slider.style.flexGrow = 1; slider.style.marginLeft = slider.style.marginRight = 6;
                var value = new Label(t.Show(slider.value)); value.style.fontSize = 16; value.style.color = Accent; value.style.unityFontStyleAndWeight = FontStyle.Bold;
                value.style.width = 64; value.style.unityTextAlign = TextAnchor.MiddleRight;
                var tried = t;
                slider.RegisterValueChangedCallback(e => { tried.Set(e.newValue); value.text = tried.Show(e.newValue); });
                row.Add(name); row.Add(slider); row.Add(value);
                controls.Add(row);
            }
            code.text = s.Code ?? "";
            code.style.display = string.IsNullOrEmpty(s.Code) ? DisplayStyle.None : DisplayStyle.Flex;
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                m.style.backgroundColor = i == at ? Accent : i < at ? Done : Unlit;
                m.style.color = i == at ? Dark : i < at ? Ink : Muted;
            }
            back?.SetEnabled(CanStepBack);
            play.tooltip = playing ? "Pause" : "Play";
            foreach (var c in play.Children()) c.MarkDirtyRepaint();
        }

        // Outreach: plays by itself until someone acts on the scene (a click, a drag, the wheel on the picture, not on
        // the panel or the bar, whose buttons are theirs to press), then is theirs; idle long enough, it plays by
        // itself again. Any act (a key, a button) counts as someone being there.
        void Outreach()
        {
            bool acted = false, onPicture = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            {
                // (Whether the window has the focus or not: the click that brings it forward is a visitor's first.)
                Vector3 mouse = Input.mousePosition;
                bool held = Input.GetMouseButton(0) || Input.GetMouseButton(1);
                bool moved = (mouse - lastMouse).sqrMagnitude > 4f;
                lastMouse = mouse;
                bool pointer = Input.mouseScrollDelta.sqrMagnitude > 0f || (held && moved) || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
                acted = pointer || (Application.isFocused && Input.anyKeyDown);
                onPicture = pointer && !OverUi(mouse);
            }
#endif
            if (acted) { lastTouch = Time.unscaledTime; touchedOnce = true; }
            if (outreach)
            {
                // (A visitor's: no longer going on by itself, its time still running, not paused.)
                if (onPicture && playing) { playing = false; Refresh(); }
                if (!playing && Idle >= idleSeconds) { touchedOnce = false; Playing = true; }
            }
            if (outreachButton != null)
            {
                string text = outreach && !playing ? $"Outreach  (yours, on by itself in {Mathf.CeilToInt(Mathf.Max(0f, idleSeconds - Idle))} s)" : "Outreach";
                if (outreachLabel.text != text) outreachLabel.text = text;
            }
        }

        void UpdateMarks()
        {
            if (markLayer == null) return;
            marking.Clear();
            if (Application.isPlaying) { if (Scene >= 0) Marks(Scene, OwnBullet, marking); AddEdits(marking); }
            markLayer.style.display = marking.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            // Labels: one a mark that has one, beside it (set here, not while drawing), none over another.
            int used = 0;
            placedLabels.Clear();
            foreach (var m in marking)
            {
                if (string.IsNullOrEmpty(m.Label)) continue;
                if (used == markLabels.Count)
                {
                    var l = new Label { pickingMode = PickingMode.Ignore };
                    var ls = l.style; ls.position = Position.Absolute; ls.fontSize = 15; ls.unityFontStyleAndWeight = FontStyle.Bold; ls.color = Dark;
                    ls.backgroundColor = Accent; Pad(ls, 2f, 7f);
                    ls.borderTopLeftRadius = ls.borderTopRightRadius = ls.borderBottomLeftRadius = ls.borderBottomRightRadius = 5;
                    markLayer.Add(l); markLabels.Add(l);
                }
                var label = markLabels[used++];
                label.text = m.Label; label.style.display = DisplayStyle.Flex;
                var size = markLayer.layout.size;
                var box = label.MeasureTextSize(m.Label, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined) + new Vector2(16f, 6f);
                var at2 = LabelPlace(m, box, size);
                placedLabels.Add(new Rect(at2, box));
                label.style.left = at2.x; label.style.top = at2.y;
            }
            for (int i = used; i < markLabels.Count; i++) markLabels[i].style.display = DisplayStyle.None;
            if (marking.Count > 0) markLayer.MarkDirtyRepaint();
        }


        readonly List<Rect> placedLabels = new();

        /// <summary>Where a mark's label goes: beside the mark, at the first of a few places that no UI covers (the
        /// tour's panel, its timeline, a game's bar: any picked part of any UI document) nor another mark's label,
        /// on the screen (a ring larger than the screen: round its edge where it crosses the screen, or inside it).</summary>
        Vector2 LabelPlace(TourMark m, Vector2 box, Vector2 size)
        {
            var places = new List<Vector2>(16);
            if (m.Shape == TourMarkShape.Circle)
            {
                float r = m.Radius * 0.75f;
                places.Add(m.A + new Vector2(r + 6f, -r - 22f));        // above right (the first choice)
                places.Add(m.A + new Vector2(r + 6f, r));                // below right
                places.Add(m.A + new Vector2(-r - 6f - box.x, -r - 22f)); // above left
                places.Add(m.A + new Vector2(-r - 6f - box.x, r));       // below left
                // (Then round its edge, a twelfth of a turn apart, and inside it near its middle.)
                for (int i = 0; i < 12; i++)
                {
                    float a = (i * 30f - 60f) * Mathf.Deg2Rad;
                    var edge = m.A + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (m.Radius + 8f);
                    places.Add(edge - new Vector2(Mathf.Cos(a) < 0f ? box.x : 0f, Mathf.Sin(a) < 0f ? box.y : 0f));
                }
                places.Add(m.A + new Vector2(-box.x * 0.5f, -m.Radius * 0.5f));
                places.Add(m.A + new Vector2(-box.x * 0.5f, m.Radius * 0.5f - box.y));
            }
            else if (m.Shape == TourMarkShape.Box)
            {
                var min = Vector2.Min(m.A, m.B); var max = Vector2.Max(m.A, m.B);
                places.Add(new Vector2(max.x + 6f, min.y - 4f));          // by the top right corner
                places.Add(new Vector2(max.x - box.x - 6f, min.y + 6f));  // inside, top right
                places.Add(new Vector2(min.x + 6f, min.y + 6f));          // inside, top left
                places.Add(new Vector2(min.x + 6f, max.y - box.y - 6f));  // inside, bottom left
                places.Add(new Vector2(max.x - box.x - 6f, max.y - box.y - 6f));
            }
            else
            {
                var p = m.Shape == TourMarkShape.Path && m.Points != null && m.Points.Length > 0 ? m.Points[m.Points.Length * 3 / 10] : m.A;
                places.Add(p + new Vector2(m.Shape == TourMarkShape.Path ? 8f : 6f, m.Shape == TourMarkShape.Path ? -24f : -30f));
                places.Add(p + new Vector2(6f, 8f));
                places.Add(p + new Vector2(-box.x - 6f, -30f));
                if (m.Shape != TourMarkShape.Path) { places.Add(m.B + new Vector2(6f, -30f)); places.Add(m.B + new Vector2(-box.x - 6f, 8f)); }
            }
            Vector2 Keep(Vector2 a) => size.x > 0f ? new Vector2(Mathf.Clamp(a.x, 6f, Mathf.Max(6f, size.x - box.x - 6f)), Mathf.Clamp(a.y, 6f, Mathf.Max(6f, size.y - box.y - 6f))) : a;
            // (The layer fills the screen: one scale takes its points to the screen's pixels, y up.)
            float k = size.x > 0f ? Screen.width / size.x : 1f;
            bool Free(Vector2 a)
            {
                var mine = new Rect(a, box);
                foreach (var other in placedLabels) if (other.Overlaps(mine)) return false;
                // (Wholly on the screen: a place Keep had to pull in is not beside the mark any more.)
                if (size.x > 0f && (a.x < 6f - 0.5f || a.y < 6f - 0.5f || a.x + box.x > size.x - 6f + 0.5f || a.y + box.y > size.y - 6f + 0.5f)) return false;
                for (int i = 0; i < 9; i++)
                {
                    var q = a + new Vector2(box.x * (i % 3) * 0.5f, box.y * (i / 3) * 0.5f);
                    if (OverUi(new Vector2(q.x * k, Screen.height - q.y * k))) return false;
                }
                return true;
            }
            foreach (var p in places) if (Free(p)) return p;
            foreach (var p in places) { var a = Keep(p); if (Free(a)) return a; }
            return Keep(places[0]);
        }

        void DrawMarks(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            foreach (var m in marking)
            {
                var pts = new List<Vector2>();
                switch (m.Shape)
                {
                    case TourMarkShape.Circle:
                        for (int i = 0; i <= 72; i++) { float a = i / 72f * Mathf.PI * 2f; pts.Add(m.A + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * m.Radius); }
                        break;
                    case TourMarkShape.Box:
                        pts.Add(m.A); pts.Add(new Vector2(m.B.x, m.A.y)); pts.Add(m.B); pts.Add(new Vector2(m.A.x, m.B.y)); pts.Add(m.A);
                        break;
                    case TourMarkShape.Line: case TourMarkShape.Arrow:
                        for (int i = 0; i <= 24; i++) pts.Add(Vector2.Lerp(m.A, m.B, i / 24f));
                        break;
                    case TourMarkShape.Path:
                        if (m.Points != null) pts.AddRange(m.Points);
                        break;
                }
                Stroke(p, pts, m.Dashed, accent);
                if (m.Shape == TourMarkShape.Arrow)
                {
                    var dir = (m.B - m.A).normalized; var side = new Vector2(-dir.y, dir.x);
                    p.fillColor = new Color(0f, 0f, 0f, 0.55f);
                    p.BeginPath(); p.MoveTo(m.B + dir * 2f); p.LineTo(m.B - dir * 20f + side * 11f); p.LineTo(m.B - dir * 20f - side * 11f); p.ClosePath(); p.Fill();
                    p.fillColor = accent;
                    p.BeginPath(); p.MoveTo(m.B); p.LineTo(m.B - dir * 17f + side * 9f); p.LineTo(m.B - dir * 17f - side * 9f); p.ClosePath(); p.Fill();
                }
            }
        }

        // A dark edge first, then the mark: it shows on bright and dark ground alike. Dashes of 9 points, gaps of 6.
        static void Stroke(Painter2D p, List<Vector2> pts, bool dashed, Color colour)
        {
            if (pts.Count < 2) return;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.strokeColor = new Color(0f, 0f, 0f, 0.55f); p.lineWidth = 4.8f; Path(p, pts, dashed);
            p.strokeColor = colour; p.lineWidth = 2.4f; Path(p, pts, dashed);
        }

        static void Path(Painter2D p, List<Vector2> pts, bool dashed)
        {
            if (!dashed) { p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]); p.Stroke(); return; }
            float run = 0f; bool on = true; p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++)
            {
                // (A long segment is cut into dashes along its length.)
                var a = pts[i - 1]; var b = pts[i]; float len = (b - a).magnitude, done = 0f;
                while (len - done > 0.01f)
                {
                    float left = (on ? 9f : 6f) - run, take = Mathf.Min(left, len - done);
                    done += take; run += take;
                    var q = Vector2.Lerp(a, b, done / len);
                    if (on) p.LineTo(q); else p.MoveTo(q);
                    if (run >= (on ? 9f : 6f) - 0.01f) { run = 0f; on = !on; }
                }
            }
            p.Stroke();
        }

        // ---- Clear of the scene's HUD ------------------------------------------------------------------------------

        // The panel and the timeline keep clear of what the scene's HUD keeps shown while the tour is (its parts marked
        // KeepClass: a wave's strip along the foot; the player bar with its axes) and of each other: the timeline stands
        // beside what is along its edge where it would reach; the panel starts under what is above it across its
        // column (the timeline, the bar) and ends over what is below (the strip), scrolling when that leaves it short.
        // Looked at a few times a second; a padding set only when it moved.
        readonly Dictionary<(VisualElement, int), float> cleared = new();
        readonly List<Rect> kept = new();
        float clearedAt = -10f;
        const float ClearMargin = 18f, ClearGap = 10f;

        void KeepClear()
        {
            if (panelFrame?.panel == null || timelineFrame?.panel == null || Time.unscaledTime - clearedAt < 0.2f) return;
            clearedAt = Time.unscaledTime;
            var screen = panelFrame.worldBound;   // (the frames fill the screen)
            if (float.IsNaN(screen.width) || screen.width <= 0f || screen.height <= 0f) return;
            Kept(screen);
            // The timeline, along the top or the foot: beside what stands on that edge where it would reach (no
            // narrower than a third of the screen: what reaches further is covered rather).
            float left = ClearMargin, right = ClearMargin;
            int row = ScreenPlaces.Row(timelinePlace);
            float high = timeline != null ? timeline.layout.height : 0f;
            if (row != 1 && !float.IsNaN(high) && high > 0f)
            {
                float y0 = row == 0 ? screen.yMin + ClearMargin : screen.yMax - ClearMargin - high, y1 = y0 + high;
                foreach (var r in kept)
                {
                    if (r.yMax < y0 || r.yMin > y1) continue;
                    if (r.center.x >= screen.center.x) right = Mathf.Max(right, screen.xMax - r.xMin + ClearGap);
                    else left = Mathf.Max(left, r.xMax - screen.xMin + ClearGap);
                }
                if (screen.width - left - right < screen.width / 3f) left = right = ClearMargin;
            }
            PadFrame(timelineFrame, 0, left); PadFrame(timelineFrame, 1, right);
            // The panel: under what is above it across its column, over what is below (at least a third of the
            // screen's height left to it: past that, it goes over what is below).
            float top = ClearMargin, bottom = ClearMargin;
            float wide = holder != null ? holder.layout.width : 0f;
            if (float.IsNaN(wide) || wide <= 0f) wide = panelWidth + 30f;
            int column = ScreenPlaces.Column(panelPlace);
            float x0 = column == 0 ? screen.xMin + ClearMargin : column == 2 ? screen.xMax - ClearMargin - wide : screen.center.x - wide * 0.5f, x1 = x0 + wide;
            if (timeline != null && timeline.panel != null) kept.Add(timeline.worldBound);
            foreach (var r in kept)
            {
                if (r.xMax < x0 || r.xMin > x1 || r.width <= 0f) continue;
                if (r.center.y < screen.center.y) top = Mathf.Max(top, r.yMax - screen.yMin + ClearGap);
                else bottom = Mathf.Max(bottom, screen.yMax - r.yMin + ClearGap);
            }
            float least = screen.height / 3f;
            if (screen.height - top - bottom < least) bottom = Mathf.Max(ClearMargin, screen.height - top - least);
            PadFrame(panelFrame, 2, top); PadFrame(panelFrame, 3, bottom);
        }

        void PadFrame(VisualElement frame, int side, float value)
        {
            if (cleared.TryGetValue((frame, side), out float was) && Mathf.Abs(was - value) < 0.5f) return;
            cleared[(frame, side)] = value;
            var s = frame.style;
            if (side == 0) s.paddingLeft = value; else if (side == 1) s.paddingRight = value; else if (side == 2) s.paddingTop = value; else s.paddingBottom = value;
        }

        // What the other UI documents keep shown, in the tour's coordinates: their KeepClass parts and the player bar
        // (with what hangs under it, its axes), shown, and smaller than half the screen (not a frame round everything).
        void Kept(Rect screen)
        {
            kept.Clear();
            var mine = GetComponent<UIDocument>();
            if (Time.unscaledTime - documentsAt > 1f || documents == null) { documents = FindObjectsByType<UIDocument>(FindObjectsSortMode.None); documentsAt = Time.unscaledTime; }
            foreach (var d in documents)
            {
                var r = d != null && d != mine ? d.rootVisualElement : null;
                if (r?.panel == null) continue;
                foreach (string c in new[] { HudPlayerBar.KeepClass, HudPlayerBar.BarClass })
                {
                    r.Query(className: c).ForEach(e =>
                    {
                        var part = c == HudPlayerBar.BarClass && e.parent != null && e.parent != r ? e.parent : e;
                        if (!ShownNow(part)) return;
                        var b = Ours(part.worldBound, r);
                        if (float.IsNaN(b.width) || b.width <= 0f || b.height <= 0f || b.width * b.height > 0.5f * screen.width * screen.height) return;
                        kept.Add(b);
                    });
                }
            }
        }

        static bool ShownNow(VisualElement e)
        {
            for (var x = e; x != null; x = x.parent)
            {
                var s = x.resolvedStyle;
                if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity < 0.05f) return false;
            }
            return true;
        }

        // A rect of another document's panel in the tour's (the same panel: as it is; another: through the screen).
        Rect Ours(Rect r, VisualElement theirs)
        {
            if (theirs.panel == panelFrame.panel || float.IsNaN(r.width)) return r;
            float k = Screen.width / Mathf.Max(1f, theirs.panel.visualTree.worldBound.width);
            var a = RuntimePanelUtils.ScreenToPanel(panelFrame.panel, r.min * k);
            var b = RuntimePanelUtils.ScreenToPanel(panelFrame.panel, r.max * k);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        protected virtual void Update()
        {
            if (root == null) return;
            if (PagesChanged()) { at = Mathf.Clamp(at, 0, Shown.Count - 1); entered = at; Build(); Refresh(); }
            if (builtPanel != panelPlace || builtAccent != accent || builtOutreach != outreachPlace || builtTimeline != timelinePlace || !Mathf.Approximately(builtWidth, panelWidth)) { Build(); Refresh(); }
            if (entered != at) Go(at);   // (changed in the Inspector)
            // Shown or hidden now (the bar's Learn button, Outreach switched on): opened at its step, or closed.
            bool shownNow = Learning;
            if (shownNow != wasLearning) { wasLearning = shownNow; if (Application.isPlaying) { if (shownNow) LearnOpens(); else LearnCloses(); } }
            if ((root.style.display == DisplayStyle.None) == shownNow) ShowTour();
            // (Hidden behind Learn, the scene is the visitor's: no steps, no keys, no Tick moving its camera.)
            if (!shownNow) return;
            if (panel != null && shownOpen != panelOpen) ShowPanel();   // (the same)
            if (Application.isPlaying)
            {
                if (!Held) { float dt = Time.unscaledDeltaTime; InStep += dt; readFor += dt; TourTime += dt; }
                Outreach();
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Application.isFocused && !Typing)
                {
                    if (Input.GetKeyDown(KeyCode.RightArrow)) Step(1);
                    if (Input.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
                }
#endif
                // (With the scene's view, a step that names one; on its own time, one that does not.)
                FollowClock();
                if (!Follows && playing && InStep >= Shown[at].Duration)
                {
                    if (Next(1) >= 0) Step(1); else if (outreach || GoesRound) Go(0); else Playing = false;
                }
                KeepClear();
            }
            if (Application.isPlaying) Moves();
            if (Scene >= 0) Tick(Scene, InStep);
            UpdateMarks();
            UpdateEdits();
            // The bullets with the time: while the tour plays, each in its share of the step's time, the one being read
            // lit with a larger dot, those to come faint; still (paused, a visitor's), all of them as they are.
            if (bulletRows.Count > 0)
            {
                // (Always in Play, by itself or the visitor's: the point being read leads, and its marks show.)
                bool reading = Application.isPlaying;
                int now = reading ? Mathf.Min(bulletRows.Count - 1, CurrentBullet) : -1;
                // (Going with a scene's view, a point read stays lit while the view plays again from its start.)
                bool follows = reading && Follows;
                if (follows && now > readUpTo) readUpTo = now;
                int lit = follows ? Mathf.Max(now, readUpTo) : now;
                for (int i = 0; i < bulletRows.Count; i++)
                {
                    var (row, dot) = bulletRows[i];
                    float o = !reading ? 1f : i <= lit ? 1f : 0.3f;
                    if (!Mathf.Approximately(row.resolvedStyle.opacity, o)) row.style.opacity = o;
                    // (The dot: grey to come, the accent read, pulsing gently while it is read; in its slot, in place.)
                    var colour = !reading || i <= lit ? Accent : new Color(Muted.r, Muted.g, Muted.b, 0.55f);
                    if (dot.resolvedStyle.backgroundColor != colour) dot.style.backgroundColor = colour;
                    float pulse = reading && i == now ? 1.25f + 0.12f * Mathf.Sin(Time.unscaledTime * 3f) : 1f;
                    dot.style.scale = new Scale(Vector2.one * pulse);
                }
            }
            // The time cursor: from the first mark's start to the last mark's end, through the shown step's mark as
            // far as its time has run (all of it once it is past, while the tour stands on it).
            if (track != null && markRow != null && at < marks.Count)
            {
                var first = marks[0].layout; var last = marks[marks.Count - 1].layout; var m = marks[at].layout; var rowAt = markRow.layout;
                bool shown = across && !float.IsNaN(m.width) && m.width > 0f;
                track.style.visibility = shown ? Visibility.Visible : Visibility.Hidden;
                if (shown)
                {
                    float x0 = rowAt.x + first.x, x1 = rowAt.x + last.xMax;
                    float run = Application.isPlaying ? Mathf.Clamp01(InStep / Shown[at].Duration) : 0f;
                    float cursor = rowAt.x + m.x + m.width * run;
                    track.style.left = x0; track.style.width = Mathf.Max(0f, x1 - x0);
                    trackFill.style.width = Mathf.Max(0f, cursor - x0);
                }
            }
            if (outreachButton != null)
            {
                // (The box filled with the accent and ticked when on, empty when off.)
                if (boxShown != outreach || outreachBox.resolvedStyle.backgroundColor != (outreach ? Accent : Color.clear))
                {
                    boxShown = outreach;
                    outreachBox.style.backgroundColor = outreach ? Accent : Color.clear;
                    outreachBox.MarkDirtyRepaint();
                }
            }
        }
    }
}
