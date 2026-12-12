using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// Every gravitational-wave event as one picture, to choose one from: a circle cut into the observing runs. Round
    /// the circle is time (a run's section as wide as the run was long, an event where it fell in its run), out from
    /// the middle is distance, a disc's size is the two masses together and its strength how clearly it was heard
    /// (signal to noise). A click on a disc chooses the event; a click in a section, or on its name, shows that run
    /// alone, opened out to the whole circle; a click outside the circle, or on All runs, comes back.
    /// After "The cosmic neighborhood of gravitational waves" (D. Davis, R. Udall / Caltech / LIGO-Virgo-KAGRA,
    /// 2025): the idea of the picture, drawn anew here from GWOSC's own list.
    /// </summary>
    public sealed class MergerPopulation : VisualElement
    {
        public struct Dot { public GwoscCatalog.PopulationEvent of; public Vector2 at; public float size, strength; public int run; }
        public struct Section { public int run; public float from, to; public int count; }

        /// <summary>The colours of the runs' discs.</summary>
        public static readonly Color[] RunColours =
        {
            new(0.42f, 0.56f, 0.9f), new(1f, 0.66f, 0.35f), new(0.45f, 0.75f, 0.45f), new(0.95f, 0.42f, 0.36f), new(0.75f, 0.5f, 0.95f), new(0.35f, 0.82f, 0.85f),
        };

        /// <summary>
        /// Where each event's disc is, in a circle of radius 1 round (0, 0), y up: the angle from the top, clockwise
        /// with time; all the runs (<paramref name="focus"/> under 0), each at least a twelfth of the circle so that
        /// a short run is seen, or one run alone over the whole circle. The distance is by its square root, out
        /// to the farthest shown (0.94 of the radius), so the near events are not one heap in the middle.
        /// </summary>
        public static List<Dot> Place(IReadOnlyList<GwoscCatalog.PopulationEvent> events, int focus, List<Section> sections)
        {
            sections.Clear();
            var runs = GwoscCatalog.Runs;
            var counts = new int[runs.Length];
            foreach (var e in events) { int r = GwoscCatalog.RunOf(e.gps); if (r >= 0) counts[r]++; }
            if (focus >= 0 && focus < runs.Length) sections.Add(new Section { run = focus, from = 0f, to = 360f, count = counts[focus] });
            else
            {
                // (Runs with nothing in them take no room.)
                double whole = 0; var share = new double[runs.Length];
                for (int i = 0; i < runs.Length; i++) if (counts[i] > 0) { share[i] = runs[i].to - runs[i].from; whole += share[i]; }
                double least = whole / 12.0, sum = 0;
                for (int i = 0; i < runs.Length; i++) if (counts[i] > 0) { share[i] = Math.Max(share[i], least); sum += share[i]; }
                float at = 0f;
                for (int i = 0; i < runs.Length; i++)
                {
                    if (counts[i] == 0) continue;
                    float wide = (float)(360.0 * share[i] / sum);
                    sections.Add(new Section { run = i, from = at, to = at + wide, count = counts[i] });
                    at += wide;
                }
            }
            double far = 1;
            foreach (var e in events) { int r = GwoscCatalog.RunOf(e.gps); if (r >= 0 && (focus < 0 || r == focus)) far = Math.Max(far, e.mpc); }
            var dots = new List<Dot>();
            foreach (var e in events)
            {
                int r = GwoscCatalog.RunOf(e.gps);
                int s = sections.FindIndex(x => x.run == r);
                if (s < 0) continue;
                var sec = sections[s];
                // (A little in from the section's edges: a disc is not cut by the line.)
                float within = (float)((e.gps - runs[r].from) / (runs[r].to - runs[r].from));
                float angle = Mathf.Lerp(sec.from, sec.to, Mathf.Lerp(0.04f, 0.96f, within)) * Mathf.Deg2Rad;
                float out_ = 0.94f * Mathf.Sqrt((float)(e.mpc / far));
                dots.Add(new Dot
                {
                    of = e, run = r, at = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * out_,
                    size = Mathf.Clamp(0.0034f * Mathf.Sqrt((float)e.Total), 0.006f, 0.06f) * (focus >= 0 ? 1.3f : 1f),
                    strength = Mathf.Lerp(0.28f, 0.95f, Mathf.Clamp01(((float)e.snr - 8f) / 22f)),
                });
            }
            // (The large ones first: a small one over a large one can still be clicked.)
            dots.Sort((x, y) => y.size.CompareTo(x.size));
            return dots;
        }

        readonly IReadOnlyList<GwoscCatalog.PopulationEvent> events;
        readonly Action<GwoscCatalog.PopulationEvent> chosen;
        readonly Action closed;
        readonly List<Section> sections = new();
        readonly List<Label> names = new();
        List<Dot> dots = new();
        int focus = -1, hovered = -1;
        readonly VisualElement chart;
        readonly Label title, about, tip;
        readonly Button back;

        /// <summary>The run shown alone (-1: all of them).</summary>
        public int ShownRun { get => focus; set { focus = value; Lay(); } }

        public MergerPopulation(IReadOnlyList<GwoscCatalog.PopulationEvent> events, Action<GwoscCatalog.PopulationEvent> chosen, Action closed)
        {
            this.events = events; this.chosen = chosen; this.closed = closed;
            style.position = Position.Absolute; style.left = 0; style.right = 0; style.top = 0; style.bottom = 0;
            style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.975f);
            chart = new VisualElement();
            chart.style.position = Position.Absolute; chart.style.left = 0; chart.style.right = 0; chart.style.top = 0; chart.style.bottom = 0;
            chart.generateVisualContent += Draw;
            Add(chart);
            title = Text("", 26, true); title.style.left = 36; title.style.top = 28;
            about = Text("", 15, false); about.style.left = 36; about.style.top = 66; about.style.maxWidth = 460; about.style.whiteSpace = WhiteSpace.Normal; about.style.color = new Color(1f, 1f, 1f, 0.7f);
            var credit = Text("After \"The cosmic neighborhood of gravitational waves\" (D. Davis, R. Udall / Caltech / LIGO-Virgo-KAGRA). Data: GWOSC.", 12, false);
            credit.style.left = 36; credit.style.bottom = 22; credit.style.color = new Color(1f, 1f, 1f, 0.5f);
            back = Plain("All runs", () => ShownRun = -1); back.style.left = 36; back.style.top = 150;
            var close = Plain("Close", () => this.closed?.Invoke()); close.style.right = 36; close.style.top = 84;
            tip = Text("", 15, true); tip.pickingMode = PickingMode.Ignore;
            tip.style.backgroundColor = new Color(0.06f, 0.07f, 0.1f, 0.95f); tip.style.paddingLeft = tip.style.paddingRight = 10; tip.style.paddingTop = tip.style.paddingBottom = 6;
            tip.style.borderTopLeftRadius = tip.style.borderTopRightRadius = tip.style.borderBottomLeftRadius = tip.style.borderBottomRightRadius = 8;
            tip.style.display = DisplayStyle.None;
            RegisterCallback<GeometryChangedEvent>(_ => Lay());
            RegisterCallback<PointerMoveEvent>(e => Hover(e.localPosition));
            RegisterCallback<PointerLeaveEvent>(_ => { hovered = -1; tip.style.display = DisplayStyle.None; chart.MarkDirtyRepaint(); });
            RegisterCallback<ClickEvent>(e => Click(e.localPosition));
            Lay();
        }

        Label Text(string text, int size, bool bold)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute; l.style.fontSize = size; l.style.color = Color.white;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            Add(l);
            return l;
        }

        Button Plain(string text, Action click)
        {
            var b = new Button(click) { text = text, focusable = false };
            var s = b.style;
            s.position = Position.Absolute; s.fontSize = 16; s.color = Color.white; s.height = 36; s.paddingLeft = s.paddingRight = 16;
            s.backgroundColor = new Color(0.19f, 0.21f, 0.26f, 0.95f);
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 9;
            b.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            Add(b);
            return b;
        }

        // The circle in the element: its middle and its radius, in the element's own pixels.
        void Circle(out Vector2 middle, out float radius)
        {
            var r = contentRect;
            radius = Mathf.Max(40f, Mathf.Min(r.width * 0.5f - 60f, r.height * 0.5f - 60f));
            middle = new Vector2(r.width * 0.5f + Mathf.Min(120f, r.width * 0.08f), r.height * 0.5f);
        }

        Vector2 Pixel(Vector2 unit, Vector2 middle, float radius) => middle + new Vector2(unit.x, -unit.y) * radius;

        void Lay()
        {
            dots = Place(events, focus, sections);
            var runs = GwoscCatalog.Runs;
            title.text = focus >= 0 ? $"Observing run {runs[focus].name}" : "The population of gravitational waves";
            int shown = 0; foreach (var s in sections) shown += s.count;
            about.text = $"{shown} events. Round the circle: time. Out from the middle: distance. Size: the two masses together. Strength: how clearly it was heard. Click a disc to see that merger"
                + (focus >= 0 ? "; click outside the circle to come back to all the runs." : "; click a section to open that run out to the whole circle.");
            back.style.display = focus >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Circle(out var middle, out float radius);
            foreach (var n in names) n.RemoveFromHierarchy();
            names.Clear();
            if (focus < 0)
                foreach (var s in sections)
                {
                    float mid = (s.from + s.to) * 0.5f * Mathf.Deg2Rad;
                    var l = Text($"{runs[s.run].name}  ({s.count})", 20, true);
                    l.style.color = RunColours[s.run % RunColours.Length];
                    var at = Pixel(new Vector2(Mathf.Sin(mid), Mathf.Cos(mid)) * 1.1f, middle, radius);
                    l.style.left = at.x; l.style.top = at.y; l.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                    names.Add(l);
                }
            tip.BringToFront();
            hovered = -1; tip.style.display = DisplayStyle.None;
            chart.MarkDirtyRepaint();
        }

        int DotAt(Vector2 local)
        {
            Circle(out var middle, out float radius);
            // (The smallest that holds the pointer: the dots are in order of size, large first.)
            for (int i = dots.Count - 1; i >= 0; i--)
                if ((Pixel(dots[i].at, middle, radius) - local).magnitude <= Mathf.Max(6f, dots[i].size * radius)) return i;
            return -1;
        }

        /// <summary>The run whose section holds a place of the element (-1: outside the circle).</summary>
        public int SectionAt(Vector2 local)
        {
            Circle(out var middle, out float radius);
            Vector2 d = local - middle;
            if (d.magnitude > radius) return -1;
            float angle = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg; if (angle < 0f) angle += 360f;
            foreach (var s in sections) if (angle >= s.from && angle < s.to) return s.run;
            return -1;
        }

        void Hover(Vector2 local)
        {
            int now = DotAt(local);
            if (now != hovered) { hovered = now; chart.MarkDirtyRepaint(); }
            if (now < 0) { tip.style.display = DisplayStyle.None; return; }
            var e = dots[now].of;
            tip.text = $"{e.name}\n{e.m1:0.#} + {e.m2:0.#} solar masses\n{e.mpc:N0} Mpc away, signal to noise {e.snr:0.#}";
            tip.style.display = DisplayStyle.Flex;
            tip.style.left = local.x + 18f; tip.style.top = local.y + 14f;
        }

        void Click(Vector2 local)
        {
            int dot = DotAt(local);
            if (dot >= 0) { chosen?.Invoke(dots[dot].of); return; }
            int run = SectionAt(local);
            if (focus >= 0) { if (run < 0) ShownRun = -1; }
            else if (run >= 0) ShownRun = run;
        }

        void Draw(MeshGenerationContext ctx)
        {
            Circle(out var middle, out float radius);
            var p = ctx.painter2D;
            p.lineWidth = 2f; p.strokeColor = new Color(1f, 1f, 1f, 0.45f);
            p.BeginPath(); p.Arc(middle, radius, 0f, 360f); p.Stroke();
            // Rings of distance, faint; the sections' edges.
            p.lineWidth = 1f; p.strokeColor = new Color(1f, 1f, 1f, 0.08f);
            foreach (float ring in new[] { 0.25f, 0.5f, 0.75f }) { p.BeginPath(); p.Arc(middle, radius * ring, 0f, 360f); p.Stroke(); }
            if (focus < 0)
            {
                p.strokeColor = new Color(1f, 0.45f, 0.4f, 0.6f);
                foreach (var s in sections)
                {
                    float a = s.from * Mathf.Deg2Rad;
                    p.BeginPath(); p.MoveTo(middle); p.LineTo(Pixel(new Vector2(Mathf.Sin(a), Mathf.Cos(a)), middle, radius)); p.Stroke();
                }
            }
            for (int i = 0; i < dots.Count; i++)
            {
                var d = dots[i];
                var c = RunColours[d.run % RunColours.Length]; c.a = d.strength * (hovered >= 0 && hovered != i ? 0.6f : 1f);
                p.fillColor = c;
                p.BeginPath(); p.Arc(Pixel(d.at, middle, radius), Mathf.Max(2.5f, d.size * radius), 0f, 360f); p.Fill();
                if (i == hovered) { p.strokeColor = Color.white; p.lineWidth = 2f; p.BeginPath(); p.Arc(Pixel(d.at, middle, radius), Mathf.Max(2.5f, d.size * radius) + 2f, 0f, 360f); p.Stroke(); }
            }
        }
    }
}
