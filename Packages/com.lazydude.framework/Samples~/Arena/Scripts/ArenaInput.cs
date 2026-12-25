using System;
using UnityEngine;
#if ARENA_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LazyDude.Samples
{
    /// <summary>Keyboard, mouse and gamepad, with either input system of Unity.</summary>
    public static class ArenaInput
    {
#if ARENA_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        static bool Down(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;
        static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        public static Vector2 Move
        {
            get
            {
                var keys = new Vector2((Down(Key.D) ? 1f : 0f) - (Down(Key.A) ? 1f : 0f), (Down(Key.W) ? 1f : 0f) - (Down(Key.S) ? 1f : 0f));
                return Vector2.ClampMagnitude(keys + (Gamepad.current != null ? Gamepad.current.leftStick.ReadValue() : Vector2.zero), 1f);
            }
        }
        /// <summary>The player holds a gamepad: it was used last.</summary>
        public static bool OnGamepad => Gamepad.current != null && Gamepad.current.lastUpdateTime > Math.Max(Keyboard.current?.lastUpdateTime ?? 0d, Mouse.current?.lastUpdateTime ?? 0d);
        /// <summary>Degrees in this frame.</summary>
        public static Vector2 Look => (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked ? Mouse.current.delta.ReadValue() * 0.12f : Vector2.zero)
            + (Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() * (180f * Time.unscaledDeltaTime) : Vector2.zero);
        public static bool Walks => Down(Key.LeftShift);
        public static bool Attack => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame || Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame;
        public static bool Dodge => Pressed(Key.Space) || Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
        public static bool Heal => Pressed(Key.R) || Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame;
        public static bool Use => Pressed(Key.E) || Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
        public static bool FreeMouse => Pressed(Key.Escape);
#elif ENABLE_LEGACY_INPUT_MANAGER
        public static Vector2 Move => Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        /// <summary>The player holds a gamepad. The old input manager needs axes set up for one, so this is for the keyboard only.</summary>
        public static bool OnGamepad => false;
        /// <summary>Degrees in this frame.</summary>
        public static Vector2 Look => Cursor.lockState == CursorLockMode.Locked ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f : Vector2.zero;
        public static bool Walks => Input.GetKey(KeyCode.LeftShift);
        public static bool Attack => Input.GetMouseButtonDown(0);
        public static bool Dodge => Input.GetKeyDown(KeyCode.Space);
        public static bool Heal => Input.GetKeyDown(KeyCode.R);
        public static bool Use => Input.GetKeyDown(KeyCode.E);
        public static bool FreeMouse => Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}
