using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// The merger told step by step, behind the bar's Learn button (an open book): the two bodies, the wave's three
    /// parts, the slow motion, the Earth, the interferometer, the Q-transform and the tones, each step putting the
    /// scene in its view. Forge Toolkit's JSON tour (<see cref="HudJsonTour"/>, embedded in this package): the
    /// values its steps set are noted when Learn opens and put back when it closes, so the visitor finds the scene
    /// as they left it. Its steps are in <see cref="ResourceName"/>.json (Runtime/Resources) unless a script is given.
    /// The HUD adds one in Play to a scene that has none.
    /// It has no play button of its own: it goes with the merger's clock (the bar's, the strip's, Space), on to the
    /// next step while the merger plays, standing still while it is paused; its steps are its timeline's marks and
    /// the arrow keys. A mark's target "hud:&lt;class&gt;" frames a part of the merger's HUD (hud:plots, the strip).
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
            if (!Application.isPlaying || !Learning) { sceneWasPlaying = null; return; }
            if (director == null) director = FindFirstObjectByType<MergerDirector>();
            if (director == null) return;
            bool playing = director.playing;
            // Played: the tour goes on with it (it stops by itself after its last step, until played again).
            if (playing != sceneWasPlaying) { sceneWasPlaying = playing; if (playing) Playing = true; }
            // Paused (a step chosen meanwhile too): its time stands still, the point being read with it.
            if (!playing && !Held) { Playing = true; Playing = false; }
        }

        // ---- Marks on the HUD's own parts ---------------------------------------------------------------------------

        TextAsset parsed; TourFile file;

        protected override void Marks(int step, int bullet, List<TourMark> into)
        {
            base.Marks(step, bullet, into);
            if (!Learning || bullet < 0 || script == null) return;
            if (parsed != script) { parsed = script; try { file = JsonUtility.FromJson<TourFile>(script.text); } catch { file = null; } }
            if (file?.steps == null || step >= file.steps.Length) return;
            VisualElement hud = null;
            foreach (var m in file.steps[step].marks ?? System.Array.Empty<TourMarkData>())
            {
                if (m.bullet != bullet || string.IsNullOrEmpty(m.target) || !m.target.StartsWith(HudTarget)) continue;
                hud ??= FindFirstObjectByType<MergerHud>()?.GetComponent<UIDocument>()?.rootVisualElement;
                var part = hud?.Q(className: m.target.Substring(HudTarget.Length));
                if (part == null || part.resolvedStyle.display == DisplayStyle.None) continue;
                // (The HUD and the tour are drawn on the same panel settings: one panel, its coordinates the tour's.)
                Rect r = part.worldBound;
                if (float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) continue;
                into.Add(new TourMark { Shape = TourMarkShape.Box, Dashed = !m.solid, Label = m.label, A = r.min - Vector2.one * 6f, B = r.max + Vector2.one * 6f });
            }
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
