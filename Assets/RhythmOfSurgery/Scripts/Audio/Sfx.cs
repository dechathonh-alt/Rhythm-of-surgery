using UnityEngine;

namespace Potter
{
    /// <summary>Plays short 2D sounds. An empty clip slot plays nothing.</summary>
    public static class Sfx
    {
        private static AudioSource source;

        public static void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (source == null)
            {
                var go = new GameObject("PotterSfx");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
            }
            source.PlayOneShot(clip, GameSettings.SoundVolume / 100f);
        }
    }
}
