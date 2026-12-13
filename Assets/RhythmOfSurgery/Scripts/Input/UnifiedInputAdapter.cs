using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Potter
{
    /// <summary>Mouse and keyboard reads for the Input System.</summary>
    public static class UnifiedInputAdapter
    {
#if UNITY_EDITOR
        // Play Mode tests drive the pointer with these, because an unfocused editor gets no mouse.
        public static Vector2? TestPointer;
        public static int TestDownFrame = -1;
        public static bool TestHeld;
        public static int TestTapFrame = -1;
#endif

        public static bool CancelPressed =>
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public static bool ConfirmPressed =>
            Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;

        /// <summary>The number key 1-9 pressed this frame, or -1.</summary>
        public static int NumberPressed
        {
            get
            {
                var keyboard = Keyboard.current;
                if (keyboard == null) return -1;
                for (var i = 0; i < 9; i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) return i + 1;
                return -1;
            }
        }

        /// <summary>Left mouse button went down this frame.</summary>
        public static bool ClickPressed
        {
            get
            {
#if UNITY_EDITOR
                if (Time.frameCount == TestDownFrame) return true;
#endif
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            }
        }

        public static bool ClickHeld
        {
            get
            {
#if UNITY_EDITOR
                if (TestHeld) return true;
#endif
                return Mouse.current != null && Mouse.current.leftButton.isPressed;
            }
        }

        /// <summary>Z, X or Space went down. With a left click these are the four hit triggers.</summary>
        public static bool KeyTapPressed
        {
            get
            {
#if UNITY_EDITOR
                if (Time.frameCount == TestTapFrame) return true;
#endif
                var keyboard = Keyboard.current;
                return keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.xKey.wasPressedThisFrame
                                            || keyboard.spaceKey.wasPressedThisFrame);
            }
        }

        /// <summary>True while a slider or hold is kept: a tap key or a mouse button is down.</summary>
        public static bool GrabHeld
        {
            get
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                return ClickHeld
                       || (keyboard != null && (keyboard.zKey.isPressed || keyboard.xKey.isPressed
                                                || keyboard.spaceKey.isPressed))
                       || (mouse != null && mouse.rightButton.isPressed);
            }
        }

        /// <summary>F: uses the power of the held tool.</summary>
        public static bool PowerPressed =>
            Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;

        /// <summary>Mouse position in screen pixels.</summary>
        public static Vector2 PointerPosition
        {
            get
            {
#if UNITY_EDITOR
                if (TestPointer.HasValue) return TestPointer.Value;
#endif
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            }
        }
    }
}
