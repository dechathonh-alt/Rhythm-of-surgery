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

        /// <summary>Left click, right click, Z or X: hits the circle under the pointer.</summary>
        public static bool HitPressed
        {
            get
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                return ClickPressed
                       || (keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.xKey.wasPressedThisFrame))
                       || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            }
        }

        /// <summary>True while a hit button is down, for sliders and holds.</summary>
        public static bool HitHeld
        {
            get
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                return ClickHeld
                       || (keyboard != null && (keyboard.zKey.isPressed || keyboard.xKey.isPressed))
                       || (mouse != null && mouse.rightButton.isPressed);
            }
        }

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
