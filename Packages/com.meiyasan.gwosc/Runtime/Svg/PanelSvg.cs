using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// A HUD panel (any UI Toolkit element and what is inside it) written as an SVG of shapes and text, as it
    /// stands on the screen: each element's background and border as a rectangle with its rounded corners, its
    /// text as text, its background picture as a picture, and what is drawn by hand through <see cref="Paint"/>
    /// as paths. What overflows a box that hides its overflow is clipped to it there too.
    ///
    /// Drawing that goes straight to a Painter2D, not through <see cref="Paint"/>, is not seen and is left out.
    /// </summary>
    public static class PanelSvg
    {
        /// <summary>The class of what is left out of the picture (the resize handles are, and anything given it).</summary>
        public const string LeaveOutClass = "svg-leave-out";

        static readonly ConditionalWeakTable<VisualElement, Action<HudPen, Rect>> drawn = new();
        static readonly Regex tag = new("<(/?)([a-zA-Z]+)(?:=([^>]*))?>");
        const string Fonts = "Inter, 'Helvetica Neue', Helvetica, Arial, sans-serif";

        /// <summary>Draws on the element by hand, both on the screen (each time it is repainted) and in its SVG:
        /// <paramref name="draw"/> is given a pen and the element's content rectangle, in its own units.</summary>
        public static void Paint(VisualElement element, Action<HudPen, Rect> draw)
        {
            drawn.Remove(element);
            drawn.Add(element, draw);
            element.generateVisualContent += ctx => draw(new HudPen(ctx.painter2D), element.contentRect);
        }

        /// <summary>The element as an SVG, at one unit a point of the panel; null when it is not on a panel or not laid out.</summary>
        public static string Write(VisualElement root)
        {
            if (root?.panel == null) return null;
            Rect box = root.worldBound;
            if (float.IsNaN(box.width) || box.width < 1f || box.height < 1f) return null;
            var svg = new StringBuilder();
            svg.Append(SvgText.Open(0, 0, box.width, box.height));
            int clips = 0;
            Element(root, -box.position, svg, ref clips);
            svg.Append("</svg>\n");
            return svg.ToString();
        }

        static void Element(VisualElement e, Vector2 shift, StringBuilder svg, ref int clips)
        {
            var s = e.resolvedStyle;
            if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity <= 0.001f) return;
            if (e.ClassListContains(LeaveOutClass) || e.ClassListContains(HudHandle.HandleClass)) return;
            Rect r = e.worldBound; r.position += shift;
            if (float.IsNaN(r.width) || float.IsNaN(r.height)) return;
            bool group = s.opacity < 0.999f;
            if (group) svg.Append($"<g opacity=\"{SvgText.N(s.opacity)}\">\n");

            Box(e, s, r, svg);
            if (drawn.TryGetValue(e, out var draw))
            {
                Vector2 origin = e.LocalToWorld(Vector2.zero) + shift;
                try { draw(new HudPen(svg, origin), e.contentRect); }
                catch (Exception x) { Debug.LogWarning($"SVG: {e.name ?? e.GetType().Name} could not be drawn: {x.Message}"); }
            }
            if (e is TextElement text && !string.IsNullOrEmpty(text.text)) Text(text, s, Inner(e, shift), svg);

            bool clip = Hides(e) && e.childCount > 0;
            if (clip)
            {
                string id = "clip" + clips++;
                svg.Append($"<clipPath id=\"{id}\"><rect x=\"{SvgText.N(r.x)}\" y=\"{SvgText.N(r.y)}\" width=\"{SvgText.N(r.width)}\" height=\"{SvgText.N(r.height)}\"/></clipPath>\n");
                svg.Append($"<g clip-path=\"url(#{id})\">\n");
            }
            foreach (var child in e.hierarchy.Children()) Element(child, shift, svg, ref clips);
            if (clip) svg.Append("</g>\n");
            if (group) svg.Append("</g>\n");
        }

        // Whether it hides what overflows it: the style as computed is not public, so it is read where it is
        // (else the inline style, and a scroll view's window, which always hides).
        static System.Reflection.PropertyInfo computed;
        static System.Reflection.PropertyInfo overflowOf;
        static bool Hides(VisualElement e)
        {
            if (e.style.overflow.keyword == StyleKeyword.Undefined && e.style.overflow.value == Overflow.Hidden) return true;
            if (e.ClassListContains(ScrollView.viewportUssClassName)) return true;
            try
            {
                computed ??= typeof(VisualElement).GetProperty("computedStyle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                object style = computed?.GetValue(e);
                if (style == null) return false;
                overflowOf ??= style.GetType().GetProperty("overflow");
                object value = overflowOf?.GetValue(style);
                return value != null && value.ToString() == "Hidden";
            }
            catch { return false; }
        }

        // The content box, inside the padding and border, on the page.
        static Rect Inner(VisualElement e, Vector2 shift)
        {
            Rect c = e.contentRect;
            Vector2 a = e.LocalToWorld(c.min) + shift, b = e.LocalToWorld(c.max) + shift;
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // The background, its picture and the border.
        static void Box(VisualElement e, IResolvedStyle s, Rect r, StringBuilder svg)
        {
            float tl = s.borderTopLeftRadius, tr = s.borderTopRightRadius, br = s.borderBottomRightRadius, bl = s.borderBottomLeftRadius;
            float most = 0.5f * Mathf.Min(r.width, r.height);
            tl = Mathf.Min(tl, most); tr = Mathf.Min(tr, most); br = Mathf.Min(br, most); bl = Mathf.Min(bl, most);
            Color bg = s.backgroundColor;
            if (bg.a > 0.001f && r.width > 0f && r.height > 0f)
            {
                svg.Append("<path d=\"").Append(Rounded(r, tl, tr, br, bl)).Append("\" fill=\"").Append(SvgText.Colour(bg)).Append('"');
                if (bg.a < 1f) svg.Append(" fill-opacity=\"").Append(SvgText.N(bg.a)).Append('"');
                svg.Append("/>\n");
            }

            var image = s.backgroundImage;
            Texture tex = image.texture != null ? image.texture : image.renderTexture != null ? image.renderTexture : image.sprite != null ? image.sprite.texture : null;
            if (tex != null && r.width > 0f && r.height > 0f)
            {
                Rect? part = image.sprite != null ? image.sprite.textureRect : null;
                try { SvgText.Image(svg, SvgText.Png(tex, part), r, s.unityBackgroundImageTintColor.a); }
                catch (Exception x) { Debug.LogWarning($"SVG: a picture could not be read: {x.Message}"); }
            }

            float wl = s.borderLeftWidth, wr = s.borderRightWidth, wt = s.borderTopWidth, wb = s.borderBottomWidth;
            if (wl + wr + wt + wb <= 0f) return;
            Color cl = s.borderLeftColor, cr = s.borderRightColor, ct = s.borderTopColor, cb = s.borderBottomColor;
            bool even = Mathf.Approximately(wl, wr) && Mathf.Approximately(wl, wt) && Mathf.Approximately(wl, wb) && cl == cr && cl == ct && cl == cb;
            if (even)
            {
                if (cl.a <= 0.001f) return;
                float h = wl * 0.5f;
                var inset = Rect.MinMaxRect(r.xMin + h, r.yMin + h, r.xMax - h, r.yMax - h);
                svg.Append("<path d=\"").Append(Rounded(inset, Mathf.Max(0f, tl - h), Mathf.Max(0f, tr - h), Mathf.Max(0f, br - h), Mathf.Max(0f, bl - h)))
                   .Append("\" fill=\"none\" stroke=\"").Append(SvgText.Colour(cl)).Append("\" stroke-width=\"").Append(SvgText.N(wl)).Append('"');
                if (cl.a < 1f) svg.Append(" stroke-opacity=\"").Append(SvgText.N(cl.a)).Append('"');
                svg.Append("/>\n");
                return;
            }
            // (Sides that differ: each as a band of its own, the corners square.)
            void Band(Rect b, Color c) { if (c.a > 0.001f && b.width > 0f && b.height > 0f) svg.Append($"<rect x=\"{SvgText.N(b.x)}\" y=\"{SvgText.N(b.y)}\" width=\"{SvgText.N(b.width)}\" height=\"{SvgText.N(b.height)}\" fill=\"{SvgText.Colour(c)}\"" + (c.a < 1f ? $" fill-opacity=\"{SvgText.N(c.a)}\"" : "") + "/>\n"); }
            Band(new Rect(r.x, r.y, r.width, wt), ct);
            Band(new Rect(r.x, r.yMax - wb, r.width, wb), cb);
            Band(new Rect(r.x, r.y + wt, wl, r.height - wt - wb), cl);
            Band(new Rect(r.xMax - wr, r.y + wt, wr, r.height - wt - wb), cr);
        }

        static string Rounded(Rect r, float tl, float tr, float br, float bl)
        {
            string n(float v) => SvgText.N(v);
            var d = new StringBuilder();
            d.Append($"M{n(r.xMin + tl)} {n(r.yMin)}H{n(r.xMax - tr)}");
            if (tr > 0f) d.Append($"A{n(tr)} {n(tr)} 0 0 1 {n(r.xMax)} {n(r.yMin + tr)}");
            d.Append($"V{n(r.yMax - br)}");
            if (br > 0f) d.Append($"A{n(br)} {n(br)} 0 0 1 {n(r.xMax - br)} {n(r.yMax)}");
            d.Append($"H{n(r.xMin + bl)}");
            if (bl > 0f) d.Append($"A{n(bl)} {n(bl)} 0 0 1 {n(r.xMin)} {n(r.yMax - bl)}");
            d.Append($"V{n(r.yMin + tl)}");
            if (tl > 0f) d.Append($"A{n(tl)} {n(tl)} 0 0 1 {n(r.xMin + tl)} {n(r.yMin)}");
            return d.Append('Z').ToString();
        }

        // ---- Text ------------------------------------------------------------------------------------------------
        // One run of text in one colour and weight (rich text's <color> and <b> become runs).
        struct Run { public string text; public Color? colour; public bool bold; }

        static List<Run> Runs(string text, bool rich)
        {
            var runs = new List<Run>();
            if (!rich) { runs.Add(new Run { text = text }); return runs; }
            var colours = new Stack<Color>(); int bolds = 0, at = 0;
            void Add(string piece) { if (piece.Length > 0) runs.Add(new Run { text = piece, colour = colours.Count > 0 ? colours.Peek() : null, bold = bolds > 0 }); }
            foreach (Match m in tag.Matches(text))
            {
                Add(text.Substring(at, m.Index - at)); at = m.Index + m.Length;
                bool close = m.Groups[1].Value == "/"; string name = m.Groups[2].Value.ToLowerInvariant();
                if (name == "color")
                {
                    if (close) { if (colours.Count > 0) colours.Pop(); }
                    else if (ColorUtility.TryParseHtmlString(m.Groups[3].Value.Trim('"', '\''), out var c)) colours.Push(c);
                }
                else if (name == "b") bolds += close ? -1 : 1;
            }
            Add(text.Substring(at));
            return runs;
        }

        static string Plain(string text, bool rich) => rich ? tag.Replace(text, "") : text;

        static void Text(TextElement e, IResolvedStyle s, Rect box, StringBuilder svg)
        {
            float size = s.fontSize > 0f ? s.fontSize : 14f;
            bool rich = e.enableRichText;
            string plain = Plain(e.text, rich);
            if (plain.Trim().Length == 0) return;
            float Measure(string t) => e.MeasureTextSize(t, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
            float lineHeight = Mathf.Max(size * 1.15f, e.MeasureTextSize("Hg", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).y);

            // The lines as the screen has them: wrapped at the box's width when the text wraps, cut with an
            // ellipsis when it is one line that would run out of a box hiding its overflow.
            var lines = new List<string>();
            foreach (var paragraph in plain.Split('\n'))
            {
                if (s.whiteSpace == WhiteSpace.Normal && box.width > 1f && Measure(paragraph) > box.width + 0.5f)
                {
                    string line = "";
                    foreach (var word in paragraph.Split(' '))
                    {
                        string trial = line.Length == 0 ? word : line + " " + word;
                        if (line.Length > 0 && Measure(trial) > box.width + 0.5f) { lines.Add(line); line = word; }
                        else line = trial;
                    }
                    lines.Add(line);
                }
                else lines.Add(paragraph);
            }
            bool cut = false;
            if (lines.Count == 1 && s.textOverflow == TextOverflow.Ellipsis && box.width > 1f && Measure(lines[0]) > box.width + 0.5f)
            {
                string t = lines[0];
                while (t.Length > 1 && Measure(t + "...") > box.width) t = t.Substring(0, t.Length - 1);
                lines[0] = t.TrimEnd() + "..."; cut = true;
            }

            TextAnchor align = s.unityTextAlign;
            int column = (int)align % 3, row = (int)align / 3;
            float x = column == 0 ? box.xMin : column == 1 ? box.center.x : box.xMax;
            string anchor = column == 0 ? "start" : column == 1 ? "middle" : "end";
            float height = lines.Count * lineHeight;
            float top = row == 0 ? box.yMin : row == 1 ? box.center.y - height * 0.5f : box.yMax - height;
            bool bold = s.unityFontStyleAndWeight == FontStyle.Bold || s.unityFontStyleAndWeight == FontStyle.BoldAndItalic;
            bool italic = s.unityFontStyleAndWeight == FontStyle.Italic || s.unityFontStyleAndWeight == FontStyle.BoldAndItalic;
            Color colour = s.color;

            svg.Append($"<text font-family=\"{Fonts}\" font-size=\"{SvgText.N(size)}\" fill=\"{SvgText.Colour(colour)}\"");
            if (colour.a < 1f) svg.Append($" fill-opacity=\"{SvgText.N(colour.a)}\"");
            if (bold) svg.Append(" font-weight=\"bold\"");
            if (italic) svg.Append(" font-style=\"italic\"");
            if (s.letterSpacing != 0f) svg.Append($" letter-spacing=\"{SvgText.N(s.letterSpacing)}\"");
            svg.Append($" text-anchor=\"{anchor}\" xml:space=\"preserve\">");
            // (Rich text, kept in its colours, when it is one line as it was written; else plain lines.)
            var runs = rich && lines.Count == 1 && !cut ? Runs(e.text, true) : null;
            for (int i = 0; i < lines.Count; i++)
            {
                float baseline = top + i * lineHeight + lineHeight * 0.5f + size * 0.35f;
                svg.Append($"<tspan x=\"{SvgText.N(x)}\" y=\"{SvgText.N(baseline)}\">");
                if (runs != null)
                    foreach (var run in runs)
                    {
                        if (run.colour == null && !run.bold) { svg.Append(SvgText.Escape(run.text)); continue; }
                        svg.Append("<tspan");
                        if (run.colour.HasValue) svg.Append($" fill=\"{SvgText.Colour(run.colour.Value)}\"");
                        if (run.bold) svg.Append(" font-weight=\"bold\"");
                        svg.Append('>').Append(SvgText.Escape(run.text)).Append("</tspan>");
                    }
                else svg.Append(SvgText.Escape(lines[i]));
                svg.Append("</tspan>");
            }
            svg.Append("</text>\n");
        }
    }
}
