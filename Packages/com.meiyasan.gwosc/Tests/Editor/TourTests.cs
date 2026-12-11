using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Gwosc.Tests
{
    /// <summary>The merger's tour behind Learn: read whole, its code where it says, its marks and actions on the scene's own parts.</summary>
    public class TourTests
    {
        const string TourPath = "Packages/com.meiyasan.gwosc/Runtime/Resources/" + MergerTour.ResourceName + ".json";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static TourFile Read() => JsonUtility.FromJson<TourFile>(File.ReadAllText(TourPath));

        [Test]
        public void TheTourIsWhole()
        {
            Assert.IsNotNull(Resources.Load<TextAsset>(MergerTour.ResourceName), "found where the tour looks for it");
            var t = Read();
            Assert.That(t.steps.Length, Is.InRange(4, 9), "a reasonable number of steps");
            foreach (var s in t.steps)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.title), "a step without a name");
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.shortTitle), s.title);
                Assert.LessOrEqual(s.shortTitle.Length, 10, s.title + ": its timeline name fits its mark");
                Assert.That(s.bullets.Length, Is.InRange(2, 4), s.title + ": two to four points");
                foreach (var text in new[] { s.title, s.shortTitle, s.code ?? "" }.Concat(s.bullets))
                    Assert.IsTrue(text.All(c => c < 128), $"{s.title}: plain ASCII ({text})");
            }
            // Every view of the story is told.
            foreach (MergerStage stage in Enum.GetValues(typeof(MergerStage)))
                Assert.IsTrue(t.steps.Any(s => s.actions.Any(a => a.method == "stage" && a.argument == stage.ToString())), $"a step in the {stage} view");
        }

        [Test]
        public void TheCodeShownIsInItsFile()
        {
            foreach (var s in Read().steps)
            {
                if (string.IsNullOrEmpty(s.code)) continue;
                Assert.IsTrue(File.Exists(s.file), $"{s.title}: no file {s.file}");
                string text = File.ReadAllText(s.file);
                foreach (var line in s.code.Split('\n'))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || l == "...") continue;
                    StringAssert.Contains(l, text, $"{s.title}: a line not in {s.file}");
                }
            }
        }

        [Test]
        public void MarksStandOnSomething()
        {
            foreach (var s in Read().steps)
                foreach (var m in s.marks ?? Array.Empty<TourMarkData>())
                {
                    Assert.That(m.bullet, Is.InRange(0, s.bullets.Length - 1), $"{s.title}: a mark on a point the step has not");
                    Assert.That(new[] { "circle", "box", "arrow", "line" }, Does.Contain((m.shape ?? "circle").ToLowerInvariant()), s.title);
                    Assert.IsTrue(!string.IsNullOrEmpty(m.target) || m.point is { Length: 3 } || m.screen is { Length: 4 }, $"{s.title}: a mark with nothing to stand on");
                    // (A part of the HUD by its class: one the HUD gives its elements.)
                    if (m.target != null && m.target.StartsWith(MergerTour.HudTarget))
                        StringAssert.Contains($"\"{m.target.Substring(MergerTour.HudTarget.Length)}\"", File.ReadAllText("Packages/com.meiyasan.gwosc/Runtime/MergerHud.cs"), $"{s.title}: no HUD part {m.target}");
                }
        }

        [Test]
        public void SlidersAndActionsReachTheScene()
        {
            foreach (var s in Read().steps)
            {
                foreach (var sl in s.sliders ?? Array.Empty<TourSliderData>())
                {
                    var member = (MemberInfo)TypeNamed(sl.component)?.GetField(sl.field, Any) ?? TypeNamed(sl.component)?.GetProperty(sl.field, Any);
                    Assert.IsNotNull(member, $"{s.title}: no {sl.component}.{sl.field}");
                    Assert.Less(sl.min, sl.max, s.title);
                }
                foreach (var a in s.actions ?? Array.Empty<TourAction>())
                {
                    var type = TypeNamed(a.component);
                    Assert.IsNotNull(type, $"{s.title}: no component {a.component}");
                    // A member set to the argument (noted when Learn opens, put back when it closes), or a method.
                    var field = type.GetField(a.method, Any);
                    if (field != null)
                    {
                        var to = field.FieldType;
                        Assert.DoesNotThrow(() => { if (to.IsEnum) Enum.Parse(to, a.argument); else Convert.ChangeType(a.argument, to, System.Globalization.CultureInfo.InvariantCulture); }, $"{s.title}: {a.method} = {a.argument}");
                        continue;
                    }
                    Assert.IsTrue(type.GetMethods(Any).Any(m => m.Name == a.method) || type.GetProperty(a.method, Any) != null, $"{s.title}: no {a.component}.{a.method}");
                }
            }
        }

        [Test]
        public void TheBarIsTheToolkits()
        {
            // The game's bar is the toolkit's player bar (with Learn), the merger its transport, the HUD a scene's HUD.
            Assert.IsTrue(typeof(HudPlayerBar).IsAssignableFrom(typeof(SimHudBar)));
            Assert.IsTrue(typeof(IHudTransport).IsAssignableFrom(typeof(MergerDirector)));
            Assert.IsTrue(typeof(IHudScene).IsAssignableFrom(typeof(MergerHud)) && typeof(IHudView).IsAssignableFrom(typeof(MergerHud)));
            Assert.IsTrue(typeof(HudJsonTour).IsAssignableFrom(typeof(MergerTour)));
        }

        static Type TypeNamed(string name) => typeof(MergerDirector).Assembly.GetTypes().FirstOrDefault(t => t.Name == name);
    }
}
