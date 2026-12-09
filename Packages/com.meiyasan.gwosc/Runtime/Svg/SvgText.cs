using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Gwosc
{
    /// <summary>The small pieces every SVG written here is made of: numbers, colours, text, pictures.</summary>
    public static class SvgText
    {
        public static string N(float v) => (Mathf.Abs(v) < 1e-4f ? 0f : v).ToString("0.##", CultureInfo.InvariantCulture);

        public static string Colour(Color c)
        {
            c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b));
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }

        public static string Escape(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char ch in s)
                switch (ch)
                {
                    case '&': b.Append("&amp;"); break;
                    case '<': b.Append("&lt;"); break;
                    case '>': b.Append("&gt;"); break;
                    case '"': b.Append("&quot;"); break;
                    default: if (ch >= ' ' || ch == '\t') b.Append(ch); break;
                }
            return b.ToString();
        }

        public static string Open(float x, float y, float width, float height)
            => "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" " +
               $"width=\"{N(width)}\" height=\"{N(height)}\" viewBox=\"{N(x)} {N(y)} {N(width)} {N(height)}\">\n";

        /// <summary>A picture placed in the SVG at that rectangle, stretched to it, as a PNG inside the file.</summary>
        public static void Image(StringBuilder svg, byte[] png, Rect at, float opacity = 1f)
        {
            if (png == null) return;
            svg.Append($"<image x=\"{N(at.x)}\" y=\"{N(at.y)}\" width=\"{N(at.width)}\" height=\"{N(at.height)}\" preserveAspectRatio=\"none\"");
            if (opacity < 1f) svg.Append($" opacity=\"{N(opacity)}\"");
            svg.Append(" xlink:href=\"data:image/png;base64,").Append(Convert.ToBase64String(png)).Append("\"/>\n");
        }

        /// <summary>A texture's pixels as a PNG, whether it can be read or not (it is drawn into a texture that can);
        /// <paramref name="part"/>: the part of it, in pixels from the bottom left (null: all of it).</summary>
        public static byte[] Png(Texture texture, Rect? part = null)
        {
            if (texture == null) return null;
            Rect r = part ?? new Rect(0, 0, texture.width, texture.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
                copy.Apply();
                var png = copy.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(copy);
                return png;
            }
            finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
