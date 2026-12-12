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
            Assert.That(t.steps.Length, Is.InRange(1, 9), "a reasonable number of steps");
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
        public void OneStepAViewFollowingTheMergersClock()
        {
            var t = Read();
            Assert.IsTrue(t.followScene, "the tour goes with the merger's clock");
            Assert.IsTrue(t.round, "after the tones, the merger again, as the story goes");
            var views = Enum.GetNames(typeof(MergerStage));
            Assert.AreEqual(views.Length, t.steps.Length, "one step a view");
            for (int i = 0; i < t.steps.Length; i++)
            {
                var s = t.steps[i];
                Assert.AreEqual(views[i], s.view, $"{s.title}: the views in the story's order");
                Assert.IsTrue(s.actions.Any(a => a.method == "stage" && a.argument == s.view), $"{s.title}: its view set when it opens");
                // (The tour plays the view again or goes on: the merger neither repeats it nor goes on by itself meanwhile.)
                Assert.IsTrue(s.actions.Any(a => a.method == "autoAdvance" && a.argument == "false"), s.title);
                Assert.IsTrue(s.actions.Any(a => a.method == "loop" && a.argument == "false"), s.title);
            }
        }

        [Test]
        public void CuesAreMomentsOfTheirViewInTheirOrder()
        {
            var go = new GameObject("Tour test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                foreach (var e in new[] { MergerEvent.GW150914, MergerEvent.GW170817 })
                    foreach (var s in Read().steps)
                    {
                        d.Set(e, (MergerStage)Enum.Parse(typeof(MergerStage), s.view));
                        float last = 0f;
                        foreach (var at in s.at ?? Array.Empty<string>())
                        {
                            if (string.IsNullOrEmpty(at)) continue;
                            Assert.IsTrue(HudTour.Cue(at, d, out float p), $"{e} {s.title}: cue {at}");
                            Assert.GreaterOrEqual(p, last, $"{e} {s.title}: {at} after the points before it");
                            Assert.Less(p, 0.97f, $"{e} {s.title}: {at} leaves time to read it");
                            last = p;
                        }
                        foreach (var m in s.marks ?? Array.Empty<TourMarkData>())
                        {
                            foreach (var cue in new[] { m.from, m.until })
                                if (!string.IsNullOrEmpty(cue)) Assert.IsTrue(HudTour.Cue(cue, d, out _), $"{e} {s.title}: mark cue {cue}");
                            if (m.target != null && m.target.StartsWith(MergerTour.StripTarget))
                                foreach (var name in m.target.Substring(MergerTour.StripTarget.Length).Split(new[] { ".." }, StringSplitOptions.None))
                                    Assert.IsTrue(name == "start" || name == "end" || d.MomentAt(name, out _), $"{s.title}: strip moment {name}");
                        }
                    }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheViewAsSeenGivesTheSlowMergerItsShare()
        {
            var go = new GameObject("Tour test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                Assert.AreEqual(0f, d.ViewedPart(d.From), 1e-4f);
                Assert.AreEqual(1f, d.ViewedPart(d.To), 1e-4f);
                float before = 0f;
                for (int i = 0; i <= 200; i++) { float p = d.ViewedPart(d.From + (d.To - d.From) * i / 200.0); Assert.GreaterOrEqual(p, before - 1e-6f, "never falling"); before = p; }
                for (int i = 0; i <= 10; i++) Assert.AreEqual(i / 10f, d.ViewedPart(d.TimeAtPart(i / 10f)), 2e-3f, "the time at a part, undone");
                Assert.IsTrue(d.MomentAt("coalescence", out double c));
                Assert.Less(d.ViewedPart(c), (float)((c - d.From) / (d.To - d.From)), "the slow merger takes more of the view than of the clock");
                IHudClock clock = d;
                Assert.AreEqual("Source", clock.View);
                clock.Seek(0.5f);
                Assert.AreEqual(0.5f, clock.Part, 2e-3f);
                Assert.IsFalse(clock.Over);
                d.evenPace = true;
                Assert.AreEqual((float)((c - d.From) / (d.To - d.From)), d.ViewedPart(c), 1e-4f, "Even speed: the clock as it is");
                d.Set(MergerEvent.GW150914, MergerStage.Earth);
                Assert.AreEqual("Earth", clock.View);
                Assert.IsTrue(d.MomentAt("first", out double first) && d.MomentAt("last", out double lastAt) && first <= lastAt);
                Assert.IsNotNull(d.ArrivalCode(true));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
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

        [Test]
        public void TheBarsStepsGoFromViewToView()
        {
            // (The strip's own player steps the clock; the bar's back and on go to the view before and the next, round.)
            var go = new GameObject("Bar test") { hideFlags = HideFlags.DontSave };
            try
            {
                var d = go.AddComponent<MergerDirector>();
                d.Set(MergerEvent.GW150914, MergerStage.Source);
                IHudTransport bar = d;
                Assert.IsTrue(bar.CanStepBack, "from the merger, back to the tones");
                StringAssert.Contains("Earth", bar.StepTip(1));
                StringAssert.Contains("Tones", bar.StepTip(-1));
                bar.Step(1); Assert.AreEqual(MergerStage.Earth, d.stage);
                bar.Step(-1); bar.Step(-1); Assert.AreEqual(MergerStage.Tones, d.stage, "round the story");
                Assert.IsTrue(d.playing, "a view goes on playing");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static Type TypeNamed(string name) => typeof(MergerDirector).Assembly.GetTypes().FirstOrDefault(t => t.Name == name);
    }
}
