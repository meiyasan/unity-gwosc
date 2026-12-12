using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// The merger told behind the bar's Learn button (an open book), one step a view: the two black holes merging, the
    /// wave reaching the Earth, a detector hearing it, the new black hole ringing. Forge Toolkit's JSON tour
    /// (<see cref="HudJsonTour"/>, embedded in this package), following the merger's clock (<see cref="IHudClock"/>,
    /// the director's): a step lasts as long as its view plays, its points come as the view reaches what they speak
    /// of, and its marks ring a part of the scene or of the strip while it is on the screen; after the tones, the
    /// merger again. The values its steps set are noted when Learn opens and put back when it closes, so the visitor
    /// finds the scene as they left it. Its steps are in <see cref="ResourceName"/>.json (Runtime/Resources) unless a
    /// script is given. The HUD adds one in Play to a scene that has none.
    /// It has no play button of its own: it goes with the merger's clock (the bar's, the strip's, Space), standing
    /// still while it is paused; its steps are its timeline's marks and the arrow keys.
    /// </summary>
    [RequireComponent(typeof(UIDocument)), AddComponentMenu("GWOSC/Merger Tour")]
    public class MergerTour : HudJsonTour
    {
        /// <summary>The tour's steps, in the package's Resources.</summary>
        public const string ResourceName = "GWOSC Tour";
        /// <summary>A mark's target that names a part of the merger's HUD by its class, not a GameObject.</summary>
        public const string HudTarget = "hud:";

        /// <summary>The tour of the open scene, if it has one.</summary>
        public static new MergerTour Current => HudJsonTour.Current as MergerTour;

        // (The bar's back, play and on drive the merger: a second play button here said otherwise.)
        protected override bool OwnButtons => false;

        void Reset() => Place();

        /// <summary>Where its parts go: the step's panel at the top left, the steps over the scene (the merger's strip
        /// is along the foot of the screen, the bar at the top right), the Outreach switch at the bottom left.</summary>
        public void Place()
        {
            panelPlace = ScreenPlace.TopLeft; timelinePlace = ScreenPlace.Top; outreachPlace = ScreenPlace.BottomLeft; panelWidth = 460f;
        }

        protected override void OnEnable()
        {
            behindLearn = true;
            if (script == null) script = Resources.Load<TextAsset>(ResourceName);
            base.OnEnable();
        }

        // ---- One clock: the merger's -------------------------------------------------------------------------------

        MergerDirector director;
        bool? sceneWasPlaying;

        protected override void LearnOpens() { sceneWasPlaying = null; base.LearnOpens(); }

        protected override void Update()
        {
            base.Update();
            if (director == null) director = FindFirstObjectByType<MergerDirector>();
            if (!Application.isPlaying || !Learning) { sceneWasPlaying = null; return; }
            if (director == null) return;
            bool playing = director.playing;
            // Played: the tour goes on with it (after the tones, the merger again: the story goes round).
            if (playing != sceneWasPlaying) { sceneWasPlaying = playing; if (playing) Playing = true; }
            // Paused (a step chosen meanwhile too): its time stands still, the point being read with it.
            if (!playing && !Held) { Playing = true; Playing = false; }
        }

        // ---- Marks on the HUD's own parts, and on the observatories by their order ----------------------------------

        /// <summary>
        /// The targets of the merger's marks, beyond the scene's GameObjects: "hud:&lt;class&gt;", a part of the
        /// merger's HUD by its class (hud:plots, the strip; hud:spectro, its Q-transform); "strip:&lt;from&gt;..&lt;until&gt;",
        /// the strip's span of time between two moments of the view (strip:start..coalescence, its red inspiral);
        /// "{first}" and "{last}" in a name stand for the code of the first and the last observatory the wave reaches
        /// ("Ring {first}": that observatory's ring of free masses).
        /// </summary>
        protected override bool Area(TourMarkData m, Camera cam, out Rect area)
        {
            area = default;
            string target = m.target ?? "";
            if (target.StartsWith(HudTarget) || target.StartsWith(StripTarget))
            {
                var hud = FindFirstObjectByType<MergerHud>();
                var root = hud != null ? hud.GetComponent<UIDocument>()?.rootVisualElement : null;
                if (root == null) return false;
                Rect? found = null;
                if (target.StartsWith(StripTarget))
                {
                    string span = target.Substring(StripTarget.Length);
                    int cut = span.IndexOf("..", System.StringComparison.Ordinal);
                    if (cut > 0 && director != null) found = hud.StripSpan(Moment(span.Substring(0, cut), true), Moment(span.Substring(cut + 2), false));
                }
                else
                {
                    var part = root.Q(className: target.Substring(HudTarget.Length));
                    if (part != null && part.resolvedStyle.display != DisplayStyle.None) found = part.worldBound;
                }
                // (The HUD and the tour are drawn on the same panel settings: one panel, its coordinates the tour's.)
                if (found is not { } r || float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return false;
                area = r;
                return true;
            }
            if (director != null && target.Contains("{"))
            {
                var named = new TourMarkData { shape = m.shape, target = target.Replace("{first}", director.ArrivalCode(true) ?? "").Replace("{last}", director.ArrivalCode(false) ?? ""), screen = m.screen, point = m.point, radius = m.radius };
                return base.Area(named, cam, out area);
            }
            return base.Area(m, cam, out area);
        }

        /// <summary>A mark's target that is a span of the merger's strip between two moments of the view.</summary>
        public const string StripTarget = "strip:";

        // A moment of the view in its clock's seconds: start and end are the strip's own ends.
        double Moment(string name, bool start)
        {
            name = name.Trim();
            if (name == "start") return double.NegativeInfinity;
            if (name == "end") return double.PositiveInfinity;
            return director.MomentAt(name, out double t) ? t : start ? double.NegativeInfinity : double.PositiveInfinity;
        }

        /// <summary>
        /// The tour given to the scene of <paramref name="hud"/> when it has none (Play only): a "Learn" object
        /// beside the HUD, drawn on the same panel settings, over it.
        /// </summary>
        public static MergerTour Ensure(UIDocument hud)
        {
            if (!Application.isPlaying || hud == null || hud.panelSettings == null) return null;
            var have = FindFirstObjectByType<MergerTour>(FindObjectsInactive.Include);
            if (have != null) return have;
            var go = new GameObject("Learn");
            go.SetActive(false);   // (its document set up before the tour wakes)
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = hud.panelSettings; doc.sortingOrder = hud.sortingOrder + 1;
            var tour = go.AddComponent<MergerTour>();
            tour.Place();
            go.SetActive(true);
            return tour;
        }
    }
}
