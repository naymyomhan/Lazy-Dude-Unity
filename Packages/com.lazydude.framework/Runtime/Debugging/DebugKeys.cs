using System;
using UnityEngine;
#if LAZYDUDE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LazyDude.Debugging
{
    /// <summary>Keys of the debugging tools, with either input system of Unity.</summary>
    static class DebugKeys
    {
        /// <summary>Whether a key went down in this frame.</summary>
        /// <param name="name">Its name in the Input System, for example "F4".</param>
        public static bool Pressed(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
#if LAZYDUDE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            return keyboard != null && Enum.TryParse(name, true, out Key key) && key != Key.None && keyboard[key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Enum.TryParse(name, true, out KeyCode code) && Input.GetKeyDown(code);
#else
            return false;
#endif
        }
    }
}
