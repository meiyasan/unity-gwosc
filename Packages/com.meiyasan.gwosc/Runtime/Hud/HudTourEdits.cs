// Generated from Forge Toolkit 0.7.0 (Runtime/Hud/HudTourEdits.cs): do not edit.
// This plugin's own copy, so it needs no toolkit. Change the toolkit's file, then decouple again.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>What a mark of the Inspector's is drawn as.</summary>
    public enum TourShape { Ring, Box, Arrow, Line }

    /// <summary>What the camera does while a point is read (a tour that flies a camera says how: <see cref="HudTour.Moved"/>).</summary>
    public enum TourMove { None, TurnLeft, TurnRight, AllRound, Nearer, Further, FromAbove, FromTheSide }

    /// <summary>A text field of a <see cref="TourPage"/> chosen from the tour's own pictures (a list in the Inspector).</summary>
    public sealed class TourPictureAttribute : PropertyAttribute { }

    /// <summary>A mark drawn over the scene while its point is read.</summary>
    [Serializable]
    public class TourMarkEntry
    {
        [Tooltip("A ring, a box, an arrow or a line.")]
        public TourShape shape;
        [Tooltip("A few words written beside it (none: empty).")]
        public string label;
        [Tooltip("Drawn whole (off: dashed).")]
        public bool solid;
        [Tooltip("Where it is, in parts of the screen (0 to 1 from the left and from the top): a ring's middle, a box's corner, an arrow's tail, a line's end. Left at 0, 0 with To: in the middle of the screen. Easier: in Play, the timeline's Marks button, then drag it.")]
        public Vector2 at;
        [Tooltip("A point of a ring's rim, a box's other corner, an arrow's tip, a line's other end.")]
        public Vector2 to;

        public bool Placed => at != Vector2.zero || to != Vector2.zero;

        /// <summary>Where it is, its own places or, not yet placed, its shape's in the middle of the screen.</summary>
        public void Places(out Vector2 a, out Vector2 b)
        {
            if (Placed) { a = at; b = to; return; }
            switch (shape)
            {
                case TourShape.Box: a = new Vector2(0.43f, 0.36f); b = new Vector2(0.57f, 0.56f); break;
                case TourShape.Arrow: a = new Vector2(0.38f, 0.3f); b = new Vector2(0.48f, 0.44f); break;
                case TourShape.Line: a = new Vector2(0.42f, 0.46f); b = new Vector2(0.58f, 0.46f); break;
                default: a = new Vector2(0.5f, 0.46f); b = new Vector2(0.56f, 0.46f); break;
            }
        }
    }

    /// <summary>A point's sentence in another language.</summary>
    [Serializable]
    public class TourWords
    {
        public SystemLanguage language;
        [TextArea(1, 4)] public string text;
    }

    /// <summary>A step's name and short name in another language.</summary>
    [Serializable]
    public class TourTitles
    {
        public SystemLanguage language;
        public string title, shortTitle;
    }

    /// <summary>A point of a step: its sentence, and what happens while it is read.</summary>
    [Serializable]
    public class TourPoint
    {
        [TextArea(1, 4)] public string text;
        [Tooltip("The moment of the step's picture this point shows, by its number in the tour's own step (1 the first, 0 none): the picture's change and the tour's own marks for it come with this point.")]
        public int own;
        [Tooltip("What the camera does while this point is read.")]
        public TourMove move;
        [Tooltip("Marks drawn over the scene while this point is read.")]
        public List<TourMarkEntry> marks = new();
        [Tooltip("The sentence in other languages (one missing: the sentence above is shown).")]
        public List<TourWords> translations = new();

        public string In(SystemLanguage language)
        {
            if (translations != null) foreach (var t in translations) if (t != null && t.language == language && !string.IsNullOrEmpty(t.text)) return t.text;
            return text ?? "";
        }
    }

    /// <summary>A step of a tour, as the Inspector has it: its name, its points, its code, and the picture it shows.</summary>
    [Serializable]
    public class TourPage
    {
        public string title;
        [Tooltip("Its short name on the timeline (10 letters at most fit).")]
        public string shortTitle;
        [Tooltip("In the tour (off: left out, kept here).")]
        public bool shown = true;
        [Tooltip("What the scene shows during this step: one of the tour's own pictures.")]
        [TourPicture] public string picture;
        public List<TourPoint> points = new();
        [TextArea(1, 12)] public string code;
        [Tooltip("The file the code is from, a project path, and after a '#' a text of the line to open it at (\"Assets/Lesson/Lesson.shader#float sdCircle\"): in the editor, Open the Code opens it there, in the script editor. None: the code is shown in the panel.")]
        public string file;
        [Tooltip("How long it lasts playing by itself, in seconds (0: as long as its text takes to read).")]
        public float seconds;
        [Tooltip("Its name and short name in other languages.")]
        public List<TourTitles> translations = new();

        public TourTitles In(SystemLanguage language)
        {
            if (translations != null) foreach (var t in translations) if (t != null && t.language == language) return t;
            return null;
        }
    }

    // A tour's steps as its teacher has them in the Inspector: the Steps list, first filled from the tour's own
    // (its code's or its file's), then theirs to reword, reorder, leave out, copy and add to. Each step shows one of
    // the tour's own pictures; each point may bring a moment of that picture, a camera move and marks. In Play, in
    // the editor, the timeline's Marks button opens a strip to add marks to the point being read and drag them into
    // place; what is done there is written back to the Inspector's list when Play ends.
    public abstract partial class HudTour
    {
        [Tooltip("The tour's steps: reword, reorder, leave out (Shown), copy or add them. Empty: filled from the tour's own. Each step shows one of the tour's pictures; each point may bring a moment of it, a camera move and marks.")]
        [SerializeField] List<TourPage> pages = new();
        // (What the list was when filled from the tour's own: still that, it is filled again, so a change of the
        // tour's code is followed until the teacher changes something.)
        [SerializeField, HideInInspector] int filledFrom;

        [Tooltip("The language the steps are written in. Other languages: the Translations of each step and point; the learner chooses with the flag on the panel (first shown in their system's language if the tour has it).")]
        public SystemLanguage language = SystemLanguage.English;

        const string LanguageKey = "Forge.Tour.Language";

        /// <summary>The languages the tour can be read in: its own first, then those its steps are translated into.</summary>
        public List<SystemLanguage> Languages
        {
            get
            {
                var all = new List<SystemLanguage> { language };
                foreach (var p in pages)
                {
                    if (p == null) continue;
                    if (p.translations != null) foreach (var t in p.translations) if (t != null && !all.Contains(t.language)) all.Add(t.language);
                    if (p.points == null) continue;
                    foreach (var q in p.points) if (q?.translations != null) foreach (var t in q.translations) if (t != null && !all.Contains(t.language)) all.Add(t.language);
                }
                return all;
            }
        }

        /// <summary>The language shown: the learner's choice (kept), else their system's if the tour has it, else the tour's own.</summary>
        public SystemLanguage Language
        {
            get
            {
                var all = Languages;
                int kept = PlayerPrefs.GetInt(LanguageKey, -1);
                if (kept >= 0 && all.Contains((SystemLanguage)kept)) return (SystemLanguage)kept;
                return all.Contains(Application.systemLanguage) ? Application.systemLanguage : language;
            }
            set { PlayerPrefs.SetInt(LanguageKey, (int)value); shownBuilt = false; }
        }

        /// <summary>The tour's own languages beside the one its steps are written in (see <see cref="Translated"/>).</summary>
        protected virtual IReadOnlyList<SystemLanguage> OwnLanguages => Array.Empty<SystemLanguage>();
        /// <summary>One of the tour's own steps in one of its own languages (false: not translated).</summary>
        protected virtual bool Translated(SystemLanguage to, int step, out string title, out string shortTitle, out string[] bullets) { title = shortTitle = null; bullets = null; return false; }

        /// <summary>The steps as the Inspector has them.</summary>
        public List<TourPage> Pages => pages;

        /// <summary>A text field of a HUD has the keyboard: a game's own keys are not for it.</summary>
        public static bool Typing { get; private set; }

        readonly List<TourStep> shown = new();
        readonly List<int> sceneOf = new();
        readonly List<TourPage> shownPages = new();
        int shownHash; bool shownBuilt, shownStale;

        /// <summary>The steps shown, in order: the Inspector's, those left out gone.</summary>
        public IReadOnlyList<TourStep> Shown { get { if (!shownBuilt) PreparePages(); return shown; } }

        /// <summary>Which of the tour's own steps (<see cref="Steps"/>) the step shown has as its picture (-1: none).</summary>
        public int Scene => at >= 0 && at < sceneOf.Count ? sceneOf[at] : -1;

        static int Fnv(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                if (s != null) foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)h;
            }
        }

        static int Hash(List<TourPage> list)
        {
            unchecked
            {
                int h = 17;
                void I(int v) { h = h * 31 + v; }
                void S(string s) => I(Fnv(s));
                void F(float f) => I(Mathf.RoundToInt(f * 10000f));
                if (list == null) return h;
                foreach (var p in list)
                {
                    if (p == null) { I(0); continue; }
                    S(p.title); S(p.shortTitle); I(p.shown ? 1 : 2); S(p.picture); S(p.code); S(p.file); F(p.seconds);
                    if (p.translations != null) foreach (var t in p.translations) { if (t == null) continue; I((int)t.language); S(t.title); S(t.shortTitle); }
                    if (p.points == null) continue;
                    foreach (var q in p.points)
                    {
                        if (q == null) { I(0); continue; }
                        S(q.text); I(q.own); I((int)q.move);
                        if (q.translations != null) foreach (var t in q.translations) { if (t == null) continue; I((int)t.language); S(t.text); }
                        if (q.marks == null) continue;
                        foreach (var m in q.marks)
                        {
                            if (m == null) { I(0); continue; }
                            I((int)m.shape); S(m.label); I(m.solid ? 1 : 2); F(m.at.x); F(m.at.y); F(m.to.x); F(m.to.y);
                        }
                    }
                }
                return h;
            }
        }

        List<TourPage> FromOwn()
        {
            var list = new List<TourPage>();
            var own = Steps;
            for (int k = 0; k < own.Count; k++)
            {
                var s = own[k];
                var page = new TourPage { title = s.Title, shortTitle = s.Short, picture = s.Title, code = s.Code ?? "", seconds = s.Seconds };
                for (int i = 0; i < s.Bullets.Length; i++) page.points.Add(new TourPoint { text = s.Bullets[i], own = i + 1 });
                foreach (var to in OwnLanguages)
                {
                    if (!Translated(to, k, out string title, out string shortTitle, out string[] bullets)) continue;
                    page.translations.Add(new TourTitles { language = to, title = title, shortTitle = shortTitle });
                    for (int i = 0; i < page.points.Count && bullets != null && i < bullets.Length; i++) page.points[i].translations.Add(new TourWords { language = to, text = bullets[i] });
                }
                list.Add(page);
            }
            return list;
        }

        /// <summary>The Inspector's list made the tour's own again (what the teacher changed is lost).</summary>
        [ContextMenu("Steps: back to the tour's own")]
        public void StepsBackToOwn()
        {
            pages = FromOwn(); filledFrom = Hash(pages);
            shownBuilt = false; PreparePages();
            if (root != null) { at = Mathf.Clamp(at, 0, shown.Count - 1); Build(); Refresh(); }
        }

        void PreparePages()
        {
            pages ??= new();
            if (pages.Count == 0 || Hash(pages) == filledFrom) { pages = FromOwn(); filledFrom = Hash(pages); }
            shown.Clear(); sceneOf.Clear(); shownPages.Clear();
            var own = Steps;
            var read = Language;
            foreach (var page in pages)
            {
                if (page == null || !page.shown) continue;
                int k = -1;
                for (int i = 0; i < own.Count; i++) if (own[i].Title == page.picture) { k = i; break; }
                page.points ??= new();
                var texts = new string[page.points.Count];
                for (int i = 0; i < texts.Length; i++) texts[i] = page.points[i]?.In(read) ?? "";
                var names = page.In(read);
                string title = !string.IsNullOrEmpty(names?.title) ? names.title : page.title, shortTitle = !string.IsNullOrEmpty(names?.shortTitle) ? names.shortTitle : page.shortTitle;
                var step = new TourStep(title ?? "", shortTitle ?? "", string.IsNullOrEmpty(page.code) ? null : page.code, texts) { Seconds = page.seconds, File = page.file };
                if (k >= 0)
                {
                    step.Sliders = own[k].Sliders;
                    // (The view its picture goes with, and each point's cue: the cue of the tour's own point it stands for.)
                    step.View = own[k].View;
                    if (own[k].At != null)
                    {
                        step.At = new string[texts.Length];
                        for (int i = 0; i < texts.Length; i++) { int o = (page.points[i]?.own ?? 0) - 1; step.At[i] = o >= 0 && o < own[k].At.Length ? own[k].At[o] : null; }
                    }
                }
                shown.Add(step); sceneOf.Add(k); shownPages.Add(page);
            }
            if (shown.Count == 0) { shown.Add(new TourStep("No steps", "Tour", null, "Every step of this tour is left out: tick Shown on one in the Inspector.")); sceneOf.Add(-1); shownPages.Add(null); }
            shownHash = Hash(pages); shownBuilt = true; shownStale = true;
        }

        // The Inspector's list changed (looked at every frame out of Play, a few times a second in it).
        bool PagesChanged()
        {
            if (!shownBuilt) PreparePages();
            else if ((!Application.isPlaying || Time.frameCount % 20 == 0) && Hash(pages) != shownHash) PreparePages();
            // (Made again since the panel and the timeline were last built, here or by whoever asked for the steps.)
            if (!shownStale) return false;
            shownStale = false;
            return true;
        }

        // The next step from the one shown, back or on (-1: none).
        int Next(int direction)
        {
            int to = at + direction;
            return to >= 0 && to < Shown.Count ? to : -1;
        }

        // ---- The point being read: its part of the picture, its move ------------------------------------------------

        /// <summary>How far through the step shown its time is, 0 to 1 (Play only): with a scene's clock that the step
        /// follows, how far through its view the scene is.</summary>
        protected float StepPart => Application.isPlaying && at < Shown.Count ? Mathf.Clamp01(InStep / Shown[at].Duration) : 0f;

        /// <summary>How far the point being read is through its time, 0 to 1 (a step without points: the step's).</summary>
        public float BulletPart
        {
            get
            {
                int b = CurrentBullet;
                if (b < 0) return StepPart;
                var s = PointStarts;
                float from = s[b], to = b + 1 < s.Count ? s[b + 1] : 1f;
                return to - from > 1e-5f ? Mathf.Clamp01((StepPart - from) / (to - from)) : 1f;
            }
        }

        TourPoint PointRead
        {
            get
            {
                int b = CurrentBullet;
                var page = at < shownPages.Count ? shownPages[at] : null;
                return page != null && b >= 0 && b < page.points.Count ? page.points[b] : null;
            }
        }

        /// <summary>The point of the tour's own step that the point being read stands for (from 0; -1: none): the
        /// one <see cref="Marks"/> is asked for.</summary>
        protected int OwnBullet { get { var p = PointRead; return p != null ? p.own - 1 : -1; } }

        /// <summary>
        /// The moment of the step's picture: the point of the tour's own step now shown (<paramref name="bullet"/>,
        /// from 0) and how far through it (<paramref name="part"/>, 0 to 1). The point being read if it stands for
        /// one, else the last before it that did, done (part 1); none yet: the first, not begun.
        /// </summary>
        protected void Moment(out int bullet, out float part)
        {
            bullet = 0; part = 0f;
            int b = CurrentBullet;
            var page = at < shownPages.Count ? shownPages[at] : null;
            if (page == null || b < 0) return;
            for (int i = Mathf.Min(b, page.points.Count - 1); i >= 0; i--)
            {
                if (page.points[i] == null || page.points[i].own <= 0) continue;
                bullet = page.points[i].own - 1; part = i == b ? BulletPart : 1f;
                return;
            }
        }

        /// <summary>The camera's move for the point being read, <paramref name="part"/> of the way through it (0 to
        /// 1); <paramref name="begins"/> on its first frame. A tour that flies a camera does it here.</summary>
        protected virtual void Moved(TourMove move, float part, bool begins) { }

        int movedStep = -1, movedBullet = -1;

        void Moves()
        {
            var p = PointRead;
            if (p == null || p.move == TourMove.None || !Learning) { movedStep = -1; return; }
            int b = CurrentBullet;
            bool begins = movedStep != at || movedBullet != b;
            movedStep = at; movedBullet = b;
            Moved(p.move, BulletPart, begins);
        }

        // The Inspector's marks of the point being read, added to the tour's own.
        void AddEdits(List<TourMark> into)
        {
            var p = PointRead;
            if (p?.marks == null) return;
            foreach (var m in p.marks)
            {
                if (m == null) continue;
                m.Places(out var pa, out var pb);
                Vector2 a = ToScreen(pa), b = ToScreen(pb);
                var mark = new TourMark { A = a, B = b, Dashed = !m.solid, Label = m.label };
                switch (m.shape)
                {
                    case TourShape.Box: mark.Shape = TourMarkShape.Box; break;
                    case TourShape.Arrow: mark.Shape = TourMarkShape.Arrow; break;
                    case TourShape.Line: mark.Shape = TourMarkShape.Line; break;
                    default: mark.Shape = TourMarkShape.Circle; mark.Radius = Mathf.Max(6f, (b - a).magnitude); break;
                }
                into.Add(mark);
            }
        }

        // ---- In Play, in the editor: the marks' strip and their handles ----------------------------------------------

        bool editing;
        VisualElement editBox, handleLayer;
        TourMarkEntry chosen;
        TextField editLabel;
        Label editWhere;
        Button editDashed, editDelete;
        readonly List<Button> editAdds = new();
        readonly List<(TourMarkEntry mark, VisualElement move, VisualElement size)> handles = new();
        TourPoint handlesPoint; int handlesCount = -1;

        /// <summary>Whether the tour's marks are being edited (its time stands still meanwhile).</summary>
        public bool Editing => editing;

        Button Word(string text, string tip, Action click)
        {
            var b = new Button(click) { text = text, tooltip = tip, focusable = false };
            var s = b.style;
            s.height = 30; s.fontSize = 14; s.color = Ink; s.backgroundColor = Unlit; s.marginLeft = s.marginRight = 2; s.marginTop = s.marginBottom = 0; Pad(s, 0f, 9f);
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 7;
            return b;
        }

        void Lit(Button b, bool on)
        {
            if (b == null) return;
            b.style.backgroundColor = on ? Accent : Unlit; b.style.color = on ? Dark : Ink;
        }

        // Made with the tour's parts (Build): the timeline's button, the strip (hidden until asked) and the handles' layer.
        void BuildEdits(VisualElement screen)
        {
            handles.Clear(); handlesPoint = null; handlesCount = -1; editAdds.Clear();
            editBox = null; handleLayer = null;
            BuildFlag();
            if (!Application.isEditor || !Application.isPlaying) return;
            var open = Small("Marks: add rings, boxes, arrows and lines to the point being read, and drag them into place", () => SetEditing(!editing), (p, r) =>
            {
                p.strokeColor = Ink; p.lineWidth = 2f;
                p.BeginPath(); p.Arc(r.center, r.height * 0.2f, 20f, 320f); p.Stroke();
                p.BeginPath(); p.Arc(r.center + new Vector2(r.height * 0.2f, 0f), 2.4f, 0f, 360f); p.Fill();
            });
            open.name = "hud-tour-edit";
            open.style.marginRight = 6;
            timeline.Insert(1, open);

            handleLayer = new VisualElement { pickingMode = PickingMode.Ignore, name = "tour-handles" };
            var hs = handleLayer.style; hs.position = Position.Absolute; hs.left = 0; hs.right = 0; hs.top = 0; hs.bottom = 0;
            foreach (var c in ExtraClasses) handleLayer.AddToClassList(c);
            screen.Add(handleLayer);

            var frame = ScreenPlaces.Frame(ScreenPlaces.Row(timelinePlace) == 0 ? ScreenPlace.Bottom : ScreenPlace.Top, 18f);
            editBox = new VisualElement { name = "hud-tour-edit-box" };
            foreach (var c in ExtraClasses) editBox.AddToClassList(c);
            var es = editBox.style;
            es.flexDirection = FlexDirection.Row; es.alignItems = Align.Center; es.flexWrap = Wrap.Wrap; es.maxWidth = Length.Percent(100f);
            Box(es, Back, 12f); Pad(es, 7f, 10f);
            editWhere = new Label(); editWhere.style.fontSize = 14; editWhere.style.color = Muted; editWhere.style.marginRight = 8;
            editBox.Add(editWhere);
            foreach (TourShape shape in Enum.GetValues(typeof(TourShape)))
            {
                var kind = shape;
                var add = Word(kind.ToString(), $"Add a {kind.ToString().ToLowerInvariant()} to this point", () => AddMark(kind));
                editBox.Add(add); editAdds.Add(add);
            }
            editLabel = new TextField { tooltip = "The chosen mark's label" };
            editLabel.style.width = 170; editLabel.style.marginLeft = 8; editLabel.style.marginRight = 4; editLabel.style.fontSize = 14;
            editLabel.RegisterValueChangedCallback(e => { if (chosen != null) chosen.label = e.newValue; });
            editLabel.RegisterCallback<FocusOutEvent>(_ => SavePlayEdits());
            editBox.Add(editLabel);
            editDashed = Word("Dashed", "The chosen mark dashed, or drawn whole", () => { if (chosen == null) return; chosen.solid = !chosen.solid; SavePlayEdits(); });
            editDelete = Word("Remove", "Remove the chosen mark", () =>
            {
                if (chosen == null) return;
                PointRead?.marks.Remove(chosen); chosen = null; SavePlayEdits();
            });
            editBox.Add(editDashed); editBox.Add(editDelete);
            var done = Word("Done", "Close the marks' strip (the marks go to the Inspector's list when Play ends)", () => SetEditing(false));
            done.style.marginLeft = 12;
            editBox.Add(done);
            HudMovable.Attach(editBox, $"{HudMovable.Key}.{gameObject.scene.name}.{GetType().Name}.edits", null, () => SetEditing(false), true);
            frame.Add(editBox);
            screen.Add(frame);
            editBox.style.display = editing ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // The language's flag, at the panel's top right corner (a tour in one language: none): a click, the next language.
        void BuildFlag()
        {
            var all = Languages;
            if (all.Count < 2 || panel == null) return;
            var flag = new Button(() =>
            {
                var list = Languages;
                Language = list[(list.IndexOf(Language) + 1) % list.Count];
                PreparePages(); Build(); Refresh();
            }) { focusable = false, text = "", name = "hud-tour-language" };
            var shownNow = Language;
            flag.tooltip = $"{shownNow}: click for the next language";
            var fs = flag.style;
            fs.position = Position.Absolute; fs.right = 0; fs.top = 0; fs.width = 42; fs.height = 28;
            fs.marginLeft = fs.marginRight = fs.marginTop = fs.marginBottom = 0; Pad(fs, 0f, 0f);
            fs.backgroundColor = Color.clear; fs.overflow = Overflow.Hidden;
            fs.borderLeftWidth = fs.borderRightWidth = fs.borderTopWidth = fs.borderBottomWidth = 1;
            fs.borderLeftColor = fs.borderRightColor = fs.borderTopColor = fs.borderBottomColor = new Color(1f, 1f, 1f, 0.35f);
            fs.borderTopLeftRadius = fs.borderTopRightRadius = fs.borderBottomLeftRadius = fs.borderBottomRightRadius = 4;
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.style.flexGrow = 1;
            bool drawn = shownNow is SystemLanguage.English or SystemLanguage.French or SystemLanguage.Japanese or SystemLanguage.German or SystemLanguage.Italian or SystemLanguage.Spanish;
            picture.generateVisualContent += ctx => DrawFlag(ctx.painter2D, picture.contentRect, shownNow);
            flag.Add(picture);
            if (!drawn)
            {
                // (No flag drawn for it: its name's first letters.)
                var letters = new Label(shownNow.ToString().Substring(0, Mathf.Min(2, shownNow.ToString().Length)).ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
                letters.style.position = Position.Absolute; letters.style.left = 0; letters.style.right = 0; letters.style.top = 0; letters.style.bottom = 0;
                letters.style.unityTextAlign = TextAnchor.MiddleCenter; letters.style.fontSize = 14; letters.style.color = Ink; letters.style.unityFontStyleAndWeight = FontStyle.Bold;
                flag.Add(letters);
            }
            panel.Add(flag);
        }

        static void Fill(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c; p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath(); p.Fill();
        }

        static void DrawFlag(Painter2D p, Rect r, SystemLanguage of)
        {
            if (r.width <= 0f) return;
            Color white = new(0.96f, 0.96f, 0.96f), red = new(0.84f, 0.12f, 0.18f), blue = new(0.05f, 0.2f, 0.55f);
            void Across(params Color[] bands) { for (int i = 0; i < bands.Length; i++) Fill(p, new Rect(r.xMin + r.width * i / bands.Length, r.yMin, r.width / bands.Length + 0.5f, r.height), bands[i]); }
            void Down(params Color[] bands) { for (int i = 0; i < bands.Length; i++) Fill(p, new Rect(r.xMin, r.yMin + r.height * i / bands.Length, r.width, r.height / bands.Length + 0.5f), bands[i]); }
            switch (of)
            {
                case SystemLanguage.French: Across(blue, white, red); break;
                case SystemLanguage.Italian: Across(new Color(0f, 0.57f, 0.27f), white, red); break;
                case SystemLanguage.German: Down(new Color(0.08f, 0.08f, 0.08f), red, new Color(1f, 0.8f, 0f)); break;
                case SystemLanguage.Spanish: Down(red, new Color(1f, 0.77f, 0f), new Color(1f, 0.77f, 0f), red); break;
                case SystemLanguage.Japanese:
                    Fill(p, r, white);
                    p.fillColor = red; p.BeginPath(); p.Arc(r.center, r.height * 0.3f, 0f, 360f); p.Fill();
                    break;
                case SystemLanguage.English:
                    // (The Union flag, plainly: the diagonals white, then the white and the red cross.)
                    Fill(p, r, blue);
                    p.strokeColor = white; p.lineWidth = r.height * 0.2f;
                    p.BeginPath(); p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMax)); p.Stroke();
                    p.BeginPath(); p.MoveTo(new Vector2(r.xMax, r.yMin)); p.LineTo(new Vector2(r.xMin, r.yMax)); p.Stroke();
                    p.strokeColor = red; p.lineWidth = r.height * 0.07f;
                    p.BeginPath(); p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMax)); p.Stroke();
                    p.BeginPath(); p.MoveTo(new Vector2(r.xMax, r.yMin)); p.LineTo(new Vector2(r.xMin, r.yMax)); p.Stroke();
                    Fill(p, new Rect(r.center.x - r.height * 0.17f, r.yMin, r.height * 0.34f, r.height), white);
                    Fill(p, new Rect(r.xMin, r.center.y - r.height * 0.17f, r.width, r.height * 0.34f), white);
                    Fill(p, new Rect(r.center.x - r.height * 0.1f, r.yMin, r.height * 0.2f, r.height), red);
                    Fill(p, new Rect(r.xMin, r.center.y - r.height * 0.1f, r.width, r.height * 0.2f), red);
                    break;
                default: Fill(p, r, Unlit); break;
            }
        }

        /// <summary>Opens or closes the marks' strip; open, the step's time stands still.</summary>
        public void SetEditing(bool on)
        {
            editing = on && editBox != null;
            if (!editing) { chosen = null; editLabel?.Blur(); }
            if (editBox != null) editBox.style.display = editing ? DisplayStyle.Flex : DisplayStyle.None;
            handlesCount = -1;
        }

        /// <summary>Adds a mark to the point being read, in the middle of the screen, chosen (null: no point is read).</summary>
        public TourMarkEntry AddMark(TourShape shape)
        {
            var p = PointRead;
            if (p == null) return null;
            p.marks ??= new();
            var m = new TourMarkEntry { shape = shape, label = "" };
            m.Places(out m.at, out m.to);
            p.marks.Add(m); chosen = m; SavePlayEdits();
            editLabel?.SetValueWithoutNotify("");
            return m;
        }

        VisualElement Handle(TourMarkEntry m, bool size)
        {
            var h = new VisualElement { tooltip = size ? "Drag: its size (a ring's rim, a box's corner, an arrow's tip)" : "Drag: move it" };
            var s = h.style;
            s.position = Position.Absolute; s.width = s.height = 16;
            float round = size ? 3f : 8f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = round;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 2;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = new Color(0f, 0f, 0f, 0.7f);
            Vector2 pressAt = default, a0 = default, b0 = default; bool held = false;
            h.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                // (One not yet placed takes its place in the middle as its own.)
                m.Places(out m.at, out m.to);
                held = true; pressAt = e.position; a0 = m.at; b0 = m.to;
                if (chosen != m) { chosen = m; editLabel?.SetValueWithoutNotify(m.label ?? ""); }
                h.CapturePointer(e.pointerId); e.StopPropagation();
            });
            h.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!held || !h.HasPointerCapture(e.pointerId)) return;
                var whole = markLayer.layout.size;
                if (whole.x <= 0f || whole.y <= 0f) return;
                var d = new Vector2((e.position.x - pressAt.x) / whole.x, (e.position.y - pressAt.y) / whole.y);
                if (size) m.to = new Vector2(Mathf.Clamp01(b0.x + d.x), Mathf.Clamp01(b0.y + d.y));
                else
                {
                    // (Moved whole, its first point held on the screen.)
                    d.x = Mathf.Clamp(d.x, 0.005f - a0.x, 1f - a0.x); d.y = Mathf.Clamp(d.y, 0.005f - a0.y, 1f - a0.y);
                    m.at = a0 + d; m.to = b0 + d;
                }
                e.StopPropagation();
            });
            h.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!held) return;
                held = false; if (h.HasPointerCapture(e.pointerId)) h.ReleasePointer(e.pointerId);
                SavePlayEdits(); e.StopPropagation();
            });
            h.RegisterCallback<PointerCaptureOutEvent>(_ => held = false);
            return h;
        }

        // Every frame: the keyboard's owner, and, while editing, the strip's words and the handles of this point's marks.
        void UpdateEdits()
        {
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            Typing = focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
            if (handleLayer == null) return;
            if (!editing)
            {
                if (handles.Count > 0) { handleLayer.Clear(); handles.Clear(); handlesCount = -1; }
                return;
            }
            var point = PointRead;
            var mine = point?.marks ?? new List<TourMarkEntry>();
            if (chosen != null && !mine.Contains(chosen)) { chosen = null; editLabel?.SetValueWithoutNotify(""); }
            if (handlesPoint != point || handlesCount != mine.Count)
            {
                handlesPoint = point; handlesCount = mine.Count;
                handleLayer.Clear(); handles.Clear();
                foreach (var m in mine)
                {
                    if (m == null) continue;
                    var move = Handle(m, false); var size = Handle(m, true);
                    handleLayer.Add(move); handleLayer.Add(size);
                    handles.Add((m, move, size));
                }
            }
            foreach (var (m, move, size) in handles)
            {
                m.Places(out var pa, out var pb);
                Vector2 a = ToScreen(pa), b = ToScreen(pb);
                move.style.left = a.x - 8f; move.style.top = a.y - 8f;
                size.style.left = b.x - 8f; size.style.top = b.y - 8f;
                var fill = m == chosen ? Accent : Ink;
                if (move.resolvedStyle.backgroundColor != fill) { move.style.backgroundColor = fill; size.style.backgroundColor = fill; }
            }
            int bullet = CurrentBullet;
            string where = point != null ? $"Step {at + 1}, point {bullet + 1}" : $"Step {at + 1}: no point to mark";
            if (editWhere.text != where) editWhere.text = where;
            foreach (var add in editAdds) add.SetEnabled(point != null);
            Lit(editDashed, chosen != null && !chosen.solid);
            editDashed.SetEnabled(chosen != null); editDelete.SetEnabled(chosen != null); editLabel.SetEnabled(chosen != null);
        }

        // ---- What was done in Play, kept for the Inspector --------------------------------------------------------

        [Serializable]
        class PlayEdits
        {
            public string scene, path, type;
            public List<TourPage> pages;
        }

        const string PlayEditsFolder = "Temp/ForgeTour";

        // Written at each change in Play (the editor's Temp folder); read back into the scene's tour when Play ends.
        void SavePlayEdits()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return;
            string path = name;
            for (var t = transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            var edits = new PlayEdits { scene = gameObject.scene.path, path = path, type = GetType().FullName, pages = pages };
            try
            {
                Directory.CreateDirectory(PlayEditsFolder);
                File.WriteAllText($"{PlayEditsFolder}/{(uint)Fnv(edits.scene + "|" + path + "|" + edits.type)}.json", JsonUtility.ToJson(edits));
            }
            catch (Exception e) { Debug.LogWarning($"Tour: the marks made in Play could not be kept: {e.Message}"); }
#endif
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void KeepPlayEdits()
        {
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state != UnityEditor.PlayModeStateChange.EnteredEditMode || !Directory.Exists(PlayEditsFolder)) return;
                foreach (string file in Directory.GetFiles(PlayEditsFolder, "*.json"))
                {
                    try
                    {
                        var edits = JsonUtility.FromJson<PlayEdits>(File.ReadAllText(file));
                        File.Delete(file);
                        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(edits.scene);
                        if (!scene.IsValid() || !scene.isLoaded) continue;
                        HudTour tour = null;
                        foreach (var t in FindObjectsByType<HudTour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        {
                            if (t.gameObject.scene != scene || t.GetType().FullName != edits.type) continue;
                            string path = t.name;
                            for (var up = t.transform.parent; up != null; up = up.parent) path = up.name + "/" + path;
                            if (path == edits.path) { tour = t; break; }
                        }
                        if (tour == null || Hash(tour.pages) == Hash(edits.pages)) continue;
                        UnityEditor.Undo.RecordObject(tour, "Tour marks made in Play");
                        tour.pages = edits.pages; tour.shownBuilt = false;
                        UnityEditor.EditorUtility.SetDirty(tour);
                        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                        Debug.Log($"Tour: the marks made in Play are in {tour.name}'s Steps now (save the scene to keep them; Undo takes them back).", tour);
                    }
                    catch (Exception e) { Debug.LogWarning($"Tour: the marks made in Play could not be read back: {e.Message}"); }
                }
            };
        }
#endif
    }

#if UNITY_EDITOR
    /// <summary>A step's picture, chosen in the Inspector from the tour's own steps.</summary>
    [UnityEditor.CustomPropertyDrawer(typeof(TourPictureAttribute))]
    sealed class TourPictureDrawer : UnityEditor.PropertyDrawer
    {
        public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
        {
            IReadOnlyList<TourStep> own = null;
            try { own = (property.serializedObject.targetObject as HudTour)?.Steps; } catch (Exception) { }
            if (own == null || property.propertyType != UnityEditor.SerializedPropertyType.String) { UnityEditor.EditorGUI.PropertyField(position, property, label); return; }
            var names = new GUIContent[own.Count + 1];
            names[0] = new GUIContent("(none)");
            int now = 0;
            for (int i = 0; i < own.Count; i++)
            {
                names[i + 1] = new GUIContent($"{i + 1}  {(own[i].Title ?? "").Replace("/", " - ")}");
                if (own[i].Title == property.stringValue) now = i + 1;
            }
            UnityEditor.EditorGUI.BeginProperty(position, label, property);
            int chosen = UnityEditor.EditorGUI.Popup(position, label, now, names);
            if (chosen != now) property.stringValue = chosen == 0 ? "" : own[chosen - 1].Title;
            UnityEditor.EditorGUI.EndProperty();
        }
    }
#endif
}
