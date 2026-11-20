using UnityEngine;

namespace Gwosc
{
    /// <summary>The keys a HUD reads, told apart from the system's own use of them.</summary>
    public static class SimKeys
    {
        /// <summary>
        /// Tab pressed on its own, in a window that has the keys: the key that hides and shows a HUD's panels. Not the
        /// Tab of Cmd + Tab, Ctrl + Tab or Alt + Tab: switching to another application (or another tab of the editor)
        /// sent the game a Tab on the way out, and the panels were gone on the way back.
        /// </summary>
        public static bool Tab =>
            Input.GetKeyDown(KeyCode.Tab) && Application.isFocused
            && !Input.GetKey(KeyCode.LeftCommand) && !Input.GetKey(KeyCode.RightCommand)
            && !Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)
            && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt);
    }
}
