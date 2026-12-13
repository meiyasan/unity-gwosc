// Generated from Forge Toolkit 0.7.0 (Runtime/Hud/HudJsonTour.cs): do not edit.
// This plugin's own copy, so it needs no toolkit. Change the toolkit's file, then decouple again.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>A tour as written in its JSON file (read by <see cref="HudJsonTour"/>).</summary>
    [Serializable]
    public class TourFile
    {
        public TourStepData[] steps = Array.Empty<TourStepData>();
        /// <summary>The scene's own pictures are in its HUD (a wave, a map): Learn hides only its controls (side
        /// panels, top bar, row of controls), not its other panels.</summary>
        public bool keepPanels;
        /// <summary>The tour goes with the scene's clock (a component of the scene that is an <see cref="IHudClock"/>):
        /// each step that names a view lasts as long as the view plays, its points and marks at the view's moments.</summary>
        public bool followScene;
        /// <summary>After its last step the tour starts again from its first, as the scene's story goes round.</summary>
        public bool round;
    }

    /// <summary>One step: its name, its short name on the timeline, its points, the code it shows (lines of the
    /// file named, as they are there), sliders on the scene's own values, and what the scene does when it opens.</summary>
    [Serializable]
    public class TourStepData
    {
        public string title, shortTitle;
        public string[] bullets = Array.Empty<string>();
        /// <summary>The project path of the file the code is from (checked by the tours' test).</summary>
        public string file;
        public string code;
        public TourSliderData[] sliders = Array.Empty<TourSliderData>();
        public TourAction[] actions = Array.Empty<TourAction>();
        /// <summary>What is drawn over the scene while each point is read.</summary>
        public TourMarkData[] marks = Array.Empty<TourMarkData>();
        /// <summary>How long it lasts playing by itself (0: as long as its text takes to read). Going with a view of
        /// the scene: the least it lasts (the view is played again until then).</summary>
        public float seconds;
        /// <summary>The scene's view it goes with, by the name the scene's clock gives it (with followScene).</summary>
        public string view;
        /// <summary>When each point begins to be read: a cue a point (see <see cref="TourStep.At"/>), "" for spread.</summary>
        public string[] at = Array.Empty<string>();
    }

    /// <summary>A slider on a field or property of a component of the scene (found by its type's name), and a
    /// method of it called after each change (to rebuild what the value shapes).</summary>
    [Serializable]
    public class TourSliderData
    {
        public string label, component, field, apply;
        public float min, max;
        public bool whole;
    }

    /// <summary>
    /// A mark drawn over the scene while point <see cref="bullet"/> (from 0) of its step is read: a "circle", "box",
    /// "arrow" or "line", dashed unless "solid", with an optional short label. It is put on one of:
    /// "target", a GameObject of the scene by its name or path (framed by what it draws: its renderers, else its
    /// collider, else its place); "point" (and "to", for a line or an arrow's tail), world positions [x, y, z],
    /// "radius" a circle's in the world's units; "screen", a part of the screen [x, y, w, h] in parts of it (0 to 1,
    /// from the left and the top), for what is drawn on the screen rather than in the world. It shows from cue
    /// "from" to cue "until" of its step's time (cues as a point's: <see cref="TourStep.At"/>; none: the whole
    /// point), and for "seconds" at most (0: as long as that lasts): a moment rung while it is on the screen.
    /// </summary>
    [Serializable]
    public class TourMarkData
    {
        public int bullet;
        public string shape = "circle", target, label;
        public float[] point, to, screen;
        public float radius;
        public bool solid;
        public string from, until;
        public float seconds;
    }

    /// <summary>A method of a component of the scene, called when the step opens (Play only), with no argument
    /// or one (written as text, read as the parameter's type).</summary>
    [Serializable]
    public class TourAction
    {
        public string component, method, argument;
    }

    /// <summary>
    /// A tour written as JSON (<see cref="TourFile"/>): each step's name, points, code, sliders on the scene's own
    /// values, what the scene does when the step opens (actions), and marks drawn over the scene while each point
    /// is read. Components, fields and methods are found by name, so a tour needs no code of its own. Usually
    /// behind the player bar's Learn button (Behind Learn): the values its steps and sliders set are noted when it
    /// opens and put back when it closes, so the visitor finds the scene as they left it.
    /// </summary>
    [RequireComponent(typeof(UIDocument)), AddComponentMenu("Forge Toolkit/JSON Tour")]
    public class HudJsonTour : HudTour
    {
        [Tooltip("The tour, as JSON (see TourFile).")]
        public TextAsset script;

        readonly List<TourStep> steps = new();
        TourFile file;
        TextAsset read;

        public override IReadOnlyList<TourStep> Steps { get { Load(); return steps; } }

        /// <summary>Learn leaves the scene's panels shown (its pictures are in them), its controls hidden: the file's keepPanels.</summary>
        public override bool KeepsPanels { get { Load(); return file != null && file.keepPanels; } }

        /// <summary>With the file's followScene: the scene's first component that is an <see cref="IHudClock"/>.</summary>
        protected override IHudClock Clock
        {
            get
            {
                Load();
                if (file == null || !file.followScene) return null;
                if (clock as UnityEngine.Object == null && Time.realtimeSinceStartup - clockLooked > 1f)
                {
                    clockLooked = Time.realtimeSinceStartup; clock = null;
                    foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (m is IHudClock c) { clock = c; break; }
                    // (One made with DontSave, as a game may make its parts at run time: any of a loaded scene.)
                    if (clock == null) foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>()) if (m is IHudClock c && m.gameObject.scene.IsValid() && m.isActiveAndEnabled) { clock = c; break; }
                }
                return clock as UnityEngine.Object != null ? clock : null;
            }
        }
        IHudClock clock; float clockLooked = -10f;

        /// <summary>The file's round: after the last step, the first again.</summary>
        protected override bool GoesRound { get { Load(); return file != null && file.round; } }

        /// <summary>The tour of the open scene, if it has one.</summary>
        public static HudJsonTour Current { get; private set; }

        protected override void OnEnable()
        {
            Current = this;
            Load();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            if (Current == this) Current = null;
            base.OnDisable();
        }

        protected override void Update()
        {
            if (read != script) { Load(); OnEnable(); }
            base.Update();
        }

        /// <summary>Opened: the scene's values its steps may set are noted, then its step is entered.</summary>
        protected override void LearnOpens() { NoteScene(); base.LearnOpens(); }
        /// <summary>Closed: the noted values are put back.</summary>
        protected override void LearnCloses() => PutSceneBack();

        void Load()
        {
            if (read == script && file != null) return;
            read = script;
            steps.Clear(); clock = null; clockLooked = -10f;
            try { file = script != null ? JsonUtility.FromJson<TourFile>(script.text) : null; }
            catch (Exception e) { Debug.LogWarning($"Tour: the tour {script.name} could not be read: {e.Message}"); file = null; }
            if (file?.steps == null || file.steps.Length == 0)
            {
                steps.Add(new TourStep("No tour yet", "Tour", null, "This scene's tour has no steps yet."));
                return;
            }
            foreach (var d in file.steps)
            {
                var s = new TourStep(d.title, d.shortTitle, string.IsNullOrEmpty(d.code) ? null : d.code, d.bullets ?? Array.Empty<string>()) { Seconds = d.seconds, View = string.IsNullOrEmpty(d.view) ? null : d.view, At = d.at, File = d.file };
                var sliders = new List<TourSlider>();
                foreach (var sd in d.sliders ?? Array.Empty<TourSliderData>())
                {
                    var data = sd;
                    sliders.Add(new TourSlider(data.label, data.min, data.max,
                        () => Read(data),
                        v => Write(data, v),
                        data.whole ? (Func<float, string>)(v => Mathf.RoundToInt(v).ToString()) : v => v.ToString(Mathf.Abs(data.max - data.min) <= 2f ? "0.00" : "0.0")));
                }
                s.Sliders = sliders.ToArray();
                steps.Add(s);
            }
        }

        // ---- The marks of the point being read --------------------------------------------------------------------

        protected override void Marks(int step, int bullet, List<TourMark> into)
        {
            showing.Clear();
            if (Learning && bullet >= 0 && file?.steps != null && step < file.steps.Length)
            {
                var cam = Camera.main;
                foreach (var m in file.steps[step].marks ?? Array.Empty<TourMarkData>())
                {
                    if (m == null || m.bullet != bullet || !Timed(m)) continue;
                    var shape = (m.shape ?? "circle").ToLowerInvariant() switch
                    {
                        "box" => TourMarkShape.Box, "arrow" => TourMarkShape.Arrow, "line" => TourMarkShape.Line, _ => TourMarkShape.Circle,
                    };
                    if (!Area(m, cam, out var a)) continue;
                    var mark = new TourMark { Shape = shape, Dashed = !m.solid, Label = m.label };
                    switch (shape)
                    {
                        case TourMarkShape.Circle: mark.A = a.center; mark.Radius = Mathf.Max(14f, a.size.magnitude * 0.5f + 6f); break;
                        case TourMarkShape.Box: mark.A = a.min - Vector2.one * 6f; mark.B = a.max + Vector2.one * 6f; break;
                        default:
                            // A line from its point to "to"; an arrow from "to" (or from up and to the left) to the edge of the thing.
                            Vector2? from = null;
                            if (m.to is { Length: 3 } && cam != null) from = ToScreen(cam, new Vector3(m.to[0], m.to[1], m.to[2]));
                            if (shape == TourMarkShape.Line) { mark.A = a.center; mark.B = from ?? a.center + new Vector2(120f, 0f); }
                            else
                            {
                                var tail = from ?? a.center + new Vector2(-110f, -90f);
                                var dir = (a.center - tail).normalized;
                                mark.A = tail;
                                mark.B = a.center - dir * Mathf.Min(a.width, a.height) * 0.5f;
                            }
                            break;
                    }
                    into.Add(mark);
                }
            }
            // (A mark not shown this time is forgotten: shown again later, it has its seconds again.)
            if (since.Count > showing.Count) { forgotten.Clear(); foreach (var k in since.Keys) if (!showing.Contains(k)) forgotten.Add(k); foreach (var k in forgotten) since.Remove(k); }
        }

        readonly Dictionary<TourMarkData, float> since = new();
        readonly HashSet<TourMarkData> showing = new();
        readonly List<TourMarkData> forgotten = new();

        /// <summary>Whether a mark of the point being read shows now: from its cue "from" to its cue "until" (as far
        /// through the step's time, or the scene's view), and for its "seconds" at most since it began to show (the
        /// tour's time: standing still while it is paused).</summary>
        protected bool Timed(TourMarkData m)
        {
            float part = StepPart;
            if (Cue(m.from, out float a) && part < a) return false;
            if (Cue(m.until, out float b) && part > b) return false;
            showing.Add(m);
            if (m.seconds <= 0f) return true;
            if (!since.TryGetValue(m, out float t)) since[m] = t = TourTime;
            return TourTime - t < m.seconds;
        }

        /// <summary>
        /// The part of the screen a mark is put on, in the tour's coordinates: its "screen" part, its "target"
        /// GameObject as drawn, or its "point" with its "radius" (false: none of them is on the screen now). A tour
        /// with targets of its own (a part of its game's HUD) finds them here and leaves the others to this.
        /// </summary>
        protected virtual bool Area(TourMarkData m, Camera cam, out Rect area)
        {
            area = default;
            Rect? found = null;
            if (m.screen is { Length: 4 }) found = new Rect(ToScreen(new Vector2(m.screen[0], m.screen[1])), ToScreen(new Vector2(m.screen[2], m.screen[3])));
            else if (!string.IsNullOrEmpty(m.target)) found = Framed(m.target, cam);
            else if (m.point is { Length: 3 } && cam != null)
            {
                var w = new Vector3(m.point[0], m.point[1], m.point[2]);
                var c = ToScreen(cam, w);
                if (c == null) return false;
                float r = 18f;
                if (m.radius > 0f && ToScreen(cam, w + cam.transform.right * m.radius) is { } edge) r = (edge - c.Value).magnitude;
                found = new Rect(c.Value - Vector2.one * r, Vector2.one * r * 2f);
            }
            if (found == null) return false;
            area = found.Value;
            return true;
        }

        // A collider's bounds, 3D or 2D, found by its type's name: the physics modules may not be in the project (a
        // HUD-only game has neither), and naming Collider or Collider2D would then not compile.
        static Bounds? ColliderBounds(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Component>())
            {
                if (c == null) continue;
                for (var t = c.GetType(); t != null && t != typeof(Component); t = t.BaseType)
                {
                    if (t.FullName != "UnityEngine.Collider" && t.FullName != "UnityEngine.Collider2D") continue;
                    if (t.GetProperty("bounds", BindingFlags.Public | BindingFlags.Instance)?.GetValue(c) is Bounds found) return found;
                    break;
                }
            }
            return null;
        }

        // What a GameObject of the scene draws, on the screen: its renderers' bounds, else its collider's, else its place.
        Rect? Framed(string target, Camera cam)
        {
            if (cam == null) return null;
            var go = GameObject.Find(target);
            if (go == null) foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == target) { go = t.gameObject; break; }
            if (go == null) return null;
            Bounds? b = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!r.enabled) continue; if (b == null) b = r.bounds; else { var x = b.Value; x.Encapsulate(r.bounds); b = x; } }
            if (b == null) b = ColliderBounds(go);
            if (b == null) b = new Bounds(go.transform.position, Vector3.zero);
            var bb = b.Value; Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue); bool any = false;
            for (int i = 0; i < 8; i++)
            {
                var corner = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                if (ToScreen(cam, corner) is not { } q) continue;
                min = Vector2.Min(min, q); max = Vector2.Max(max, q); any = true;
            }
            if (!any) return null;
            if ((max - min).magnitude < 4f) { min -= Vector2.one * 14f; max += Vector2.one * 14f; }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        protected override void Enter(int step)
        {
            // (Only while the tour is shown: the scene is the visitor's otherwise, and its own parts may not be
            // ready yet when the tour wakes at the start.)
            if (!Application.isPlaying || !Learning || file?.steps == null || step >= file.steps.Length) return;
            foreach (var a in file.steps[step].actions ?? Array.Empty<TourAction>()) Run(a.component, a.method, a.argument);
        }

        // ---- The scene's values as they were before the tour ----------------------------------------------------

        readonly List<(Component c, MemberInfo m, object v)> noted = new();

        /// <summary>Notes the scene's values the tour may set: every field or property an action sets (an action
        /// named for a member, not a method) or a slider moves. Done as the tour opens behind Learn.</summary>
        public void NoteScene()
        {
            noted.Clear();
            if (file?.steps == null) return;
            var seen = new HashSet<(Component, MemberInfo)>();
            foreach (var d in file.steps)
            {
                foreach (var a in d.actions ?? Array.Empty<TourAction>()) Keep(a.component, a.method);
                foreach (var sd in d.sliders ?? Array.Empty<TourSliderData>()) Keep(sd.component, sd.field);
            }

            void Keep(string component, string member)
            {
                var c = Find(component);
                if (c == null || string.IsNullOrEmpty(member)) return;
                var t = c.GetType();
                MemberInfo m = t.GetField(member, Any);
                if (m == null && t.GetProperty(member, Any) is { CanRead: true, CanWrite: true } p) m = p;
                if (m == null || !seen.Add((c, m))) return;
                // (Not the bar's own switches: Playing is the visitor's to set, and the bar shows it.)
                if (c is HudPlayerBar) return;
                noted.Add((c, m, m is FieldInfo f ? f.GetValue(c) : ((PropertyInfo)m).GetValue(c)));
            }
        }

        /// <summary>Puts the noted values back (done as the tour closes).</summary>
        public void PutSceneBack()
        {
            foreach (var (c, m, v) in noted)
            {
                if (c == null) continue;
                try { if (m is FieldInfo f) f.SetValue(c, v); else ((PropertyInfo)m).SetValue(c, v); }
                catch (Exception e) { Debug.LogWarning($"Tour: the tour could not put back {c.GetType().Name}.{m.Name}: {e.Message}"); }
            }
            noted.Clear();
        }

        // ---- The scene's own values and methods, found by name ------------------------------------------------

        /// <summary>The first component of the scene whose type is named <paramref name="type"/>.</summary>
        public static Component Find(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m != null && m.GetType().Name == type) return m;
            // (An object made with DontSave, as a game may make its HUD's at run time, is not found that way: any
            // object of a loaded scene, then.)
            foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (m != null && m.GetType().Name == type && m.gameObject.scene.IsValid()) return m;
            return null;
        }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static float Read(TourSliderData d)
        {
            var c = Find(d.component);
            if (c == null) return d.min;
            var t = c.GetType();
            object v = t.GetField(d.field, Any)?.GetValue(c) ?? t.GetProperty(d.field, Any)?.GetValue(c);
            return v switch { float f => f, int i => i, double x => (float)x, _ => d.min };
        }

        static void Write(TourSliderData d, float value)
        {
            var c = Find(d.component);
            if (c == null) return;
            var t = c.GetType();
            if (t.GetField(d.field, Any) is { } f) f.SetValue(c, Convert(value, f.FieldType, d.whole));
            else if (t.GetProperty(d.field, Any) is { CanWrite: true } p) p.SetValue(c, Convert(value, p.PropertyType, d.whole));
            if (!string.IsNullOrEmpty(d.apply)) Run(d.component, d.apply, null);
        }

        static object Parse(string text, Type to)
        {
            to = Nullable.GetUnderlyingType(to) ?? to;
            return to.IsEnum ? Enum.Parse(to, text) : System.Convert.ChangeType(text, to, System.Globalization.CultureInfo.InvariantCulture);
        }

        static object Convert(float v, Type to, bool whole) =>
            to == typeof(int) ? Mathf.RoundToInt(v) : to == typeof(double) ? (double)(whole ? Mathf.Round(v) : v) : (object)(whole ? Mathf.Round(v) : v);

        /// <summary>Calls <paramref name="method"/> on the scene's <paramref name="component"/> with no argument or
        /// one (its parameter's type read from text; optional parameters left to their defaults).</summary>
        public static bool Run(string component, string method, string argument)
        {
            var c = Find(component);
            if (c == null) return false;
            foreach (var m in c.GetType().GetMethods(Any))
            {
                if (m.Name != method) continue;
                var ps = m.GetParameters();
                var args = new object[ps.Length];
                bool fits = true;
                for (int i = 0; i < ps.Length; i++)
                {
                    if (i == 0 && argument != null)
                    {
                        try
                        {
                            var pt = Nullable.GetUnderlyingType(ps[0].ParameterType) ?? ps[0].ParameterType;
                            args[0] = pt.IsEnum ? Enum.Parse(pt, argument) : System.Convert.ChangeType(argument, pt, System.Globalization.CultureInfo.InvariantCulture);
                        }
                        catch { fits = false; break; }
                    }
                    else if (ps[i].IsOptional) args[i] = Type.Missing;
                    else { fits = false; break; }
                }
                if (!fits) continue;
                // (A step that cannot set the scene up says so, and the scene goes on.)
                try { m.Invoke(c, args); }
                catch (Exception e) { Debug.LogWarning($"Tour: the tour's {component}.{method} failed: {(e.InnerException ?? e).Message}"); return false; }
                return true;
            }
            // Not a method: a property or field set to the argument (the bar's Playing, true).
            if (argument != null)
            {
                var t = c.GetType();
                try
                {
                    if (t.GetProperty(method, Any) is { CanWrite: true } p) { p.SetValue(c, Parse(argument, p.PropertyType)); return true; }
                    if (t.GetField(method, Any) is { } f) { f.SetValue(c, Parse(argument, f.FieldType)); return true; }
                }
                catch (Exception e) { Debug.LogWarning($"Tour: the tour could not set {component}.{method}: {e.Message}"); return false; }
            }
            Debug.LogWarning($"Tour: the tour could not call {component}.{method}");
            return false;
        }
    }
}
