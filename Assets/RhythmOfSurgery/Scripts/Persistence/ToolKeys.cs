using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Potter
{
    /// <summary>
    /// The key for each of the five tools in surgery, kept in PlayerPrefs. No two tools ever
    /// share a key.
    /// </summary>
    public static class ToolKeys
    {
        public const int Count = 5;
        private const string Prefix = "potter.key.";

        /// <summary>Scalpel, Scissors, Hemostat, Suction, Bone Saw.</summary>
        public static readonly string[] Ids = { "scalpel", "scissors", "hemostat", "suction_tip", "bone_saw" };
        public static readonly string[] Names = { "Scalpel", "Scissors", "Hemostat", "Suction", "Bone Saw" };
        private static readonly Key[] Defaults = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };

        private static Key[] keys;
        private static bool listening;
        private static int listenedUntil = -1;

#if UNITY_EDITOR
        // Play Mode tests press a tool key with these, because an unfocused editor gets no keyboard.
        public static int TestPressedSlot = -1;
        public static int TestPressedFrame = -1;
#endif

        /// <summary>True while the settings panel waits for a new key.</summary>
        public static bool Listening
        {
            get => listening;
            set
            {
                if (listening && !value) listenedUntil = Time.frameCount;
                listening = value;
            }
        }

        /// <summary>
        /// Listening, or it ended this frame. Esc, Enter and the number keys are left alone then.
        /// </summary>
        public static bool Busy => listening || Time.frameCount <= listenedUntil;

        // Domain reload is off, so the statics are cleared by hand when Play starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            keys = null;
            listening = false;
            listenedUntil = -1;
#if UNITY_EDITOR
            TestPressedSlot = -1;
            TestPressedFrame = -1;
#endif
        }

        public static Key Get(int slot)
        {
            if (keys == null) Load();
            return keys[slot];
        }

        /// <summary>The key as it is written on screen.</summary>
        public static string Label(int slot)
        {
            var key = Get(slot);
            if (key >= Key.Digit1 && key <= Key.Digit9) return (key - Key.Digit1 + 1).ToString();
            if (key == Key.Digit0) return "0";
            if (key >= Key.Numpad0 && key <= Key.Numpad9) return "Num " + (key - Key.Numpad0);
            return key.ToString();
        }

        /// <summary>False for the keys the game or the system already uses.</summary>
        public static bool IsAllowed(Key key)
        {
            // Past OEM5 there are no keys that can be read the same way.
            if (key <= Key.None || key > Key.OEM5) return false;
            switch (key)
            {
                case Key.Escape:
                case Key.Enter:
                case Key.NumpadEnter:
                case Key.Space:
                case Key.Z:
                case Key.X:
                case Key.F: // uses the held tool's power
                case Key.LeftMeta:
                case Key.RightMeta:
                case Key.PrintScreen:
                case Key.ContextMenu:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Gives a tool a key. A tool that already had it takes the old key, so the two swap.
        /// False if the key may not be used.
        /// </summary>
        public static bool Assign(int slot, Key key)
        {
            if (!IsAllowed(key)) return false;

            var old = Get(slot);
            for (var i = 0; i < Count; i++)
                if (i != slot && keys[i] == key) keys[i] = old;
            keys[slot] = key;
            Save();
            return true;
        }

        public static void ResetDefaults()
        {
            keys = (Key[])Defaults.Clone();
            Save();
        }

        /// <summary>The slot whose key went down this frame, or -1.</summary>
        public static int Pressed()
        {
#if UNITY_EDITOR
            if (Time.frameCount == TestPressedFrame) return TestPressedSlot;
#endif
            var keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (var i = 0; i < Count; i++)
                if (keyboard[Get(i)].wasPressedThisFrame) return i;
            return -1;
        }

        /// <summary>A bad or doubled key in the stored set puts all five back.</summary>
        private static void Load()
        {
            var stored = new Key[Count];
            for (var i = 0; i < Count; i++)
            {
                stored[i] = (Key)PlayerPrefs.GetInt(Prefix + Ids[i], (int)Defaults[i]);
                if (!IsAllowed(stored[i]) || Array.IndexOf(stored, stored[i]) != i)
                {
                    ResetDefaults();
                    return;
                }
            }
            keys = stored;
        }

        private static void Save()
        {
            for (var i = 0; i < Count; i++) PlayerPrefs.SetInt(Prefix + Ids[i], (int)keys[i]);
            PlayerPrefs.Save();
        }
    }
}
