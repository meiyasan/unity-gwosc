using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>What a left drag in the scene does.</summary>
    public enum SimViewTool
    {
        /// <summary>The simulation's own: draw, grab, pick (whatever its tools do).</summary>
        Select,
        /// <summary>Slides the view.</summary>
        Move,
        /// <summary>Turns the view round the scene (scenes in three dimensions only).</summary>
        Rotate,
    }

    /// <summary>
    /// The view's tools, the same in every simulation's HUD: a small strip of icons beside the scene, as an editor's
    /// (an arrow: the simulation's own tools; a four-way arrow: slide the view; a turning arrow: turn it). A scene
    /// in two dimensions has no Rotate. The HUD asks <see cref="Moves"/> and <see cref="Turns"/> for what a left
    /// drag does; Option held is Move for as long as it is held. The strip places itself beside the left panel,
    /// under the top bar, and in the corner when the panels are hidden. It needs no style sheet.
    /// </summary>
    public sealed class SimViewTools
    {
        public SimViewTool Current { get; private set; }
        /// <summary>The tool changed (by a click, or by <see cref="Set"/>).</summary>
        public event Action Changed;
        /// <summary>The strip: add it to the HUD's running screen.</summary>
        public VisualElement Strip { get; }

        readonly Button[] buttons = new Button[3];
        readonly bool[] available = { true, true, false };

        static readonly Color Ground = new(0.19f, 0.21f, 0.26f, 0.95f), On = new(0.36f, 0.42f, 0.53f, 1f), Ink = new(0.94f, 0.94f, 0.92f, 1f);

        public SimViewTools(bool rotate = false, SimViewTool start = SimViewTool.Select, string selectTip = "Select: the simulation's own tools")
        {
            available[(int)SimViewTool.Rotate] = rotate;
            Current = start;
            Strip = new VisualElement { name = "view-tools", pickingMode = PickingMode.Ignore };
            Strip.style.position = Position.Absolute;
            Strip.style.left = 16; Strip.style.top = 16;
            Strip.style.flexDirection = FlexDirection.Column;
            string[] tips = { selectTip, "Move: drag to slide the view (or hold Option and drag, with any tool)", "Rotate: drag to turn the view" };
            for (int n = 0; n < 3; n++)
            {
                var tool = (SimViewTool)n;
                var b = Square(() => Set(tool), tips[n]);
                b.generateVisualContent += ctx => Draw(ctx, tool);
                buttons[n] = b;
                Strip.Add(b);
            }
            Strip.schedule.Execute(Place).Every(150);
            Strip.RegisterCallback<AttachToPanelEvent>(_ => Place());
            Refresh();
        }

        /// <summary>Whether a left drag slides the view now: the Move tool, or Option held.</summary>
        public bool Moves => available[(int)SimViewTool.Move] && (Current == SimViewTool.Move || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
        /// <summary>Whether a left drag turns the view now.</summary>
        public bool Turns => Current == SimViewTool.Rotate && !Moves;
        /// <summary>Whether a left press is the simulation's own now.</summary>
        public bool Selects => Current == SimViewTool.Select && !Moves;

        Vector3 lastPointer;
        bool mine, startedOnUi;

        /// <summary>
        /// Called every frame by a HUD that places its camera itself: what the pointer asks of the view. A left drag
        /// under Move (or with Option held), or a middle drag, gives <paramref name="slide"/>; a left drag under
        /// Rotate gives <paramref name="turn"/> (both in pixels moved since the last frame). True while the left
        /// button is the view's, from its press to its release: the simulation's own tools are then to leave it alone.
        /// </summary>
        public bool Drag(bool overUi, out Vector2 slide, out Vector2 turn)
        {
            slide = turn = Vector2.zero;
            Vector3 pointer = Input.mousePosition;
            Vector2 moved = pointer - lastPointer;
            lastPointer = pointer;
            bool left = Input.GetMouseButton(0), up = Input.GetMouseButtonUp(0);
            if (Input.GetMouseButtonDown(0)) { mine = !Selects; startedOnUi = overUi; }
            bool view = mine && (left || up);
            if (mine && left && !startedOnUi)
            {
                if (Moves) slide = moved;
                else if (Current == SimViewTool.Rotate) turn = moved;
            }
            if (!left) mine = false;
            if (Input.GetMouseButton(2) && !overUi) slide = moved;
            return view;
        }

        /// <summary>How much of the world a pixel is, at a place seen by a camera.</summary>
        public static float WorldPerPixel(Camera cam, Vector3 at)
        {
            if (cam == null) return 0f;
            float tall = cam.orthographic ? 2f * cam.orthographicSize : 2f * Vector3.Distance(cam.transform.position, at) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return tall / Mathf.Max(1, Screen.height);
        }

        static Button Square(Action click, string tip)
        {
            var b = new Button(click) { focusable = false, tooltip = tip };
            b.style.width = 44; b.style.height = 44;
            b.style.marginLeft = 0; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 6;
            b.style.paddingLeft = 0; b.style.paddingRight = 0; b.style.paddingTop = 0; b.style.paddingBottom = 0;
            b.style.borderTopWidth = 0; b.style.borderBottomWidth = 0; b.style.borderLeftWidth = 0; b.style.borderRightWidth = 0;
            b.style.borderTopLeftRadius = 10; b.style.borderTopRightRadius = 10; b.style.borderBottomLeftRadius = 10; b.style.borderBottomRightRadius = 10;
            b.style.backgroundColor = Ground;
            return b;
        }

        /// <summary>
        /// A simulation's own square button under the tools (a table, a chart: something shown or hidden), drawn by
        /// <paramref name="draw"/> with the tools' ink in its 44 by 44 square. <see cref="Lit"/> shows it on or off.
        /// </summary>
        public Button Add(string tip, Action click, Action<Painter2D, Color> draw)
        {
            var b = Square(click, tip);
            b.style.marginTop = 6;
            b.generateVisualContent += ctx => draw(ctx.painter2D, Ink);
            Strip.Add(b);
            return b;
        }

        /// <summary>A button made by <see cref="Add"/> shown as on or off.</summary>
        public static void Lit(Button button, bool on) { if (button != null) button.style.backgroundColor = on ? On : Ground; }

        public void Set(SimViewTool tool)
        {
            if (!available[(int)tool]) tool = SimViewTool.Select;
            if (tool == Current) return;
            Current = tool;
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Shows or takes away a tool (Rotate, for a scene seen flat for a while).</summary>
        public void SetAvailable(SimViewTool tool, bool there)
        {
            if (tool == SimViewTool.Select || available[(int)tool] == there) return;
            available[(int)tool] = there;
            if (!there && Current == tool) { Current = SimViewTool.Select; Changed?.Invoke(); }
            Refresh();
        }

        void Refresh()
        {
            for (int n = 0; n < 3; n++)
            {
                buttons[n].style.display = available[n] ? DisplayStyle.Flex : DisplayStyle.None;
                buttons[n].style.backgroundColor = n == (int)Current ? On : Ground;
            }
        }

        // Beside the left panel and under the top bar, where they are shown; in the corner otherwise.
        void Place()
        {
            var screen = Strip.parent;
            if (screen == null) return;
            float left = 16f, top = 16f;
            var side = screen.Q(className: "left");
            if (side != null && side.resolvedStyle.display != DisplayStyle.None && side.worldBound.width > 1f) left = side.worldBound.xMax + 12f;
            var bar = screen.Q(className: "topbar");
            if (bar != null && bar.resolvedStyle.display != DisplayStyle.None && bar.worldBound.height > 1f && bar.worldBound.xMin < left + 60f) top = bar.worldBound.yMax + 12f;
            if (float.IsNaN(left) || float.IsNaN(top)) return;
            Strip.style.left = left; Strip.style.top = top;
        }

        static void Draw(MeshGenerationContext ctx, SimViewTool tool)
        {
            var p = ctx.painter2D;
            p.fillColor = Ink; p.strokeColor = Ink; p.lineWidth = 2.4f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            Vector2 c = new(22f, 22f);
            switch (tool)
            {
                case SimViewTool.Select:
                    // A pointer's arrow.
                    p.BeginPath();
                    p.MoveTo(new Vector2(14f, 9f)); p.LineTo(new Vector2(14f, 31f)); p.LineTo(new Vector2(19.5f, 26f)); p.LineTo(new Vector2(23.5f, 35f));
                    p.LineTo(new Vector2(27f, 33.4f)); p.LineTo(new Vector2(23f, 24.6f)); p.LineTo(new Vector2(30.5f, 24.6f));
                    p.ClosePath(); p.Fill();
                    break;
                case SimViewTool.Move:
                    // Four arrows from the middle.
                    for (int n = 0; n < 4; n++)
                    {
                        Vector2 d = n == 0 ? Vector2.up : n == 1 ? Vector2.right : n == 2 ? Vector2.down : Vector2.left, s = new(-d.y, d.x);
                        p.BeginPath(); p.MoveTo(c + d * 2f); p.LineTo(c + d * 10f); p.Stroke();
                        p.BeginPath(); p.MoveTo(c + d * 14f); p.LineTo(c + d * 9f + s * 4.5f); p.LineTo(c + d * 9f - s * 4.5f); p.ClosePath(); p.Fill();
                    }
                    break;
                default:
                    // An orbit: a body in the middle, a tilted ring round it, an arrow's head going round.
                    p.BeginPath(); p.Arc(c, 4.2f, 0f, 360f); p.Fill();
                    float tilt = -22f * Mathf.Deg2Rad, ca = Mathf.Cos(tilt), sa = Mathf.Sin(tilt);
                    Vector2 On(float deg) { float t = deg * Mathf.Deg2Rad; var e = new Vector2(Mathf.Cos(t) * 15f, Mathf.Sin(t) * 6f); return c + new Vector2(e.x * ca - e.y * sa, e.x * sa + e.y * ca); }
                    p.BeginPath(); p.MoveTo(On(200f));
                    for (float d = 210f; d <= 500f; d += 10f) p.LineTo(On(d));
                    p.Stroke();
                    Vector2 tip = On(520f), back = On(498f), side = new Vector2(-(tip - back).y, (tip - back).x).normalized * 4.5f;
                    p.BeginPath(); p.MoveTo(tip + (tip - back).normalized * 2f); p.LineTo(back + side); p.LineTo(back - side); p.ClosePath(); p.Fill();
                    break;
            }
        }
    }
}
