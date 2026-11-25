using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// A simulation that can do more with its time than Unity's time scale does: pause on its own clock, and step
    /// back as well as forward. A component of the scene that has it is what the bar's buttons drive.
    /// </summary>
    public interface ISimTransport
    {
        bool Playing { get; set; }
        /// <summary>Whether a step back can be taken (no: the button is greyed).</summary>
        bool CanStepBack { get; }
        /// <summary>One step on (1) or back (-1), as large as the simulation finds useful to look at.</summary>
        void Step(int direction);
    }

    /// <summary>A simulation whose view can be put back where it is best seen from: the bar's camera button.</summary>
    public interface ISimView
    {
        void BestView();
    }

    /// <summary>
    /// The game's own bar over a simulation: step back, play or pause, step on, and show or hide the HUD. In Play a
    /// simulation's panels are hidden unless <see cref="showHud"/> is ticked: the picture first, the controls when
    /// asked for (the bar's last button). Ticked, the panels come in a moment after the simulation is seen. A menu
    /// of the game (a title, its rules) is always shown: Play on it leads to the simulation as before.
    /// Time is the simulation's own where the scene has an <see cref="ISimTransport"/>, Unity's time scale where it
    /// has none: pause is scale 0, a step on is one frame at the scale it had, and a step back is not offered.
    /// A scene with a HUD and no bar is given one in Play, with the HUD hidden.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Sim Weaver/HUD Bar")]
    public sealed class SimHudBar : MonoBehaviour
    {
        [Tooltip("The simulation's panels are shown when Play starts (off: the picture alone, with the bar; its last button shows them).")]
        public bool showHud;
        [Tooltip("The bar itself is shown: back, play or pause, forward, HUD.")]
        public bool showBar = true;
        [Tooltip("The camera's place and facing written under the bar (for setting a shot, or telling someone where to look from).")]
        public bool showPosition;
        [Tooltip("How long after Play starts the panels come in, in seconds (with Show Hud ticked).")] [Range(0f, 5f)] public float delay = 0.8f;
        [Tooltip("How long the panels take to come and go, in seconds.")] [Range(0f, 2f)] public float fade = 0.4f;

        /// <summary>Whether the panels are shown now (the bar's button; a script may set it).</summary>
        public bool HudShown { get; set; }
        /// <summary>Whether the simulation runs (the bar's button; a script may set it).</summary>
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

        ISimTransport transport;
        bool paused; float scaleBefore = 1f; int stepFrame = -1;
        /// <summary>The bar's own document, once made (null before).</summary>
        public UIDocument Document => bar;
        UIDocument bar; VisualElement strip; Button back, play, on, eye, best; Label position; ISimView view;
        float shown, since, aside; double nextLook; bool menu;
        static SimHudBar current;

        /// <summary>
        /// How far a scene stands aside for its panels, 0 to 1: 1 with the panels shown (or no bar), 0 with them
        /// hidden, easing between. A HUD that sets its view off the middle to clear a side panel multiplies that
        /// offset by this, so the scene is in the middle when the panels are away.
        /// </summary>
        public static float Aside => current != null && Application.isPlaying ? Mathf.SmoothStep(0f, 1f, current.aside) : 1f;
        readonly List<UIDocument> huds = new();
        readonly Dictionary<VisualElement, float> applied = new();

        /// <summary>One step on, or back where the simulation can (it is paused first).</summary>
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

        // A scene with a HUD and no bar gets one, the HUD hidden.
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            if (FindFirstObjectByType<SimHudBar>() != null) return;
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (m is ISimHud) { m.gameObject.AddComponent<SimHudBar>(); return; }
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
            slid.Clear();
            foreach (var pair in applied) if (pair.Key != null) { pair.Key.style.opacity = StyleKeyword.Null; pair.Key.style.display = StyleKeyword.Null; }
            applied.Clear();
            if (bar != null) Destroy(bar.gameObject);
            bar = null; strip = null;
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
            if (want) { aside = Mathf.MoveTowards(aside, 1f, step); if (aside >= 1f) shown = Mathf.MoveTowards(shown, 1f, step); }
            else { shown = Mathf.MoveTowards(shown, 0f, step); if (shown <= 0f) aside = Mathf.MoveTowards(aside, 0f, step); }
            foreach (var hud in huds)
            {
                if (hud == null) continue;
                var root = hud.rootVisualElement;
                if (root == null) continue;
                Hide(root, shown);
            }
            Centre();
            if (applied.Count > 400) applied.Clear();   // (panels made again leave their old parts behind)
            if (strip != null)
            {
                strip.style.display = showBar ? DisplayStyle.Flex : DisplayStyle.None;
                bool playing = Playing;
                if (play.userData is bool p ? p != playing : true) { play.userData = playing; play.tooltip = playing ? "Pause" : "Play"; play.MarkDirtyRepaint(); foreach (var c in play.Children()) c.MarkDirtyRepaint(); }
                if (eye.userData is bool h ? h != HudShown : true) { eye.userData = HudShown; eye.tooltip = HudShown ? "Hide the panels" : "Show the panels"; eye.EnableInClassList("on", HudShown); Tint(eye, HudShown); foreach (var c in eye.Children()) c.MarkDirtyRepaint(); }
                back.SetEnabled(CanStepBack);
                best.style.display = view != null ? DisplayStyle.Flex : DisplayStyle.None;
                position.style.display = showPosition && showBar ? DisplayStyle.Flex : DisplayStyle.None;
                if (showPosition && Camera.main != null)
                {
                    var eyeAt = Camera.main.transform;
                    string text = PositionText(eyeAt.position, eyeAt.eulerAngles);
                    if (position.text != text) position.text = text;
                }
            }
        }

        /// <summary>The class of a part of a HUD that is never hidden: what the simulation cannot be read without
        /// (GWOSC's strip of the wave). The bar's button, the Show Hud box and Tab leave it shown.</summary>
        public const string KeepClass = "sim-hud-keep";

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
        public const string PanelClass = "panel", KeepBox = "sim-hud-keep-box";

        // A small box at the foot of a panel, with "Keep" by it: ticked, the panel is kept when the panels are
        // hidden (remembered for the scene). A panel the HUD itself marks as kept starts ticked. Ticked, the box is
        // filled in the accent colour with a dark check mark drawn in it (it was only filled pale grey, and the
        // mark could not be told); brighter under the pointer.
        static readonly Color KeepAccent = new(0.95f, 0.76f, 0.31f, 1f), KeepInk = new(0.08f, 0.09f, 0.12f, 1f);
        void AddKeepBox(VisualElement panel, string key)
        {
            bool kept = PlayerPrefs.GetInt(key, panel.ClassListContains(KeepClass) ? 1 : 0) != 0;
            panel.EnableInClassList(KeepClass, kept);
            var row = new VisualElement { name = KeepBox };
            var s = row.style;
            s.position = Position.Absolute; s.right = 10; s.bottom = 6; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
            s.paddingLeft = s.paddingRight = 4; s.paddingTop = s.paddingBottom = 2; s.opacity = 0.8f;
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            var b = box.style;
            b.width = 16; b.height = 16; b.marginRight = 6;
            b.borderLeftWidth = b.borderRightWidth = b.borderTopWidth = b.borderBottomWidth = 1.5f;
            b.borderTopLeftRadius = b.borderTopRightRadius = b.borderBottomLeftRadius = b.borderBottomRightRadius = 3;
            box.generateVisualContent += ctx =>
            {
                if (!panel.ClassListContains(KeepClass)) return;
                var p = ctx.painter2D; var r = box.contentRect;
                p.strokeColor = KeepInk; p.lineWidth = 2.2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.width * 0.2f, r.height * 0.52f));
                p.LineTo(new Vector2(r.width * 0.42f, r.height * 0.74f));
                p.LineTo(new Vector2(r.width * 0.82f, r.height * 0.28f));
                p.Stroke();
            };
            var label = new Label("Keep") { pickingMode = PickingMode.Ignore };
            label.style.fontSize = 12; label.style.color = new Color(1f, 1f, 1f, 0.9f);
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            void Show()
            {
                bool on = panel.ClassListContains(KeepClass);
                box.style.backgroundColor = on ? KeepAccent : new Color(0f, 0f, 0f, 0.25f);
                Color edge = on ? KeepAccent : new Color(1f, 1f, 1f, 0.8f);
                box.style.borderLeftColor = box.style.borderRightColor = box.style.borderTopColor = box.style.borderBottomColor = edge;
                label.text = on ? "Kept" : "Keep";
                row.tooltip = on ? "Kept shown when the panels are hidden: click to let it hide with them" : "Keep this panel shown when the panels are hidden";
                box.MarkDirtyRepaint();
            }
            Show();
            row.RegisterCallback<PointerEnterEvent>(_ => row.style.opacity = 1f);
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.opacity = 0.8f);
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

        // A HUD shown or hidden: all of it, or, where a part of it is to be kept, everything but that part and what
        // holds it.
        void Hide(VisualElement e, float shown)
        {
            if (e.ClassListContains(KeepClass)) return;
            if (e.Q(className: KeepClass) != null)
            {
                // (What holds a kept part is itself shown, whatever it was before the part was kept.)
                if (applied.TryGetValue(e, out float held) && held < 1f) { applied[e] = 1f; e.style.opacity = 1f; e.style.display = DisplayStyle.Flex; }
                foreach (var child in e.hierarchy.Children()) Hide(child, shown);
                return;
            }
            if (applied.TryGetValue(e, out float was) && Mathf.Approximately(was, shown)) return;
            applied[e] = shown;
            e.style.opacity = shown;
            e.style.display = shown <= 0.001f ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // What the scene has now: its HUDs' documents, its transport, a menu up or not; the bar made when there is a
        // document to take the panel's settings from.
        void Look()
        {
            huds.Clear(); transport = null; view = null;
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (m is ISimTransport t && transport == null) transport = t;
                if (m is ISimView v && view == null) view = v;
                if (m is ISimHud && m.TryGetComponent<UIDocument>(out var doc) && doc != bar && !huds.Contains(doc)) huds.Add(doc);
            }
            menu = false;
            foreach (var hud in huds)
            {
                var root = hud.rootVisualElement;
                if (root == null) continue;
                var screen = root.Q(className: MenuClass);
                if (screen != null && screen.resolvedStyle.display != DisplayStyle.None) { menu = true; break; }
            }
            if (bar == null && huds.Count > 0 && huds[0].panelSettings != null) Make(huds[0]);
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
                    if (!has) AddKeepBox(panel, $"Gwosc.Keep.{gameObject.scene.name}.{hud.name}.{index}");
                }
            }
        }

        /// <summary>The class a game's menus carry (a title, its rules): shown whatever the bar says.</summary>
        public const string MenuClass = "screen";
        /// <summary>The bar's own class, and its buttons' names: back, play, on, hud.</summary>
        public const string BarClass = "sim-hud-bar";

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
            strip = new VisualElement { name = BarClass };
            strip.AddToClassList(BarClass);
            var s = strip.style;
            s.position = Position.Absolute; s.top = 18; s.right = 18; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
            s.paddingLeft = s.paddingRight = 6; s.paddingTop = s.paddingBottom = 6;
            s.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 0.82f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 12;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 1;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = new Color(1f, 1f, 1f, 0.12f);
            back = Icon("back", "Step back", () => Step(-1), (p, r) => { Bar(p, r, -0.34f); Triangle(p, r, 0.1f, -1f); });
            play = Icon("play", "Pause", () => Playing = !Playing, (p, r) => { if (Playing) { Bar(p, r, -0.2f, 0.16f); Bar(p, r, 0.2f, 0.16f); } else Triangle(p, r, 0.04f, 1f, 0.36f); });
            on = Icon("on", "Step on", () => Step(1), (p, r) => { Triangle(p, r, -0.1f, 1f); Bar(p, r, 0.34f); });
            var gap = new VisualElement(); gap.style.width = 1; gap.style.height = 22; gap.style.marginLeft = gap.style.marginRight = 6; gap.style.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            eye = Icon("hud", "Show the panels", () => { HudShown = !HudShown; since = delay; }, Panels);
            best = Icon("view", "Best view: the camera back where the scene is best seen from", () => view?.BestView(), CameraIcon);
            strip.Add(back); strip.Add(play); strip.Add(on); strip.Add(gap); strip.Add(best); strip.Add(eye);
            position = new Label("") { pickingMode = PickingMode.Ignore };
            var ps = position.style;
            ps.position = Position.Absolute; ps.top = 70; ps.right = 22; ps.fontSize = 13; ps.color = new Color(1f, 1f, 1f, 0.8f); ps.unityTextAlign = TextAnchor.UpperRight;
            root.Add(position);
            root.Add(strip);
        }

        static readonly Color Ink = new(1f, 1f, 1f, 0.9f), Idle = new(0.19f, 0.21f, 0.26f, 0.95f), Lit = new(0.36f, 0.42f, 0.53f, 1f);

        static void Tint(Button b, bool on) => b.style.backgroundColor = on ? Lit : Idle;

        Button Icon(string name, string tip, Action click, Action<Painter2D, Rect> draw)
        {
            var b = new Button(click) { name = name, tooltip = tip, focusable = false, text = "" };
            var s = b.style;
            s.width = 40; s.height = 34; s.marginLeft = s.marginRight = 2; s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
            s.backgroundColor = Idle;
            var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
            glyph.style.flexGrow = 1;
            glyph.generateVisualContent += ctx => { var p = ctx.painter2D; p.fillColor = Ink; p.strokeColor = Ink; draw(p, glyph.contentRect); };
            b.Add(glyph);
            return b;
        }

        // The drawings, in parts of the button's height round its middle.
        static void Triangle(Painter2D p, Rect r, float at, float way, float size = 0.26f)
        {
            float h = r.height; var c = r.center + new Vector2(at * h, 0f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(-way * size * h * 0.8f, -size * h));
            p.LineTo(c + new Vector2(way * size * h, 0f));
            p.LineTo(c + new Vector2(-way * size * h * 0.8f, size * h));
            p.ClosePath(); p.Fill();
        }

        static void Bar(Painter2D p, Rect r, float at, float width = 0.1f)
        {
            float h = r.height; var c = r.center + new Vector2(at * h, 0f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(-width * h * 0.5f, -0.26f * h)); p.LineTo(c + new Vector2(width * h * 0.5f, -0.26f * h));
            p.LineTo(c + new Vector2(width * h * 0.5f, 0.26f * h)); p.LineTo(c + new Vector2(-width * h * 0.5f, 0.26f * h));
            p.ClosePath(); p.Fill();
        }

        /// <summary>A camera's place and facing as the bar writes them: metres, then degrees left or right of
        /// north (+z) and up or down.</summary>
        public static string PositionText(Vector3 at, Vector3 euler)
        {
            float yaw = Mathf.DeltaAngle(0f, euler.y), pitch = -Mathf.DeltaAngle(0f, euler.x);
            return $"Camera  x {at.x:0.0}  y {at.y:0.0}  z {at.z:0.0} m   turned {yaw:0} deg, {(pitch >= 0f ? "up" : "down")} {Mathf.Abs(pitch):0} deg";
        }

        // A camera: a body, a lens, a finder.
        static void CameraIcon(Painter2D p, Rect r)
        {
            float h = r.height; var c = r.center + new Vector2(0f, 0.03f * h); float w = 0.38f * h, t = 0.22f * h;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-w, -t)); p.LineTo(c + new Vector2(-0.18f * h, -t)); p.LineTo(c + new Vector2(-0.1f * h, -t - 0.1f * h)); p.LineTo(c + new Vector2(0.1f * h, -t - 0.1f * h));
            p.LineTo(c + new Vector2(0.18f * h, -t)); p.LineTo(c + new Vector2(w, -t)); p.LineTo(c + new Vector2(w, t)); p.LineTo(c + new Vector2(-w, t));
            p.ClosePath(); p.Fill();
            p.fillColor = Idle;
            p.BeginPath(); p.Arc(c, 0.13f * h, 0f, 360f); p.Fill();
            p.fillColor = Ink;
        }

        // A panel at the left of a frame: the HUD.
        static void Panels(Painter2D p, Rect r)
        {
            float h = r.height; var c = r.center; float w = 0.42f * h, t = 0.27f * h;
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-w, -t)); p.LineTo(c + new Vector2(w, -t)); p.LineTo(c + new Vector2(w, t)); p.LineTo(c + new Vector2(-w, t));
            p.ClosePath(); p.Stroke();
            p.BeginPath();
            p.MoveTo(c + new Vector2(-w, -t)); p.LineTo(c + new Vector2(-w * 0.3f, -t)); p.LineTo(c + new Vector2(-w * 0.3f, t)); p.LineTo(c + new Vector2(-w, t));
            p.ClosePath(); p.Fill();
        }
    }
}
