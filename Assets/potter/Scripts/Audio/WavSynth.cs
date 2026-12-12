using System;
using System.IO;

namespace Potter
{
    /// <summary>Makes the surgery backing beat in code: a kick, a heartbeat thump and a tick.</summary>
    public static class WavSynth
    {
        public const int SampleRate = 44100;

        public static float[] Backing(int bpm, int beats)
        {
            var beatSamples = SampleRate * 60.0 / bpm;
            var samples = new float[(int)Math.Ceiling(beats * beatSamples)];
            var noise = new Random(1);

            for (var beat = 0; beat < beats; beat++)
            {
                var start = (int)Math.Round(beat * beatSamples);
                Tone(samples, start, 0.12, 110, 45, 0.7f);                      // kick
                if (beat % 4 == 0) Tone(samples, start, 0.08, 880, 880, 0.25f); // bar accent
                if (beat < SurgeryRules.CountInBeats)
                    Tone(samples, start, 0.05, 1320, 1320, 0.3f);               // count-in
                Hiss(samples, start + (int)(beatSamples / 2), 0.03, 0.12f, noise);
            }
            return samples;
        }

        /// <summary>16-bit mono PCM WAV file contents.</summary>
        public static byte[] ToWav16(float[] samples)
        {
            var dataBytes = samples.Length * 2;
            using (var stream = new MemoryStream(44 + dataBytes))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataBytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(SampleRate);
                writer.Write(SampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataBytes);
                foreach (var s in samples)
                    writer.Write((short)(Math.Max(-1f, Math.Min(1f, s)) * short.MaxValue));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static void Tone(float[] into, int start, double seconds, double fromHz, double toHz, float volume)
        {
            var count = (int)(seconds * SampleRate);
            var phase = 0.0;
            for (var i = 0; i < count && start + i < into.Length; i++)
            {
                var t = (double)i / count;
                phase += 2 * Math.PI * (fromHz + (toHz - fromHz) * t) / SampleRate;
                into[start + i] += (float)(Math.Sin(phase) * (1 - t)) * volume;
            }
        }

        private static void Hiss(float[] into, int start, double seconds, float volume, Random noise)
        {
            var count = (int)(seconds * SampleRate);
            for (var i = 0; i < count && start + i < into.Length; i++)
                into[start + i] += (float)(noise.NextDouble() * 2 - 1) * (1f - (float)i / count) * volume;
        }
    }
}
