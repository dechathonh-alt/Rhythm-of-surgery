using System;
using System.Collections.Generic;

namespace Potter
{
    public enum SurgeryLane { Left, Down, Up, Right, Cut, Clamp }

    public struct SurgeryNote
    {
        public double time;
        public SurgeryLane lane;
    }

    /// <summary>The notes of one surgery. The same case always produces the same chart.</summary>
    public sealed class SurgeryChart
    {
        public IReadOnlyList<SurgeryNote> Notes { get; private set; }
        public double BeatSeconds { get; private set; }
        public double OrganEventTime { get; private set; }

        public static SurgeryChart Build(string caseId, int bpm, int difficulty)
        {
            var random = new Random(StableHash(caseId));
            var beat = 60.0 / Math.Max(1, bpm);
            var notes = new List<SurgeryNote>();
            var lanes = difficulty <= 1 ? 5 : 6; // the easiest case leaves out Clamp
            var end = SurgeryRules.CountInBeats + SurgeryRules.SongBeats;

            for (var b = SurgeryRules.CountInBeats; b < end; b++)
            {
                if (difficulty <= 1 && b % 2 != 0) continue;
                if (difficulty == 2 && b % 4 == 3) continue;

                notes.Add(new SurgeryNote { time = b * beat, lane = (SurgeryLane)random.Next(lanes) });

                if (difficulty >= 3 && b % 8 == 6)
                    notes.Add(new SurgeryNote { time = (b + 0.5) * beat, lane = (SurgeryLane)random.Next(lanes) });
            }

            return new SurgeryChart
            {
                Notes = notes,
                BeatSeconds = beat,
                OrganEventTime = random.Next(24, 44) * beat
            };
        }

        /// <summary>string.GetHashCode can differ between runtimes, so the seed is computed here.</summary>
        private static int StableHash(string text)
        {
            unchecked
            {
                var hash = 17;
                foreach (var c in text ?? string.Empty) hash = hash * 31 + c;
                return hash;
            }
        }
    }
}
