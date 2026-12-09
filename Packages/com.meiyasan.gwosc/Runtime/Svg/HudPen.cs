using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// What the HUD draws by hand (the strips, the Q-transform's overlay, the icons) goes through this pen: on the
    /// screen it passes each stroke to the element's Painter2D, and for an SVG it writes the same strokes as paths.
    /// It has Painter2D's names, so drawing code reads the same either way.
    /// </summary>
    public sealed class HudPen
    {
        readonly Painter2D painter;
        readonly StringBuilder svg;
        readonly Vector2 offset;
        readonly StringBuilder path = new();
        Color stroke = Color.black, fill = Color.white;
        float width = 1f;
        LineCap cap = LineCap.Butt;
        LineJoin join = LineJoin.Miter;
        bool started;

        /// <summary>A pen on the screen, through an element's painter.</summary>
        public HudPen(Painter2D painter) { this.painter = painter; }
        /// <summary>A pen into an SVG: what is drawn at (0, 0) lands at <paramref name="offset"/>.</summary>
        public HudPen(StringBuilder svg, Vector2 offset) { this.svg = svg; this.offset = offset; }

        public Color strokeColor { get => stroke; set { stroke = value; if (painter != null) painter.strokeColor = value; } }
        public Color fillColor { get => fill; set { fill = value; if (painter != null) painter.fillColor = value; } }
        public float lineWidth { get => width; set { width = value; if (painter != null) painter.lineWidth = value; } }
        public LineCap lineCap { get => cap; set { cap = value; if (painter != null) painter.lineCap = value; } }
        public LineJoin lineJoin { get => join; set { join = value; if (painter != null) painter.lineJoin = value; } }

        public void BeginPath() { painter?.BeginPath(); path.Clear(); started = false; }
        public void MoveTo(Vector2 p) { painter?.MoveTo(p); Point('M', p); started = true; }
        public void LineTo(Vector2 p) { painter?.LineTo(p); Point(started ? 'L' : 'M', p); started = true; }
        public void ClosePath() { painter?.ClosePath(); if (svg != null) path.Append('Z'); }

        /// <summary>An arc round <paramref name="centre"/>, from one angle to another in degrees, clockwise on the
        /// screen; joined by a line to what was drawn before, as Painter2D's.</summary>
        public void Arc(Vector2 centre, float radius, float from, float to)
        {
            painter?.Arc(centre, radius, from, to);
            if (svg == null) return;
            if (to < from) to += 360f;
            int n = Mathf.Max(8, Mathf.CeilToInt((to - from) / 6f));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                LineTo(centre + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }

        public void Stroke()
        {
            painter?.Stroke();
            if (svg == null || path.Length == 0 || stroke.a <= 0f) return;
            svg.Append("<path d=\"").Append(path).Append("\" fill=\"none\" stroke=\"").Append(SvgText.Colour(stroke)).Append('"');
            if (stroke.a < 1f) svg.Append(" stroke-opacity=\"").Append(SvgText.N(stroke.a)).Append('"');
            svg.Append(" stroke-width=\"").Append(SvgText.N(width)).Append('"');
            if (cap != LineCap.Butt) svg.Append(" stroke-linecap=\"round\"");
            if (join != LineJoin.Miter) svg.Append(join == LineJoin.Round ? " stroke-linejoin=\"round\"" : " stroke-linejoin=\"bevel\"");
            svg.Append("/>\n");
        }

        public void Fill()
        {
            painter?.Fill();
            if (svg == null || path.Length == 0 || fill.a <= 0f) return;
            svg.Append("<path d=\"").Append(path).Append("\" fill=\"").Append(SvgText.Colour(fill)).Append('"');
            if (fill.a < 1f) svg.Append(" fill-opacity=\"").Append(SvgText.N(fill.a)).Append('"');
            svg.Append("/>\n");
        }

        void Point(char op, Vector2 p)
        {
            if (svg == null) return;
            p += offset;
            path.Append(op).Append(SvgText.N(p.x)).Append(' ').Append(SvgText.N(p.y));
        }
    }
}
