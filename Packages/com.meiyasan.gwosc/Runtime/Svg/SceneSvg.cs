using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// Some objects of the scene (and what is under them) as an SVG, as a camera sees them, with nothing else:
    /// their lines (the beams, the wires, the rings: LineRenderers) as paths of their colour and width, their names
    /// as text, and their solid parts (meshes, the sheet of space with its wave) as one picture on no background,
    /// see-through where nothing of them is. The page is cut to what is drawn.
    ///
    /// The picture is drawn twice, on black and on white: what differs between the two is background showing
    /// through, which is right for the additive glows as for the solid parts.
    /// </summary>
    public static class SceneSvg
    {
        /// <summary>A name on the scene: where it is, what it says, in what colour.</summary>
        public struct Label { public Vector3 at; public string text; public Color colour; }

        const int Layer = 31;
        const string Fonts = "Inter, 'Helvetica Neue', Helvetica, Arial, sans-serif";

        /// <param name="camera">The camera it is seen through, at its own size in pixels.</param>
        /// <param name="objects">What is drawn, with all that is under each.</param>
        /// <param name="labels">Names on the scene: those at or near what is drawn are written on it.</param>
        /// <param name="fine">How many pixels of the picture to a unit of the page each way (2: sharp when enlarged).</param>
        public static string Write(Camera camera, IList<GameObject> objects, IEnumerable<Label> labels = null, int fine = 2)
        {
            if (camera == null || objects == null || objects.Count == 0) return null;
            int width = Mathf.Max(1, camera.pixelWidth), height = Mathf.Max(1, camera.pixelHeight);
            var lines = new List<LineRenderer>(); var solids = new List<Renderer>();
            var seen = new HashSet<Renderer>();
            Bounds? around = null;
            foreach (var go in objects)
            {
                if (go == null || !go.activeInHierarchy) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || !seen.Add(r)) continue;
                    if (r is LineRenderer l) lines.Add(l); else solids.Add(r);
                    if (around == null) around = r.bounds; else { var b = around.Value; b.Encapsulate(r.bounds); around = b; }
                }
            }
            if (around == null) return null;

            var body = new StringBuilder();
            Rect drawn = Rect.zero; bool any = false;
            void Grow(Rect r) { drawn = any ? Rect.MinMaxRect(Mathf.Min(drawn.xMin, r.xMin), Mathf.Min(drawn.yMin, r.yMin), Mathf.Max(drawn.xMax, r.xMax), Mathf.Max(drawn.yMax, r.yMax)) : r; any = true; }

            // The solid parts: one picture, and how far they are in each pixel (to hide the lines behind them).
            float[] depth = null;
            if (solids.Count > 0)
            {
                var png = Picture(camera, solids, width * fine, height * fine, out RectInt used, width, height, out depth);
                if (png != null)
                {
                    var at = new Rect(used.x / (float)fine, height - (used.y + used.height) / (float)fine, used.width / (float)fine, used.height / (float)fine);
                    SvgText.Image(body, png, at);
                    Grow(at);
                }
            }

            // The lines, over it.
            Rect pixels = camera.pixelRect;
            Vector2 OnPage(Vector3 world, out bool front)
            {
                Vector3 s = camera.WorldToScreenPoint(world);
                front = s.z > 0f;
                return new Vector2(s.x - pixels.x, height - (s.y - pixels.y));
            }
            // Whether a point of a line is in sight: nothing solid nearer the camera in its pixel.
            Transform eyeAt = camera.transform;
            bool Seen(Vector3 world, Vector2 page)
            {
                if (depth == null) return true;
                int x = Mathf.FloorToInt(page.x), y = Mathf.FloorToInt(height - page.y);
                if (x < 0 || y < 0 || x >= width || y >= height) return true;
                float solid = depth[y * width + x];
                float here = Vector3.Dot(world - eyeAt.position, eyeAt.forward);
                return here <= solid + Mathf.Max(0.02f, 0.004f * here);
            }
            int gradients = 0;
            foreach (var l in lines)
            {
                int n = l.positionCount; if (n < 2) continue;
                var points = new Vector3[n]; l.GetPositions(points);
                var d = new StringBuilder(); bool ok = true; Vector2 lo = new(float.MaxValue, float.MaxValue), hi = new(float.MinValue, float.MinValue);
                Vector2 first = default, last = default;
                var world = new Vector3[l.loop ? n + 1 : n];
                for (int i = 0; i < n; i++) world[i] = l.useWorldSpace ? points[i] : l.transform.TransformPoint(points[i]);
                if (l.loop) world[n] = world[0];
                for (int i = 0; i < world.Length && ok; i++) { OnPage(world[i], out bool front); ok = front; }
                if (!ok) continue;
                first = OnPage(world[0], out _); last = OnPage(world[world.Length - 1], out _);
                // Along the line a few pixels at a time: the parts with a solid part in front of them are left
                // out, so the line goes behind the laser's box as on the screen, not over it.
                bool open = false; Vector2 held = default;
                for (int i = 0; i + 1 < world.Length; i++)
                {
                    Vector2 a0 = OnPage(world[i], out _), a1 = OnPage(world[i + 1], out _);
                    int steps = Mathf.Clamp(Mathf.CeilToInt((a1 - a0).magnitude / 2f), 1, 4000);
                    for (int k = i == 0 ? 0 : 1; k <= steps; k++)
                    {
                        Vector3 w = Vector3.Lerp(world[i], world[i + 1], k / (float)steps);
                        Vector2 p = OnPage(w, out _);
                        bool inSight = Seen(w, p);
                        // (A run in sight is written by its ends and its corners only: a straight beam is two points.)
                        if (inSight && !open) { d.Append('M').Append(SvgText.N(p.x)).Append(' ').Append(SvgText.N(p.y)); lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
                        else if (inSight && k == steps) { d.Append('L').Append(SvgText.N(p.x)).Append(' ').Append(SvgText.N(p.y)); lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
                        else if (!inSight && open) { d.Append('L').Append(SvgText.N(held.x)).Append(' ').Append(SvgText.N(held.y)); lo = Vector2.Min(lo, held); hi = Vector2.Max(hi, held); }
                        held = p; open = inSight;
                    }
                }
                if (d.Length == 0) continue;
                // (Its width in world units at its middle, as so many pixels there.)
                Vector3 mid = l.useWorldSpace ? points[n / 2] : l.transform.TransformPoint(points[n / 2]);
                float worldWidth = l.widthMultiplier * l.widthCurve.Evaluate(0.5f);
                float px = (OnPage(mid + camera.transform.right * worldWidth, out _) - OnPage(mid, out _)).magnitude;
                Color a = l.startColor, b = l.endColor;
                if (l.sharedMaterial != null && l.sharedMaterial.HasProperty("_Color")) { var tint = l.sharedMaterial.color; a *= tint; b *= tint; }
                if (a.a <= 0.002f && b.a <= 0.002f) continue;
                string stroke;
                if (a == b) stroke = $"stroke=\"{SvgText.Colour(a)}\"" + (a.a < 1f ? $" stroke-opacity=\"{SvgText.N(a.a)}\"" : "");
                else
                {
                    string id = "line" + gradients++;
                    body.Append($"<linearGradient id=\"{id}\" gradientUnits=\"userSpaceOnUse\" x1=\"{SvgText.N(first.x)}\" y1=\"{SvgText.N(first.y)}\" x2=\"{SvgText.N(last.x)}\" y2=\"{SvgText.N(last.y)}\">" +
                                $"<stop offset=\"0\" stop-color=\"{SvgText.Colour(a)}\" stop-opacity=\"{SvgText.N(a.a)}\"/><stop offset=\"1\" stop-color=\"{SvgText.Colour(b)}\" stop-opacity=\"{SvgText.N(b.a)}\"/></linearGradient>\n");
                    stroke = $"stroke=\"url(#{id})\"";
                }
                body.Append($"<path d=\"{d}\" fill=\"none\" {stroke} stroke-width=\"{SvgText.N(Mathf.Max(0.3f, px))}\"" + (l.numCapVertices > 0 ? " stroke-linecap=\"round\"" : "") + " stroke-linejoin=\"round\"/>\n");
                Grow(Rect.MinMaxRect(lo.x - px, lo.y - px, hi.x + px, hi.y + px));
            }

            // The names at or near what is drawn, as the HUD shows them: bold, on a dark rounded box, over their place.
            // (The box nearly solid: the HUD's is see-through over the night, which on a light page turned it grey
            // and the coloured names faint on it.)
            if (labels != null)
            {
                var near = around.Value; near.Expand(Mathf.Max(1.5f, 0.15f * near.size.magnitude));
                foreach (var label in labels)
                {
                    if (string.IsNullOrEmpty(label.text) || !near.Contains(label.at)) continue;
                    var p = OnPage(label.at, out bool front); if (!front) continue;
                    const float size = 16f, padX = 8f, padY = 2f;
                    float w = label.text.Length * size * 0.56f + 2f * padX, h = size * 1.2f + 2f * padY;
                    var box = new Rect(p.x - w * 0.5f, p.y - h, w, h);
                    body.Append($"<g><rect x=\"{SvgText.N(box.x)}\" y=\"{SvgText.N(box.y)}\" width=\"{SvgText.N(w)}\" height=\"{SvgText.N(h)}\" rx=\"6\" fill=\"#080A10\" fill-opacity=\"0.88\"/>");
                    body.Append($"<text x=\"{SvgText.N(p.x)}\" y=\"{SvgText.N(box.y + padY + size * 0.95f)}\" font-family=\"{Fonts}\" font-size=\"{SvgText.N(size)}\" font-weight=\"bold\" text-anchor=\"middle\" fill=\"{SvgText.Colour(label.colour)}\"" +
                                (label.colour.a < 1f ? $" fill-opacity=\"{SvgText.N(label.colour.a)}\"" : "") + $">{SvgText.Escape(label.text)}</text></g>\n");
                    Grow(box);
                }
            }
            if (!any) return null;

            const float margin = 8f;
            drawn = Rect.MinMaxRect(drawn.xMin - margin, drawn.yMin - margin, drawn.xMax + margin, drawn.yMax + margin);
            return SvgText.Open(drawn.x, drawn.y, drawn.width, drawn.height) + body + "</svg>\n";
        }

        // The solid parts alone, drawn on black and on white by a camera of its own; the PNG of the part of the
        // frame they cover, and where that is (pixels from the bottom left). Null when they cover nothing.
        static byte[] Picture(Camera camera, List<Renderer> solids, int width, int height, out RectInt used, int depthWidth, int depthHeight, out float[] depth)
        {
            used = default; depth = null;
            var layers = new Dictionary<GameObject, int>();
            var eye = new GameObject("SVG camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 8 });
            var before = RenderTexture.active;
            try
            {
                foreach (var r in solids) if (!layers.ContainsKey(r.gameObject)) { layers[r.gameObject] = r.gameObject.layer; r.gameObject.layer = Layer; }
                eye.CopyFrom(camera);
                eye.enabled = false; eye.rect = new Rect(0, 0, 1, 1); eye.targetTexture = rt;
                eye.cullingMask = 1 << Layer; eye.clearFlags = CameraClearFlags.SolidColor;
                Color32[] Shot(Color background)
                {
                    eye.backgroundColor = background; eye.Render();
                    RenderTexture.active = rt;
                    var t = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                    t.ReadPixels(new Rect(0, 0, width, height), 0, 0); t.Apply();
                    var px = t.GetPixels32(); Object.DestroyImmediate(t);
                    return px;
                }
                var dark = Shot(Color.black); var light = Shot(Color.white);
                depth = Depth(eye, depthWidth, depthHeight);

                var outPx = new Color32[dark.Length];
                int x0 = width, y0 = height, x1 = -1, y1 = -1;
                for (int i = 0; i < dark.Length; i++)
                {
                    Color32 k = dark[i], w = light[i];
                    // (What shows the background: how much lighter it comes out on white than on black.)
                    float through = ((w.r - k.r) + (w.g - k.g) + (w.b - k.b)) / (3f * 255f);
                    float a = Mathf.Clamp01(1f - through);
                    if (a < 1f / 255f) continue;
                    outPx[i] = new Color32((byte)Mathf.Min(255f, k.r / a), (byte)Mathf.Min(255f, k.g / a), (byte)Mathf.Min(255f, k.b / a), (byte)Mathf.RoundToInt(a * 255f));
                    int x = i % width, y = i / width;
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
                if (x1 < 0) return null;
                used = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
                var crop = new Color32[used.width * used.height];
                for (int y = 0; y < used.height; y++) System.Array.Copy(outPx, (y0 + y) * width + x0, crop, y * used.width, used.width);
                var tex = new Texture2D(used.width, used.height, TextureFormat.RGBA32, false, false);
                tex.SetPixels32(crop); tex.Apply();
                var png = tex.EncodeToPNG(); Object.DestroyImmediate(tex);
                return png;
            }
            finally
            {
                foreach (var kv in layers) if (kv.Key != null) kv.Key.layer = kv.Value;
                RenderTexture.active = before;
                if (eye != null) { eye.targetTexture = null; Object.DestroyImmediate(eye.gameObject); }
                RenderTexture.ReleaseTemporary(rt);
            }
        }
        // How far the solid parts are from the camera in each pixel (along its view; far where there is none), drawn
        // by the depth shader in place of theirs. Null when that shader is not there: no line is then hidden.
        static float[] Depth(Camera eye, int width, int height)
        {
            var shader = Shader.Find("Hidden/GWOSC/SvgDepth");
            if (shader == null || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)) return null;
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.RFloat, 24) { msaaSamples = 1 });
            var before = RenderTexture.active; var target = eye.targetTexture; var ground = eye.backgroundColor;
            try
            {
                eye.targetTexture = rt; eye.backgroundColor = new Color(1e9f, 1e9f, 1e9f, 1e9f);
                eye.RenderWithShader(shader, "RenderType");
                RenderTexture.active = rt;
                var t = new Texture2D(width, height, TextureFormat.RFloat, false, true);
                t.ReadPixels(new Rect(0, 0, width, height), 0, 0); t.Apply();
                var values = t.GetPixelData<float>(0).ToArray();
                Object.DestroyImmediate(t);
                return values;
            }
            finally { eye.targetTexture = target; eye.backgroundColor = ground; RenderTexture.active = before; RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
