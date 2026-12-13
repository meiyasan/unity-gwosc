// Generated from Forge Toolkit 0.7.0 (Runtime/Hud/HudPlayerBar.cs): do not edit.
// This plugin's own copy, so it needs no toolkit. Change the toolkit's file, then decouple again.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// A game that can do more with its time than Unity's time scale does: pause on its own clock, and step
    /// back as well as forward. A component of the scene that has it is what the bar's buttons drive.
    /// </summary>
    public interface IHudTransport
    {
        bool Playing { get; set; }
        /// <summary>Whether a step back can be taken (no: the button is greyed).</summary>
        bool CanStepBack { get; }
        /// <summary>One step on (1) or back (-1), as large as the game finds useful to look at.</summary>
        void Step(int direction);
        /// <summary>What a step back (-1) or on (1) does, as the bar's button says it ("The view before"); null: a
        /// step of the game's time ("Step back", "Step on"). A game whose steps go from scene to scene says so here,
        /// its own player keeping the steps of its time.</summary>
        string StepTip(int direction) => null;
        /// <summary>Whether the game waits for a step on now (a part of it over, held for the player): the bar's step on
        /// is drawn in <see cref="HudBar.Call"/> while it does.</summary>
        bool Beckons => false;
    }

    /// <summary>
    /// A HUD that leaves its camera where it is and asks the bar to slide the picture aside for its side panels:
    /// the main camera's picture is shifted (its projection, not its place) so the scene is in the middle of what
    /// the panels leave free, and comes back to the middle of the view as they go. Clicks follow the shift
    /// (Camera.ScreenPointToRay takes the projection as it is). A HUD that lays its view out round the panels
    /// itself (with <see cref="HudPlayerBar.Aside"/> or <see cref="HudPlayerBar.In"/>) does not take this.
    /// </summary>
    public interface IHudShiftedView { }

    /// <summary>A game whose view can be put back where it is best seen from: the bar's camera button.</summary>
    public interface IHudView
    {
        void BestView();
    }

    /// <summary>
    /// A game's player bar over its picture (from Sim Weaver): step back, play or pause, step on, and show or hide the
    /// HUD. In Play a game's panels are hidden unless <see cref="showHud"/> is ticked: the picture first, the controls when
    /// asked for (the bar's last button). Ticked, the panels come in a moment after the picture is seen. A menu
    /// of the game (a title, its rules) is always shown: Play on it leads to the game as before.
    /// Time is the game's own where the scene has an <see cref="IHudTransport"/>, Unity's time scale where it
    /// has none: pause is scale 0, a step on is one frame at the scale it had, and a step back is not offered.
    /// A scene with a HUD and no bar is given one in Play, with the HUD hidden.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    [AddComponentMenu("Forge Toolkit/HUD Player Bar")]
    public class HudPlayerBar : MonoBehaviour
    {
        [Tooltip("The game's panels are shown when Play starts (off: the picture alone, with the bar; its last button shows them).")]
        public bool showHud;
        [Tooltip("The bar itself is shown: back, play or pause, forward, HUD.")]
        public bool showBar = true;
        [Tooltip("The camera's place and facing written under the bar (for setting a shot, or telling someone where to look from).")]
        public bool showPosition;
        [Tooltip("Small axes under the bar, turned as the camera looks at the world (x red, y green, z blue, w purple in a 4D scene), and whether the scene is 2D, 3D or 4D: which way one is looking.")]
        public bool showAxes = true;
        [Tooltip("The Learn button (an open book), where the scene has a tour or a lesson: how it was built, step by step.")]
        public bool showLearn = true;
        [Tooltip("Where the bar sits, with the axes and the camera's place under it (over it at the foot of the screen).")]
        public ScreenPlace place = ScreenPlace.TopRight;
        [Tooltip("How long after Play starts the panels come in, in seconds (with Show Hud ticked).")] [Range(0f, 5f)] public float delay = 0.8f;
        [Tooltip("How long the panels take to come and go, in seconds.")] [Range(0f, 2f)] public float fade = 0.4f;

        /// <summary>Whether the panels are shown now (the bar's button; a script may set it).</summary>
        public bool HudShown { get; set; }
        /// <summary>
        /// Whether a game's panels are to be shown now: the bar's HUD button says so, or a menu is up, or there
        /// is no bar. For a HUD that lays its scene out round its panels (the camera's place) to know when they go.
        /// </summary>
        public static bool PanelsShown => current == null || !Application.isPlaying || current.menu || current.HudShown;
        /// <summary>Whether the game runs (the bar's button; a script may set it).</summary>
        public bool Playing
        {
            get => transport != null ? transport.Playing : !paused;
            set
            {
                if (transport != null) { transport.Playing = value; return; }
                if (value == !paused) return;
                if (!value) { scaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f; Time.timeScale = 0f; paused = true; }
                else { Time.timeScale = scaleBefore; paused = false; }
            }
        }
        /// <summary>Whether a step back can be taken here.</summary>
        public bool CanStepBack => transport != null && transport.CanStepBack;

        IHudTransport transport;
        bool paused; float scaleBefore = 1f; int stepFrame = -1;
        /// <summary>The bar's own document, once made (null before).</summary>
        public UIDocument Document => bar;
        UIDocument bar; HudBar strip; Button best, learn; bool hudBeforeLearn; readonly HashSet<VisualElement> menusHidden = new(), hudsHidden = new();
        /// <summary>The classes of a HUD's controls, hidden while the scene's tour or lesson is shown.</summary>
        public static readonly string[] LearnHides = { "side", "topbar", "controls", "view-tools" }; Label position; IHudView view; VisualElement axes, dock; ScreenPlace docked; readonly Label[] axisNames = new Label[4]; Label dimensions; IHudSpace space; readonly List<MonoBehaviour> spaces = new(), turners = new(); readonly Vector3[] axisAt = new Vector3[4]; int axisCount; Vector4 axesDrawnFor;
        float shown, since, aside; double nextLook; bool menu;
        static HudPlayerBar current;

        /// <summary>
        /// How far a scene stands aside for its panels, 0 to 1: 1 with the panels shown (or no bar), 0 with them
        /// hidden, easing between. A HUD that sets its view off the middle to clear a side panel multiplies that
        /// offset by this, so the scene is in the middle when the panels are away.
        /// </summary>
        public static float Aside => current != null && Application.isPlaying ? Mathf.SmoothStep(0f, 1f, current.aside) : 1f;
        /// <summary>Whether the bar brings the panels in and takes them out (Play, with a bar): a HUD then leaves its
        /// panels' display alone, or they would go at once instead of sliding.</summary>
        public static bool Slides => current != null && Application.isPlaying;
        /// <summary>How far a HUD's panels are in, 0 to 1, for laying its view out round them: <see cref="Aside"/>
        /// where the bar slides them, else all or nothing by the HUD's own <paramref name="hidden"/>.</summary>
        public static float In(bool hidden) => Slides ? Aside : hidden ? 0f : 1f;
        /// <summary>Whether the panels are coming or going now (this frame or the last): a HUD that lays its view
        /// out round them places it again each frame while this holds.</summary>
        public static bool Easing => Slides && current.easedAt >= Time.frameCount - 1;
        int easedAt = -10;
        readonly List<UIDocument> huds = new();
        readonly Dictionary<VisualElement, float> applied = new();

        /// <summary>One step on, or back where the game can (it is paused first).</summary>
        public void Step(int direction)
        {
            if (direction < 0 && !CanStepBack) return;
            Playing = false;
            if (transport != null) { transport.Step(direction); return; }
            // One frame at the scale it had, then still again.
            Time.timeScale = scaleBefore; stepFrame = Time.frameCount;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

        /// <summary>The bar given to a scene that has a HUD (an <see cref="IHudScene"/>) and no bar: this class, or a
        /// game's own kind of it.</summary>
        public static Type AutoBar = typeof(HudPlayerBar);

        // A scene with a HUD and no bar gets one, the HUD hidden.
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            if (FindFirstObjectByType<HudPlayerBar>() != null) return;
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (m is IHudScene) { m.gameObject.AddComponent(AutoBar != null && typeof(HudPlayerBar).IsAssignableFrom(AutoBar) ? AutoBar : typeof(HudPlayerBar)); return; }
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            HudShown = showHud; shown = 0f; aside = 0f; since = 0f; nextLook = 0; current = this;
        }

        void OnDisable()
        {
            if (!Application.isPlaying) return;
            if (current == this) current = null;
            if (paused) { Time.timeScale = scaleBefore; paused = false; }
            foreach (var pair in slid) if (pair.Key != null) pair.Key.style.translate = StyleKeyword.Null;
            foreach (var pair in pushed) if (pair.Key != null) pair.Key.style.translate = own.TryGetValue(pair.Key, out var mine) ? mine.Item1 : new StyleTranslate(StyleKeyword.Null);
            own.Clear();
            pushed.Clear();
            slid.Clear();
            foreach (var pair in applied) if (pair.Key != null) { pair.Key.style.opacity = StyleKeyword.Null; pair.Key.style.display = StyleKeyword.Null; }
            applied.Clear();
            if (bar != null) Destroy(bar.gameObject);
            bar = null; strip = null;
            if (shifted != null) shifted.ResetProjectionMatrix();
            shifted = null;
        }

        // The picture slid aside for the side panels, for a HUD that asks for it (IHudShiftedView): after every
        // script has placed the camera and set its lens for the frame.
        Camera shifted; bool shiftsView;
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var cam = Camera.main;
            if (shifted != null && shifted != cam) { shifted.ResetProjectionMatrix(); shifted = null; }
            if (cam == null) return;
            float by = shiftsView ? FreeMiddle() : 0f;
            if (Mathf.Abs(by) < 1e-5f)
            {
                if (shifted == cam) { cam.ResetProjectionMatrix(); shifted = null; }
                return;
            }
            // (Each frame from the lens as the camera has it: a HUD may change its field of view or its size.)
            cam.ResetProjectionMatrix();
            var p = cam.projectionMatrix;
            // (A camera not yet drawn can give the identity: shifted and set, it would stay, and draw nothing.)
            if (p.isIdentity || float.IsNaN(p.m00)) return;
            p.SetRow(0, p.GetRow(0) + by * p.GetRow(3));
            cam.projectionMatrix = p;
            shifted = cam;
        }

        /// <summary>Where the middle of the room left by the side panels is now, from the middle of the view, in the
        /// view's half-widths (as the projection takes it): 0 with no side panel or with the panels away.</summary>
        float FreeMiddle()
        {
            float aside = Aside, middle = 0f; bool any = false;
            foreach (var hud in huds)
            {
                var root = hud != null ? hud.rootVisualElement : null;
                if (root == null) continue;
                var box = root.worldBound;
                if (box.width <= 0f || box.height <= 0f) continue;
                float inL = box.xMin, inR = box.xMax, keptL = box.xMin, keptR = box.xMax;
                var parts = root.Query(className: PanelClass).ToList();
                var tools = root.Q(ToolsName); if (tools != null) parts.Add(tools);
                foreach (var e in parts)
                {
                    if (e.ClassListContains(MenuClass) || e.resolvedStyle.display == DisplayStyle.None) continue;
                    var at = e.worldBound;
                    if (pushed.TryGetValue(e, out var by) && !float.IsNaN(by.x)) at.position -= by;
                    if (float.IsNaN(at.x) || at.width <= 0f) continue;
                    // (A side panel: narrow and standing along a side; the view tools by the panel they go with.)
                    bool side = e == tools || at.width < 0.4f * box.width && at.height > 0.4f * box.height;
                    if (!side) continue;
                    bool kept = e.ClassListContains(KeepClass);
                    // (The view tools stay, at the view's edge once the panel they stand by is away.)
                    if (e == tools && at.center.x < box.center.x) { inL = Mathf.Max(inL, at.xMax); keptL = Mathf.Max(keptL, ToolsBesidePanel(root, tools) ? box.xMin + ToolsMargin + at.width : at.xMax); }
                    else if (e == tools) { inR = Mathf.Min(inR, at.xMin); keptR = Mathf.Min(keptR, ToolsBesidePanel(root, tools) ? box.xMax - ToolsMargin - at.width : at.xMin); }
                    else if (at.center.x < box.center.x) { inL = Mathf.Max(inL, at.xMax); if (kept) keptL = Mathf.Max(keptL, at.xMax); }
                    else { inR = Mathf.Min(inR, at.xMin); if (kept) keptR = Mathf.Min(keptR, at.xMin); }
                    any = true;
                }
                if (!any) continue;
                float l = Mathf.Lerp(keptL, inL, aside), r = Mathf.Lerp(keptR, inR, aside);
                middle = ((l + r) * 0.5f - box.center.x) / (box.width * 0.5f);
                break;
            }
            return middle;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // (The frame after the press is the one that ran at the scale: still again from the next.)
            if (stepFrame >= 0 && Time.frameCount > stepFrame) { stepFrame = -1; if (paused) Time.timeScale = 0f; }
            since += Time.unscaledDeltaTime;
            if (Time.unscaledTimeAsDouble >= nextLook) { nextLook = Time.unscaledTimeAsDouble + 0.25; Look(); }
            // The panels: in after the delay when asked for at the start, at once when asked for by the button; a
            // menu of the game is not a panel to hide.
            bool want = menu || (HudShown && (since >= delay || !showHud));
            float step = fade <= 0f ? 1f : Time.unscaledDeltaTime / fade;
            // One after the other, never together: shown, the scene and the kept strip first go aside, then the
            // panels fade in where they have room; hidden, the panels first fade out, then the scene comes to the
            // middle. (Both at once put the strip over the side panel while it came.)
            // (Together: a panel comes in from its side and pushes the scene and the kept strip aside as it comes.)
            float before = shown;
            shown = Mathf.MoveTowards(shown, want ? 1f : 0f, step);
            if (shown != before) easedAt = Time.frameCount;
            aside = shown;
            foreach (var hud in huds)
            {
                if (hud == null) continue;
                var root = hud.rootVisualElement;
                if (root == null) continue;
                Hide(root, shown);
            }
            Slide();
            Centre();
            if (applied.Count > 400) applied.Clear();   // (panels made again leave their old parts behind)
            if (strip != null)
            {
                strip.style.display = showBar ? DisplayStyle.Flex : DisplayStyle.None;
                strip.Refresh();
                strip.StepTips(transport?.StepTip(-1), transport?.StepTip(1));
                best.style.display = view != null ? DisplayStyle.Flex : DisplayStyle.None;
                strip.Beckon(transport != null && transport.Beckons);
                // Learn: shown where the scene has a tour; lit while the tour is shown (a tour with Outreach is always).
                var tour = HudLearn.Current;
                learn.style.display = tour != null && showLearn ? DisplayStyle.Flex : DisplayStyle.None;
                bool learning = tour != null && tour.Learning;
                if (learn.userData is bool was ? was != learning : true)
                {
                    learn.userData = learning; strip.Light(learn, learning);
                    learn.tooltip = learning ? "Back to the scene" : "Learn: how this scene was built, step by step";
                    // (A tour shown without Learn, with Outreach: the scene's panels go as they would for Learn.)
                    if (learning && HudShown && !tour.KeepsPanels) { hudBeforeLearn = true; HudShown = false; }
                }
                position.style.display = showPosition && showBar ? DisplayStyle.Flex : DisplayStyle.None;
                int dims = Axes();
                shownDims = dims;
                bool axesShown = showAxes && showBar && dims > 0;
                axes.style.display = dimensions.style.display = axesShown ? DisplayStyle.Flex : DisplayStyle.None;
                if (docked != place) Dock();
                if (axesShown)
                {
                    var turner = Turner();
                    bool iso = dims == 3 && turner != null && turner.Iso;
                    string d = dims + "D" + (iso ? " ISO" : "");
                    if (dimensions.text != d) { dimensions.text = d; dimensions.tooltip = DimensionsTip(dims); }
                    var key = new Vector4(axisAt[0].x + axisAt[1].y * 3.1f, axisAt[2].x + axisAt[0].z * 5.3f, axisAt[1].x + axisAt[2].y * 7.7f + axisAt[3].x, axisCount + axisAt[3].y + axisAt[3].z * 2.9f);
                    if (key != axesDrawnFor) { axesDrawnFor = key; PlaceAxisNames(); axes.MarkDirtyRepaint(); }
                }
                if (showPosition && Camera.main != null)
                {
                    var eyeAt = Camera.main.transform;
                    string text = PositionText(eyeAt.position, eyeAt.eulerAngles);
                    if (position.text != text) position.text = text;
                }
            }
        }

        /// <summary>The class of a part of a HUD that is never hidden: what the game cannot be read without
        /// (a strip of readings, say). The bar's button, the Show Hud box and Tab leave it shown.</summary>
        public const string KeepClass = "hud-keep";

        /// <summary>The name of a HUD's strip of view tools: it comes and goes with the panel beside it.</summary>
        public const string ToolsName = "view-tools";
        readonly Dictionary<VisualElement, Vector2> pushed = new();
        // A panel's own translate, as the HUD set it on the panel and as it comes out in points (its style sheet's
        // or the HUD's, a part of its size made points): the slide is added to it and it is put back after.
        readonly Dictionary<VisualElement, (StyleTranslate, Vector2)> own = new();

        static Vector2 Own(VisualElement e)
        {
            var t = e.resolvedStyle.translate;
            return new Vector2(float.IsNaN(t.x) ? 0f : t.x, float.IsNaN(t.y) ? 0f : t.y);
        }

        /// <summary>How far a panel is slid out by the bar now (so a HUD that places things by a panel's bounds can take it off).</summary>
        public static Vector2 Pushed(VisualElement panel) => current != null && panel != null && current.pushed.TryGetValue(panel, out var by) ? by : Vector2.zero;

        // Each panel comes in from the side it lies on, and goes out by it: a side panel from the left or the right,
        // a wide one from the top or the foot.
        void Slide()
        {
            float left = 1f - Mathf.SmoothStep(0f, 1f, shown);
            foreach (var hud in huds)
            {
                var root = hud != null ? hud.rootVisualElement : null;
                if (root == null) continue;
                var box = root.worldBound;
                if (box.width <= 0f) continue;
                var parts = root.Query(className: PanelClass).ToList();
                var tools = root.Q(ToolsName); if (tools != null) parts.Add(tools);
                foreach (var e in parts)
                {
                    if (e == tools) continue;
                    // (Kept, or a menu: where it lies, with any slide it had taken off.)
                    if (e.ClassListContains(KeepClass) || e.ClassListContains(MenuClass))
                    {
                        if (pushed.Remove(e)) e.style.translate = own.TryGetValue(e, out var kept) ? kept.Item1 : new StyleTranslate(StyleKeyword.Null);
                        continue;
                    }
                    if (e.worldBound.width <= 0f) continue;
                    pushed.TryGetValue(e, out var had);
                    // (A slide not yet a number, given while the panel was first laid out, is none: it stuck.)
                    if (float.IsNaN(had.x) || float.IsNaN(had.y)) had = Vector2.zero;
                    // (Where it lies with no slide given.)
                    var at = e.worldBound; at.position -= had;
                    if (float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.width)) continue;
                    // (Out by the nearest way: a side panel by its side, a strip along the top or the foot by
                    // that edge, whatever its width.)
                    float toLeft = at.xMax - box.xMin, toRight = box.xMax - at.xMin, toTop = at.yMax - box.yMin, toFoot = box.yMax - at.yMin;
                    float least = Mathf.Min(Mathf.Min(toLeft, toRight), Mathf.Min(toTop, toFoot));
                    Vector2 want = least == toLeft ? new Vector2(-(toLeft + 24f), 0f) : least == toRight ? new Vector2(toRight + 24f, 0f)
                        : least == toTop ? new Vector2(0f, -(toTop + 24f)) : new Vector2(0f, toFoot + 24f);
                    Push(e, had, want * left);
                }
                // The view tools stay on the screen whatever the bar shows: as the side panel they stand by goes, they
                // go with it as far as the view's edge, and come back with it.
                if (tools != null && tools.worldBound.width > 0f)
                {
                    pushed.TryGetValue(tools, out var had);
                    if (float.IsNaN(had.x) || float.IsNaN(had.y)) had = Vector2.zero;
                    var at = tools.worldBound; at.position -= had;
                    if (float.IsNaN(at.x) || float.IsNaN(at.width)) continue;
                    Vector2 want = Vector2.zero;
                    if (BesidePanel(tools, at, parts, box))
                        want = at.center.x < box.center.x ? new Vector2(-(at.xMin - box.xMin - ToolsMargin), 0f) : new Vector2(box.xMax - ToolsMargin - at.xMax, 0f);
                    Push(tools, had, want * left);
                }
            }
            if (pushed.Count > 200) { pushed.Clear(); own.Clear(); }
        }

        // A part slid out by so much (rounded to whole points), on top of its own translate.
        void Push(VisualElement e, Vector2 had, Vector2 want)
        {
            want = new Vector2(Mathf.Round(want.x), Mathf.Round(want.y));
            if (want == had && pushed.ContainsKey(e)) return;
            // (A panel the HUD itself moves by a translate, a strip centred by -50% of its width, keeps it: the slide
            // is added to it.)
            if (!pushed.ContainsKey(e)) own[e] = (e.style.translate, Own(e));
            pushed[e] = want;
            var mine = own.TryGetValue(e, out var o) ? o : (new StyleTranslate(StyleKeyword.Null), Vector2.zero);
            if (want == Vector2.zero) e.style.translate = mine.Item1;
            else { var by = mine.Item2 + want; e.style.translate = new Translate(by.x, by.y); }
        }

        /// <summary>How far from the view's edge the view tools stand once the side panel they stand by is away, in points.</summary>
        public const float ToolsMargin = 12f;

        // Whether the view tools stand by a side panel the bar hides (not kept): narrow, on their side of the view,
        // its edge within 40 points of theirs. Where it lies, the bar's slide taken off.
        bool BesidePanel(VisualElement tools, Rect at, List<VisualElement> parts, Rect box)
        {
            bool onLeft = at.center.x < box.center.x;
            foreach (var p in parts)
            {
                if (p == tools || p.ClassListContains(KeepClass) || p.ClassListContains(MenuClass) || p.resolvedStyle.display == DisplayStyle.None) continue;
                var beside = p.worldBound;
                if (pushed.TryGetValue(p, out var with) && !float.IsNaN(with.x)) beside.position -= with;
                if (float.IsNaN(beside.x) || beside.width <= 0f || beside.width > 0.6f * box.width || beside.center.x < box.center.x != onLeft) continue;
                if (onLeft ? Mathf.Abs(at.xMin - beside.xMax) < 40f : Mathf.Abs(beside.xMin - at.xMax) < 40f) return true;
            }
            return false;
        }

        bool ToolsBesidePanel(VisualElement root, VisualElement tools)
        {
            var box = root.worldBound; var at = tools.worldBound;
            if (pushed.TryGetValue(tools, out var by) && !float.IsNaN(by.x)) at.position -= by;
            var parts = root.Query(className: PanelClass).ToList();
            return !float.IsNaN(at.x) && BesidePanel(tools, at, parts, box);
        }

        // A wide panel that is kept (a strip along the foot, set aside for the side panel) comes to the middle of
        // the view as the other panels go, and back as they come. A narrow one (a side panel kept) stays.
        readonly Dictionary<VisualElement, float> slid = new();
        void Centre()
        {
            float aside = Aside;
            foreach (var hud in huds)
            {
                var root = hud != null ? hud.rootVisualElement : null;
                if (root == null) continue;
                float wide = root.layout.width;
                if (wide <= 0f) continue;
                foreach (var kept in root.Query(className: KeepClass).ToList())
                {
                    if (kept.parent == null || kept.layout.width < 0.4f * wide) continue;
                    // (Put somewhere by its user: it stays there, not brought back to the middle.)
                    if (HudMovable.Placed(kept)) { if (slid.Remove(kept)) kept.style.translate = StyleKeyword.Null; continue; }
                    // (Where it is laid, without the slide already given: the middle of the view less its own.)
                    float middle = kept.parent.worldBound.x - root.worldBound.x + kept.layout.center.x;
                    float want = Mathf.Round((wide * 0.5f - middle) * (1f - aside));
                    if (slid.TryGetValue(kept, out float had) && had == want) continue;
                    slid[kept] = want;
                    kept.style.translate = new Translate(want, 0f);
                }
            }
            if (slid.Count > 60) slid.Clear();
        }

        /// <summary>The class of a HUD's panels (each gets a Keep box), and the box's name.</summary>
        public const string PanelClass = "panel", KeepBox = "hud-keep-box";

        // A small box at the foot of a panel, with "Keep" by it: ticked, the panel is kept when the panels are
        // hidden (remembered for the scene). A panel the HUD itself marks as kept starts ticked. Ticked, the box is
        // filled in the HUD's gold with a dark check; the row is dim until the pointer is over it.
        /// <summary>What a panel's Keep and place are remembered by: its name, else its first class of its own (not
        /// the panel's, the Keep's or one of Unity's), else its number among the HUD's panels.</summary>
        public static string PanelName(VisualElement panel, int index)
        {
            if (!string.IsNullOrEmpty(panel.name)) return panel.name;
            foreach (var c in panel.GetClasses())
                if (c != PanelClass && c != KeepClass && c != HudMovable.FoldedClass && !c.StartsWith("unity-")) return c;
            return index.ToString();
        }

        void AddKeepBox(VisualElement panel, string key)
        {
            bool kept = PlayerPrefs.GetInt(key, panel.ClassListContains(KeepClass) ? 1 : 0) != 0;
            panel.EnableInClassList(KeepClass, kept);
            var row = new VisualElement { name = KeepBox };
            var s = row.style;
            s.position = Position.Absolute; s.right = 10; s.bottom = 7; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
            s.paddingLeft = s.paddingRight = 4; s.paddingTop = s.paddingBottom = 2;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 6;
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            var b = box.style;
            b.width = 16; b.height = 16; b.marginRight = 6;
            b.borderLeftWidth = b.borderRightWidth = b.borderTopWidth = b.borderBottomWidth = 1.5f;
            b.borderTopLeftRadius = b.borderTopRightRadius = b.borderBottomLeftRadius = b.borderBottomRightRadius = 4;
            // (The check: a short stroke down and a long one up, in the panel's dark.)
            box.generateVisualContent += ctx =>
            {
                if (!panel.ClassListContains(KeepClass)) return;
                var r = box.contentRect; var p = ctx.painter2D;
                p.strokeColor = KeepInk; p.lineWidth = 2.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + r.width * 0.2f, r.yMin + r.height * 0.52f));
                p.LineTo(new Vector2(r.xMin + r.width * 0.42f, r.yMin + r.height * 0.74f));
                p.LineTo(new Vector2(r.xMin + r.width * 0.82f, r.yMin + r.height * 0.28f));
                p.Stroke();
            };
            var label = new Label("Keep") { pickingMode = PickingMode.Ignore };
            label.style.fontSize = 12; label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            bool over = false;
            void Show()
            {
                bool on = panel.ClassListContains(KeepClass);
                var edge = on ? KeepGold : new Color(1f, 1f, 1f, over ? 0.9f : 0.55f);
                box.style.backgroundColor = on ? KeepGold : new Color(1f, 1f, 1f, over ? 0.08f : 0f);
                box.style.borderLeftColor = box.style.borderRightColor = box.style.borderTopColor = box.style.borderBottomColor = edge;
                label.style.color = on ? new Color(KeepGold.r, KeepGold.g, KeepGold.b, over ? 1f : 0.85f) : new Color(1f, 1f, 1f, over ? 0.9f : 0.6f);
                row.style.backgroundColor = over ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0f);
                row.tooltip = on ? "Kept: this panel stays shown when the panels are hidden. Click: hidden with them" : "Click: keep this panel shown when the panels are hidden";
                box.MarkDirtyRepaint();
            }
            Show();
            row.RegisterCallback<PointerEnterEvent>(_ => { over = true; Show(); });
            row.RegisterCallback<PointerLeaveEvent>(_ => { over = false; Show(); });
            row.RegisterCallback<ClickEvent>(e =>
            {
                bool now = !panel.ClassListContains(KeepClass);
                panel.EnableInClassList(KeepClass, now);
                PlayerPrefs.SetInt(key, now ? 1 : 0);
                Show(); e.StopPropagation();
            });
            row.Add(box); row.Add(label);
            panel.hierarchy.Add(row);
        }

        // (The Keep box's colours: the HUD's gold, and the dark of its check.)
        static readonly Color KeepGold = new(0.95f, 0.76f, 0.31f), KeepInk = new(0.07f, 0.08f, 0.11f);

        // A HUD shown or hidden: all of it, or, where a part of it is to be kept, everything but that part and what
        // holds it.
        void Hide(VisualElement e, float shown)
        {
            // (Folded away by its user, its tab left showing: it stays so, whatever the bar shows.)
            if (e.ClassListContains(HudMovable.FoldedClass))
            {
                if (e.style.display != DisplayStyle.None) e.style.display = DisplayStyle.None;
                applied.Remove(e);
                return;
            }
            // (Kept now, though hidden before it was: a panel made again is hidden at once and only then given its
            // Keep box, which kept it hidden for good. Shown again.)
            if (e.ClassListContains(KeepClass))
            {
                if (applied.TryGetValue(e, out float before) && before < 1f) { applied.Remove(e); e.style.opacity = StyleKeyword.Null; e.style.display = StyleKeyword.Null; }
                return;
            }
            if (e.Q(className: KeepClass) != null)
            {
                // (What holds a kept part is itself shown, whatever it was before the part was kept.)
                if (applied.TryGetValue(e, out float held) && held < 1f) { applied[e] = 1f; e.style.opacity = 1f; e.style.display = DisplayStyle.Flex; }
                foreach (var child in e.hierarchy.Children()) Hide(child, shown);
                return;
            }
            // (Set again when a HUD has changed it meanwhile: the bar has the last word, a kept panel stays.)
            var display = shown <= 0.001f ? DisplayStyle.None : DisplayStyle.Flex;
            if (applied.TryGetValue(e, out float was) && Mathf.Approximately(was, shown) && e.style.display == display) return;
            // (But a part the HUD put away itself while the bar showed it (a handle for a menu that is open, a part of
            // another view) stays away: shown again by the bar every frame, it stood over the HUD's own parts. The bar
            // brings back what it put away, not more.)
            if (shown > 0.001f && e.style.display == DisplayStyle.None && applied.TryGetValue(e, out float barHad) && barHad > 0.001f) { applied[e] = shown; return; }
            applied[e] = shown;
            // (Seen soon: it is the slide that brings a panel in, not a slow fade.)
            e.style.opacity = Mathf.Clamp01(shown * 3f);
            e.style.display = shown <= 0.001f ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // What the scene has now: its HUDs' documents, its transport, a menu up or not; the bar made when there is a
        // document to take the panel's settings from.
        void Look()
        {
            huds.Clear(); transport = null; view = null; shiftsView = false; spaces.Clear(); turners.Clear();
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                // (A lesson not being taught is not the scene's: its transport, view and axes wait until Learn.)
                if (m is IHudLearn l && l.HoldsScene && !l.Learning) continue;
                if (m is IHudShiftedView && m.isActiveAndEnabled) shiftsView = true;
                if (m is IHudTransport t && transport == null) transport = t;
                if (m is IHudView v && view == null) view = v;
                if (m is IHudSpace) spaces.Add(m);
                if (m is IHudViewTurn) turners.Add(m);
                if (m is IHudScene && m.TryGetComponent<UIDocument>(out var doc) && doc != bar && !huds.Contains(doc)) huds.Add(doc);
            }
            menu = false;
            // Learning: a game's menu screens give way to the tour (hidden, and shown again after).
            bool learning = HudLearn.Active;
            foreach (var hud in huds)
            {
                var root = hud.rootVisualElement;
                if (root == null) continue;
                // (The scene's own controls give way to the lesson, kept ones too: its side panels, its top bar and its
                // row of controls. What it draws (a picture in a panel of its own, as Sound's wave) stays to be shown.)
                if (hud.GetComponent<IHudLearn>() == null)
                {
                    var parts = new List<VisualElement>();
                    foreach (var cls in LearnHides) parts.AddRange(root.Query(className: cls).ToList());
                    // (The view tools by their name too: a strip named so and of no class stood beside the lesson.)
                    var named = root.Q(ToolsName); if (named != null && !parts.Contains(named)) parts.Add(named);
                    foreach (var part in parts)
                    {
                        if (learning && hudsHidden.Add(part)) part.style.visibility = Visibility.Hidden;
                        else if (!learning && hudsHidden.Remove(part)) part.style.visibility = StyleKeyword.Null;
                    }
                }
                foreach (var screen in root.Query(className: MenuClass).ToList())
                {
                    if (learning && screen.resolvedStyle.display != DisplayStyle.None) { screen.style.display = DisplayStyle.None; menusHidden.Add(screen); }
                    if (!learning && menusHidden.Remove(screen)) screen.style.display = StyleKeyword.Null;
                }
                var shown = root.Q(className: MenuClass);
                if (!learning && shown != null && shown.resolvedStyle.display != DisplayStyle.None) menu = true;
            }
            if (bar == null && huds.Count > 0 && huds[0].panelSettings != null) Make(huds[0]);
            // The view tools are always there (hidden with the panel beside them, the view could no longer be turned
            // or framed): kept, so the bar never fades them; Slide brings them to the view's edge as the panel goes.
            foreach (var hud in huds)
            {
                var tools = hud.rootVisualElement?.Q(ToolsName);
                if (tools == null || tools.ClassListContains(KeepClass)) continue;
                tools.AddToClassList(KeepClass);
                applied.Remove(tools); tools.style.opacity = StyleKeyword.Null; tools.style.display = StyleKeyword.Null;
            }
            // Each panel of a HUD has its Keep box: ticked, the panel stays when the others are hidden.
            foreach (var hud in huds)
            {
                var root = hud.rootVisualElement;
                if (root == null) continue;
                int n = 0;
                foreach (var panel in root.Query(className: PanelClass).ToList())
                {
                    int index = n++;
                    if (panel.ClassListContains(MenuClass) || panel.hierarchy.childCount == 0) continue;
                    bool has = false;
                    foreach (var child in panel.hierarchy.Children()) if (child.name == KeepBox) { has = true; break; }
                    // (Remembered by the panel's own name, so a panel added to a HUD does not take the place, and
                    // the Keep, of the one that had its number before: a banner made a panel came in unkept so.)
                    string which = PanelName(panel, index);
                    if (!has) AddKeepBox(panel, $"{KeepKey}.{gameObject.scene.name}.{hud.name}.{which}");
                    // (And it is its user's to place: dragged by its ground, folded to a tab by a double click.)
                    HudMovable.Attach(panel, $"{HudMovable.Key}.{gameObject.scene.name}.{hud.name}.{which}");
                }
            }
        }

        /// <summary>Where a panel's Keep box is remembered (PlayerPrefs), before the scene's and the panel's names.</summary>
        protected virtual string KeepKey => "Forge.Keep";

        /// <summary>The class a game's menus carry (a title, its rules): shown whatever the bar says.</summary>
        public const string MenuClass = "screen";
        /// <summary>The bar's own class, and its buttons' names: back, play, on, hud.</summary>
        public const string BarClass = "hud-player-bar";

        void Make(UIDocument like)
        {
            // (An object of its own, not a child of the HUD's: a document under another document is drawn inside
            // it, and the bar went away with the panels it is there to bring back.)
            var go = new GameObject("HUD bar");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            bar = go.AddComponent<UIDocument>();
            bar.panelSettings = like.panelSettings;
            bar.sortingOrder = like.sortingOrder + 100f;
            var root = bar.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute; root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;
            // (The toolkit's bar: back, play or pause, on, and the panels; the camera and Learn put before the panels.)
            strip = new HudBar(() => Step(-1), () => Playing, () => Playing = !Playing, () => Step(1), () => HudShown, () => { HudShown = !HudShown; since = delay; }, () => CanStepBack);
            strip.AddToClassList(BarClass);
            best = strip.Insert("view", "Best view: the camera back where the scene is best seen from", () => view?.BestView(), HudBar.CameraIcon);
            learn = strip.Insert("learn", "Learn: how this scene was built, step by step", ToggleLearn, HudBar.BookIcon);
            position = new Label("") { pickingMode = PickingMode.Ignore };
            var ps = position.style;
            ps.marginTop = ps.marginBottom = 6; ps.marginLeft = ps.marginRight = 4; ps.fontSize = 13; ps.color = new Color(1f, 1f, 1f, 0.8f); ps.unityTextAlign = TextAnchor.UpperRight;
            axes = new VisualElement { name = "axes", pickingMode = PickingMode.Position, tooltip = "Which way the camera looks: the world's x (red), y (green), z (blue) and, in four dimensions, w (purple). A filled disc is an axis's + end, a ring its - end; the nearer the eye, the brighter. Click an end to look along it, the middle for iso or perspective." };
            axes.RegisterCallback<PointerDownEvent>(e => { if (AxesClicked(e.localPosition)) e.StopPropagation(); });
            // What a click would do, shown under the pointer: the end it would look along ringed, the middle lit.
            axes.RegisterCallback<PointerMoveEvent>(e => { int h = EndAt(e.localPosition, out _); if (h != hovered) { hovered = h; axes.MarkDirtyRepaint(); } });
            axes.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered != -1) { hovered = -1; axes.MarkDirtyRepaint(); } });
            var xs = axes.style;
            xs.marginTop = 8; xs.width = xs.height = AxesSize;
            xs.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 0.72f);
            xs.borderTopLeftRadius = xs.borderTopRightRadius = xs.borderBottomLeftRadius = xs.borderBottomRightRadius = AxesSize * 0.5f;
            xs.borderLeftWidth = xs.borderRightWidth = xs.borderTopWidth = xs.borderBottomWidth = 1;
            xs.borderLeftColor = xs.borderRightColor = xs.borderTopColor = xs.borderBottomColor = new Color(1f, 1f, 1f, 0.14f);
            axes.generateVisualContent += DrawAxes;
            for (int i = 0; i < 4; i++)
            {
                var n = axisNames[i] = new Label("xyzw"[i].ToString()) { pickingMode = PickingMode.Ignore };
                var ns = n.style;
                ns.position = Position.Absolute; ns.width = ns.height = TipRadius * 2f; ns.marginLeft = ns.marginTop = -TipRadius;
                ns.paddingLeft = ns.paddingRight = ns.paddingTop = ns.paddingBottom = 0; ns.marginRight = ns.marginBottom = 0;
                ns.fontSize = 13; ns.unityFontStyleAndWeight = FontStyle.Bold; ns.unityTextAlign = TextAnchor.MiddleCenter; ns.color = new Color(0.05f, 0.06f, 0.08f);
                axes.Add(n);
            }
            // Whether the scene is flat, solid or four-dimensional, under the axes.
            dimensions = new Label("3D") { pickingMode = PickingMode.Position };
            dimensions.RegisterCallback<PointerDownEvent>(e => { if (ToggleIso()) e.StopPropagation(); });
            var ds = dimensions.style;
            ds.marginTop = 6; ds.marginBottom = 2; ds.fontSize = 13; ds.unityFontStyleAndWeight = FontStyle.Bold; ds.letterSpacing = 1;
            ds.color = new Color(1f, 1f, 1f, 0.92f); ds.unityTextAlign = TextAnchor.MiddleCenter;
            ds.paddingLeft = ds.paddingRight = 10; ds.paddingTop = ds.paddingBottom = 2;
            ds.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 0.82f);
            ds.borderTopLeftRadius = ds.borderTopRightRadius = ds.borderBottomLeftRadius = ds.borderBottomRightRadius = 9;
            ds.borderLeftWidth = ds.borderRightWidth = ds.borderTopWidth = ds.borderBottomWidth = 1;
            ds.borderLeftColor = ds.borderRightColor = ds.borderTopColor = ds.borderBottomColor = new Color(1f, 1f, 1f, 0.14f);
            // The bar, the axes and the place in a column at the bar's place: under it, or over it at the foot.
            dock = new VisualElement { pickingMode = PickingMode.Ignore };
            dock.Add(strip); dock.Add(axes); dock.Add(dimensions); dock.Add(position);
            root.Add(dock);
            Dock();
        }

        void Dock()
        {
            docked = place;
            ScreenPlaces.Apply(dock, place, 18f);
            dock.style.flexDirection = ScreenPlaces.Row(place) == 2 ? FlexDirection.ColumnReverse : FlexDirection.Column;
            dock.style.alignItems = ScreenPlaces.Across(place);
            position.style.unityTextAlign = ScreenPlaces.Column(place) == 0 ? TextAnchor.UpperLeft : ScreenPlaces.Column(place) == 1 ? TextAnchor.UpperCenter : TextAnchor.UpperRight;
        }

        const float AxesSize = 96f, TipRadius = 9f, AxisReach = 0.34f;
        static readonly Color[] AxisColours = { new(0.96f, 0.33f, 0.33f), new(0.45f, 0.86f, 0.38f), new(0.36f, 0.58f, 1f), new(0.76f, 0.47f, 1f) };

        /// <summary>Where the world's axis <paramref name="i"/> points in the camera's picture: right and down in
        /// parts of the axes' half size, and how far toward the eye (positive: toward it, drawn over the others).</summary>
        public static Vector3 AxisInView(Quaternion camera, int i)
        {
            var v = Quaternion.Inverse(camera) * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
            return new Vector3(v.x, -v.y, -v.z);
        }

        int shownDims;
        // The end under the pointer: 0 to 2 an axis's + end, 3 to 5 its - end, 6 the middle, -1 none.
        int hovered = -1;

        int EndAt(Vector2 at, out float sign)
        {
            sign = 1f;
            if (shownDims != 3 || Turner() == null) return -1;
            var r = axes.contentRect; var c = r.center; float len = r.width * AxisReach;
            if ((at - c).magnitude < 9f)
            {
                // (An axis along the line of sight has its end's disc over the middle: a click there is on that end,
                // the one toward the eye, so a second click on +y gives -y. Iso is then the 3D badge's.)
                for (int i = 0; i < 3; i++) if (Mathf.Abs(axisAt[i].z) > 0.95f) { sign = Mathf.Sign(axisAt[i].z); return sign > 0f ? i : i + 3; }
                return Turner().CanIso ? 6 : -1;
            }
            int best = -1; float bestD = TipRadius + 4f, bestDepth = float.MinValue;
            for (int i = 0; i < 3; i++)
            {
                if (axisAt[i].sqrMagnitude < 1e-4f) continue;
                foreach (float s in new[] { 1f, -1f })
                {
                    var v = axisAt[i] * s;
                    float d = (at - (c + new Vector2(v.x, v.y) * len)).magnitude;
                    // (Two ends under the pointer: the nearer the eye, as drawn on top.)
                    if (d < bestD || (d < TipRadius + 4f && Mathf.Abs(d - bestD) < 2f && v.z > bestDepth)) { best = i; sign = s; bestD = d; bestDepth = v.z; }
                }
            }
            return best < 0 ? -1 : sign > 0f ? best : best + 3;
        }

        IHudViewTurn Turner()
        {
            foreach (var m in turners) if (m != null && m.isActiveAndEnabled && ((IHudViewTurn)m).TurnsView) return (IHudViewTurn)m;
            return null;
        }

        bool ToggleIso()
        {
            var t = Turner();
            if (t == null || !t.CanIso || shownDims != 3) return false;
            t.Iso = !t.Iso;
            axesDrawnFor = Vector4.positiveInfinity;   // (drawn again: the middle's cube or square)
            return true;
        }

        // A click on the axes: on an end (the nearest within its disc), look along that axis toward the middle; on the
        // middle, iso or perspective. The world's axes only (a 3D scene), the view the scene's own (IHudViewTurn).
        bool AxesClicked(Vector2 at)
        {
            var t = Turner();
            int end = EndAt(at, out _);
            if (t == null || end < 0) return false;
            if (end == 6) return ToggleIso();
            var axis = end % 3 == 0 ? Vector3.right : end % 3 == 1 ? Vector3.up : Vector3.forward;
            // From that end toward the middle: the + end of x is seen from +x, looking along -x. Clicked again once
            // the view is there (its end under the eye), from the other end: +y, then -y.
            var look = end < 3 ? -axis : axis;
            var cam = Camera.main;
            if (cam != null && Vector3.Dot(cam.transform.forward, look) > 0.97f) look = -look;
            t.LookAlong(look);
            return true;
        }

        static string DimensionsTip(int d) => d == 2 ? "2D: a flat view (the camera is orthographic): two of the world's axes lie across the picture"
            : d == 4 ? "4D: a four-dimensional scene, seen through the slice of it the eye stands in: the w axis (purple) is the fourth way"
            : "3D: a solid scene seen in perspective";

        /// <summary>
        /// The axes to draw now (axisAt, axisCount: in the picture, right and down, toward the eye) and how many
        /// dimensions the scene has: a scene's own space where one is on, else the main camera's (2D orthographic,
        /// its two axes across the picture; 3D in perspective). 0: nothing to draw.
        /// </summary>
        int Axes()
        {
            space = null;
            foreach (var m in spaces) if (m != null && m.isActiveAndEnabled) { space = (IHudSpace)m; break; }
            if (space != null)
            {
                int d = Mathf.Clamp(space.Dimensions, 2, 4);
                axisCount = Mathf.Max(d, 3);
                for (int i = 0; i < 4; i++)
                {
                    var v = i < axisCount ? space.AxisInView(i) : Vector3.zero;
                    axisAt[i] = new Vector3(v.x, -v.y, v.z);
                }
                // (Flat: an axis along the line of sight is not drawn, as for an orthographic camera.)
                if (d == 2) for (int i = 0; i < 3; i++) if (Mathf.Abs(axisAt[i].z) > 0.95f) axisAt[i] = Vector3.zero;
                return d;
            }
            var cam = Camera.main;
            if (cam == null) { axisCount = 0; return 0; }
            var rot = cam.transform.rotation;
            axisCount = 3;
            for (int i = 0; i < 3; i++) axisAt[i] = AxisInView(rot, i);
            axisAt[3] = Vector3.zero;
            if (!cam.orthographic) return 3;
            // (Flat: an axis along the line of sight is not drawn.)
            for (int i = 0; i < 3; i++) if (Mathf.Abs(axisAt[i].z) > 0.95f) axisAt[i] = Vector3.zero;
            return 2;
        }

        // The axes from the middle: a thick line to a filled disc with the axis's letter at its + end, a ring at its
        // - end; all ends drawn farthest first, so the nearer cover the farther, and the farther are dimmer.
        void DrawAxes(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var r = axes.contentRect; var c = r.center; float len = r.width * AxisReach;
            var ends = new List<(int axis, float sign, float depth)>();
            for (int i = 0; i < axisCount; i++)
            {
                if (axisAt[i].sqrMagnitude < 1e-4f) continue;
                ends.Add((i, 1f, axisAt[i].z)); ends.Add((i, -1f, -axisAt[i].z));
            }
            ends.Sort((a, b) => a.depth.CompareTo(b.depth));
            var back = new Color(0.06f, 0.07f, 0.09f);
            foreach (var (i, sign, depth) in ends)
            {
                var v = axisAt[i] * sign;
                var tip = c + new Vector2(v.x, v.y) * len;
                // (Farther: mixed toward the background.)
                var colour = Color.Lerp(back, AxisColours[i], Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(depth * 0.5f + 0.5f)));
                p.lineCap = LineCap.Round;
                bool lit = hovered == (sign > 0f ? i : i + 3);
                if (sign > 0f)
                {
                    p.strokeColor = colour; p.lineWidth = 4.5f;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(tip); p.Stroke();
                    p.fillColor = lit ? Color.Lerp(colour, Color.white, 0.25f) : colour;
                    p.BeginPath(); p.Arc(tip, TipRadius * (lit ? 1.18f : 1f), 0f, 360f); p.Fill();
                }
                else
                {
                    p.strokeColor = new Color(colour.r, colour.g, colour.b, 0.55f); p.lineWidth = 2f;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + (tip - c) * 0.55f); p.Stroke();
                    p.fillColor = new Color(colour.r * 0.45f, colour.g * 0.45f, colour.b * 0.45f, 0.9f);
                    p.BeginPath(); p.Arc(tip, TipRadius * 0.62f, 0f, 360f); p.Fill();
                    p.strokeColor = colour; p.lineWidth = 2f;
                    p.BeginPath(); p.Arc(tip, TipRadius * 0.62f, 0f, 360f); p.Stroke();
                }
                if (lit)
                {
                    p.strokeColor = Color.white; p.lineWidth = 2f;
                    p.BeginPath(); p.Arc(tip, TipRadius * (sign > 0f ? 1.45f : 1.05f), 0f, 360f); p.Stroke();
                }
            }
            p.fillColor = new Color(1f, 1f, 1f, 0.85f);
            // The middle: a small cube for perspective, a flat square for iso (as Unity's Scene view gizmo), to click.
            var t = Turner();
            if (t != null && t.CanIso && axisCount == 3 && axisAt[2].sqrMagnitude > 1e-4f)
            {
                float h = 5.5f;
                p.fillColor = hovered == 6 ? Color.white : new Color(0.82f, 0.84f, 0.88f, 0.95f); p.strokeColor = new Color(0.06f, 0.07f, 0.09f, 0.9f); p.lineWidth = 1.2f;
                p.BeginPath(); p.MoveTo(c + new Vector2(-h, -h)); p.LineTo(c + new Vector2(h, -h)); p.LineTo(c + new Vector2(h, h)); p.LineTo(c + new Vector2(-h, h)); p.ClosePath(); p.Fill(); p.Stroke();
                if (!t.Iso)
                {
                    // (A cube's top and side behind the square: depth, as perspective has.)
                    float o = 3f;
                    p.fillColor = new Color(0.62f, 0.65f, 0.7f, 0.95f);
                    p.BeginPath(); p.MoveTo(c + new Vector2(-h, -h)); p.LineTo(c + new Vector2(-h + o, -h - o)); p.LineTo(c + new Vector2(h + o, -h - o)); p.LineTo(c + new Vector2(h, -h)); p.ClosePath(); p.Fill(); p.Stroke();
                    p.BeginPath(); p.MoveTo(c + new Vector2(h, -h)); p.LineTo(c + new Vector2(h + o, -h - o)); p.LineTo(c + new Vector2(h + o, h - o)); p.LineTo(c + new Vector2(h, h)); p.ClosePath(); p.Fill(); p.Stroke();
                }
            }
            else { p.BeginPath(); p.Arc(c, 2.5f, 0f, 360f); p.Fill(); }
        }

        // The letters in the + ends' discs, nearer over farther (an axis along the line of sight: its disc, no line).
        void PlaceAxisNames()
        {
            float half = (AxesSize - 2f) * 0.5f, len = (AxesSize - 2f) * AxisReach;
            var order = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                bool shown = i < axisCount && axisAt[i].sqrMagnitude >= 1e-4f;
                axisNames[i].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (shown) order.Add(i);
            }
            order.Sort((a, b) => axisAt[a].z.CompareTo(axisAt[b].z));
            foreach (int i in order)
            {
                var v = axisAt[i];
                var name = axisNames[i];
                name.style.left = half + v.x * len; name.style.top = half + v.y * len;
                name.style.opacity = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(v.z * 0.5f + 0.5f));
                name.BringToFront();
            }
        }


        /// <summary>A camera's place and facing as the bar writes them: metres, then degrees left or right of
        /// north (+z) and up or down.</summary>
        public static string PositionText(Vector3 at, Vector3 euler)
        {
            float yaw = Mathf.DeltaAngle(0f, euler.y), pitch = -Mathf.DeltaAngle(0f, euler.x);
            return $"Camera  x {at.x:0.0}  y {at.y:0.0}  z {at.z:0.0} m   turned {yaw:0} deg, {(pitch >= 0f ? "up" : "down")} {Mathf.Abs(pitch):0} deg";
        }


        // Learn: the scene's panels give way to its tour, and come back as they were.
        void ToggleLearn()
        {
            var tour = HudLearn.Current;
            if (tour == null) return;
            bool on = !tour.Learning;
            // (A scene whose pictures are its panels keeps them: only its controls give way, by their class.)
            bool keep = tour.KeepsPanels;
            if (on) { hudBeforeLearn = HudShown; HudShown = keep; }
            else HudShown = hudBeforeLearn;
            tour.Learning = on;
            Look();   // (the menus at once, not at the next look)
        }


    }

    /// <summary>A game's HUD (a UI document with its panels): the player bar shows and hides its panels, and a scene
    /// that has one and no bar is given a bar in Play.</summary>
    public interface IHudScene { }

    /// <summary>
    /// A scene's own space, for the bar's axes: how many dimensions it has, and where each of its axes points in the
    /// picture. A component that draws a space the camera alone cannot tell (a four-dimensional room seen through
    /// its slice) has it; without one the bar takes the main camera's: 2D when it is orthographic, 3D when not.
    /// </summary>
    public interface IHudSpace
    {
        /// <summary>2, 3 or 4.</summary>
        int Dimensions { get; }
        /// <summary>The world's axis <paramref name="axis"/> (0 x, 1 y, 2 z, 3 w) in the picture: x right, y up, z
        /// toward the eye; its length is how much of it the view shows (1: all of it).</summary>
        Vector3 AxisInView(int axis);
    }

    /// <summary>
    /// A view the bar's axes can turn: a click on an axis's end looks along it (from that end toward the middle), a
    /// click on the middle (or the 2D / 3D badge) changes perspective for iso, an orthographic view, where the
    /// scene can be drawn so.
    /// </summary>
    public interface IHudViewTurn
    {
        /// <summary>Turns the view to look the way <paramref name="direction"/> goes (world space), eased.</summary>
        void LookAlong(Vector3 direction);
        /// <summary>Whether iso can be had now (a scene that cannot be drawn orthographically: no).</summary>
        bool CanIso { get; }
        /// <summary>Orthographic (iso) or perspective.</summary>
        bool Iso { get; set; }
        /// <summary>Whether it has the view now (a lesson behind Learn, closed: no, the scene's own camera has it).</summary>
        bool TurnsView => true;
    }


    /// <summary>
    /// A HUD's box made its user's to place: a drag on its ground (not on a button, a slider or a switch, which
    /// are theirs to press) moves it; a double click folds it away, leaving a tab at the nearest edge of the
    /// screen, and a click on the tab brings it back. Where it was put and whether it is folded are remembered
    /// (PlayerPrefs, by <c>key</c>). It is moved by its left and top, not by a translate: a slide given to it by
    /// the bar or by its own HUD is left alone.
    /// </summary>
    public static class HudMovable
    {
        /// <summary>The class of a box folded away, and its tab's name.</summary>
        public const string FoldedClass = "hud-folded", TabName = "hud-fold-tab";
        /// <summary>Where the places are remembered, before the scene's and the box's names.</summary>
        public const string Key = "Forge.HudMove";

        sealed class State
        {
            public string key; public VisualElement box, moved, tab;
            public Vector2 offset, origin, pressAt, offsetAt;
            public bool placed, absolute, armed, dragging, lesson;
            public Action fold;
        }
        static readonly Dictionary<VisualElement, State> states = new();

        /// <summary>
        /// Makes <paramref name="box"/> movable and foldable. <paramref name="moved"/> is what moves with it (itself
        /// when null: a holder of the box and its own tab otherwise). <paramref name="fold"/>: the box has a way of
        /// its own to fold (and a tab of its own): called on a double click in place of the tab made here.
        /// <paramref name="lesson"/>: the box is a lesson's, shown with it (a scene's own tab is hidden while a
        /// lesson is taught).
        /// </summary>
        public static void Attach(VisualElement box, string key, VisualElement moved = null, Action fold = null, bool lesson = false)
        {
            if (box == null || states.ContainsKey(box)) return;
            if (states.Count > 300) Sweep();
            var st = new State { key = key, box = box, moved = moved ?? box, fold = fold, lesson = lesson };
            states[box] = st;
            st.offset = new Vector2(PlayerPrefs.GetFloat(key + ".x", 0f), PlayerPrefs.GetFloat(key + ".y", 0f));
            // (Its ground takes the pointer: a box drawn over the picture and picked by nothing could not be held.)
            box.pickingMode = PickingMode.Position;
            box.RegisterCallback<PointerDownEvent>(e => Down(st, e));
            box.RegisterCallback<PointerMoveEvent>(e => Move(st, e));
            box.RegisterCallback<PointerUpEvent>(e => Up(st, e));
            box.RegisterCallback<PointerCaptureOutEvent>(_ => { st.dragging = false; st.armed = false; });
            box.RegisterCallback<DetachFromPanelEvent>(_ => { st.tab?.RemoveFromHierarchy(); st.tab = null; states.Remove(box); });
            // (Put back where it was left, and folded if it was, once it has a size.)
            bool folded = fold == null && PlayerPrefs.GetInt(key + ".folded", 0) != 0;
            if (st.offset != Vector2.zero || folded)
            {
                EventCallback<GeometryChangedEvent> first = null;
                first = _ =>
                {
                    if (st.moved.layout.width <= 0f || float.IsNaN(st.moved.layout.width)) return;
                    box.UnregisterCallback(first);
                    if (st.offset != Vector2.zero) Apply(st);
                    if (folded) Fold(st, false);
                };
                box.RegisterCallback(first);
            }
        }

        /// <summary>Whether a box was put somewhere by its user (moved from where its HUD lays it).</summary>
        public static bool Placed(VisualElement box) => box != null && states.TryGetValue(box, out var st) && st.offset != Vector2.zero;

        /// <summary>Whether a box is folded away.</summary>
        public static bool Folded(VisualElement box) => box != null && box.ClassListContains(FoldedClass);

        static void Sweep()
        {
            var gone = new List<VisualElement>();
            foreach (var pair in states) if (pair.Key.panel == null) gone.Add(pair.Key);
            foreach (var g in gone) states.Remove(g);
        }

        // A control of its own under the pointer (a button, a slider, a switch, a field, a scroller, the Keep box):
        // the press is the control's.
        static bool OnControl(State st, IEventHandler target)
        {
            for (var e = target as VisualElement; e != null && e != st.box; e = e.hierarchy.parent)
            {
                if (e is Button || e is Toggle || e is Slider || e is SliderInt || e is MinMaxSlider || e is Scroller || e is TextField || e is DropdownField || e is EnumField || e is RadioButton) return true;
                if (e.name == HudPlayerBar.KeepBox || e.name == TabName || e.ClassListContains("unity-base-field")) return true;
            }
            return false;
        }

        static void Down(State st, PointerDownEvent e)
        {
            if (e.button != 0 || OnControl(st, e.target)) return;
            if (e.clickCount == 2)
            {
                st.armed = false;
                if (st.fold != null) st.fold(); else Fold(st, true);
                e.StopPropagation();
                return;
            }
            st.armed = true; st.pressAt = e.position; st.offsetAt = st.offset;
        }

        static void Move(State st, PointerMoveEvent e)
        {
            if (!st.armed) return;
            Vector2 by = (Vector2)e.position - st.pressAt;
            if (!st.dragging)
            {
                if ((e.pressedButtons & 1) == 0) { st.armed = false; return; }
                if (by.sqrMagnitude < 36f) return;
                st.dragging = true;
                st.box.CapturePointer(e.pointerId);
            }
            // (Held on the screen: at least a hand's width of it stays in sight, and its top never above the screen's.)
            var screen = st.box.panel?.visualTree.worldBound ?? new Rect(0, 0, 1920, 1080);
            var at = st.moved.worldBound;
            Vector2 want = st.offsetAt + by, shift = want - st.offset;
            shift.x = Mathf.Clamp(shift.x, screen.xMin + 80f - at.xMax, screen.xMax - 80f - at.xMin);
            shift.y = Mathf.Clamp(shift.y, screen.yMin - at.yMin, screen.yMax - 50f - at.yMin);
            st.offset += shift;
            Apply(st);
            e.StopPropagation();
        }

        static void Up(State st, PointerUpEvent e)
        {
            st.armed = false;
            if (!st.dragging) return;
            st.dragging = false;
            if (st.box.HasPointerCapture(e.pointerId)) st.box.ReleasePointer(e.pointerId);
            PlayerPrefs.SetFloat(st.key + ".x", st.offset.x); PlayerPrefs.SetFloat(st.key + ".y", st.offset.y);
            e.StopPropagation();
        }

        // A length given in the element's own style, in points (none given, or not in points: 0).
        static float Given(StyleLength l) => l.keyword == StyleKeyword.Undefined && l.value.unit == LengthUnit.Pixel && !float.IsNaN(l.value.value) ? l.value.value : 0f;

        // Where it lies with no move given, found once: a box laid out in the flow is shifted from there by its
        // left and top; one placed on the screen (by its right or its foot, say) is placed by its left and top
        // from then on, at the size it had.
        static void Apply(State st)
        {
            var m = st.moved;
            if (!st.placed)
            {
                if (m.layout.width <= 0f || float.IsNaN(m.layout.width)) return;
                st.placed = true;
                st.absolute = m.resolvedStyle.position == Position.Absolute;
                // (In the flow, left and top shift it from where it is laid: its own shift, if its HUD gave it one, is kept.)
                st.origin = st.absolute ? m.layout.position : new Vector2(Given(m.style.left), Given(m.style.top));
                if (st.absolute) { m.style.width = m.layout.width; m.style.right = StyleKeyword.Auto; m.style.bottom = StyleKeyword.Auto; }
            }
            m.style.left = st.origin.x + st.offset.x; m.style.top = st.origin.y + st.offset.y;
        }

        static readonly Color Ground = new(0.063f, 0.071f, 0.094f, 0.9f), Edge = new(1f, 1f, 1f, 0.1f), Ink = new(0.94f, 0.94f, 0.93f);

        // Folded: the box hidden, a tab at the nearest edge of the screen (the top or the foot for a box that runs
        // across it), at the box's own height or place along that edge.
        static void Fold(State st, bool remember)
        {
            var box = st.box;
            if (box.ClassListContains(FoldedClass) || box.panel == null) return;
            // (The document's own root holds the tab: it is shown and hidden with its HUD.)
            VisualElement root = box;
            while (root.hierarchy.parent != null && !root.ClassListContains("unity-ui-document__root")) root = root.hierarchy.parent;
            var screen = root.worldBound; var at = box.worldBound;
            if (screen.width <= 0f || at.width <= 0f) return;
            bool wide = at.width > 0.55f * screen.width;
            int edge = wide ? (at.center.y < screen.center.y ? 2 : 3) : (at.center.x < screen.center.x ? 0 : 1);   // left, right, top, foot
            string name = "panel";
            var named = box.Q<Label>();
            if (named != null && !string.IsNullOrEmpty(named.text)) name = named.text.Length > 32 ? named.text.Substring(0, 32) : named.text;
            var tab = new Button { name = TabName, focusable = false, text = "", tooltip = "Show " + name };
            tab.clicked += () => Unfold(st);
            tab.AddToClassList(HudPlayerBar.KeepClass);
            var s = tab.style;
            s.position = Position.Absolute; s.width = edge < 2 ? 26 : 60; s.height = edge < 2 ? 60 : 26;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0; s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.backgroundColor = Ground;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 1;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = Edge;
            // (Rounded on its free side only: a tab of the screen's edge.)
            const float round = 10f;
            s.borderTopLeftRadius = edge == 1 || edge == 3 ? round : 0f; s.borderBottomLeftRadius = edge == 1 || edge == 2 ? round : 0f;
            s.borderTopRightRadius = edge == 0 || edge == 3 ? round : 0f; s.borderBottomRightRadius = edge == 0 || edge == 2 ? round : 0f;
            float along = edge < 2 ? Mathf.Clamp(at.yMin - screen.yMin + 12f, 4f, screen.height - 64f) : Mathf.Clamp(at.center.x - screen.xMin - 30f, 4f, screen.width - 64f);
            if (edge == 0) { s.left = 0; s.top = along; } else if (edge == 1) { s.right = 0; s.top = along; }
            else if (edge == 2) { s.top = 0; s.left = along; } else { s.bottom = 0; s.left = along; }
            // An arrow's head pointing into the screen: where the box comes back.
            tab.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var r = tab.contentRect; var c = r.center;
                Vector2 d = edge == 0 ? Vector2.right : edge == 1 ? Vector2.left : edge == 2 ? Vector2.up : Vector2.down, side = new Vector2(-d.y, d.x);
                p.strokeColor = Ink; p.lineWidth = 2.4f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath(); p.MoveTo(c - d * 4f + side * 8f); p.LineTo(c + d * 4f); p.LineTo(c - d * 4f - side * 8f); p.Stroke();
            };
            // (A scene's own tab gives way to a lesson, as its panels do.)
            if (!st.lesson) tab.schedule.Execute(() => tab.style.visibility = HudLearn.Active ? Visibility.Hidden : Visibility.Visible).Every(200);
            root.Add(tab);
            st.tab = tab;
            box.AddToClassList(FoldedClass);
            box.style.display = DisplayStyle.None;
            if (remember) PlayerPrefs.SetInt(st.key + ".folded", 1);
        }

        static void Unfold(State st)
        {
            st.tab?.RemoveFromHierarchy(); st.tab = null;
            st.box.RemoveFromClassList(FoldedClass);
            st.box.style.display = DisplayStyle.Flex;
            PlayerPrefs.SetInt(st.key + ".folded", 0);
        }
    }
}
