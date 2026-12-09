using UnityEngine;
using UnityEngine.UIElements;

namespace Gwosc
{
    /// <summary>
    /// A part of the HUD (the strip of strain and Q-transform, the side menu, the banner, the whole screen) shown
    /// as an object in the Hierarchy, under the HUD's own, so it can be selected there like the scene's parts and
    /// saved as an SVG (<see cref="PanelSvg"/>). The HUD makes these and keeps them; they are not saved with the scene.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("")]
    public class HudPart : MonoBehaviour
    {
        public MergerHud hud;
        [Tooltip("Which part of the HUD this is.")] public string part;

        /// <summary>The part's element on the screen; null when the HUD has none now.</summary>
        public VisualElement Element => hud != null ? hud.Part(part) : null;
        /// <summary>The part as an SVG of shapes and text; null when it is not on the screen.</summary>
        public string Svg() => PanelSvg.Write(Element);
    }
}
