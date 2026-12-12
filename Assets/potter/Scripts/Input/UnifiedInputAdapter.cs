using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Potter
{
    /// <summary>Keyboard reads that work with either Unity input backend.</summary>
    public static class UnifiedInputAdapter
    {
        /// <summary>WASD as a direction with length 0 or 1.</summary>
        public static Vector2 Move
        {
            get
            {
                var move = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                var keyboard = Keyboard.current;
                if (keyboard == null) return move;
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.W)) move.y += 1f;
                if (Input.GetKey(KeyCode.S)) move.y -= 1f;
                if (Input.GetKey(KeyCode.D)) move.x += 1f;
                if (Input.GetKey(KeyCode.A)) move.x -= 1f;
#endif
                return move.normalized;
            }
        }

        public static bool InteractPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.E);
#else
                return false;
#endif
            }
        }

        public static bool CancelPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Escape);
#else
                return false;
#endif
            }
        }

        /// <summary>The number key 1-9 pressed this frame, or -1.</summary>
        public static int NumberPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var keyboard = Keyboard.current;
                if (keyboard == null) return -1;
                for (var i = 0; i < 9; i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) return i + 1;
#elif ENABLE_LEGACY_INPUT_MANAGER
                for (var i = 0; i < 9; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i + 1;
#endif
                return -1;
            }
        }

        /// <summary>Arrow keys for stitching, J to cut, K to clamp.</summary>
        public static bool LanePressed(SurgeryLane lane)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            switch (lane)
            {
                case SurgeryLane.Left: return keyboard.leftArrowKey.wasPressedThisFrame;
                case SurgeryLane.Down: return keyboard.downArrowKey.wasPressedThisFrame;
                case SurgeryLane.Up: return keyboard.upArrowKey.wasPressedThisFrame;
                case SurgeryLane.Right: return keyboard.rightArrowKey.wasPressedThisFrame;
                case SurgeryLane.Cut: return keyboard.jKey.wasPressedThisFrame;
                default: return keyboard.kKey.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            switch (lane)
            {
                case SurgeryLane.Left: return Input.GetKeyDown(KeyCode.LeftArrow);
                case SurgeryLane.Down: return Input.GetKeyDown(KeyCode.DownArrow);
                case SurgeryLane.Up: return Input.GetKeyDown(KeyCode.UpArrow);
                case SurgeryLane.Right: return Input.GetKeyDown(KeyCode.RightArrow);
                case SurgeryLane.Cut: return Input.GetKeyDown(KeyCode.J);
                default: return Input.GetKeyDown(KeyCode.K);
            }
#else
            return false;
#endif
        }

        public static bool ConfirmPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Return);
#else
                return false;
#endif
            }
        }

        public static bool BackspacePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Backspace);
#else
                return false;
#endif
            }
        }

        public static bool MeleePressed => LanePressed(SurgeryLane.Cut);    // J

        public static bool ShootPressed => LanePressed(SurgeryLane.Clamp);  // K

        public static bool DashPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Space);
#else
                return false;
#endif
            }
        }

        public static bool StabilizePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKeyDown(KeyCode.Q);
#else
                return false;
#endif
            }
        }

        public static bool InteractHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.eKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.E);
#else
                return false;
#endif
            }
        }
    }
}
