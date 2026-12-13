using UnityEngine;

namespace Potter
{
    /// <summary>The choices from the Settings panel. They are kept in PlayerPrefs.</summary>
    public static class GameSettings
    {
        public const int OffsetLimit = 200;

        private const string MasterKey = "potter.master";
        private const string MusicKey = "potter.music";
        private const string SoundKey = "potter.sound";
        private const string OffsetKey = "potter.offsetMs";

        /// <summary>0 to 100.</summary>
        public static int MasterVolume
        {
            get => PlayerPrefs.GetInt(MasterKey, 100);
            set
            {
                Store(MasterKey, Mathf.Clamp(value, 0, 100));
                ApplyMaster();
            }
        }

        /// <summary>Background music, 0 to 100.</summary>
        public static int MusicVolume
        {
            get => PlayerPrefs.GetInt(MusicKey, 100);
            set => Store(MusicKey, Mathf.Clamp(value, 0, 100));
        }

        /// <summary>Sound effects, 0 to 100.</summary>
        public static int SoundVolume
        {
            get => PlayerPrefs.GetInt(SoundKey, 100);
            set => Store(SoundKey, Mathf.Clamp(value, 0, 100));
        }

        /// <summary>Positive values help when your hits read as late.</summary>
        public static int HitOffsetMs
        {
            get => PlayerPrefs.GetInt(OffsetKey, 0);
            set => Store(OffsetKey, Mathf.Clamp(value, -OffsetLimit, OffsetLimit));
        }

        public static void ApplyMaster() => AudioListener.volume = MasterVolume / 100f;

        private static void Store(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}
