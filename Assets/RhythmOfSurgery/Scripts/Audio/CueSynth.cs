using System;
using UnityEngine;
using Random = System.Random;

namespace Potter
{
    /// <summary>Short sounds made in code. The songs are real files; only the effects are made here.</summary>
    public static class CueSynth
    {
        private const int SampleRate = 44100;

        private static AudioClip perfect, good, miss, incision, clamp, zip, buy, hurt;
        private static AudioClip wrongTool;

        public static AudioClip Perfect => perfect != null ? perfect : perfect = Make("CuePerfect", 0.14, s =>
        {
            Tone(s, 0.0, 0.14, 1320, 1320, 0.45f);
            Tone(s, 0.0, 0.09, 1980, 1980, 0.25f);
        });

        public static AudioClip Good => good != null ? good : good = Make("CueGood", 0.12,
            s => Tone(s, 0.0, 0.12, 880, 880, 0.55f));

        public static AudioClip Miss => miss != null ? miss : miss = Make("CueMiss", 0.25, s =>
        {
            Tone(s, 0.0, 0.25, 180, 60, 0.6f);
            Hiss(s, 0.0, 0.08, 0.15f, 1);
        });

        /// <summary>A noisy slicing swipe.</summary>
        public static AudioClip Incision => incision != null ? incision : incision = Make("CueIncision", 0.26, s =>
        {
            var noise = new Random(2);
            var previous = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / s.Length;
                var white = (float)(noise.NextDouble() * 2 - 1);
                // The difference between samples keeps the high, thin part of the noise.
                var edge = (white - previous) * 0.5f;
                previous = white;
                s[i] += (edge * (1f - t) + white * t * 0.3f) * Mathf.Sin(Mathf.PI * t) * 0.6f;
            }
            Tone(s, 0.0, 0.26, 2400, 900, 0.12f);
        });

        /// <summary>Two metallic clicks.</summary>
        public static AudioClip Clamp => clamp != null ? clamp : clamp = Make("CueClamp", 0.18, s =>
        {
            foreach (var at in new[] { 0.0, 0.09 })
            {
                Tone(s, at, 0.05, 2600, 2600, 0.3f);
                Tone(s, at, 0.04, 4100, 4100, 0.2f);
                Hiss(s, at, 0.012, 0.25f, 3);
            }
        });

        /// <summary>The metallic run of zipper teeth.</summary>
        public static AudioClip Zip => zip != null ? zip : zip = Make("CueZip", 0.22, s =>
        {
            for (var i = 0; i < 9; i++)
            {
                var at = i * 0.022;
                Tone(s, at, 0.018, 3000 + i * 180, 2600 + i * 180, 0.22f);
                Tone(s, at, 0.012, 5200 + i * 90, 5200 + i * 90, 0.12f);
                Hiss(s, at, 0.006, 0.2f, 10 + i);
            }
        });

        public static AudioClip Buy => buy != null ? buy : buy = Make("CueBuy", 0.24, s =>
        {
            Tone(s, 0.0, 0.1, 990, 990, 0.4f);
            Tone(s, 0.09, 0.15, 1480, 1480, 0.4f);
        });

        /// <summary>A short "ow": the voice drops in pitch.</summary>
        public static AudioClip Hurt => hurt != null ? hurt : hurt = Make("CueHurt", 0.28, s =>
        {
            Tone(s, 0.0, 0.28, 520, 210, 0.45f);
            Tone(s, 0.0, 0.24, 1040, 430, 0.2f);
            Tone(s, 0.0, 0.2, 1560, 660, 0.1f);
            Hiss(s, 0.0, 0.05, 0.2f, 7);
        });

        /// <summary>Two flat buzzes: that was not the tool.</summary>
        public static AudioClip WrongTool => wrongTool != null ? wrongTool : wrongTool = Make("CueWrongTool", 0.22, s =>
        {
            Tone(s, 0.0, 0.09, 185, 175, 0.45f);
            Tone(s, 0.0, 0.09, 555, 525, 0.15f);
            Tone(s, 0.11, 0.11, 147, 130, 0.45f);
            Tone(s, 0.11, 0.11, 441, 390, 0.15f);
        });

        private static AudioClip Make(string name, double seconds, Action<float[]> fill)
        {
            var samples = new float[(int)(seconds * SampleRate)];
            fill(samples);
            for (var i = 0; i < samples.Length; i++) samples[i] = Mathf.Clamp(samples[i], -0.79f, 0.79f);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void Tone(float[] into, double at, double seconds, double fromHz, double toHz, float volume)
        {
            var start = (int)(at * SampleRate);
            var count = (int)(seconds * SampleRate);
            var phase = 0.0;
            for (var i = 0; i < count && start + i < into.Length; i++)
            {
                var t = (double)i / count;
                phase += 2 * Math.PI * (fromHz + (toHz - fromHz) * t) / SampleRate;
                var attack = Math.Min(1.0, i / 90.0); // about 2 ms, so the sound does not click
                into[start + i] += (float)(Math.Sin(phase) * (1 - t) * attack) * volume;
            }
        }

        private static void Hiss(float[] into, double at, double seconds, float volume, int seed)
        {
            var noise = new Random(seed);
            var start = (int)(at * SampleRate);
            var count = (int)(seconds * SampleRate);
            for (var i = 0; i < count && start + i < into.Length; i++)
                into[start + i] += (float)(noise.NextDouble() * 2 - 1) * (1f - (float)i / count) * volume;
        }
    }
}
