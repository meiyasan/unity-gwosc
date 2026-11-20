using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>
    /// An orbiting view caught by the straight views as it turns: within a few degrees of looking straight down (or
    /// up), from the front (or back) or from a side, the view locks onto it, and lets go when the drag goes on past.
    /// Each view is switched on its own, so only the planes wanted are locked in. A HUD keeps its own yaw and pitch
    /// as dragged and shows what <see cref="Apply"/> makes of them; the settings are a field of the HUD, in its Inspector.
    /// </summary>
    [Serializable]
    public class SimViewSnap
    {
        [Tooltip("Lock the view onto the straight views below as it turns.")] public bool enabled = true;
        [Tooltip("How near a straight view catches the turning view, in degrees.")] [Range(1f, 30f)] public float within = 8f;
        [Tooltip("From above and from below: the horizontal plane (x, z).")] public bool top = true;
        [Tooltip("From the front and from the back: the plane x, y.")] public bool front = true;
        [Tooltip("From the right and from the left: the plane z, y.")] public bool side = true;

        /// <summary>The view to show for a yaw and pitch as dragged (degrees), and the straight view it is locked on (null: free).</summary>
        public string Apply(float yaw, float pitch, out float shownYaw, out float shownPitch)
        {
            shownYaw = yaw; shownPitch = pitch;
            if (!enabled) return null;
            if (top && Mathf.Abs(pitch) >= 90f - within)
            {
                shownPitch = pitch > 0f ? 90f : -90f;
                // (Straight down the turn is the picture's own: held to the quarter turns when near one.)
                float q = Mathf.Round(yaw / 90f) * 90f;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, q)) <= within) shownYaw = q;
                return pitch > 0f ? "top" : "bottom";
            }
            if (Mathf.Abs(pitch) > within) return null;
            float quarter = Mathf.Round(yaw / 90f) * 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, quarter)) > within) return null;
            int turn = ((Mathf.RoundToInt(quarter / 90f) % 4) + 4) % 4;
            bool isFront = turn == 0 || turn == 2;
            if (isFront ? !front : !side) return null;
            shownYaw = quarter; shownPitch = 0f;
            return turn == 0 ? "front" : turn == 2 ? "back" : turn == 1 ? "left" : "right";
        }
    }
}
