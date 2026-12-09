using System.Text;
using System.Xml;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc.Tests
{
    /// <summary>The SVG writers: the HUD's pen, a scene's lines and names, text kept as text.</summary>
    public class SvgTests
    {
        static XmlDocument Parse(string svg) { var x = new XmlDocument(); x.LoadXml(svg); return x; }

        [Test]
        public void ThePenWritesWhatItDrawsAsPaths()
        {
            var svg = new StringBuilder();
            var p = new HudPen(svg, new Vector2(10f, 20f)) { strokeColor = new Color(1f, 0f, 0f, 0.5f), lineWidth = 2f };
            p.BeginPath(); p.MoveTo(Vector2.zero); p.LineTo(new Vector2(5f, 0f)); p.Stroke();
            p.fillColor = Color.white; p.BeginPath(); p.Arc(Vector2.zero, 3f, 0f, 360f); p.Fill();
            string s = svg.ToString();
            StringAssert.Contains("M10 20L15 20", s, "moved by the offset");
            StringAssert.Contains("stroke=\"#FF0000\"", s);
            StringAssert.Contains("stroke-opacity=\"0.5\"", s);
            StringAssert.Contains("fill=\"#FFFFFF\"", s);
            Parse("<svg xmlns=\"http://www.w3.org/2000/svg\">" + s + "</svg>");
        }

        [Test]
        public void TextIsEscaped() => Assert.AreEqual("a &lt;b&gt; &amp; &quot;c&quot;", SvgText.Escape("a <b> & \"c\""));

        [Test]
        public void ALineOfTheSceneIsAPathWithItsNameNearIt()
        {
            var eye = new GameObject("eye").AddComponent<Camera>();
            var line = new GameObject("beam").AddComponent<LineRenderer>();
            try
            {
                eye.transform.position = new Vector3(0f, 0f, -10f);
                eye.targetTexture = new RenderTexture(400, 300, 16);
                line.useWorldSpace = true; line.positionCount = 2; line.widthMultiplier = 0.1f;
                line.SetPositions(new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f) });
                line.startColor = line.endColor = Color.red;
                var labels = new[] { new SceneSvg.Label { at = new Vector3(0f, 0.5f, 0f), text = "Beam & co", colour = Color.white }, new SceneSvg.Label { at = new Vector3(50f, 0f, 0f), text = "far", colour = Color.white } };
                string svg = SceneSvg.Write(eye, new[] { line.gameObject }, labels);
                Assert.IsNotNull(svg);
                var doc = Parse(svg);
                Assert.AreEqual(1, doc.GetElementsByTagName("path").Count, "the beam");
                StringAssert.Contains("#FF0000", svg);
                StringAssert.Contains("Beam &amp; co", svg, "the name near it");
                StringAssert.DoesNotContain(">far<", svg, "not a name far from it");
            }
            finally
            {
                var rt = eye.targetTexture; eye.targetTexture = null; Object.DestroyImmediate(rt);
                Object.DestroyImmediate(eye.gameObject); Object.DestroyImmediate(line.gameObject);
            }
        }

        [Test]
        public void AnElementNotOnAPanelIsNotWritten() => Assert.IsNull(PanelSvg.Write(new VisualElement()));
    }
}
